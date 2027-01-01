using System.Collections.Generic;
using System.Linq;
using ILW.Explainer;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI.Explainers
{
    /// <summary>既定の字幕と操作の画面。上に題名と閉じる、下に字幕・時刻・場面・操作。間に 3D の図を映す。</summary>
    public sealed class DefaultExplainerView : IExplainerView
    {
        private static readonly Color FrameColor = new Color(0.06f, 0.09f, 0.14f, 1f);

        private ExplainerViewContext context;
        private ExplainerSnapshot shown;
        private Text sceneTitle, caption;
        private Slider slider;
        private Button previous, play, next, repeat, speed;
        private readonly List<Button> scenes = new List<Button>();

        public RectTransform StageArea { get; private set; }
        public string CaptionText => caption.text;
        public string SceneTitleText => sceneTitle.text;
        public Slider TimeSlider => slider;

        public void Build(ExplainerViewContext ctx)
        {
            context = ctx;
            shown = ctx.Initial;
            var root = ctx.Root;
            var top = UiKit.Pick(72f, 52f);
            var bottom = UiKit.Pick(296f, 232f);
            StageArea = UiKit.CreateRect("StageArea", root, Vector2.zero, Vector2.one, new Vector2(0, bottom), new Vector2(0, -top));

            var bar = UiKit.CreatePanel("TopBar", root, new Vector2(0, 1), Vector2.one, new Vector2(0, -top), Vector2.zero, FrameColor).transform;
            UiKit.CreatePanel("Accent", bar, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 3), UiKit.AccentColor);
            sceneTitle = UiKit.CreateText("SceneTitle", bar, "", UiKit.Pick(30, 24), UiKit.TextColor, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(24, 4), new Vector2(-190, -4));
            var close = UiKit.CreateRect("CloseBox", bar, new Vector2(1, 0), Vector2.one, new Vector2(-178, 8), new Vector2(-10, -8));
            UiKit.Button(close, "ExplainerClose", "解説を閉じる", () => context.Close(), 20);

            var panel = UiKit.CreatePanel("BottomPanel", root, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, bottom), FrameColor).rectTransform;
            var side = UiKit.Pick(240f, 14f);
            var captionHeight = UiKit.Pick(110f, 84f);
            caption = UiKit.CreateText("Caption", panel, "", UiKit.Pick(30, 22), UiKit.TextColor, TextAnchor.MiddleCenter,
                new Vector2(0, 1), Vector2.one, new Vector2(side, -captionHeight - 4), new Vector2(-side, -4));
            caption.horizontalOverflow = HorizontalWrapMode.Wrap;
            BuildSlider(UiKit.CreateRect("TimeBox", panel, new Vector2(0, 1), Vector2.one,
                new Vector2(side, -captionHeight - 32), new Vector2(-side, -captionHeight - 8)));

            var rows = UiKit.CreateRect("Rows", panel, Vector2.zero, Vector2.one, new Vector2(side, 24), new Vector2(-side, -captionHeight - 38));
            var column = rows.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = 6;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = column.childForceExpandHeight = true;
            var sceneRow = UiKit.Row(rows, "SceneRow", 40);
            for (var i = 0; i < ctx.Initial.SceneTitles.Count; i++)
            {
                var scene = i;
                scenes.Add(UiKit.Button(sceneRow, "ExplainerScene_" + i, ctx.Initial.SceneTitles[i], () => context.Controls.GoToScene(scene), 20));
            }
            var row = UiKit.Row(rows, "ControlRow", 40);
            previous = UiKit.Button(row, "ExplainerPrevious", "前へ", () => context.Controls.Previous(), 20);
            play = UiKit.Button(row, "ExplainerPlay", "", () =>
            {
                if (shown.Status == ExplainerStatus.Playing) context.Controls.Pause();
                else context.Controls.Play();
            }, 20);
            next = UiKit.Button(row, "ExplainerNext", "次へ", () => context.Controls.Next(), 20);
            repeat = UiKit.Button(row, "ExplainerRepeat", "", () => context.Controls.SetRepeat(
                shown.Repeat == ExplainerRepeat.None ? ExplainerRepeat.Scene : shown.Repeat == ExplainerRepeat.Scene ? ExplainerRepeat.All : ExplainerRepeat.None), 20);
            speed = UiKit.Button(row, "ExplainerSpeed", "", () =>
            {
                var all = ExplainerPlayer.Speeds;
                context.Controls.SetSpeed(all[(all.ToList().IndexOf(shown.Speed) + 1) % all.Count]);
            }, 20);
            Render(shown);
        }

        private void BuildSlider(RectTransform box)
        {
            // 押せる範囲は帯より広くする
            var hit = box.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0.01f);
            UiKit.CreatePanel("Track", box, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -4), new Vector2(0, 4), UiKit.ButtonColor);
            var area = UiKit.CreateRect("FillArea", box, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -4), new Vector2(0, 4));
            var fill = UiKit.CreatePanel("Fill", area, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UiKit.AccentColor);
            slider = box.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.targetGraphic = fill;
            slider.minValue = 0f;
            slider.maxValue = (float)context.Initial.Duration;
            slider.onValueChanged.AddListener(v => context.Controls.Seek(v));
        }

        public void Render(ExplainerSnapshot s)
        {
            shown = s;
            Set(sceneTitle, s.Title + "　" + (s.Scene + 1) + "/" + s.SceneTitles.Count + "　" + s.SceneTitle);
            Set(caption, s.Caption);
            slider.SetValueWithoutNotify((float)s.Position);
            previous.interactable = s.CanPrevious;
            next.interactable = s.CanNext;
            for (var i = 0; i < scenes.Count; i++) UiKit.SetSelected(scenes[i], i == s.Scene);
            Set(play, s.Status == ExplainerStatus.Playing ? "一時停止" : s.Status == ExplainerStatus.Finished ? "最初から再生" : "再生");
            Set(repeat, "繰り返し：" + (s.Repeat == ExplainerRepeat.None ? "なし" : s.Repeat == ExplainerRepeat.Scene ? "この場面" : "全体"));
            Set(speed, "速さ：" + s.Speed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " 倍");
        }

        // 毎フレーム来るので、変わったときだけ書き換える（文字の組み直しを避ける）
        private static void Set(Text t, string text) { if (t.text != text) t.text = text; }
        private static void Set(Button b, string text) => Set(b.GetComponentInChildren<Text>(), text);

        public void Dispose() { }
    }
}
