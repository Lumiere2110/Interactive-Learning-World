using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using NUnit.Framework;

namespace ILW.Tests.Pure.Math.Sets
{
    public class SubsetOrderAnalysisTests
    {
        private static readonly OrderFeature[] Features = (OrderFeature[])Enum.GetValues(typeof(OrderFeature));

        // 整除（1〜n）。元は値（1 始まり）で書く
        private static SubsetOrderResult Divides(int n, params int[] values) => Analyze(RelationPresets.Build(RelationPresets.Divides, RelationPresets.NumberSet(n)), values);
        private static SubsetOrderResult Analyze(BinaryRelation r, params int[] values) =>
            PartialOrderAnalysis.AnalyzeSubset(PartialOrderAnalysis.Analyze(r), FiniteSet.Of(r.Carrier, values.Select(v => v - 1).ToArray()));
        private static int[] Values(IEnumerable<int> e) => e.Select(x => x + 1).ToArray();

        [Test]
        public void 整除で比べられない2元()
        {
            var s = Divides(6, 2, 3);
            CollectionAssert.AreEqual(new[] { 2, 3 }, Values(s.Of(OrderFeature.Maximal)));
            CollectionAssert.AreEqual(new[] { 2, 3 }, Values(s.Of(OrderFeature.Minimal)));
            Assert.IsNull(s.Greatest);
            Assert.IsNull(s.Least);
            CollectionAssert.AreEqual(new[] { 6 }, Values(s.Of(OrderFeature.UpperBounds)), "公倍数");
            CollectionAssert.AreEqual(new[] { 1 }, Values(s.Of(OrderFeature.LowerBounds)), "公約数");
            CollectionAssert.AreEqual(new[] { 6 }, Values(s.Of(OrderFeature.Supremum)), "最小公倍数");
            CollectionAssert.AreEqual(new[] { 1 }, Values(s.Of(OrderFeature.Infimum)), "最大公約数");
            Assert.AreEqual(OrderAbsence.SeveralCandidates, s.WhyAbsent(OrderFeature.Greatest));
            CollectionAssert.AreEqual(new[] { 2, 3 }, Values(s.Candidates(OrderFeature.Greatest)));
            CollectionAssert.IsEmpty(s.Candidates(OrderFeature.Supremum), "あるものに候補は出さない");
        }

        [Test]
        public void 上界が無ければ上限も無い()
        {
            var s = Divides(6, 4, 6);
            CollectionAssert.IsEmpty(s.Of(OrderFeature.UpperBounds));
            Assert.AreEqual(OrderAbsence.NoBound, s.WhyAbsent(OrderFeature.UpperBounds));
            Assert.AreEqual(OrderAbsence.NoBound, s.WhyAbsent(OrderFeature.Supremum));
            CollectionAssert.AreEqual(new[] { 2 }, Values(s.Of(OrderFeature.Infimum)));
        }

        [Test]
        public void 上界が2つあり最小が決まらなければ上限は無い()
        {
            var s = Analyze(RelationPresets.NoSupremumExample(RelationPresets.NumberSet(5)), 1, 2);
            Assert.IsTrue(s.IsDefined);
            CollectionAssert.AreEqual(new[] { 3, 4 }, Values(s.Of(OrderFeature.UpperBounds)));
            Assert.IsNull(s.Supremum);
            Assert.AreEqual(OrderAbsence.SeveralCandidates, s.WhyAbsent(OrderFeature.Supremum));
            CollectionAssert.AreEqual(new[] { 3, 4 }, Values(s.Candidates(OrderFeature.Supremum)));
            Assert.AreEqual(OrderAbsence.NoBound, s.WhyAbsent(OrderFeature.Infimum), "下界も無い");
            Assert.Throws<ArgumentException>(() => RelationPresets.NoSupremumExample(RelationPresets.NumberSet(3)));
        }

