using System;
using System.Collections.Generic;
using System.Linq;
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
        protected abstract IEnumerable<TScenario> FinalCandidates(string pool);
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

        /// <summary>保存した入力指紋から、教材が許可したシナリオ・操作列だけを再構成する。
        /// 照合失敗時は現在の論理状態を変更しない。復元後のFlow検証も別途必要。</summary>
        public bool TryLoadCheckpoint(LearningCheckpoint saved)
        {
            if (saved == null || !saved.Lesson.Equals(Definition.Id) ||
                !Definition.StepsById.TryGetValue(saved.StepId, out var step) ||
                saved.PhaseIndex < 0 || saved.PhaseIndex >= step.Phases.Count) return false;
            try
            {
                var phase = step.Phases[saved.PhaseIndex];
                var currentAssessment = phase.AssessmentRef == null ? null : Definition.Assessments[phase.AssessmentRef];
                var guided = Create(Resolve(step.ScenarioRef),null);
                var candidates = new List<TState>();
                // 過去の確定した操作を、同じデータと既存計算から再構成。
                for (int i=0;i<=saved.PhaseIndex;i++)
                {
                    var p=step.Phases[i];
                    var a=p.AssessmentRef==null?null:Definition.Assessments[p.AssessmentRef];
                    if (a?.Visibility==LearningAssessmentVisibility.Final)
                    {
                        if (i!=saved.PhaseIndex) return false; // 試験教材は最終評価ごとに独立のステップ
                        candidates.AddRange(FinalCandidates(a.EquivalentPoolRef).Select(x=>Create(x,a)));
                        break;
                    }
                    if (a?.ScenarioRef!=null) guided=Create(Resolve(a.ScenarioRef),a);
                    if (p.Operation!=null && (i<saved.PhaseIndex ||
                        (saved.Pending & LearningCondition.AcceptedOperation)==0))
                        guided=Operate(guided,p.Operation,out _);
                    if (i==saved.PhaseIndex) candidates.Add(guided);
                }
                TState prior = currentAssessment?.Visibility==LearningAssessmentVisibility.Guided ? guided : null;
                if (saved.RecoveryRef!=null && saved.PhasePrepared)
                {
                    if (!Definition.Recoveries.TryGetValue(saved.RecoveryRef,out var recovery) || recovery.Phase.Operation!=null)
                        return false;
                    candidates.Clear();
                    candidates.Add(Create(Resolve(recovery.ScenarioRef),null));
                }
                var match=candidates.FirstOrDefault(x=>LogicalPosition(x)==saved.Source.Position &&
                    string.Equals(Fingerprint(x),saved.InputFingerprint,StringComparison.Ordinal) &&
                    (saved.Question==null || string.Equals(QuestionFingerprint(x),saved.Question.Fingerprint,StringComparison.Ordinal)));
                if(match==null) return false;
                history.Clear(); priorQuestion.Clear();
                if(prior!=null && currentAssessment!=null) priorQuestion[currentAssessment.Id]=prior;
                Publish(match,saved.Source.Position);
                run=saved.RunId; stepId=saved.StepId;
                phaseIndex=saved.PhasePrepared?saved.PhaseIndex:-1;
                recoveryId=saved.PhasePrepared?saved.RecoveryRef:null;
                return true;
            }
            catch(Exception e) when(e is ArgumentException || e is InvalidOperationException || e is FormatException || e is KeyNotFoundException)
            { return false; }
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
