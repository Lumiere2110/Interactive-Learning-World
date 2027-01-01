using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    public sealed class GuidedRelationTests
    {
        private static GuidedRelationScenario Custom(string pairs) => GuidedRelationScenario.Parse(
            JsonValue.Parse("{\"adapter\":\"relation\",\"size\":3,\"preset\":\"custom\",\"pairs\":" + pairs + "}"));
        private static OrderedPair P(int a, int b) => new OrderedPair(a, b);
        private static BinaryRelationResult Example() => Custom("[[0,0],[1,1],[2,2],[0,1],[1,0]]").Result;

        [Test]
        public void 試験教材の14ステップと3最終問題プールを読み込める()
        {
            var definition = LessonTestData.Load(BinaryRelationLesson.IdText);
            var content = GuidedRelationContent.Parse(definition.GuidedLearning);
            Assert.AreEqual(14, content.Definition.Steps.Count);
            Assert.AreEqual(3, content.Pools.Count);
            Assert.AreEqual(3, content.Definition.Assessments.Values.Count(a => a.Visibility == LearningAssessmentVisibility.Final));
            foreach (var scenario in content.Scenarios.Values)
                CollectionAssert.AreEqual(RelationPresets.NumberSet(scenario.Result.Set.Size).Labels, scenario.Result.Set.Labels);
            var session = new LessonSession(new BinaryRelationLesson(), definition, new LessonContext());
            try
            {
                Assert.AreEqual(RelationPresets.LessOrEqual, session.Snapshot.Parameters[BinaryRelationLesson.PresetParameter].AsChoice);
                Assert.IsTrue(session.Snapshot.ResultAs<BinaryRelationResult>().PartialOrder.IsPartialOrder);
                Assert.IsTrue(content.Scenarios["equivalence"].Apply(session).Accepted);
                Assert.IsTrue(session.Snapshot.ResultAs<BinaryRelationResult>().Equivalence.IsEquivalence);
                Assert.AreEqual(3, session.Feature<ILW.Assessment.IAssessable>().ExerciseKinds.Count);
            }
            finally { session.End(); }
        }

        [Test]
        public void 真偽評価と対称反対称の選択を既存結果で採点する()
        {
            var i = Custom("[[0,0],[1,1],[2,2]]").Result;
            Assert.IsTrue(GuidedRelationAssessment.GradeElementCount(i, 3));
            Assert.IsTrue(GuidedRelationAssessment.GradeBoolean(i, "relation.reflexive", true));
            Assert.IsTrue(GuidedRelationAssessment.GradeSymmetryPair(i, new[] { RelationProperty.Symmetric, RelationProperty.Antisymmetric }));
            var r = Custom("[[0,1]]").Result;
            Assert.IsTrue(GuidedRelationAssessment.GradeBoolean(r, "relation.contains-reverse", false));
            Assert.IsTrue(GuidedRelationAssessment.GradeBoolean(r, "relation.is-equivalence", false));
        }

        [Test]
        public void 既存セッションに一回で反映し1始まりの関係行列と対を同期する()
        {
            var guide = Custom("[[0,1],[1,2]]");
            var session = new LessonSession(new BinaryRelationLesson(), LessonTestData.Load(BinaryRelationLesson.IdText), new LessonContext());
            try
            {
                int changes = 0;
                session.SnapshotChanged += _ => changes++;
                Assert.IsTrue(guide.Apply(session).Accepted);
                Assert.AreEqual(1, changes);
                var current = session.Snapshot.ResultAs<BinaryRelationResult>();
                CollectionAssert.AreEqual(new[] { "1", "2", "3" }, current.Set.Labels);
                CollectionAssert.AreEqual(new[] { "(1,2)", "(2,3)" }, current.Relation.Pairs.Select(p => p.ToString(current.Set)));
                Assert.AreEqual(guide.Result.Relation, current.Relation);
                var matrix = session.Snapshot.Parameters[BinaryRelationLesson.RelationParameter];
                for (int a = 0; a < current.Set.Size; a++)
                    for (int b = 0; b < current.Set.Size; b++)
                        Assert.AreEqual(current.Relation.Contains(a, b), matrix.Cell(a, b));
            }
            finally { session.End(); }
        }

        [TestCase("{\"adapter\":\"relation\",\"size\":0,\"preset\":\"identity\"}")]
        [TestCase("{\"adapter\":\"relation\",\"size\":3.5,\"preset\":\"identity\"}")]
        [TestCase("{\"adapter\":\"relation\",\"size\":3,\"preset\":\"identity\",\"labels\":[\"0\",\"1\",\"2\"]}")]
        [TestCase("{\"adapter\":\"relation\",\"size\":3,\"preset\":\"custom\",\"pairs\":[[0,3]]}")]
        [TestCase("{\"adapter\":\"relation\",\"size\":3,\"preset\":\"custom\",\"pairs\":[[1,0],[1,0]]}")]
        [TestCase("{\"adapter\":\"relation\",\"size\":3,\"preset\":\"identity\",\"pairs\":[]}")]
        [TestCase("{\"adapter\":\"relation\",\"size\":3,\"preset\":\"custom\"}")]
        [TestCase("{\"adapter\":\"relation\",\"size\":3,\"preset\":\"unknown\"}")]
        public void 不正シナリオを拒否する(string json) =>
            Assert.Throws<FormatException>(() => GuidedRelationScenario.Parse(JsonValue.Parse(json)));

        [Test]
        public void 相等関係は対称かつ反対称()
        {
            var example = Custom("[[0,0],[1,1],[2,2]]").Result;
            Assert.IsTrue(GuidedRelationAssessment.GradeProperties(example, GuidedRelationAssessment.Properties));
            Assert.IsTrue(GuidedRelationAssessment.Property(example, RelationProperty.Symmetric).Holds);
            Assert.IsTrue(GuidedRelationAssessment.Property(example, RelationProperty.Antisymmetric).Holds);
        }

        [Test]
        public void 対称でないだけでは反対称といえない()
        {
            var example = Custom("[[0,1],[1,0],[1,2]]").Result;
            var symmetric = GuidedRelationAssessment.Property(example, RelationProperty.Symmetric);
            var antisymmetric = GuidedRelationAssessment.Property(example, RelationProperty.Antisymmetric);
            Assert.IsFalse(symmetric.Holds);
            Assert.IsFalse(antisymmetric.Holds);
            CollectionAssert.AreEqual(new[] { P(2,1) }, symmetric.Counterexample.Missing);
            CollectionAssert.AreEqual(new[] { P(0,1), P(1,0) }, antisymmetric.Counterexample.Present);
            Assert.IsFalse(GuidedRelationAssessment.GradeProperties(example, new[] { RelationProperty.Antisymmetric }));
        }

        [Test]
        public void 一始まりの同値類は正しい分割だけ受理する()
        {
            var result = Example();
            Assert.IsTrue(result.Equivalence.IsEquivalence);
            CollectionAssert.AreEqual(new[] { "{1, 2}", "{3}" }, result.Equivalence.Classes.Select(c => c.ToString()));
            Assert.IsTrue(GuidedRelationAssessment.GradeProperties(result, new[] { RelationProperty.Reflexive, RelationProperty.Symmetric, RelationProperty.Transitive }));
            var a = FiniteSet.Of(result.Set, 1, 0);
            var b = FiniteSet.Of(result.Set, 2);
            Assert.IsTrue(GuidedRelationAssessment.GradePartition(result, true, new[] { b, a }));
            Assert.IsFalse(GuidedRelationAssessment.GradePartition(result, true, new[] { a }));
            Assert.IsFalse(GuidedRelationAssessment.GradePartition(result, true, new[] { a, b, a }));
            Assert.IsFalse(GuidedRelationAssessment.GradePartition(result, true, new[] { FiniteSet.All(result.Set) }));
            Assert.IsFalse(GuidedRelationAssessment.GradePartition(result, false, null));
        }

        [Test]
        public void ゼロ始まりの承認済み数学例は検証専用()
        {
            var u = Universe.OfSize(3);
            var relation = BinaryRelation.FromPairs(u, new[] { P(0,0), P(1,1), P(2,2), P(0,1), P(1,0) });
            var eq = EquivalenceAnalysis.Analyze(relation);
            Assert.IsTrue(eq.IsEquivalence);
            CollectionAssert.AreEqual(new[] { "{0, 1}", "{2}" }, eq.Classes.Select(c => c.ToString()));
        }

        [Test]
        public void 非同値では類を提示せず非同値の回答のみ受理する()
        {
            var result = Custom("[[0,1]]").Result;
            Assert.IsFalse(result.Equivalence.IsEquivalence);
            Assert.IsEmpty(result.Equivalence.Classes);
            Assert.IsTrue(GuidedRelationAssessment.GradePartition(result, false, null));
            Assert.IsFalse(GuidedRelationAssessment.GradePartition(result, false, new[] { FiniteSet.All(result.Set) }));
        }

        [Test]
        public void 推移閉包の追加対は既存記録から取得し完全一致で採点する()
        {
            var chain = Custom("[[0,1],[1,2]]").Result;
            CollectionAssert.AreEqual(new[] { P(0,2) }, GuidedRelationAssessment.TransitiveAdditions(chain));
            Assert.IsTrue(GuidedRelationAssessment.GradeTransitiveAdditions(chain, new[] { P(0,2) }));
            Assert.IsFalse(GuidedRelationAssessment.GradeTransitiveAdditions(chain, new[] { P(0,2), P(0,1) }));
            Assert.IsFalse(GuidedRelationAssessment.GradeTransitiveAdditions(chain, new OrderedPair[0]));
            var cycle = Custom("[[0,1],[1,0]]").Result;
            CollectionAssert.AreEqual(new[] { P(0,0), P(1,1) }, GuidedRelationAssessment.TransitiveAdditions(cycle));
            Assert.IsTrue(GuidedRelationAssessment.GradeTransitiveAdditions(cycle, new[] { P(1,1), P(0,0) }));
            Assert.IsEmpty(GuidedRelationAssessment.TransitiveAdditions(Example()));
        }

        [Test]
        public void 同等問題プールから既出入力を除いて決定的に選択する()
        {
            var a = Custom("[[0,1],[1,2]]");
            var b = Custom("[[1,2],[2,0]]");
            var scenarios = new Dictionary<string, GuidedRelationScenario> { ["a"] = a, ["b"] = b };
            var pool = GuidedRelationQuestionPool.Parse(JsonValue.Parse(
                "{\"generatorId\":\"relation.transitive-additions\",\"scenarioRefs\":[\"a\",\"b\"]}"), scenarios);
            var used = new List<string>();
            Assert.IsTrue(pool.TrySelect(int.MinValue, used, out var first));
            Assert.IsTrue(pool.TrySelect(int.MinValue, used, out var same));
            Assert.AreSame(first, same);
            used.Add(GuidedRelationScenario.Fingerprint(first.Result.Relation));
            Assert.IsTrue(pool.TrySelect(int.MinValue, used, out var second));
            Assert.AreNotSame(first, second);
            used.Add(GuidedRelationScenario.Fingerprint(second.Result.Relation));
            Assert.IsFalse(pool.TrySelect(0, used, out var none));
            Assert.IsNull(none);
        }

        [Test]
        public void 同等問題プールに重複や難度差があれば拒否する()
        {
            var scenarios = new Dictionary<string, GuidedRelationScenario>
            {
                ["a"] = Custom("[[0,1],[1,2]]"),
                ["duplicate"] = Custom("[[1,2],[0,1]]"),
                ["different"] = Custom("[[0,1],[0,2]]")
            };
            var duplicate = JsonValue.Parse("{\"generatorId\":\"relation.transitive-additions\",\"scenarioRefs\":[\"a\",\"duplicate\"]}");
            var different = JsonValue.Parse("{\"generatorId\":\"relation.transitive-additions\",\"scenarioRefs\":[\"a\",\"different\"]}");
            Assert.Throws<FormatException>(() => GuidedRelationQuestionPool.Parse(duplicate, scenarios));
            Assert.Throws<FormatException>(() => GuidedRelationQuestionPool.Parse(different, scenarios));
        }

        [Test]
        public void 問題指紋は対の並びやプリセット名では変わらない()
        {
            var a = Custom("[[0,1],[1,2]]").Result.Relation;
            var b = Custom("[[1,2],[0,1]]").Result.Relation;
            var c = Custom("[[0,1],[2,1]]").Result.Relation;
            Assert.AreEqual(GuidedRelationScenario.Fingerprint(a), GuidedRelationScenario.Fingerprint(b));
            Assert.AreNotEqual(GuidedRelationScenario.Fingerprint(a), GuidedRelationScenario.Fingerprint(c));
            var preset = GuidedRelationScenario.Parse(JsonValue.Parse("{\"adapter\":\"relation\",\"size\":3,\"preset\":\"identity\"}"));
            Assert.AreEqual(GuidedRelationScenario.Fingerprint(preset.Result.Relation),
                GuidedRelationScenario.Fingerprint(Custom("[[0,0],[1,1],[2,2]]").Result.Relation));
        }
        [Test]
        public void QA16_四性質の予測確認の真偽が偏らず最終同値問題に非同値もある()
        {
            var content = GuidedRelationContent.Parse(LessonTestData.Load(BinaryRelationLesson.IdText).GuidedLearning);
            var beforeAnswers = new List<bool>();
            var afterAnswers = new List<bool>();
            foreach (var name in new[] { "reflexive", "symmetric", "antisymmetric", "transitive" })
            {
                var step = content.Definition.StepsById["relation." + name];
                var result = content.Scenarios[step.ScenarioRef].Result;
                var operation = step.Phases.Single(x => x.Phase == LearningPhase.Act).Operation;
                var pair = operation["pair"].Items;
                var a = (int)pair[0].AsNumber; var b = (int)pair[1].AsNumber;
                var relation = operation["present"].AsBoolean ? result.Relation.With(a,b) : result.Relation.Without(a,b);
                // BinaryRelationResult のコンストラクターは internal。Unity ではテストと別のアセンブリなので、公開の入口から作る。
                var changed = Custom("[" + string.Join(",", relation.Pairs.Select(p => "[" + p.First + "," + p.Second + "]")) + "]").Result;
                beforeAnswers.Add(GuidedRelationAssessment.GradeBoolean(result, "relation." + name, true));
                afterAnswers.Add(GuidedRelationAssessment.GradeBoolean(changed, "relation." + name, true));
            }
            Assert.AreEqual(2, beforeAnswers.Count(x => x));
            Assert.AreEqual(2, afterAnswers.Count(x => x));
            var pool = content.Pools["classes-pool"];
            Assert.AreEqual(2, pool.Candidates.Count(x => x.Result.Equivalence.IsEquivalence));
            Assert.AreEqual(2, pool.Candidates.Count(x => !x.Result.Equivalence.IsEquivalence));
            Assert.IsTrue(pool.Candidates.Where(x => !x.Result.Equivalence.IsEquivalence)
                .All(x => GuidedRelationAssessment.GradePartition(x.Result, false, null)));
            foreach (var name in new[] { "not-symmetric", "classes" })
            {
                var step = content.Definition.StepsById["relation." + name];
                var assessment = content.Definition.Assessments["relation." + name + ".check"];
                Assert.AreNotEqual(GuidedRelationScenario.Fingerprint(content.Scenarios[step.ScenarioRef].Result.Relation),
                    GuidedRelationScenario.Fingerprint(content.Scenarios[assessment.ScenarioRef].Result.Relation));
            }
        }

    }
}
