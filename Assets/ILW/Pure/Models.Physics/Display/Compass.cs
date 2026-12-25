using System;
using System.Collections.Generic;

namespace ILW.Models.Physics.Display
{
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
