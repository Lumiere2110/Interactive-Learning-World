using System;
using ILW.Learning.Core.Guided;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI.Guided
{
    public readonly struct GuidedChromeMeta
    {
        public GuidedChromeMeta(int stepNumber, int totalSteps, float animationSpeed)
        {
            StepNumber = stepNumber;
            TotalSteps = totalSteps;
            AnimationSpeed = animationSpeed > 0f ? animationSpeed : 1f;
        }
        public int StepNumber { get; }
        public int TotalSteps { get; }
        public float AnimationSpeed { get; }
    }

    public interface ILearningPresenter : IDisposable
    {
        RectTransform Model { get; }
        RectTransform Operations { get; }
        RectTransform Assessment { get; }
        void RenderChrome(LearningRunState state, string narration, string detail, string error, bool canReview);
        void SetContentVisible(bool visible);
    }

    /// <summary>両形式で同じ操作・学習状態を投影する。シミュレーター（実験室）と黒板授業（板書）で視覚と解説配置を明確に差別化する。</summary>
    public abstract class GuidedLessonPresenter : ILearningPresenter
    {
        private static readonly Color ChalkCream = new Color(0.96f, 0.94f, 0.86f, 1f);
        private static readonly Color ChalkGold = new Color(0.96f, 0.85f, 0.52f, 1f);
        private static readonly Color ChalkRailColor = new Color(0.47f, 0.34f, 0.21f, 1f);
        private static readonly Color LabAccentColor = new Color(0.24f, 0.62f, 0.90f, 1f);

        private readonly bool blackboard;
        private readonly GameObject root;
        private readonly Text status, shortText, detailText, errorText, heading, actionGuide, narrationCaption;
        private readonly GameObject actionGuideCard, narrationCard, detailCard;
        private readonly RectTransform progressFill;
        private readonly Button back, next, play, retry, details, simulator, blackboardBtn, manual, automatic,
            guided, free, exercise, restore, restart, speedSlow, speedNormal, speedFast;
        private string detailValue;
        private bool detailOpen;
        private LearningFrameToken? lastFrame;
        private readonly ScrollRect scroll;
        private (string step, int phase, string recovery, bool free)? lastPlace;
        private GuidedChromeMeta chromeMeta = new GuidedChromeMeta(0, 0, 1f);

        protected GuidedLessonPresenter(Transform parent, GuidedLessonCoordinator coordinator, bool blackboardStyle)
        {
            blackboard = blackboardStyle;
            bool compact = UiKit.SmallScreen;
            var rootBg = blackboardStyle ? new Color(0.04f, 0.12f, 0.10f, 1f) : new Color(0.07f, 0.10f, 0.15f, 1f);
            var panel = UiKit.CreatePanel(blackboardStyle ? "BlackboardPresenter" : "SimulatorPresenter", parent,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, rootBg);
            root = panel.gameObject;
            var body = panel.rectTransform;
            UiKit.MakeColumn(body, UiKit.Pick(5f, 3f), UiKit.Pick(8, 5));

            // 上段：表示形式・進行モード・閉じる
            var top = UiKit.Row(body, "FormatBar", UiKit.Pick(42, 34));
            int topFont = UiKit.Pick(18, 15);
            simulator = UiKit.Button(top, "GuideSimulator", compact ? "シミュ" : "シミュレーター",
                () => coordinator.SetPresentation(PresentationStyle.Simulator), topFont);
            blackboardBtn = UiKit.Button(top, "GuideBlackboard", compact ? "黒板" : "黒板授業",
                () => coordinator.SetPresentation(PresentationStyle.Blackboard), topFont);
            manual = UiKit.Button(top, "GuideManual", "手動", () => coordinator.SetPacing(PacingMode.Manual), topFont);
            automatic = UiKit.Button(top, "GuideAuto", "自動", () => coordinator.SetPacing(PacingMode.Auto), topFont);
            UiKit.Button(top, "GuideClose", "閉じる", coordinator.RequestClose, topFont);

            // 中段：学習モード・再生速度
            var modes = UiKit.Row(body, "ModeBar", UiKit.Pick(38, 32));
            int modeFont = UiKit.Pick(17, 14);
            guided = UiKit.Button(modes, "GuideGuidedMode", "授業", () => coordinator.SetMode(LearningMode.Guided), modeFont);
            free = UiKit.Button(modes, "GuideFreeMode", compact ? "自由" : "自由実験", () => coordinator.SetMode(LearningMode.FreeExperiment), modeFont);
            exercise = UiKit.Button(modes, "GuideExerciseMode", "演習", () => coordinator.SetMode(LearningMode.Exercise), modeFont);
            speedSlow = UiKit.Button(modes, "GuideSpeedSlow", compact ? "0.5x" : "速度 0.5x", () => coordinator.SetAnimationSpeed(0.5f), modeFont);
            speedNormal = UiKit.Button(modes, "GuideSpeedNormal", compact ? "1x" : "速度 1x", () => coordinator.SetAnimationSpeed(1f), modeFont);
            speedFast = UiKit.Button(modes, "GuideSpeedFast", compact ? "2x" : "速度 2x", () => coordinator.SetAnimationSpeed(2f), modeFont);

            // 標準進捗ヘッダー（ステップ進捗＋形式バッジ＋進捗バー）
            var headerRow = UiKit.Row(body, "ProgressHeader", UiKit.Pick(32, 26));
            heading = UiKit.Label(headerRow, "StepHeading", "", UiKit.Pick(21, 17), blackboardStyle ? ChalkCream : UiKit.TextColor);
            heading.supportRichText = false;
            var styleBadge = UiKit.CreatePanel("StyleBadge", headerRow, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                blackboardStyle ? new Color(0.11f, 0.34f, 0.27f, 1f) : new Color(0.14f, 0.25f, 0.38f, 1f));
            var badgeLe = styleBadge.gameObject.AddComponent<LayoutElement>();
            badgeLe.minWidth = UiKit.Pick(145f, 92f);
            badgeLe.preferredWidth = UiKit.Pick(165f, 102f);
            badgeLe.flexibleWidth = 0f;
            var badgeText = UiKit.CreateText("StyleBadgeText", styleBadge.transform,
                blackboardStyle ? (compact ? "黒板" : "黒板授業（板書）") : (compact ? "実験" : "シミュレーター"),
                UiKit.Pick(15, 13), blackboardStyle ? ChalkGold : new Color(0.75f, 0.90f, 1f, 1f),
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(4, 0), new Vector2(-4, 0));
            badgeText.supportRichText = false;

            var track = UiKit.CreatePanel("StepProgressTrack", body, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                blackboardStyle ? new Color(0.08f, 0.22f, 0.18f, 1f) : new Color(0.13f, 0.18f, 0.26f, 1f));
            UiKit.Height(track, UiKit.Pick(6f, 4f));
            var fillImg = UiKit.CreatePanel("StepProgressFill", track.transform, Vector2.zero, new Vector2(0f, 1f),
                Vector2.zero, Vector2.zero, blackboardStyle ? ChalkGold : LabAccentColor);
            progressFill = fillImg.rectTransform;

            // 標準操作ガイド（いまやること＋状態表示）
            var guidePanel = UiKit.CreatePanel("ActionGuideCard", body, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                blackboardStyle ? new Color(0.09f, 0.26f, 0.21f, 0.96f) : new Color(0.11f, 0.18f, 0.28f, 0.96f));
            actionGuideCard = guidePanel.gameObject;
            UiKit.MakeColumn(guidePanel.rectTransform, 2f, UiKit.Pick(6, 4));
            actionGuide = UiKit.Label(guidePanel.transform, "ActionGuideText", "", UiKit.Pick(17, 14),
                blackboardStyle ? ChalkGold : new Color(0.68f, 0.90f, 1f, 1f));
            actionGuide.supportRichText = false;
            status = UiKit.Label(guidePanel.transform, "WaitStatus", "", UiKit.Pick(15, 13), UiKit.SubTextColor);
            status.supportRichText = false;

            // 小画面でも全部の入力をスクロールで到達可能にする。操作バーは固定。
            var area = UiKit.ScrollColumn(body, "GuidedContent", UiKit.Pick(8f, 5f));
            var modelPanel = UiKit.CreatePanel("ModelCanvas", area, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                blackboardStyle ? new Color(0.05f, 0.22f, 0.18f, 1f) : new Color(0.10f, 0.15f, 0.22f, 1f));
            UiKit.MakeColumn(modelPanel.rectTransform, 0f, 0);
            var modelContent = UiKit.CreateRect("ModelContent", modelPanel.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.MakeColumn(modelContent, UiKit.Pick(5f, 3f), UiKit.Pick(10, 6));
            UiKit.Height(modelContent, UiKit.Pick(360f, 195f));
            // 形式ごとの枠アクセント（Clear(c.Model) の影響を受けない ModelCanvas 直下に配置）
            var accent = UiKit.CreatePanel(blackboardStyle ? "ChalkRail" : "LabAccentRail", modelPanel.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                blackboardStyle ? ChalkRailColor : LabAccentColor);
            accent.raycastTarget = false;
            UiKit.Height(accent, blackboardStyle ? 5f : 3f);
            if (!blackboardStyle) accent.rectTransform.SetAsFirstSibling();

            Model = modelContent;
            scroll = area.GetComponentInParent<ScrollRect>();

            // 同期解説カード（黒板形式では上段に板書として配置、シミュレーター形式ではモデル直下に配置）
            var narPanel = UiKit.CreatePanel("SynchronizedNarration", area, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                blackboardStyle ? new Color(0.07f, 0.26f, 0.21f, 0.98f) : new Color(0.11f, 0.17f, 0.25f, 0.96f));
            narrationCard = narPanel.gameObject;
            var explanation = narPanel.rectTransform;
            UiKit.MakeColumn(explanation, UiKit.Pick(5f, 3f), UiKit.Pick(9, 6));
            if (blackboardStyle) explanation.SetAsFirstSibling();

            narrationCaption = UiKit.Label(explanation, "NarrationHeader",
                blackboardStyle ? "板書メモ（ポイント整理）" : "観察ポイント",
                UiKit.Pick(15, 13), blackboardStyle ? ChalkGold : new Color(0.56f, 0.84f, 1f, 1f));
            narrationCaption.supportRichText = false;
            shortText = UiKit.Label(explanation, "Narration", "", UiKit.Pick(21, 17), blackboardStyle ? ChalkCream : UiKit.TextColor);
            shortText.supportRichText = false;

            var detailRow = UiKit.Row(explanation, "DetailBar", UiKit.Pick(36, 30));
            details = UiKit.Button(detailRow, "GuideDetail", "詳しい解説を見る", () => { detailOpen = !detailOpen; UpdateDetail(); }, UiKit.Pick(17, 14));
            var detailBox = UiKit.CreatePanel("DetailCard", explanation, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                blackboardStyle ? new Color(0.05f, 0.20f, 0.16f, 1f) : new Color(0.08f, 0.12f, 0.19f, 1f));
            detailCard = detailBox.gameObject;
            UiKit.MakeColumn(detailBox.rectTransform, 2f, UiKit.Pick(8, 5));
            detailText = UiKit.Label(detailBox.transform, "DetailText", "", UiKit.Pick(18, 15), blackboardStyle ? ChalkCream : UiKit.SubTextColor);
            detailText.supportRichText = false;

            Operations = UiKit.PlainColumn(area, "OperationPanel");
            Assessment = UiKit.PlainColumn(area, "AssessmentPanel");

            errorText = UiKit.Label(body, "GuidedError", "", UiKit.Pick(18, 15), UiKit.WarningColor);
            errorText.supportRichText = false;

            var controls = UiKit.Row(body, "LearningControlBar", UiKit.Pick(44, 36));
            int ctrlFont = UiKit.Pick(19, 16);
            back = UiKit.Button(controls, "GuideBack", "前へ", coordinator.Back, ctrlFont);
            next = UiKit.Button(controls, "GuideNext", "次へ", coordinator.Next, ctrlFont);
            play = UiKit.Button(controls, "GuidePauseResume", "一時停止", coordinator.TogglePause, ctrlFont);
            retry = UiKit.Button(controls, "GuideRetry", "再挑戦", coordinator.Retry, ctrlFont);
            var returns = UiKit.Row(body, "ReturnOptions", UiKit.Pick(42, 34));
            restore = UiKit.Button(returns, "GuideRestore", compact ? "元に戻して授業へ" : "元の状態に復元して授業へ",
                coordinator.RestoreAndReturn, UiKit.Pick(17, 14));
            restart = UiKit.Button(returns, "GuideRestart", compact ? "最初から開始" : "授業を最初から開始",
                coordinator.RestartFromCurrent, UiKit.Pick(17, 14));
            returns.gameObject.SetActive(false);
        }

        public RectTransform Model { get; }
        public RectTransform Operations { get; }
        public RectTransform Assessment { get; }

        /// <summary>小画面で操作を待つ間は、操作ボタンをスクロールの外（下の操作バーのすぐ上）に固定して、必ず見えるようにする。</summary>
        private void PinOperations(bool waiting)
        {
            bool pin = UiKit.SmallScreen && waiting;
            Transform home = pin ? errorText.transform.parent : Assessment.parent;
            if (Operations.parent == home) return;
            Operations.SetParent(home, false);
            Operations.SetSiblingIndex((pin ? errorText.transform : Assessment).GetSiblingIndex());
        }

        public void SetChromeMeta(GuidedChromeMeta meta) => chromeMeta = meta;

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

            PinOperations(!freeMode && (frame.PendingConditions & LearningCondition.AcceptedOperation) != 0);

            // 標準進捗ヘッダーと進捗バー
            string stepPrefix = chromeMeta.StepNumber > 0 && chromeMeta.TotalSteps > 0
                ? "ステップ " + chromeMeta.StepNumber + "/" + chromeMeta.TotalSteps + " ・ " : "";
            heading.text = freeMode ? "自由実験モード" :
                state.Status == LearningRunStatus.Finished ? stepPrefix + "学習完了" :
                stepPrefix + PhaseTitle(frame.Phase);
            float ratio = state.Status == LearningRunStatus.Finished ? 1f :
                chromeMeta.TotalSteps > 0 && chromeMeta.StepNumber > 0
                    ? Mathf.Clamp01((float)chromeMeta.StepNumber / chromeMeta.TotalSteps) : 0f;
            progressFill.anchorMax = new Vector2(ratio, 1f);

            // 標準操作ガイドと状態
            actionGuide.text = ActionGuide(state, freeMode);
            status.text = freeMode ? "自由に操作できます。授業に戻るときは状態を確認します。" :
                state.Status == LearningRunStatus.Finished ? "学習完了" :
                state.Status == LearningRunStatus.Reviewing ? "履歴表示（読み取り専用）" :
                state.Status == LearningRunStatus.AwaitingRetry ? "復習が完了しました。再挑戦してください。" :
                state.IsPaused ? "一時停止中 — " + WaitText(frame.PendingConditions) :
                state.Mode == LearningMode.Exercise && (frame.PendingConditions & LearningCondition.AcceptedOperation) != 0 ?
                    "実験操作は授業モードで行ってください。" : WaitText(frame.PendingConditions);

            // 小画面では、操作ガイドと同じ内容の行を省いて、図と問題の場所を広げる。
            status.gameObject.SetActive(!UiKit.SmallScreen || state.IsPaused || state.Mode == LearningMode.Exercise);

            bool showNarration = !freeMode && !frame.HideAnswerAids && !string.IsNullOrEmpty(narration);
            UiKit.SetWrapped(shortText, showNarration ? narration : "");
            shortText.gameObject.SetActive(showNarration);
            detailValue = freeMode || frame.HideAnswerAids ? null : detail;
            UpdateDetail();
            narrationCard.SetActive(showNarration || !string.IsNullOrEmpty(detailValue));
            narrationCaption.gameObject.SetActive(showNarration);

            errorText.gameObject.SetActive(!string.IsNullOrEmpty(error));
            errorText.text = error ?? "";

            UiKit.SetSelected(simulator, state.Presentation == PresentationStyle.Simulator);
            UiKit.SetSelected(blackboardBtn, state.Presentation == PresentationStyle.Blackboard);
            UiKit.SetSelected(manual, state.Pacing == PacingMode.Manual);
            UiKit.SetSelected(automatic, state.Pacing == PacingMode.Auto);
            UiKit.SetSelected(guided, state.Mode == LearningMode.Guided);
            UiKit.SetSelected(free, freeMode);
            UiKit.SetSelected(exercise, state.Mode == LearningMode.Exercise);
            UiKit.SetSelected(speedSlow, chromeMeta.AnimationSpeed < 0.75f);
            UiKit.SetSelected(speedNormal, chromeMeta.AnimationSpeed >= 0.75f && chromeMeta.AnimationSpeed < 1.5f);
            UiKit.SetSelected(speedFast, chromeMeta.AnimationSpeed >= 1.5f);

            back.interactable = !freeMode && canReview;
            next.interactable = !freeMode && (state.Status == LearningRunStatus.Completed || state.Status == LearningRunStatus.Reviewing) && string.IsNullOrEmpty(error);
            retry.interactable = !freeMode && state.Status == LearningRunStatus.AwaitingRetry && string.IsNullOrEmpty(error);
            play.interactable = !freeMode && state.Status != LearningRunStatus.Finished && state.Status != LearningRunStatus.Reviewing;
            UiKit.SetButtonText(play, state.IsPaused || !string.IsNullOrEmpty(error) ? "再開" : "一時停止");
            restore.transform.parent.gameObject.SetActive(freeMode);
            restart.interactable = freeMode;
        }

        private static string ActionGuide(LearningRunState state, bool freeMode)
        {
            if (freeMode) return "いまやること：パラメータを自由に変えて実験しましょう（下のボタンで授業へ戻れます）";
            if (state.Status == LearningRunStatus.Finished) return "学習完了：すべての段階を終えました。「前へ」で復習できます。";
            if (state.Status == LearningRunStatus.Reviewing) return "振り返り中：過去の段階を確認しています。「次へ」で現在位置へ戻ります。";
            if (state.Status == LearningRunStatus.AwaitingRetry) return "いまやること：復習のポイントを確認したら「再挑戦」を押しましょう。";
            if (state.IsPaused) return "一時停止中：「再開」を押すと進行を続けられます。";
            var c = state.Frame.PendingConditions;
            if ((c & LearningCondition.AcceptedOperation) != 0)
                return state.Mode == LearningMode.Exercise
                    ? "案内：実験操作を行うには上の「授業」モードへ切り替えてください。"
                    : "いまやること：下の実行ボタンを押して変化を観察しましょう。";
            if ((c & LearningCondition.PredictionSubmitted) != 0)
                return UiKit.SmallScreen
                    ? "いまやること：結果を予測して選ぶ（下へスクロール）"
                    : "いまやること：実験の前に結果を予測して選びましょう。";
            if ((c & LearningCondition.AnswerSubmitted) != 0)
                return state.Frame.HideAnswerAids
                    ? (UiKit.SmallScreen ? "最終確認（ヒントなし）：考えて回答を確定（下へスクロール）" : "最終確認（ヒントなし）：図と条件から自分で考えて回答を確定しましょう。")
                    : (UiKit.SmallScreen ? "いまやること：問題に回答して確定（下へスクロール）" : "いまやること：問題に回答して確定しましょう（迷ったらヒントも使えます）。");
            if ((c & LearningCondition.AnimationCompleted) != 0)
                return "観察中：アニメーションの変化を確認しましょう（右上で再生速度を変更できます）。";
            return state.Pacing == PacingMode.Auto
                ? "自動進行中：まもなく次の段階へ進みます。じっくり見るときは「一時停止」を押しましょう。"
                : "準備完了：結果を確認したら下の「次へ」を押しましょう。";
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
            detailCard.SetActive(hasDetail && detailOpen);
            detailText.gameObject.SetActive(hasDetail && detailOpen);
            UiKit.SetWrapped(detailText, hasDetail && detailOpen ? detailValue : "");
            UiKit.SetButtonText(details, detailOpen ? "詳しい解説を閉じる" : "詳しい解説を見る");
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
