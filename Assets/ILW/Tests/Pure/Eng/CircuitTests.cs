using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Models.Eng.Circuits;
using NUnit.Framework;

namespace ILW.Tests.Pure.Eng
{
    public class RationalTests
    {
        [Test]
        public void 約分され分母は正_計算は正確()
        {
            var a = new Rational(6, -8);
            Assert.AreEqual(-3, (int)a.Numerator);
            Assert.AreEqual(4, (int)a.Denominator);
            Assert.AreEqual(new Rational(1, 3), new Rational(1, 6) + new Rational(1, 6));
            Assert.AreEqual(Rational.One, new Rational(1, 3) * 3);
            Assert.AreEqual(new Rational(4, 3), ((Rational)1 / 3 + (Rational)1 / 6).Inverse() * new Rational(2, 3));
            Assert.IsTrue(new Rational(1, 3) < new Rational(1, 2));
            Assert.AreEqual("4/3", new Rational(4, 3).ToString());
            Assert.AreEqual("1.33", new Rational(4, 3).ToDecimalString());
            Assert.AreEqual("2", ((Rational)2).ToDecimalString());
            Assert.AreEqual(default(Rational), Rational.Zero, "既定値は 0");
            Assert.Throws<DivideByZeroException>(() => { var _ = Rational.One / Rational.Zero; });
            Assert.Throws<InvalidOperationException>(() => new Rational(1, 2).ToInt());
        }
    }

    /// <summary>
    /// 回路の計算。正しさは、手で計算した例と、解き方（節点解析）とは別の確かめ方
    /// （すべての節点で電流則・すべての抵抗でオームの法則・電源の電圧・電力の釣り合い、直列並列の公式）で確かめる。
    /// </summary>
    public class CircuitTests
    {
        private static readonly string[] Labels = { "G", "A", "B", "C", "D", "E", "F", "H" };

        private static Circuit C(int nodes, params Element[] es) => new Circuit(Labels.Take(nodes).ToList(), es);

        /// <summary>解が回路の法則をすべて満たすか（解き方と独立に確かめる）。</summary>
        internal static void AssertLaws(CircuitSolution s)
        {
            Assert.IsTrue(s.Solved, s.Problem);
            var c = s.Circuit;
            Assert.AreEqual(Rational.Zero, s.Potentials[0]);
            foreach (var e in c.Resistors)
                Assert.AreEqual(s.Drop(e), e.Value * s.Current(e), "オームの法則 " + e.Name);
            foreach (var e in c.Sources)
                Assert.AreEqual(e.Value, s.Potentials[e.To] - s.Potentials[e.From], "電源の電圧 " + e.Name);
            for (var v = 0; v < c.NodeCount; v++)
            {
                var sum = Rational.Zero;
                foreach (var e in c.Elements.Where(e => e.From == v || e.To == v)) sum += WireCurrents.IntoNode(s, e, v);
                Assert.AreEqual(Rational.Zero, sum, "電流則 節点 " + c.NodeLabels[v]);
            }
            var supplied = c.Sources.Aggregate(Rational.Zero, (acc, e) => acc + s.Power(e));
            var used = c.Resistors.Aggregate(Rational.Zero, (acc, e) => acc + s.Power(e));
            Assert.AreEqual(supplied, used, "電源が出す電力 = 抵抗が使う電力");
            foreach (var e in c.Resistors) Assert.IsTrue(s.Power(e) >= Rational.Zero, "抵抗の電力は 0 以上 " + e.Name);
        }

        // ---------------- 手で計算した例 ----------------

        [Test]
        public void 直列_12Vに2Ωと4Ω()
        {
            var c = C(3, Element.Source("E", 0, 1, 12), Element.Resistor("R1", 1, 2, 2), Element.Resistor("R2", 2, 0, 4));
            var s = CircuitSolver.Solve(c);
            AssertLaws(s);
            Assert.AreEqual((Rational)2, s.Current(c["R1"]));
            Assert.AreEqual((Rational)2, s.Current(c["R2"]), "直列では電流はどこも同じ");
            Assert.AreEqual((Rational)4, s.Voltage(c["R1"]));
            Assert.AreEqual((Rational)8, s.Voltage(c["R2"]), "電圧は抵抗の比 2:4 に分かれる");
            Assert.AreEqual((Rational)2, s.Current(c["E"]));
            Assert.AreEqual((Rational)24, s.Power(c["E"]));
        }

        [Test]
        public void 並列_12Vに3Ωと6Ω()
        {
            var c = C(2, Element.Source("E", 0, 1, 12), Element.Resistor("R1", 1, 0, 3), Element.Resistor("R2", 1, 0, 6));
            var s = CircuitSolver.Solve(c);
            AssertLaws(s);
            Assert.AreEqual((Rational)4, s.Current(c["R1"]));
            Assert.AreEqual((Rational)2, s.Current(c["R2"]), "電流は抵抗の逆比に分かれる");
            Assert.AreEqual((Rational)6, s.Current(c["E"]));
            var sp = SeriesParallel.Reduce(c);
            Assert.AreEqual((Rational)2, sp.Equivalent, "1 / (1/3 + 1/6) = 2");
        }

