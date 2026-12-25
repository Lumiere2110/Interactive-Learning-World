using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Math.Calculus
{
    /// <summary>区間を等分した和（リーマン和・台形則・シンプソン則）。</summary>
    public static class Quadrature
    {
        private static double Sum(Func<double, double> f, double a, double h, int n, double offset) { double s = 0; for (var i = 0; i < n; i++) s += f(a + (i + offset) * h); return s * h; }
        public static double Left(Func<double, double> f, double a, double b, int n) => Sum(f, a, (b - a) / n, n, 0);
        public static double Right(Func<double, double> f, double a, double b, int n) => Sum(f, a, (b - a) / n, n, 1);
        public static double Middle(Func<double, double> f, double a, double b, int n) => Sum(f, a, (b - a) / n, n, 0.5);
        public static double Trapezoid(Func<double, double> f, double a, double b, int n) { double h = (b - a) / n, s = (f(a) + f(b)) / 2; for (var i = 1; i < n; i++) s += f(a + i * h); return s * h; }
        /// <summary>分割数は偶数。</summary>
        public static double Simpson(Func<double, double> f, double a, double b, int n)
        {
            if (n < 2 || n % 2 != 0) throw new ArgumentException("シンプソン則の分割数は偶数。");
            double h = (b - a) / n, s = f(a) + f(b); for (var i = 1; i < n; i++) s += (i % 2 == 1 ? 4 : 2) * f(a + i * h);
            return s * h / 3;
        }

        /// <summary>小区間ごとの、いちばん小さい値といちばん大きい値の和（下和・上和）。turning は、増減が変わる所。</summary>
        public static (double lower, double upper) Bounds(Func<double, double> f, double a, double b, int n, IEnumerable<double> turning)
        {
            double h = (b - a) / n, lo = 0, hi = 0; var turns = turning.ToArray();
            for (var i = 0; i < n; i++) { var (p, q) = Extremes(f, a + i * h, a + (i + 1) * h, turns); lo += p; hi += q; }
            return (lo * h, hi * h);
        }

        public static (double low, double high) Extremes(Func<double, double> f, double l, double r, IEnumerable<double> turning)
        {
            var ys = new[] { f(l), f(r) }.Concat(turning.Where(t => t > l && t < r).Select(f)).ToArray();
            return (ys.Min(), ys.Max());
        }
    }

    /// <summary>1/x^p の広義積分。</summary>
    public static class PowerIntegral
    {
        /// <summary>1 から r まで。</summary>
        public static double Outer(double p, double r) => System.Math.Abs(p - 1) < 1e-12 ? System.Math.Log(r) : (1 - System.Math.Pow(r, 1 - p)) / (p - 1);
        /// <summary>a から 1 まで。</summary>
        public static double Inner(double p, double a) => System.Math.Abs(p - 1) < 1e-12 ? -System.Math.Log(a) : (1 - System.Math.Pow(a, 1 - p)) / (1 - p);
        /// <summary>行き先（発散するなら無限大）。</summary>
        public static double OuterLimit(double p) => p > 1 + 1e-12 ? 1 / (p - 1) : double.PositiveInfinity;
        public static double InnerLimit(double p) => p < 1 - 1e-12 ? 1 / (1 - p) : double.PositiveInfinity;
    }

    /// <summary>常微分方程式の解と、数値の解き方。</summary>
    public static class Ode
    {
        /// <summary>y' = −k y。</summary>
        public static double Decay(double k, double y0, double t) => y0 * System.Math.Exp(-k * t);
        /// <summary>y' = k (A − y)。</summary>
        public static double Relax(double k, double a, double y0, double t) => a + (y0 - a) * System.Math.Exp(-k * t);
        /// <summary>y' = r y (1 − y/K)。</summary>
        public static double Logistic(double r, double k, double y0, double t) => y0 == 0 ? 0 : k / (1 + (k / y0 - 1) * System.Math.Exp(-r * t));

        /// <summary>x'' + 2γx' + ω²x = 0 の位置と速度。</summary>
        public static (double x, double v) Oscillator(double g, double w, double x0, double v0, double t)
        {
            var e = System.Math.Exp(-g * t); var d = g * g - w * w;
            if (System.Math.Abs(d) < 1e-12) { var c = v0 + g * x0; return (e * (x0 + c * t), e * (c - g * (x0 + c * t))); }
            if (d < 0) { double q = System.Math.Sqrt(-d), c = (v0 + g * x0) / q, cos = System.Math.Cos(q * t), sin = System.Math.Sin(q * t); return (e * (x0 * cos + c * sin), e * (-g * (x0 * cos + c * sin) + q * (c * cos - x0 * sin))); }
            double s = System.Math.Sqrt(d), r1 = -g + s, r2 = -g - s, b = (v0 - r1 * x0) / (r2 - r1), a = x0 - b;
            return (a * System.Math.Exp(r1 * t) + b * System.Math.Exp(r2 * t), a * r1 * System.Math.Exp(r1 * t) + b * r2 * System.Math.Exp(r2 * t));
        }

        public static IReadOnlyList<double> Euler(Func<double, double, double> f, double y0, double h, int count) { var l = new List<double> { y0 }; for (var i = 0; i < count; i++) l.Add(l[i] + h * f(i * h, l[i])); return l; }
        /// <summary>4 次のルンゲ・クッタ法。</summary>
        public static IReadOnlyList<double> RungeKutta(Func<double, double, double> f, double y0, double h, int count)
        {
            var l = new List<double> { y0 };
            for (var i = 0; i < count; i++) { double t = i * h, y = l[i], a = f(t, y), b = f(t + h / 2, y + h * a / 2), c = f(t + h / 2, y + h * b / 2), d = f(t + h, y + h * c); l.Add(y + h * (a + 2 * b + 2 * c + d) / 6); }
            return l;
        }
    }
}
