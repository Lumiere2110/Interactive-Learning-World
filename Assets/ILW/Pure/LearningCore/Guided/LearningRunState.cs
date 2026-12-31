using System;

namespace ILW.Learning.Core.Guided
{
    public enum LearningRunStatus { Ready, AwaitingCondition, Completed, AwaitingRetry, Finished, Reviewing }

    public sealed class LearningAssessmentState
    {
        internal LearningAssessmentState(int attempts, bool? firstTryCorrect, bool eventuallyCorrect, int hintsShown)
        { AttemptCount = attempts; FirstTryCorrect = firstTryCorrect; EventuallyCorrect = eventuallyCorrect; HintsShown = hintsShown; }

        public int AttemptCount { get; }
        public bool? FirstTryCorrect { get; }
        public bool EventuallyCorrect { get; }
        public int HintsShown { get; }
    }

    /// <summary>Controller の読み取り専用投影。表示形式を変えても正本は同じ。</summary>
    public sealed class LearningRunState
    {
        internal LearningRunState(Guid runId, LearningFrame frame, LearningSourcePosition liveSource, LearningRunStatus status,
            LearningMode mode, PresentationStyle style, PacingMode pacing, bool paused, LearningQuestion question,
            LearningAssessmentState assessment, string failure)
        {
            RunId = runId; Frame = frame; LiveSource = liveSource; Status = status;
            Mode = mode; Presentation = style; Pacing = pacing; IsPaused = paused;
            Question = question; Assessment = assessment; Failure = failure;
        }
        public Guid RunId { get; }
        public LearningFrame Frame { get; }
        public LearningSourcePosition LiveSource { get; }
        public LearningRunStatus Status { get; }
        public LearningMode Mode { get; }
        public PresentationStyle Presentation { get; }
        public PacingMode Pacing { get; }
        public bool IsPaused { get; }
        public LearningQuestion Question { get; }
        public LearningAssessmentState Assessment { get; }
        public string Failure { get; }
    }
}