        [Test]
        public void 空の部分集合()
        {
            var s = Divides(6);
            foreach (var f in new[] { OrderFeature.Greatest, OrderFeature.Least, OrderFeature.Maximal, OrderFeature.Minimal })
            {
                CollectionAssert.IsEmpty(s.Of(f));
                Assert.AreEqual(OrderAbsence.EmptySubset, s.WhyAbsent(f), f.ToString());
            }
            Assert.AreEqual(6, s.UpperBounds.Count, "条件が空なので、すべての元が上界");
            Assert.AreEqual(6, s.LowerBounds.Count);
            CollectionAssert.AreEqual(new[] { 1 }, Values(s.Of(OrderFeature.Supremum)), "上限は A の最小元");
            Assert.IsNull(s.Infimum, "A に最大元が無いので下限も無い");
            CollectionAssert.AreEqual(new[] { 4, 5, 6 }, Values(s.Candidates(OrderFeature.Infimum)));
        }

        [Test]
        public void 全体集合が空()
        {
            var s = Analyze(BinaryRelation.Empty(Universe.OfSize(0)));
            Assert.IsTrue(s.IsDefined);
            foreach (var f in Features)
            {
                CollectionAssert.IsEmpty(s.Of(f));
                Assert.AreNotEqual(OrderAbsence.None, s.WhyAbsent(f));
            }
            Assert.AreEqual(OrderAbsence.NoBound, s.WhyAbsent(OrderFeature.Supremum));
        }

        [Test]
        public void 半順序でなければ何も返さず理由だけ返す()
        {
            foreach (var preset in new[] { RelationPresets.Less, RelationPresets.Full, RelationPresets.Empty, RelationPresets.NotEqual, RelationPresets.Mod2 })
            {
                var s = Analyze(RelationPresets.Build(preset, RelationPresets.NumberSet(4)), 1, 2);
                Assert.IsFalse(s.IsDefined, preset);
                Assert.IsNull(s.UpperBounds);
                foreach (var f in Features)
                {
                    CollectionAssert.IsEmpty(s.Of(f));
                    CollectionAssert.IsEmpty(s.Evidence(f));
                    CollectionAssert.IsEmpty(s.Candidates(f));
                    Assert.AreEqual(OrderAbsence.NotPartialOrder, s.WhyAbsent(f));
                }
            }
        }

        [Test]
        public void 違う全体集合の部分集合は受け付けない()
        {
            var order = PartialOrderAnalysis.Analyze(BinaryRelation.Identity(Universe.OfSize(3)));
            Assert.Throws<ArgumentException>(() => PartialOrderAnalysis.AnalyzeSubset(order, FiniteSet.All(Universe.OfSize(4))));
            Assert.Throws<ArgumentNullException>(() => PartialOrderAnalysis.AnalyzeSubset(order, null));
            Assert.Throws<ArgumentNullException>(() => PartialOrderAnalysis.AnalyzeSubset(null, FiniteSet.All(Universe.OfSize(3))));
        }

        // ---- 基準：n≤4 のすべての関係 × すべての部分集合で、定義をそのまま書いた答えと比べる ----

