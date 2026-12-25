using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Lessons.Eng.Electric;
using ILW.Models.Eng.Digital;
using ILW.Models.Eng.Electronics;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>
    /// 電子回路と論理回路の計算（手計算の例：docs/content/ee-s7）と、確認問題を画面の文だけから別の方法で解き直す検査。
    /// </summary>
    public class ElectronicsLessonTests
    {
        private static IEnumerable<SingleChoice> Questions<T>(string kind, int seeds = 200) where T : LabLesson, new()
        {
            var l = LabLessonTests.Load<T>();
            for (var s = 0; s < seeds; s++) yield return (SingleChoice)l.CreateExercise(kind, s);
        }

        private static string Correct(SingleChoice e) => e.Choices.Single(c => c.Id == e.Correct).Label;
        private static readonly Dictionary<string, double> Scale = new Dictionary<string, double> { [""] = 1, ["k"] = 1e3, ["M"] = 1e6, ["m"] = 1e-3, ["μ"] = 1e-6, ["n"] = 1e-9, ["p"] = 1e-12 };

        /// <summary>文の中の「数 単位」を出てくる順に、SI の数にする。</summary>
        private static double[] Numbers(string s) => Regex.Matches(s.Replace('−', '-'), @"(-?\d+(?:\.\d+)?) ?(k|M|m|μ|n|p)?(?=Ω|V|A|F|Hz|$)").Cast<Match>()
            .Select(m => double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * Scale[m.Groups[2].Value]).ToArray();

        private static void Check(SingleChoice e, double answer)
        {
            var size = System.Math.Max(System.Math.Abs(answer), 1e-12);
            Assert.AreEqual(answer, Numbers(Correct(e)).Single(), size * 0.0051, e.Prompt + " → " + Correct(e));
            foreach (var c in e.Choices.Where(c => c.Id != e.Correct)) Assert.Greater(System.Math.Abs(Numbers(c.Label).Single() - answer), size * 0.0051, e.Prompt + " の間違いの選択肢 " + c.Label);
        }

        // ---- 手計算の例 ----

        [Test]
        public void ダイオードの動作点と整流の値は_手計算の例と同じ()
        {
            Assert.AreEqual(0.025852, Diode.Vt, 1e-6);
            Assert.AreEqual(0.733901, Diode.Operating(5, 200), 2e-6);
            Assert.AreEqual(0.0213305, Diode.Current(Diode.Operating(5, 200)), 1e-7);
            Assert.AreEqual(-1e-14, Diode.Current(-3), 1e-20);
            var half = new Rectifier(false, 10, 50, 1000, 1e-3);
            Assert.AreEqual(9.3, half.Top, 1e-12); Assert.AreEqual(0.186, half.Estimate, 1e-9); Assert.AreEqual(0.178615, half.Ripple, 1e-5); Assert.AreEqual(9.121385, half.Bottom, 1e-5);
            var full = new Rectifier(true, 12, 60, 500, 1e-3);
            Assert.AreEqual(10.6, full.Top, 1e-12); Assert.AreEqual(0.176667, full.Estimate, 1e-6); Assert.AreEqual(0.165863, full.Ripple, 1e-5);
            // 式で求めた動作点は、負荷線の上にもある
            foreach (var v in new[] { -5, -1, 0.3, 0.9, 2, 5 }) foreach (var r in new[] { 10, 100, 1000 }) { var d = Diode.Operating(v, r); Assert.AreEqual((v - d) / r, Diode.Current(d), 1e-9, v + " " + r); }
        }

        [Test]
        public void 整流の波形は_回路の微分方程式を細かい刻みで解いた値と合う()
        {
            foreach (var full in new[] { false, true })
                foreach (var (load, farad) in new[] { (1000.0, 1e-3), (200.0, 1e-4), (100.0, 1e-5) })
                {
                    var m = new Rectifier(full, 10, 50, load, farad);
                    const int n = 20000;
                    double v = 0, w = 2 * System.Math.PI * 50, dt = 0.02 / n;
                    for (var i = 1; i <= 60 * n; i++)
                    {
                        var t = i * dt;
                        var s = 10 * System.Math.Sin(w * t);
                        var e = (full ? System.Math.Abs(s) : s) - m.Drop;
                        v = System.Math.Max(e, v * (1 - dt / (load * farad)));
                        if (i > 59 * n && i % 997 == 0) Assert.AreEqual(v, m.Output(w * t), 0.01, full + " " + load + " " + farad + " " + w * t);
                    }
                }
        }

        [Test]
        public void トランジスタとオペアンプの値は_手計算の例と同じ()
        {
            var b = new BipolarBias(12, 5e5, 2000, 100);
            Assert.AreEqual(Region.Active, b.Region); Assert.AreEqual(2.26e-3, b.Ic, 1e-12); Assert.AreEqual(7.48, b.Vce, 1e-9); Assert.AreEqual(-174.841, b.Gain, 0.001);
            Assert.AreEqual(4.52 / 174.841, b.MaxInput, 1e-6);
            var s = new BipolarBias(12, 5e5, 2000, 300);
            Assert.AreEqual(Region.Saturation, s.Region); Assert.AreEqual(5.9e-3, s.Ic, 1e-12); Assert.AreEqual(0.2, s.Vce, 1e-9);
            Assert.AreEqual(Region.Cutoff, new BipolarBias(12, 5e5, 2000, 100, false).Region);
            // 原稿の K は 1/2 を付ける定義なので、半分の値で比べる
            var m = new MosfetBias(12, 1000, 4, 2, 1e-3);
            Assert.AreEqual(Region.Saturation, m.Region); Assert.AreEqual(4e-3, m.Id, 1e-12); Assert.AreEqual(8, m.Vds, 1e-9);
            var l = new MosfetBias(10, 2000, 5, 2, 1e-3);
            Assert.AreEqual(Region.Linear, l.Region); Assert.AreEqual(0.891505, l.Vds, 1e-6); Assert.AreEqual(4.55425e-3, l.Id, 1e-8); Assert.AreEqual(l.Id, l.Current(l.Vds), 1e-12);

            Assert.AreEqual(-40.0 / 7, new OpAmpCircuit(OpAmpKind.Inverting, 1.5, 0, 1e4, 1, 4e4, 12, 100).Output, 1e-9);
            Assert.AreEqual(2.0 / 35, new OpAmpCircuit(OpAmpKind.Inverting, 1.5, 0, 1e4, 1, 4e4, 12, 100).Minus, 1e-9);
            Assert.AreEqual(2000.0 / 251, new OpAmpCircuit(OpAmpKind.NonInverting, 2, 0, 2e4, 1, 6e4, 12, 1000).Output, 1e-9);
            var sat = new OpAmpCircuit(OpAmpKind.Inverting, -3, 0, 1e4, 1, 5e4, 12, double.PositiveInfinity);
            Assert.IsTrue(sat.Saturated); Assert.AreEqual(12, sat.Output); Assert.AreEqual(-0.5, sat.Minus, 1e-12);
            Assert.AreEqual(-1.5, new OpAmpCircuit(OpAmpKind.Summing, 2, -3, 1e4, 2e4, 3e4, 10, double.PositiveInfinity).Output, 1e-12);
        }

        [Test]
        public void オペアンプは_飽和していなければ出力が差の電圧のA倍になる()
        {
            foreach (OpAmpKind kind in Enum.GetValues(typeof(OpAmpKind)))
                foreach (var a in new[] { 100.0, 1e4, 1e6 })
                {
                    var c = new OpAmpCircuit(kind, 0.4, -0.3, 1e4, 2e4, 5e4, 15, a);
                    Assert.IsFalse(c.Saturated);
                    Assert.AreEqual(c.Output, a * c.Difference, 1e-6, kind + " " + a);
                }
        }

        [Test]
        public void 論理回路の値は_手計算の例と同じ()
        {
            int T(params int[] rows) => rows.Sum(r => 1 << r);
            Assert.AreEqual("¬C + A·¬B", SumOfProducts.Text(SumOfProducts.Minimal(T(0, 2, 4, 5, 6))));
            Assert.AreEqual(3, SumOfProducts.Minimal(T(0, 1, 2, 5, 6, 7)).Count, "最小の式が 2 通りある表");
            var a = new RippleAdder(4, 6, 5, 0);
            Assert.AreEqual((11, 0, true), (a.Sum, a.CarryOut, a.Overflow));
            var b = new RippleAdder(4, 13, 5, 0);
            Assert.AreEqual((2, 1, false), (b.Sum, b.CarryOut, b.Overflow));
            Assert.AreEqual(5, FlipFlops.Count(3, 13));
            CollectionAssert.AreEqual(new[] { 0, 1, 1, 0, 0, 1, 1, 1 }, FlipFlops.D(new[] { 1, 0, 0, 1, 1, 0, 1, 1 }));
            // 禁止の入力の後で両方を 0 に戻すと、決まらない。セットすれば決まる
            CollectionAssert.AreEqual(new[] { (1, 0), (0, 0), (-1, -1), (0, 1) }, FlipFlops.SrLatch(new[] { 1, 1, 0, 0 }, new[] { 0, 1, 0, 1 }));
        }

        [Test]
        public void 簡単にした式は_256通りすべてで元の表と同じで_これより少ない項では書けない()
        {
            for (var t = 0; t < 256; t++)
            {
                var m = SumOfProducts.Minimal(t);
                for (var r = 0; r < 8; r++) Assert.AreEqual(t >> r & 1, SumOfProducts.Evaluate(m, r), t + " " + r);
                if (m.Count == 2)
                    for (var care = 0; care < 8; care++) for (var v = 0; v < 8; v++) { var one = new ProductTerm(care, v); Assert.IsFalse(Enumerable.Range(0, 8).All(r => one.Covers(r) == ((t >> r & 1) == 1)), "1 項で書ける " + t); }
            }
        }

        [Test]
        public void 加算器とカウンタは_すべての入力で普通の足し算と同じ()
        {
            for (var a = 0; a < 16; a++) for (var b = 0; b < 16; b++) for (var c = 0; c < 2; c++)
            {
                var s = new RippleAdder(4, a, b, c);
                Assert.AreEqual(a + b + c, s.Sum + 16 * s.CarryOut);
                var signed = RippleAdder.Signed(a, 4) + RippleAdder.Signed(b, 4) + c;
                Assert.AreEqual(signed < -8 || signed > 7, s.Overflow, a + " " + b + " " + c);
            }
            for (var n = 1; n <= 4; n++) for (var k = 0; k <= 40; k++) Assert.AreEqual(k % (1 << n), FlipFlops.Count(n, k));
        }

        // ---- 確認問題 ----

        [Test]
        public void ダイオードの問題()
        {
            foreach (var e in Questions<DiodeLesson>("current")) { var n = Numbers(e.Prompt); Check(e, (n[0] - n[2]) / n[1]); }
            foreach (var e in Questions<DiodeLesson>("state")) { var v = Numbers(e.Prompt)[0]; Assert.AreEqual(v < 0 ? "off" : v < 0.5 ? "tiny" : "on", e.Correct, e.Prompt); }
            foreach (var e in Questions<DiodeLesson>("peak")) { var n = Numbers(e.Prompt); Check(e, n[0] - n[1] * (e.Prompt.Contains("全波") ? 2 : 1)); }
            foreach (var e in Questions<DiodeLesson>("ripple")) { var n = Numbers(e.Prompt); Check(e, n[2] / (n[0] * (e.Prompt.Contains("全波") ? 2 : 1)) / n[1]); }
            foreach (var e in Questions<DiodeLesson>("frequency"))
            {
                // 1 秒間の波形の山を数える
                var f = Numbers(e.Prompt)[0];
                var m = new Rectifier(e.Prompt.Contains("全波"), 10, f, 100, 0);
                var peaks = 0;
                for (var i = 1; i < 200000; i++) { double A(int k) => m.Output(2 * System.Math.PI * f * k / 200000.0); if (A(i) > A(i - 1) && A(i) >= A(i + 1) && A(i) > 1) peaks++; }
                Assert.AreEqual(peaks, Numbers(Correct(e)).Single(), e.Prompt);
                if (e.Seed > 12) break;
            }
        }

        [Test]
        public void トランジスタの問題()
        {
            foreach (var e in Questions<TransistorLesson>("collector")) { var n = Numbers(e.Prompt); Check(e, (n[0] - n[2]) / n[1] * double.Parse(Regex.Match(e.Prompt, @"β = (\d+)").Groups[1].Value)); }
            foreach (var e in Questions<TransistorLesson>("vce")) { var n = Numbers(e.Prompt); Check(e, n[0] - n[1] * n[2]); }
            foreach (var e in Questions<TransistorLesson>("gain"))
            {
                var n = Numbers(e.Prompt);
                Assert.AreEqual(-n[0] / n[2] * n[1], double.Parse(Correct(e).Replace('−', '-'), CultureInfo.InvariantCulture), n[0] / n[2] * n[1] * 0.001 + 0.06, e.Prompt);
            }
            foreach (var e in Questions<TransistorLesson>("mosfet"))
            {
                var g = Regex.Match(e.Prompt, @"K = (\d+) mA/V\^2、V_GS = (\d+) V、V_th = (\d+) V").Groups.Cast<Group>().Skip(1).Select(x => double.Parse(x.Value)).ToArray();
                Check(e, g[0] * 1e-3 * (g[1] - g[2]) * (g[1] - g[2]));
            }
            var seen = new HashSet<string>();
            foreach (var e in Questions<TransistorLesson>("region"))
            {
                var n = Numbers(e.Prompt);
                string want;
                if (e.Prompt.Contains("MOSFET")) want = n[0] <= n[1] ? "cutoff" : n[2] < n[0] - n[1] ? "linear" : "saturation";
                else { var beta = double.Parse(Regex.Match(e.Prompt, @"β = (\d+)").Groups[1].Value); want = n[0] == 0 ? "cutoff" : n[0] * beta > n[1] ? "saturation" : "active"; }
                Assert.AreEqual(want, e.Correct, e.Prompt);
                seen.Add(want);
            }
            Assert.AreEqual(4, seen.Count);
        }

        [Test]
        public void オペアンプの問題は_節点の電流の式を解いた値と同じ()
        {
            // 反転入力の電圧を 0（または V+）として、電流の和が 0 になる出力を求める
            foreach (var e in Questions<OpAmpLesson>("inverting")) { var n = Numbers(e.Prompt); Check(e, 0 - n[2] / n[0] * n[1]); }
            foreach (var e in Questions<OpAmpLesson>("noninverting")) { var n = Numbers(e.Prompt); Check(e, n[2] + n[2] / n[0] * n[1]); }
            foreach (var e in Questions<OpAmpLesson>("summing"))
            {
                var n = Numbers(e.Prompt);
                var x = -(n[3] / n[0] + n[4] / n[1]) * n[2];
                Assert.AreEqual(x, Numbers(Correct(e)).Single(), System.Math.Abs(x) * 0.005 + 1e-9, e.Prompt);
            }
            foreach (var e in Questions<OpAmpLesson>("clip"))
            {
                var g = double.Parse(Regex.Match(e.Prompt, @"利得 −(\d+)").Groups[1].Value) * -1;
                var n = Numbers(e.Prompt.Replace("±", ""));
                Assert.Greater(System.Math.Abs(g * n[0]), n[1]);
                Check(e, System.Math.Sign(g * n[0]) * n[1]);
            }
            foreach (var e in Questions<OpAmpLesson>("design")) { var g = double.Parse(Regex.Match(e.Prompt, @"利得 (\d+)").Groups[1].Value); Assert.AreEqual(g, 1 + Numbers(Correct(e)).Single() / Numbers(e.Prompt)[0], g * 0.005, e.Prompt); }
        }

        [Test]
        public void 論理回路の問題()
        {
            // 式の文字を直接計算して、問題の表と比べる
            int Eval(string f, string abc) => f.Substring(4).Split(new[] { " + " }, StringSplitOptions.None).Any(t => t.Split('·').All(x => abc["ABC".IndexOf(x[x.Length - 1])] == (x[0] == '¬' ? '0' : '1'))) ? 1 : 0;
            foreach (var e in Questions<LogicLesson>("simplify"))
            {
                var rows = Regex.Matches(e.Prompt.Split('\n')[0], "[01]{3}").Cast<Match>().Select(m => m.Value).ToList();
                bool Same(string f) => Enumerable.Range(0, 8).Select(i => LogicLesson.Binary(i, 3)).All(r => Eval(f, r) == (rows.Contains(r) ? 1 : 0));
                int Size(string f) => f.Count(c => "ABC".IndexOf(c) >= 0);
                Assert.IsTrue(Same(Correct(e)), e.Prompt + Correct(e));
                foreach (var c in e.Choices.Where(c => c.Id != e.Correct && Same(c.Label))) Assert.Greater(Size(c.Label), Size(Correct(e)), "同じ関数なら、正解より長い：" + e.Prompt + c.Label);
            }
            foreach (var e in Questions<LogicLesson>("add"))
            {
                var n = Regex.Matches(e.Prompt, "[01]{4}").Cast<Match>().Select(m => Convert.ToInt32(m.Value, 2)).ToArray();
                Assert.AreEqual((n[0] + n[1]) % 16, Convert.ToInt32(Correct(e), 2)); Assert.AreEqual(4, Correct(e).Length);
            }
            foreach (var e in Questions<LogicLesson>("overflow"))
            {
                var n = Regex.Matches(e.Prompt, "[01]{4}").Cast<Match>().Select(m => Convert.ToInt32(m.Value, 2)).ToArray();
                int S(int x) => x > 7 ? x - 16 : x;
                bool c = n[0] + n[1] > 15, v = S(n[0]) + S(n[1]) > 7 || S(n[0]) + S(n[1]) < -8;
                Assert.AreEqual(c && v ? "both" : c ? "carry" : v ? "overflow" : "neither", e.Correct, e.Prompt);
            }
            foreach (var e in Questions<LogicLesson>("flipflop")) StringAssert.Contains("順に " + Correct(e) + " だった", e.Prompt);
            foreach (var e in Questions<LogicLesson>("counter")) { var n = Regex.Matches(e.Prompt.Substring(2), @"\d+").Cast<Match>().Select(m => int.Parse(m.Value)).ToArray(); Assert.AreEqual((n[2] % (int)System.Math.Pow(2, n[0])).ToString(), Correct(e), e.Prompt); }
        }
    }
}
