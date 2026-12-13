using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Models.Math.Sets;
using NUnit.Framework;

namespace ILW.Tests.Pure.Math.Sets
{
    public class RelationPropertiesTests
    {
        private static OrderedPair P(int a, int b) => new OrderedPair(a, b);
        private static readonly Universe U4 = Universe.OfSize(4);

        private static void AssertProps(BinaryRelation r, bool refl, bool irrefl, bool sym, bool antisym, bool asym, bool trans)
        {
            var expected = new Dictionary<RelationProperty, bool>
            {
                { RelationProperty.Reflexive, refl }, { RelationProperty.Irreflexive, irrefl },
                { RelationProperty.Symmetric, sym }, { RelationProperty.Antisymmetric, antisym },
                { RelationProperty.Asymmetric, asym }, { RelationProperty.Transitive, trans },
            };
            foreach (var c in RelationProperties.CheckAll(r))
            {
                Assert.AreEqual(expected[c.Property], c.Holds, c.Property + " / " + r);
                Assert.AreEqual(c.Holds, c.Counterexample == null, "成り立たないときだけ反例がある");
            }
        }

        // ---- 正常：よく知られた関係（手で判定した値）----

        [Test]
        public void 小なりイコールは半順序()
            => AssertProps(BinaryRelation.FromPredicate(U4, (a, b) => a <= b), true, false, false, true, false, true);

        [Test]
        public void 小なりは狭義の順序()
            => AssertProps(BinaryRelation.FromPredicate(U4, (a, b) => a < b), false, true, false, true, true, true);

        [Test]
        public void 等号は同値関係でありかつ反対称()
            => AssertProps(BinaryRelation.Identity(U4), true, false, true, true, false, true);

        [Test]
        public void 法3の合同は同値関係()
            => AssertProps(BinaryRelation.FromPredicate(Universe.OfSize(6), (a, b) => (a - b) % 3 == 0), true, false, true, false, false, true);

        [Test]
        public void 整除関係は半順序()
        {
            // A = {1,...,6}、a | b（a が b を割り切る）
            var u = new Universe(new[] { "1", "2", "3", "4", "5", "6" });
            AssertProps(BinaryRelation.FromPredicate(u, (a, b) => (b + 1) % (a + 1) == 0), true, false, false, true, false, true);
        }

        [Test]
        public void 不等号は対称だが推移的でない()
            => AssertProps(BinaryRelation.FromPredicate(U4, (a, b) => a != b), false, true, true, false, false, false);

        // ---- 境界 ----

        [Test]
        public void 空集合上の関係はすべての性質を満たす_空虚な真()
            => AssertProps(BinaryRelation.Empty(Universe.OfSize(0)), true, true, true, true, true, true);

        [Test]
        public void 空でない集合上の空関係は反射律以外を満たす()
            => AssertProps(BinaryRelation.Empty(U4), false, true, true, true, true, true);

        [Test]
        public void 全関係は反射_対称_推移()
            => AssertProps(BinaryRelation.Full(U4), true, false, true, false, false, true);

        [Test]
        public void 要素1つの集合()
        {
            var u = Universe.OfSize(1);
            AssertProps(BinaryRelation.Empty(u), false, true, true, true, true, true);
            AssertProps(BinaryRelation.Full(u), true, false, true, true, false, true);
        }

        [Test]
        public void 反射的だが推移的でない最小の例()
        {
            // {0,1,2} 上：I ∪ {(0,1),(1,2)} は (0,2) が無いので推移的でない
            var r = BinaryRelation.Identity(Universe.OfSize(3)).With(0, 1).With(1, 2);
            AssertProps(r, true, false, false, true, false, false);
        }

        // ---- 反例の中身 ----

        [Test]
        public void 推移律の反例は辞書式で最初の三つ組()
        {
            var r = BinaryRelation.FromPairs(U4, new[] { P(1, 2), P(2, 3), P(0, 1), P(1, 3) });
            var ce = RelationProperties.Check(r, RelationProperty.Transitive).Counterexample;
            // (0,1),(1,2) があるのに (0,2) が無い：a=0 が最小
            CollectionAssert.AreEqual(new[] { P(0, 1), P(1, 2) }, ce.Present);
            CollectionAssert.AreEqual(new[] { P(0, 2) }, ce.Missing);
        }

        [Test]
        public void 対称律と反射律の反例()
        {
            var r = BinaryRelation.FromPairs(U4, new[] { P(2, 1), P(0, 0) });
            var sym = RelationProperties.Check(r, RelationProperty.Symmetric).Counterexample;
            CollectionAssert.AreEqual(new[] { P(2, 1) }, sym.Present);
            CollectionAssert.AreEqual(new[] { P(1, 2) }, sym.Missing);
            var refl = RelationProperties.Check(r, RelationProperty.Reflexive).Counterexample;
            CollectionAssert.IsEmpty(refl.Present);
            CollectionAssert.AreEqual(new[] { P(1, 1) }, refl.Missing);
        }

