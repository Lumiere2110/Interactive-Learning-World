using System;
using System.Collections.Generic;
using ILW.Learning.Core.Guided;
using UnityEngine;

namespace ILW.LearningUI.Guided
{
    /// <summary>
    /// 教材固有の計算結果・操作・出題を既存エンジンに接続する。
    /// Presenter は計算・採点しない。UI 操作を受理した後の Position と発行時の Token を通知する。
    /// 履歴の表示や形式の切替では計算、採点、シナリオの再適用をしてはならない。
    /// </summary>
    public interface ILearningSourceAdapter : IDisposable
    {
        LearningSourcePosition Position { get; }
        // 新しい論理段階に一度だけ呼ぶ。シナリオが変わる場合は既存の受理APIを用いる。
        bool TryEnterPhase(LearningFrame frame, LearningPhaseDefinition phase, out string reason);
        IDictionary<string, string> NarrationArguments(LearningFrame frame);
        // Render はモデルの値を変更せず、実際の表示・操作部品を構成する。
        // FreeExperiment では Position の現在値を表示し、通常の操作を許可する。
        LearningProjection Render(LearningRenderContext context);
        // 呼出元は Coordinator 一つだけ。終了は時間切れではなく必ず Signal で通知する。
        void TickAnimation(float deltaTime);
        void SetAnimationPaused(bool paused);
        // 明示的な復元操作。元の入力と論理位置を復元できた場合だけtrue。Revisionは単調増加でよい。失敗時に状態を壊さない。
        bool TryRestore(LearningSourcePosition position, out string reason);
    }

    /// <summary>演出中に図を描き直す教材が、描き直した後の強調対象を渡す。</summary>
    public interface ILearningFocusSource
    {
        IReadOnlyDictionary<string, RectTransform> FocusTargets { get; }
    }

    public sealed class LearningRenderContext
    {
        internal LearningRenderContext(LearningRunState state, RectTransform model, RectTransform operations,
            RectTransform assessment, Action<LearningFlowSignal> emit, LearningAssessmentKey? assessmentKey,
            Action<LearningAssessmentKey> predictionVerified)
        {
            State = state; Model = model; Operations = operations; Assessment = assessment; Emit = emit;
            AssessmentKey = assessmentKey; PredictionVerified = predictionVerified;
        }

        public LearningRunState State { get; }
        public LearningFrame Frame => State.Frame;
        public RectTransform Model { get; }
        public RectTransform Operations { get; }
        public RectTransform Assessment { get; }
        public Action<LearningFlowSignal> Emit { get; }
        public LearningAssessmentKey? AssessmentKey { get; }
        // 予測の結果を実験で確認したRevealでだけ呼ぶ。提出時には呼ばない。
        public Action<LearningAssessmentKey> PredictionVerified { get; }
        public bool ReadOnly => State.Frame.IsReviewing || State.Status == LearningRunStatus.Finished;
        public bool AllowsGuidedOperation => !ReadOnly && State.Mode == LearningMode.Guided &&
            (Frame.PendingConditions & LearningCondition.AcceptedOperation) != 0;
        public bool AllowsFreeOperation => State.Mode == LearningMode.FreeExperiment;
        public bool AllowsAnswer => !ReadOnly && State.Mode != LearningMode.FreeExperiment &&
            (Frame.PendingConditions & (LearningCondition.PredictionSubmitted | LearningCondition.AnswerSubmitted)) != 0;
        // 最終確認だけでなく、予測前および中間 Check の回答待機中も答え要素を非表示にする共通判定。
        public bool ShouldMaskSolution => !AllowsFreeOperation && (Frame.HideAnswerAids ||
            (Frame.Phase == LearningPhase.Predict && (Frame.PendingConditions & LearningCondition.PredictionSubmitted) != 0) ||
            (Frame.Phase == LearningPhase.Check && (Frame.PendingConditions & LearningCondition.AnswerSubmitted) != 0));
    }

    public sealed class LearningProjection
    {
        public LearningProjection(IReadOnlyDictionary<string, RectTransform> focusTargets, bool finalMaskApplied)
        {
            FocusTargets = focusTargets ?? throw new ArgumentNullException(nameof(focusTargets));
            FinalMaskApplied = finalMaskApplied;
        }
        // 最終問題では、必要な入力情報は残し答え・解説・ヒントを除いた投影だけ true とする。
        public bool FinalMaskApplied { get; }
        public IReadOnlyDictionary<string, RectTransform> FocusTargets { get; }
    }
}
