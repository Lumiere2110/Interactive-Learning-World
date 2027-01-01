using System;
using System.Collections.Generic;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;
using ILW.Models.Math.Sets;

namespace ILW.Lessons.Math.Sets
{
    public sealed class GuidedRelationState
    {
        internal GuidedRelationState(BinaryRelationResult result, int warshallPosition, bool inspectClasses)
        { Result = result; WarshallPosition = warshallPosition; InspectClasses = inspectClasses; }
        public BinaryRelationResult Result { get; }
        public int WarshallPosition { get; }
        public bool InspectClasses { get; }
        public BinaryRelation DisplayRelation => WarshallPosition == 0 ? Result.Relation : Result.TransitiveSteps[WarshallPosition - 1].After;
    }
    public sealed class GuidedRelationSource : GuidedPilotSource<GuidedRelationScenario,GuidedRelationState>
    {
        private readonly GuidedRelationContent content;
        public GuidedRelationSource(GuidedRelationContent content) : base(content.Definition)
        { this.content = content; Initialize(Resolve(content.Definition.StepsById[content.Definition.StartStepId].ScenarioRef)); }
        /// <summary>自由実験専用。元の授業位置は履歴に残る。</summary>
        public void TogglePair(int row,int column)
        {
            var r=Current.DisplayRelation;
            var next=r.Contains(row,column)?r.Without(row,column):r.With(row,column);
            Publish(new GuidedRelationState(new BinaryRelationResult(next),0,false),0);
        }
        public void ResizeFree(int size)
        {
            if(size<BinaryRelationLesson.MinSize||size>BinaryRelationLesson.MaxSize)throw new ArgumentOutOfRangeException(nameof(size));
            var scenario=GuidedRelationScenario.Parse(JsonValue.Parse("{\"adapter\":\"relation\",\"size\":"+size+",\"preset\":\"custom\",\"pairs\":[]}"));
            Publish(Create(scenario,null),0);
        }
        public void SelectScenario(string id)
        {
            var state=Create(Resolve(id),null);
            Publish(state,LogicalPosition(state));
        }
        protected override GuidedRelationScenario Resolve(string id) => content.Scenarios[id];
        protected override bool SelectFinal(string pool,int seed,IEnumerable<string> used,out GuidedRelationScenario result) =>
            content.Pools[pool].TrySelect(seed,used,out result);
        protected override IEnumerable<GuidedRelationScenario> FinalCandidates(string pool) => content.Pools[pool].Candidates;
        protected override GuidedRelationState Create(GuidedRelationScenario s,GuidedAssessmentDefinition a) => new GuidedRelationState(s.Result,0,false);
        protected override int LogicalPosition(GuidedRelationState state) => state.WarshallPosition;
        protected override string QuestionFingerprint(GuidedRelationState state) => GuidedRelationScenario.Fingerprint(state.Result.Relation);
        protected override string Fingerprint(GuidedRelationState state) =>
            QuestionFingerprint(state) + ":warshall=" + state.WarshallPosition + ":classes=" + state.InspectClasses;
        protected override GuidedRelationState Operate(GuidedRelationState current,JsonValue operation,out int position)
        {
            position = 0;
            var result = current.Result;
            switch(operation["type"].AsString)
            {
                case "inspect": return new GuidedRelationState(result,0,false);
                case "inspect-classes":
                    if (!result.Equivalence.IsEquivalence) throw new InvalidOperationException("同値関係ではない。");
                    return new GuidedRelationState(result,0,true);
                case "warshall-all":
                    position = result.TransitiveSteps.Count;
                    return new GuidedRelationState(result,position,false);
                case "set-pair":
                    var pair = operation["pair"].Items;
                    var a = (int)pair[0].AsNumber; var b = (int)pair[1].AsNumber;
                    var changed = operation["present"].AsBoolean ? result.Relation.With(a,b) : result.Relation.Without(a,b);
                    return new GuidedRelationState(new BinaryRelationResult(changed),0,false);
                default: throw new FormatException("未対応の関係操作。");
            }
        }
    }
}