        [TestCase(1, 1)]
        [TestCase(2, 3)]
        [TestCase(3, 19)]
        [TestCase(4, 219)]
        public void すべての半順序とすべての部分集合で定義どおり(int n, int expectedOrders)
        {
            var u = Universe.OfSize(n);
            var subsets = FiniteSet.All(u).PowerSet();
            var all = Enumerable.Range(0, n).ToArray();
            var orders = 0;
            for (long code = 0; code < 1L << (n * n); code++)
            {
                var order = PartialOrderAnalysis.Analyze(NaiveRelation.ToRelation(n, code));
                if (!order.IsPartialOrder) continue;
                orders++;
                var m = new NaiveRelation(n, code).M;
                for (var bits = 0; bits < subsets.Count; bits++)
                {
                    var b = bits;
                    var s = all.Where(x => (b >> x & 1) != 0).ToArray();
                    var got = PartialOrderAnalysis.AnalyzeSubset(order, FiniteSet.Of(u, s));
                    var upper = all.Where(a => s.All(x => m[x, a])).ToArray();
                    var lower = all.Where(a => s.All(x => m[a, x])).ToArray();
                    var want = new Dictionary<OrderFeature, int[]>
                    {
                        [OrderFeature.Maximal] = s.Where(a => !s.Any(x => x != a && m[a, x])).ToArray(),
                        [OrderFeature.Minimal] = s.Where(a => !s.Any(x => x != a && m[x, a])).ToArray(),
                        [OrderFeature.Greatest] = s.Where(a => s.All(x => m[x, a])).ToArray(),
                        [OrderFeature.Least] = s.Where(a => s.All(x => m[a, x])).ToArray(),
                        [OrderFeature.UpperBounds] = upper,
                        [OrderFeature.LowerBounds] = lower,
                        [OrderFeature.Supremum] = upper.Where(a => upper.All(x => m[a, x])).ToArray(),
                        [OrderFeature.Infimum] = lower.Where(a => lower.All(x => m[x, a])).ToArray(),
                    };
                    foreach (var f in Features)
                    {
                        CollectionAssert.AreEqual(want[f], got.Of(f), code + " S=" + b + " " + f);
                        // 「無い」と理由がいつも一致し、候補は比べられない 2 つ以上
                        Assert.AreEqual(want[f].Length == 0, got.WhyAbsent(f) != OrderAbsence.None);
                        var c = got.Candidates(f);
                        Assert.AreEqual(got.WhyAbsent(f) == OrderAbsence.SeveralCandidates, c.Count >= 2, code + " S=" + b + " " + f);
                        foreach (var x in c) foreach (var y in c) if (x != y) Assert.IsFalse(m[x, y]);
                        // 根拠の対は、極大・極小だけ「無い」こと、ほかは「ある」こと
                        var absent = f == OrderFeature.Maximal || f == OrderFeature.Minimal;
                        foreach (var p in got.Evidence(f)) Assert.AreEqual(!absent, m[p.First, p.Second]);
                    }
                    // よく知られた性質：最大元があればそれが上限
                    if (got.Greatest.HasValue) Assert.AreEqual(got.Greatest, got.Supremum);
                    if (got.Least.HasValue) Assert.AreEqual(got.Least, got.Infimum);
                }
            }
            Assert.AreEqual(expectedOrders, orders, "ラベル付き半順序の個数（OEIS A001035）");
        }

        // ---- 文章 ----

        private static RelationTexts Texts() => new RelationTexts(Learning.LessonTestData.Load(BinaryRelationLesson.IdText));

        [Test]
        public void 説明は計算した元と無い理由を書く()
        {
            var t = Texts();
            var list = t.Subset(Divides(6, 2, 3), null);
            StringAssert.Contains("S = {2, 3}", list);
            StringAssert.Contains("最大元：無し", list);
            StringAssert.Contains("極大元：{2, 3}", list);
            StringAssert.Contains("上限：6", list);
            StringAssert.Contains("{6} は S に入っていない", t.Subset(Divides(6, 2, 3), OrderFeature.Supremum));
            StringAssert.Contains("{2, 3} が互いに比べられず", t.Subset(Divides(6, 2, 3), OrderFeature.Greatest));
            StringAssert.Contains("上界が無い", t.Subset(Divides(6, 4, 6), OrderFeature.Supremum));
            StringAssert.Contains("{3, 4} が互いに比べられず", t.Subset(Analyze(RelationPresets.NoSupremumExample(RelationPresets.NumberSet(4)), 1, 2), OrderFeature.Supremum));
            StringAssert.Contains("S が空", t.Subset(Divides(6), OrderFeature.Greatest));
            StringAssert.Contains("すべての元が上界でも下界でもある", t.Subset(Divides(6), OrderFeature.UpperBounds));
            StringAssert.Contains("反射律", t.Subset(Analyze(RelationPresets.Build(RelationPresets.Less, RelationPresets.NumberSet(4)), 1), OrderFeature.Supremum));
        }
    }
}
