using System;
using System.Collections.Generic;
using ILW.Learning.Core;
using ILW.Learning.Core.Guided;
using UnityEngine;

namespace ILW.LearningUI.Guided
{
    /// <summary>ガイド有効時だけ存在する単一の進行・描画調停者。既存通常画面は変更しない。</summary>
    public sealed class GuidedLessonCoordinator : MonoBehaviour
    {
        private const float AutoDelay = 1.5f;
        private GuidedLessonDefinition definition;
        private LearningFlowController flow;
        private ILearningSourceAdapter adapter;
        private ILearningPresenter presenter;
        private GuidedProgressBridge progress;
        private ILearningCheckpointSource checkpointSource;
        private IReadOnlyDictionary<string, string> texts;
        private readonly LearningFocusOverlay focus = new LearningFocusOverlay();
        private readonly Queue<LearningFlowSignal> queued = new Queue<LearningFlowSignal>();
        private PresentationStyle currentStyle;
        private (Guid run, string step, int phase, string recovery)? entered;
        private bool syncing, closed, detailFailure, autoReady, interruptedFinalNotSaved, closeWarned;
        private bool queuedRefresh;
        private float autoElapsed;
        private float animationSpeed = 1f;
        private string error;
        public LearningRunState State => flow?.State;
        public string Error => error;
        public float AnimationSpeed => animationSpeed;
        public event Action CloseRequested;

        public static GuidedLessonCoordinator Create(GuidedLessonDefinition definition, IReadOnlyDictionary<string, string> texts,
            ILearningSourceAdapter adapter, GuidedProgressBridge progress = null, bool resumeExisting = true)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (texts == null) throw new ArgumentNullException(nameof(texts));
            if (adapter == null) throw new ArgumentNullException(nameof(adapter));
            if (progress != null && !(adapter is ILearningCheckpointSource))
                throw new ArgumentException("保存を有効にするには入力指紋を提供するAdapterが必要。", nameof(adapter));
            var canvas = UiKit.CreateCanvas("GuidedLesson", 35, compact: true);
            var coordinator = canvas.gameObject.AddComponent<GuidedLessonCoordinator>();
            coordinator.definition = definition;
            coordinator.flow = new LearningFlowController(definition);
            coordinator.texts = texts;
            coordinator.adapter = adapter;
            coordinator.progress = progress;
            coordinator.checkpointSource = adapter as ILearningCheckpointSource;
            try
            {
                if (progress != null && resumeExisting && progress.Journal.Record.Lessons.TryGetValue(definition.Id, out var saved))
                {
                    if (!coordinator.flow.TryRestore(saved, adapter.Position, coordinator.checkpointSource.InputFingerprint))
                        throw new InvalidOperationException("前回の入力・教材・論理位置と一致しません。既存の保存は変更しません。再開または新規開始を明示的に選んでください。");
                    var restored = coordinator.flow.State.Frame;
                    if (saved.PhasePrepared) coordinator.entered = (restored.RunId, restored.StepId, restored.PhaseIndex, restored.RecoveryRef);
                    // 異常終了・再起動を挟むと通常教材の答えを見られる可能性がある。
                    // 未提出の最終問題は旧出題を再表示せず、復習から別問題へ移る。
                    if (coordinator.flow.HasUnansweredFinal)
                    {
                        if (!coordinator.flow.Back()) throw new InvalidOperationException("最終確認の中断状態を失効できません。");
                        coordinator.entered = null;
                    }
                }
                else coordinator.flow.Start(adapter.Position);
                coordinator.Refresh();
                return coordinator;
            }
            catch
            {
                canvas.gameObject.SetActive(false);
                Destroy(canvas.gameObject);
                throw;
            }
        }

        public void RequestClose()
        {
            if (closed) return;
            // 通常画面に戻ると答えが見える可能性がある。旧出題は復元しない。
            if (progress != null && flow.State.Mode != LearningMode.FreeExperiment && !flow.State.Frame.IsReviewing &&
                flow.HasUnansweredFinal)
            {
                if (flow.Back()) interruptedFinalNotSaved = true;
            }
            // 中断を保存できなくても、次に開いたときは未提出の最終問題を必ず失効させる（Create）。
            // 1 回目は知らせ、もう一度押されたら閉じる。画面から出られない状態にはしない。
            if (interruptedFinalNotSaved && !closeWarned)
            {
                closeWarned = true;
                try
                {
                    if (!adapter.Position.Equals(flow.State.LiveSource) ||
                        !progress.Journal.SaveCheckpoint(flow.Checkpoint(checkpointSource.InputFingerprint, phasePrepared: false)))
                    { Fail("最終問題の中断を保存できません。もう一度「閉じる」を押すと、保存せずに閉じます。"); PaintChrome(); return; }
                    interruptedFinalNotSaved = closeWarned = false;
                }
                catch (Exception e) { Fail("最終問題の中断を保存できません。もう一度「閉じる」を押すと、保存せずに閉じます：" + e.Message); PaintChrome(); return; }
            }
            closed = true;
            gameObject.SetActive(false);
            try { CloseRequested?.Invoke(); }
            finally { Destroy(gameObject); }
        }

