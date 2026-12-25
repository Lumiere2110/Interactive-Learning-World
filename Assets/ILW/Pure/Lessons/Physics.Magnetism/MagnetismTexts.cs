using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.Models.Physics;
using ILW.Models.Physics.Display;

namespace ILW.Lessons.Physics.Magnetism
{
    /// <summary>値の書き方と、向きの選択肢（x = 右、y = 奥、z = 上）。文字は教材データの texts「choice.名前」。</summary>
    public static class MagnetismTexts
    {
        public static string Signed(int v) => (v > 0 ? "+" : "") + v;
        public static string Tesla(double b) => SiFormat.Format(b, "T");
        public static string Newton(double f) => SiFormat.Format(f, "N");
        public static string Volt(double e) => SiFormat.Format(e, "V");
        public static string Ampere(double i) => SiFormat.Format(i, "A");
        public static string Meter(double x) => SiFormat.Format(x, "m");

        public static readonly IReadOnlyDictionary<string, Vec3> Directions = new Dictionary<string, Vec3>
        {
            { "right", new Vec3(1, 0, 0) }, { "left", new Vec3(-1, 0, 0) }, { "far", new Vec3(0, 1, 0) }, { "near", new Vec3(0, -1, 0) }, { "up", new Vec3(0, 0, 1) }, { "down", new Vec3(0, 0, -1) },
        };

        public static readonly string[] DirectionIds = { "right", "left", "far", "near", "up", "down" };
        public static IEnumerable<string> DirectionKeys => DirectionIds.Select(d => "choice." + d);

        /// <summary>軸に沿った向きの名前（0 なら zero、軸に沿わなければ例外）。</summary>
        public static string DirectionOf(Vec3 v)
        {
            if (v.Length == 0) return "zero";
            foreach (var d in Directions) if (Vec3.Distance(v.Normalized, d.Value) < 1e-9) return d.Key;
            throw new ArgumentException("軸に沿った向きではない：" + v, nameof(v));
        }

        public static string Opposite(string id) => DirectionOf(-Directions[id]);

        /// <summary>直交する 2 つの向きを乱数で選ぶ。</summary>
        public static (string a, string b) Perpendicular(SeededRandom rng)
        {
            var a = rng.Next(0, 6);
            var b = rng.Next(0, 4);
            var rest = DirectionIds.Where((_, i) => i / 2 != a / 2).ToArray();
            return (DirectionIds[a], rest[b]);
        }
    }
}
