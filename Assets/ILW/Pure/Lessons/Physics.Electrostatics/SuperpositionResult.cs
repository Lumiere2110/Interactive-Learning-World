using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Models.Physics;
using ILW.Models.Physics.Electrostatics;
using ES = ILW.Models.Physics.Electrostatics.Electrostatics;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>盤の上の 1 つの電荷（電気量 nC、位置 cm）。電気量 0 は「置いていない」。</summary>
    public readonly struct BoardCharge : IEquatable<BoardCharge>
    {
        public BoardCharge(int nanoCoulomb, int xCm, int yCm) { Q = nanoCoulomb; X = xCm; Y = yCm; }
        public int Q { get; }
        public int X { get; }
        public int Y { get; }
        public bool Placed => Q != 0;
        public Vec3 Position => new Vec3(X * PhysicalConstants.Centimeter, Y * PhysicalConstants.Centimeter, 0);
        public PointCharge ToPointCharge() => new PointCharge(Position, Q * PhysicalConstants.NanoCoulomb);
        public bool Equals(BoardCharge o) => Q == o.Q && X == o.X && Y == o.Y;
        public override bool Equals(object obj) => obj is BoardCharge o && Equals(o);
        public override int GetHashCode() => (Q * 101 + X) * 101 + Y;
        public override string ToString() => Q + "nC(" + X + "," + Y + ")";
    }

    /// <summary>
    /// 実験 3 の設定：電荷 A・B・C（電気量 0 は置いていない）と、電場を調べる点 P（盤の座標 cm）。
    /// 電荷は −10〜+10 nC、位置は x −25〜25・y −15〜15 cm。P は x −30〜30・y −20〜20 cm。
    /// 置いた電荷どうしは 2 cm 以上離し、P も置いた電荷と同じ点にはできない。電荷は 1 つ以上置く。
    /// </summary>
    public sealed class SuperpositionSetting : IEquatable<SuperpositionSetting>
    {
        public const int MinCharge = -10, MaxCharge = 10;
        public const int ChargeMinX = -25, ChargeMaxX = 25, ChargeMinY = -15, ChargeMaxY = 15;
        public const int PointMinX = -30, PointMaxX = 30, PointMinY = -20, PointMaxY = 20;
        /// <summary>置いた電荷どうしの最小距離（cm）。これ未満は拒否する。</summary>
        public const int MinChargeDistance = 2;
        public static readonly string[] Names = { "A", "B", "C" };

        public SuperpositionSetting(BoardCharge a, BoardCharge b, BoardCharge c, int px, int py)
        {
            Charges = Array.AsReadOnly(new[] { a, b, c });
            PX = px; PY = py;
        }

        /// <summary>A・B・C の 3 つ（置いていないものも含む）。</summary>
        public IReadOnlyList<BoardCharge> Charges { get; }
        public int PX { get; }
        public int PY { get; }

        public SuperpositionSetting WithCharge(int index, BoardCharge c)
        {
            var list = Charges.ToArray();
            list[index] = c;
            return new SuperpositionSetting(list[0], list[1], list[2], PX, PY);
        }

        public SuperpositionSetting WithPoint(int px, int py) => new SuperpositionSetting(Charges[0], Charges[1], Charges[2], px, py);

        /// <summary>正しくない理由（正しければ null）。</summary>
        public string Problem
        {
            get
            {
                for (var i = 0; i < 3; i++)
                {
                    var c = Charges[i];
                    if (c.Q < MinCharge || c.Q > MaxCharge) return "電荷 " + Names[i] + " の電気量は " + MinCharge + "〜+" + MaxCharge + " nC（" + c.Q + " nC は範囲外）。";
                    if (c.X < ChargeMinX || c.X > ChargeMaxX || c.Y < ChargeMinY || c.Y > ChargeMaxY)
                        return "電荷 " + Names[i] + " は x " + ChargeMinX + "〜" + ChargeMaxX + "・y " + ChargeMinY + "〜" + ChargeMaxY + " cm に置く（電気力線を盤の中で見るため）。";
                }
                if (PX < PointMinX || PX > PointMaxX || PY < PointMinY || PY > PointMaxY) return "点 P は盤の中（x " + PointMinX + "〜" + PointMaxX + "・y " + PointMinY + "〜" + PointMaxY + " cm）に置く。";
                if (!Charges.Any(c => c.Placed)) return "電荷を 1 つ以上置く（すべて 0 nC では電場が無い）。";
                for (var i = 0; i < 3; i++)
                    for (var j = i + 1; j < 3; j++)
                    {
                        if (!Charges[i].Placed || !Charges[j].Placed) continue;
                        var dx = Charges[i].X - Charges[j].X;
                        var dy = Charges[i].Y - Charges[j].Y;
                        var distSq = dx * dx + dy * dy;
                        if (distSq == 0)
                            return "電荷 " + Names[i] + " と " + Names[j] + " が同じ点にある（点電荷は重ねて置けない）。";
                        if (distSq < MinChargeDistance * MinChargeDistance)
                            return "電荷 " + Names[i] + " と " + Names[j] + " が近すぎる（電荷どうしは " + MinChargeDistance + " cm 以上離して置く）。";
                    }
                for (var i = 0; i < 3; i++)
                    if (Charges[i].Placed && Charges[i].X == PX && Charges[i].Y == PY)
                        return "点 P が電荷 " + Names[i] + " と同じ点にある（点電荷の位置では電場が決まらない）。";
                return null;
            }
        }

        public bool IsValid => Problem == null;
        public SuperpositionResult Compute() => new SuperpositionResult(this);

        public bool Equals(SuperpositionSetting o) => o != null && PX == o.PX && PY == o.PY && Charges.SequenceEqual(o.Charges);
        public override bool Equals(object obj) => Equals(obj as SuperpositionSetting);
        public override int GetHashCode() => Charges.Aggregate(PX * 101 + PY, (h, c) => h * 31 + c.GetHashCode());
        public override string ToString() => string.Join(" ", Charges) + " P(" + PX + "," + PY + ")";
    }

    /// <summary>1 つの電荷が P につくる電場（重ね合わせの 1 項）。</summary>
    public readonly struct FieldContribution
    {
        public FieldContribution(int index, BoardCharge charge, Vec3 field) { Index = index; Charge = charge; Field = field; }
        public int Index { get; }
        public BoardCharge Charge { get; }
        public Vec3 Field { get; }
        public string Name => SuperpositionSetting.Names[Index];
    }

    /// <summary>実験 3 の計算結果：各電荷が P につくる電場、その和（合成電場）、電気力線。</summary>
    public sealed class SuperpositionResult
    {
        public SuperpositionResult(SuperpositionSetting s)
        {
            if (s == null) throw new ArgumentNullException(nameof(s));
            var problem = s.Problem;
            if (problem != null) throw new ArgumentOutOfRangeException(nameof(s), s, problem);
            Setting = s;
            Point = new Vec3(s.PX * PhysicalConstants.Centimeter, s.PY * PhysicalConstants.Centimeter, 0);
            var list = new List<FieldContribution>();
            for (var i = 0; i < 3; i++)
            {
                var c = s.Charges[i];
                if (!c.Placed) continue;
                if (!ES.TryFieldOf(c.ToPointCharge(), Point, out var e)) throw new InvalidOperationException("P が電荷と同じ点。");
                list.Add(new FieldContribution(i, c, e));
            }
            Contributions = list.AsReadOnly();
            // 合成電場は Model Engine の重ね合わせ（各項の和とは別に計算し、テストで一致を確かめる）
            if (!ES.TryField(PlacedCharges, Point, out var net)) throw new InvalidOperationException("P が電荷と同じ点。");
            NetField = net;
        }

        public SuperpositionSetting Setting { get; }
        public Vec3 Point { get; }
        public IReadOnlyList<FieldContribution> Contributions { get; }
        /// <summary>P の合成電場（N/C）。</summary>
        public Vec3 NetField { get; }
        /// <summary>各項の大きさの和（打ち消し合いを判定する基準）。</summary>
        public double SumOfMagnitudes => Contributions.Sum(c => c.Field.Length);
        public Compass? NetDirection => CompassDirection.Of(NetField, SumOfMagnitudes);

        public IReadOnlyList<PointCharge> PlacedCharges => Setting.Charges.Where(c => c.Placed).Select(c => c.ToPointCharge()).ToList();

        /// <summary>電気力線を引く設定（盤の範囲。0.5 nC あたり 1 本）。</summary>
        public static FieldLineSettings LineSettings() => new FieldLineSettings
        {
            ChargePerLine = 0.5e-9,
            MinX = -0.30, MaxX = 0.30, MinY = -0.20, MaxY = 0.20,
        };

        private IReadOnlyList<FieldLine> lines;
        /// <summary>電気力線（初めて読んだときに計算する）。</summary>
        public IReadOnlyList<FieldLine> Lines => lines ?? (lines = FieldLines.Trace(PlacedCharges, LineSettings()));
    }

    /// <summary>盤の上の 8 方位と「0（打ち消し合う）」。↑ は盤の奥（+y）。</summary>
    public enum Compass { East, NorthEast, North, NorthWest, West, SouthWest, South, SouthEast, Zero }

    public static class CompassDirection
    {
        /// <summary>方位とみなす角度の幅（±度）。これより外れた向きは問題に出さない。</summary>
        public const double ToleranceDegrees = 15;
        /// <summary>合成の大きさが各項の和のこれ倍以下なら「0（打ち消し合う）」とする。</summary>
        public const double ZeroFraction = 1e-9;

        public static readonly IReadOnlyList<Compass> All = Array.AsReadOnly((Compass[])Enum.GetValues(typeof(Compass)));

        /// <summary>v の向き。どの方位からも ±15° を超えて外れるなら null（問題に出さない）。</summary>
        public static Compass? Of(Vec3 v, double reference)
        {
            if (v.Length <= ZeroFraction * reference) return Compass.Zero;
            var deg = System.Math.Atan2(v.Y, v.X) * 180 / System.Math.PI;
            var k = (int)System.Math.Round(deg / 45);
            if (System.Math.Abs(deg - k * 45) > ToleranceDegrees) return null;
            return (Compass)(((k % 8) + 8) % 8);
        }

        public static string Symbol(Compass c) => c == Compass.Zero ? "0" : new[] { "→", "↗", "↑", "↖", "←", "↙", "↓", "↘" }[(int)c];
        public static string Id(Compass c) => c.ToString().ToLowerInvariant();
    }
}
