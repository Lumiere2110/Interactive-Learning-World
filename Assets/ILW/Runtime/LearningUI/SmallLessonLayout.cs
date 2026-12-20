using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI
{
    /// <summary>
    /// スマホの教材画面の並べ方（docs/MOBILE_DESIGN.md M3 案 A）。PC では使わない。
    /// 左の欄・右の欄・概要を同じ場所（画面の左側）に重ね、上の 3 つのボタンで 1 つずつ出す。欄の中身は縦に流せる。
    /// 欄の右の空いた所（窓）に 3D の図を映す：カメラの描く範囲（Camera.rect）を窓に合わせ、窓の外は不透明な板で覆う。
    /// 欄の幅は PC と同じ 560（中の表やボタンの大きさを変えずに収める）。
    /// </summary>
    public sealed class SmallLessonLayout : MonoBehaviour
    {
        public enum Pane { Info, Left, Right }

        public const float ColumnWidth = 560f;
        public const float Margin = 8f;
        public const float SwitchHeight = 46f;
        /// <summary>窓の左端（欄の右）。窓の下に置く帯（再生の操作・お知らせ）もここから始める。</summary>
        public const float WindowLeft = ColumnWidth + 2f * Margin;
        public static readonly Color FrameColor = new Color(0.06f, 0.09f, 0.14f, 1f);
        private static readonly string[] PaneNames = { "Info", "Left", "Right" };

        private Canvas canvas;
        private readonly RectTransform[] panels = new RectTransform[3];
        private readonly RectTransform[] contents = new RectTransform[3];
        private readonly Button[] buttons = new Button[3];
        private readonly Image[] frame = new Image[4];
        private RectTransform switchRow, window;
        private bool cameraSet, columnsVisible = true;
        private int signature = -1;

        /// <summary>左の欄の中身を足す所（流せる列の中）。</summary>
        public RectTransform Left => contents[(int)Pane.Left];
        public RectTransform Right => contents[(int)Pane.Right];
        /// <summary>概要の文（見出しの説明。お知らせもここに足す）。</summary>
        public Text InfoText { get; private set; }
        /// <summary>3D の図を映す窓。</summary>
        public RectTransform Window => window;
        /// <summary>今出している欄。</summary>
        public Pane Shown { get; private set; } = Pane.Left;
        /// <summary>選んだ欄（中身が無くて別の欄を出している間も覚えておき、中身ができたら戻す）。</summary>
        public Pane Wanted { get; private set; } = Pane.Left;
        public float Top { get; private set; }
        public float Bottom { get; private set; }
        /// <summary>欄の下の端（ふつうは <see cref="Margin"/>）。</summary>
        public float ColumnBottom { get; private set; } = Margin;
        public Button PaneButton(Pane pane) => buttons[(int)pane];
        public RectTransform PanePanel(Pane pane) => panels[(int)pane];

        /// <param name="top">上の帯（題名・タブ）の高さ。</param>
        /// <param name="bottom">窓の下の帯の高さ（無ければ <see cref="Margin"/>）。</param>
        public static SmallLessonLayout Create(Canvas canvas, float top, float bottom)
        {
            var l = canvas.gameObject.AddComponent<SmallLessonLayout>();
            l.canvas = canvas;
            l.Build();
            l.SetBounds(top, bottom);
            l.Show(Pane.Left);
            return l;
        }

        private void Build()
        {
            var t = canvas.transform;
            window = UiKit.CreateRect("ViewWindow", t, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            switchRow = UiKit.CreateRect("PaneSwitch", t, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);
            var row = switchRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 6;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = true;
            for (var i = 0; i < 3; i++)
            {
                var pane = (Pane)i;
                buttons[i] = UiKit.Button(switchRow, "Pane_" + PaneNames[i], i == 0 ? "概要" : "", () => Show(pane), 20);
                panels[i] = UiKit.CreatePanel("Pane" + PaneNames[i], t, Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero, UiKit.PanelColor).rectTransform;
                contents[i] = UiKit.ScrollColumn(panels[i], "Scroll", 8f);
                contents[i].GetComponent<VerticalLayoutGroup>().padding = new RectOffset(14, 14, 12, 12);
            }
            InfoText = UiKit.Label(contents[0], "Summary", "", 22, UiKit.TextColor);
            // 窓の外を覆う板（いちばん奥。カメラが描かない所に前の絵が残らないように）
            for (var i = 0; i < 4; i++)
            {
                frame[i] = UiKit.CreatePanel("ViewFrame" + i, t, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FrameColor);
                frame[i].transform.SetAsFirstSibling();
            }
        }

        /// <summary>上の帯と窓の下の帯の高さを変える（再生の操作を出す・隠すとき）。</summary>
        public void SetBounds(float top, float bottom, float columnBottom = Margin)
        {
            Top = top;
            Bottom = bottom;
            ColumnBottom = columnBottom;
            Place(switchRow, new Vector2(0, 1), new Vector2(0, 1), new Vector2(Margin, -top - SwitchHeight), new Vector2(Margin + ColumnWidth, -top));
            foreach (var p in panels)
                Place(p, Vector2.zero, new Vector2(0, 1), new Vector2(Margin, columnBottom), new Vector2(Margin + ColumnWidth, -top - SwitchHeight - 6f));
            Place(window, Vector2.zero, Vector2.one, new Vector2(WindowLeft, bottom), new Vector2(-Margin, -top));
            Place(frame[0].rectTransform, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(WindowLeft, 0));
            Place(frame[1].rectTransform, new Vector2(1, 0), Vector2.one, new Vector2(-Margin, 0), Vector2.zero);
            Place(frame[2].rectTransform, new Vector2(0, 1), Vector2.one, new Vector2(WindowLeft, -top), new Vector2(-Margin, 0));
            Place(frame[3].rectTransform, Vector2.zero, new Vector2(1, 0), new Vector2(WindowLeft, 0), new Vector2(-Margin, bottom));
        }

        private static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        /// <summary>欄を 1 つ出す。中身の無い欄なら、中身のある別の欄を出す。</summary>
        public void Show(Pane pane)
        {
            Wanted = pane;
            if (!buttons[(int)pane].gameObject.activeSelf)
                pane = buttons[(int)Pane.Left].gameObject.activeSelf ? Pane.Left : buttons[(int)Pane.Right].gameObject.activeSelf ? Pane.Right : Pane.Info;
            Shown = pane;
            for (var i = 0; i < 3; i++)
            {
                panels[i].gameObject.SetActive(columnsVisible && i == (int)pane);
                UiKit.SetSelected(buttons[i], i == (int)pane);
            }
        }

        /// <summary>欄を全部隠す・また出す（教材画面が無い教材の暫定画面のとき）。</summary>
        public void SetColumnsVisible(bool visible)
        {
            columnsVisible = visible;
            switchRow.gameObject.SetActive(visible);
            Show(Wanted);
        }

        /// <summary>中身を作り直した後：切り替えボタンの名前を欄の最初の見出しにし、中身の無い欄のボタンは隠す。</summary>
        public void Refresh()
        {
            for (var i = 1; i < 3; i++)
            {
                var has = HasContent(contents[i]);
                buttons[i].gameObject.SetActive(has);
                if (has) UiKit.SetButtonText(buttons[i], FirstHeading(contents[i]) ?? (i == 1 ? "欄 1" : "欄 2"));
            }
            signature = Signature();
            Show(Wanted);
        }

        /// <summary>切り替えボタンに出す名前（テスト用）。</summary>
        public string PaneLabel(Pane pane) => buttons[(int)pane].GetComponentInChildren<Text>().text;

        private static bool HasContent(Transform column)
        {
            foreach (Transform c in column) if (c.gameObject.activeSelf) return true;
            return false;
        }

        /// <summary>欄の最初の見出し（「（」より前）。消す途中の部品（隠したもの）は見ない。</summary>
        private static string FirstHeading(Transform column)
        {
            foreach (Transform c in column)
            {
                if (!c.gameObject.activeSelf) continue;
                foreach (var t in c.GetComponentsInChildren<Text>(true))
                {
                    if (t.name != "Heading" || !Alive(t.transform, column) || string.IsNullOrEmpty(t.text)) continue;
                    var s = t.text;
                    var cut = s.IndexOfAny(new[] { '（', '(' });
                    if (cut > 0) s = s.Substring(0, cut);
                    s = s.Trim();
                    return s.Length > 8 ? s.Substring(0, 7) + "…" : s; // ボタンの幅で 20 の文字が 8 字まで
                }
            }
            return null;
        }

        private static bool Alive(Transform t, Transform root)
        {
            for (var p = t; p != null && p != root; p = p.parent) if (!p.gameObject.activeSelf) return false;
            return true;
        }

        private int Signature()
        {
            var n = 0;
            foreach (Transform c in Left) if (c.gameObject.activeSelf) n++;
            var m = 0;
            foreach (Transform c in Right) if (c.gameObject.activeSelf) m++;
            return n * 1000 + m;
        }

        /// <summary>窓の画面の中の範囲（0〜1。カメラの描く範囲にする）。</summary>
        public Rect ScreenRect
        {
            get
            {
                var c = new Vector3[4];
                window.GetWorldCorners(c);
                return Rect.MinMaxRect(c[0].x / Screen.width, c[0].y / Screen.height, c[2].x / Screen.width, c[2].y / Screen.height);
            }
        }

        private void LateUpdate()
        {
            if (Signature() != signature) Refresh();
            var cam = UnityEngine.Camera.main;
            if (cam == null) return;
            if (canvas.enabled && canvas.renderMode == RenderMode.ScreenSpaceOverlay && Screen.width > 0 && Screen.height > 0)
            {
                cam.rect = ScreenRect;
                cameraSet = true;
            }
            else RestoreCamera();
        }

        private void RestoreCamera()
        {
            if (!cameraSet) return;
            cameraSet = false;
            var cam = UnityEngine.Camera.main;
            if (cam != null) cam.rect = new Rect(0f, 0f, 1f, 1f);
        }

        private void OnDisable() => RestoreCamera();
        private void OnDestroy() => RestoreCamera();
    }
}
