using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core.Data;

namespace ILW.Learning.Core.Guided
{
    public sealed class LearningStepDefinition
    {
        internal LearningStepDefinition(string id, string scenarioRef, IEnumerable<LearningPhaseDefinition> phases, string next)
        {
            Id = id; ScenarioRef = scenarioRef; Phases = phases.ToList().AsReadOnly(); Next = next;
        }
        public string Id { get; }
        public string ScenarioRef { get; }
        public IReadOnlyList<LearningPhaseDefinition> Phases { get; }
        public string Next { get; }
    }

    public sealed class LearningPhaseDefinition
    {
        internal LearningPhaseDefinition(LearningPhase phase, string explanationKey, string detailKey,
            IEnumerable<string> focusIds, LearningCondition waitFor, string assessmentRef, JsonValue operation, JsonValue eventSelector)
        {
            Phase = phase; ExplanationKey = explanationKey; DetailKey = detailKey;
            FocusIds = focusIds.ToList().AsReadOnly(); WaitFor = waitFor;
            AssessmentRef = assessmentRef; Operation = operation; EventSelector = eventSelector;
        }
        public LearningPhase Phase { get; }
        public string ExplanationKey { get; }
        public string DetailKey { get; }
        public IReadOnlyList<string> FocusIds { get; }
        public LearningCondition WaitFor { get; }
        public string AssessmentRef { get; }
        // 型と参照だけ共通層で検査する。操作の意味は教材側が決める。
        public JsonValue Operation { get; }
        public JsonValue EventSelector { get; }
    }
}
