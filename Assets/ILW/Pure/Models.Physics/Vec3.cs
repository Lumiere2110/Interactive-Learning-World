using System;

namespace ILW.Models.Physics
{
    /// <summary>3 次元のベクトル（double）。物理の計算はこれで行い、表示の直前だけ float にする。成分の単位は使う側が決める（位置なら m）。</summary>
    public readonly struct Vec3 : IEquatable<Vec3>
    {
        public readonly double X, Y, Z;

        public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }

        public static readonly Vec3 Zero = new Vec3(0, 0, 0);

        public double SqrLength => X * X + Y * Y + Z * Z;

        /// <summary>長さ。大きい値・小さい値でもあふれないよう、いちばん大きい成分で割ってから計算する。</summary>
        public double Length
        {
            get
            {
                var m = System.Math.Max(System.Math.Abs(X), System.Math.Max(System.Math.Abs(Y), System.Math.Abs(Z)));
                if (m == 0) return 0;
                double x = X / m, y = Y / m, z = Z / m;
                return m * System.Math.Sqrt(x * x + y * y + z * z);
            }
        }

        /// <summary>同じ向きの長さ 1 のベクトル。長さ 0 のベクトルには向きが無いので例外。</summary>
        public Vec3 Normalized
        {
            get
            {
                var l = Length;
                if (l == 0) throw new InvalidOperationException("長さ 0 のベクトルには向きが無い。");
                return this / l;
            }
        }

        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator -(Vec3 a) => new Vec3(-a.X, -a.Y, -a.Z);
        public static Vec3 operator *(Vec3 a, double k) => new Vec3(a.X * k, a.Y * k, a.Z * k);
        public static Vec3 operator *(double k, Vec3 a) => a * k;
        public static Vec3 operator /(Vec3 a, double k) => new Vec3(a.X / k, a.Y / k, a.Z / k);

        public static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        public static Vec3 Cross(Vec3 a, Vec3 b) => new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        public static double Distance(Vec3 a, Vec3 b) => (a - b).Length;

        public bool IsFinite => !double.IsNaN(X) && !double.IsInfinity(X) && !double.IsNaN(Y) && !double.IsInfinity(Y) && !double.IsNaN(Z) && !double.IsInfinity(Z);

        public bool Equals(Vec3 o) => X.Equals(o.X) && Y.Equals(o.Y) && Z.Equals(o.Z);
        public override bool Equals(object obj) => obj is Vec3 o && Equals(o);
        public override int GetHashCode() => (X.GetHashCode() * 397 ^ Y.GetHashCode()) * 397 ^ Z.GetHashCode();
        public override string ToString() => "(" + X.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ", " + Y.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ", " + Z.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ")";
    }
}