        [Test]
        public void 直並列_2Ωと_3Ωと6Ωの並列_の直列()
        {
            var c = C(3, Element.Source("E", 0, 1, 12), Element.Resistor("R1", 1, 2, 2), Element.Resistor("R2", 2, 0, 3), Element.Resistor("R3", 2, 0, 6));
            var s = CircuitSolver.Solve(c);
            AssertLaws(s);
            Assert.AreEqual((Rational)3, s.Current(c["R1"]));
            Assert.AreEqual((Rational)6, s.Voltage(c["R1"]));
            Assert.AreEqual((Rational)2, s.Current(c["R2"]));
            Assert.AreEqual((Rational)1, s.Current(c["R3"]));
            var sp = SeriesParallel.Reduce(c);
            Assert.AreEqual((Rational)4, sp.Equivalent);
            Assert.AreEqual(2, sp.Steps.Count);
            Assert.AreEqual(CombineKind.Parallel, sp.Steps[0].Kind);
            Assert.AreEqual("R23", sp.Steps[0].Result);
            Assert.AreEqual((Rational)2, sp.Steps[0].Value);
            Assert.AreEqual(CombineKind.Series, sp.Steps[1].Kind);
            Assert.AreEqual("R123", sp.Steps[1].Result);
        }

        private static Circuit Bridge(Rational e, Rational r1, Rational r2, Rational r3, Rational r4, Rational? r5)
        {
            // 節点：G(0) 下、A(1) 上（＋極）、B(2) 左、C(3) 右。R1: A-B, R2: B-G, R3: A-C, R4: C-G, R5: B-C
            var es = new List<Element>
            {
                Element.Source("E", 0, 1, e), Element.Resistor("R1", 1, 2, r1), Element.Resistor("R2", 2, 0, r2),
                Element.Resistor("R3", 1, 3, r3), Element.Resistor("R4", 3, 0, r4),
            };
            if (r5.HasValue) es.Add(Element.Resistor("R5", 2, 3, r5.Value));
            return C(4, es.ToArray());
        }

        [Test]
        public void ブリッジ_釣り合うと真ん中に電流が流れない()
        {
            var c = Bridge(12, 1, 2, 2, 4, 5); // R1/R2 = R3/R4 = 1/2
            var s = CircuitSolver.Solve(c);
            AssertLaws(s);
            Assert.AreEqual(Rational.Zero, s.Current(c["R5"]));
            Assert.IsFalse(SeriesParallel.Reduce(c).Reduced, "ブリッジは直列・並列でまとめられない");
            StringAssert.Contains("ブリッジ", SeriesParallel.Reduce(c).Problem);
        }

        [Test]
        public void ブリッジ_釣り合わないとき_手計算で分数になる()
        {
            // 節点 B・C の電流則：2.5VB − VC = 12、2.5VC − VB = 6 → VB = 48/7、VC = 36/7、I5 = 12/7
            var c = Bridge(12, 1, 2, 2, 1, 1);
            var s = CircuitSolver.Solve(c);
            AssertLaws(s);
            Assert.AreEqual(new Rational(48, 7), s.Potentials[2]);
            Assert.AreEqual(new Rational(36, 7), s.Potentials[3]);
            Assert.AreEqual(new Rational(12, 7), s.Current(c["R5"]));
        }

        [Test]
        public void ブリッジの真ん中を外すと直並列になる()
        {
            var c = Bridge(12, 1, 2, 2, 4, null);
            var sp = SeriesParallel.Reduce(c);
            Assert.AreEqual((Rational)2, sp.Equivalent, "(1+2) ∥ (2+4) = 3 ∥ 6 = 2");
            Assert.AreEqual((Rational)6, CircuitSolver.Solve(c).Current(c["E"]));
        }

        [Test]
        public void 電源が2つ_手計算()
        {
            // E1 = 10 V（G→A）、E2 = 5 V（G→B）、R1: A-M 2Ω、R2: B-M 2Ω、R3: M-G 1Ω。M の電流則：(VM−10)/2 + (VM−5)/2 + VM = 0 → VM = 15/4
            var c = new Circuit(new[] { "G", "A", "B", "M" }, new[]
            {
                Element.Source("E1", 0, 1, 10), Element.Source("E2", 0, 2, 5),
                Element.Resistor("R1", 1, 3, 2), Element.Resistor("R2", 2, 3, 2), Element.Resistor("R3", 3, 0, 1),
            });
            var s = CircuitSolver.Solve(c);
            AssertLaws(s);
            Assert.AreEqual(new Rational(15, 4), s.Potentials[3]);
            Assert.AreEqual(new Rational(25, 8), s.Current(c["R1"]));
            Assert.AreEqual(new Rational(5, 8), s.Current(c["R2"]));
            Assert.AreEqual(new Rational(15, 4), s.Current(c["R3"]));
            StringAssert.Contains("電源が 2 個", SeriesParallel.Reduce(c).Problem);
        }

