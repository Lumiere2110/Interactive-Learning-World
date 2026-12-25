using System;

namespace ILW.Models.Eng.Signals
{
    /// <summary>1 次の RC フィルタ（不変。出力は開放）。ローパスは C の両端、ハイパスは R の両端が出力。</summary>
    public sealed class RcFilter
    {
        public RcFilter(bool highPass, double r, double c)
        {
            if (!(r > 0) || !(c > 0)) throw new ArgumentOutOfRangeException(nameof(r), "R・C は正。");
            HighPass = highPass; R = r; C = c;
        }

        public bool HighPass { get; }
        public double R { get; }
        public double C { get; }
        public double Cutoff => 1 / (2 * System.Math.PI * R * C);

        /// <summary>振幅の比（出力 ÷ 入力）。</summary>
        public double Gain(double hertz)
        {
            var x = Ratio(hertz);
            return (HighPass ? x : 1) / System.Math.Sqrt(1 + x * x);
        }

        public double Decibels(double hertz) => 20 * System.Math.Log10(Gain(hertz));

        /// <summary>出力の位相（rad。進みが正、遅れが負）。</summary>
        public double Phase(double hertz) => HighPass ? System.Math.Atan(1 / Ratio(hertz)) : -System.Math.Atan(Ratio(hertz));

        /// <summary>折れ線近似のゲイン（dB）。</summary>
        public double Asymptote(double hertz)
        {
            var d = 20 * System.Math.Log10(Ratio(hertz));
            return HighPass ? System.Math.Min(d, 0) : System.Math.Min(-d, 0);
        }

        private double Ratio(double hertz) => hertz > 0 ? hertz / Cutoff : throw new ArgumentOutOfRangeException(nameof(hertz), hertz, "周波数は正。");
    }
}