        private void OnDestroy()
        {
            focus.Clear();
            presenter?.Dispose();
            if (adapter != null) { adapter.SetAnimationPaused(true); adapter.Dispose(); adapter = null; }
        }

        private void Update() => Tick(Time.unscaledDeltaTime);

        // テストも時間を明示して駆動できる。自動進行は一呼出・一段階。
        public void Tick(float delta)
        {
            if (closed || flow == null || syncing) return;
            RestoreFocus(); // 選択肢を押した教材が図を描き直したときも、強調を付け直す
            var state = flow.State;
            if (!string.IsNullOrEmpty(error) || state.IsPaused || state.Mode == LearningMode.FreeExperiment ||
                state.Status == LearningRunStatus.Reviewing || state.Status == LearningRunStatus.Finished) return;
            float scaledDelta = Mathf.Max(0, delta) * animationSpeed;
            if ((state.Frame.PendingConditions & LearningCondition.AnimationCompleted) != 0 &&
                (state.Frame.PendingConditions & LearningCondition.AcceptedOperation) == 0)
            {
                try
                {
                    adapter.TickAnimation(scaledDelta);
                    RestoreFocus();
                }
                catch (Exception e) { Fail("演出を再生できません：" + e.Message); PaintChrome(); }
                // 完了通知が来たフレームで次へ飛ばさない。
                return;
            }
            if (state.Pacing != PacingMode.Auto || state.Status != LearningRunStatus.Completed)
            { autoReady = false; autoElapsed = 0; return; }
            if (!autoReady) { autoReady = true; autoElapsed = 0; return; }
            autoElapsed += scaledDelta;
            if (autoElapsed < AutoDelay) return;
            autoReady = false; autoElapsed = 0;
            if (flow.Tick()) Refresh();
        }

        // 演出の途中や回答の途中の描き直しで図ごと消えた強調を、描き直した図へ付け直す。
        private void RestoreFocus()
        {
            var frame = flow.State.Frame;
            if (error != null || flow.State.Mode != LearningMode.Guided || frame.HideAnswerAids || !focus.Lost ||
                !(adapter is ILearningFocusSource source)) return;
            if (!focus.Show(frame.FocusIds, source.FocusTargets, out var missing))
            { Fail("強調する対象を解決できません：" + missing); PaintChrome(); }
        }

        public void SetPresentation(PresentationStyle style)
        {
            if (!Active) return;
            flow.SetPresentation(style);
            Refresh();
        }
        public void SetPacing(PacingMode pacing) { if (Active) { flow.SetPacing(pacing); autoReady = false; Refresh(); } }
        public void SetAnimationSpeed(float multiplier)
        {
            if (!Active) return;
            animationSpeed = Mathf.Clamp(multiplier, 0.25f, 4f);
            PaintChrome();
        }
        public void CycleAnimationSpeed()
        {
            if (!Active) return;
            float next = animationSpeed < 0.75f ? 1f : animationSpeed < 1.5f ? 2f : 0.5f;
            SetAnimationSpeed(next);
        }
        public void TogglePause()
        {
            if (!Active) return;
            if (flow.State.IsPaused || error != null)
            {
                error = null; detailFailure = false; flow.Resume();
            }
            else flow.Pause();
            Refresh();
        }

        public void Next() { if (Active && error == null && flow.Next()) Refresh(); }
        public void Back() { if (Active && flow.State.Mode != LearningMode.FreeExperiment && flow.Back()) { error = null; Refresh(); } }
        public void Retry() { if (Active && error == null && flow.Retry()) Refresh(); }
        public void SetMode(LearningMode mode)
        {
            if (!Active) return;
            if (mode == LearningMode.FreeExperiment && progress != null && error != null) return;
            // 最終問題中に答えが見える自由実験へ直接移ると、保存した同じ問題へ戻れてしまう。
            // 復習へ一旦移行し、確認済みの復習位置を保存してから明示的な再切替を許可する。
            if (mode == LearningMode.FreeExperiment && flow.State.Mode != mode &&
                flow.HasUnansweredFinal)
            {
                if (flow.Back()) Refresh();
                return;
            }
            if (flow.State.Mode == LearningMode.FreeExperiment && mode != LearningMode.FreeExperiment)
            {
                if (!flow.ReturnFromFreeExperiment(mode, adapter.Position))
                { Fail("自由実験で状態が変化しました。元の状態を復元するか、現在値で新しく始めてください。"); PaintChrome(); return; }
            }
            else flow.SetMode(mode);
            error = null;
            Refresh();
        }

