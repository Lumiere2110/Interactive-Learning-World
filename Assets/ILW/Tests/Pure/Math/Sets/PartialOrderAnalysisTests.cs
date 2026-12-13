using System;
using System.Linq;
using ILW.Models.Math.Sets;
using NUnit.Framework;

namespace ILW.Tests.Pure.Math.Sets
{
    public class PartialOrderAnalysisTests
    {
        private static OrderedPair P(int a, int b) => new OrderedPair(a, b);

        [Test]
        public void 整除関係のハッセ図()
        {
            // A = {1,2,3,4,5,6}（インデックス 0..5）、a | b
            var u = new Universe(new[] { "1", "2", "3", "4", "5", "6" });
            var res = PartialOrderAnalysis.Analyze(BinaryRelation.FromPredicate(u, (a, b) => (b + 1) % (a + 1) == 0));
            Assert.IsTrue(res.IsPartialOrder);
            // 被覆：1→2, 1→3, 1→5, 2→4, 2→6, 3→6
            CollectionAssert.AreEqual(new[] { P(0, 1), P(0, 2), P(0, 4), P(1, 3), P(1, 5), P(2, 5) }, res.CoverRelation.Pairs);
            Assert.AreEqual(FiniteSet.OfLabels(u, "1"), res.Minimal);
            Assert.AreEqual(FiniteSet.OfLabels(u, "4", "5", "6"), res.Maximal);
            Assert.AreEqual(0, res.Least, "最小元は 1");
            Assert.IsNull(res.Greatest, "最大元は無い（4,5,6 が極大）");
            CollectionAssert.AreEqual(new[] { 0, 1, 1, 2, 1, 2 }, res.Heights);
        }

        [Test]
        public void 冪集合の包含関係は最小元と最大元を持つ()
        {
            // {a,b} の部分集合 ∅,{a},{b},{a,b} を ⊆ で順序づける
            var ab = FiniteSet.All(new Universe(new[] { "a", "b" }));
            var subsets = ab.PowerSet(); // ∅, {a}, {b}, {a,b}
            var u = new Universe(subsets.Select(s => s.ToString()));
            var res = PartialOrderAnalysis.Analyze(BinaryRelation.FromPredicate(u, (i, j) => subsets[i].IsSubsetOf(subsets[j])));
            Assert.IsTrue(res.IsPartialOrder);
            CollectionAssert.AreEqual(new[] { P(0, 1), P(0, 2), P(1, 3), P(2, 3) }, res.CoverRelation.Pairs);
            Assert.AreEqual(0, res.Least);
            Assert.AreEqual(3, res.Greatest);
            CollectionAssert.AreEqual(new[] { 0, 1, 1, 2 }, res.Heights);
        }

        [Test]
        public void 全順序は一本の鎖()
        {
            var u = Universe.OfSize(4);
            var res = PartialOrderAnalysis.Analyze(BinaryRelation.FromPredicate(u, (a, b) => a <= b));
            CollectionAssert.AreEqual(new[] { P(0, 1), P(1, 2), P(2, 3) }, res.CoverRelation.Pairs);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, res.Heights);
        }

        [Test]
        public void 恒等関係は辺の無いハッセ図()
        {
            var u = Universe.OfSize(3);
            var res = PartialOrderAnalysis.Analyze(BinaryRelation.Identity(u));
            Assert.IsTrue(res.IsPartialOrder);
            Assert.AreEqual(0, res.CoverRelation.Count);
            Assert.AreEqual(FiniteSet.All(u), res.Minimal);
            Assert.AreEqual(FiniteSet.All(u), res.Maximal);
            Assert.IsNull(res.Least);
            Assert.IsNull(res.Greatest);
        }

        [Test]
        public void 境界_要素0と1()
        {
            var r0 = PartialOrderAnalysis.Analyze(BinaryRelation.Empty(Universe.OfSize(0)));
            Assert.IsTrue(r0.IsPartialOrder);
            Assert.IsNull(r0.Least, "空集合には最小元が無い");
            var r1 = PartialOrderAnalysis.Analyze(BinaryRelation.Identity(Universe.OfSize(1)));
            Assert.AreEqual(0, r1.Least);
            Assert.AreEqual(0, r1.Greatest);
        }

        [Test]
        public void 半順序でなければ足りない性質を返し他は空()
        {
            var u = Universe.OfSize(3);
            var res = PartialOrderAnalysis.Analyze(BinaryRelation.Full(u));
            Assert.IsFalse(res.IsPartialOrder);
            CollectionAssert.AreEqual(new[] { RelationProperty.Antisymmetric }, res.FailedProperties.Select(f => f.Property));
            Assert.IsNull(res.CoverRelation);
            Assert.IsNull(res.Minimal);
            CollectionAssert.IsEmpty(res.Heights);

            var strict = PartialOrderAnalysis.Analyze(BinaryRelation.FromPredicate(u, (a, b) => a < b));
            CollectionAssert.AreEqual(new[] { RelationProperty.Reflexive }, strict.FailedProperties.Select(f => f.Property), "狭義の順序は対象外");
            Assert.Throws<ArgumentNullException>(() => PartialOrderAnalysis.Analyze(null));
        }

        // ---- 基準：n≤4 のすべての半順序（219個）で定義どおりの値と比較 ----

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void すべての半順序で定義どおりの結果になる(int n)
        {
            var u = Universe.OfSize(n);
            for (long code = 0; code < 1L << (n * n); code++)
            {
                var r = NaiveRelation.ToRelation(n, code);
                var res = PartialOrderAnalysis.Analyze(r);
                if (!res.IsPartialOrder) continue;
                var m = new NaiveRelation(n, code).M;
                bool Less(int a, int b) => a != b && m[a, b];

                // 被覆の定義
                var cover = BinaryRelation.FromPredicate(u, (a, b) => Less(a, b) && !Enumerable.Range(0, n).Any(c => Less(a, c) && Less(c, b)));
                Assert.AreEqual(cover, res.CoverRelation);
                // ハッセ図から元の順序が復元できる（反射推移閉包）
                Assert.AreEqual(r, RelationClosures.Reflexive(RelationClosures.Transitive(res.CoverRelation)), "ハッセ図 → 元の半順序");

                for (var a = 0; a < n; a++)
                {
                    Assert.AreEqual(!Enumerable.Range(0, n).Any(x => Less(x, a)), res.Minimal.Contains(a), "極小");
                    Assert.AreEqual(!Enumerable.Range(0, n).Any(x => Less(a, x)), res.Maximal.Contains(a), "極大");
                    Assert.AreEqual(LongestChainBelow(m, n, a), res.Heights[a], "高さ");
                }
                var least = Enumerable.Range(0, n).Where(a => Enumerable.Range(0, n).All(x => m[a, x])).ToList();
                var greatest = Enumerable.Range(0, n).Where(a => Enumerable.Range(0, n).All(x => m[x, a])).ToList();
                Assert.AreEqual(least.Count == 1 ? least[0] : (int?)null, res.Least);
                Assert.AreEqual(greatest.Count == 1 ? greatest[0] : (int?)null, res.Greatest);
            }
        }

        // a で終わる最長の鎖 x0 ≺ x1 ≺ … ≺ a の辺の数（被覆関係を使わず ≺ だけで全探索）
        private static int LongestChainBelow(bool[,] m, int n, int a)
        {
            var best = 0;
            for (var x = 0; x < n; x++)
                if (x != a && m[x, a])
                    best = System.Math.Max(best, LongestChainBelow(m, n, x) + 1);
            return best;
        }
    }
}
