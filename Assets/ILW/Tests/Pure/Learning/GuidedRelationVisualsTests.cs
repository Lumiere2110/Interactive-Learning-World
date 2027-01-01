using System.Linq;
using ILW.Learning.Core.Data;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    public sealed class GuidedRelationVisualsTests
    {
        private static BinaryRelationResult ResultOf(int size, string pairsJson) =>
            GuidedRelationScenario.Parse(JsonValue.Parse(
                "{\"adapter\":\"relation\",\"size\":" + size + ",\"preset\":\"custom\",\"pairs\":" + pairsJson + "}")).Result;

        [Test]
        public void 四性質の成立と不成立の理由フレームが既存の判定結果と一致する()
        {
            // 反射不成立: (3,3)欠落
            var rRef = ResultOf(3, "[[0,0],[1,1]]");
            var fRef = GuidedRelationVisuals.BuildPropertyFrame(rRef, RelationProperty.Reflexive);
            Assert.IsFalse(fRef.Holds);
            Assert.AreEqual(new OrderedPair(2, 2), fRef.HighlightMissing[0]);
            StringAssert.Contains("(3,3)", fRef.Detail);

            // 対称不成立: (1,2)あり・(2,1)欠落
            var rSym = ResultOf(3, "[[0,1]]");
            var fSym = GuidedRelationVisuals.BuildPropertyFrame(rSym, RelationProperty.Symmetric);
            Assert.IsFalse(fSym.Holds);
            Assert.AreEqual(new OrderedPair(0, 1), fSym.HighlightPresent[0]);
            Assert.AreEqual(new OrderedPair(1, 0), fSym.HighlightMissing[0]);

            // 反対称不成立: (1,2)と(2,1)が両方ある
            var rAnti = ResultOf(3, "[[0,1],[1,0]]");
            var fAnti = GuidedRelationVisuals.BuildPropertyFrame(rAnti, RelationProperty.Antisymmetric);
            Assert.IsFalse(fAnti.Holds);
            Assert.AreEqual(2, fAnti.HighlightPresent.Count);

            // 相等関係: 4性質すべて成立
            var rId = ResultOf(3, "[[0,0],[1,1],[2,2]]");
            foreach (var prop in GuidedRelationAssessment.Properties)
                Assert.IsTrue(GuidedRelationVisuals.BuildPropertyFrame(rId, prop).Holds);
        }

        [Test]
        public void 推移律の2ホップ経路と不足する辺およびWarshall経路を正確に抽出する()
        {
            // 1→2→3 があり (1,3) が欠落
            var rChain = ResultOf(3, "[[0,1],[1,2]]");
            var twoHop = GuidedRelationVisuals.ExtractTransitiveTwoHop(rChain);
            Assert.IsNotNull(twoHop);
            Assert.AreEqual(0, twoHop.Start);
            Assert.AreEqual(1, twoHop.Via);
            Assert.AreEqual(2, twoHop.End);
            Assert.IsFalse(twoHop.ShortcutPresent);
            StringAssert.Contains("1 → 2 → 3", twoHop.Format(rChain.Set));
            StringAssert.Contains("(1,3)", twoHop.Format(rChain.Set));

            // Warshall ステップ（中継点 2 = index 1）で (1,3) が追加される
            var paths = GuidedRelationVisuals.ExtractWarshallPaths(rChain, 1);
            Assert.AreEqual(1, paths.Count);
            Assert.AreEqual(new OrderedPair(0, 2), paths[0].Shortcut);
            Assert.IsTrue(paths[0].AddedNow);
        }

        [Test]
        public void 同値類の形成過程とグループ割り当てによる分割構築が既存採点と一致する()
        {
            // {1,3} と {2} の同値関係
            var rEq = ResultOf(3, "[[0,0],[1,1],[2,2],[0,2],[2,0]]");
            var summary = GuidedRelationVisuals.BuildEquivalenceFormation(rEq);
            Assert.IsTrue(summary.IsEquivalence);
            Assert.IsTrue(summary.Reflexive && summary.Symmetric && summary.Transitive);
            Assert.AreEqual(2, summary.Classes.Count);

            var groups = GuidedRelationVisuals.BuildPartitionFromAssignments(rEq.Set, new[] { 0, 1, 0 });
            Assert.IsNotNull(groups);
            Assert.IsTrue(GuidedRelationAssessment.GradePartition(rEq, true, groups));

            // 誤った分割は不合格
            var wrong = GuidedRelationVisuals.BuildPartitionFromAssignments(rEq.Set, new[] { 0, 0, 1 });
            Assert.IsFalse(GuidedRelationAssessment.GradePartition(rEq, true, wrong));

            // 非同値
            var rNon = ResultOf(3, "[[0,1]]");
            var nonSummary = GuidedRelationVisuals.BuildEquivalenceFormation(rNon);
            Assert.IsFalse(nonSummary.IsEquivalence);
            Assert.AreEqual(0, nonSummary.Classes.Count);
        }
    }
}
