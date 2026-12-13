using System.Linq;
using System.Text;
using ILW.Learning.Core;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI
{
    /// <summary>
    /// 教材画面（S5 時点の暫定版）。教材データの題名・要約・学習目標と、スナップショットのお知らせ（未実装の明示）を出す。
    /// パラメータ操作・3D 表示・数式・解説は S6 で作る。この画面は教材の中身に依存せず、LessonSession だけを見る。
    /// </summary>
    public sealed class LessonPanel : MonoBehaviour
    {
        private Canvas canvas;
        private Text title;
        private Text body;
        private LessonSession session;

        public bool IsOpen => canvas != null && canvas.enabled;
        /// <summary>いま表示している本文（テスト用）。</summary>
        public string BodyText => body != null ? body.text : "";
        public string TitleText => title != null ? title.text : "";

        public static LessonPanel Create()
        {
            var canvas = UiKit.CreateCanvas("LessonPanel", 20);
            var panel = canvas.gameObject.AddComponent<LessonPanel>();
            panel.canvas = canvas;
            panel.Build();
            canvas.enabled = false;
            return panel;
        }

        private void Build()
        {
            var t = canvas.transform;
            UiKit.CreatePanel("Dim", t, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.35f));
            var card = UiKit.CreatePanel("Card", t, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-620, -400), new Vector2(620, 400), UiKit.PanelColor).transform;
            UiKit.CreatePanel("Accent", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -8), Vector2.zero, UiKit.AccentColor);
            title = UiKit.CreateText("Title", card, "", 44, UiKit.TextColor, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(48, -100), new Vector2(-48, -28));
            body = UiKit.CreateText("Body", card, "", 26, UiKit.TextColor, TextAnchor.UpperLeft,
                new Vector2(0, 0), new Vector2(1, 1), new Vector2(48, 80), new Vector2(-48, -112));
            body.lineSpacing = 1.15f;
            UiKit.CreateText("Footer", card, "[Esc] 閉じる", 24, UiKit.SubTextColor, TextAnchor.LowerRight,
                new Vector2(0, 0), new Vector2(1, 0), new Vector2(48, 24), new Vector2(-48, 70));
        }

        public void Open(LessonSession lessonSession)
        {
            session = lessonSession;
            session.SnapshotChanged += Render;
            canvas.enabled = true;
            Render(session.Snapshot);
        }

        public void Close()
        {
            if (session != null && !session.IsEnded) session.SnapshotChanged -= Render;
            session = null;
            canvas.enabled = false;
        }

        private void Render(LessonSnapshot snapshot)
        {
            var d = session.Definition;
            title.text = d.Title;
            var sb = new StringBuilder();
            sb.AppendLine(d.Summary);
            sb.AppendLine();
            sb.AppendLine("<color=#66AEFF>学習目標</color>");
            foreach (var g in d.Goals) sb.AppendLine("・" + g);
            sb.AppendLine();
            sb.AppendLine("<color=#66AEFF>この教材でできること（パラメータ）</color>");
            foreach (var spec in session.Parameters)
            {
                d.Parameters.TryGetValue(spec.Id, out var text);
                sb.AppendLine("・" + (text != null ? text.Label + "：" + text.Help : spec.Id));
            }
            sb.AppendLine();
            sb.AppendLine("<color=#FFC759>開発中のお知らせ</color>");
            sb.AppendLine("・パラメータを操作する画面と 3D 表示・数式の表示は次の段階（S6）で作る。");
            foreach (var diag in snapshot.Diagnostics.Where(x => x.Level != DiagnosticLevel.Info))
                sb.AppendLine("・" + diag.Message);
            body.text = sb.ToString();
        }
    }
}
