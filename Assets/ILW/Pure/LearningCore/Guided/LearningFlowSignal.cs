using System;

namespace ILW.Learning.Core.Guided
{
    /// <summary>教材エンジンの論理位置。SourceId は Trace 等の識別子、Revision はその版。</summary>
    public readonly struct LearningSourcePosition : IEquatable<LearningSourcePosition>
    {
        public LearningSourcePosition(string sourceId, long revision, int position)
        {
            if (string.IsNullOrWhiteSpace(sourceId)) throw new ArgumentException("識別子が空。", nameof(sourceId));
            if (revision < 0 || position < 0) throw new ArgumentOutOfRangeException(nameof(revision));
            SourceId = sourceId; Revision = revision; Position = position;
        }
        public string SourceId { get; }
        public long Revision { get; }
        public int Position { get; }
        public bool IsValid => !string.IsNullOrWhiteSpace(SourceId) && Revision >= 0 && Position >= 0;
        public bool Equals(LearningSourcePosition other) =>
            SourceId == other.SourceId && Revision == other.Revision && Position == other.Position;
        public override bool Equals(object obj) => obj is LearningSourcePosition p && Equals(p);
        public override int GetHashCode() => (SourceId?.GetHashCode() ?? 0) ^ Revision.GetHashCode() ^ Position;
    }

    /// <summary>発行時のフレームにイベントを結び付け、旧通知を受け入れない。</summary>
    public readonly struct LearningFrameToken : IEquatable<LearningFrameToken>
    {
        internal LearningFrameToken(Guid runId, string stepId, LearningPhase phase, long generation, LearningSourcePosition source)
        {
            RunId = runId; StepId = stepId; Phase = phase; Generation = generation; Source = source;
        }
        public Guid RunId { get; }
        public string StepId { get; }
        public LearningPhase Phase { get; }
        public long Generation { get; }
        public LearningSourcePosition Source { get; }
        public bool Equals(LearningFrameToken other) => RunId == other.RunId && StepId == other.StepId &&
            Phase == other.Phase && Generation == other.Generation && Source.Equals(other.Source);
        public override bool Equals(object obj) => obj is LearningFrameToken t && Equals(t);
        public override int GetHashCode() => RunId.GetHashCode() ^ Generation.GetHashCode() ^ Source.GetHashCode();
    }

    public sealed class LearningQuestion
    {
        public LearningQuestion(string instanceId, int seed, string fingerprint)
        {
            if (string.IsNullOrWhiteSpace(instanceId)) throw new ArgumentException("出題IDが空。", nameof(instanceId));
            if (string.IsNullOrWhiteSpace(fingerprint)) throw new ArgumentException("問題の入力指紋が空。", nameof(fingerprint));
            InstanceId = instanceId; Seed = seed; Fingerprint = fingerprint;
        }
        public string InstanceId { get; }
        public int Seed { get; }
        public string Fingerprint { get; }
    }

    public enum LearningSignalKind
    {
        AcceptedOperation, QuestionReady, PredictionSubmitted, AnswerSubmitted, AnimationCompleted, AnimationFailed, HintShown
    }

    /// <summary>UIではなく、受理されたモデル操作・純C#採点等から通知する。</summary>
    public sealed class LearningFlowSignal
    {
        private LearningFlowSignal(LearningFrameToken token, LearningSignalKind kind, LearningSourcePosition? after = null,
            LearningQuestion question = null, string instanceId = null, bool? correct = null, string mistakeId = null,
            int hintNumber = 0, string error = null)
        {
            Token = token; Kind = kind; After = after; Question = question; InstanceId = instanceId;
            Correct = correct; MistakeId = mistakeId; HintNumber = hintNumber; Error = error;
        }
        public LearningFrameToken Token { get; }
        public LearningSignalKind Kind { get; }
        public LearningSourcePosition? After { get; }
        public LearningQuestion Question { get; }
        public string InstanceId { get; }
        public bool? Correct { get; }
        public string MistakeId { get; }
        public int HintNumber { get; }
        public string Error { get; }

        public static LearningFlowSignal OperationAccepted(LearningFrameToken token, LearningSourcePosition after) =>
            new LearningFlowSignal(token, LearningSignalKind.AcceptedOperation, after: after);
        public static LearningFlowSignal QuestionReady(LearningFrameToken token, LearningQuestion question) =>
            new LearningFlowSignal(token, LearningSignalKind.QuestionReady, question: question);
        public static LearningFlowSignal Prediction(LearningFrameToken token, string instanceId, bool correct, string mistakeId = null) =>
            new LearningFlowSignal(token, LearningSignalKind.PredictionSubmitted, instanceId: instanceId, correct: correct, mistakeId: mistakeId);
        public static LearningFlowSignal Answer(LearningFrameToken token, string instanceId, bool correct, string mistakeId = null) =>
            new LearningFlowSignal(token, LearningSignalKind.AnswerSubmitted, instanceId: instanceId, correct: correct, mistakeId: mistakeId);
        public static LearningFlowSignal AnimationCompleted(LearningFrameToken token) =>
            new LearningFlowSignal(token, LearningSignalKind.AnimationCompleted);
        public static LearningFlowSignal AnimationFailed(LearningFrameToken token, string reason) =>
            new LearningFlowSignal(token, LearningSignalKind.AnimationFailed, error: reason);
        public static LearningFlowSignal HintShown(LearningFrameToken token, int number) =>
            new LearningFlowSignal(token, LearningSignalKind.HintShown, hintNumber: number);
    }

    public readonly struct LearningSignalResult
    {
        internal LearningSignalResult(bool accepted, bool firstAnswer, string reason)
        { Accepted = accepted; FirstAnswer = firstAnswer; Reason = reason; }
        public bool Accepted { get; }
        // 同一runの評価単位の初回だけ true。保存や既存成績への接続は後続Phase。
        public bool FirstAnswer { get; }
        public string Reason { get; }
    }
}