        public void RestoreAndReturn()
        {
            if (!Active || flow.State.Mode != LearningMode.FreeExperiment) return;
            if (!adapter.TryRestore(flow.State.LiveSource, out var reason))
            { Fail(reason ?? "元の状態を復元できません。"); PaintChrome(); return; }
            if (!flow.ReturnFromRestoredFreeExperiment(LearningMode.Guided, adapter.Position))
            { Fail("復元後の教材ID・論理位置・版が一致しません。"); PaintChrome(); return; }
            error = null;
            Refresh();
        }

        public void RestartFromCurrent()
        {
            if (!Active || flow.State.Mode != LearningMode.FreeExperiment) return;
            error = null; entered = null; flow.Start(adapter.Position); Refresh();
        }

        private bool Active => !closed && flow != null;

        // 通知は描画を再入させない。発行元は必ず表示した Token を保持する。
        public void Receive(LearningFlowSignal signal)
        {
            if (!Active || signal == null) return;
            if (syncing) { queued.Enqueue(signal); return; }
            if (error != null) return;
            var state = flow.State;
            if (state.Mode == LearningMode.FreeExperiment || state.Frame.IsReviewing || !state.Frame.Token.Equals(signal.Token)) return;
            if (signal.Kind == LearningSignalKind.AcceptedOperation &&
                (!signal.After.HasValue || !adapter.Position.Equals(signal.After.Value)))
            { Fail("受理済み操作と計算位置が一致しません。"); PaintChrome(); return; }
            if (signal.Kind != LearningSignalKind.AcceptedOperation && !adapter.Position.Equals(state.LiveSource))
            { Fail("計算位置が変更されています。"); PaintChrome(); return; }
            string recordError = null;
            var result = progress == null ? flow.Accept(signal) : progress.Accept(flow, signal, out recordError);
            if (!result.Accepted) return;
            if (recordError != null) Fail(recordError);
            Refresh();
        }

        private void Refresh()
        {
            if (!Active) return;
            if (syncing) { queuedRefresh = true; return; }
            syncing = true;
            try
            {
                do
                {
                    queuedRefresh = false;
                    Render();
                } while (queuedRefresh);
            }
            catch (Exception e) { Fail("学習画面の同期に失敗しました：" + e.Message); detailFailure = true; PaintChrome(); }
            finally { syncing = false; }

            // 同じイベントの無限再発行はControllerのTokenと待機状態で拒否される。
            // 購読者の連鎖で複数ステップを自動進行させない。
            var count = queued.Count;
            while (count-- > 0 && queued.Count > 0) Receive(queued.Dequeue());
        }

        private void Render()
        {
            var state = flow.State;
            var frame = state.Frame;
            if (presenter == null || currentStyle != state.Presentation)
            {
                focus.Clear();
                presenter?.Dispose();
                currentStyle = state.Presentation;
                presenter = currentStyle == PresentationStyle.Blackboard ?
                    (ILearningPresenter)new BlackboardLessonPresenter(transform, this) : new SimulatorLessonPresenter(transform, this);
            }

            if (!frame.IsReviewing && state.Status != LearningRunStatus.Finished && state.Mode != LearningMode.FreeExperiment)
            {
                var entry = (frame.RunId, frame.StepId, frame.PhaseIndex, frame.RecoveryRef);
                if (!entered.HasValue || !entered.Value.Equals(entry))
                {
                    adapter.SetAnimationPaused(true);
                    if (!adapter.TryEnterPhase(frame, flow.CurrentPhaseDefinition, out var reason) ||
                        !flow.BindSource(frame.Token, adapter.Position))
                    { Fail(reason ?? "学習段階の計算位置を設定できません。"); detailFailure = true; PaintChrome(); return; }
                    entered = entry;
                    autoReady = false;
                }
                else if (!adapter.Position.Equals(state.LiveSource))
                { Fail("現在の計算位置が授業と一致しません。"); detailFailure = true; PaintChrome(); return; }
                state = flow.State; frame = state.Frame;
                if (!frame.HideAnswerAids)
                {
                    var args = adapter.NarrationArguments(frame);
                    if (args == null || !flow.SetNarrationArguments(frame.Token, args))
                    { Fail("同期解説の引数を取得できません。"); detailFailure = true; PaintChrome(); return; }
                    state = flow.State;
                }
            }

            focus.Clear();
            // 最終確認では古い結果の内容を一旦隠してから投影を再構築する。
            presenter.SetContentVisible(!frame.HideAnswerAids);
            var frameToken = frame.Token;
            var projection = adapter.Render(new LearningRenderContext(state, presenter.Model, presenter.Operations,
                presenter.Assessment, Receive, flow.CurrentAssessmentKey, key => VerifyPrediction(frameToken, key)));
            if (projection == null || (frame.HideAnswerAids && state.Mode != LearningMode.FreeExperiment && !projection.FinalMaskApplied))
            { Fail("安全な最終問題の表示を準備できません。"); detailFailure = true; PaintChrome(); return; }
            presenter.SetContentVisible(true);
            if (state.Mode == LearningMode.Guided && !frame.HideAnswerAids &&
                !focus.Show(frame.FocusIds, projection.FocusTargets, out var missing))
            { Fail("強調する対象を解決できません：" + missing); detailFailure = true; PaintChrome(); return; }
            detailFailure = false;
            adapter.SetAnimationPaused(error != null || flow.State.IsPaused || frame.IsReviewing || state.Mode == LearningMode.FreeExperiment ||
                (frame.PendingConditions & LearningCondition.AnimationCompleted) == 0 ||
                (frame.PendingConditions & LearningCondition.AcceptedOperation) != 0);
            PaintChrome();
            SaveCheckpoint();
        }

