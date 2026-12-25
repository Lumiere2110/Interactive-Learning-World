using System;

namespace ILW.Models.Eng.Signals
{
    public enum TransientKind { Charge, Discharge, Rise, Decay }

    /// <summary>
    /// 1 次の過渡現象（不変。単位は SI）。Charge＝RC の充電（初めは 0 V）、Discharge＝RC の放電（初めは E）、
    /// Rise＝RL に流し始める（初めは 0 A）、Decay＝RL を電源から切り離して抵抗で閉じる（初めは E/R）。
    /// 電流は充電・流し始めの向きを正とする。電圧は、その電流の向きに下がるときを正とする。
    /// </summary>
    public sealed class FirstOrderTransient
    {
        /// <param name="storage">RC なら C（F）、RL なら L（H）。</param>
        public FirstOrderTransient(TransientKind kind, double e, double r, double storage)
        {
            if (!(e > 0) || !(r > 0) || !(storage > 0) || double.IsInfinity(e + r + storage)) throw new ArgumentOutOfRangeException(nameof(storage), "E・R・C（L）は正の有限の数。");
            Kind = kind; E = e; R = r; Storage = storage;
            Tau = IsCapacitor ? r * storage : storage / r;
        }

        public TransientKind Kind { get; }
        public double E { get; }
        public double R { get; }
        public double Storage { get; }
        /// <summary>時定数（s）。RC または L/R。</summary>
        public double Tau { get; }
        public bool IsCapacitor => Kind == TransientKind.Charge || Kind == TransientKind.Discharge;
        /// <summary>電源がつながっている（充電・流し始め）。</summary>
        public bool Driven => Kind == TransientKind.Charge || Kind == TransientKind.Rise;

        private static double Time(double t) => t >= 0 && !double.IsInfinity(t) ? t : throw new ArgumentOutOfRangeException(nameof(t), t, "時刻は 0 以上。");
        private double Left(double t) => System.Math.Exp(-Time(t) / Tau);
        // 1 − e^(−t/τ)。t が小さいときの桁落ちを避けるため級数を使う
        private double Reached(double t)
        {
            var x = Time(t) / Tau;
            return x < 1e-4 ? x - x * x / 2 + x * x * x / 6 : 1 - System.Math.Exp(-x);
        }

        public double Current(double t)
        {
            switch (Kind)
            {
                case TransientKind.Charge: return E / R * Left(t);
                case TransientKind.Discharge: return -E / R * Left(t);
                case TransientKind.Rise: return E / R * Reached(t);
                default: return E / R * Left(t);
            }
        }

        public double ResistorVoltage(double t) => R * Current(t);

        /// <summary>コンデンサ（コイル）の電圧。</summary>
        public double StorageVoltage(double t)
        {
            switch (Kind)
            {
                case TransientKind.Charge: return E * Reached(t);
                case TransientKind.Discharge: return E * Left(t);
                case TransientKind.Rise: return E * Left(t);
                default: return -E * Left(t);
            }
        }

        /// <summary>急に変わらない量（コンデンサの電圧、コイルの電流）。</summary>
        public double State(double t) => IsCapacitor ? StorageVoltage(t) : Current(t);
        public double StateStart => Driven ? 0 : StateFull;
        public double StateEnd => Driven ? StateFull : 0;
        /// <summary>満ちたときの値（E、または E/R）。</summary>
        public double StateFull => IsCapacitor ? E : E / R;

        /// <summary>たまっているエネルギー（½CV²、½LI²）。</summary>
        public double Stored(double t) { var x = State(t); return 0.5 * Storage * x * x; }
        /// <summary>時刻 0 から t までに電源が出したエネルギー。</summary>
        public double Supplied(double t)
        {
            if (Kind == TransientKind.Charge) return Storage * E * E * Reached(t);
            return Kind == TransientKind.Rise ? E * E / R * (Time(t) - Tau * Reached(t)) : 0;
        }
        /// <summary>時刻 0 から t までに抵抗で熱になったエネルギー（電流の 2 乗の積分から求める。収支の式は使わない）。</summary>
        public double Heat(double t)
        {
            var twice = Reached(2 * t);
            if (Kind != TransientKind.Rise) return E * E / R * Tau / 2 * twice;
            return E * E / R * (Time(t) - 2 * Tau * Reached(t) + Tau / 2 * twice);
        }
    }
}
