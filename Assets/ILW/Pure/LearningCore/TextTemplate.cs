using System;
using System.Collections.Generic;
using System.Text;

namespace ILW.Learning.Core
{
    /// <summary>
    /// 教材データの文章テンプレート。{name} の所に値を入れる（{{ と }} は波かっこそのもの）。
    /// 文章を教材データ（JSON）に置き、コードを変えずに直せるようにするための仕組み（設計書 §4.5）。
    /// 名前の打ち間違いを実行中に見逃さないよう、知らない名前・値の無い名前は例外にする。
    /// </summary>
    public static class TextTemplate
    {
        /// <summary>テンプレートに出てくる名前（重複なし・出てきた順）。書き方が正しくなければ FormatException。</summary>
        public static IReadOnlyList<string> Placeholders(string template)
        {
            if (template == null) throw new ArgumentNullException(nameof(template));
            var names = new List<string>();
            Walk(template, name => { if (!names.Contains(name)) names.Add(name); return ""; });
            return names;
        }

        /// <summary>値を入れる。テンプレートの名前に値が無い場合は KeyNotFoundException。</summary>
        public static string Fill(string template, IReadOnlyDictionary<string, string> values)
        {
            if (template == null) throw new ArgumentNullException(nameof(template));
            if (values == null) throw new ArgumentNullException(nameof(values));
            return Walk(template, name =>
            {
                if (!values.TryGetValue(name, out var v))
                    throw new KeyNotFoundException("テンプレート「" + template + "」の {" + name + "} に入れる値が無い。");
                return v ?? "";
            });
        }

        /// <summary>名前と値を交互に並べて渡す簡易版（例：Fill(t, "pair", "(1,2)")）。</summary>
        public static string Fill(string template, params string[] nameValuePairs)
        {
            if (nameValuePairs == null) throw new ArgumentNullException(nameof(nameValuePairs));
            if (nameValuePairs.Length % 2 != 0) throw new ArgumentException("名前と値を交互に並べること。", nameof(nameValuePairs));
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var i = 0; i < nameValuePairs.Length; i += 2) d[nameValuePairs[i]] = nameValuePairs[i + 1];
            return Fill(template, d);
        }

        private static string Walk(string t, Func<string, string> replace)
        {
            var sb = new StringBuilder(t.Length + 16);
            for (var i = 0; i < t.Length; i++)
            {
                var c = t[i];
                if (c == '{')
                {
                    if (i + 1 < t.Length && t[i + 1] == '{') { sb.Append('{'); i++; continue; }
                    var end = t.IndexOf('}', i + 1);
                    if (end < 0) throw new FormatException("「" + t + "」の { が閉じていない（{ そのものは {{ と書く）。");
                    var name = t.Substring(i + 1, end - i - 1);
                    if (!IsName(name)) throw new FormatException("「" + t + "」の {" + name + "} は名前として使えない（英数字と _ だけ）。");
                    sb.Append(replace(name));
                    i = end;
                }
                else if (c == '}')
                {
                    if (i + 1 < t.Length && t[i + 1] == '}') { sb.Append('}'); i++; continue; }
                    throw new FormatException("「" + t + "」に対応する { の無い } がある（} そのものは }} と書く）。");
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static bool IsName(string s)
        {
            if (s.Length == 0) return false;
            foreach (var c in s)
                if (!(c == '_' || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))) return false;
            return true;
        }
    }

    /// <summary>
    /// 教材のコードが使う文章テンプレートの一覧（キーと、使ってよい名前）。
    /// 教材データの読み込み時にこれと照らし合わせ、欠け・打ち間違いをすべて報告する。
    /// </summary>
    public sealed class TextRequirement
    {
        public TextRequirement(string key, params string[] placeholders)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            Placeholders = placeholders ?? new string[0];
        }

        public string Key { get; }
        public IReadOnlyList<string> Placeholders { get; }

        /// <summary>教材データの texts を要求と照らし合わせる。問題の一覧を返す（無ければ空）。</summary>
        public static IReadOnlyList<string> Check(IReadOnlyDictionary<string, string> texts, IEnumerable<TextRequirement> requirements)
        {
            var problems = new List<string>();
            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (var r in requirements)
            {
                known.Add(r.Key);
                if (!texts.TryGetValue(r.Key, out var t)) { problems.Add("文章 \"" + r.Key + "\" が教材データ（texts）に無い。"); continue; }
                IReadOnlyList<string> used;
                try { used = TextTemplate.Placeholders(t); }
                catch (FormatException e) { problems.Add("文章 \"" + r.Key + "\"：" + e.Message); continue; }
                foreach (var name in used)
                    if (!Contains(r.Placeholders, name))
                        problems.Add("文章 \"" + r.Key + "\" の {" + name + "} は使えない（使えるのは " +
                                     (r.Placeholders.Count == 0 ? "無し" : "{" + string.Join("} {", r.Placeholders) + "}") + "）。");
            }
            foreach (var key in texts.Keys)
                if (!known.Contains(key) && !(texts is GuidedTextDictionary guided && guided.UsedByGuide(key))) problems.Add("教材データの文章 \"" + key + "\" はコードで使われていない（綴りを確認）。");
            return problems;
        }

        private static bool Contains(IReadOnlyList<string> list, string s)
        {
            foreach (var x in list) if (x == s) return true;
            return false;
        }
    }
}
