using System.Collections.Generic;
using ILW.LearningUI;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.Game
{
    /// <summary>
    /// 探索中の画面表示：照準・調べる案内・操作説明・問題の警告・左下のリポジトリ名。
    /// </summary>
    public sealed class GameHud : MonoBehaviour
    {
        public const string RepositoryName = "Interactive-Learning-World";

        private Canvas canvas;
        private Text prompt;
        private Image promptBack;
        private Image crosshair;
        private Text help;
        private Text warnings;
        private Text hint;
        private Text notice;
        private float noticeUntil;

        public string PromptText => prompt.text;
        public bool PromptVisible => promptBack.enabled;

        public static GameHud Create()
        {
            var canvas = UiKit.CreateCanvas("Hud", 10, true);
            var hud = canvas.gameObject.AddComponent<GameHud>();
            hud.canvas = canvas;
            hud.Build();
            return hud;
        }

        private void Build()
        {
            var t = canvas.transform;
            var c = new Vector2(0.5f, 0.5f);
            crosshair = UiKit.CreatePanel("Crosshair", t, c, c, new Vector2(-4, -4), new Vector2(4, 4), new Color(1, 1, 1, 0.85f));

            promptBack = UiKit.CreatePanel("PromptBack", t, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(UiKit.Pick(-360, -280), 170), new Vector2(UiKit.Pick(360, 280), UiKit.Pick(236, 256)), UiKit.PanelColor); // スマホは右下のボタンに重ならない幅（文は 2 行まで入る）
            prompt = UiKit.CreateText("Prompt", promptBack.transform, "", UiKit.Pick(30, 24), UiKit.TextColor, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            SetPrompt(null);

            help = UiKit.CreateText("Help", t,
                "WASD：移動　Shift：走る　マウス：視点　Space：ジャンプ　V：一人称／三人称　E：調べる　G：ゲームパッド　Esc：メニュー", 22, UiKit.SubTextColor,
                TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-1560, 16), new Vector2(-24, 56));
            var helpShadow = help.gameObject.AddComponent<Shadow>();
            helpShadow.effectColor = new Color(0f, 0f, 0f, 0.6f);

            hint = UiKit.CreateText("Hint", t, "", 26, UiKit.TextColor, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(UiKit.Pick(-600, -480), -120), new Vector2(UiKit.Pick(600, 480), -70));
            hint.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.7f);
            notice = UiKit.CreateText("Notice", t, "", 26, UiKit.WarningColor, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(UiKit.Pick(-600, -480), 250), new Vector2(UiKit.Pick(600, 480), 300));
            notice.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);

            warnings = UiKit.CreateText("Warnings", t, "", 22, UiKit.WarningColor, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -400), new Vector2(UiKit.Pick(1100, 900), -20));

            // どのアプリ・サイトにも左下に小さくリポジトリ名を出す（作品の共通ルール）。
            // 教材の画面（並び順 20）より手前に出すため、専用の画面（並び順 30）に置く
            badgeCanvas = UiKit.CreateCanvas("RepoNameBadgeCanvas", 30);
            var badge = UiKit.CreatePanel("RepoNameBadge", badgeCanvas.transform, Vector2.zero, Vector2.zero, new Vector2(8, 8), new Vector2(256, 34),
                new Color(0f, 0f, 0f, 0.45f));
            UiKit.CreateText("Text", badge.transform, RepositoryName, 16, new Color(1, 1, 1, 0.8f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        private Canvas badgeCanvas;

        private void OnDestroy()
        {
            if (badgeCanvas != null) Destroy(badgeCanvas.gameObject);
        }

        private bool touchMode;
        public const string TouchHelp = "左側：移動　右側をなぞる：視点"; // ボタンには名前が書いてあるので、説明は指の操作だけ

        /// <summary>スマホのとき：操作の説明と「調べる」の案内をタッチの言い方にする。</summary>
        public void SetTouchMode(bool on)
        {
            touchMode = on;
            if (!on) return;
            help.text = TouchHelp;
            // 右下はタッチのボタンがあるので、操作の説明は左上に出す
            var rt = help.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.offsetMin = new Vector2(16, -44);
            rt.offsetMax = new Vector2(600, -10);
            help.alignment = TextAnchor.UpperLeft;
            help.fontSize = 20;
        }

        public string HelpText => help.text;

        /// <summary>調べられるものの案内。null で隠す。</summary>
        public void SetPrompt(string text)
        {
            var show = !string.IsNullOrEmpty(text);
            var next = show ? (touchMode ? "<color=#66AEFF>[調べる]</color>  " : "<color=#66AEFF>[E]</color>  ") + text : "";
            if (prompt.text == next && promptBack.enabled == show) return; // 同じなら書き換えない
            promptBack.enabled = show;
            prompt.enabled = show;
            prompt.text = next;
        }

        /// <summary>画面上部の短い案内（Web 版の「クリックで視点」など）。null で隠す。</summary>
        public void SetHint(string text) => hint.text = text ?? "";
        public string HintText => hint.text;

        /// <summary>短いお知らせ（seconds 秒で消える）。</summary>
        public void ShowNotice(string text, float seconds = 2.5f)
        {
            notice.text = text ?? "";
            noticeUntil = Time.unscaledTime + seconds;
        }

        public string NoticeText => notice.text;

        private void Update()
        {
            if (notice.text.Length > 0 && Time.unscaledTime > noticeUntil) notice.text = "";
        }

        public void SetExploringVisible(bool visible)
        {
            crosshair.enabled = visible;
            help.enabled = visible;
            if (!visible) SetPrompt(null);
        }

        /// <summary>教材データとコードの食い違いなど、遊ぶ人にも開発者にも見える形で出す。</summary>
        public void SetWarnings(IReadOnlyList<string> problems)
        {
            warnings.text = problems == null || problems.Count == 0 ? "" : "⚠ " + string.Join("\n⚠ ", problems);
        }
    }
}
