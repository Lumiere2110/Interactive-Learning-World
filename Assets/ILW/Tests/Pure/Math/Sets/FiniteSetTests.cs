using System;
using System.Linq;
using ILW.Models.Math.Sets;
using NUnit.Framework;

namespace ILW.Tests.Pure.Math.Sets
{
    public class UniverseTests
    {
        [Test]
        public void OfSizeは0からnマイナス1のラベルを持つ()
        {
            var u = Universe.OfSize(3);
            Assert.AreEqual(3, u.Size);
            CollectionAssert.AreEqual(new[] { "0", "1", "2" }, u.Labels);
        }

        [Test]
        public void 要素数0と上限64は受け付ける()
        {
            Assert.AreEqual(0, Universe.OfSize(0).Size);
            Assert.AreEqual(64, Universe.OfSize(64).Size);
        }

        [Test]
        public void 不正な入力は例外で拒否する()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Universe.OfSize(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Universe.OfSize(65));
            Assert.Throws<ArgumentNullException>(() => new Universe(null));
            Assert.Throws<ArgumentException>(() => new Universe(new[] { "a", "a" }));
            Assert.Throws<ArgumentException>(() => new Universe(new[] { "a", "" }));
            Assert.Throws<ArgumentException>(() => new Universe(new[] { "a", null }));
        }

        [Test]
        public void 同じラベル列の全体集合は等しい()
        {
            Assert.AreEqual(new Universe(new[] { "a", "b" }), new Universe(new[] { "a", "b" }));
            Assert.AreNotEqual(new Universe(new[] { "a", "b" }), new Universe(new[] { "b", "a" }));
        }

