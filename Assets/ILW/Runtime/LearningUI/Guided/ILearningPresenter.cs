using System;
using ILW.Learning.Core.Guided;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI.Guided
{
    public interface ILearningPresenter : IDisposable
    {
        RectTransform Model { get; }
        RectTransform Operations { get; }
        RectTransform Assessment { get; }
        void RenderChrome(LearningRunState state, string narration, string detail, string error, bool canReview);
        void SetContentVisible(bool visible);
    }

    /// <summary>両形式で同じ操作・学習状態を投影する。相違はモデルの背景と解説の配置だけ。</summary>
    public abstract class GuidedLessonPresenter : ILearningPresenter
    {
        private readonly GameObject root;
        private readonly Text status, shortText, detailText, errorText, heading;
        private readonly Button back, next, play, retry, details, simulator, blackboard, manual, automatic,
            guided, free, exercise, restore, restart;
        private string detailValue;
        private bool detailOpen;
        private LearningFrameToken? lastFrame;
        private readonly ScrollRect scroll;
        private (string step, int phase, string recovery, bool free)? lastPlace;

        protected GuidedLessonPresenter(Transform parent, GuidedLessonCoordinator coordinator, bool blackboardStyle)
        {
            var panel = UiKit.CreatePanel(blackboardStyle ? "BlackboardPresenter" : "SimulatorPresenter", parent,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.08f, 0.11f, 0.16f, 1f));
            root = panel.gameObject;
            var body = panel.rectTransform;
            UiKit.MakeColumn(body, 6f, 10);
            var top = UiKit.Row(body, "FormatBar", 46);
            simulator = UiKit.Button(top, "GuideSimulator", "シミュレーター", () => coordinator.SetPresentation(PresentationStyle.Simulator), 20);
            blackboard = UiKit.Button(top, "GuideBlackboard", "黒板授業", () => coordinator.SetPresentation(PresentationStyle.Blackboard), 20);
            manual = UiKit.Button(top, "GuideManual", "手動", () => coordinator.SetPacing(PacingMode.Manual), 20);
            automatic = UiKit.Button(top, "GuideAuto", "自動", () => coordinator.SetPacing(PacingMode.Auto), 20);
            UiKit.Button(top, "GuideClose", "閉じる", coordinator.RequestClose, 20);
            var modes = UiKit.Row(body, "ModeBar", 42);
            guided = UiKit.Button(modes, "GuideGuidedMode", "授業", () => coordinator.SetMode(LearningMode.Guided), 20);
            free = UiKit.Button(modes, "GuideFreeMode", "自由実験", () => coordinator.SetMode(LearningMode.FreeExperiment), 20);
            exercise = UiKit.Button(modes, "GuideExerciseMode", "演習", () => coordinator.SetMode(LearningMode.Exercise), 20);
            heading = UiKit.Label(body, "StepHeading", "", 24, UiKit.TextColor);
            status = UiKit.Label(body, "WaitStatus", "", 20, UiKit.SubTextColor);

            // 小画面でも全部の入力をスクロールで到達可能にする。操作バーは固定。
            var area = UiKit.ScrollColumn(body, "GuidedContent", 10f);
            var modelPanel = UiKit.CreatePanel("ModelCanvas", area, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                blackboardStyle ? new Color(0.05f, 0.22f, 0.19f) : new Color(0.10f, 0.15f, 0.22f));
            UiKit.Height(modelPanel, UiKit.Pick(360f, 240f));
            Model = modelPanel.rectTransform;
            scroll = area.GetComponentInParent<ScrollRect>();
            UiKit.MakeColumn(Model, 5f, 10);
            var explanation = UiKit.PlainColumn(area, "SynchronizedNarration", 5f);
            if (blackboardStyle) explanation.SetAsFirstSibling();
            shortText = UiKit.Label(explanation, "Narration", "", 23, UiKit.TextColor);
            shortText.supportRichText = false;
            var detailRow = UiKit.Row(explanation, "DetailBar", 38);
            details = UiKit.Button(detailRow, "GuideDetail", "詳しい解説", () => { detailOpen = !detailOpen; UpdateDetail(); }, 18);
            detailText = UiKit.Label(explanation, "DetailText", "", 20, UiKit.SubTextColor);
            detailText.supportRichText = false;
            Operations = UiKit.PlainColumn(area, "OperationPanel");
            Assessment = UiKit.PlainColumn(area, "AssessmentPanel");

            errorText = UiKit.Label(body, "GuidedError", "", 19, UiKit.WarningColor);
            errorText.supportRichText = false;
            var controls = UiKit.Row(body, "LearningControlBar", 46);
            back = UiKit.Button(controls, "GuideBack", "前へ", coordinator.Back, 20);
            next = UiKit.Button(controls, "GuideNext", "次へ", coordinator.Next, 20);
            play = UiKit.Button(controls, "GuidePauseResume", "一時停止", coordinator.TogglePause, 20);
            retry = UiKit.Button(controls, "GuideRetry", "再挑戦", coordinator.Retry, 20);
            var returns = UiKit.Row(body, "ReturnOptions", 44);
            restore = UiKit.Button(returns, "GuideRestore", "元の状態に復元して授業へ", coordinator.RestoreAndReturn, 18);
            restart = UiKit.Button(returns, "GuideRestart", "授業を最初から開始", coordinator.RestartFromCurrent, 18);
            returns.gameObject.SetActive(false);
        }

        public RectTransform Model { get; }
        public RectTransform Operations { get; }
        public RectTransform Assessment { get; }

        public void RenderChrome(LearningRunState state, string narration, string detail, string error, bool canReview)
        {
            var frame = state.Frame;
            if (frame == null) return;
            if (!lastFrame.HasValue || !lastFrame.Value.Equals(frame.Token)) { detailOpen = false; lastFrame = frame.Token; }
            var freeMode = state.Mode == LearningMode.FreeExperiment;
            // 次の段階は先頭から見せる。同じ段階の中の描き直しでは、見ている位置を動かさない。
            var place = (frame.StepId, frame.PhaseIndex, frame.RecoveryRef, freeMode);
            if (!lastPlace.HasValue || !lastPlace.Value.Equals(place))
            {
                lastPlace = place;
                scroll.StopMovement();
                scroll.verticalNormalizedPosition = 1f;
            }
            heading.text = freeMode ? "自由実験" : PhaseTitle(frame.Phase);
            status.text = freeMode ? "自由に操作できます。授業に戻るときは状態を確認します。" :
                state.Status == LearningRunStatus.Finished ? "学習完了" :
                state.Status == LearningRunStatus.Reviewing ? "履歴表示（読み取り専用）" :
                state.Status == LearningRunStatus.AwaitingRetry ? "復習が完了しました。再挑戦してください。" :
                state.IsPaused ? "一時停止中 — " + WaitText(frame.PendingConditions) :
                state.Mode == LearningMode.Exercise && (frame.PendingConditions & LearningCondition.AcceptedOperation) != 0 ?
                    "実験操作は授業モードで行ってください。" : WaitText(frame.PendingConditions);
            UiKit.SetWrapped(shortText, freeMode || frame.HideAnswerAids ? "" : narration ?? "");
            shortText.gameObject.SetActive(!freeMode && !frame.HideAnswerAids && !string.IsNullOrEmpty(narration));
            detailValue = freeMode || frame.HideAnswerAids ? null : detail;
            UpdateDetail();
            errorText.gameObject.SetActive(!string.IsNullOrEmpty(error));
            errorText.text = error ?? "";
            UiKit.SetSelected(simulator, state.Presentation == PresentationStyle.Simulator);
            UiKit.SetSelected(blackboard, state.Presentation == PresentationStyle.Blackboard);
            UiKit.SetSelected(manual, state.Pacing == PacingMode.Manual);
            UiKit.SetSelected(automatic, state.Pacing == PacingMode.Auto);
            UiKit.SetSelected(guided, state.Mode == LearningMode.Guided);
            UiKit.SetSelected(free, freeMode);
            UiKit.SetSelected(exercise, state.Mode == LearningMode.Exercise);
            back.interactable = !freeMode && canReview;
            next.interactable = !freeMode && (state.Status == LearningRunStatus.Completed || state.Status == LearningRunStatus.Reviewing) && string.IsNullOrEmpty(error);
            retry.interactable = !freeMode && state.Status == LearningRunStatus.AwaitingRetry && string.IsNullOrEmpty(error);
            play.interactable = !freeMode && state.Status != LearningRunStatus.Finished && state.Status != LearningRunStatus.Reviewing;
            UiKit.SetButtonText(play, state.IsPaused || !string.IsNullOrEmpty(error) ? "再開" : "一時停止");
            restore.transform.parent.gameObject.SetActive(freeMode);
            restart.interactable = freeMode;
        }

        private static string PhaseTitle(LearningPhase phase)
        {
            switch (phase)
            {
                case LearningPhase.Predict: return "予測する";
                case LearningPhase.Act: return "操作・実験";
                case LearningPhase.Reveal: return "結果を確かめる";
                case LearningPhase.Check: return "理解度確認";
                case LearningPhase.Remedy: return "復習";
                default: return "学習";
            }
        }

        private static string WaitText(LearningCondition conditions)
        {
            if (conditions == LearningCondition.None) return "次の段階へ進めます";
            var text = "待機：";
            if ((conditions & LearningCondition.AcceptedOperation) != 0) text += " 指定された操作";
            if ((conditions & LearningCondition.PredictionSubmitted) != 0) text += " 予測の確定";
            if ((conditions & LearningCondition.AnswerSubmitted) != 0) text += " 回答の確定";
            if ((conditions & LearningCondition.AnimationCompleted) != 0) text += " アニメーション完了";
            return text;
        }

        private void UpdateDetail()
        {
            var hasDetail = !string.IsNullOrEmpty(detailValue);
            details.transform.parent.gameObject.SetActive(hasDetail);
            detailText.gameObject.SetActive(hasDetail && detailOpen);
            UiKit.SetWrapped(detailText, hasDetail && detailOpen ? detailValue : "");
            UiKit.SetButtonText(details, detailOpen ? "解説を閉じる" : "詳しい解説");
        }

        public void SetContentVisible(bool visible)
        {
            Model.gameObject.SetActive(visible);
            Operations.gameObject.SetActive(visible);
            Assessment.gameObject.SetActive(visible);
        }

        public void Dispose()
        {
            if (root == null) return;
            root.SetActive(false);
            UnityEngine.Object.Destroy(root);
        }
    }

    public sealed class SimulatorLessonPresenter : GuidedLessonPresenter
    {
        public SimulatorLessonPresenter(Transform parent, GuidedLessonCoordinator coordinator) : base(parent, coordinator, false) { }
    }

    public sealed class BlackboardLessonPresenter : GuidedLessonPresenter
    {
        public BlackboardLessonPresenter(Transform parent, GuidedLessonCoordinator coordinator) : base(parent, coordinator, true) { }
    }
}
