using System;
using System.Collections.Generic;

namespace ILW.Models.Physics.Electrostatics
{
    /// <summary>点電荷（位置 [m]・電気量 [C]）。</summary>
    public readonly struct PointCharge
    {
        public readonly Vec3 Position;
        public readonly double Charge;

        public PointCharge(Vec3 position, double charge)
        {
            if (!position.IsFinite) throw new ArgumentException("位置が有限の値でない：" + position, nameof(position));
            if (double.IsNaN(charge) || double.IsInfinity(charge)) throw new ArgumentException("電気量が有限の値でない。", nameof(charge));
            Position = position;
            Charge = charge;
        }

        public override string ToString() => Charge.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " C @ " + Position;
    }

    /// <summary>
    /// 真空中の静止した点電荷のクーロン力と電場（理想モデル）。単位は SI（m・C・N・N/C）。
    /// 点電荷の位置そのもの（距離 0）では力・電場は定義されない：力は例外、電場は <see cref="TryField"/> が false を返す。
    /// 表示用の丸めはしない。
    /// </summary>
    public static class Electrostatics
    {
        /// <summary>
        /// これより近い 2 点は「同じ位置」とみなす [m]。距離 0 の割り算を避けるためだけの値で、
        /// 置き場所の制限（2 cm など）は教材の側で決める。
        /// </summary>
        public const double CoincidentDistance = 1e-12;

        /// <summary>クーロン力の大きさ F = k |q1 q2| / r² [N]。r は 0 より大きいこと。</summary>
        public static double ForceMagnitude(double q1, double q2, double r)
        {
            if (double.IsNaN(q1) || double.IsInfinity(q1)) throw new ArgumentOutOfRangeException(nameof(q1), q1, "電気量は有限の値にする。");
            if (double.IsNaN(q2) || double.IsInfinity(q2)) throw new ArgumentOutOfRangeException(nameof(q2), q2, "電気量は有限の値にする。");
            if (!(r > CoincidentDistance) || double.IsInfinity(r)) throw new ArgumentOutOfRangeException(nameof(r), r, "距離は 0 より大きい有限の値にする（点電荷どうしが重なると力は定義されない）。");
            return PhysicalConstants.Coulomb * System.Math.Abs(q1 * q2) / (r * r);
        }

        /// <summary>
        /// 電荷 by が電荷 on に及ぼす力 [N]（ベクトル）。同符号なら反発（by から on へ向かう向き）、異符号なら引力。
        /// 2 つが同じ位置なら例外。
        /// </summary>
        public static Vec3 Force(PointCharge on, PointCharge by)
        {
            var d = on.Position - by.Position;
            var r = d.Length;
            if (!(r > CoincidentDistance)) throw new ArgumentException("2 つの電荷が同じ位置にあるので、力は定義されない：" + on + " / " + by);
            // F = k q_on q_by / r² × (d / r)
            return d * (PhysicalConstants.Coulomb * on.Charge * by.Charge / (r * r * r));
        }

        /// <summary>電荷 index がほかの全部の電荷から受ける合力 [N]（重ね合わせ）。同じ位置の電荷があれば例外。</summary>
        public static Vec3 NetForce(IReadOnlyList<PointCharge> charges, int index)
        {
            if (charges == null) throw new ArgumentNullException(nameof(charges));
            if (index < 0 || index >= charges.Count) throw new ArgumentOutOfRangeException(nameof(index));
            var sum = Vec3.Zero;
            for (var i = 0; i < charges.Count; i++)
                if (i != index) sum += Force(charges[index], charges[i]);
            return sum;
        }

        /// <summary>
        /// 点 point の電場 E [N/C]（各電荷の電場の和）。point がどれかの電荷と同じ位置なら false（そこでは定義されない）。
        /// 電荷の無い配置では E = 0。
        /// </summary>
        public static bool TryField(IReadOnlyList<PointCharge> charges, Vec3 point, out Vec3 field)
        {
            if (charges == null) throw new ArgumentNullException(nameof(charges));
            if (!point.IsFinite) throw new ArgumentException("点が有限の値でない：" + point, nameof(point));
            var sum = Vec3.Zero;
            for (var i = 0; i < charges.Count; i++)
            {
                var d = point - charges[i].Position;
                var r = d.Length;
                if (!(r > CoincidentDistance)) { field = Vec3.Zero; return false; }
                sum += d * (PhysicalConstants.Coulomb * charges[i].Charge / (r * r * r));
            }
            field = sum;
            return true;
        }

        /// <summary>1 つの電荷 source が点 point につくる電場 [N/C]。同じ位置なら false。</summary>
        public static bool TryFieldOf(PointCharge source, Vec3 point, out Vec3 field) => TryField(new[] { source }, point, out field);

        /// <summary>
        /// 点 point の電位 V [V]（無限遠を 0 とする）。同じ位置なら false。2 階の教材と、電気力線の確かめに使う。
        /// </summary>
        public static bool TryPotential(IReadOnlyList<PointCharge> charges, Vec3 point, out double potential)
        {
            if (charges == null) throw new ArgumentNullException(nameof(charges));
            if (!point.IsFinite) throw new ArgumentException("点が有限の値でない：" + point, nameof(point));
            var sum = 0.0;
            foreach (var c in charges)
            {
                var r = Vec3.Distance(point, c.Position);
                if (!(r > CoincidentDistance)) { potential = 0; return false; }
                sum += PhysicalConstants.Coulomb * c.Charge / r;
            }
            potential = sum;
            return true;
        }
    }
}
