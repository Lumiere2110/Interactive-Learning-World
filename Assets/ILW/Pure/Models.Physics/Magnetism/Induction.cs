using System;

namespace ILW.Models.Physics.Magnetism
{
    /// <summary>電磁誘導（一様な磁場、変化は一定の割合）。単位は SI。</summary>
    public static class Induction
    {
        /// <summary>コイル 1 巻きを貫く磁束 BS cosθ [Wb]。</summary>
        public static double Flux(double b, double area, double degrees) => degrees == 90 ? 0 : b * area * System.Math.Cos(degrees * System.Math.PI / 180);

        /// <summary>誘導起電力 e = −N ΔΦ/Δt [V]（磁束の正の向きに右ねじを合わせた向きが正）。</summary>
        public static double Emf(int turns, double fluxBefore, double fluxAfter, double seconds)
        {
            if (!(seconds > 0) || double.IsInfinity(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "時間は 0 より大きい有限の値。");
            return -turns * (fluxAfter - fluxBefore) / seconds;
        }

        /// <summary>自己誘導の起電力 e = −L ΔI/Δt [V]。</summary>
        public static double SelfEmf(double inductance, double currentChange, double seconds)
        {
            if (!(seconds > 0) || double.IsInfinity(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "時間は 0 より大きい有限の値。");
            return -inductance * currentChange / seconds;
        }

        /// <summary>コイルにたまるエネルギー LI²/2 [J]。</summary>
        public static double Energy(double inductance, double current) => inductance * current * current / 2;
    }

    /// <summary>磁場の中のレールの上を、一定の速さで動かす導体棒（レールと棒の摩擦・棒の抵抗・回路の自己誘導は無視）。</summary>
    public sealed class SlidingRod
    {
        public SlidingRod(double length, double speed, double b, double resistance)
        {
            if (!(resistance > 0) || double.IsInfinity(resistance)) throw new ArgumentOutOfRangeException(nameof(resistance), resistance, "抵抗は 0 より大きい有限の値。");
            Length = length; Speed = speed; B = b; Resistance = resistance;
        }

        public double Length { get; }
        public double Speed { get; }
        public double B { get; }
        public double Resistance { get; }
        /// <summary>誘導起電力の大きさ vBl [V]。</summary>
        public double Emf => Speed * B * Length;
        public double Current => Emf / Resistance;
        /// <summary>棒が磁場から受ける力の大きさ IlB [N]（動きを妨げる向き）。同じ大きさの外力が要る。</summary>
        public double Force => Current * Length * B;
        /// <summary>外力の仕事率 Fv [W]。</summary>
        public double MechanicalPower => Force * Speed;
        /// <summary>抵抗で使う電力 I²R [W]。</summary>
        public double ElectricPower => Current * Current * Resistance;
    }

    /// <summary>電磁波と変位電流。</summary>
    public static class Waves
    {
        /// <summary>比誘電率 er（比透磁率は 1）の媒質の中の光の速さ 1/√(ε0 εr μ0) [m/s]。</summary>
        public static double Speed(double er)
        {
            if (!(er >= 1) || double.IsInfinity(er)) throw new ArgumentOutOfRangeException(nameof(er), er, "比誘電率は 1 以上。");
            return 1 / System.Math.Sqrt(PhysicalConstants.VacuumPermittivity * er * PhysicalConstants.VacuumPermeability);
        }

        /// <summary>進む平面波の磁束密度の振れ幅 B0 = E0/v [T]。</summary>
        public static double MagneticAmplitude(double e0, double speed) => e0 / speed;

        /// <summary>平均の強さ（1 m² を 1 秒に通るエネルギー） ε v E0²/2 [W/m²]。</summary>
        public static double Intensity(double e0, double er) => PhysicalConstants.VacuumPermittivity * er * Speed(er) * e0 * e0 / 2;

        /// <summary>充電中の円い極板（面積 S）の間の電場の増え方 dE/dt = I/(ε0 S) [V/(m·s)]。</summary>
        public static double FieldRate(double current, double area) => current / (PhysicalConstants.VacuumPermittivity * area);

        /// <summary>半径 r の円を貫く変位電流 ε0 dΦ/dt [A]（極板の半径 plate の外では全体）。</summary>
        public static double DisplacementCurrent(double current, double plate, double r)
        {
            if (!(plate > 0)) throw new ArgumentOutOfRangeException(nameof(plate));
            var inside = System.Math.Min(r, plate);
            return PhysicalConstants.VacuumPermittivity * FieldRate(current, System.Math.PI * plate * plate) * System.Math.PI * inside * inside;
        }

        /// <summary>極板の間の、軸から r の磁束密度 μ0 Id / 2πr [T]。</summary>
        public static double FieldBetweenPlates(double current, double plate, double r) =>
            Magnetostatics.WireMagnitude(DisplacementCurrent(current, plate, r), r);
    }
}
