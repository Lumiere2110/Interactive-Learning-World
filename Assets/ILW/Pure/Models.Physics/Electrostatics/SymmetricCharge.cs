using System;

namespace ILW.Models.Physics.Electrostatics
{
    /// <summary>対称な電荷の分布。</summary>
    public enum ChargeShape { Shell, Ball, Line, Plane }

    /// <summary>
    /// 対称な分布の電場をガウスの法則で求める（真空・静止。直線と平面は端の無い理想）。
    /// amount は、球殻・球では全体の電気量 [C]、直線では 1 m あたり [C/m]、平面では 1 m² あたり [C/m²]。
    /// 閉じた面（ガウス面）は、球では半径 r の球面、直線では半径 r・長さ length の円柱、平面では平面をはさむ底面積 area の円柱（底面までの距離 r）。
    /// </summary>
    public static class SymmetricCharge
    {
        private static void Check(double amount, double radius, double r)
        {
            if (double.IsNaN(amount) || double.IsInfinity(amount)) throw new ArgumentOutOfRangeException(nameof(amount), amount, "電気量は有限の値にする。");
            if (!(radius > 0) || double.IsInfinity(radius)) throw new ArgumentOutOfRangeException(nameof(radius), radius, "半径は 0 より大きい有限の値。");
            if (!(r > 0) || double.IsInfinity(r)) throw new ArgumentOutOfRangeException(nameof(r), r, "距離は 0 より大きい有限の値。");
        }

        /// <summary>閉じた面の中の電気量 [C]。球殻の上（r = R）は決まらないので例外。</summary>
        public static double Enclosed(ChargeShape shape, double amount, double radius, double r, double length, double area)
        {
            Check(amount, radius, r);
            switch (shape)
            {
                case ChargeShape.Shell:
                    if (r == radius) throw new ArgumentException("球殻の上では電場が不連続で、値が決まらない。", nameof(r));
                    return r < radius ? 0 : amount;
                case ChargeShape.Ball: return r >= radius ? amount : amount * (r / radius) * (r / radius) * (r / radius);
                case ChargeShape.Line: return amount * length;
                case ChargeShape.Plane: return amount * area;
                default: throw new ArgumentOutOfRangeException(nameof(shape));
            }
        }

        /// <summary>電場が貫く面の面積 [m²]（球面全体・円柱の側面・2 つの底面）。</summary>
        public static double CrossedArea(ChargeShape shape, double r, double length, double area)
        {
            switch (shape)
            {
                case ChargeShape.Shell:
                case ChargeShape.Ball: return 4 * System.Math.PI * r * r;
                case ChargeShape.Line: return 2 * System.Math.PI * r * length;
                case ChargeShape.Plane: return 2 * area;
                default: throw new ArgumentOutOfRangeException(nameof(shape));
            }
        }

        /// <summary>閉じた面を貫く電束 Φ = Qin/ε0 [N·m²/C]。</summary>
        public static double Flux(double enclosed) => enclosed / PhysicalConstants.VacuumPermittivity;

        /// <summary>距離 r の電場 [N/C]（外向きが正）。電束 ÷ 面積（面の長さ・面積にはよらない）。</summary>
        public static double Field(ChargeShape shape, double amount, double radius, double r) =>
            Flux(Enclosed(shape, amount, radius, r, 1, 1)) / CrossedArea(shape, r, 1, 1);
    }
}
