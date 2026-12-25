using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ILW.DiagramBoard
{
    /// <summary>
    /// 回路図の部品（JIS C 0617 の形：抵抗は長方形、コイルは半円の並び、コンデンサは 2 本の線、電池は長短 2 本の線、交流電源は丸に波）。
    /// 部品は 2 点の間に描き、残りの長さは導線になる。値の計算はしない。
    /// </summary>
    public static class CircuitSymbols
    {
        public const float WireWidth = 0.028f;
        /// <summary>文字にも使える明るさの赤（熱・損失の色）。</summary>
        public static readonly Color Red = new Color(1f, 0.52f, 0.48f);
        /// <summary>文字にも使える明るさの緑（コイルの色）。</summary>
        public static readonly Color Green = new Color(0.36f, 0.84f, 0.55f);
        private const float Half = 0.26f;

        private static (Vector2 along, Vector2 side, Vector2 mid, float half) Axis(Vector2 a, Vector2 b, float half)
        {
            var d = (b - a).normalized;
            return (d, new Vector2(-d.y, d.x), (a + b) / 2f, Mathf.Min(half, (b - a).magnitude / 2f));
        }

        private static void Leads(DiagramStage s, string name, Vector2 a, Vector2 b, float half, Color color)
        {
            var (d, _, m, h) = Axis(a, b, half);
            s.Line(name + "_leadA", a, m - d * h, color, WireWidth);
            s.Line(name + "_leadB", m + d * h, b, color, WireWidth);
        }

        /// <summary>導線（折れ線）。</summary>
        public static void Wire(this DiagramStage s, string name, Color color, params Vector2[] points) => s.Path(name, points, color, WireWidth, false);

        /// <summary>つながっている所の点。</summary>
        public static void Joint(this DiagramStage s, string name, Vector2 at, Color color) => s.Disc(name, at, 0.05f, color);

        public static void Resistor(this DiagramStage s, string name, Vector2 a, Vector2 b, Color color)
        {
            var (d, _, m, h) = Axis(a, b, Half);
            Leads(s, name, a, b, h, color);
            var vertical = Mathf.Abs(d.y) > Mathf.Abs(d.x);
            s.Frame(name, m, vertical ? new Vector2(0.2f, 2f * h) : new Vector2(2f * h, 0.2f), color, WireWidth);
        }

        public static void Capacitor(this DiagramStage s, string name, Vector2 a, Vector2 b, Color color)
        {
            var (d, n, m, _) = Axis(a, b, Half);
            const float gap = 0.055f, plate = 0.19f;
            Leads(s, name, a, b, gap, color);
            s.Line(name, m - d * gap - n * plate, m - d * gap + n * plate, color, 0.045f, 2);
            s.Line(name + "_plate", m + d * gap - n * plate, m + d * gap + n * plate, color, 0.045f, 2);
        }

        public static void Inductor(this DiagramStage s, string name, Vector2 a, Vector2 b, Color color)
        {
            var (d, n, m, h) = Axis(a, b, 0.32f);
            Leads(s, name, a, b, h, color);
            const int turns = 4, steps = 12;
            var radius = h / turns;
            var points = new List<Vector2>();
            for (var t = 0; t < turns; t++)
                for (var i = t == 0 ? 0 : 1; i <= steps; i++)
                {
                    var angle = Mathf.PI * i / steps;
                    points.Add(m + d * (-h + radius * (2 * t + 1) - radius * Mathf.Cos(angle)) + n * (radius * 1.25f * Mathf.Sin(angle)));
                }
            s.Path(name, points, color, WireWidth, false);
        }

        /// <summary>直流電源。plus の側が長い線。</summary>
        public static void Battery(this DiagramStage s, string name, Vector2 minus, Vector2 plus, Color color)
        {
            var (d, n, m, _) = Axis(minus, plus, Half);
            const float gap = 0.05f;
            Leads(s, name, minus, plus, gap, color);
            s.Line(name, m + d * gap - n * 0.22f, m + d * gap + n * 0.22f, color, 0.03f, 2);
            s.Line(name + "_minus", m - d * gap - n * 0.12f, m - d * gap + n * 0.12f, color, 0.06f, 2);
        }

        /// <summary>交流電源。</summary>
        public static void AcSource(this DiagramStage s, string name, Vector2 a, Vector2 b, Color color)
        {
            var (_, _, m, _) = Axis(a, b, Half);
            const float radius = 0.2f;
            Leads(s, name, a, b, radius, color);
            s.Ring(name, m, radius, color, WireWidth);
            s.Path(name + "_wave", Enumerable.Range(0, 17).Select(i => m + new Vector2((i / 8f - 1f) * 0.12f, 0.07f * Mathf.Sin(Mathf.PI * i / 8f))).ToList(), color, 0.02f, false);
        }

        /// <summary>理想の電流源（丸の中に、流す向きの矢印）。</summary>
        public static void CurrentSource(this DiagramStage s, string name, Vector2 from, Vector2 to, Color color)
        {
            var (d, _, m, _) = Axis(from, to, Half);
            const float radius = 0.2f;
            Leads(s, name, from, to, radius, color);
            s.Ring(name, m, radius, color, WireWidth);
            s.Arrow(name + "_arrow", m - d * 0.13f, m + d * 0.13f, color, 0.024f);
        }

        /// <summary>スイッチ（支点 a、相手 b）。</summary>
        public static void Switch(this DiagramStage s, string name, Vector2 a, Vector2 b, bool closed, Color color)
        {
            s.Disc(name + "_a", a, 0.04f, color);
            s.Disc(name + "_b", b, 0.04f, color);
            var d = b - a;
            s.Line(name, a, closed ? b : a + new Vector2(d.x * 0.82f - d.y * 0.5f, d.y * 0.82f + d.x * 0.5f), color, WireWidth, 2);
        }

        /// <summary>電流の向きの矢印（導線のわきに置く）。負なら逆向き、0 なら描かない。</summary>
        public static void Flow(this DiagramStage s, string name, Vector2 at, Vector2 direction, double current, Color color, float length = 0.36f)
        {
            if (current == 0) return;
            var d = direction.normalized * (current > 0 ? length / 2f : -length / 2f);
            s.Arrow(name, at - d, at + d, color, 0.035f);
        }
    }
}
