using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ILW.Models.Math.Counting;
using ILW.Models.Math.Functions;
using ILW.Models.Math.Logic;
using ILW.Models.Math.Numbers;
using NUnit.Framework;

namespace ILW.Tests.Pure.Math
{
    /// <summary>
    /// 情報数学の計算。手計算の例は docs/CURRICULUM.md §2-2〜2-5（カリキュラムの原稿）の値で、
    /// そのほかは定義どおりの総当たりと比べる（計算と同じ式では確かめない）。
    /// </summary>
    public class DiscreteModelTests
    {
        private static readonly Proposition P = Proposition.Variable(0), Q = Proposition.Variable(1);
        private static Proposition Not(Proposition x) => Proposition.Not(x);
        private static Proposition C(Connective c, Proposition a, Proposition b) => Proposition.Combine(c, a, b);

        // ---- 命題論理 ----

        [Test]
        public void 書き出しは_1通りも無い設定や選ぶ数が多い設定でも_すぐ終わる()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (var n = 0; n <= 12; n++)
                for (var r = 0; r <= 12; r++)
                    foreach (var ordered in new[] { true, false })
                        if (Combinatorics.Count(n, r, ordered, false) <= 120) Assert.AreEqual(Combinatorics.Count(n, r, ordered, false), Combinatorics.Enumerate(n, r, ordered, false).Count(), n + "," + r);
            Assert.Less(clock.Elapsed.TotalSeconds, 3.0);
        }

        [Test]
        public void 真理値表_カリキュラムの例_FとGは同値で標準形も合う()
        {
            var f = C(Connective.Or, Not(C(Connective.Implies, P, Q)), C(Connective.And, Not(P), Q));
            var g = C(Connective.Xor, P, Q);
            var t = new TruthTable(f.VariableMask);
            Assert.AreEqual("¬(P ⇒ Q) ∨ (¬P ∧ Q)", f.ToString());
            CollectionAssert.AreEqual(new[] { false, true, true, false }, t.Column(f));
            CollectionAssert.AreEqual(t.Column(f), t.Column(g));
            Assert.AreEqual("(P ∧ ¬Q) ∨ (¬P ∧ Q)", t.Dnf(t.Column(f)));
            Assert.AreEqual("(¬P ∨ ¬Q) ∧ (P ∨ Q)", t.Cnf(t.Column(f)));
        }

        [Test]
        public void 含意は前件が偽なら真_対偶だけが同値_ドモルガン()
        {
            var t = TruthTable.OfFirst(2);
            var imp = t.Column(C(Connective.Implies, P, Q));
            CollectionAssert.AreEqual(new[] { true, false, true, true }, imp);
            CollectionAssert.AreEqual(imp, t.Column(C(Connective.Implies, Not(Q), Not(P))), "対偶");
            CollectionAssert.AreNotEqual(imp, t.Column(C(Connective.Implies, Q, P)), "逆");
            CollectionAssert.AreNotEqual(imp, t.Column(C(Connective.Implies, Not(P), Not(Q))), "裏");
            CollectionAssert.AreEqual(t.Column(Not(C(Connective.And, P, Q))), t.Column(C(Connective.Or, Not(P), Not(Q))));
            CollectionAssert.AreEqual(t.Column(Not(C(Connective.Or, P, Q))), t.Column(C(Connective.And, Not(P), Not(Q))));
            Assert.AreEqual(PropositionClass.Tautology, TruthTable.Classify(t.Column(C(Connective.Or, P, Not(P)))));
            Assert.AreEqual(PropositionClass.Contradiction, TruthTable.Classify(t.Column(C(Connective.And, P, Not(P)))));
        }

        [Test]
        public void 標準形は_どんな表でも_もとの表と同じ真偽になる()
        {
            for (var n = 1; n <= 3; n++)
            {
                var t = TruthTable.OfFirst(n);
                for (var bits = 0; bits < 1 << t.RowCount; bits++)
                {
                    var column = Enumerable.Range(0, t.RowCount).Select(r => (bits >> r & 1) == 1).ToArray();
                    for (var r = 0; r < t.RowCount; r++)
                    {
                        var a = t.Assignment(r);
                        var dnf = Enumerable.Range(0, t.RowCount).Where(i => column[i]).Any(i => t.Minterm(i).All(x => x.Evaluate(a)));
                        var cnf = Enumerable.Range(0, t.RowCount).Where(i => !column[i]).All(i => t.Maxterm(i).Any(x => x.Evaluate(a)));
                        Assert.AreEqual(column[r], dnf); Assert.AreEqual(column[r], cnf);
                    }
                    Assert.AreEqual(bits == 0, t.Dnf(column) == null);
                }
            }
        }

        // ---- 述語と写像 ----

        [Test]
        public void 量化子の順序_カリキュラムの例_等しいという述語()
        {
            var r = new FiniteRelation(new[] { 1, 2, 4 }, 3);
            Assert.IsTrue(r.ForAllExists); Assert.IsFalse(r.ExistsForAll);
        }

