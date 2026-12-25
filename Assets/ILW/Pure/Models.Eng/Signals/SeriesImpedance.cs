using System;

namespace ILW.Models.Eng.Signals
{
    /// <summary>
    /// R・L・C の直列回路の正弦波定常状態（不変。単位は SI、大きさは実効値）。L = 0 はコイル無し、C = null はコンデンサ無し（導線）。
    /// 位相 φ は、電流が電圧より遅れる角を正とする（誘導性が正）。
    /// </summary>
    public sealed class SeriesImpedance
    {
        public SeriesImpedance(double volts, double hertz, double r, double l = 0, double? c = null)
        {
            if (!(volts >= 0) || !(hertz > 0) || !(r > 0) || !(l >= 0) || (c != null && !(c > 0))) throw new ArgumentOutOfRangeException(nameof(r), "V・L は 0 以上、f・R・C は正。");
            Volts = volts; Hertz = hertz; R = r; L = l; C = c;
        }

        public double Volts { get; }
        public double Hertz { get; }
        public double R { get; }
        public double L { get; }
        public double? C { get; }

        public double Omega => 2 * System.Math.PI * Hertz;
        public double InductiveReactance => Omega * L;
        public double CapacitiveReactance => C == null ? 0 : 1 / (Omega * C.Value);
        public double Reactance => InductiveReactance - CapacitiveReactance;
        public double Impedance => System.Math.Sqrt(R * R + Reactance * Reactance);
        /// <summary>電流の遅れ（rad）。</summary>
        public double Phase => System.Math.Atan2(Reactance, R);

        public double Current => Volts / Impedance;
        public double ResistorVoltage => Current * R;
        public double InductorVoltage => Current * InductiveReactance;
        public double CapacitorVoltage => Current * CapacitiveReactance;

        public double Apparent => Volts * Current;
        public double PowerFactor => R / Impedance;
        public double Active => Current * Current * R;
        /// <summary>無効電力（コイルが多いとき正、コンデンサが多いとき負）。</summary>
        public double Reactive => Current * Current * Reactance;

        /// <summary>共振周波数（L と C の両方があるときだけ）。</summary>
        public double? Resonance => C == null || L == 0 ? (double?)null : 1 / (2 * System.Math.PI * System.Math.Sqrt(L * C.Value));
        /// <summary>共振の鋭さ（共振のときの V_L ÷ V）。</summary>
        public double? Quality => C == null || L == 0 ? (double?)null : System.Math.Sqrt(L / C.Value) / R;
        /// <summary>電流が最大の 1/√2 以上になる周波数の幅。</summary>
        public double? Bandwidth => Quality == null ? null : Resonance / Quality;

        public SeriesImpedance At(double hertz) => new SeriesImpedance(Volts, hertz, R, L, C);

        /// <summary>電源の電圧の瞬時値（時刻 0 で 0、上りはじめ）。</summary>
        public double VoltageAt(double t) => System.Math.Sqrt(2) * Volts * System.Math.Sin(Omega * t);
        public double CurrentAt(double t) => System.Math.Sqrt(2) * Current * System.Math.Sin(Omega * t - Phase);
    }
}
