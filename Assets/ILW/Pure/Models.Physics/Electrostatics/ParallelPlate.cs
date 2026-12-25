using System;

namespace ILW.Models.Physics.Electrostatics
{
    /// <summary>平行板コンデンサの 1 つの状態（端の効果は無視、誘電体はすき間を全部満たす、漏れなし）。単位は SI。</summary>
    public sealed class ParallelPlate
    {
        private ParallelPlate(double area, double gap, double permittivity, double charge, double voltage)
        {
            Area = area; Gap = gap; RelativePermittivity = permittivity; Charge = charge; Voltage = voltage;
            Capacitance = CapacitanceOf(area, gap, permittivity);
        }

        public double Area { get; }
        public double Gap { get; }
        public double RelativePermittivity { get; }
        public double Capacitance { get; }
        public double Charge { get; }
        public double Voltage { get; }
        /// <summary>極板の間の電場 E = V/d [V/m]。</summary>
        public double Field => Voltage / Gap;
        /// <summary>静電エネルギー U = QV/2 [J]。</summary>
        public double Energy => Charge * Voltage / 2;

        /// <summary>C = ε0 εr S / d [F]。</summary>
        public static double CapacitanceOf(double area, double gap, double permittivity)
        {
            if (!(area > 0) || double.IsInfinity(area)) throw new ArgumentOutOfRangeException(nameof(area), area, "面積は 0 より大きい有限の値。");
            if (!(gap > 0) || double.IsInfinity(gap)) throw new ArgumentOutOfRangeException(nameof(gap), gap, "間隔は 0 より大きい有限の値。");
            if (!(permittivity >= 1) || double.IsInfinity(permittivity)) throw new ArgumentOutOfRangeException(nameof(permittivity), permittivity, "比誘電率は 1 以上。");
            return PhysicalConstants.VacuumPermittivity * permittivity * area / gap;
        }

        /// <summary>電源につないだ状態（電圧が決まり、電気量は Q = CV）。</summary>
        public static ParallelPlate AtVoltage(double area, double gap, double permittivity, double voltage) =>
            new ParallelPlate(area, gap, permittivity, CapacitanceOf(area, gap, permittivity) * voltage, voltage);

        /// <summary>電源から切り離した状態（電気量が決まり、電圧は V = Q/C）。</summary>
        public static ParallelPlate WithCharge(double area, double gap, double permittivity, double charge) =>
            new ParallelPlate(area, gap, permittivity, charge, charge / CapacitanceOf(area, gap, permittivity));

        public static double Parallel(double c1, double c2) => c1 + c2;
        public static double Series(double c1, double c2) => c1 * c2 / (c1 + c2);
    }
}
