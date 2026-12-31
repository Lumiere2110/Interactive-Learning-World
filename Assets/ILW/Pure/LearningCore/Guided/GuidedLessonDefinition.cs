using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using ILW.Learning.Core.Data;

namespace ILW.Learning.Core.Guided
{
    public enum LearningMode { Guided, FreeExperiment, Exercise }
    public enum PresentationStyle { Simulator, Blackboard }
    public enum PacingMode { Manual, Auto }
    public enum LearningPhase { Predict, Act, Reveal, Check, Remedy }
    public enum LearningAssessmentVisibility { Guided, Final }

    [Flags]
    public enum LearningCondition
    {
        None = 0, AcceptedOperation = 1, PredictionSubmitted = 2,
        AnswerSubmitted = 4, AnimationCompleted = 8
    }

    /// <summary>ガイドの不変定義。教材固有の計算や採点は知らない。</summary>
    public sealed class GuidedLessonDefinition
    {
        public const int Format = 1;

        internal GuidedLessonDefinition(LessonId id, string startStepId, IEnumerable<LearningStepDefinition> steps,
            IDictionary<string, JsonValue> scenarios, IDictionary<string, GuidedAssessmentDefinition> assessments,
            IDictionary<string, GuidedRecoveryDefinition> recoveries, IDictionary<string, JsonValue> equivalentPools)
        {
            Id = id;
            StartStepId = startStepId;
            Steps = steps.ToList().AsReadOnly();
            StepsById = Freeze(Steps.ToDictionary(s => s.Id, StringComparer.Ordinal));
            Scenarios = Freeze(scenarios);
            Assessments = Freeze(assessments);
            Recoveries = Freeze(recoveries);
            EquivalentPools = Freeze(equivalentPools);
        }

        public LessonId Id { get; }
        public string StartStepId { get; }
        public IReadOnlyList<LearningStepDefinition> Steps { get; }
        public IReadOnlyDictionary<string, LearningStepDefinition> StepsById { get; }
        // シナリオと同等問題プールの内容は、対応するアダプターが検証する。
        public IReadOnlyDictionary<string, JsonValue> Scenarios { get; }
        public IReadOnlyDictionary<string, GuidedAssessmentDefinition> Assessments { get; }
        public IReadOnlyDictionary<string, GuidedRecoveryDefinition> Recoveries { get; }
        public IReadOnlyDictionary<string, JsonValue> EquivalentPools { get; }

        internal static IReadOnlyDictionary<string, T> Freeze<T>(IDictionary<string, T> values) =>
            new ReadOnlyDictionary<string, T>(new Dictionary<string, T>(values, StringComparer.Ordinal));
    }

    public sealed class GuidedAssessmentDefinition
    {
        internal GuidedAssessmentDefinition(string id, string evaluatorId, string scenarioRef, string kindId,
            string questionGroupId, string inputFormat, string seedPolicy, LearningAssessmentVisibility visibility,
            IDictionary<string, string> recoveryRefs, string equivalentPoolRef)
        {
            Id = id; EvaluatorId = evaluatorId; ScenarioRef = scenarioRef; KindId = kindId;
            QuestionGroupId = questionGroupId; InputFormat = inputFormat; SeedPolicy = seedPolicy;
            Visibility = visibility; RecoveryRefs = GuidedLessonDefinition.Freeze(recoveryRefs);
            EquivalentPoolRef = equivalentPoolRef;
        }
        public string Id { get; }
        public string EvaluatorId { get; }
        public string ScenarioRef { get; }
        public string KindId { get; }
        public string QuestionGroupId { get; }
        public string InputFormat { get; }
        public string SeedPolicy { get; }
        public LearningAssessmentVisibility Visibility { get; }
        public IReadOnlyDictionary<string, string> RecoveryRefs { get; }
        public string EquivalentPoolRef { get; }

        public string RecoveryFor(string mistakeId) =>
            mistakeId != null && RecoveryRefs.TryGetValue(mistakeId, out var id) ? id : RecoveryRefs["unknown"];
    }

    public sealed class GuidedRecoveryDefinition
    {
        internal GuidedRecoveryDefinition(string id, string scenarioRef, LearningPhaseDefinition phase)
        {
            Id = id; ScenarioRef = scenarioRef; Phase = phase;
        }
        public string Id { get; }
        public string ScenarioRef { get; }
        public LearningPhaseDefinition Phase { get; }
    }
}
