using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;

namespace ILW.Lessons.Math.Sets
{
    /// <summary>
    /// 教材固有の参照と意味を検証してから読み込む。ガイドのない教材の既存入口には影響させない。
    /// </summary>
    public sealed class GuidedRelationContent
    {
        private static readonly IReadOnlyDictionary<string, string> Formats = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["relation.element-count"] = "integer",
            ["relation.contains-reverse"] = "boolean",
            ["relation.reflexive"] = "boolean",
            ["relation.symmetric"] = "boolean",
            ["relation.antisymmetric"] = "boolean",
            ["relation.transitive"] = "boolean",
            ["relation.is-equivalence"] = "boolean",
            ["relation.symmetric-antisymmetric"] = "multiple-choice",
            ["relation.properties"] = "multiple-choice",
            ["relation.transitive-additions"] = "pair-set",
            ["relation.partition"] = "partition"
        };

        private GuidedRelationContent(GuidedLessonDefinition definition, IDictionary<string, GuidedRelationScenario> scenarios,
            IDictionary<string, GuidedRelationQuestionPool> pools)
        {
            Definition = definition;
            Scenarios = new ReadOnlyDictionary<string, GuidedRelationScenario>(scenarios);
            Pools = new ReadOnlyDictionary<string, GuidedRelationQuestionPool>(pools);
        }

        public GuidedLessonDefinition Definition { get; }
        public IReadOnlyDictionary<string, GuidedRelationScenario> Scenarios { get; }
        public IReadOnlyDictionary<string, GuidedRelationQuestionPool> Pools { get; }

        public static GuidedRelationContent Parse(GuidedLessonDefinition definition)
        {
            if (definition == null || definition.Id.Value != BinaryRelationLesson.IdText)
                throw new ArgumentException("集合と二項関係のガイド定義が必要。", nameof(definition));
            var scenarios = definition.Scenarios.ToDictionary(kv => kv.Key, kv => GuidedRelationScenario.Parse(kv.Value), StringComparer.Ordinal);
            var pools = definition.EquivalentPools.ToDictionary(kv => kv.Key,
                kv => GuidedRelationQuestionPool.Parse(kv.Value, scenarios), StringComparer.Ordinal);
            foreach (var a in definition.Assessments.Values)
            {
                if (!Formats.TryGetValue(a.EvaluatorId, out var format) || format != a.InputFormat)
                    throw new FormatException("評価器と入力形式が一致しない：" + a.Id);
                if (a.Visibility == LearningAssessmentVisibility.Final)
                {
                    var valid = a.EvaluatorId == "relation.properties" ? GuidedRelationQuestionKind.Properties :
                        a.EvaluatorId == "relation.transitive-additions" ? GuidedRelationQuestionKind.TransitiveAdditions :
                        a.EvaluatorId == "relation.partition" ? GuidedRelationQuestionKind.Partition : (GuidedRelationQuestionKind?)null;
                    if (!valid.HasValue || !pools.TryGetValue(a.EquivalentPoolRef, out var pool) || pool.Kind != valid.Value ||
                        a.SeedPolicy != "distinct-equivalent")
                        throw new FormatException("最終問題プールが評価器と一致しない：" + a.Id);
                }
            }
            foreach (var step in definition.Steps)
            {
                if (step.ScenarioRef == null) throw new FormatException("シナリオが無い：" + step.Id);
                foreach (var phase in step.Phases) ValidateOperation(phase, scenarios[step.ScenarioRef]);
            }
            foreach (var r in definition.Recoveries.Values)
            {
                if (r.ScenarioRef == null) throw new FormatException("復習シナリオが無い：" + r.Id);
                ValidateOperation(r.Phase, scenarios[r.ScenarioRef]);
            }
            return new GuidedRelationContent(definition, scenarios, pools);
        }

        private static void ValidateOperation(LearningPhaseDefinition phase, GuidedRelationScenario scenario)
        {
            var o = phase.Operation;
            if (o == null)
            {
                if ((phase.WaitFor & LearningCondition.AcceptedOperation) != 0)
                    throw new FormatException("操作待ちには操作定義が必要。");
                return;
            }
            if (o.Kind != JsonKind.Object || o["type"]?.Kind != JsonKind.String ||
                (phase.WaitFor & LearningCondition.AcceptedOperation) == 0)
                throw new FormatException("操作定義が不正。");
            switch (o["type"].AsString)
            {
                case "inspect": case "inspect-classes": case "warshall-all":
                    if (o.Members.Count != 1) throw new FormatException("操作の未知のキー。");
                    break;
                case "set-pair":
                    var pair = o["pair"];
                    if (o.Members.Count != 3 || pair?.Kind != JsonKind.Array || pair.Items.Count != 2 ||
                        o["present"]?.Kind != JsonKind.Boolean ||
                        pair.Items.Any(p => p.Kind != JsonKind.Number || p.AsNumber < 0 ||
                            p.AsNumber >= scenario.Result.Relation.Size || p.AsNumber != System.Math.Truncate(p.AsNumber)))
                        throw new FormatException("対の操作の入力が不正。");
                    break;
                default: throw new FormatException("未知の操作種別。");
            }
        }
    }
}
