using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Models.Math.Sets;
using NUnit.Framework;

namespace ILW.Tests.Pure.Math.Sets
{
    public class EquivalenceAnalysisTests
    {
        [Test]
        public void 法3の合同の同値類()
        {
            var u = Universe.OfSize(6);
            var res = EquivalenceAnalysis.Analyze(BinaryRelation.FromPredicate(u, (a, b) => (a - b) % 3 == 0));
            Assert.IsTrue(res.IsEquivalence);
            CollectionAssert.AreEqual(
                new[] { FiniteSet.Of(u, 0, 3), FiniteSet.Of(u, 1, 4), FiniteSet.Of(u, 2, 5) }, res.Classes);
            CollectionAssert.IsEmpty(res.FailedProperties);
        }

        [Test]
        public void 等号は1要素ずつの類_全関係は1つの類()
        {
            var u = Universe.OfSize(3);
            CollectionAssert.AreEqual(new[] { FiniteSet.Of(u, 0), FiniteSet.Of(u, 1), FiniteSet.Of(u, 2) },
                EquivalenceAnalysis.Analyze(BinaryRelation.Identity(u)).Classes);
            CollectionAssert.AreEqual(new[] { FiniteSet.All(u) }, EquivalenceAnalysis.Analyze(BinaryRelation.Full(u)).Classes);
        }

        [Test]
        public void 同値関係でなければ足りない性質を反例付きで返す()
        {
            var u = Universe.OfSize(3);
            var res = EquivalenceAnalysis.Analyze(BinaryRelation.FromPredicate(u, (a, b) => a <= b));
            Assert.IsFalse(res.IsEquivalence);
            CollectionAssert.IsEmpty(res.Classes);
            Assert.AreEqual(1, res.FailedProperties.Count);
            Assert.AreEqual(RelationProperty.Symmetric, res.FailedProperties[0].Property);
            Assert.IsNotNull(res.FailedProperties[0].Counterexample);

            var none = EquivalenceAnalysis.Analyze(BinaryRelation.Empty(u).With(0, 1).With(1, 2));
            CollectionAssert.AreEqual(
                new[] { RelationProperty.Reflexive, RelationProperty.Symmetric, RelationProperty.Transitive },
                none.FailedProperties.Select(f => f.Property));
        }

        [Test]
        public void 空集合上の空関係は類が0個の同値関係()
        {
            var res = EquivalenceAnalysis.Analyze(BinaryRelation.Empty(Universe.OfSize(0)));
            Assert.IsTrue(res.IsEquivalence);
            CollectionAssert.IsEmpty(res.Classes);
        }

        [Test]
        public void 分割になっていないブロックは拒否する()
        {
            var u = Universe.OfSize(3);
            Assert.Throws<ArgumentException>(() => EquivalenceAnalysis.FromPartition(u, new[] { FiniteSet.Of(u, 0, 1), FiniteSet.Of(u, 1, 2) }), "重なり");
            Assert.Throws<ArgumentException>(() => EquivalenceAnalysis.FromPartition(u, new[] { FiniteSet.Of(u, 0, 1) }), "覆っていない");
            Assert.Throws<ArgumentException>(() => EquivalenceAnalysis.FromPartition(u, new[] { FiniteSet.All(u), FiniteSet.Empty(u) }), "空ブロック");
            Assert.Throws<ArgumentException>(() => EquivalenceAnalysis.FromPartition(u, new[] { FiniteSet.All(Universe.OfSize(4)) }), "別の全体集合");
            Assert.Throws<ArgumentNullException>(() => EquivalenceAnalysis.FromPartition(u, null));
            Assert.Throws<ArgumentNullException>(() => EquivalenceAnalysis.Analyze(null));
        }

        // ---- 基準：「同値関係 ⇔ 分割」の1対1対応を n≤5 のすべての分割で確認。個数はベル数 ----

        [TestCase(0, 1)]
        [TestCase(1, 1)]
        [TestCase(2, 2)]
        [TestCase(3, 5)]
        [TestCase(4, 15)]
        [TestCase(5, 52)]
        public void 分割と同値関係は1対1に対応する(int n, int bell)
        {
            var u = Universe.OfSize(n);
            var partitions = AllPartitions(n).ToList();
            Assert.AreEqual(bell, partitions.Count, "分割の個数（ベル数 OEIS A000110）");

            var relations = new HashSet<BinaryRelation>();
            foreach (var blockOf in partitions)
            {
                var blocks = Enumerable.Range(0, blockOf.Length == 0 ? 0 : blockOf.Max() + 1)
                    .Select(b => FiniteSet.Of(u, Enumerable.Range(0, n).Where(e => blockOf[e] == b).ToArray()))
                    .ToList(); // 最小要素の昇順に並ぶ（制限成長列の性質）
                var r = EquivalenceAnalysis.FromPartition(u, blocks);
                var res = EquivalenceAnalysis.Analyze(r);
                Assert.IsTrue(res.IsEquivalence);
                CollectionAssert.AreEqual(blocks, res.Classes, "同値類 = 元のブロック");
                relations.Add(r);
            }
            Assert.AreEqual(bell, relations.Count, "異なる分割からは異なる同値関係");
        }

        // n≤4 のすべての同値関係で、同値類が A の分割になっていること
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void 同値類は互いに交わらずAを覆う(int n)
        {
            var u = Universe.OfSize(n);
            for (long code = 0; code < 1L << (n * n); code++)
            {
                var r = NaiveRelation.ToRelation(n, code);
                var res = EquivalenceAnalysis.Analyze(r);
                if (!res.IsEquivalence) continue;
                var union = FiniteSet.Empty(u);
                foreach (var c in res.Classes)
                {
                    Assert.IsFalse(c.IsEmpty);
                    Assert.IsTrue(c.Intersect(union).IsEmpty, "交わらない");
                    union = union.Union(c);
                    // 同じ類の要素どうしは関係し、違う類とは関係しない
                    foreach (var a in c.Elements)
                        Assert.AreEqual(c, r.Successors(a));
                }
                Assert.AreEqual(FiniteSet.All(u), union, "覆う");
            }
        }

        // 制限成長列（a[0]=0, a[i] ≤ max(a[0..i-1])+1）で n 要素の分割を列挙する。テスト側の独立した基準。
        private static IEnumerable<int[]> AllPartitions(int n)
        {
            if (n == 0) { yield return new int[0]; yield break; }
            var a = new int[n];
            IEnumerable<int[]> Rec(int i, int max)
            {
                if (i == n) { yield return (int[])a.Clone(); yield break; }
                for (var v = 0; v <= max + 1; v++)
                {
                    a[i] = v;
                    foreach (var p in Rec(i + 1, System.Math.Max(max, v))) yield return p;
                }
            }
            a[0] = 0;
            foreach (var p in Rec(1, 0)) yield return p;
        }
    }
}