        [Test]
        public void 解けない回路は理由を返す()
        {
            var floating = C(4, Element.Source("E", 0, 1, 12), Element.Resistor("R1", 1, 0, 2), Element.Resistor("R2", 2, 3, 2));
            var s = CircuitSolver.Solve(floating);
            Assert.IsFalse(s.Solved);
            StringAssert.Contains("節点 B・C", s.Problem);
            var conflict = C(2, Element.Source("E1", 0, 1, 12), Element.Source("E2", 0, 1, 6), Element.Resistor("R1", 1, 0, 2));
            Assert.IsFalse(CircuitSolver.Solve(conflict).Solved);
            StringAssert.Contains("1つに決まらない", CircuitSolver.Solve(conflict).Problem);
            Assert.Throws<InvalidOperationException>(() => CircuitSolver.Solve(conflict).Current(conflict["R1"]));
            Assert.Throws<ArgumentException>(() => Element.Resistor("R", 0, 1, 0), "抵抗 0 Ω は置けない");
        }

        [Test]
        public void 導線の電流は端子から入る電流を順に足したもので_最後は0に戻る()
        {
            var c = C(2, Element.Source("E", 0, 1, 12), Element.Resistor("R1", 1, 0, 3), Element.Resistor("R2", 1, 0, 6));
            var s = CircuitSolver.Solve(c);
            // 上の導線：E（6 A 入る）→ R1（4 A 出る）→ R2（2 A 出る）
            var along = WireCurrents.Along(s, 1, new[] { "E", "R1", "R2" });
            CollectionAssert.AreEqual(new Rational[] { 6, 2 }, along);
        }

        // ---------------- ランダムな回路 ----------------

        /// <summary>直列・並列だけでできた抵抗の組（式の木）。合成抵抗は公式で直接計算する（解き方とは別の方法）。</summary>
        private sealed class Net
        {
            public Rational Leaf;
            public Net Left, Right;
            public bool Parallel;
            public Rational Value => Left == null ? Leaf : Parallel ? (Left.Value.Inverse() + Right.Value.Inverse()).Inverse() : Left.Value + Right.Value;
        }

        private static Net RandomNet(Random rng, int depth)
        {
            if (depth == 0 || rng.NextDouble() < 0.3) return new Net { Leaf = rng.Next(1, 10) };
            return new Net { Left = RandomNet(rng, depth - 1), Right = RandomNet(rng, depth - 1), Parallel = rng.Next(2) == 0 };
        }

        /// <summary>網を節点 a–b の間に組み立てる。</summary>
        private static void Build(Net net, int a, int b, List<Element> es, ref int nodes)
        {
            if (net.Left == null) { es.Add(Element.Resistor("R" + (es.Count), a, b, net.Leaf)); return; }
            if (net.Parallel)
            {
                Build(net.Left, a, b, es, ref nodes);
                Build(net.Right, a, b, es, ref nodes);
            }
            else
            {
                var mid = nodes++;
                Build(net.Left, a, mid, es, ref nodes);
                Build(net.Right, mid, b, es, ref nodes);
            }
        }

        [Test]
        public void ランダムな直並列の回路3000個で_まとめた合成抵抗と公式と節点解析が一致する()
        {
            var rng = new Random(2026);
            for (var i = 0; i < 3000; i++)
            {
                var net = RandomNet(rng, 4);
                var es = new List<Element> { Element.Source("E", 0, 1, rng.Next(1, 25)) };
                var nodes = 2;
                Build(net, 1, 0, es, ref nodes);
                var c = new Circuit(Enumerable.Range(0, nodes).Select(k => "N" + k).ToList(), es);
                var s = CircuitSolver.Solve(c);
                AssertLaws(s);
                var e = c["E"];
                var fromSolver = e.Value / s.Current(e);
                var sp = SeriesParallel.Reduce(c);
                Assert.IsTrue(sp.Reduced, sp.Problem);
                Assert.AreEqual(net.Value, sp.Equivalent.Value, "まとめる手順と公式");
                Assert.AreEqual(net.Value, fromSolver, "公式と節点解析（E ÷ 電源の電流）");
            }
        }

        [Test]
        public void ランダムな回路3000個で_解けたものはすべての法則を満たす()
        {
            var rng = new Random(7);
            var solved = 0;
            for (var i = 0; i < 3000; i++)
            {
                var n = rng.Next(2, 7);
                var es = new List<Element>();
                var sources = rng.Next(1, 3);
                for (var k = 0; k < sources; k++)
                {
                    var a = rng.Next(0, n);
                    var b = (a + rng.Next(1, n)) % n;
                    es.Add(Element.Source("E" + k, a, b, rng.Next(1, 25)));
                }
                var count = rng.Next(1, 9);
                for (var k = 0; k < count; k++)
                {
                    var a = rng.Next(0, n);
                    var b = (a + rng.Next(1, n)) % n;
                    es.Add(Element.Resistor("R" + k, a, b, rng.Next(1, 100)));
                }
                var s = CircuitSolver.Solve(new Circuit(Enumerable.Range(0, n).Select(k => "N" + k).ToList(), es));
                if (!s.Solved) { Assert.IsNotEmpty(s.Problem); continue; }
                AssertLaws(s);
                solved++;
            }
            Assert.Greater(solved, 1000);
        }
    }
}
