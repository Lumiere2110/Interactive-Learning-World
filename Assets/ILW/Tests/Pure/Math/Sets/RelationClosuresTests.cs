using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Models.Math.Sets;
using NUnit.Framework;

namespace ILW.Tests.Pure.Math.Sets
{
    public class RelationClosuresTests
    {
        private static OrderedPair P(int a, int b) => new OrderedPair(a, b);
        private static readonly Universe U4 = Universe.OfSize(4);

        [Test]
        public void 閉包は手計算と一致する()
        {
            // R = {(0,1),(1,2),(2,3)}（一本道）
            var r = BinaryRelation.FromPairs(U4, new[] { P(0, 1), P(1, 2), P(2, 3) });
            CollectionAssert.AreEqual(new[] { P(0, 0), P(0, 1), P(1, 1), P(1, 2), P(2, 2), P(2, 3), P(3, 3) },
                RelationClosures.Reflexive(r).Pairs);
            CollectionAssert.AreEqual(new[] { P(0, 1), P(1, 0), P(1, 2), P(2, 1), P(2, 3), P(3, 2) },
                RelationClosures.Symmetric(r).Pairs);
            CollectionAssert.AreEqual(new[] { P(0, 1), P(0, 2), P(0, 3), P(1, 2), P(1, 3), P(2, 3) },
                RelationClosures.Transitive(r).Pairs);
            Assert.AreEqual(BinaryRelation.Full(U4), RelationClosures.Equivalence(r), "全部つながっているので1つの類");
        }

        [Test]
        public void 循環があると推移閉包にループが入る()
        {
            var r = BinaryRelation.FromPairs(U4, new[] { P(0, 1), P(1, 0) });
            CollectionAssert.AreEqual(new[] { P(0, 0), P(0, 1), P(1, 0), P(1, 1) }, RelationClosures.Transitive(r).Pairs);
        }

        [Test]
        public void Warshallのステップは手計算と一致する()
        {
            // R = {(0,1),(1,2),(2,3)}
            var r = BinaryRelation.FromPairs(U4, new[] { P(0, 1), P(1, 2), P(2, 3) });
            var steps = RelationClosures.TransitiveSteps(r);
            Assert.AreEqual(4, steps.Count);
            CollectionAssert.IsEmpty(steps[0].Added, "k=0：0 に入る辺が無い");
            CollectionAssert.AreEqual(new[] { P(0, 2) }, steps[1].Added, "k=1：(0,1),(1,2) → (0,2)");
            CollectionAssert.AreEqual(new[] { P(0, 3), P(1, 3) }, steps[2].Added, "k=2：(0,2),(2,3) と (1,2),(2,3)");
            CollectionAssert.IsEmpty(steps[3].Added, "k=3：3 から出る辺が無い");
            Assert.AreEqual(r, steps[0].Before);
        }

        [Test]
        public void 境界_空集合と空関係()
        {
            var u0 = Universe.OfSize(0);
            CollectionAssert.IsEmpty(RelationClosures.TransitiveSteps(BinaryRelation.Empty(u0)));
            Assert.AreEqual(BinaryRelation.Empty(u0), RelationClosures.Transitive(BinaryRelation.Empty(u0)));
            Assert.AreEqual(BinaryRelation.Empty(U4), RelationClosures.Transitive(BinaryRelation.Empty(U4)));
            Assert.AreEqual(BinaryRelation.Identity(U4), RelationClosures.Equivalence(BinaryRelation.Empty(U4)), "どれもつながらない→各要素が1人の類");
        }

        [Test]
        public void 不正な入力は例外()
        {
            Assert.Throws<ArgumentNullException>(() => RelationClosures.Reflexive(null));
            Assert.Throws<ArgumentNullException>(() => RelationClosures.Symmetric(null));
            Assert.Throws<ArgumentNullException>(() => RelationClosures.Transitive(null));
            Assert.Throws<ArgumentNullException>(() => RelationClosures.TransitiveSteps(null));
        }