        [Test]
        public void 非対称律はループ1本でも破れる()
        {
            var ce = RelationProperties.Check(BinaryRelation.Empty(U4).With(2, 2), RelationProperty.Asymmetric).Counterexample;
            CollectionAssert.AreEqual(new[] { P(2, 2) }, ce.Present);
            Assert.IsTrue(RelationProperties.Holds(BinaryRelation.Empty(U4).With(2, 2), RelationProperty.Antisymmetric), "反対称律はループを許す");
        }

        [Test]
        public void 反例のリストは書き換えられない()
        {
            var ce = RelationProperties.Check(BinaryRelation.Empty(U4), RelationProperty.Reflexive).Counterexample;
            Assert.Throws<NotSupportedException>(() => ((IList<OrderedPair>)ce.Missing)[0] = P(3, 3));
        }

        // ---- 不正 ----

        [Test]
        public void 不正な入力は例外()
        {
            Assert.Throws<ArgumentNullException>(() => RelationProperties.CheckAll(null));
            Assert.Throws<ArgumentOutOfRangeException>(() => RelationProperties.Check(BinaryRelation.Empty(U4), (RelationProperty)99));
        }

        // ---- 基準値との比較 ----

        // n≤3 のすべての関係（n=3 で 512 通り）で、定義どおりの素朴な判定と結果・反例が完全に一致すること
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void 全関係で定義どおりの判定と一致する(int n)
        {
            for (long code = 0; code < 1L << (n * n); code++)
            {
                var r = NaiveRelation.ToRelation(n, code);
                var naive = new NaiveRelation(n, code).Checkers();
                foreach (var check in RelationProperties.CheckAll(r))
                {
                    var holds = naive[check.Property](out var present, out var missing);
                    Assert.AreEqual(holds, check.Holds, check.Property + " / " + r);
                    if (holds) continue;
                    CollectionAssert.AreEqual(present, check.Counterexample.Present, "反例(Present) " + check.Property + " / " + r);
                    CollectionAssert.AreEqual(missing, check.Counterexample.Missing, "反例(Missing) " + check.Property + " / " + r);
                    Assert.IsTrue(check.Counterexample.Present.All(r.Contains), "Present の対は R に入っている");
                    Assert.IsFalse(check.Counterexample.Missing.Any(r.Contains), "Missing の対は R に無い");
                }
            }
        }

        // 性質ごとの関係の個数を、組合せの公式・OEIS の既知の値と比較（n=0〜4、n=4 は 65536 通り）
        //   反射的・非反射的 2^(n²−n) / 対称 2^(n(n+1)/2) / 反対称 2^n·3^(n(n−1)/2)（OEIS A083667）/ 非対称 3^(n(n−1)/2)
        //   推移的 OEIS A006905 / 同値関係 = ベル数 OEIS A000110 / 半順序 OEIS A001035
        [TestCase(0, 1, 1, 1, 1, 1, 1, 1, 1)]
        [TestCase(1, 1, 1, 2, 2, 1, 2, 1, 1)]
        [TestCase(2, 4, 4, 8, 12, 3, 13, 2, 3)]
        [TestCase(3, 64, 64, 64, 216, 27, 171, 5, 19)]
        [TestCase(4, 4096, 4096, 1024, 11664, 729, 3994, 15, 219)]
        public void 性質ごとの関係の個数が既知の値と一致する(int n, int refl, int irrefl, int sym, int antisym, int asym,
            int trans, int equivalence, int partialOrder)
        {
            int cRefl = 0, cIrrefl = 0, cSym = 0, cAnti = 0, cAsym = 0, cTrans = 0, cEq = 0, cPo = 0;
            for (long code = 0; code < 1L << (n * n); code++)
            {
                var h = RelationProperties.CheckAll(NaiveRelation.ToRelation(n, code)).ToDictionary(c => c.Property, c => c.Holds);
                if (h[RelationProperty.Reflexive]) cRefl++;
                if (h[RelationProperty.Irreflexive]) cIrrefl++;
                if (h[RelationProperty.Symmetric]) cSym++;
                if (h[RelationProperty.Antisymmetric]) cAnti++;
                if (h[RelationProperty.Asymmetric]) cAsym++;
                if (h[RelationProperty.Transitive]) cTrans++;
                if (h[RelationProperty.Reflexive] && h[RelationProperty.Symmetric] && h[RelationProperty.Transitive]) cEq++;
                if (h[RelationProperty.Reflexive] && h[RelationProperty.Antisymmetric] && h[RelationProperty.Transitive]) cPo++;
            }
            Assert.AreEqual(refl, cRefl, "反射的");
            Assert.AreEqual(irrefl, cIrrefl, "非反射的");
            Assert.AreEqual(sym, cSym, "対称");
            Assert.AreEqual(antisym, cAnti, "反対称");
            Assert.AreEqual(asym, cAsym, "非対称");
            Assert.AreEqual(trans, cTrans, "推移的");
            Assert.AreEqual(equivalence, cEq, "同値関係");
            Assert.AreEqual(partialOrder, cPo, "半順序");
        }
    }
}