        [Test]
        public void 量化子は_3かける3のすべての述語で_定義どおり()
        {
            for (var bits = 0; bits < 512; bits++)
            {
                var r = new FiniteRelation(new[] { bits & 7, bits >> 3 & 7, bits >> 6 & 7 }, 3);
                var e = Enumerable.Range(0, 3).ToList();
                bool Holds(int x, int y) => (bits >> (3 * x + y) & 1) == 1;
                Assert.AreEqual(e.All(x => e.Any(y => Holds(x, y))), r.ForAllExists);
                Assert.AreEqual(e.Any(y => e.All(x => Holds(x, y))), r.ExistsForAll);
                Assert.AreEqual(e.All(y => e.Any(x => Holds(x, y))), r.TargetWithoutAny == null);
                Assert.AreEqual(e.Any(x => e.All(y => Holds(x, y))), r.RowWithAll != null);
                if (r.ExistsForAll) Assert.IsTrue(r.ForAllExists, "∃y∀x なら ∀x∃y");
                Assert.AreEqual(e.All(x => e.Count(y => Holds(x, y)) == 1), r.IsMap);
            }
        }

        [Test]
        public void 写像の合成_カリキュラムの例()
        {
            FiniteRelation f = FiniteRelation.Map(4, 0, 2, 1), g = FiniteRelation.Map(3, 0, 1, 2, 0);
            Assert.IsTrue(f.IsInjective); Assert.IsFalse(f.IsSurjective); Assert.AreEqual(3, f.TargetWithoutAny);
            Assert.IsFalse(g.IsInjective); Assert.IsTrue(g.IsSurjective); Assert.AreEqual((0, 3, 0), g.Collision);
            var h = f.Then(g);
            CollectionAssert.AreEqual(new[] { 0, 2, 1 }, Enumerable.Range(0, 3).Select(h.Apply));
            Assert.IsTrue(h.IsBijective);
            CollectionAssert.AreEqual(new[] { 0, 2, 1 }, Enumerable.Range(0, 3).Select(h.Inverse().Apply));
        }

        [Test]
        public void 単射_全射は_すべての写像で定義どおり_個数も公式と合う()
        {
            foreach (var (a, b) in new[] { (3, 4), (4, 3), (3, 3) })
            {
                int injective = 0, surjective = 0;
                foreach (var m in Combinatorics.Enumerate(b, a, true, true))
                {
                    var f = FiniteRelation.Map(b, m);
                    Assert.AreEqual(m.Distinct().Count() == a, f.IsInjective);
                    Assert.AreEqual(m.Distinct().Count() == b, f.IsSurjective);
                    if (f.IsInjective) injective++;
                    if (f.IsSurjective) surjective++;
                }
                Assert.AreEqual(Combinatorics.Permutations(b, a), injective);
                Assert.AreEqual(a == 4 ? 36 : a < b ? 0 : 6, surjective); // 4 個から 3 個への全射は 3^4 − 3·2^4 + 3 = 36
            }
        }

        [Test]
        public void 写像でないものは_合成も逆もできない()
        {
            var two = new FiniteRelation(new[] { 3, 1 }, 2);
            Assert.IsFalse(two.IsMap); Assert.AreEqual(0, two.RowWithMany); Assert.IsFalse(two.IsInjective);
            Assert.Throws<InvalidOperationException>(() => two.Then(two));
            Assert.Throws<InvalidOperationException>(() => FiniteRelation.Map(2, 0, 0).Inverse());
        }

        // ---- 整数 ----

        [Test]
        public void 合同式_カリキュラムの例()
        {
            CollectionAssert.AreEqual(new[] { (3, 5), (1, 2), (2, 1), (2, 0) }, Integers.Euclid(26, 7).Select(s => (s.Quotient, s.Remainder)));
            Assert.AreEqual((1, 3, -11), Integers.Extended(26, 7));
            Assert.AreEqual(15, Integers.Inverse(7, 26));
            CollectionAssert.AreEqual(new[] { 23 }, Integers.SolveLinear(7, 5, 26));
            Assert.AreEqual(5, Integers.Power(3, 13, 11));
            CollectionAssert.AreEqual(new[] { 3, 9, 4, 5 }, Integers.PowerSteps(3, 13, 11).Select(s => s.Square));
            CollectionAssert.AreEqual(new[] { 2, 5 }, Integers.SolveLinear(2, 4, 6));
            Assert.AreEqual(3, Integers.Mod(-7, 5));
            Assert.AreEqual(-2, Integers.Quotient(-7, 5));
            Assert.AreEqual(16, Integers.Totient(60));
        }

