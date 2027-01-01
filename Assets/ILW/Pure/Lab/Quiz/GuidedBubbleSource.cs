using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;

namespace ILW.Lab.Quiz
{
    public sealed class GuidedBubbleState
    {
        internal GuidedBubbleState(GuidedBubbleScenario scenario,int position) { Scenario = scenario; Position = position; }
        public GuidedBubbleScenario Scenario { get; }
        public int Position { get; }
        public ArrayState Array => Scenario.Trace.StateAt(Position);
        public Counters Counters => Scenario.Trace.CountersAt(Position);
        public AlgoEvent Event => Scenario.Trace.EventAt(Position);
        public IReadOnlyList<int> Origins => Scenario.Origins.OriginsAt(Position);
    }
    public sealed class GuidedBubbleSource : GuidedPilotSource<GuidedBubbleScenario,GuidedBubbleState>
    {
        private readonly GuidedScenarioCatalog<GuidedBubbleScenario> content;
        public GuidedBubbleSource(GuidedScenarioCatalog<GuidedBubbleScenario> content) : base(content.Definition)
        { this.content = content; Initialize(Resolve(content.Definition.StepsById[content.Definition.StartStepId].ScenarioRef)); }
        public void SetFreeInput(string variant,IEnumerable<int> input,int minSize,int maxSize)
        {
            var scenario=GuidedBubbleScenario.ForExperiment(variant,input,minSize,maxSize);
            Publish(new GuidedBubbleState(scenario,0),0);
        }
        public void SeekFree(int position)
        {
            if(position<0 || position>Current.Scenario.Trace.Length) throw new ArgumentOutOfRangeException(nameof(position));
            Publish(new GuidedBubbleState(Current.Scenario,position),position);
        }
        public void SelectScenario(string id)
        {
            var state=Create(Resolve(id),null);
            Publish(state,LogicalPosition(state));
        }
        protected override GuidedBubbleScenario Resolve(string id) => content.Scenarios[id];
        protected override bool SelectFinal(string pool,int seed,IEnumerable<string> used,out GuidedBubbleScenario result) =>
            content.TrySelect(pool,seed,used,out result);
        protected override IEnumerable<GuidedBubbleScenario> FinalCandidates(string pool) => content.Candidates(pool);
        protected override GuidedBubbleState Create(GuidedBubbleScenario s,GuidedAssessmentDefinition a) =>
            new GuidedBubbleState(s,s.FocusEvent.Kind == EventKind.Compare || s.FocusEvent.Kind == EventKind.Swap ? s.FocusPosition-1 : 0);
        protected override int LogicalPosition(GuidedBubbleState s) => s.Position;
        protected override string QuestionFingerprint(GuidedBubbleState s) => s.Scenario.Fingerprint;
        protected override string Fingerprint(GuidedBubbleState s) => s.Scenario.Fingerprint + ":position=" + s.Position;
        protected override GuidedBubbleState Operate(GuidedBubbleState current,JsonValue operation,out int position)
        {
            if (!GuidedBubbleContent.Operations.Contains(operation["type"].AsString)) throw new FormatException("記録を進める操作が必要。");
            position = current.Scenario.FocusPosition;
            return new GuidedBubbleState(current.Scenario,position);
        }
    }
}
