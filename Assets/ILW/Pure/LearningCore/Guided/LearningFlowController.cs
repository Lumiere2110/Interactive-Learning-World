using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Learning.Core.Guided
{
    /// <summary>
    /// ガイド進行の正本。計算、描画、時計、保存を持たない。
    /// Auto は Tick 1 回につき最大 1 段階しか進まない。
    /// </summary>
    public sealed class LearningFlowController
    {
        private sealed class AssessmentRecord
        {
            public int Attempts, Hints;
            public bool? FirstCorrect;
            public bool EventuallyCorrect;
            public readonly HashSet<string> Fingerprints = new HashSet<string>(StringComparer.Ordinal);
            public LearningAssessmentState Snapshot() => new LearningAssessmentState(Attempts, FirstCorrect, EventuallyCorrect, Hints);
        }

        private readonly GuidedLessonDefinition definition;
        private readonly Dictionary<(string step, string group, LearningPhase phase), AssessmentRecord> records =
            new Dictionary<(string, string, LearningPhase), AssessmentRecord>();
        private readonly HashSet<string> instances = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<LearningFrame> history = new List<LearningFrame>();
        private int reviewIndex = -1;
        private LearningStepDefinition step;
        private int phaseIndex;
        private GuidedRecoveryDefinition recovery;
        private LearningSourcePosition source, before;
        private LearningCondition pending;
        private long generation;
        private Guid runId;
        private bool started, finished, paused;
        private string failure, mistake;
        private bool? grade;
        private int hintNumber;
        private LearningQuestion question;
        private IReadOnlyDictionary<string, string> narrationArgs = GuidedLessonDefinition.Freeze(new Dictionary<string, string>());
        private LearningMode mode = LearningMode.Guided;
        private PresentationStyle presentation = PresentationStyle.Simulator;
        private PacingMode pacing = PacingMode.Manual;

        public LearningFlowController(GuidedLessonDefinition definition)
        { this.definition = definition ?? throw new ArgumentNullException(nameof(definition)); }

        private LearningPhaseDefinition MainPhase => step.Phases[phaseIndex];
        private LearningPhaseDefinition Phase => recovery?.Phase ?? MainPhase;
        private GuidedAssessmentDefinition Assessment => MainPhase.AssessmentRef == null ? null : definition.Assessments[MainPhase.AssessmentRef];
        private bool FinalCheck => recovery == null && Assessment?.Visibility == LearningAssessmentVisibility.Final;
        // 答えを見られる画面へ離れる前に失効させるのは未提出の問題のみ。
        public bool HasUnansweredFinal => started && !finished && reviewIndex < 0 && FinalCheck && Waiting(LearningCondition.AnswerSubmitted);
        private LearningFrameToken Token => new LearningFrameToken(runId, step.Id, Phase.Phase, generation, source);
        private LearningFrame Frame(bool reviewing = false) => new LearningFrame(Token, before, Phase, phaseIndex, narrationArgs, pending,
            recovery == null ? step.ScenarioRef : recovery.ScenarioRef, recovery?.Id, recovery == null ? Assessment : null, reviewing, FinalCheck, Assessment == null ? null : Record.Fingerprints, VerifiedPredictions());
        private IReadOnlyDictionary<string,bool> VerifiedPredictions()
        {
            var verified = new Dictionary<string,bool>();
            if (recovery == null && Phase.Phase == LearningPhase.Reveal)
                for (int i=0;i<phaseIndex;i++)
                {
                    var p=step.Phases[i];
                    if(p.Phase!=LearningPhase.Predict || p.AssessmentRef==null)continue;
                    var a=definition.Assessments[p.AssessmentRef];
                    if(records.TryGetValue((step.Id,a.QuestionGroupId,p.Phase),out var value) && value.FirstCorrect.HasValue)
                        verified[a.Id]=value.FirstCorrect.Value;
                }
            return GuidedLessonDefinition.Freeze(verified);
        }
        private AssessmentRecord Record
        {
            get
            {
                var a = Assessment;
                if (a == null) return null;
                var key = (step.Id, a.QuestionGroupId, MainPhase.Phase);
                if (!records.TryGetValue(key, out var record))
                {
                    record = new AssessmentRecord();
                    records.Add(key, record);
                }
                return record;
            }
        }

        public LearningRunState State
        {
            get
            {
                var status = !started ? LearningRunStatus.Ready : reviewIndex >= 0 ? LearningRunStatus.Reviewing :
                    finished ? LearningRunStatus.Finished : pending != LearningCondition.None ? LearningRunStatus.AwaitingCondition :
                    recovery != null ? LearningRunStatus.AwaitingRetry : LearningRunStatus.Completed;
                var frame = !started ? null : reviewIndex >= 0 ? history[reviewIndex] : Frame();
                // 履歴を表示している間は現行問題を描画・採点しない。
                return new LearningRunState(runId, frame, source, status, mode, presentation, pacing, paused,
                    reviewIndex >= 0 || recovery != null ? null : question, started && reviewIndex < 0 ? Record?.Snapshot() : null, failure);
            }
        }

        // 形式・モードの切替、復元、履歴の表示が自動で止めたもの。学習者が押した一時停止とは区別する。
        private bool autoPaused;
        private void AutoPause() { if (!paused) autoPaused = true; paused = true; }
        private void ReleaseAutoPause() { if (autoPaused) { paused = false; autoPaused = false; } }

        /// <summary>新しい学習を明示的に開始する。前のrunの遅延イベントはすべて無効。</summary>
        public void Start(LearningSourcePosition initial)
        {
            if (!initial.IsValid) throw new ArgumentException("初期位置が不正。", nameof(initial));
            started = true; finished = false; paused = false; autoPaused = false;
            runId = Guid.NewGuid(); generation = 0; source = initial; reviewIndex = -1;
            records.Clear(); instances.Clear(); history.Clear(); mode = LearningMode.Guided;
            step = definition.StepsById[definition.StartStepId]; phaseIndex = 0; recovery = null;
            EnterPhase();
        }

        // 現在の評価単位は採点ブリッジだけが利用する。表示履歴からは発行しない。
        public LearningAssessmentKey? CurrentAssessmentKey => !started || finished || reviewIndex >= 0 ||
            recovery != null || mode == LearningMode.FreeExperiment || Assessment == null ? (LearningAssessmentKey?)null :
            new LearningAssessmentKey(definition.Id, runId, step.Id, Assessment.QuestionGroupId, MainPhase.Phase);

        public GuidedAssessmentDefinition CurrentAssessmentDefinition => CurrentAssessmentKey.HasValue ? Assessment : null;

        public bool TryGetFirstAssessment(LearningAssessmentKey key, out bool correct)
        {
            correct = false;
            if (!started || !key.IsValid || !definition.Id.Equals(key.Lesson) || key.Run != runId ||
                !records.TryGetValue((key.Step, key.Group, key.Phase), out var record) || !record.FirstCorrect.HasValue) return false;
            correct = record.FirstCorrect.Value;
            return true;
        }

        public LearningCheckpoint Checkpoint(string inputFingerprint, bool phasePrepared = true)
        {
            if (!started || reviewIndex >= 0 || mode == LearningMode.FreeExperiment || failure != null)
                throw new InvalidOperationException("自由実験・履歴・同期失敗中は確定位置を保存しない。");
            if (!phasePrepared && (recovery == null || pending != Phase.WaitFor || question != null || grade.HasValue))
                throw new InvalidOperationException("準備前の保存は最終問題中断後の復習開始位置だけに限定する。");
            return new LearningCheckpoint(definition.Id, runId, step.Id, phaseIndex, Phase.Phase, recovery?.Id, source,
                inputFingerprint, generation, mode, presentation, pacing, pending, finished, question, grade, mistake,
                hintNumber, instances.OrderBy(x => x, StringComparer.Ordinal), records.Select(kv =>
                    new LearningAssessmentCheckpoint(kv.Key.step, kv.Key.group, kv.Key.phase, kv.Value.Attempts,
                        kv.Value.FirstCorrect, kv.Value.EventuallyCorrect, kv.Value.Hints, kv.Value.Fingerprints.OrderBy(x => x, StringComparer.Ordinal))), phasePrepared);
        }

        /// <summary>
        /// 現在の入力指紋と論理位置をAdapterで検証した後だけ復元する。旧通知を拒否し、自動進行は一時停止から再開。
        /// 履歴や補間途中の姿勢は復元しない。不正な保存は既存のrunを変更しない。
        /// </summary>
        public bool TryRestore(LearningCheckpoint saved, LearningSourcePosition current, string currentFingerprint)
        {
            if (saved == null || !saved.Lesson.Equals(definition.Id) || !current.IsValid ||
                !string.Equals(saved.InputFingerprint, currentFingerprint, StringComparison.Ordinal) ||
                saved.Source.Position != current.Position || !definition.StepsById.TryGetValue(saved.StepId, out var savedStep) ||
                saved.PhaseIndex >= savedStep.Phases.Count) return false;
            var main = savedStep.Phases[saved.PhaseIndex];
            var a = main.AssessmentRef == null ? null : definition.Assessments[main.AssessmentRef];
            GuidedRecoveryDefinition savedRecovery = null;
            if (saved.RecoveryRef != null &&
                (a == null || !a.RecoveryRefs.Values.Contains(saved.RecoveryRef) ||
                 !definition.Recoveries.TryGetValue(saved.RecoveryRef, out savedRecovery))) return false;
            var phase = savedRecovery?.Phase ?? main;
            if (saved.Phase != phase.Phase || (saved.Pending & ~phase.WaitFor) != 0 ||
                (!saved.PhasePrepared && (savedRecovery == null || saved.Pending != phase.WaitFor || saved.Finished || saved.Question != null || saved.Grade.HasValue)) ||
                (savedRecovery != null && (saved.Question != null || saved.Grade.HasValue)) ||
                (saved.Finished && (savedRecovery != null || savedStep.Next != null || saved.PhaseIndex != savedStep.Phases.Count - 1)) ||
                (a == null && (saved.Question != null || saved.Grade.HasValue || saved.HintNumber != 0))) return false;
            var loadedRecords = new Dictionary<(string, string, LearningPhase), AssessmentRecord>();
            foreach (var r in saved.Assessments)
            {
                if (!definition.StepsById.TryGetValue(r.Step, out var rs) ||
                    !rs.Phases.Any(p => p.Phase == r.Phase && p.AssessmentRef != null &&
                        definition.Assessments[p.AssessmentRef].QuestionGroupId == r.Group)) return false;
                var loaded = new AssessmentRecord { Attempts = r.Attempts, FirstCorrect = r.FirstCorrect,
                    EventuallyCorrect = r.EventuallyCorrect, Hints = r.Hints };
                foreach (var fingerprint in r.Fingerprints) loaded.Fingerprints.Add(fingerprint);
                loadedRecords.Add((r.Step, r.Group, r.Phase), loaded);
            }
            if (a != null)
            {
                loadedRecords.TryGetValue((savedStep.Id, a.QuestionGroupId, main.Phase), out var record);
                var answerWait = phase.WaitFor & (LearningCondition.AnswerSubmitted | LearningCondition.PredictionSubmitted);
                if (saved.Question != null && (record == null || !record.Fingerprints.Contains(saved.Question.Fingerprint))) return false;
                if (savedRecovery == null && answerWait != 0 && (saved.Pending & answerWait) == 0 &&
                    (saved.Question == null || !saved.Grade.HasValue || record == null || record.Attempts == 0)) return false;
                if (savedRecovery == null && saved.Grade.HasValue &&
                    ((saved.Pending & answerWait) != 0 || saved.Question == null || record == null || record.Attempts == 0)) return false;
                if (savedRecovery == null && main.Phase == LearningPhase.Check && saved.Pending == LearningCondition.None && saved.Grade != true) return false;
                if (saved.HintNumber > (record?.Hints ?? 0)) return false;
            }
            // 先行する確認問題が未到達なのに後の段階・修了へ飛ぶ保存は認めない。
            var priorSteps = new HashSet<string>(StringComparer.Ordinal);
            var cursor = definition.StartStepId;
            while (cursor != null)
            {
                var prior = definition.StepsById[cursor];
                priorSteps.Add(cursor);
                var limit = cursor == saved.StepId ? saved.PhaseIndex : prior.Phases.Count;
                for (var i = 0; i < limit; i++)
                {
                    var p = prior.Phases[i];
                    if (p.Phase == LearningPhase.Check && p.AssessmentRef != null)
                    {
                        var requirement = definition.Assessments[p.AssessmentRef];
                        if (!loadedRecords.TryGetValue((prior.Id, requirement.QuestionGroupId, p.Phase), out var completed) ||
                            !completed.EventuallyCorrect) return false;
                    }
                }
                if (cursor == saved.StepId) break;
                cursor = prior.Next;
            }
            if (!priorSteps.Contains(saved.StepId) || loadedRecords.Keys.Any(k => !priorSteps.Contains(k.Item1))) return false;
            // 読み込み途中の例外や不正で現在のrunを壊さないよう、ここから確定する。
            generation = Math.Max(generation, saved.Generation) + 1;
            runId = saved.RunId; started = true; finished = saved.Finished; paused = true; autoPaused = true;
            step = savedStep; phaseIndex = saved.PhaseIndex; recovery = savedRecovery; source = before = current;
            mode = saved.Mode; presentation = saved.Presentation; pacing = saved.Pacing; pending = saved.Pending;
            question = saved.Question; grade = saved.Grade; mistake = saved.MistakeId; hintNumber = saved.HintNumber;
            failure = null; reviewIndex = -1; history.Clear(); records.Clear(); instances.Clear();
            foreach (var kv in loadedRecords) records.Add(kv.Key, kv.Value);
            foreach (var id in saved.QuestionIds) instances.Add(id);
            narrationArgs = GuidedLessonDefinition.Freeze(new Dictionary<string, string>());
            return true;
        }

        private void EnterPhase()
        {
            generation++;
            before = source; pending = Phase.WaitFor; grade = null; mistake = null; failure = null;
            question = null; hintNumber = 0;
            narrationArgs = GuidedLessonDefinition.Freeze(new Dictionary<string, string>());
        }

        public void SetPacing(PacingMode value)
        {
            if (!Enum.IsDefined(typeof(PacingMode), value)) throw new ArgumentOutOfRangeException(nameof(value));
            pacing = value;
            // 「自動」を選ぶことは、進めてほしいという明示の操作。
            if (value == PacingMode.Auto) ReleaseAutoPause();
        }

        public void SetPresentation(PresentationStyle value)
        {
            if (!Enum.IsDefined(typeof(PresentationStyle), value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (presentation == value) return;
            presentation = value;
            // 論理段階・回答を保ち、交換前のPresenterの完了通知だけ無効にする。
            if (started && !finished)
            {
                generation++;
                // まだ操作していない段階には、止めるべき演出が無い。
                if (Waiting(LearningCondition.AnimationCompleted) && !Waiting(LearningCondition.AcceptedOperation)) AutoPause();
            }
        }

        /// <summary>現行問題・モデルを無断でリセットしない。FreeExperiment の実操作は後続アダプターが担う。</summary>
        public void SetMode(LearningMode value)
        {
            if (!Enum.IsDefined(typeof(LearningMode), value)) throw new ArgumentOutOfRangeException(nameof(value));
            if (mode == value) return;
            if (started && mode == LearningMode.FreeExperiment)
                throw new InvalidOperationException("授業復帰には現在の計算位置を確認すること。");
            ApplyMode(value);
        }

        private void ApplyMode(LearningMode value)
        {
            if (started && !finished)
            {
                if (HasUnansweredFinal) BeginRecovery(null);
                generation++;
                AutoPause();
            }
            mode = value;
        }

        public void Pause() { paused = true; autoPaused = false; }
        public void Resume() { paused = false; autoPaused = false; failure = null; }

        /// <summary>自由試行から戻る時、モデルが変わった場合は明示的な復習/再開始が必要。</summary>
        public bool MatchesLiveSource(LearningSourcePosition current) => started && source.Equals(current);

        public bool ReturnFromFreeExperiment(LearningMode target, LearningSourcePosition current)
        {
            if (mode != LearningMode.FreeExperiment || !Enum.IsDefined(typeof(LearningMode), target) ||
                target == LearningMode.FreeExperiment || !MatchesLiveSource(current)) return false;
            ApplyMode(target);
            return true;
        }

        /// <summary>Adapterが元の入力の復元に成功した後だけ呼ぶ。論理位置とSourceIdを検証し、
        /// 復元で進んだRevisionを新しい正本とする。自由実験から直接戻る経路は従来通り完全一致を要求。</summary>
        public bool ReturnFromRestoredFreeExperiment(LearningMode target, LearningSourcePosition restored)
        {
            if (mode != LearningMode.FreeExperiment || !Enum.IsDefined(typeof(LearningMode), target) ||
                target == LearningMode.FreeExperiment || !restored.IsValid || restored.SourceId != source.SourceId ||
                restored.Position != source.Position || restored.Revision < source.Revision) return false;
            if (before.Equals(source)) before = restored;
            source = restored;
            ApplyMode(target);
            return true;
        }

        /// <summary>段階開始時に既存エンジンが受理したシナリオ位置を結合する。未確定の操作以外で問題を変更しない。</summary>
        public bool BindSource(LearningFrameToken token, LearningSourcePosition current)
        {
            if (!IsLive(token) || !current.IsValid || question != null || pending != Phase.WaitFor || grade.HasValue ||
                (source.SourceId == current.SourceId && current.Revision < source.Revision))
                return false;
            if (!source.Equals(current)) { source = current; before = current; generation++; }
            return true;
        }

        public bool SetNarrationArguments(LearningFrameToken token, IDictionary<string, string> args)
        {
            if (!IsLive(token) || args == null || FinalCheck) return false;
            narrationArgs = GuidedLessonDefinition.Freeze(args);
            return true;
        }

        private bool IsLive(LearningFrameToken token) => started && !finished && reviewIndex < 0 &&
            mode != LearningMode.FreeExperiment && Token.Equals(token);

        // アダプターが操作の意味を解決するための定義。表示側はState.Frameを使用する。
        public LearningPhaseDefinition CurrentPhaseDefinition => started && !finished && reviewIndex < 0 ? Phase : null;

        /// <summary>問題提示中の値は変更しない。受理済み操作は OperationAccepted で位置を更新する。</summary>
        public LearningSignalResult Accept(LearningFlowSignal signal)
        {
            if (signal == null) return Reject("通知が無い。");
            if (!started || finished || reviewIndex >= 0 || mode == LearningMode.FreeExperiment)
                return Reject("現在はガイドの通知を受理できない。");
            if (!Token.Equals(signal.Token)) return Reject("古い学習フレームの通知。");
            if (failure != null) return Reject("失敗した処理を再開する必要がある。");

            switch (signal.Kind)
            {
                case LearningSignalKind.QuestionReady:
                    if (recovery != null || Assessment == null || question != null || signal.Question == null ||
                        (pending & (LearningCondition.AnswerSubmitted | LearningCondition.PredictionSubmitted)) == 0 || Waiting(LearningCondition.AcceptedOperation))
                        return Reject("出題を受け付ける段階ではない。");
                    if (instances.Contains(signal.Question.InstanceId)) return Reject("出題IDが重複。");
                    if (FinalCheck && Record.Fingerprints.Contains(signal.Question.Fingerprint))
                        return Reject("最終確認の再挑戦には異なる同等問題が必要。");
                    question = signal.Question; instances.Add(question.InstanceId); Record.Fingerprints.Add(question.Fingerprint);
                    return Ok();

                case LearningSignalKind.AcceptedOperation:
                    if (!Waiting(LearningCondition.AcceptedOperation) || !signal.After.HasValue || !signal.After.Value.IsValid ||
                        (source.SourceId == signal.After.Value.SourceId && signal.After.Value.Revision < source.Revision))
                        return Reject("操作を待っていないか、計算位置が不正。");
                    if (question != null && !source.Equals(signal.After.Value))
                        return Reject("出題中の計算位置は変更できない。");
                    source = signal.After.Value;
                    generation++; // 操作前の描画完了は以降のフレームを完了させない
                    ReleaseAutoPause(); // 学習者が操作したので、その結果の演出は再生する
                    return Satisfy(LearningCondition.AcceptedOperation);

                case LearningSignalKind.PredictionSubmitted:
                    return Submit(signal, LearningCondition.PredictionSubmitted);
                case LearningSignalKind.AnswerSubmitted:
                    return Submit(signal, LearningCondition.AnswerSubmitted);
                case LearningSignalKind.AnimationCompleted:
                    if (!Waiting(LearningCondition.AnimationCompleted) || Waiting(LearningCondition.AcceptedOperation))
                        return Reject("対象の演出完了を待っていない。");
                    return Satisfy(LearningCondition.AnimationCompleted);
                case LearningSignalKind.AnimationFailed:
                    if (!Waiting(LearningCondition.AnimationCompleted) || Waiting(LearningCondition.AcceptedOperation))
                        return Reject("対象の演出を待っていない。");
                    paused = true; generation++;
                    failure = string.IsNullOrWhiteSpace(signal.Error) ? "演出を完了できなかった。" : signal.Error;
                    return Ok();
                case LearningSignalKind.HintShown:
                    if (Assessment == null || FinalCheck || signal.HintNumber != hintNumber + 1 ||
                        (recovery == null && !Waiting(LearningCondition.AnswerSubmitted) && !Waiting(LearningCondition.PredictionSubmitted)))
                        return Reject("ヒントの対象外または重複。");
                    hintNumber++; Record.Hints++;
                    return Ok();
                default: return Reject("未知の通知。");
            }
        }

        private bool Waiting(LearningCondition condition) => (pending & condition) != 0;

        private LearningSignalResult Submit(LearningFlowSignal signal, LearningCondition condition)
        {
            if (!Waiting(condition) || Assessment == null || question == null || !signal.Correct.HasValue ||
                question.InstanceId != signal.InstanceId)
                return Reject("回答待ちではないか、回答の出題IDが一致しない。");
            var record = Record;
            var first = record.Attempts == 0;
            bool correct = signal.Correct.Value;
            record.Attempts++;
            if (first) record.FirstCorrect = correct;
            record.EventuallyCorrect |= correct;
            grade = correct; mistake = correct ? null : signal.MistakeId;
            generation++; // 回答前に開始された演出の完了通知を回答後のフレームに流用しない
            Satisfy(condition);
            // 永続的な成績記録はここでは行わない。
            return new LearningSignalResult(true, first, null);
        }

        private LearningSignalResult Satisfy(LearningCondition condition)
        {
            pending &= ~condition;
            // 待機条件がすべて完了した場合のみ、誤答から復習へ入る。
            if (pending == LearningCondition.None && recovery == null && MainPhase.Phase == LearningPhase.Check && grade == false)
                BeginRecovery(mistake);
            return Ok();
        }

        private void BeginRecovery(string reason)
        {
            recovery = definition.Recoveries[Assessment.RecoveryFor(reason)];
            EnterPhase();
        }

        private static LearningSignalResult Ok() => new LearningSignalResult(true, false, null);
        private static LearningSignalResult Reject(string reason) => new LearningSignalResult(false, false, reason);

        /// <summary>明示的な再挑戦。新しい問題インスタンスの生成はアダプターに依頼する。</summary>
        public bool Retry()
        {
            if (!started || finished || reviewIndex >= 0 || recovery == null || pending != LearningCondition.None ||
                mode == LearningMode.FreeExperiment || failure != null) return false;
            recovery = null;
            EnterPhase();
            return true;
        }

        /// <summary>自動進行。時計を持たず、1回に1段階だけ進む。復習後は明示的なRetryを待つ。</summary>
        public bool Tick() => pacing == PacingMode.Auto && !paused && reviewIndex < 0 && Advance();

        /// <summary>手動での次へ。未完了の待機条件や復習を飛び越えない。</summary>
        public bool Next()
        {
            if (reviewIndex >= 0)
            {
                if (++reviewIndex >= history.Count) reviewIndex = -1;
                generation++; // 表示の再構築を古い完了通知から分離
                return true;
            }
            return Advance();
        }

        private bool Advance()
        {
            if (!started || finished || reviewIndex >= 0 || mode == LearningMode.FreeExperiment ||
                pending != LearningCondition.None || recovery != null || failure != null) return false;
            history.Add(Frame(true)); // 論理履歴。実際のエンジンを巻き戻さない。
            if (phaseIndex + 1 < step.Phases.Count) phaseIndex++;
            else if (step.Next != null) { step = definition.StepsById[step.Next]; phaseIndex = 0; }
            else { finished = true; generation++; return true; }
            EnterPhase();
            return true;
        }

        /// <summary>表示履歴だけをさかのぼる。現行問題の再採点やモデルの擬似Undoはしない。</summary>
        public bool CanBack => started && mode != LearningMode.FreeExperiment &&
            ((reviewIndex < 0 && !finished && HasUnansweredFinal) ||
             (reviewIndex != 0 && history.Count > 0 && recovery == null));

        public bool Back()
        {
            if (!CanBack) return false;
            if (reviewIndex < 0 && !finished && HasUnansweredFinal)
            {
                BeginRecovery(null); AutoPause(); return true;
            }
            if (reviewIndex == 0 || history.Count == 0 || recovery != null) return false;
            reviewIndex = reviewIndex < 0 ? history.Count - 1 : reviewIndex - 1;
            AutoPause(); generation++;
            return true;
        }
    }
}
