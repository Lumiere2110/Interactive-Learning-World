using System;
using System.Collections.Generic;
using ILW.Learning.Core.Data;

namespace ILW.Learning.Core.Guided
{
    /// <summary>論理状態を保持する。進行はController、計算は各教材の既存エンジンに委ねる。</summary>
    public abstract class GuidedPilotSource<TScenario,TState> where TScenario : class where TState : class
    {
        private readonly Dictionary<LearningSourcePosition,TState> history = new Dictionary<LearningSourcePosition,TState>();
        private readonly Dictionary<string,TState> priorQuestion = new Dictionary<string,TState>(StringComparer.Ordinal);
        private readonly string sourceId;
        private long revision;
        private Guid run;
        private string stepId, recoveryId;
        private int phaseIndex = -1;
        protected GuidedPilotSource(GuidedLessonDefinition definition)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            sourceId = definition.Id.Value + ":" + Guid.NewGuid().ToString("N");
        }
        public GuidedLessonDefinition Definition { get; }
        public LearningSourcePosition Position { get; private set; }
        public TState Current { get; private set; }
        protected void Initialize(TScenario initial)
        {
            var state = Create(initial, null);
            Publish(state, LogicalPosition(state));
        }
        protected abstract TScenario Resolve(string scenarioRef);
        protected abstract bool SelectFinal(string pool, int seed, IEnumerable<string> used, out TScenario scenario);
        protected abstract TState Create(TScenario scenario, GuidedAssessmentDefinition assessment);
        protected abstract TState Operate(TState current, JsonValue operation, out int logicalPosition);
        protected abstract string Fingerprint(TState state);
        protected virtual string QuestionFingerprint(TState state) => Fingerprint(state);
        protected abstract int LogicalPosition(TState state);

        public string InputFingerprint => Fingerprint(Current);
        public bool TryAt(LearningSourcePosition position, out TState state) => history.TryGetValue(position, out state);
        protected void Publish(TState state, int logicalPosition)
        {
            if (state == null || logicalPosition < 0) throw new ArgumentException("教材の論理状態が不正。");
            Current = state;
            Position = new LearningSourcePosition(sourceId, ++revision, logicalPosition);
            history.Add(Position,state);
        }
        public bool TryRestore(LearningSourcePosition position)
        {
            if (position.SourceId != sourceId || !history.TryGetValue(position,out var state)) return false;
            Publish(state, position.Position);
            return true;
        }

        public bool TryPrepare(LearningFrame frame, LearningPhaseDefinition phase, out string reason)
        {
            reason = null;
            if (frame == null || phase == null || frame.IsReviewing || !frame.After.Equals(Position)) { reason = "古い教材フレーム。"; return false; }
            bool newRun = run != frame.RunId;
            bool newStep = newRun || stepId != frame.StepId;
            bool recoveryChanged = newRun || recoveryId != frame.RecoveryRef;
            if (!newStep && !recoveryChanged && phaseIndex == frame.PhaseIndex) return true;
            try
            {
                var assessment = frame.AssessmentRef == null ? null : Definition.Assessments[frame.AssessmentRef];
                TState replacement = null;
                if (assessment?.Visibility == LearningAssessmentVisibility.Final)
                {
                    if (!SelectFinal(assessment.EquivalentPoolRef, unchecked((int)frame.Generation), frame.UsedQuestionFingerprints, out var scenario))
                    { reason = "未出題の同等問題がありません。"; return false; }
                    replacement = Create(scenario, assessment);
                }
                else if (!newRun && assessment != null && recoveryId != null && frame.RecoveryRef == null &&
                         priorQuestion.TryGetValue(assessment.Id,out var previous))
                    replacement = previous;
                else if (assessment?.ScenarioRef != null)
                    replacement = Create(Resolve(assessment.ScenarioRef),assessment);
                else if (newStep || recoveryChanged)
                    replacement = Create(Resolve(frame.ScenarioRef),assessment);

                if (newRun)
                {
                    history.Clear(); priorQuestion.Clear();
                    history[Position] = Current;
                }
                if (replacement != null) Publish(replacement, LogicalPosition(replacement));
                if (assessment != null) priorQuestion[assessment.Id] = Current;
                run = frame.RunId; stepId = frame.StepId; recoveryId = frame.RecoveryRef; phaseIndex = frame.PhaseIndex;
                return true;
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is FormatException || e is KeyNotFoundException)
            { reason = e.Message; return false; }
        }
        public bool TryOperate(LearningFrame frame, LearningPhaseDefinition phase, out string reason)
        {
            reason = null;
            if (frame == null || phase == null || frame.IsReviewing || frame.RunId != run || frame.StepId != stepId ||
                frame.PhaseIndex != phaseIndex || frame.RecoveryRef != recoveryId || !frame.After.Equals(Position) ||
                (frame.PendingConditions & LearningCondition.AcceptedOperation) == 0 || phase.Operation == null)
            { reason = "操作対象のフレームではない。"; return false; }
            try
            {
                var next = Operate(Current,phase.Operation,out var logicalPosition);
                Publish(next,logicalPosition);
                return true;
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException || e is FormatException)
            { reason = e.Message; return false; }
        }
        public LearningQuestion NewQuestion(LearningFrame frame)
        {
            if (frame == null || frame.IsReviewing || !frame.After.Equals(Position) || frame.AssessmentRef == null ||
                (frame.PendingConditions & (LearningCondition.AnswerSubmitted | LearningCondition.PredictionSubmitted)) == 0)
                throw new InvalidOperationException("現在は出題できない。");
            return new LearningQuestion(Guid.NewGuid().ToString("N"), unchecked((int)frame.Generation), QuestionFingerprint(Current));
        }
    }
}
