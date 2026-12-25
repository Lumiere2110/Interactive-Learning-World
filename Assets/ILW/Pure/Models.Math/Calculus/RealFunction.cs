using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Math.Calculus
{
    /// <summary>1 変数の関数。名前（画面の式）と、値・導関数・原始関数。</summary>
    public sealed class RealFunction
    {
        public RealFunction(string name, Func<double, double> f, Func<double, double> derivative, Func<double, double> antiderivative = null, string derivativeName = null) { Name = name; F = f; D = derivative; A = antiderivative; DerivativeName = derivativeName; }
        public string Name { get; }
        public Func<double, double> F { get; }
        public Func<double, double> D { get; }
        public Func<double, double> A { get; }
        public string DerivativeName { get; }

        public static readonly RealFunction Square = new RealFunction("x^2", x => x * x, x => 2 * x, x => x * x * x / 3, "2x");
        public static readonly RealFunction Cubic = new RealFunction("x^3 − 3x", x => x * x * x - 3 * x, x => 3 * x * x - 3, x => x * x * x * x / 4 - 1.5 * x * x, "3x^2 − 3");
        public static readonly RealFunction Wave = new RealFunction("x^3 − x", x => x * x * x - x, x => 3 * x * x - 1, x => x * x * x * x / 4 - x * x / 2, "3x^2 − 1");
        public static readonly RealFunction Sine = new RealFunction("sin x", System.Math.Sin, System.Math.Cos, x => -System.Math.Cos(x), "cos x");
        public static readonly RealFunction Exp = new RealFunction("e^x", System.Math.Exp, System.Math.Exp, System.Math.Exp, "e^x");
        public static readonly RealFunction Bell = new RealFunction("1/(1 + x^2)", x => 1 / (1 + x * x), x => -2 * x / ((1 + x * x) * (1 + x * x)), System.Math.Atan, "−2x/(1 + x^2)^2");
        /// <summary>x = 0 に角がある（導関数は、0 では値が無い）。</summary>
        public static readonly RealFunction Corner = new RealFunction("|x|", System.Math.Abs, x => x == 0 ? double.NaN : System.Math.Sign(x), x => x * System.Math.Abs(x) / 2, "x > 0 で 1、x < 0 で −1");
        public static readonly RealFunction Root = new RealFunction("√x", System.Math.Sqrt, x => 0.5 / System.Math.Sqrt(x), x => 2 * x * System.Math.Sqrt(x) / 3, "1/(2√x)");

        /// <summary>前進差分・中心差分（計算機の丸め誤差も、そのまま現れる）。</summary>
        public double Forward(double a, double h) => (F(a + h) - F(a)) / h;
        public double Central(double a, double h) => (F(a + h) - F(a - h)) / (2 * h);

        /// <summary>平均値の定理の c：区間 (a, b) の中で、導関数が平均の傾きと同じになる所を全部。</summary>
        public IReadOnlyList<double> MeanPoints(double a, double b)
        {
            var slope = (F(b) - F(a)) / (b - a);
            const int n = 2000;
            var found = new List<double>();
            // 傾きが飛び越えるだけの所（角）は数えない
            bool Real(double c) => System.Math.Abs(D(c) - slope) < 1e-6;
            for (var i = 0; i < n; i++)
            {
                double l = a + (b - a) * (i + 0.5) / (n + 1), r = a + (b - a) * (i + 1.5) / (n + 1), p = D(l) - slope, q = D(r) - slope;
                if (double.IsNaN(p) || double.IsNaN(q)) continue;
                if (p == 0) { if (found.Count == 0 || l - found[found.Count - 1] > (b - a) / 100) found.Add(l); continue; }
                if (p * q >= 0) continue;
                for (var k = 0; k < 60; k++) { var m = (l + r) / 2; if ((D(m) - slope) * p > 0) l = m; else r = m; }
                if (Real((l + r) / 2)) found.Add((l + r) / 2);
            }
            return found;
        }
    }

    /// <summary>二分法の 1 段。</summary>
    public sealed class Bracket
    {
        public Bracket(double low, double high) { Low = low; High = high; }
        public double Low { get; }
        public double High { get; }
        public double Middle => (Low + High) / 2;
        public double Width => High - Low;

        /// <summary>はじめの区間から count 回、半分にする。</summary>
        public static IReadOnlyList<Bracket> Bisect(Func<double, double> f, double low, double high, int count)
        {
            if (f(low) * f(high) > 0) throw new ArgumentException("両端の符号が同じ。");
            var list = new List<Bracket> { new Bracket(low, high) };
            for (var i = 0; i < count; i++) { var b = list[i]; list.Add(f(b.Middle) * f(b.Low) > 0 ? new Bracket(b.Middle, b.High) : new Bracket(b.Low, b.Middle)); }
            return list;
        }
    }

    /// <summary>3 次（以下）の式 a x^3 + b x^2 + c x + d。</summary>
    public sealed class Cubic
    {
        public Cubic(double a, double b, double c, double d) { A = a; B = b; C = c; Constant = d; }
        public double A { get; }
        public double B { get; }
        public double C { get; }
        public double Constant { get; }
        public double F(double x) => ((A * x + B) * x + C) * x + Constant;
        public double D(double x) => (3 * A * x + 2 * B) * x + C;
        public double D2(double x) => 6 * A * x + 2 * B;

        /// <summary>接線が水平になる所（小さい順。いつも 0 の導関数は数えない）。</summary>
        public IReadOnlyList<double> Stationary
        {
            get
            {
                if (A == 0) return B == 0 ? new double[0] : new[] { -C / (2 * B) };
                var disc = B * B - 3 * A * C;
                if (disc < 0) return new double[0];
                if (disc == 0) return new[] { -B / (3 * A) };
                var r = System.Math.Sqrt(disc);
                return new[] { (-B - r) / (3 * A), (-B + r) / (3 * A) }.OrderBy(x => x).ToArray();
            }
        }

        /// <summary>極値になる所（符号が変わらない重解は入らない）。</summary>
        public IReadOnlyList<double> Extrema => A != 0 && Stationary.Count == 1 ? new double[0] : Stationary;
        /// <summary>1＝極大、−1＝極小、0＝どちらでもない。</summary>
        public int Kind(double x) => System.Math.Sign(-D2(x));
        public double? Inflection => A == 0 ? (double?)null : -B / (3 * A);

        /// <summary>閉区間で比べる候補（両端と、中にある水平な所）。</summary>
        public IReadOnlyList<double> Candidates(double p, double q) => new[] { p }.Concat(Stationary.Where(x => x > p && x < q)).Concat(new[] { q }).ToArray();
    }

    /// <summary>ニュートン法の 1 回ごとの x。接線が水平になったら、そこで止まる。</summary>
    public static class Newton
    {
        public static IReadOnlyList<double> Run(Func<double, double> f, Func<double, double> d, double start, int count)
        {
            var list = new List<double> { start };
            for (var i = 0; i < count; i++) { var x = list[i]; var s = d(x); if (System.Math.Abs(s) < 1e-12) break; list.Add(x - f(x) / s); }
            return list;
        }
    }
}