        private void VerifyPrediction(LearningFrameToken token, LearningAssessmentKey key)
        {
            if (!Active || progress == null || error != null) return;
            var state = flow.State;
            if (state.Mode == LearningMode.FreeExperiment || state.Frame.IsReviewing || state.Frame.Phase != LearningPhase.Reveal ||
                !state.Frame.Token.Equals(token) || key.Step != state.Frame.StepId || !adapter.Position.Equals(state.LiveSource)) return;
            var issue = progress.VerifyPrediction(flow, key);
            if (issue != null) { Fail(issue); PaintChrome(); }
        }

        private void SaveCheckpoint()
        {
            if (progress == null || error != null || flow.State.Failure != null ||
                flow.State.Mode == LearningMode.FreeExperiment || flow.State.Frame.IsReviewing) return;
            if (!adapter.Position.Equals(flow.State.LiveSource))
            { Fail("計算位置が変化したため保存しません。"); PaintChrome(); return; }
            try
            {
                if (!progress.Journal.SaveCheckpoint(flow.Checkpoint(checkpointSource.InputFingerprint)))
                { Fail(progress.Journal.Error ?? "ガイドの学習状態を保存できません。"); PaintChrome(); }
                else interruptedFinalNotSaved = closeWarned = false;
            }
            catch (Exception e) { Fail("ガイドの保存状態が不正：" + e.Message); PaintChrome(); }
        }

        private void PaintChrome()
        {
            if (presenter == null || flow == null) return;
            var state = flow.State;
            string narration = null, detail = null;
            if (!detailFailure && state.Mode != LearningMode.FreeExperiment && !state.Frame.HideAnswerAids)
            {
                try
                {
                    narration = Fill(state.Frame.NarrationKey, state.Frame.NarrationArgs);
                    detail = Fill(state.Frame.DetailKey, state.Frame.NarrationArgs);
                }
                catch (Exception e) { Fail("解説を表示できません：" + e.Message); detail = narration = null; detailFailure = true; }
            }
            if (detailFailure) presenter.SetContentVisible(false);
            if (presenter is GuidedLessonPresenter guidedPresenter)
                guidedPresenter.SetChromeMeta(new GuidedChromeMeta(StepNumber(state.Frame?.StepId),
                    definition?.Steps.Count ?? 0, animationSpeed));
            presenter.RenderChrome(flow.State, narration, detail, error ?? state.Failure,
                flow.CanBack);
        }

        private int StepNumber(string stepId)
        {
            if (definition == null || string.IsNullOrEmpty(stepId)) return 0;
            for (int i = 0; i < definition.Steps.Count; i++)
                if (definition.Steps[i].Id == stepId) return i + 1;
            return 0;
        }

        private string Fill(string key, IReadOnlyDictionary<string, string> args)
        {
            if (key == null) return null;
            if (!texts.TryGetValue(key, out var t)) throw new KeyNotFoundException(key);
            return TextTemplate.Fill(t, args);
        }

        private void Fail(string reason)
        {
            error = reason; flow.Pause(); autoReady = false;
            try { adapter.SetAnimationPaused(true); }
            catch (Exception e) { error += "／再生停止に失敗：" + e.Message; }
        }
    }
}
