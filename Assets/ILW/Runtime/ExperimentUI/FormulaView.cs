using System.Collections.Generic;
using System.Linq;
using ILW.Formulas;
using ILW.LearningUI;
using ILW.Visualization.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.ExperimentUI
{
    /// <summary>
    /// 数式を画面に出す部品（分数・上付き・下付き・根号・Σ・行列など）。並べ方は純 C# の <see cref="MathLayout"/> が決め、
    /// ここでは文字と線を置くだけ。幅に合わせて折り返し、高さは中身に合わせる。
    /// </summary>
    public sealed class FormulaView : MonoBehaviour
    {
        /// <summary>同梱フォントの文字の幅。</summary>
        private sealed class FontWidths : IGlyphWidths
        {
            private const int Sample = 64;
            private readonly Dictionary<char, double> cache = new Dictionary<char, double>();

            public double Width(string text)
            {
                double w = 0;
                foreach (var c in text)
                {
                    if (!cache.TryGetValue(c, out var x))
                    {
                        Fonts.Default.RequestCharactersInTexture(c.ToString(), Sample);
                        x = Fonts.Default.GetCharacterInfo(c, out var info, Sample) ? info.advance / (double)Sample : 1.0;
                        cache[c] = x;
                    }
                    w += x;
                }
                return w;
            }
        }

        private static readonly FontWidths Widths = new FontWidths();
        private readonly List<Text> texts = new List<Text>();
        private MathNode node;
        private PlotGraphic strokes;
        private LayoutElement element;
        private float laidOut = -1f, laidOutScale = 1f;
        private int size;
        private Color color;

        /// <summary>いまの並べ方（まだ幅が決まっていなければ null）。</summary>
        public MathLayout Layout { get; private set; }
        public string Plain => node.ToPlain();

        public static FormulaView Create(Transform parent, string name, string source, int size, Color color)
        {
            var rt = UiKit.CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var v = rt.gameObject.AddComponent<FormulaView>();
            v.element = rt.gameObject.AddComponent<LayoutElement>();
            v.element.flexibleHeight = 0f;
            v.element.preferredHeight = size * 1.5f;
            v.node = MathParser.Parse(source);
            v.size = UiKit.SmallScreen ? Mathf.Max(size, UiKit.SmallMinLabel) : size;
            v.color = color;
            v.strokes = UiKit.CreateRect("Strokes", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<PlotGraphic>();
            v.strokes.raycastTarget = false;
            return v;
        }

        private void LateUpdate()
        {
            var width = ((RectTransform)transform).rect.width;
            var canvas = strokes.canvas;
            var scale = canvas == null || canvas.scaleFactor <= 0f ? 1f : canvas.scaleFactor;
            if (width > 10f && (!Mathf.Approximately(width, laidOut) || !Mathf.Approximately(scale, laidOutScale))) Arrange(width, scale);
        }

        private void Arrange(float width, float scale)
        {
            laidOut = width;
            laidOutScale = scale;
            // 画面の点 1 つ分より細い線は、場所によって消える。縮めて映す小さい画面でも 1.4 点分より太くする
            var thinnest = Mathf.Max(1.2f, 1.4f / scale);
            Layout = MathLayout.Fit(node, size, width, Widths);
            const float pad = 3f;
            var height = (float)Layout.Height + pad * 2f;
            element.preferredHeight = height;
            var top = -(float)Layout.Ascent - pad; // 1 行目の基準線の位置（上端から）
            for (var i = 0; i < Layout.Texts.Count; i++)
            {
                if (i == texts.Count) texts.Add(UiKit.CreateText("Glyph", transform, "", size, color, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero));
                var p = Layout.Texts[i];
                var t = texts[i];
                t.gameObject.SetActive(true);
                t.text = p.Text;
                t.fontSize = Mathf.Max(1, Mathf.RoundToInt((float)p.Size));
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                var rt = t.rectTransform;
                rt.pivot = new Vector2(0, 1);
                // uGUI の文字は、枠の上端から「フォントの上の高さ」だけ下が基準線になる
                var ascent = Fonts.Default.ascent / (float)Fonts.Default.fontSize * t.fontSize;
                rt.anchoredPosition = new Vector2((float)p.X, top + (float)p.Y + ascent);
                rt.sizeDelta = new Vector2((float)p.Width + 4f, t.fontSize * 1.5f);
            }
            for (var i = Layout.Texts.Count; i < texts.Count; i++) texts[i].gameObject.SetActive(false);
            Vector2 At(double x, double y) => new Vector2((float)x / width, 1f + (top + (float)y) / height);
            strokes.Set(Layout.Lines.Select(l => new PlotGraphic.Line(At(l.X0, l.Y0), At(l.X1, l.Y1), color, Mathf.Max(thinnest, (float)l.Thickness))), new (Vector2, Color)[0]);
        }
    }
}
