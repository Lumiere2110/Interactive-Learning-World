using System;
using ILW.Models.Physics;
using ILW.Models.Physics.Electrostatics;
using ES = ILW.Models.Physics.Electrostatics.Electrostatics;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>
    /// 実験 2 の設定：盤の中心に源の電荷 Q、点 P（盤の座標 cm）に試験電荷 q。
    /// Q は −10〜+10 nC、q は −5〜+5 nC、P は x −30〜30・y −20〜20 cm（盤の中、中心には置けない）。
    /// </summary>
    public readonly struct FieldSetting : IEquatable<FieldSetting>
    {
        public const int MinSource = -10, MaxSource = 10, MinTest = -5, MaxTest = 5;
        public const int MinX = -30, MaxX = 30, MinY = -20, MaxY = 20;

        public FieldSetting(int sourceNanoCoulomb, int testNanoCoulomb, int xCm, int yCm)
        {
            Source = sourceNanoCoulomb; Test = testNanoCoulomb; X = xCm; Y = yCm;
        }

        public int Source { get; }
        public int Test { get; }
        public int X { get; }
        public int Y { get; }

        public bool IsValid => Source >= MinSource && Source <= MaxSource && Test >= MinTest && Test <= MaxTest
                               && X >= MinX && X <= MaxX && Y >= MinY && Y <= MaxY && (X != 0 || Y != 0);

        /// <summary>Q から P までの距離（cm、整数とは限らない）。</summary>
        public double DistanceCm => System.Math.Sqrt(X * (double)X + Y * (double)Y);

        public FieldResult Compute() => new FieldResult(this);

        public bool Equals(FieldSetting o) => Source == o.Source && Test == o.Test && X == o.X && Y == o.Y;
        public override bool Equals(object obj) => obj is FieldSetting o && Equals(o);
        public override int GetHashCode() => ((Source * 31 + Test) * 101 + X) * 101 + Y;
        public override string ToString() => "Q=" + Source + "nC q=" + Test + "nC P=(" + X + "," + Y + ")cm";
    }

    /// <summary>実験 2 の計算結果：点 P の電場 E（Q だけが作る）と、試験電荷が受ける力 F = qE（Model Engine の値）。</summary>
    public sealed class FieldResult
    {
        public FieldResult(FieldSetting s)
        {
            if (!s.IsValid) throw new ArgumentOutOfRangeException(nameof(s), s, "範囲外の設定。");
            Setting = s;
            SourceCharge = new PointCharge(Vec3.Zero, s.Source * PhysicalConstants.NanoCoulomb);
            Point = new Vec3(s.X * PhysicalConstants.Centimeter, s.Y * PhysicalConstants.Centimeter, 0);
            if (!ES.TryFieldOf(SourceCharge, Point, out var e)) throw new InvalidOperationException("P が Q と同じ点。");
            Field = e;
            TestCharge = s.Test * PhysicalConstants.NanoCoulomb;
            // 試験電荷が受ける力は、クーロンの法則で直接計算する（E から逆算しない。F/q = E を確かめるため）
            Force = s.Test == 0 ? Vec3.Zero : ES.Force(new PointCharge(Point, TestCharge), SourceCharge);
        }

        public FieldSetting Setting { get; }
        public PointCharge SourceCharge { get; }
        /// <summary>点 P（m）。</summary>
        public Vec3 Point { get; }
        /// <summary>P の電場（N/C）。試験電荷に関係なく決まる。</summary>
        public Vec3 Field { get; }
        /// <summary>試験電荷 q（C）。</summary>
        public double TestCharge { get; }
        /// <summary>試験電荷が受ける力（N、クーロンの法則で直接）。</summary>
        public Vec3 Force { get; }
        public double Distance => Point.Length;

        /// <summary>F/q（N/C）。q が 0 なら求められない（null）。</summary>
        public Vec3? ForcePerCharge => Setting.Test == 0 ? (Vec3?)null : Force / TestCharge;

        /// <summary>E の向きが Q から外へ（Q が正）か、Q へ向かう（Q が負）か。Q が 0 なら電場は 0。</summary>
        public bool FieldOutward => Vec3.Dot(Field, Point) > 0;
        /// <summary>F が E と同じ向き（q が正）か。q か Q が 0 なら false。</summary>
        public bool ForceAlongField => Vec3.Dot(Force, Field) > 0;
    }
}