        [Test]
        public void 余り_最大公約数_一次合同式_べき乗は_総当たりと合う()
        {
            var rng = new Random(3);
            for (var i = 0; i < 4000; i++)
            {
                int a = rng.Next(-1000, 1001), b = rng.Next(-1000, 1001), m = rng.Next(2, 61), e = rng.Next(0, 101);
                var r = Integers.Mod(a, m);
                Assert.That(r, Is.InRange(0, m - 1)); Assert.AreEqual(a, Integers.Quotient(a, m) * m + r);
                if (a != 0 || b != 0)
                {
                    var g = Enumerable.Range(1, System.Math.Max(System.Math.Abs(a), System.Math.Abs(b))).Last(d => a % d == 0 && b % d == 0);
                    var (eg, x, y) = Integers.Extended(a, b);
                    Assert.AreEqual(g, eg); Assert.AreEqual(g, Integers.Gcd(a, b)); Assert.AreEqual(g, (long)a * x + (long)b * y);
                }
                CollectionAssert.AreEqual(Enumerable.Range(0, m).Where(x => (((long)a * x - b) % m + m) % m == 0), Integers.SolveLinear(a, b, m), a + "x≡" + b + " mod " + m);
                Assert.AreEqual((int)((BigInteger.ModPow(a, e, m) + m) % m), Integers.Power(a, e, m));
                Assert.AreEqual(Integers.Power(a, e, m), Integers.Powers(a, m, e + 1)[e]);
                if (Integers.Gcd(a, m) == 1) Assert.AreEqual(1, Integers.Power(a, Integers.Totient(m), m), "オイラーの定理");
            }
        }

        // ---- 数え上げ ----

        [Test]
        public void 数え上げ_カリキュラムの例()
        {
            Assert.AreEqual(21, Combinatorics.Multisets(3, 5));
            var u = new MultiplesUnion(60, 2, 3, 5);
            CollectionAssert.AreEqual(new[] { 30, 20, 12, 10, 4, 6, 2 }, new[] { u.A, u.B, u.C, u.Ab, u.Bc, u.Ca, u.Abc });
            Assert.AreEqual(44, u.Union);
            Assert.AreEqual(60 - Integers.Totient(60), u.Union);
        }

        [Test]
        public void 公式は_全部書き出した数と合い_同じものを2回書かない()
        {
            for (var n = 1; n <= 6; n++)
                for (var r = 0; r <= 5; r++)
                    foreach (var ordered in new[] { true, false })
                        foreach (var repeat in new[] { true, false })
                        {
                            var all = Combinatorics.Enumerate(n, r, ordered, repeat).Select(x => string.Join(",", x)).ToList();
                            Assert.AreEqual(Combinatorics.Count(n, r, ordered, repeat), all.Count, n + " " + r + " " + ordered + " " + repeat);
                            CollectionAssert.AllItemsAreUnique(all);
                            if (!ordered) Assert.IsTrue(Combinatorics.Enumerate(n, r, false, repeat).All(x => x.SequenceEqual(x.OrderBy(y => y))));
                        }
            Assert.AreEqual(479001600, Combinatorics.Permutations(12, 12));
            Assert.AreEqual(429981696, Combinatorics.Sequences(12, 8));
            for (var n = 1; n <= 12; n++) for (var r = 1; r <= n; r++) Assert.AreEqual(Combinatorics.Combinations(n - 1, r - 1) + Combinatorics.Combinations(n - 1, r), Combinatorics.Combinations(n, r));
        }

        [Test]
        public void 包除原理は_1つずつ数えた数と合う()
        {
            for (var a = 2; a <= 10; a++) for (var b = 2; b <= 10; b++) for (var c = 2; c <= 10; c++) foreach (var max in new[] { 10, 37, 100 })
            {
                var u = new MultiplesUnion(max, a, b, c);
                var n = u.Regions();
                Assert.AreEqual(max, n.Sum()); Assert.AreEqual(max - n[0], u.Union);
                Assert.AreEqual(n[3] + n[7], u.Ab); Assert.AreEqual(n[7], u.Abc); Assert.AreEqual(n[1] + n[3] + n[5] + n[7], u.A);
            }
        }

        [Test]
        public void 鳩の巣原理は_すべての入れ方を調べた最小と合う()
        {
            for (var items = 1; items <= 7; items++)
                for (var boxes = 1; boxes <= 4; boxes++)
                {
                    var least = Combinatorics.Enumerate(boxes, items, false, true).Min(x => x.GroupBy(y => y).Max(g => g.Count()));
                    Assert.AreEqual(least, Combinatorics.Pigeonhole(items, boxes));
                }
            for (var boxes = 1; boxes <= 10; boxes++) for (var want = 2; want <= 5; want++)
            {
                var items = Combinatorics.PigeonholeItems(want, boxes);
                Assert.AreEqual(want, Combinatorics.Pigeonhole(items, boxes)); Assert.Less(Combinatorics.Pigeonhole(items - 1, boxes), want);
            }
        }
    }
}