        // ---- 基準：閉包の定義「R を含み性質 P を持つ関係すべての共通部分（=最小のもの）」と総当たり比較 ----

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void 閉包は性質を持つ上位集合すべての共通部分と一致する(int n)
        {
            var all = Enumerable.Range(0, 1 << (n * n)).Select(c => NaiveRelation.ToRelation(n, c)).ToList();
            var u = Universe.OfSize(n);

            bool IsEquivalence(BinaryRelation s) =>
                RelationProperties.Holds(s, RelationProperty.Reflexive) &&
                RelationProperties.Holds(s, RelationProperty.Symmetric) &&
                RelationProperties.Holds(s, RelationProperty.Transitive);

            var cases = new (string name, Func<BinaryRelation, bool> has, Func<BinaryRelation, BinaryRelation> closure)[]
            {
                ("反射", s => RelationProperties.Holds(s, RelationProperty.Reflexive), RelationClosures.Reflexive),
                ("対称", s => RelationProperties.Holds(s, RelationProperty.Symmetric), RelationClosures.Symmetric),
                ("推移", s => RelationProperties.Holds(s, RelationProperty.Transitive), RelationClosures.Transitive),
                ("同値", IsEquivalence, RelationClosures.Equivalence),
            };

            foreach (var (name, has, closure) in cases)
            {
                var withProperty = all.Where(has).ToList();
                foreach (var r in all)
                {
                    var expected = BinaryRelation.Full(u);
                    foreach (var s in withProperty)
                        if (r.IsSubsetOf(s)) expected = expected.Intersect(s);
                    Assert.AreEqual(expected, closure(r), name + "閉包 / " + r);
                }
            }
        }

        // ---- 基準：推移閉包 = R ∪ R² ∪ … ∪ Rⁿ（経路の長さで数える素朴な計算）----

        [Test]
        public void 推移閉包は経路のべき乗の和と一致する_n4の全関係()
        {
            const int n = 4;
            for (long code = 0; code < 1L << (n * n); code++)
            {
                var r = NaiveRelation.ToRelation(n, code);
                var power = r;
                var sum = r;
                for (var k = 2; k <= n; k++)
                {
                    power = power.Then(r);
                    sum = sum.Union(power);
                }
                Assert.AreEqual(sum, RelationClosures.Transitive(r), r.ToString());
            }
        }

        // ---- Warshall のステップの性質（表示・解説がステップを信じてよいこと）----

        [Test]
        public void Warshallの各ステップは整合している()
        {
            var rnd = new Random(2026);
            var inputs = Enumerable.Range(0, 1 << 9).Select(c => NaiveRelation.ToRelation(3, c))
                .Concat(Enumerable.Range(0, 300).Select(_ =>
                    BinaryRelation.FromPredicate(Universe.OfSize(6), (a, b) => rnd.Next(5) == 0)));
            foreach (var r in inputs)
            {
                var steps = RelationClosures.TransitiveSteps(r);
                Assert.AreEqual(r.Size, steps.Count);
                for (var i = 0; i < steps.Count; i++)
                {
                    var s = steps[i];
                    Assert.AreEqual(i, s.Via);
                    Assert.AreEqual(i == 0 ? r : steps[i - 1].After, s.Before, "前のステップの結果から始まる");
                    // After = Before ∪ Added で、Added は Before に無かった対
                    Assert.AreEqual(s.After, BinaryRelation.FromPairs(r.Carrier, s.Before.Pairs.Concat(s.Added)));
                    Assert.IsFalse(s.Added.Any(s.Before.Contains));
                    Assert.AreEqual(s.Added.Count, s.Added.Distinct().Count());
                    CollectionAssert.IsOrdered(s.Added);
                    // 加わった対は「i→k と k→j」が Before にあったもの
                    foreach (var p in s.Added)
                        Assert.IsTrue(s.Before.Contains(p.First, s.Via) && s.Before.Contains(s.Via, p.Second), p + " via " + s.Via);
                }
                if (steps.Count > 0)
                    Assert.IsTrue(RelationProperties.Holds(steps[steps.Count - 1].After, RelationProperty.Transitive));
            }
        }
    }
}
