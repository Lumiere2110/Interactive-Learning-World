using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Lessons.Math.Calculus;
using ILW.Models.Math.Calculus;
using NUnit.Framework;
using static ILW.Tests.Pure.Learning.SecurityLessonTests;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>微分積分の計算（手計算の例：docs/content/calc-s9）と、確認問題を画面の文だけから、別の計算（数値の積分・差分など）で解き直す検査。</summary>
    public class CalculusLessonTests
    {
        private const double Loose = 1e-3;
        /// <summary>選択肢は有効数字 4〜5 桁なので、相対誤差 1/1000 まで同じとみなす。</summary>
        private static void Near(SingleChoice e, double answer) => Assert.AreEqual(answer, Numbers(Correct(e))[0], System.Math.Max(System.Math.Abs(answer) * Loose, 1e-9), e.Prompt + " → " + Correct(e));
        private static double Slope(Func<double, double> f, double x) { const double h = 1e-4; return (8 * (f(x + h) - f(x - h)) - (f(x + 2 * h) - f(x - 2 * h))) / (12 * h); }
        private static double Area(Func<double, double> f, double a, double b) => Quadrature.Simpson(f, a, b, 400);

        /// <summary>「2x^3 − 3x^2 + 1」の形の式を読んで計算する。</summary>
        private static Func<double, double> Read(string text)
        {
            var terms = Regex.Matches(text.Replace(" ", "").Replace('−', '-'), @"([+-]?)(\d*)(x(?:\^(\d+))?)?").Cast<Match>().Where(m => m.Value.Trim('+', '-') != "").Select(m => (c: (m.Groups[1].Value == "-" ? -1 : 1) * (m.Groups[2].Value == "" ? 1.0 : double.Parse(m.Groups[2].Value)), p: m.Groups[3].Value == "" ? 0 : m.Groups[4].Value == "" ? 1 : int.Parse(m.Groups[4].Value))).ToArray();
            return x => terms.Sum(t => t.c * System.Math.Pow(x, t.p));
        }
        private static string After(string text, string head, string tail) { var i = text.IndexOf(head, StringComparison.Ordinal) + head.Length; return text.Substring(i, text.IndexOf(tail, i, StringComparison.Ordinal) - i); }

        // ---- 手計算の例 ----

        [Test]
        public void 極限と二分法は_手計算の例と同じ()
        {
            Assert.AreEqual(0.0248457, LimitsResult.DeltaOf(1, 2, 0.1), 1e-7); Assert.AreEqual(0, LimitsResult.DeltaOf(2, 0, 1)); Assert.Greater(LimitsResult.DeltaOf(2, 0, 1.1), 0);
            var b = Bracket.Bisect(x => x * x * x - x - 1, 1, 2, 30); CollectionAssert.AreEqual(new[] { 1.5, 1.25, 1.375, 1.3125 }, b.Take(4).Select(x => x.Middle)); Assert.AreEqual(1.3247179572, b[30].Middle, 1e-8); Assert.LessOrEqual(b[10].Width, 1e-3); Assert.Greater(b[9].Width, 1e-3);
            Assert.Throws<ArgumentException>(() => Bracket.Bisect(x => x * x + 1, 0, 1, 1)); Assert.AreEqual(0.998334, LimitsLesson.Approaches[1].f(0.1), 1e-6);
            // δ の中では必ず収まり、少しでもはみ出すと収まらない
            foreach (var shape in new[] { 0, 1 }) foreach (var a in new[] { 0.0, 0.5, 2, 3 }) foreach (var e in new[] { 0.1, 1, 2 })
            {
                double F(double x) => shape == 0 ? 2 * x + 1 : x * x; var d = LimitsResult.DeltaOf(shape, a, e);
                for (var i = -999; i <= 999; i++) Assert.Less(System.Math.Abs(F(a + d * i / 1000) - F(a)), e);
                Assert.Greater(System.Math.Max(System.Math.Abs(F(a + d * 1.001) - F(a)), System.Math.Abs(F(a - d * 1.001) - F(a))), e);
            }
        }

        [Test]
        public void 微分は_手計算の例と同じで_導関数と原始関数が合う()
        {
            Assert.AreEqual(1.05171, RealFunction.Exp.Forward(0, 0.1), 1e-5); Assert.AreEqual(1.00167, RealFunction.Exp.Central(0, 0.1), 1e-5);
            Assert.AreEqual(8.15485, DerivativeLesson.Rules[0].derivative(1), 1e-5); Assert.AreEqual(1.08060, DerivativeLesson.Rules[2].derivative(1), 1e-5); Assert.AreEqual(1.15470, RealFunction.Cubic.MeanPoints(0, 2).Single(), 1e-5);
            foreach (var r in DerivativeLesson.Rules) for (var x = -2.0; x <= 2; x += 0.25) Assert.AreEqual(Slope(r.all, x), r.derivative(x), 1e-6, r.name + " " + x);
            foreach (var f in new[] { RealFunction.Square, RealFunction.Cubic, RealFunction.Wave, RealFunction.Sine, RealFunction.Exp, RealFunction.Bell, RealFunction.Root, RealFunction.Corner }) for (var x = 0.3; x <= 2; x += 0.3) { Assert.AreEqual(Slope(f.F, x), f.D(x), 1e-6, f.Name); Assert.AreEqual(Slope(f.A, x), f.F(x), 1e-6, f.Name); }
            CollectionAssert.IsEmpty(RealFunction.Corner.MeanPoints(-1, 0.5)); Assert.IsNaN(RealFunction.Corner.D(0)); Assert.AreEqual(0, RealFunction.Corner.Central(0, 0.1));
            Assert.AreEqual(2, RealFunction.Cubic.MeanPoints(-1.5, 1.5).Count);
            // h が小さすぎると、かえって悪くなる
            Assert.Less(System.Math.Abs(RealFunction.Exp.Forward(0, 1e-8) - 1), 1e-6); Assert.Greater(System.Math.Abs(RealFunction.Exp.Forward(0, 1e-15) - 1), 1e-2);
        }

        [Test]
        public void 極値とニュートン法は_手計算の例と同じ()
        {
            var f = new Cubic(1, -3, 0, 1); CollectionAssert.AreEqual(new[] { 0.0, 2 }, f.Stationary); Assert.AreEqual(1, f.Kind(0)); Assert.AreEqual(-1, f.Kind(2)); Assert.AreEqual(1, f.F(0)); Assert.AreEqual(-3, f.F(2)); Assert.AreEqual(1, f.Inflection); Assert.AreEqual(17, f.Candidates(-1, 4).Max(f.F)); Assert.AreEqual(-3, f.Candidates(-1, 4).Min(f.F));
            Assert.AreEqual(1, new Cubic(1, 0, 0, 0).Stationary.Count); CollectionAssert.IsEmpty(new Cubic(1, 0, 0, 0).Extrema); CollectionAssert.IsEmpty(new Cubic(1, 0, 3, 0).Stationary); Assert.AreEqual(-1, new Cubic(0, 2, 0, 0).Kind(0)); CollectionAssert.IsEmpty(new Cubic(0, 0, 2, 1).Stationary);
            var box = new ExtremaResult(new Dictionary<string, int> { ["mode"] = 1, ["a"] = 1, ["b"] = 0, ["c"] = 0, ["d"] = 0, ["lo"] = 0, ["hi"] = 1, ["shape"] = 0, ["size"] = 12, ["cut"] = 50, ["eq"] = 1, ["start"] = 20, ["n"] = 3 });
            Assert.AreEqual(2, box.BestX); Assert.AreEqual(128, box.Best); Assert.AreEqual(2.1, box.Iterates[1], 1e-12); Assert.AreEqual(2.09457, box.Iterates[2], 1e-5); Assert.AreEqual(2.09455, box.Iterates[3], 1e-5);
            var two = ExtremaLesson.Equations[0]; var n = Newton.Run(two.f, two.d, 1, 3); Assert.AreEqual(1.5, n[1]); Assert.AreEqual(17.0 / 12, n[2], 1e-14); Assert.AreEqual(577.0 / 408, n[3], 1e-14);
            var swing = ExtremaLesson.Equations[2]; CollectionAssert.AreEqual(new[] { 0.0, 1, 0, 1, 0 }, Newton.Run(swing.f, swing.d, 0, 4)); Assert.AreEqual(1, Newton.Run(two.f, two.d, 0, 4).Count, "水平な接線では止まる");
            Assert.AreEqual("−x^3 + 2x^2 − 1", ExtremaLesson.Formula(-1, 2, 0, -1));
        }

        [Test]
        public void テイラー展開は_手計算の例と同じで_誤差は上限をこえない()
        {
            var t = Taylor.All; Assert.AreEqual(1.6484375, t[2].Polynomial(4, 0.5)); Assert.AreEqual(2.83771e-4, t[2].Error(4, 0.5), 1e-9); Assert.AreEqual(0.841667, t[0].Polynomial(5, 1), 1e-6); Assert.AreEqual(1.95682e-4, t[0].Error(5, 1), 1e-9);
            Assert.AreEqual(0.401042, t[3].Polynomial(4, 0.5), 1e-6); Assert.AreEqual(4.42344e-3, t[3].Error(4, 0.5), 1e-8); Assert.AreEqual(-5.6, t[3].Polynomial(6, 2), 1e-12); Assert.AreEqual(1.96875, t[4].Polynomial(5, 0.5)); Assert.AreEqual(20.78125, t[4].Polynomial(5, 1.5));
            foreach (var f in t) for (var n = 0; n <= 10; n++) for (var x = -3.0; x <= 3; x += 0.1) { var b = f.Bound(n, x); if (!double.IsNaN(b) && !double.IsNaN(f.F(x))) Assert.LessOrEqual(f.Error(n, x), b * (1 + 1e-9) + 1e-12, f.Name + " n=" + n + " x=" + x); }
            // 収束の判定は、次数をずっと上げた和と合う（境目の x = 1、−1 も）
            foreach (var f in t) foreach (var x in new[] { -3.0, -1.5, -0.9, 0.5, 0.9, 1.5, 3 }) { if (double.IsNaN(f.F(x))) { Assert.IsFalse(f.Converges(x)); continue; } double s = 0; for (var k = 0; k <= 160; k++) s += f.Term(k, x); Assert.AreEqual(f.Converges(x), System.Math.Abs(s - f.F(x)) < 1e-2, f.Name + " " + x); }
            Assert.IsTrue(t[3].Converges(1)); Assert.IsFalse(t[3].Converges(-1)); Assert.IsFalse(t[4].Converges(-1));
            Assert.AreEqual("x − x^3/6 + x^5/120", TaylorLesson.Formula(0, 6));
        }

        [Test]
        public void 積分は_手計算の例と同じ()
        {
            Func<double, double> sq = x => x * x; Assert.AreEqual(1.75, Quadrature.Left(sq, 0, 2, 4)); Assert.AreEqual(3.75, Quadrature.Right(sq, 0, 2, 4)); Assert.AreEqual(2.625, Quadrature.Middle(sq, 0, 2, 4)); Assert.AreEqual(-0.25, RealFunction.Wave.A(1) - RealFunction.Wave.A(0), 1e-12);
            foreach (var r in IntegralLesson.Rules) Assert.AreEqual(r.value, Area(r.f, r.low, r.high), 1e-6, r.left);
            foreach (var r in IntegralLesson.Rules.Take(2)) Assert.AreEqual(r.value, Area(r.g, r.newLow, r.newHigh), 1e-9, r.right);
            // 下和と上和は、細かく見た最小・最大の和と合い、本当の値をはさむ
            foreach (var func in Enumerable.Range(0, 4)) foreach (var a in new[] { -4, -1, 2 }) foreach (var n in new[] { 0, 3, 6 })
            {
                IntegralResult At(int sum) { return new IntegralResult(new Dictionary<string, int> { ["mode"] = 0, ["func"] = func, ["rule"] = 0, ["a"] = a, ["w"] = 7, ["n"] = n, ["sum"] = sum, ["x"] = 10 }, IntegralLesson.Turning[func]); }
                IntegralResult lo = At(3), hi = At(4); Assert.LessOrEqual(lo.Sum, lo.Exact + 1e-12); Assert.GreaterOrEqual(hi.Sum, hi.Exact - 1e-12);
                double p = 0, q = 0; for (var i = 0; i < lo.Count; i++) { var ys = Enumerable.Range(0, 2001).Select(k => lo.Function.F(lo.Low + lo.H * (i + k / 2000.0))).ToArray(); p += ys.Min() * lo.H; q += ys.Max() * lo.H; }
                Assert.AreEqual(p, lo.Sum, 1e-4 * (1 + System.Math.Abs(p))); Assert.AreEqual(q, hi.Sum, 1e-4 * (1 + System.Math.Abs(q)));
            }
        }

        [Test]
        public void 数値積分と広義積分は_手計算の例と同じ()
        {
            double h = System.Math.PI / 2; Assert.AreEqual(0.948059, Quadrature.Trapezoid(System.Math.Sin, 0, h, 2), 1e-6); Assert.AreEqual(1.02617, Quadrature.Middle(System.Math.Sin, 0, h, 2), 1e-5); Assert.AreEqual(1.00228, Quadrature.Simpson(System.Math.Sin, 0, h, 2), 1e-5); Assert.AreEqual(0.987116, Quadrature.Trapezoid(System.Math.Sin, 0, h, 4), 1e-6); Assert.AreEqual(1.00013, Quadrature.Simpson(System.Math.Sin, 0, h, 4), 1e-5);
            Assert.AreEqual(0.603553, Quadrature.Trapezoid(System.Math.Sqrt, 0, 1, 2), 1e-6); Assert.AreEqual(0.638071, Quadrature.Simpson(System.Math.Sqrt, 0, 1, 2), 1e-6); Assert.AreEqual(0.643283, Quadrature.Trapezoid(System.Math.Sqrt, 0, 1, 4), 1e-6); Assert.AreEqual(0.656526, Quadrature.Simpson(System.Math.Sqrt, 0, 1, 4), 1e-6);
            Assert.AreEqual(4.60517, PowerIntegral.Outer(1, 100), 1e-5); Assert.AreEqual(18, PowerIntegral.Outer(0.5, 100), 1e-9); Assert.AreEqual(10, PowerIntegral.OuterLimit(1.1), 1e-9); Assert.IsTrue(double.IsInfinity(PowerIntegral.OuterLimit(1)) && double.IsInfinity(PowerIntegral.InnerLimit(1))); Assert.AreEqual(2, PowerIntegral.InnerLimit(0.5), 1e-12);
            foreach (var p in new[] { 0.3, 1, 1.7, 3 }) { Assert.AreEqual(Area(x => System.Math.Pow(x, -p), 1, 5), PowerIntegral.Outer(p, 5), 1e-5); Assert.AreEqual(Area(x => System.Math.Pow(x, -p), 0.5, 1), PowerIntegral.Inner(p, 0.5), 1e-6); }
            Assert.Throws<ArgumentException>(() => Quadrature.Simpson(x => x, 0, 1, 3));
            // 次数：なめらかなら 2・2・4、√x の 0〜1 では 1.5
            foreach (var (func, orders) in new[] { (0, new[] { 2.0, 2, 4 }), (1, new[] { 2.0, 2, 4 }), (3, new[] { 1.5, 1.5, 1.5 }), (4, new[] { 2.0, 2, 4 }) }) for (var rule = 0; rule < 3; rule++) Assert.AreEqual(orders[rule], new NumericalResult(new Dictionary<string, int> { ["mode"] = 2, ["p"] = 20, ["far"] = 1, ["near"] = 1, ["func"] = func, ["rule"] = rule, ["n"] = 6 }).Order, 0.06, "関数 " + func + " 方法 " + rule);
        }

        [Test]
        public void 微分方程式は_手計算の例と同じで_もとの式を満たす()
        {
            Assert.AreEqual(6.32121, Ode.Relax(1, 10, 0, 1), 1e-5); Assert.AreEqual(8.64665, Ode.Relax(1, 10, 0, 2), 1e-5); Assert.AreEqual(0.227969, Ode.Oscillator(1, System.Math.Sqrt(5), 1, 0, System.Math.PI / 4).x, 1e-6);
            Func<double, double, double> f = (t, y) => -2 * y; Assert.AreEqual(0, Ode.Euler(f, 1, 0.5, 1)[1]); Assert.AreEqual(0.375, Ode.RungeKutta(f, 1, 0.5, 1)[1], 1e-12); var e = Ode.Euler(f, 1, 1.2, 3); Assert.AreEqual(-1.4, e[1], 1e-12); Assert.AreEqual(1.96, e[2], 1e-12); Assert.AreEqual(-2.744, e[3], 1e-12);
            foreach (var t in new[] { 0.5, 1, 3 })
            {
                Assert.AreEqual(-0.7 * Ode.Decay(0.7, 4, t), Slope(x => Ode.Decay(0.7, 4, x), t), 1e-7); Assert.AreEqual(0.7 * (10 - Ode.Relax(0.7, 10, 15, t)), Slope(x => Ode.Relax(0.7, 10, 15, x), t), 1e-7); var y = Ode.Logistic(0.7, 10, 1, t); Assert.AreEqual(0.7 * y * (1 - y / 10), Slope(x => Ode.Logistic(0.7, 10, 1, x), t), 1e-7);
                foreach (var g in new[] { 0, 0.5, 2, 4 }) { var (x, v) = Ode.Oscillator(g, 2, 1, 0, t); Assert.AreEqual(v, Slope(u => Ode.Oscillator(g, 2, 1, 0, u).x, t), 1e-7); Assert.AreEqual(-2 * g * v - 4 * x, Slope(u => Ode.Oscillator(g, 2, 1, 0, u).v, t), 1e-6); }
            }
            foreach (var g in new[] { 0, 0.5, 2, 4 }) { var (x, v) = Ode.Oscillator(g, 2, 1, 0, 0); Assert.AreEqual(1, x, 1e-12); Assert.AreEqual(0, v, 1e-12); }
            Assert.AreEqual(0, Ode.Logistic(1, 10, 0, 3)); Assert.AreEqual(System.Math.Exp(-1), Ode.RungeKutta((t, y) => -y, 1, 0.1, 10)[10], 1e-6);
        }

        [Test]
        public void 偏微分は_手計算の例と同じで_差分と合う()
        {
            var g = Surface.Saddle.Gradient(2, 1); Assert.AreEqual((4.0, -2.0), g); Assert.AreEqual(2.46410, Surface.Saddle.Directional(2, 1, System.Math.PI / 6), 1e-5);
            Assert.AreEqual(0.600465, Surface.Hill.Tangent(0.5, 0.5, 0.02, -0.01), 1e-6); Assert.AreEqual(0.600195, Surface.Hill.F(0.52, 0.49), 1e-6);
            CollectionAssert.AreEqual(new[] { CriticalKind.Saddle, CriticalKind.Maximum, CriticalKind.Minimum, CriticalKind.Saddle, CriticalKind.Maximum, CriticalKind.Minimum, CriticalKind.Saddle, CriticalKind.Unknown, CriticalKind.Unknown }, PartialLesson.Spots.Select(s => { var h = s.f.Second(s.x, s.y); return Surface.Classify(h.xx, h.xy, h.yy); }));
            foreach (var s in PartialLesson.Spots) { var z = s.f.Gradient(s.x, s.y); Assert.AreEqual(0, System.Math.Abs(z.x) + System.Math.Abs(z.y), 1e-12, s.f.Name + s.at); }
            foreach (var f in PartialLesson.Surfaces.Concat(new[] { Surface.FlatBowl, Surface.Cubic })) foreach (var x in new[] { -1.2, 0.3, 0.9 }) foreach (var y in new[] { -0.7, 0.4 })
            {
                var d = f.Gradient(x, y); var h = f.Second(x, y); Assert.AreEqual(Slope(t => f.F(t, y), x), d.x, 1e-7, f.Name); Assert.AreEqual(Slope(t => f.F(x, t), y), d.y, 1e-7, f.Name);
                Assert.AreEqual(Slope(t => f.Gradient(t, y).x, x), h.xx, 1e-7, f.Name); Assert.AreEqual(Slope(t => f.Gradient(x, t).x, y), h.xy, 1e-7, f.Name); Assert.AreEqual(Slope(t => f.Gradient(x, t).y, y), h.yy, 1e-7, f.Name);
            }
        }

        [Test]
        public void 等高線は_同じ高さの点だけを通り_途中で切れない()
        {
            foreach (var level in new[] { 0.5, 1, 2 })
            {
                var lines = Surface.Bowl.Contour(level, 24); Assert.AreEqual(1, lines.Count, "円は 1 本の輪"); var l = lines[0]; Assert.AreEqual(l[0].x, l[l.Count - 1].x, 1e-12); Assert.AreEqual(l[0].y, l[l.Count - 1].y, 1e-12);
                foreach (var (x, y) in l) Assert.AreEqual(level, x * x + y * y, 1e-6);
            }
            Assert.AreEqual(2, Surface.Product.Contour(1, 24).Count, "双曲線は 2 本"); foreach (var line in Surface.Product.Contour(1, 24)) foreach (var end in new[] { line[0], line[line.Count - 1] }) Assert.AreEqual(2, System.Math.Max(System.Math.Abs(end.x), System.Math.Abs(end.y)), 1e-9);
            CollectionAssert.IsEmpty(Surface.Bowl.Contour(-1, 24));
        }

        [Test]
        public void 重積分は_手計算の例と同じで_数値の積分と合う()
        {
            Assert.AreEqual(10, DoubleIntegral.Pillars((x, y) => x * x + y * y, 2, 2, 2), 1e-12); Assert.AreEqual(32.0 / 3, DoubleLesson.Solids[1].exact(2, 2), 1e-12); Assert.AreEqual(0.316060, DoubleLesson.Layers[2].total(1), 1e-6); Assert.AreEqual(25.1327, DoubleLesson.Discs[1].total(2), 1e-4); Assert.AreEqual(16.7552, DoubleLesson.Discs[1].forgot(2), 1e-4); Assert.AreEqual(1.98587, DoubleLesson.Discs[2].total(1), 1e-5);
            Assert.AreEqual(0.115192, DoubleIntegral.Sector(1, 0.2, System.Math.PI / 6), 1e-6); Assert.AreEqual(0.0104720, DoubleIntegral.Sector(1, 0.2, System.Math.PI / 6) - 0.2 * System.Math.PI / 6, 1e-7);
            foreach (var a in new[] { 0.5, 1.5, 2 })
            {
                foreach (var s in DoubleLesson.Solids) Assert.AreEqual(Area(x => Area(y => s.f(x, y), 0, 1.5), 0, a), s.exact(a, 1.5), 1e-8, s.name);
                // どちらの順序で帯を足しても、同じ値になる
                foreach (var l in DoubleLesson.Layers) { Assert.AreEqual(l.total(a), Area(l.byY, 0, a), 1e-7, l.name); Assert.AreEqual(l.total(a), Area(y => l.byX(y, a), 0, a), 1e-6, l.name); }
                Assert.AreEqual(DoubleLesson.Discs[2].total(a), 2 * System.Math.PI * Area(r => System.Math.Exp(-r * r) * r, 0, a), 1e-8);
            }
        }

        // ---- 確認問題を、文だけから別の方法で解き直す ----

        [Test]
        public void 微分の部屋の問題は_文だけから解き直しても同じ答え()
        {
            foreach (var e in Questions<LimitsLesson>("removable")) { var n = Numbers(e.Prompt); double a = n[0], k = n[1], c = n[3]; Near(e, k * ((a + 1e-6) * (a + 1e-6) - c) / 1e-6); Assert.AreEqual(a * a, c); }
            foreach (var e in Questions<LimitsLesson>("glue")) { var n = Numbers(e.Prompt.Replace("− ", "−")); double s = Numbers(Correct(e))[0]; Assert.AreEqual(n[1] * n[0] + n[2], n[4] * n[0] + s, 1e-9, e.Prompt); }
            foreach (var e in Questions<LimitsLesson>("delta")) { var n = Numbers(e.Prompt); Near(e, n[3] / n[0]); }
            foreach (var e in Questions<LimitsLesson>("root")) { var n = Numbers(e.Prompt); double a = n[1], w = n[2], lo = 0, hi = 10; for (var i = 0; i < 60; i++) { var m = (lo + hi) / 2; if ((a + m) * (a + m) - a * a < w && a * a - System.Math.Max(0, a - m) * System.Math.Max(0, a - m) < w) lo = m; else hi = m; } Near(e, lo); }
            foreach (var e in Questions<LimitsLesson>("count")) { var n = Numbers(e.Prompt); double w = n[0]; var c = 0; while (w > n[2] * (1 + 1e-12)) { w /= 2; c++; } Check(e, c); }
            foreach (var e in Questions<DerivativeLesson>("central")) { var n = Numbers(e.Prompt); double k = n[1], a = n[2], h = n[3]; double F(double x) => x * x * x - k * x; Check(e, (F(a + h) - F(a - h)) / (2 * h), 1e-6); }
            foreach (var e in Questions<DerivativeLesson>("product")) { var n = Numbers(e.Prompt.Replace("− ", "−")); double p = n[0], q = n[1], a = n[2]; Near(e, Slope(x => (p * x + q) * System.Math.Exp(x), a) / System.Math.Exp(a)); }
            foreach (var e in Questions<DerivativeLesson>("chain")) { var n = Numbers(e.Prompt.Replace("− ", "−")); double a = n[3]; Near(e, Slope(x => System.Math.Pow(n[0] * x + n[1], n[2]), a)); }
            foreach (var e in Questions<DerivativeLesson>("onesided")) { var n = Numbers(e.Prompt); double F(double x) => n[0] * System.Math.Abs(x - n[1]) + n[2] * x + n[3]; Check(e, (F(n[1]) - F(n[1] - 0.5)) / 0.5, 1e-6); }
            foreach (var e in Questions<DerivativeLesson>("mean")) { var n = Numbers(e.Prompt); double a = n[1], b = n[2], c = Numbers(Correct(e))[0]; Assert.AreEqual((1 / b - 1 / a) / (b - a), -1 / (c * c), 1e-9); Assert.IsTrue(c > a && c < b); }
        }

        [Test]
        public void 極値とテイラー展開の問題は_文だけから解き直しても同じ答え()
        {
            foreach (var e in Questions<ExtremaLesson>("extremum")) { var f = Read(After(e.Prompt, "f(x) = ", " が")); var x = Numbers(Correct(e))[0]; Assert.IsTrue(f(x) > f(x - 0.01) && f(x) > f(x + 0.01), e.Prompt + Correct(e)); foreach (var c in e.Choices.Where(c => c.Id != e.Correct)) { var y = Numbers(c.Label)[0]; Assert.IsFalse(f(y) > f(y - 0.01) && f(y) > f(y + 0.01), e.Prompt + c.Label); } }
            foreach (var e in Questions<ExtremaLesson>("inflection")) { var f = Read(After(e.Prompt, "f(x) = ", " の")); double D2(double x) => f(x + 0.1) - 2 * f(x) + f(x - 0.1); Assert.AreEqual(0, D2(Numbers(Correct(e))[0]), 1e-9); foreach (var c in e.Choices.Where(c => c.Id != e.Correct)) Assert.Greater(System.Math.Abs(D2(Numbers(c.Label)[0])), 1e-6); }
            foreach (var e in Questions<ExtremaLesson>("closed")) { var f = Read(After(e.Prompt, "f(x) = ", " の")); var n = Numbers(After(e.Prompt, "[", "]").Replace(", ", " ")); Check(e, Enumerable.Range(0, 4001).Max(i => f(n[0] + (n[1] - n[0]) * i / 4000)), 1e-6); }
            foreach (var e in Questions<ExtremaLesson>("box")) { var l = Numbers(e.Prompt)[1]; var best = Enumerable.Range(0, 3001).Select(i => l / 2 * i / 3000).OrderByDescending(x => x * (l - 2 * x) * (l - 2 * x)).First(); Assert.AreEqual(best, Numbers(Correct(e))[0], l / 3000); }
            foreach (var e in Questions<ExtremaLesson>("newton")) { var n = Numbers(e.Prompt.Replace("− ", "")); double m = n[1], x = n[3]; Near(e, (x + m / x) / 2); }
            var names = Taylor.All.Select(t => t.Name).ToArray(); Func<double, double>[] real = { System.Math.Sin, System.Math.Cos, System.Math.Exp, x => System.Math.Log(1 + x), x => 1 / (1 - x) };
            foreach (var e in Questions<TaylorLesson>("value"))
            {
                var f = Array.FindIndex(names, n => e.Prompt.StartsWith(n, StringComparison.Ordinal)); int d = (int)Numbers(After(e.Prompt, "まわりの ", " 次"))[0]; var x = Numbers(After(e.Prompt, "多項式に、x = ", " を"))[0]; double s = 0, fact = 1;
                for (var k = 0; k <= d; k++) { if (k > 0) fact *= k; var c = f == 0 ? new[] { 0.0, 1, 0, -1 }[k % 4] : f == 1 ? new[] { 1.0, 0, -1, 0 }[k % 4] : f == 2 ? 1 : k == 0 ? 0 : (k % 2 == 1 ? 1 : -1) * fact / k; s += c / fact * System.Math.Pow(x, k); }
                Near(e, s);
            }
            foreach (var e in Questions<TaylorLesson>("bound")) { var n = Numbers(After(e.Prompt, "関数の ", " 次")); var x = Numbers(After(e.Prompt, "x = ", " の"))[0]; var m = Numbers(After(e.Prompt, "大きさが ", " 以下"))[0]; double r = m; for (var k = 1; k <= n[0] + 1; k++) r *= x / k; Near(e, r); }
            foreach (var e in Questions<TaylorLesson>("first")) { var n = Numbers(e.Prompt); double r = 1; for (var k = 1; k <= n[0] + 2; k++) r *= n[1] / k; Near(e, r); }
            foreach (var e in Questions<TaylorLesson>("range"))
            {
                var f = Array.FindIndex(names, n => e.Prompt.StartsWith(n, StringComparison.Ordinal)); var x = Numbers(After(e.Prompt, "級数は、x = ", " で"))[0]; double s = 0, was = 0; for (var k = 0; k <= 170 && System.Math.Abs(s) < 1e12; k++) { was = s; s += Taylor.All[f].Term(k, x); }
                var ok = !double.IsNaN(real[f](x)) && System.Math.Abs((s + was) / 2 - real[f](x)) < 1e-3 && System.Math.Abs(s - was) < 0.01; Assert.AreEqual(ok ? "converges" : "diverges", e.Correct, e.Prompt);
            }
            foreach (var e in Questions<TaylorLesson>("geometric")) { var d = Numbers(After(e.Prompt, "を ", " 次"))[0]; var x = Numbers(After(e.Prompt, "近似する。x = ", " の"))[0]; double s = 0; for (var k = 0; k <= d; k++) s += System.Math.Pow(x, k); Near(e, System.Math.Abs(1 / (1 - x) - s)); }
        }

        [Test]
        public void 積分の部屋の問題は_文だけから解き直しても同じ答え()
        {
            foreach (var e in Questions<IntegralLesson>("riemann")) { var c = Read(After(e.Prompt, "f(x) = ", " を")); var b = Numbers(After(e.Prompt, "0 から ", " まで"))[0]; var n = (int)Numbers(After(e.Prompt, "まで ", " 等分"))[0]; Check(e, Enumerable.Range(0, n).Sum(i => c(b * i / n)) * b / n); }
            foreach (var e in Questions<IntegralLesson>("signed")) { var f = Read(After(e.Prompt, "f(x) = ", " を")); var n = Numbers(After(e.Prompt, "を、", " まで")); Check(e, Area(f, n[0], n[1]), 1e-6); }
            foreach (var e in Questions<IntegralLesson>("fundamental")) { var f = Read(After(e.Prompt, "f(t) = ", " を").Replace('t', 'x')); var x = Numbers(After(e.Prompt, "F'(", ")"))[0]; Near(e, (Area(f, 0, x + 1e-3) - Area(f, 0, x - 1e-3)) / 2e-3); }
            foreach (var e in Questions<IntegralLesson>("replace")) { var n = Numbers(e.Prompt); Near(e, Area(x => System.Math.Pow(n[0] * x + n[1], n[2]), 0, n[4])); }
            foreach (var e in Questions<IntegralLesson>("parts")) { var k = Read(After(e.Prompt, "e^(", ")")); var b = Numbers(After(e.Prompt, "0 から ", " まで"))[0]; Near(e, Area(x => x * System.Math.Exp(k(x)), 0, b)); }
            foreach (var kind in new[] { "outer", "inner" }) foreach (var e in Questions<NumericalLesson>(kind))
            {
                var c = Numbers(e.Prompt)[0]; var p = Numbers(After(e.Prompt, "/x^", " を"))[0]; var outer = kind == "outer";
                // 端を 100 倍ずつ遠く（近く）して、増えるぶんが小さくなっていけば収束する
                double Part(int i) => outer ? Area(u => c * System.Math.Exp(u * (1 - p)), i * 4.6, (i + 1) * 4.6) : Area(u => c * System.Math.Exp(-u * (1 - p)), i * 4.6, (i + 1) * 4.6);
                var converge = Part(1) < Part(0) * 0.999; if (!converge) { StringAssert.Contains("発散", Correct(e), e.Prompt); continue; }
                Near(e, Enumerable.Range(0, 40).Sum(Part));
            }
            foreach (var e in Questions<NumericalLesson>("trapezoid")) { var n = Numbers(e.Prompt.Replace("、", " ")); double s = 0; for (var i = 1; i < 5; i++) s += (n[i] + n[i + 1]) / 2 * n[0]; Near(e, s); }
            foreach (var e in Questions<NumericalLesson>("simpson")) { var n = Numbers(e.Prompt.Replace("、", " ")); double s = 0; for (var i = 1; i < 5; i += 2) s += (n[i] + 4 * n[i + 1] + n[i + 2]) * n[0] / 3; Near(e, s); }
            foreach (var e in Questions<NumericalLesson>("order")) { var n = Numbers(e.Prompt); var order = System.Math.Round(System.Math.Log(n[1] / n[3], 2)); Assert.AreEqual(n[1] / n[3], System.Math.Pow(2, order), 0.1); Assert.AreEqual(n[3] / System.Math.Pow(n[4] / n[2], order), Numbers(Correct(e))[0], n[3] * 0.01, e.Prompt); }
        }

        [Test]
        public void 微分方程式の問題は_文だけから解き直しても同じ答え()
        {
            foreach (var e in Questions<OdeLesson>("relax")) { var k = Numbers(After(e.Prompt, "= ", "("))[0]; var a = Numbers(After(e.Prompt, "(", " −"))[0]; var y = Numbers(After(e.Prompt, "y(0) = ", " の"))[0]; var t = Numbers(After(e.Prompt, "とき、y(", ")"))[0]; Near(e, Ode.RungeKutta((s, u) => k * (a - u), y, t / 1000, 1000)[1000]); }
            foreach (var e in Questions<OdeLesson>("logistic")) { var r = Numbers(After(e.Prompt, "= ", "y("))[0]; var k = Numbers(After(e.Prompt, "y/", ")"))[0]; Near(e, Enumerable.Range(0, 2001).Max(i => r * k * i / 2000 * (1 - i / 2000.0))); }
            foreach (var e in Questions<OdeLesson>("omega"))
            {
                double b = Numbers(After(e.Prompt, "x'' + ", "x'"))[0], c = Numbers(After(e.Prompt, "x' + ", "x ="))[0], w = Numbers(Correct(e))[0];
                // e^(−bt/2) cos(wt) が、もとの式を満たす
                Func<double, double> x = t => System.Math.Exp(-b * t / 2) * System.Math.Cos(w * t); const double h = 1e-3, at = 0.3; double d1 = (x(at + h) - x(at - h)) / (2 * h), d2 = (x(at + h) - 2 * x(at) + x(at - h)) / (h * h); Assert.AreEqual(0, d2 + b * d1 + c * x(at), 0.02, e.Prompt);
            }
            foreach (var e in Questions<OdeLesson>("euler")) { var k = Numbers(After(e.Prompt, "= −", "y"))[0]; var y = Numbers(After(e.Prompt, "y(0) = ", " を"))[0]; var h = Numbers(After(e.Prompt, "h = ", " の"))[0]; Near(e, Ode.Euler((t, u) => -k * u, y, h, 2)[2]); }
            foreach (var e in Questions<OdeLesson>("limit")) { var k = Numbers(After(e.Prompt, "= −", "y"))[0]; var h = Numbers(Correct(e))[0]; double End(double s) => System.Math.Abs(Ode.Euler((t, u) => -k * u, 1, s, 200)[200]); Assert.Less(End(h * 0.99), 1); Assert.Greater(End(h * 1.01), 1); }
        }

        [Test]
        public void 多変数の部屋の問題は_文だけから解き直しても同じ答え()
        {
            foreach (var e in Questions<PartialLesson>("length")) { var m = Regex.Match(e.Prompt, @"= (\d*)x\^2 \+ (\d*)y\^2 の、点 \((−?\d+), (−?\d+)\)"); double C(int i) => m.Groups[i].Value == "" ? 1 : Numbers(m.Groups[i].Value)[0]; double x = Slope(t => C(1) * t * t, C(3)), y = Slope(t => C(2) * t * t, C(4)); Near(e, System.Math.Sqrt(x * x + y * y)); }
            foreach (var e in Questions<PartialLesson>("directional")) { var m = Regex.Match(e.Prompt, @"∂x = (\S+?)、∂f/∂y = (\S+) だった.*から (\d+)°"); double a = Numbers(m.Groups[1].Value)[0], b = Numbers(m.Groups[2].Value)[0], t = Numbers(m.Groups[3].Value)[0] * System.Math.PI / 180; Near(e, a * System.Math.Cos(t) + b * System.Math.Sin(t)); }
            foreach (var e in Questions<PartialLesson>("plane")) { var m = Regex.Match(e.Prompt, @"f = (\S+?)、∂f/∂x = (\S+?)、∂f/∂y = (\S+) だった。x が (\S+?)、y が (\S+) だけ"); double G(int i) => Numbers(m.Groups[i].Value)[0]; Near(e, G(1) + G(2) * G(4) + G(3) * G(5)); }
            foreach (var e in Questions<PartialLesson>("angle")) { var m = Regex.Match(e.Prompt, @"∂x = (\S+?)、∂f/∂y = (\S+) だった"); double a = Numbers(m.Groups[1].Value)[0], b = Numbers(m.Groups[2].Value)[0]; var best = Enumerable.Range(0, 36000).Select(i => i / 100.0).OrderByDescending(t => a * System.Math.Cos(t * System.Math.PI / 180) + b * System.Math.Sin(t * System.Math.PI / 180)).First(); Assert.AreEqual(best, Numbers(Correct(e))[0], 0.06, e.Prompt); }
            foreach (var e in Questions<PartialLesson>("kind"))
            {
                var m = Regex.Match(e.Prompt, @"f_xx = (\S+?)、f_xy = (\S+?)、f_yy = (\S+) だった"); double a = Numbers(m.Groups[1].Value)[0], b = Numbers(m.Groups[2].Value)[0], c = Numbers(m.Groups[3].Value)[0];
                // 全部の向きの曲がり方（2 次式の値）を調べる
                var q = Enumerable.Range(0, 7200).Select(i => i * System.Math.PI / 7200).Select(t => a * System.Math.Cos(t) * System.Math.Cos(t) + 2 * b * System.Math.Cos(t) * System.Math.Sin(t) + c * System.Math.Sin(t) * System.Math.Sin(t)).ToArray();
                Assert.AreEqual(q.Min() > 1e-4 ? "min" : q.Max() < -1e-4 ? "max" : q.Min() < -1e-4 && q.Max() > 1e-4 ? "saddle" : "unknown", e.Correct, e.Prompt);
            }
            double Plane(Func<double, double, double> f, double a, Func<double, double> to) => Quadrature.Simpson(x => to(x) == 0 ? 0 : Quadrature.Simpson(y => f(x, y), 0, to(x), 20), 0, a, 40);
            foreach (var e in Questions<DoubleLesson>("rectangle", 60)) { var a = Numbers(After(e.Prompt, "x が 0 から ", "、"))[0]; var b = Numbers(After(e.Prompt, "y が 0 から ", " の"))[0]; Near(e, Plane((x, y) => x * x + y * y, a, x => b)); }
            foreach (var e in Questions<DoubleLesson>("pillars")) { var a = Numbers(After(e.Prompt, "1 辺 ", " の"))[0]; var n = (int)Numbers(After(e.Prompt, "横も ", " 等分"))[0]; Near(e, DoubleIntegral.Pillars((x, y) => x * x + y * y, a, a, n)); }
            foreach (var e in Questions<DoubleLesson>("triangle", 60)) { var m = Regex.Match(e.Prompt, @"= (\d*)x \+ (\d*)y を.*x が 0 から (\d+)"); double C(int i) => m.Groups[i].Value == "" ? 1 : Numbers(m.Groups[i].Value)[0]; Near(e, Plane((x, y) => C(1) * x + C(2) * y, C(3), x => x)); }
            foreach (var e in Questions<DoubleLesson>("polar")) { var a = Numbers(After(e.Prompt, "半径 ", " の"))[0]; StringAssert.EndsWith("π", Correct(e)); Near(e, 2 * Area(r => r * r * r, 0, a)); }
            foreach (var e in Questions<DoubleLesson>("cell")) { var m = Regex.Match(e.Prompt, @"半径 (\d+)、幅 Δr = (\S+?)、角度 (\d+)°"); double r = Numbers(m.Groups[1].Value)[0], d = Numbers(m.Groups[2].Value)[0], t = Numbers(m.Groups[3].Value)[0] * System.Math.PI / 180; Near(e, t * Area(x => x, r, r + d) - r * d * t); }
        }
    }
}
