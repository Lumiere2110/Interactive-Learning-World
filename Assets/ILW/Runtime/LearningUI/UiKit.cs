using ILW.Visualization.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI
{
    /// <summary>画面の部品をコードで作る小さな道具箱（uGUI）。見た目の値をここに集める。</summary>
    public static class UiKit
    {
        public static readonly Color PanelColor = new Color(0.08f, 0.11f, 0.16f, 0.92f);
        public static readonly Color TextColor = new Color(0.93f, 0.95f, 0.98f);
        public static readonly Color SubTextColor = new Color(0.70f, 0.76f, 0.84f);
        public static readonly Color AccentColor = new Color(0.40f, 0.68f, 1f);
        public static readonly Color WarningColor = new Color(1f, 0.78f, 0.35f);

        /// <summary>
        /// スマホなどの小さい画面か（Game Core が最初に決める。docs/MOBILE_DESIGN.md の M2）。
        /// 小さい画面では、compact で作った画面を <see cref="SmallReference"/> 基準にして文字を大きく出す。
        /// </summary>
        public static bool SmallScreen { get; set; }

        /// <summary>小さい画面の基準：画面がこれより小さければ全体を縮め、どの向きにもこの大きさ以上の場所を使える（Expand）。</summary>
        public static readonly Vector2 SmallReference = new Vector2(1000, 560);

        /// <summary>小さい画面なら small、そうでなければ normal。</summary>
        public static float Pick(float normal, float small) => SmallScreen ? small : normal;
        public static int Pick(int normal, int small) => SmallScreen ? small : normal;
        public static string Pick(string normal, string small) => SmallScreen ? small : normal;

        /// <summary>画面全体の Canvas（1920×1080 基準で拡大縮小）。compact なら、小さい画面では <see cref="SmallReference"/> 基準。</summary>
        public static Canvas CreateCanvas(string name, int sortingOrder, bool compact)
        {
            var c = CreateCanvas(name, sortingOrder);
            if (compact && SmallScreen)
            {
                var scaler = c.GetComponent<CanvasScaler>();
                scaler.referenceResolution = SmallReference;
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            }
            return c;
        }

        /// <summary>画面全体の Canvas（1920×1080 基準で拡大縮小）。</summary>
        public static Canvas CreateCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        public static Image CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var rt = CreateRect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static Text CreateText(string name, Transform parent, string text, int size, Color color,
            TextAnchor alignment, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var rt = CreateRect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Fonts.Default;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = alignment;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            t.supportRichText = true;
            return t;
        }

        // ---- 縦・横に並べる部品（レイアウトグループで自動配置） ----

        public static readonly Color ButtonColor = new Color(0.18f, 0.23f, 0.31f, 1f);
        public static readonly Color ButtonSelectedColor = new Color(0.25f, 0.48f, 0.85f, 1f);
        public static readonly Color SectionColor = new Color(0.40f, 0.68f, 1f);

        /// <summary>子を上から順に並べる列にする。</summary>
        public static VerticalLayoutGroup MakeColumn(RectTransform rt, float spacing = 8f, int padding = 0)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            v.childAlignment = TextAnchor.UpperLeft;
            return v;
        }

        /// <summary>列の中に置く文章（幅に合わせて折り返し、高さは文章に合わせる）。</summary>
        public static Text Label(Transform parent, string name, string text, int size, Color color, TextAnchor alignment = TextAnchor.UpperLeft)
        {
            // スマホでは 18 より小さくしない（列の文章は高さが文章に合わせて伸びるので、大きくしても収まる）
            var t = CreateText(name, parent, text, SmallScreen ? Mathf.Max(size, SmallMinLabel) : size, color, alignment, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        /// <summary>
        /// 日本語の文を折り返して表示する（禁則処理つき：<see cref="KinsokuText"/>）。
        /// </summary>
        public static void SetWrapped(Text t, string text)
        {
            var k = t.GetComponent<KinsokuText>() ?? t.gameObject.AddComponent<KinsokuText>();
            k.SetText(text);
        }

        /// <summary>SetWrapped で表示した文を元の文字に戻して返す（テスト・比較用）。</summary>
        public static string Plain(Text t) => KinsokuText.Plain(t);

        /// <summary>見出し。</summary>
        public static Text Heading(Transform parent, string text) => Label(parent, "Heading", text, 24, SectionColor);

        /// <summary>スマホの列の文章のいちばん小さい文字。</summary>
        public const int SmallMinLabel = 18;
        /// <summary>スマホの教材の欄の中身の幅（欄 560 から余白を引いた幅）。</summary>
        public const float SmallPaneContent = 528f;

        /// <summary>
        /// 選ぶボタンを並べる行。PC は 1 行（高さ height）。スマホは smallColumns 列の升目にする
        /// （1 行に詰めると長い名前の文字が縮みすぎるため。1 つの高さ 42）。
        /// </summary>
        public static RectTransform ChoiceRow(Transform parent, string name, float height, int smallColumns, float spacing = 6f)
        {
            if (!SmallScreen) return Row(parent, name, height, spacing);
            var w = (SmallPaneContent - spacing * (smallColumns - 1)) / smallColumns;
            return (RectTransform)Grid(parent, name, new Vector2(w, 42f), smallColumns, spacing).transform;
        }

        /// <summary>横に並べる行（高さ固定）。</summary>
        public static RectTransform Row(Transform parent, string name, float height, float spacing = 6f)
        {
            var rt = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            // 列の余った高さを吸い込んで伸びないよう、伸び率を 0 にする
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.flexibleHeight = 0f;
            return rt;
        }

        /// <summary>升目に並べる（ボタンの一覧・関係行列など）。</summary>
        public static GridLayoutGroup Grid(Transform parent, string name, Vector2 cellSize, int columns, float spacing = 4f)
        {
            var rt = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var g = rt.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = cellSize;
            g.spacing = new Vector2(spacing, spacing);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = columns;
            g.childAlignment = TextAnchor.UpperLeft;
            return g;
        }

        /// <summary>押せるボタン。name はテストから探すときの名前にもなる。</summary>
        public static Button Button(Transform parent, string name, string label, System.Action onClick, int fontSize = 22)
        {
            var rt = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = ButtonColor;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            b.colors = colors;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            var t = CreateText("Text", rt, label, fontSize, TextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one,
                new Vector2(6, 2), new Vector2(-6, -2));
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 12;
            t.resizeTextMaxSize = fontSize;
            return b;
        }

        /// <summary>
        /// 縦に流せる（ホイール・ドラッグで動かせる）列。中身は返す RectTransform に足す（高さは中身に合わせて伸びる）。
        /// </summary>
        public static RectTransform ScrollColumn(Transform parent, string name, float spacing = 10f)
        {
            var view = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var le = view.gameObject.AddComponent<LayoutElement>();
            le.flexibleHeight = 1f;
            le.minHeight = 120f;
            var mask = view.gameObject.AddComponent<Image>();
            mask.color = new Color(0f, 0f, 0f, 0.01f); // 押せる範囲（ホイールを受ける）。見た目はほぼ透明
            view.gameObject.AddComponent<RectMask2D>();
            var content = CreateRect("Content", view, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            content.pivot = new Vector2(0.5f, 1f);
            MakeColumn(content, spacing, 4);
            var fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
            return content;
        }

        /// <summary>流さない列（高さは中身に合わせる）。外側が流せるとき（スマホの教材の欄）に、流せる列の代わりに使う。</summary>
        public static RectTransform PlainColumn(Transform parent, string name, float spacing = 10f)
        {
            var col = CreateRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            MakeColumn(col, spacing, 4);
            return col;
        }

        /// <summary>列の中に置く固定の高さの部品にする。</summary>
        public static T Height<T>(T c, float height) where T : Component
        {
            var le = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.flexibleHeight = 0f;
            return c;
        }

        public static void SetButtonColor(Button b, Color color) => ((Image)b.targetGraphic).color = color;

        public static void SetButtonText(Button b, string text) => b.GetComponentInChildren<Text>().text = text;

        /// <summary>選ばれている状態の見た目にする。</summary>
        public static void SetSelected(Button b, bool selected) => SetButtonColor(b, selected ? ButtonSelectedColor : ButtonColor);

        /// <summary>選ばれている状態の見た目か。</summary>
        public static bool IsSelected(Button b) => ((Image)b.targetGraphic).color == ButtonSelectedColor;
    }
}
