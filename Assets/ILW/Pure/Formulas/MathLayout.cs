using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Formulas
{
    /// <summary>文字の幅（大きさ 1 のとき）。画面側がフォントから答える。</summary>
    public interface IGlyphWidths { double Width(string text); }

    /// <summary>置く文字：左端 X・文字の基準線 Y（上が +）・大きさ。</summary>
    public readonly struct PlacedText
    {
        public PlacedText(string text, double x, double y, double size, double width) { Text = text; X = x; Y = y; Size = size; Width = width; }
        public string Text { get; }
        public double X { get; }
        public double Y { get; }
        public double Size { get; }
        public double Width { get; }
        internal PlacedText Move(double dx, double dy) => new PlacedText(Text, X + dx, Y + dy, Size, Width);
    }

    /// <summary>引く線（分数の横線・根号・かっこ）。</summary>
    public readonly struct PlacedLine
    {
        public PlacedLine(double x0, double y0, double x1, double y1, double thickness) { X0 = x0; Y0 = y0; X1 = x1; Y1 = y1; Thickness = thickness; }
        public double X0 { get; }
        public double Y0 { get; }
        public double X1 { get; }
        public double Y1 { get; }
        public double Thickness { get; }
        internal PlacedLine Move(double dx, double dy) => new PlacedLine(X0 + dx, Y0 + dy, X1 + dx, Y1 + dy, Thickness);
    }

    /// <summary>
    /// 数式を並べた結果。原点は 1 行目の基準線の左端、Ascent は上へ、Descent は下への広がり（どちらも 0 以上）。
    /// 大きさの割合は印刷物の数式の並べ方に合わせた目安で、フォントの幅だけを外から受け取る（画面が無くてもテストできる）。
    /// </summary>
    public sealed class MathLayout
    {
        /// <summary>分数の横線・かっこの中心の高さ（基準線から）。</summary>
        public const double Axis = 0.33;
        public const double SymbolAscent = 0.86, SymbolDescent = 0.20;
        public const double SpaceWidth = 0.28;
        /// <summary>添字の大きさ（もとの何倍か）と、いちばん小さい大きさ（全体の何倍か）。</summary>
        public const double ScriptScale = 0.68, SmallestScale = 0.55;
        private const double Line = 0.055;

        private readonly List<PlacedText> texts = new List<PlacedText>();
        private readonly List<PlacedLine> lines = new List<PlacedLine>();

        public double Width { get; private set; }
        public double Ascent { get; private set; }
        public double Descent { get; private set; }
        public double Height => Ascent + Descent;
        public IReadOnlyList<PlacedText> Texts => texts;
        public IReadOnlyList<PlacedLine> Lines => lines;

        private MathLayout Add(MathLayout o, double dx, double dy)
        {
            texts.AddRange(o.texts.Select(t => t.Move(dx, dy)));
            lines.AddRange(o.lines.Select(t => t.Move(dx, dy)));
            Width = System.Math.Max(Width, dx + o.Width);
            Ascent = System.Math.Max(Ascent, dy + o.Ascent);
            Descent = System.Math.Max(Descent, o.Descent - dy);
            return this;
        }

        /// <summary>1 行に並べる。</summary>
        public static MathLayout Of(MathNode node, double size, IGlyphWidths widths) => new Builder(size, widths).Box(node, size);

        /// <summary>
        /// 幅に収まるように並べる：いちばん外側のすき間で折り返し、折り返した行は字下げする。それでも入らない所があれば全体を縮める。
        /// </summary>
        public static MathLayout Fit(MathNode node, double size, double width, IGlyphWidths widths)
        {
            var l = Wrap(node, size, width, widths);
            for (var i = 0; i < 8 && l.Width > width * 1.0001; i++)
            {
                size *= System.Math.Max(0.6, width / l.Width * 0.995);
                l = Wrap(node, size, width, widths);
            }
            return l;
        }

        private static MathLayout Wrap(MathNode node, double size, double width, IGlyphWidths widths)
        {
            var b = new Builder(size, widths);
            if (!(node is MathRow row)) return b.Box(node, size);
            var chunks = new List<List<MathNode>> { new List<MathNode>() };
            foreach (var i in row.Items)
            {
                if (i is MathSpace) chunks.Add(new List<MathNode>());
                else chunks[chunks.Count - 1].Add(i);
            }
            var result = new MathLayout();
            var line = new MathLayout();
            double x = 0, y = 0;
            var first = true;
            void Flush()
            {
                if (!first) y -= result.Descent + y + line.Ascent + size * 0.15;
                result.Add(line, 0, y);
                first = false;
                line = new MathLayout();
            }
            foreach (var c in chunks)
            {
                var box = b.Box(new MathRow(c), size);
                if (x > 0 && x + box.Width > width) { Flush(); x = size; }
                line.Add(box, x, 0);
                x += box.Width + SpaceWidth * size;
            }
            Flush();
            return result;
        }

        private sealed class Builder
        {
            private readonly double smallest;
            private readonly IGlyphWidths widths;
            public Builder(double size, IGlyphWidths widths) { smallest = size * SmallestScale; this.widths = widths; }

            private double Smaller(double size, double scale) => System.Math.Max(smallest, size * scale);

            public MathLayout Box(MathNode node, double size)
            {
                switch (node)
                {
                    case MathRow r: return Row(r, size);
                    case MathSymbol s: return Symbol(s.Text, size, 1);
                    case MathSpace _: return new MathLayout { Width = SpaceWidth * size };
                    case MathScripts s: return s.Limits ? Limits(s, size) : Scripts(s, size);
                    case MathFraction f: return Fraction(f, size);
                    case MathRoot r: return Root(r, size);
                    case MathFence f: return Fence(f.Kind, Box(f.Body, size), size);
                    case MathGrid g: return Grid(g, size);
                    case MathDrawn _: return Circle(size);
                    default: throw new ArgumentOutOfRangeException(nameof(node));
                }
            }

            private MathLayout Symbol(string text, double size, double enlarge)
            {
                var z = size * enlarge;
                var w = widths.Width(text) * z;
                var l = new MathLayout { Width = w, Ascent = SymbolAscent * z, Descent = SymbolDescent * z };
                l.texts.Add(new PlacedText(text, 0, 0, z, w));
                return l;
            }

            private MathLayout Row(MathRow r, double size)
            {
                var l = new MathLayout();
                double x = 0;
                foreach (var i in r.Items)
                {
                    var b = Box(i, size);
                    l.Add(b, x, 0);
                    x += b.Width;
                }
                l.Width = x;
                return l;
            }

            private MathLayout Scripts(MathScripts s, double size)
            {
                var big = s.Body is MathSymbol m && m.Text == "∫";
                var body = big ? Symbol("∫", size, 1.4) : Box(s.Body, size);
                var l = new MathLayout().Add(body, 0, 0);
                var z = Smaller(size, ScriptScale);
                var x = body.Width + 0.04 * size;
                double supBottom = double.PositiveInfinity;
                if (s.Sup != null)
                {
                    var sup = Box(s.Sup, z);
                    var up = System.Math.Max(0.42 * size, body.Ascent - 0.45 * z) + System.Math.Max(0, sup.Descent - SymbolDescent * z);
                    l.Add(sup, x, up);
                    supBottom = up - sup.Descent;
                }
                if (s.Sub != null)
                {
                    var sub = Box(s.Sub, z);
                    var down = System.Math.Max(0.16 * size, body.Descent - 0.10 * size);
                    // 上付きと重ならない所まで下げる（下付きの文字の上の余白は数えない）
                    down = System.Math.Max(down, sub.Ascent - 0.12 * z - supBottom);
                    l.Add(sub, x, -down);
                }
                l.Width += 0.04 * size;
                return l;
            }

            private MathLayout Limits(MathScripts s, double size)
            {
                var body = Symbol(((MathSymbol)s.Body).Text, size, 1.35);
                var drop = 0.08 * size;
                var z = Smaller(size, ScriptScale);
                MathLayout sub = s.Sub == null ? null : Box(s.Sub, z), sup = s.Sup == null ? null : Box(s.Sup, z);
                var w = System.Math.Max(body.Width, System.Math.Max(sub?.Width ?? 0, sup?.Width ?? 0));
                var l = new MathLayout().Add(body, (w - body.Width) / 2, -drop);
                if (sup != null) l.Add(sup, (w - sup.Width) / 2, body.Ascent - drop + sup.Descent);
                if (sub != null) l.Add(sub, (w - sub.Width) / 2, -(body.Descent + drop + sub.Ascent));
                l.Width = w + 0.12 * size;
                return l;
            }

            private MathLayout Fraction(MathFraction f, double size)
            {
                var z = Smaller(size, 0.88);
                MathLayout top = Box(f.Top, z), bottom = Box(f.Bottom, z);
                var w = System.Math.Max(top.Width, bottom.Width) + 0.24 * size;
                var axis = Axis * size;
                var gap = f.Bar ? 0.06 * size : 0;
                var l = new MathLayout()
                    .Add(top, (w - top.Width) / 2, axis + gap + top.Descent)
                    .Add(bottom, (w - bottom.Width) / 2, axis - gap - bottom.Ascent);
                l.Width = w;
                if (!f.Bar) return Fence(FenceKind.Paren, l, size);
                l.lines.Add(new PlacedLine(0.04 * size, axis, w - 0.04 * size, axis, Line * size));
                return new MathLayout().Add(l, 0.05 * size, 0).Pad(0.05 * size);
            }

            private MathLayout Root(MathRoot r, double size)
            {
                var body = Box(r.Body, size);
                double left = 0.62 * size, t = Line * size, top = body.Ascent + 0.08 * size, bottom = -body.Descent + 0.04 * size;
                var l = new MathLayout().Add(body, left, 0);
                l.Width += 0.08 * size;
                l.Ascent = top + t;
                l.lines.Add(new PlacedLine(0.06 * size, bottom + (top - bottom) * 0.42, 0.20 * size, bottom + (top - bottom) * 0.50, t));
                l.lines.Add(new PlacedLine(0.20 * size, bottom + (top - bottom) * 0.50, 0.36 * size, bottom, t * 1.5));
                l.lines.Add(new PlacedLine(0.36 * size, bottom, 0.56 * size, top, t));
                l.lines.Add(new PlacedLine(0.56 * size, top, l.Width, top, t));
                return l;
            }

            /// <summary>中身の高さに合わせたかっこを線で描く。中心は分数の横線の高さ。</summary>
            private MathLayout Fence(FenceKind kind, MathLayout body, double size)
            {
                var axis = Axis * size;
                var half = System.Math.Max(System.Math.Max(body.Ascent - axis, body.Descent + axis), 0.5 * size);
                double w = 0.30 * size, t = Line * size, a = 0.08 * size, b = w - 0.06 * size;
                var l = new MathLayout().Add(body, w, 0);
                var width = body.Width + 2 * w;
                l.Width = width;
                l.Ascent = System.Math.Max(l.Ascent, axis + half + t);
                l.Descent = System.Math.Max(l.Descent, half - axis + t);
                void Both(double x0, double y0, double x1, double y1)
                {
                    l.lines.Add(new PlacedLine(x0, y0, x1, y1, t));
                    l.lines.Add(new PlacedLine(width - x0, y0, width - x1, y1, t));
                }
                double up = axis + half, down = axis - half;
                if (kind == FenceKind.Paren)
                {
                    // 弓の形（縦の位置 −1〜1 に対し、端ほど内側へ）
                    const int n = 10;
                    double X(double k) => a + (b - a) * k * k;
                    for (var i = 0; i < n; i++)
                    {
                        double k0 = -1 + 2.0 * i / n, k1 = -1 + 2.0 * (i + 1) / n;
                        Both(X(k0), axis + half * k0, X(k1), axis + half * k1);
                    }
                    return l;
                }
                Both((a + b) / 2, down, (a + b) / 2, up);
                if (kind == FenceKind.Square || kind == FenceKind.Ceiling) Both((a + b) / 2, up, b + 0.04 * size, up);
                if (kind == FenceKind.Square || kind == FenceKind.Floor) Both((a + b) / 2, down, b + 0.04 * size, down);
                return l;
            }

            private MathLayout Grid(MathGrid g, double size)
            {
                var cells = g.Rows.Select(r => r.Select(c => Box(c, size)).ToList()).ToList();
                int rows = cells.Count, cols = cells[0].Count;
                var colWidth = Enumerable.Range(0, cols).Select(c => cells.Max(r => r[c].Width)).ToArray();
                double gapX = 0.7 * size, gapY = 0.18 * size;
                var up = cells.Select(r => System.Math.Max(SymbolAscent * size, r.Max(c => c.Ascent))).ToArray();
                var down = cells.Select(r => System.Math.Max(SymbolDescent * size, r.Max(c => c.Descent))).ToArray();
                var total = up.Sum() + down.Sum() + gapY * (rows - 1);
                var y = Axis * size + total / 2;
                var l = new MathLayout();
                for (var r = 0; r < rows; r++)
                {
                    y -= up[r];
                    double x = 0;
                    for (var c = 0; c < cols; c++)
                    {
                        l.Add(cells[r][c], x + (colWidth[c] - cells[r][c].Width) / 2, y);
                        x += colWidth[c] + gapX;
                    }
                    y -= down[r] + gapY;
                }
                l.Width = colWidth.Sum() + gapX * (cols - 1);
                return Fence(FenceKind.Square, l, size);
            }

            private static MathLayout Circle(double size)
            {
                const int n = 16;
                double r = 0.15 * size, cx = 0.26 * size, cy = Axis * size;
                var l = new MathLayout { Width = 0.52 * size, Ascent = SymbolAscent * size, Descent = SymbolDescent * size };
                for (var i = 0; i < n; i++)
                {
                    double p = 2 * System.Math.PI * i / n, q = 2 * System.Math.PI * (i + 1) / n;
                    l.lines.Add(new PlacedLine(cx + r * System.Math.Cos(p), cy + r * System.Math.Sin(p), cx + r * System.Math.Cos(q), cy + r * System.Math.Sin(q), Line * size));
                }
                return l;
            }
        }

        private MathLayout Pad(double right) { Width += right; return this; }
    }
}
