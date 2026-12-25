using System;

namespace ILW.Models.Eng.Electronics
{
    /// <summary>トランジスタの動作する領域。Linear は MOSFET の線形（オーミック）領域。</summary>
    public enum Region { Cutoff, Active, Saturation, Linear }

    /// <summary>NPN トランジスタの固定バイアス（VCC から RB でベース電流、RC でコレクタ電流）。VBE = 0.7 V、VCEsat = 0.2 V の近似。</summary>
    public sealed class BipolarBias
    {
        public const double Vbe = 0.7, VceSat = 0.2;

        public BipolarBias(double vcc, double rb, double rc, double beta, bool connected = true)
        {
            Vcc = vcc; Rb = rb; Rc = rc; Beta = beta;
            Ib = connected ? System.Math.Max(0, (vcc - Vbe) / rb) : 0;
            IcSat = (vcc - VceSat) / rc;
            Region = Ib <= 0 ? Region.Cutoff : beta * Ib < IcSat ? Region.Active : Region.Saturation;
            Ic = Region == Region.Saturation ? IcSat : beta * Ib;
            Vce = vcc - Ic * rc;
        }

        public double Vcc { get; }
        public double Rb { get; }
        public double Rc { get; }
        public double Beta { get; }
        public double Ib { get; }
        public double Ic { get; }
        /// <summary>これより大きなコレクタ電流は流せない。</summary>
        public double IcSat { get; }
        public double Vce { get; }
        public Region Region { get; }
        /// <summary>相互コンダクタンス gm = IC ÷ VT（能動領域だけ。ほかは 0）。</summary>
        public double Gm => Region == Region.Active ? Ic / Diode.Vt : 0;
        /// <summary>エミッタ接地の小信号の電圧利得 −gm RC。</summary>
        public double Gain => -Gm * Rc;
        /// <summary>ベースから見た小信号の入力抵抗 β ÷ gm。</summary>
        public double InputResistance => Beta / Gm;
        /// <summary>入力 vin（小信号）のときの出力電圧。VCEsat と VCC の間に限る。</summary>
        public double Output(double vin) => System.Math.Min(Vcc, System.Math.Max(VceSat, Vce + Gain * vin));
        /// <summary>出力が切れない、入力の最大値（V）。</summary>
        public double MaxInput => Gain == 0 ? 0 : System.Math.Min(Vcc - Vce, Vce - VceSat) / -Gain;
    }

    /// <summary>N チャネル（エンハンスメント形）MOSFET と抵抗 RD。飽和領域は ID = K (VGS − Vth)^2。チャネル長変調は無視。</summary>
    public sealed class MosfetBias
    {
        public MosfetBias(double vdd, double rd, double vgs, double vth, double k)
        {
            Vdd = vdd; Rd = rd; Overdrive = vgs - vth; K = k;
            if (Overdrive <= 0) { Region = Region.Cutoff; Vds = vdd; return; }
            Id = k * Overdrive * Overdrive;
            Vds = vdd - Id * rd;
            Region = Region.Saturation;
            if (Vds >= Overdrive) return;
            // 線形領域：K (2 Vov VDS − VDS^2) = (VDD − VDS) ÷ RD の小さい方の解
            Region = Region.Linear;
            double b = 1 + 2 * k * rd * Overdrive;
            Vds = 2 * vdd / (b + System.Math.Sqrt(b * b - 4 * k * rd * vdd));
            Id = (vdd - Vds) / rd;
        }

        public double Vdd { get; }
        public double Rd { get; }
        /// <summary>VGS − Vth。</summary>
        public double Overdrive { get; }
        public double K { get; }
        public double Id { get; }
        public double Vds { get; }
        public Region Region { get; }

        /// <summary>ドレイン電圧 vds のときの電流（特性の曲線）。</summary>
        public double Current(double vds) => Overdrive <= 0 ? 0 : vds < Overdrive ? K * (2 * Overdrive * vds - vds * vds) : K * Overdrive * Overdrive;
    }
}
