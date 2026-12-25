using System;
using System.Collections.Generic;

namespace ILW.Models.Physics.Magnetism
{
    /// <summary>盤に垂直（+z が手前上向き）な、まっすぐで長い電流。</summary>
    public readonly struct LongWire
    {
        public LongWire(double x, double y, double current) { X = x; Y = y; Current = current; }
        public double X { get; }
        public double Y { get; }
        /// <summary>電流 [A]（+z の向きが正）。</summary>
        public double Current { get; }
    }

    /// <summary>定常電流がつくる磁場（真空・導線の太さは無視）。磁束密度 B の単位は T。</summary>
    public static class Magnetostatics
    {
        private const double Mu0 = PhysicalConstants.VacuumPermeability;

        /// <summary>長い直線電流から距離 r の磁束密度の大きさ μ0 |I| / 2πr。</summary>
        public static double WireMagnitude(double current, double r)
        {
            if (!(r > 0) || double.IsInfinity(r)) throw new ArgumentOutOfRangeException(nameof(r), r, "導線からの距離は 0 より大きい有限の値。");
            return Mu0 * System.Math.Abs(current) / (2 * System.Math.PI * r);
        }

        /// <summary>盤の点 (x, y) の磁束密度（右ねじの向き：+z の電流のまわりは反時計回り）。導線の上なら false。</summary>
        public static bool TryWires(IReadOnlyList<LongWire> wires, double x, double y, out Vec3 b)
        {
            b = Vec3.Zero;
            foreach (var w in wires)
            {
                double dx = x - w.X, dy = y - w.Y, r2 = dx * dx + dy * dy;
                if (!(r2 > 1e-24)) { b = Vec3.Zero; return false; }
                var k = Mu0 * w.Current / (2 * System.Math.PI * r2);
                b += new Vec3(-dy * k, dx * k, 0);
            }
            return true;
        }

        /// <summary>円形電流（半径 a、巻数 n）の中心軸の上、中心から z の磁束密度（軸の向き、電流が正なら +）。</summary>
        public static double LoopOnAxis(double current, double a, int turns, double z)
        {
            if (!(a > 0) || double.IsInfinity(a)) throw new ArgumentOutOfRangeException(nameof(a), a, "半径は 0 より大きい有限の値。");
            return Mu0 * turns * current * a * a / (2 * System.Math.Pow(a * a + z * z, 1.5));
        }

        /// <summary>
        /// 円形電流（中心が原点、軸が x、半径 a）が点 p につくる磁束密度。ビオ＝サバールの法則で、円を segments 個の短い電流に分けて足す（近似）。
        /// </summary>
        public static Vec3 LoopAt(double current, double a, int turns, Vec3 p, int segments = 72)
        {
            var sum = Vec3.Zero;
            var dt = 2 * System.Math.PI / segments;
            for (var i = 0; i < segments; i++)
            {
                double t = (i + 0.5) * dt, c = System.Math.Cos(t), s = System.Math.Sin(t);
                var at = new Vec3(0, a * c, a * s);
                var dl = new Vec3(0, -a * s * dt, a * c * dt);
                var r = p - at;
                var d = r.Length;
                if (!(d > 1e-9)) throw new ArgumentException("点が導線の上にある。", nameof(p));
                sum += Vec3.Cross(dl, r) / (d * d * d);
            }
            return sum * (Mu0 * turns * current / (4 * System.Math.PI));
        }

        /// <summary>とても長いソレノイドの内側の磁束密度 μ0 n I（n は 1 m あたりの巻数）。</summary>
        public static double Solenoid(double current, double turnsPerMeter) => Mu0 * turnsPerMeter * current;

        /// <summary>平行な 2 本の長い電流の、1 m あたりの力 μ0 I1 I2 / 2πd [N/m]。正なら引き合う（同じ向きの電流）。</summary>
        public static double ParallelForce(double i1, double i2, double d)
        {
            if (!(d > 0) || double.IsInfinity(d)) throw new ArgumentOutOfRangeException(nameof(d), d, "間隔は 0 より大きい有限の値。");
            return Mu0 * i1 * i2 / (2 * System.Math.PI * d);
        }

        /// <summary>電流が流れるまっすぐな導線が一様な磁場から受ける力 I L×B [N]。</summary>
        public static Vec3 WireForce(double current, Vec3 length, Vec3 b) => Vec3.Cross(length, b) * current;
    }

    /// <summary>一様な電場・磁場の中の荷電粒子（光の速さよりずっと遅いとき）。</summary>
    public static class ChargedParticle
    {
        /// <summary>ローレンツ力 q(E + v×B) [N]。</summary>
        public static Vec3 Force(double q, Vec3 v, Vec3 e, Vec3 b) => (e + Vec3.Cross(v, b)) * q;

        /// <summary>磁場に垂直な速さ v の円運動の半径 mv/|q|B [m]。</summary>
        public static double Radius(double m, double q, double v, double b) => m * v / System.Math.Abs(q * b);

        /// <summary>円運動の周期 2πm/|q|B [s]（速さによらない）。</summary>
        public static double Period(double m, double q, double b) => 2 * System.Math.PI * m / System.Math.Abs(q * b);

        /// <summary>
        /// 軌道を数値計算でたどる（ボリス法：磁場だけのとき速さが変わらない）。はじめの位置は原点。steps + 1 個の点を返す。
        /// </summary>
        public static IReadOnlyList<Vec3> Trace(double q, double m, Vec3 v, Vec3 e, Vec3 b, double duration, int steps, out Vec3 finalVelocity)
        {
            if (!(duration > 0) || steps < 1) throw new ArgumentOutOfRangeException(nameof(duration));
            var dt = duration / steps;
            var h = q * dt / (2 * m);
            var t = b * h;
            var s = t * (2 / (1 + t.SqrLength));
            var p = Vec3.Zero;
            var list = new List<Vec3>(steps + 1) { p };
            // 位置と速度を半分ずつずらさず、位置は前後の速度の平均で進める
            for (var i = 0; i < steps; i++)
            {
                var minus = v + e * h;
                var prime = minus + Vec3.Cross(minus, t);
                var next = minus + Vec3.Cross(prime, s) + e * h;
                p += (v + next) * (dt / 2);
                v = next;
                list.Add(p);
            }
            finalVelocity = v;
            return list;
        }
    }
}
