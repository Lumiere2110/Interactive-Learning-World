using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Math.Calculus
{
    /// <summary>x = 0 のまわりのテイラー展開。</summary>
    public sealed class Taylor
    {
        private readonly Func<int, double> coefficient;
        private readonly Func<int, double, double> derivativeBound;
        private Taylor(string name, Func<double, double> f, Func<int, double> c, Func<int, double, double> bound, double radius, bool includesRight) { Name = name; F = x => Defined(x) ? f(x) : double.NaN; coefficient = c; derivativeBound = bound; Radius = radius; IncludesRight = includesRight; }

        public string Name { get; }
        /// <summary>元の関数（値が無い所は NaN）。</summary>
        public Func<double, double> F { get; }
        /// <summary>収束半径（どこでも収束するなら無限大）。</summary>
        public double Radius { get; }
        private bool IncludesRight { get; }

        private static double Factorial(int n) { double r = 1; for (var i = 2; i <= n; i++) r *= i; return r; }
        public static readonly IReadOnlyList<Taylor> All = new[]
        {
            new Taylor("sin x", System.Math.Sin, k => k % 2 == 0 ? 0 : (k % 4 == 1 ? 1 : -1) / Factorial(k), (n, x) => 1, double.PositiveInfinity, true),
            new Taylor("cos x", System.Math.Cos, k => k % 2 == 1 ? 0 : (k % 4 == 0 ? 1 : -1) / Factorial(k), (n, x) => 1, double.PositiveInfinity, true),
            new Taylor("e^x", System.Math.Exp, k => 1 / Factorial(k), (n, x) => System.Math.Max(1, System.Math.Exp(x)), double.PositiveInfinity, true),
            new Taylor("ln(1 + x)", x => System.Math.Log(1 + x), k => k == 0 ? 0 : (k % 2 == 1 ? 1.0 : -1) / k, (n, x) => Factorial(n) / System.Math.Pow(1 + System.Math.Min(0, x), n + 1), 1, true),
            new Taylor("1/(1 − x)", x => 1 / (1 - x), k => 1, (n, x) => Factorial(n + 1) / System.Math.Pow(1 - System.Math.Max(0, x), n + 2), 1, false),
        };

        private bool Defined(double x) => Name == "ln(1 + x)" ? x > -1 + 1e-12 : Name != "1/(1 − x)" || System.Math.Abs(x - 1) > 1e-12;
        public double Coefficient(int k) => coefficient(k);
        public double Term(int k, double x) => coefficient(k) * System.Math.Pow(x, k);
        public double Polynomial(int n, double x) { double s = 0; for (var k = n; k >= 0; k--) s = s * x + coefficient(k); return s; }
        public double Error(int n, double x) => System.Math.Abs(F(x) - Polynomial(n, x));

        /// <summary>ラグランジュの剰余項による誤差の上限（0 と x の間に値の無い所があるときは NaN）。</summary>
        public double Bound(int n, double x)
        {
            if (!Defined(x) || Name == "1/(1 − x)" && x >= 1) return double.NaN;
            return derivativeBound(n, x) * System.Math.Pow(System.Math.Abs(x), n + 1) / Factorial(n + 1);
        }

        /// <summary>次数を上げていくと、元の関数の値に近づくか。</summary>
        public bool Converges(double x) => double.IsInfinity(Radius) || System.Math.Abs(x) < Radius - 1e-12 || Name == "ln(1 + x)" && System.Math.Abs(x - 1) < 1e-12;
    }
}
