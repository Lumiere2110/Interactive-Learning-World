using System.Collections.Generic;
using System.Linq;
using ILW.Sketches;

namespace ILW.Lessons.Eng.Electric
{
    /// <summary>電子回路の図記号（ダイオード・トランジスタ・オペアンプ・論理ゲート）。</summary>
    internal static class Parts
    {
        /// <summary>ダイオード（電流の流れる向きは、はじめの点から終わりの点）。</summary>
        public static void Diode(this Sketch s, double x0, double y0, double x1, double y1, Tone tone)
        {
            double dx = x1 - x0, dy = y1 - y0, len = System.Math.Sqrt(dx * dx + dy * dy), ux = dx / len, uy = dy / len, mx = (x0 + x1) / 2, my = (y0 + y1) / 2;
            (double, double) P(double along, double side) => (mx + ux * along - uy * side, my + uy * along + ux * side);
            const double h = 0.12;
            var (ax, ay) = P(-h, 0); var (bx, by) = P(h, 0);
            s.Line(x0, y0, ax, ay, tone, 0.028); s.Line(bx, by, x1, y1, tone, 0.028);
            s.Path(new[] { P(-h, -h), P(-h, h), P(h, 0), P(-h, -h) }, tone, 0.028);
            s.Path(new[] { P(h, -h), P(h, h) }, tone, 0.035);
        }

        /// <summary>NPN トランジスタ。(x, y) はベースの線の中心。コレクタは上、エミッタは下（どちらも x + 0.3、y ± 0.35）。</summary>
        public static void Npn(this Sketch s, double x, double y, Tone tone)
        {
            s.Line(x, y - 0.2, x, y + 0.2, tone, 0.05);
            s.Path(new[] { (x, y + 0.08), (x + 0.3, y + 0.24), (x + 0.3, y + 0.35) }, tone, 0.028);
            s.Arrow(x, y - 0.08, x + 0.3, y - 0.24, tone, 0.028);
            s.Line(x + 0.3, y - 0.24, x + 0.3, y - 0.35, tone, 0.028);
            s.Ring(x + 0.14, y, 0.33, Tone.Faint);
        }

        /// <summary>N チャネル（エンハンスメント形）MOSFET。(x, y) はゲートの線の中心。</summary>
        public static void Nmos(this Sketch s, double x, double y, Tone tone)
        {
            s.Line(x, y - 0.2, x, y + 0.2, tone, 0.035);
            foreach (var d in new[] { -0.2, 0.0, 0.2 }) s.Line(x + 0.08, y + d - 0.06, x + 0.08, y + d + 0.06, tone, 0.035);
            s.Path(new[] { (x + 0.08, y + 0.2), (x + 0.3, y + 0.2), (x + 0.3, y + 0.35) }, tone, 0.028);
            s.Path(new[] { (x + 0.08, y - 0.2), (x + 0.3, y - 0.2), (x + 0.3, y - 0.35) }, tone, 0.028);
            s.Arrow(x + 0.3, y, x + 0.09, y, tone, 0.022);
            s.Line(x + 0.3, y, x + 0.3, y - 0.2, tone, 0.028);
        }

        /// <summary>オペアンプの三角。左の辺の中心が (x, y)、幅 0.9、高さ 1。上が反転入力（−）。</summary>
        public static void OpAmp(this Sketch s, double x, double y, Tone tone)
        {
            s.Path(new[] { (x, y - 0.5), (x, y + 0.5), (x + 0.9, y), (x, y - 0.5) }, tone, 0.03);
            s.Text("−", x + 0.14, y + 0.24, 0.24, tone);
            s.Text("+", x + 0.14, y - 0.24, 0.24, tone);
        }

        /// <summary>2 入力 NOR ゲート。左の端 x、出力の丸の右端 x + 0.75。入力は y ± 0.15。</summary>
        public static void Nor(this Sketch s, double x, double y, Tone tone)
        {
            (double, double) Arc(double t, double w) => (x + w * (1 - t * t), y + 0.28 * t);
            var t11 = Enumerable.Range(-10, 21).Select(i => i / 10.0).ToList();
            var body = new List<(double, double)>(t11.Select(t => Arc(t, 0.12)));
            body.AddRange(t11.Select(t => -t).Select(t => (x + 0.62 * (1 - System.Math.Pow(System.Math.Abs(t), 1.8)), y + 0.28 * t)));
            s.Path(body, tone, 0.028);
            s.Ring(x + 0.68, y, 0.055, tone);
        }

        /// <summary>0 と 1 の波形（値 −1 は「不定」で、中ほどの点線）。</summary>
        public static void Digital(this Sketch s, IReadOnlyList<int> v, double left, double low, double step, double height, Tone tone)
        {
            var run = new List<(double, double)>();
            void Flush() { if (run.Count > 1) s.Path(run.ToArray(), tone, 0.032); run.Clear(); }
            for (var i = 0; i < v.Count; i++)
            {
                double x0 = left + step * i, x1 = x0 + step;
                if (v[i] < 0) { Flush(); for (var k = 0; k < 3; k++) s.Line(x0 + step * (k + 0.2) / 3, low + height / 2, x0 + step * (k + 0.7) / 3, low + height / 2, Tone.Red, 0.032); continue; }
                run.Add((x0, low + height * v[i])); run.Add((x1, low + height * v[i]));
            }
            Flush();
        }
    }
}
