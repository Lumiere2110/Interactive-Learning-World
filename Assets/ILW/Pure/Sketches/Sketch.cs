using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Sketches
{
    /// <summary>図の色の役割（実際の色は画面側が決める）。</summary>
    public enum Tone { Ink, Faint, Cell, Blue, Orange, Sky, Green, Red, Mark }

    public enum SketchKind { Box, Frame, Path, Arrow, Disc, Ring, Text, Resistor, Capacitor, Inductor, Battery, AcSource, Switch }

    /// <summary>図の部品 1 つ。Points は、四角と丸なら中心、線なら通る点、回路の部品なら両端。</summary>
    public sealed class SketchItem
    {
        internal SketchItem(SketchKind kind, string name, Tone tone, IReadOnlyList<(double x, double y)> points, double width = 0, double height = 0, string text = null, int align = 0, bool head = false, double depth = 2)
        {
            if (points.Any(p => double.IsNaN(p.x + p.y) || double.IsInfinity(p.x + p.y))) throw new ArgumentException("図の部品 " + name + " の位置が数でない。");
            Kind = kind; Name = name; Tone = tone; Points = points; Width = width; Height = height; Text = text; Align = align; Head = head; Depth = depth;
        }

        public SketchKind Kind { get; }
        public string Name { get; }
        public Tone Tone { get; }
        public IReadOnlyList<(double x, double y)> Points { get; }
        /// <summary>四角の幅、線の太さ、丸の半径、文字の幅の上限（0 なら決めない）。</summary>
        public double Width { get; }
        /// <summary>四角の高さ、文字の大きさ。</summary>
        public double Height { get; }
        public string Text { get; }
        /// <summary>文字のそろえ方（−1＝左、0＝中央、1＝右）。</summary>
        public int Align { get; }
        /// <summary>線の先に矢じりを付ける。スイッチなら閉じている。</summary>
        public bool Head { get; }
        /// <summary>四角の前後（線は 1、ふつうの四角は 2。大きいほど手前）。</summary>
        public double Depth { get; }
    }

    /// <summary>
    /// 黒板に描く平らな図。何をどこに描くかを純C#で決め、描く処理（Unity 側）と分ける。
    /// 場所は横 ±2.75・縦 ±2.05（黒板の大きさ）。
    /// </summary>
    public sealed class Sketch
    {
        public const double HalfWidth = 2.75, HalfHeight = 2.05;
        private readonly List<SketchItem> items = new List<SketchItem>();
        private readonly HashSet<string> names = new HashSet<string>();

        public IReadOnlyList<SketchItem> Items => items;
        public bool Has(string name) => names.Contains(name);
        public string TextOf(string name) => items.FirstOrDefault(i => i.Name == name && i.Kind == SketchKind.Text)?.Text;

        private void Add(SketchKind kind, string name, Tone tone, IReadOnlyList<(double, double)> points, double width = 0, double height = 0, string text = null, int align = 0, bool head = false, double depth = 2)
        {
            name = name ?? "p" + items.Count;
            if (!names.Add(name)) throw new ArgumentException("図の部品の名前 " + name + " が重なっている。");
            items.Add(new SketchItem(kind, name, tone, points, width, height, text, align, head, depth));
        }

        private static (double, double)[] At(params (double, double)[] p) => p;

        public void Box(double x, double y, double w, double h, Tone tone, string name = null) { if (w > 0.002 && h > 0.002) Add(SketchKind.Box, name, tone, At((x, y)), w, h); }
        /// <summary>線の後ろに置く塗りつぶし。depth は 0〜1 で、大きいほど手前。</summary>
        public void Fill(double x, double y, double w, double h, Tone tone, double depth = 0.5, string name = null) { if (w > 0.002 && h > 0.002) Add(SketchKind.Box, name, tone, At((x, y)), w, h, depth: depth); }
        public void Frame(double x, double y, double w, double h, Tone tone, string name = null) => Add(SketchKind.Frame, name, tone, At((x, y)), w, h);
        public void Line(double x0, double y0, double x1, double y1, Tone tone, double width = 0.02, string name = null) => Add(SketchKind.Path, name, tone, At((x0, y0), (x1, y1)), width);
        public void Path(IEnumerable<(double x, double y)> points, Tone tone, double width = 0.03, bool head = false, string name = null) => Add(SketchKind.Path, name, tone, points.ToArray(), width, head: head);
        public void Arrow(double x0, double y0, double x1, double y1, Tone tone, double width = 0.03, string name = null) => Add(SketchKind.Arrow, name, tone, At((x0, y0), (x1, y1)), width);
        public void Disc(double x, double y, double radius, Tone tone, string name = null) => Add(SketchKind.Disc, name, tone, At((x, y)), radius);
        public void Ring(double x, double y, double radius, Tone tone, string name = null) => Add(SketchKind.Ring, name, tone, At((x, y)), radius);

        /// <summary>文字。max より長ければ、描くときに縮める。</summary>
        public void Text(string text, double x, double y, double size, Tone tone = Tone.Ink, int align = 0, double max = 0, string name = null) => Add(SketchKind.Text, name, tone, At((x, y)), max, size, text ?? "", align);

        /// <summary>文字の入ったマス。</summary>
        public void Cell(string text, double x, double y, double w, double h, Tone tone = Tone.Cell, double size = 0.17, Tone ink = Tone.Ink, string name = null)
        {
            Box(x, y, w - 0.02, h - 0.02, tone, name);
            if (!string.IsNullOrEmpty(text)) Text(text, x, y, size, ink, 0, w * 0.92, name == null ? null : name + "_text");
        }

        /// <summary>表。左上の角 (x, y) から、列の幅 widths と行の高さ h で並べる。tone は行・列の番号からマスの色を決める。</summary>
        public void Table(IReadOnlyList<IReadOnlyList<string>> rows, double x, double y, IReadOnlyList<double> widths, double h, double size, Func<int, int, Tone> tone = null, string name = null)
        {
            for (var r = 0; r < rows.Count; r++)
            {
                var left = x;
                for (var c = 0; c < widths.Count; c++)
                {
                    Cell(rows[r][c], left + widths[c] / 2, y - h * (r + 0.5), widths[c], h, tone?.Invoke(r, c) ?? Tone.Cell, size, name: name == null ? null : name + "_" + r + "_" + c);
                    left += widths[c];
                }
            }
        }

        public void Resistor(double x0, double y0, double x1, double y1, Tone tone, string name = null) => Add(SketchKind.Resistor, name, tone, At((x0, y0), (x1, y1)));
        public void Capacitor(double x0, double y0, double x1, double y1, Tone tone, string name = null) => Add(SketchKind.Capacitor, name, tone, At((x0, y0), (x1, y1)));
        public void Inductor(double x0, double y0, double x1, double y1, Tone tone, string name = null) => Add(SketchKind.Inductor, name, tone, At((x0, y0), (x1, y1)));
        /// <summary>電池（はじめの端が負極）。</summary>
        public void Battery(double x0, double y0, double x1, double y1, Tone tone, string name = null) => Add(SketchKind.Battery, name, tone, At((x0, y0), (x1, y1)));
        public void AcSource(double x0, double y0, double x1, double y1, Tone tone, string name = null) => Add(SketchKind.AcSource, name, tone, At((x0, y0), (x1, y1)));
        public void Switch(double x0, double y0, double x1, double y1, bool closed, Tone tone, string name = null) => Add(SketchKind.Switch, name, tone, At((x0, y0), (x1, y1)), head: closed);
        /// <summary>導線（角で曲がる線）。</summary>
        public void Wire(Tone tone, params (double x, double y)[] points) => Add(SketchKind.Path, null, tone, points, 0.028);
        public void Joint(double x, double y, Tone tone = Tone.Ink) => Disc(x, y, 0.05, tone);
        /// <summary>接地。</summary>
        public void Ground(double x, double y, Tone tone = Tone.Ink)
        {
            Line(x, y, x, y - 0.12, tone, 0.028);
            for (var i = 0; i < 3; i++) Line(x - 0.15 + 0.05 * i, y - 0.12 - 0.05 * i, x + 0.15 - 0.05 * i, y - 0.12 - 0.05 * i, tone, 0.025);
        }

        /// <summary>関数のグラフ用の枠：数の範囲を図の四角に写す。</summary>
        public Chart Chart(double left, double bottom, double width, double height, double x0, double x1, double y0, double y1) => new Chart(this, left, bottom, width, height, x0, x1, y0, y1);
    }

    /// <summary>黒板の上の小さなグラフ（軸と曲線）。範囲の外は描かない。</summary>
    public sealed class Chart
    {
        private readonly Sketch s;
        private readonly double left, bottom, width, height, x0, x1, y0, y1;

        internal Chart(Sketch s, double left, double bottom, double width, double height, double x0, double x1, double y0, double y1)
        {
            this.s = s; this.left = left; this.bottom = bottom; this.width = width; this.height = height; this.x0 = x0; this.x1 = x1; this.y0 = y0; this.y1 = y1;
        }

        public double X(double x) => left + width * (x - x0) / (x1 - x0);
        public double Y(double y) => bottom + height * (y - y0) / (y1 - y0);
        public bool Inside(double x, double y) => x >= x0 - 1e-9 && x <= x1 + 1e-9 && y >= y0 - 1e-9 && y <= y1 + 1e-9;

        public void Axes(string xName = null, string yName = null)
        {
            s.Frame(left + width / 2, bottom + height / 2, width, height, Tone.Cell);
            if (y0 <= 0 && y1 >= 0) s.Line(left, Y(0), left + width, Y(0), Tone.Faint, 0.014);
            if (x0 <= 0 && x1 >= 0) s.Line(X(0), bottom, X(0), bottom + height, Tone.Faint, 0.014);
            if (xName != null) s.Text(xName, left + width, bottom - 0.31, 0.15, Tone.Faint, 1, width);
            if (yName != null) s.Text(yName, left, bottom + height + 0.12, 0.15, Tone.Faint, -1, width);
        }

        /// <summary>軸に数を付ける（下に x、左に y）。</summary>
        public void Ticks(IEnumerable<double> xs, IEnumerable<double> ys, Func<double, string> format)
        {
            foreach (var x in xs) { s.Line(X(x), bottom - 0.04, X(x), bottom, Tone.Faint, 0.014); s.Text(format(x), X(x), bottom - 0.12, 0.13, Tone.Faint); }
            foreach (var y in ys) { s.Line(left - 0.04, Y(y), left, Y(y), Tone.Faint, 0.014); s.Text(format(y), left - 0.07, Y(y), 0.13, Tone.Faint, 1); }
        }

        /// <summary>曲線。範囲の外と、値の無い所（NaN）で線を切る。</summary>
        public void Curve(Func<double, double> f, Tone tone, double width = 0.03, int count = 160, double? from = null, double? to = null, string name = null)
        {
            double a = System.Math.Max(from ?? x0, x0), b = System.Math.Min(to ?? x1, x1);
            Points(Enumerable.Range(0, count + 1).Select(i => a + (b - a) * i / count).Select(x => (x, f(x))), tone, width, name);
        }

        public void Points(IEnumerable<(double x, double y)> points, Tone tone, double width = 0.03, string name = null)
        {
            var run = new List<(double, double)>();
            var part = 0;
            (double x, double y)? last = null;
            void Flush() { if (run.Count > 1) s.Path(run.ToArray(), tone, width, false, name == null ? null : part++ == 0 ? name : name + "~" + part); run.Clear(); }
            foreach (var p in points)
            {
                if (double.IsNaN(p.y) || double.IsInfinity(p.y)) { Flush(); last = null; continue; }
                var inside = Inside(p.x, p.y);
                if (last.HasValue)
                {
                    var wasInside = Inside(last.Value.x, last.Value.y);
                    // 枠をまたぐ所は、枠の上の点までつなぐ
                    if (inside != wasInside) { var e = Edge(inside ? last.Value : p, inside ? p : last.Value); if (e.HasValue) run.Add((X(e.Value.x), Y(e.Value.y))); }
                }
                if (inside) run.Add((X(p.x), Y(p.y))); else Flush();
                last = p;
            }
            Flush();
        }

        private (double x, double y)? Edge((double x, double y) outside, (double x, double y) inside)
        {
            var y = outside.y > y1 ? y1 : outside.y < y0 ? y0 : double.NaN;
            if (double.IsNaN(y) || outside.y == inside.y) return null;
            var t = (y - inside.y) / (outside.y - inside.y);
            return (inside.x + t * (outside.x - inside.x), y);
        }

        public void Line(double ax, double ay, double bx, double by, Tone tone, double width = 0.02, string name = null) => Points(new[] { (ax, ay), (bx, by) }, tone, width, name);
        public void Dot(double x, double y, Tone tone, string label = null, int align = -1, double dy = 0.16, string name = null)
        {
            if (!Inside(x, y)) return;
            s.Disc(X(x), Y(y), 0.055, tone, name);
            if (label != null) s.Text(label, X(x) - 0.09 * align, Y(y) + dy, 0.15, tone, align, 1.6);
        }

        /// <summary>白ぬきの点（値がそこには無い）。</summary>
        public void Hole(double x, double y, Tone tone, string name = null) { if (Inside(x, y)) s.Ring(X(x), Y(y), 0.055, tone, name); }

        /// <summary>幅 [a, b]・高さ 0〜h の短冊。枠の外は切る。</summary>
        public void Bar(double a, double b, double h, Tone tone, string name = null)
        {
            double lo = System.Math.Max(System.Math.Min(0, h), y0), hi = System.Math.Min(System.Math.Max(0, h), y1);
            a = System.Math.Max(a, x0); b = System.Math.Min(b, x1);
            if (b <= a || hi <= lo) return;
            s.Fill(X((a + b) / 2), Y((lo + hi) / 2), X(b) - X(a) - System.Math.Min(0.012, (X(b) - X(a)) * 0.15), Y(hi) - Y(lo), tone, 0.5, name);
        }
    }
}
