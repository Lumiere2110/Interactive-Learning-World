using System;
using System.Collections.Generic;
using System.Linq;
using ILW.LearningUI;
using ILW.Plots;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ILW.ExperimentUI
{
    /// <summary>グラフの線・目盛り線・印を描く部品（位置は部品の四角の中の 0〜1）。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PlotGraphic : MaskableGraphic
    {
        public readonly struct Line
        {
            public Line(Vector2 a, Vector2 b, Color color, float width) { A = a; B = b; Color = color; Width = width; }
            public readonly Vector2 A, B;
            public readonly Color Color;
            public readonly float Width;
        }

        private readonly List<Line> lines = new List<Line>();
        private readonly List<(Vector2 at, Color color)> dots = new List<(Vector2, Color)>();
        public int LineCount => lines.Count;

        public void Set(IEnumerable<Line> newLines, IEnumerable<(Vector2, Color)> newDots)
        {
            lines.Clear(); lines.AddRange(newLines);
            dots.Clear(); dots.AddRange(newDots);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            Vector2 At(Vector2 p) => new Vector2(r.xMin + p.x * r.width, r.yMin + p.y * r.height);
            foreach (var l in lines)
            {
                Vector2 a = At(l.A), b = At(l.B), d = b - a;
                if (d.sqrMagnitude < 1e-6f) continue;
                d.Normalize();
                var side = new Vector2(-d.y, d.x) * (l.Width / 2f);
                var i = vh.currentVertCount;
                foreach (var p in new[] { a - side, a + side, b + side, b - side }) vh.AddVert(p, l.Color, Vector2.zero);
                vh.AddTriangle(i, i + 1, i + 2);
                vh.AddTriangle(i, i + 2, i + 3);
            }
            foreach (var (at, c) in dots)
            {
                Disc(vh, At(at), 7f, UiKit.PanelColor); // 線と印が重なっても見分けられるように、地の色で縁取る
                Disc(vh, At(at), 5f, c);
            }
        }

        private static void Disc(VertexHelper vh, Vector2 c, float radius, Color color)
        {
            const int n = 16;
            var i = vh.currentVertCount;
            vh.AddVert(c, color, Vector2.zero);
            for (var k = 0; k < n; k++) vh.AddVert(c + new Vector2(Mathf.Cos(k * 2 * Mathf.PI / n), Mathf.Sin(k * 2 * Mathf.PI / n)) * radius, color, Vector2.zero);
            for (var k = 0; k < n; k++) vh.AddTriangle(i, i + 1 + (k + 1) % n, i + 1 + k);
        }
    }

    /// <summary>
    /// 共通のグラフ（ふつうの目盛り・対数の目盛り、線は 3 本まで）。<see cref="PlotData"/> を写すだけで計算はしない。
    /// 指・マウスを置いた所の値を下の行に出す。線の色は、暗い画面で色覚の違いがあっても見分けられる組（検査済み）を順に使い、破線・見出しでも区別する。
    /// </summary>
    public sealed class PlotView : MonoBehaviour, IPointerMoveHandler, IPointerDownHandler, IPointerExitHandler
    {
        public static readonly Color[] SeriesColors = { Rgb(0x3987e5), Rgb(0xd95926), Rgb(0x199e70) };
        private static readonly Color GridColor = new Color(1f, 1f, 1f, 0.10f), AxisColor = new Color(1f, 1f, 1f, 0.38f), CrossColor = new Color(1f, 1f, 1f, 0.55f);
        private const float Left = 70f, Right = 14f, Bottom = 26f, Top = 6f;

        private Text title, legend, yLabel, xLabel, readout;
        private RectTransform area;
        private PlotGraphic graphic, cross;
        private readonly List<Text> labels = new List<Text>();

        public PlotData Data { get; private set; }
        public PlotGraphic Graphic => graphic;
        public string ReadoutText => UiKit.Plain(readout);

        private static Color Rgb(int v) => new Color((v >> 16 & 255) / 255f, (v >> 8 & 255) / 255f, (v & 255) / 255f);

        public static PlotView Create(Transform parent, string name)
        {
            var root = UiKit.PlainColumn(parent, name, 3f);
            var v = root.gameObject.AddComponent<PlotView>();
            v.title = UiKit.Label(root, "PlotTitle", "", 17, UiKit.TextColor);
            v.legend = UiKit.Label(root, "PlotLegend", "", 15, UiKit.SubTextColor);
            v.yLabel = UiKit.Label(root, "PlotY", "", 14, UiKit.SubTextColor);
            var box = UiKit.CreateRect("PlotBox", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.Height(box, UiKit.Pick(190f, 210f));
            v.area = UiKit.CreateRect("PlotArea", box, Vector2.zero, Vector2.one, new Vector2(Left, Bottom), new Vector2(-Right, -Top));
            var back = v.area.gameObject.AddComponent<Image>();
            back.color = new Color(1f, 1f, 1f, 0.03f); // 指・マウスを受ける範囲
            v.graphic = Layer(v.area, "PlotLines");
            v.cross = Layer(v.area, "PlotCross");
            v.xLabel = UiKit.Label(root, "PlotX", "", 14, UiKit.SubTextColor, TextAnchor.UpperRight);
            v.readout = UiKit.Label(root, "PlotReadout", "", 15, UiKit.TextColor);
            return v;
        }

        private static PlotGraphic Layer(Transform parent, string name)
        {
            var g = UiKit.CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<PlotGraphic>();
            g.raycastTarget = false;
            return g;
        }

        public void Show(PlotData d)
        {
            Data = d ?? throw new ArgumentNullException(nameof(d));
            title.text = "";
            UiKit.SetWrapped(title, "<b>" + d.Title + "</b>");
            legend.gameObject.SetActive(d.Series.Count > 1);
            UiKit.SetWrapped(legend, string.Join("　", d.Series.Select((s, i) => "<color=#" + ColorUtility.ToHtmlStringRGB(SeriesColors[i]) + ">" + (s.Dashed ? "- - -" : "━━") + "</color> " + s.Name)));
            UiKit.SetWrapped(yLabel, "↑ " + d.Y.Label);
            UiKit.SetWrapped(xLabel, d.X.Label + " →");

            foreach (var l in labels) { l.gameObject.SetActive(false); Destroy(l.gameObject); }
            labels.Clear();
            var lines = new List<PlotGraphic.Line>();
            foreach (var t in d.X.Ticks())
            {
                var x = (float)d.X.Position(t);
                lines.Add(new PlotGraphic.Line(new Vector2(x, 0), new Vector2(x, 1), GridColor, 1f));
                Tick(PlotAxis.TickText(t), new Vector2(x, 0), new Vector2(-32, -24), new Vector2(32, -4), TextAnchor.UpperCenter);
            }
            foreach (var t in d.Y.Ticks())
            {
                var y = (float)d.Y.Position(t);
                lines.Add(new PlotGraphic.Line(new Vector2(0, y), new Vector2(1, y), t == 0 ? AxisColor : GridColor, t == 0 ? 1.5f : 1f));
                Tick(PlotAxis.TickText(t), new Vector2(0, y), new Vector2(-Left, -10), new Vector2(-6, 10), TextAnchor.MiddleRight);
            }
            lines.Add(new PlotGraphic.Line(Vector2.zero, new Vector2(1, 0), AxisColor, 1.5f));
            lines.Add(new PlotGraphic.Line(Vector2.zero, new Vector2(0, 1), AxisColor, 1.5f));
            for (var i = d.Series.Count - 1; i >= 0; i--) // 1 本目をいちばん上に描く
            {
                var walked = 0f;
                foreach (var (x0, y0, x1, y1) in d.Segments(d.Series[i]))
                {
                    Vector2 a = new Vector2((float)x0, (float)y0), b = new Vector2((float)x1, (float)y1);
                    if (!d.Series[i].Dashed) { lines.Add(new PlotGraphic.Line(a, b, SeriesColors[i], 2.5f)); continue; }
                    // 破線：線の長さにそって、描く・休むを繰り返す
                    const float dash = 0.022f;
                    var len = Vector2.Distance(a, b);
                    for (var at = 0f; at < len;)
                    {
                        var phase = (walked + at) % (2 * dash);
                        var step = Mathf.Min(len - at, (phase < dash ? dash : 2 * dash) - phase + 1e-5f);
                        if (phase < dash) lines.Add(new PlotGraphic.Line(Vector2.Lerp(a, b, at / len), Vector2.Lerp(a, b, (at + step) / len), SeriesColors[i], 2f));
                        at += step;
                    }
                    walked += len;
                }
            }
            var shown = d.Markers.Where(d.Visible).ToList();
            var top = shown.Count == 0 ? null : shown.OrderByDescending(m => At(m).y).First();
            for (var i = 0; i < shown.Count; i++)
            {
                var p = At(shown[i]);
                // 印の名前どうしが重ならないよう、いちばん上の印は上に、ほかは下に書く
                bool right = p.x < 0.6f, up = shown[i] == top ? p.y < 0.85f : p.y < 0.12f;
                var t = Tick(shown[i].Label, p, new Vector2(right ? 9 : -170, up ? 4 : -24), new Vector2(right ? 170 : -9, up ? 24 : -4), right ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
                t.color = UiKit.TextColor;
            }
            graphic.Set(lines, shown.Select(m => (At(m), SeriesColors[m.Series])));
            Leave();
        }

        private Vector2 At(PlotMarker m) => new Vector2((float)Data.X.Position(m.X), (float)Data.Y.Position(m.Y));

        private Text Tick(string text, Vector2 anchor, Vector2 min, Vector2 max, TextAnchor align)
        {
            var t = UiKit.CreateText("PlotLabel", area, text, UiKit.Pick(14, 16), UiKit.SubTextColor, align, anchor, anchor, min, max);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            labels.Add(t);
            return t;
        }

        /// <summary>横の位置 0〜1 の所の値を読む（縦の線と、下の行の文）。</summary>
        public void ReadAt(float position)
        {
            if (Data == null) return;
            var t = Mathf.Clamp01(position);
            var x = Data.X.Log ? Data.X.Min * System.Math.Pow(Data.X.Max / Data.X.Min, t) : Data.X.Min + (Data.X.Max - Data.X.Min) * t;
            var values = Data.Series.Select(s => (Data.Series.Count > 1 ? s.Name + "：" : "") + Read(s, x));
            UiKit.SetWrapped(readout, "横 " + x.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " の所　" + string.Join("　", values));
            cross.Set(new[] { new PlotGraphic.Line(new Vector2(t, 0), new Vector2(t, 1), CrossColor, 1.5f) }, new (Vector2, Color)[0]);
        }

        private static string Read(PlotSeries s, double x)
        {
            for (var i = 0; i + 1 < s.Points.Count; i++)
            {
                var (x0, y0) = s.Points[i];
                var (x1, y1) = s.Points[i + 1];
                if (x < x0 || x > x1 || x1 <= x0) continue;
                var y = y0 + (y1 - y0) * (x - x0) / (x1 - x0);
                return double.IsNaN(y) ? "値なし" : y == 0 ? "0" : y.ToString("G3", System.Globalization.CultureInfo.InvariantCulture).Replace("E+", "×10^").Replace("E-", "×10^-").Replace("^0", "^").Replace("^-0", "^-");
            }
            return "値なし";
        }

        private void Leave()
        {
            cross.Set(new PlotGraphic.Line[0], new (Vector2, Color)[0]);
            UiKit.SetWrapped(readout, "<color=#9AA8BA>グラフを" + (UiKit.SmallScreen ? "押す" : "指す") + "と、その所の値を読める。</color>");
        }

        private void Follow(PointerEventData e)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.enterEventCamera, out var p)) ReadAt((p.x - area.rect.xMin) / area.rect.width);
        }

        public void OnPointerMove(PointerEventData e) => Follow(e);
        public void OnPointerDown(PointerEventData e) => Follow(e);
        public void OnPointerExit(PointerEventData e) { if (!UiKit.SmallScreen && Data != null) Leave(); }
    }
}
