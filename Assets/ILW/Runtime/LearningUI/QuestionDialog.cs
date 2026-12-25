using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI
{
    /// <summary>
    /// 「AI に質問する文を作る」画面（共通部品）：聞くことを選ぶと文を作って見せ、コピーする。AI とは通信しない。
    /// ボタンの名前：Ask_topic_名前・Ask_copy・Ask_close。
    /// </summary>
    public sealed class QuestionDialog
    {
        public const string Note = "ゲームは AI と通信しません。コピーして、自分が使っている AI に貼ってください。AI の答えは間違うことがあります。";

        private readonly RectTransform root, topicRow;
        private readonly Text body, status;
        private readonly ScrollRect scroll;
        private readonly Dictionary<string, Button> buttons = new Dictionary<string, Button>();
        private Func<string, string> build;

        public QuestionDialog(Transform canvas)
        {
            root = UiKit.CreatePanel("QuestionDialog", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.65f)).rectTransform;
            var mx = UiKit.Pick(360f, 60f);
            var my = UiKit.Pick(110f, 12f);
            var box = UiKit.CreatePanel("Box", root, Vector2.zero, Vector2.one, new Vector2(mx, my), new Vector2(-mx, -my), new Color(0.11f, 0.15f, 0.22f, 1f)).rectTransform;
            var col = UiKit.MakeColumn(box, UiKit.Pick(12f, 6f), UiKit.Pick(28, 12));
            col.childForceExpandHeight = false;
            UiKit.Heading(box, "AI に質問する文を作る");
            UiKit.SetWrapped(UiKit.Label(box, "Ask_note", "", 17, UiKit.SubTextColor), Note);
            topicRow = UiKit.Row(box, "Ask_topics", UiKit.Pick(44f, 42f));
            var content = UiKit.ScrollColumn(box, "Ask_scroll");
            scroll = content.GetComponentInParent<ScrollRect>(true);
            body = UiKit.Label(content, "Ask_text", "", 18, UiKit.TextColor);
            body.supportRichText = false;
            status = UiKit.Label(box, "Ask_status", "", 18, UiKit.WarningColor);
            var actions = UiKit.Row(box, "Ask_actions", UiKit.Pick(50f, 44f), 12f);
            UiKit.SetSelected(UiKit.Button(actions, "Ask_copy", "この文をコピーする", Copy, 22), true);
            UiKit.Button(actions, "Ask_close", "閉じる", Close, 22);
            root.gameObject.SetActive(false);
        }

        public bool IsOpen => root != null && root.gameObject.activeSelf;
        public string Text { get; private set; } = "";
        public string Topic { get; private set; }
        public string StatusText => status.text;

        /// <summary>出す。topics は（名前, ボタンの文字）、build は名前から文を作る。</summary>
        public void Open(IReadOnlyList<(string id, string label)> topics, string first, Func<string, string> build)
        {
            this.build = build ?? throw new ArgumentNullException(nameof(build));
            foreach (var b in buttons.Values) { b.gameObject.SetActive(false); UnityEngine.Object.Destroy(b.gameObject); }
            buttons.Clear();
            foreach (var (id, label) in topics)
            {
                var captured = id;
                buttons[id] = UiKit.Button(topicRow, "Ask_topic_" + id, label, () => Select(captured), 19);
            }
            topicRow.gameObject.SetActive(topics.Count > 1);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Select(topics.Any(t => t.id == first) ? first : topics[0].id);
        }

        public void Select(string topic)
        {
            Topic = topic;
            Text = build(topic);
            body.text = Text.Replace(' ', '\u00A0'); // 半角スペースで早く改行しないように（コピーする文は元のまま）
            status.text = "";
            foreach (var kv in buttons) UiKit.SetSelected(kv.Value, kv.Key == topic);
            scroll.verticalNormalizedPosition = 1f;
        }

        public void Copy() => TextClipboard.Copy(Text, ok =>
        {
            if (status == null) return; // 写し終わる前に画面が無くなった
            status.text = ok ? "コピーしました。AI の入力欄に貼り付けてください。" : "自動でコピーできませんでした。出てきた枠の文を選んでコピーしてください。";
        });

        public void Close() => root.gameObject.SetActive(false);
    }
}
