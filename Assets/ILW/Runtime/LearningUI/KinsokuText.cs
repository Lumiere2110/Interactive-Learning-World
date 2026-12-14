using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LearningUI
{
    /// <summary>
    /// uGUI の Text に日本語の禁則処理を足す（S8）。
    /// 「。」「、」「）」などが行の頭に来たら、前の行の最後の1文字と一緒に次の行へ送る。
    /// 「（」「「」などが行の終わりに来たら次の行へ送る。
    /// uGUI の Text は半角スペースでしか折り返さないので、半角スペースは改行しない空白（U+00A0）にして表示する。
    /// 元の文（<see cref="Source"/>）は変えず、表示用の文にだけ改行を足す。
    /// </summary>
    [RequireComponent(typeof(Text))]
    public sealed class KinsokuText : MonoBehaviour
    {
        /// <summary>行の頭に来てはいけない文字。</summary>
        public const string NoLineStart = "、。，．,.・：；？！?!）」』】〕〉》］｝)]}’”ーぁぃぅぇぉっゃゅょァィゥェォッャュョ…‥";
        /// <summary>行の終わりに来てはいけない文字。</summary>
        public const string NoLineEnd = "（「『【〔〈《［｛([{‘“";

        private const int MaxPasses = 12;

        private Text text;
        private string source = "";
        private bool dirty;
        private float laidOutWidth = -1f;

        /// <summary>表示している元の文（禁則の改行を足す前、半角スペースのまま）。</summary>
        public string Source => source;

        /// <summary>禁則処理で足した改行の数（テスト用）。</summary>
        public int InsertedBreaks { get; private set; }

        public void SetText(string value)
        {
            if (text == null) text = GetComponent<Text>();
            source = value ?? "";
            text.text = source.Replace(' ', ' ');
            InsertedBreaks = 0;
            dirty = true;
            Apply();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (text != null && !Mathf.Approximately(text.rectTransform.rect.width, laidOutWidth)) dirty = true;
        }

        private void LateUpdate()
        {
            if (dirty) Apply();
        }

        /// <summary>いまの幅で禁則処理をやり直す。幅がまだ決まっていなければ後でやる。</summary>
        public void Apply()
        {
            if (text == null) text = GetComponent<Text>();
            var width = text.rectTransform.rect.width;
            if (width < 10f) return; // レイアウト前。次のフレームでやる
            dirty = false;
            laidOutWidth = width;

            var shown = source.Replace(' ', ' ');
            InsertedBreaks = 0;
            for (var pass = 0; pass < MaxPasses; pass++)
            {
                var at = FindBreak(shown, width);
                if (at < 0) break;
                shown = shown.Insert(at, "\n");
                InsertedBreaks++;
            }
            text.text = shown;
        }

        /// <summary>改行を入れるべき位置（元の文字列の位置）。無ければ -1。</summary>
        private int FindBreak(string raw, float width)
        {
            var visibleToRaw = VisibleMap(raw, text.supportRichText);
            var settings = text.GetGenerationSettings(new Vector2(width, 100000f));
            var gen = new TextGenerator(raw.Length + 16); // レイアウト用のキャッシュは乱さない
            gen.Populate(raw, settings);
            var lines = new List<UILineInfo>();
            gen.GetLines(lines);
            // Unity の版によって、行の先頭位置がタグを含む位置か含まない位置かが違うので、文字数で見分ける
            var indexIsRaw = gen.characterCount >= raw.Length;
            for (var i = 1; i < lines.Count; i++)
            {
                var start = ToRaw(lines[i].startCharIdx, indexIsRaw, visibleToRaw);
                if (start <= 0 || start >= raw.Length) continue;
                if (raw[start - 1] == '\n') continue; // もともとの改行
                var prevVisible = PreviousVisible(raw, start, visibleToRaw);
                if (prevVisible < 0) continue;
                // 行の頭に来てはいけない文字 → 前の行の最後の文字ごと送る
                if (NoLineStart.IndexOf(raw[start]) >= 0)
                {
                    // 送る文字自体も行の頭に来てはいけない文字（例：「）、」の「）」）なら、さらに前から送る
                    var lineStart = ToRaw(lines[i - 1].startCharIdx, indexIsRaw, visibleToRaw);
                    var cut = prevVisible;
                    while (cut > lineStart && NoLineStart.IndexOf(raw[cut]) >= 0)
                        cut = PreviousVisible(raw, cut, visibleToRaw);
                    if (cut > lineStart) return cut;
                }
                // 行の終わりに来てはいけない文字 → その文字から送る
                if (NoLineEnd.IndexOf(raw[prevVisible]) >= 0)
                {
                    var lineStart = ToRaw(lines[i - 1].startCharIdx, indexIsRaw, visibleToRaw);
                    if (prevVisible > lineStart) return prevVisible;
                }
            }
            return -1;
        }

        private static int ToRaw(int index, bool indexIsRaw, List<int> visibleToRaw)
        {
            if (indexIsRaw) return index;
            if (index < 0) return -1;
            return index < visibleToRaw.Count ? visibleToRaw[index] : int.MaxValue;
        }

        private static int PreviousVisible(string raw, int rawIndex, List<int> visibleToRaw)
        {
            for (var v = visibleToRaw.Count - 1; v >= 0; v--)
                if (visibleToRaw[v] < rawIndex) return visibleToRaw[v];
            return -1;
        }

        /// <summary>見える文字の番号 → 元の文字列の位置（リッチテキストのタグを飛ばす）。</summary>
        private static List<int> VisibleMap(string raw, bool richText)
        {
            var map = new List<int>(raw.Length);
            for (var i = 0; i < raw.Length; i++)
            {
                if (richText && raw[i] == '<')
                {
                    var close = raw.IndexOf('>', i);
                    if (close > i && LooksLikeTag(raw, i, close)) { i = close; continue; }
                }
                map.Add(i);
            }
            return map;
        }

        private static readonly string[] Tags = { "b", "/b", "i", "/i", "color", "/color", "size", "/size", "material", "/material", "quad" };

        private static bool LooksLikeTag(string raw, int open, int close)
        {
            var inner = raw.Substring(open + 1, close - open - 1);
            var name = inner.Split('=')[0];
            foreach (var t in Tags) if (name == t) return true;
            return false;
        }

        /// <summary>表示用の文から元の文に戻す（テスト・比較用）。</summary>
        public static string Plain(Text t)
        {
            var k = t.GetComponent<KinsokuText>();
            if (k != null) return k.Source;
            var sb = new StringBuilder(t.text);
            sb.Replace(' ', ' ');
            return sb.ToString();
        }
    }
}
