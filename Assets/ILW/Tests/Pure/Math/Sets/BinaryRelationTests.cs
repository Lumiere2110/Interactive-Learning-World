using System;
using System.Linq;
using ILW.Models.Math.Sets;
using NUnit.Framework;

namespace ILW.Tests.Pure.Math.Sets
{
    public class BinaryRelationTests
    {
        private static readonly Universe U3 = Universe.OfSize(3);
        private static OrderedPair P(int a, int b) => new OrderedPair(a, b);

        [Test]
        public void 基本の関係の対()
        {
            Assert.AreEqual(0, BinaryRelation.Empty(U3).Count);
            CollectionAssert.AreEqual(new[] { P(0, 0), P(1, 1), P(2, 2) }, BinaryRelation.Identity(U3).Pairs);
            Assert.AreEqual(9, BinaryRelation.Full(U3).Count);
        }

        [Test]
        public void 対の追加削除と反転は元の関係を変えない()
        {
            var r = BinaryRelation.Empty(U3);
            var r2 = r.With(0, 1);
            Assert.IsFalse(r.Contains(0, 1), "不変であること");
            Assert.IsTrue(r2.Contains(0, 1));
            Assert.IsFalse(r2.Contains(1, 0), "(0,1) と (1,0) は別の対");
            Assert.AreEqual(r, r2.Without(0, 1));
            Assert.AreEqual(r, r2.Toggle(0, 1));
            Assert.AreEqual(r2, r2.With(0, 1), "既にある対の追加は変化なし");
        }

        [Test]
        public void 対の列と行列は同じ内容を表す()
        {
            var r = BinaryRelation.FromPairs(U3, new[] { P(2, 0), P(0, 1), P(0, 1) });
            CollectionAssert.AreEqual(new[] { P(0, 1), P(2, 0) }, r.Pairs, "辞書式順・重複なし");
            Assert.AreEqual(2, r.Count);
            Assert.AreEqual(FiniteSet.Of(U3, 1), r.Successors(0));
            Assert.AreEqual("{(0,1), (2,0)}", r.ToString());
            Assert.AreEqual("∅", BinaryRelation.Empty(U3).ToString());
        }

        [Test]
        public void 逆関係と合成は手計算と一致する()
        {
            // R = {(0,1),(1,2)}, S = {(1,1),(2,0)}
            var r = BinaryRelation.FromPairs(U3, new[] { P(0, 1), P(1, 2) });
            var s = BinaryRelation.FromPairs(U3, new[] { P(1, 1), P(2, 0) });
            CollectionAssert.AreEqual(new[] { P(1, 0), P(2, 1) }, r.Inverse().Pairs);
            // R のあとに S：0R1,1S1 → (0,1)；1R2,2S0 → (1,0)
            CollectionAssert.AreEqual(new[] { P(0, 1), P(1, 0) }, r.Then(s).Pairs);
            // S のあとに R：1S1,1R2 → (1,2)；2S0,0R1 → (2,1)
            CollectionAssert.AreEqual(new[] { P(1, 2), P(2, 1) }, s.Then(r).Pairs);
            CollectionAssert.AreEqual(new[] { P(0, 2) }, r.Then(r).Pairs, "R²");
        }

        [Test]
        public void 不正な入力は例外()
        {
            var r = BinaryRelation.Empty(U3);
            Assert.Throws<ArgumentOutOfRangeException>(() => r.Contains(3, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => r.With(0, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => BinaryRelation.FromPairs(U3, new[] { P(0, 3) }));
            Assert.Throws<ArgumentException>(() => r.Union(BinaryRelation.Empty(Universe.OfSize(2))));
            Assert.Throws<ArgumentNullException>(() => r.Then(null));
            Assert.Throws<ArgumentNullException>(() => BinaryRelation.FromPredicate(U3, null));
        }

        [Test]
        public void 要素数0の関係は空()
        {
            var r = BinaryRelation.Full(Universe.OfSize(0));
            Assert.AreEqual(0, r.Count);
            Assert.AreEqual(BinaryRelation.Empty(Universe.OfSize(0)), r);
        }

        [Test]
        public void 要素数64でも最後の要素を扱える()
        {
            var u = Universe.OfSize(64);
            var r = BinaryRelation.Empty(u).With(63, 63).With(0, 63);
            Assert.IsTrue(r.Contains(63, 63));
            Assert.AreEqual(64 * 64, BinaryRelation.Full(u).Count);
            CollectionAssert.AreEqual(new[] { P(63, 0) }, r.Inverse().Pairs.Where(p => !p.IsDiagonal));
        }

        // 基準：n=2 のすべての関係（16個）の組で代数法則を確認
        [Test]
        public void 関係の代数法則が全組み合わせで成り立つ()
        {
            const int n = 2;
            var all = Enumerable.Range(0, 1 << (n * n)).Select(c => NaiveRelation.ToRelation(n, c)).ToList();
            var id = BinaryRelation.Identity(Universe.OfSize(n));
            foreach (var r in all)
            {
                Assert.AreEqual(r, r.Inverse().Inverse(), "(R⁻¹)⁻¹ = R");
                Assert.AreEqual(r, r.Then(id), "R;I = R");
                Assert.AreEqual(r, id.Then(r), "I;R = R");
                foreach (var s in all)
                {
                    Assert.AreEqual(r.Then(s).Inverse(), s.Inverse().Then(r.Inverse()), "(R;S)⁻¹ = S⁻¹;R⁻¹");
                    Assert.AreEqual(r.IsSubsetOf(s), r.Union(s).Equals(s), "R⊆S ⇔ R∪S=S");
                    foreach (var t in all)
                        Assert.AreEqual(r.Then(s).Then(t), r.Then(s.Then(t)), "合成の結合律");
                }
            }
        }

        // 基準：合成の定義 {(a,c) | ∃b aRb ∧ bSc} を素朴に書いたものと n=3 の多数の組で比較
        [Test]
        public void 合成は定義どおりの素朴な計算と一致する()
        {
            const int n = 3;
            var rnd = new Random(12345);
            for (var i = 0; i < 2000; i++)
            {
                long cr = rnd.Next(1 << 9), cs = rnd.Next(1 << 9);
                var r = new NaiveRelation(n, cr); var s = new NaiveRelation(n, cs);
                var expected = BinaryRelation.FromPredicate(Universe.OfSize(n),
                    (a, c) => Enumerable.Range(0, n).Any(b => r.M[a, b] && s.M[b, c]));
                Assert.AreEqual(expected, NaiveRelation.ToRelation(n, cr).Then(NaiveRelation.ToRelation(n, cs)));
            }
        }
    }
}
