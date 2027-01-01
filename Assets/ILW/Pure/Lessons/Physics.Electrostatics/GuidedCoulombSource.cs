using System;
using System.Collections.Generic;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;

namespace ILW.Lessons.Physics.Electrostatics
{
    public sealed class GuidedCoulombState
    {
        internal GuidedCoulombState(GuidedCoulombScenario scenario,bool applied) { Scenario = scenario; Applied = applied; }
        public GuidedCoulombScenario Scenario { get; }
        public bool Applied { get; }
        public CoulombResult Result => Applied ? Scenario.After : Scenario.Before;
    }
    public sealed class GuidedCoulombSource : GuidedPilotSource<GuidedCoulombScenario,GuidedCoulombState>
    {
        private readonly GuidedScenarioCatalog<GuidedCoulombScenario> content;
        public GuidedCoulombSource(GuidedScenarioCatalog<GuidedCoulombScenario> content) : base(content.Definition)
        { this.content = content; Initialize(Resolve(content.Definition.StepsById[content.Definition.StartStepId].ScenarioRef)); }
        public void SelectScenario(string id)
        {
            var state=Create(Resolve(id),null);
            Publish(state,LogicalPosition(state));
        }
        public void ApplyFreeSetting(CoulombSetting setting)
        {
            var scenario=GuidedCoulombScenario.ForExperiment(Current.Result.Setting,setting);
            Publish(new GuidedCoulombState(scenario,true),1);
        }
        protected override GuidedCoulombScenario Resolve(string id) => content.Scenarios[id];
        protected override bool SelectFinal(string pool,int seed,IEnumerable<string> used,out GuidedCoulombScenario result) =>
            content.TrySelect(pool,seed,used,out result);
        protected override IEnumerable<GuidedCoulombScenario> FinalCandidates(string pool) => content.Candidates(pool);
        protected override GuidedCoulombState Create(GuidedCoulombScenario s,GuidedAssessmentDefinition a) => new GuidedCoulombState(s,false);
        protected override int LogicalPosition(GuidedCoulombState s) => s.Applied ? 1 : 0;
        protected override string QuestionFingerprint(GuidedCoulombState s) => s.Scenario.Fingerprint;
        protected override string Fingerprint(GuidedCoulombState s) => s.Scenario.Fingerprint + ":applied=" + s.Applied;
        protected override GuidedCoulombState Operate(GuidedCoulombState current,JsonValue operation,out int position)
        {
            if (operation["type"].AsString != "apply-setting") throw new FormatException("電荷・距離の設定操作が必要。");
            position = 1;
            return new GuidedCoulombState(current.Scenario,true);
        }
    }
}