        [Test]
        public void 範囲外のインデックスは例外()
        {
            var u = Universe.OfSize(2);
            Assert.Throws<ArgumentOutOfRangeException>(() => u.LabelOf(2));
            Assert.Throws<ArgumentOutOfRangeException>(() => u.LabelOf(-1));
            Assert.AreEqual(-1, u.IndexOf("z"));
        }
    }

    public class FiniteSetTests
    {
        // U = {a,b,c,d,e}, A = {a,b,c}, B = {b,d}（手計算の基準）
        private static readonly Universe U = new Universe(new[] { "a", "b", "c", "d", "e" });
        private static FiniteSet S(params string[] l) => FiniteSet.OfLabels(U, l);
        private static readonly FiniteSet A = S("a", "b", "c");
        private static readonly FiniteSet B = S("b", "d");

        [Test]
        public void 集合演算は手計算と一致する()
        {
            Assert.AreEqual(S("a", "b", "c", "d"), A.Union(B), "A∪B");
            Assert.AreEqual(S("b"), A.Intersect(B), "A∩B");
            Assert.AreEqual(S("a", "c"), A.Except(B), "A\\B");
            Assert.AreEqual(S("d"), B.Except(A), "B\\A");
            Assert.AreEqual(S("a", "c", "d"), A.SymmetricExcept(B), "A△B");
            Assert.AreEqual(S("d", "e"), A.Complement(), "Aᶜ");
            Assert.AreEqual(3, A.Count);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, A.Elements);
        }

        [Test]
        public void 表記はラベルを使い空集合は記号で表す()
        {
            Assert.AreEqual("{a, b, c}", A.ToString());
            Assert.AreEqual("∅", FiniteSet.Empty(U).ToString());
        }

        [Test]
        public void 重複した要素は1つとみなす()
        {
            Assert.AreEqual(S("a"), FiniteSet.Of(U, 0, 0, 0));
            Assert.AreEqual(1, FiniteSet.Of(U, 0, 0).Count);
        }

        [Test]
        public void 部分集合の判定()
        {
            Assert.IsTrue(S("b").IsSubsetOf(A));
            Assert.IsTrue(A.IsSubsetOf(A), "A⊆A は常に真");
            Assert.IsFalse(A.IsProperSubsetOf(A), "A⊊A は常に偽");
            Assert.IsTrue(FiniteSet.Empty(U).IsSubsetOf(B), "∅ はすべての集合の部分集合");
            Assert.IsFalse(B.IsSubsetOf(A));
        }

        [Test]
        public void 直積は辞書式順で要素数は積になる()
        {
            var p = A.CartesianProduct(B);
            Assert.AreEqual(6, p.Count);
            CollectionAssert.AreEqual(
                new[] { new OrderedPair(0, 1), new OrderedPair(0, 3), new OrderedPair(1, 1),
                        new OrderedPair(1, 3), new OrderedPair(2, 1), new OrderedPair(2, 3) }, p);
            Assert.AreEqual(0, A.CartesianProduct(FiniteSet.Empty(U)).Count, "A×∅ = ∅");
        }

        [Test]
        public void 冪集合は2のn乗個で空集合と自分自身を含む()
        {
            var p = A.PowerSet();
            Assert.AreEqual(8, p.Count);
            Assert.AreEqual(FiniteSet.Empty(U), p.First());
            Assert.AreEqual(A, p.Last());
            Assert.AreEqual(8, p.Distinct().Count(), "部分集合に重複が無い");
            Assert.IsTrue(p.All(s => s.IsSubsetOf(A)));
        }

        [Test]
        public void 空集合の冪集合は空集合だけを要素に持つ()
        {
            var p = FiniteSet.Empty(U).PowerSet();
            Assert.AreEqual(1, p.Count);
            Assert.IsTrue(p[0].IsEmpty);
        }

        [Test]
        public void 冪集合の要素数上限を超えると例外()
        {
            var big = FiniteSet.All(Universe.OfSize(FiniteSet.MaxPowerSetElements + 1));
            Assert.Throws<InvalidOperationException>(() => big.PowerSet());
            Assert.AreEqual(1 << 16, FiniteSet.All(Universe.OfSize(16)).PowerSet().Count);
        }

        [Test]
        public void 異なる全体集合の集合どうしは演算できない()
        {
            var other = FiniteSet.All(Universe.OfSize(5));
            Assert.Throws<ArgumentException>(() => A.Union(other));
            Assert.Throws<ArgumentNullException>(() => A.Union(null));
        }

        [Test]
        public void 不正な要素は例外()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => FiniteSet.Of(U, 5));
            Assert.Throws<ArgumentException>(() => FiniteSet.OfLabels(U, "z"));
            Assert.Throws<ArgumentOutOfRangeException>(() => A.Contains(-1));
        }

        [Test]
        public void 要素数64でも最上位ビットを正しく扱う()
        {
            var u = Universe.OfSize(64);
            var all = FiniteSet.All(u);
            Assert.AreEqual(64, all.Count);
            Assert.IsTrue(all.Contains(63));
            Assert.IsTrue(all.Complement().IsEmpty);
            Assert.AreEqual(1, FiniteSet.Of(u, 63).Count);
        }

        // 基準：ド・モルガンの法則・分配法則などを U={0..3} のすべての部分集合の組（16×16）で確認
        [Test]
        public void 集合の法則が全組み合わせで成り立つ()
        {
            var u = Universe.OfSize(4);
            var subsets = FiniteSet.All(u).PowerSet();
            foreach (var x in subsets)
            {
                Assert.AreEqual(x, x.Complement().Complement(), "(Xᶜ)ᶜ = X");
                foreach (var y in subsets)
                {
                    Assert.AreEqual(x.Union(y).Complement(), x.Complement().Intersect(y.Complement()), "(X∪Y)ᶜ = Xᶜ∩Yᶜ");
                    Assert.AreEqual(x.Intersect(y).Complement(), x.Complement().Union(y.Complement()), "(X∩Y)ᶜ = Xᶜ∪Yᶜ");
                    Assert.AreEqual(x.Except(y), x.Intersect(y.Complement()), "X\\Y = X∩Yᶜ");
                    Assert.AreEqual(x.Count + y.Count, x.Union(y).Count + x.Intersect(y).Count, "包除原理");
                    Assert.AreEqual(x.Count * y.Count, x.CartesianProduct(y).Count, "|X×Y| = |X||Y|");
                    Assert.AreEqual(x.IsSubsetOf(y), x.Union(y).Equals(y), "X⊆Y ⇔ X∪Y=Y");
                }
            }
        }
    }
}
