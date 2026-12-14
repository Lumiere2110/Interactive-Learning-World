using System;
using System.Collections.Generic;

namespace ILW.Learning.Core.Data
{
    /// <summary>
    /// 教材データ JSON → <see cref="LessonDefinition"/>。
    /// 不備は1つ見つけて止まらず、すべて集めて <see cref="LessonDataException"/> にする。
    /// 知らないキーも問題にする（綴り間違いに気づけるように）。
    ///
    /// 形式：
    /// {
    ///   "id": "math.sets.binary-relation", "unit": "...", "title": "...", "summary": "...",
    ///   "goals": ["..."],
    ///   "terms": [{"term": "...", "definition": "..."}],
    ///   "formulas": [{"name": "...", "expression": "...", "meaning": "..."}],
    ///   "sections": [{"heading": "...", "body": "..."}],
    ///   "parameters": {"size": {"label": "...", "help": "...", "choices": {"id": "表示名"}}},
    ///   "texts": {"キー": "文章テンプレート（{名前} に値が入る）"}   … 省略可
    /// }
    /// </summary>
    public static class LessonDefinitionParser
    {
        private static readonly string[] TopKeys = { "id", "unit", "title", "summary", "goals", "terms", "formulas", "sections", "parameters", "texts" };

        public static LessonDefinition Parse(string json, string sourceName)
        {
            JsonValue root;
            try
            {
                root = JsonValue.Parse(json);
            }
            catch (JsonFormatException e)
            {
                throw new LessonDataException(sourceName, new[] { "JSON の書き方が正しくない：" + e.Message });
            }

            var p = new List<string>();
            if (root.Kind != JsonKind.Object)
                throw new LessonDataException(sourceName, new[] { "一番外側はオブジェクト { ... } であること。" });

            UnknownKeys(root, TopKeys, "", p);

            var idText = String(root, "id", "", p);
            var id = default(LessonId);
            if (idText != null && !LessonId.TryParse(idText, out id, out var idError)) p.Add(idError);

            var unit = String(root, "unit", "", p);
            var title = String(root, "title", "", p);
            var summary = String(root, "summary", "", p);

            var goals = new List<string>();
            foreach (var (item, path) in Array(root, "goals", "", p, requireNonEmpty: true))
            {
                if (item.Kind != JsonKind.String || item.AsString.Length == 0) p.Add(path + " は空でない文字列であること。");
                else goals.Add(item.AsString);
            }

            var terms = new List<LessonTerm>();
            foreach (var (item, path) in Array(root, "terms", "", p, requireNonEmpty: false))
                if (Object(item, path, new[] { "term", "definition" }, p))
                {
                    var t = String(item, "term", path, p); var d = String(item, "definition", path, p);
                    if (t != null && d != null) terms.Add(new LessonTerm(t, d));
                }

            var formulas = new List<LessonFormula>();
            foreach (var (item, path) in Array(root, "formulas", "", p, requireNonEmpty: false))
                if (Object(item, path, new[] { "name", "expression", "meaning" }, p))
                {
                    var n = String(item, "name", path, p); var e = String(item, "expression", path, p); var m = String(item, "meaning", path, p);
                    if (n != null && e != null && m != null) formulas.Add(new LessonFormula(n, e, m));
                }

            var sections = new List<LessonSection>();
            foreach (var (item, path) in Array(root, "sections", "", p, requireNonEmpty: false))
                if (Object(item, path, new[] { "heading", "body" }, p))
                {
                    var h = String(item, "heading", path, p); var b = String(item, "body", path, p);
                    if (h != null && b != null) sections.Add(new LessonSection(h, b));
                }

            var parameters = new List<ParameterText>();
            var paramRoot = root["parameters"];
            if (paramRoot == null) p.Add("\"parameters\" が無い（パラメータが無い教材なら {} と書く）。");
            else if (paramRoot.Kind != JsonKind.Object) p.Add("\"parameters\" はオブジェクトであること。");
            else
                foreach (var m in paramRoot.Members)
                {
                    var path = "parameters." + m.Key;
                    if (!Object(m.Value, path, new[] { "label", "help", "choices" }, p)) continue;
                    var label = String(m.Value, "label", path, p);
                    var helpValue = m.Value["help"];
                    string help = null;
                    if (helpValue != null)
                    {
                        if (helpValue.Kind == JsonKind.String) help = helpValue.AsString;
                        else p.Add(path + ".help は文字列であること。");
                    }
                    var choices = new Dictionary<string, string>(StringComparer.Ordinal);
                    var choicesValue = m.Value["choices"];
                    if (choicesValue != null)
                    {
                        if (choicesValue.Kind != JsonKind.Object) p.Add(path + ".choices はオブジェクトであること。");
                        else
                            foreach (var c in choicesValue.Members)
                            {
                                if (c.Value.Kind != JsonKind.String || c.Value.AsString.Length == 0)
                                    p.Add(path + ".choices." + c.Key + " は空でない文字列であること。");
                                else choices.Add(c.Key, c.Value.AsString);
                            }
                    }
                    if (label != null) parameters.Add(new ParameterText(m.Key, label, help, choices));
                }

            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            var textsValue = root["texts"];
            if (textsValue != null)
            {
                if (textsValue.Kind != JsonKind.Object) p.Add("\"texts\" はオブジェクトであること。");
                else
                    foreach (var m in textsValue.Members)
                    {
                        if (m.Value.Kind != JsonKind.String || m.Value.AsString.Trim().Length == 0)
                        {
                            p.Add("texts." + m.Key + " は空でない文字列であること。");
                            continue;
                        }
                        try { TextTemplate.Placeholders(m.Value.AsString); }
                        catch (FormatException e) { p.Add("texts." + m.Key + "：" + e.Message); continue; }
                        texts.Add(m.Key, m.Value.AsString);
                    }
            }

            if (p.Count > 0) throw new LessonDataException(sourceName, p);
            return new LessonDefinition(id, unit, title, summary, goals, terms, formulas, sections, parameters, texts);
        }

        private static string String(JsonValue obj, string key, string path, List<string> p)
        {
            var full = path.Length == 0 ? key : path + "." + key;
            var v = obj[key];
            if (v == null) { p.Add("\"" + full + "\" が無い。"); return null; }
            if (v.Kind != JsonKind.String || v.AsString.Trim().Length == 0) { p.Add("\"" + full + "\" は空でない文字列であること。"); return null; }
            return v.AsString;
        }

        private static IEnumerable<(JsonValue item, string path)> Array(JsonValue obj, string key, string path, List<string> p, bool requireNonEmpty)
        {
            var full = path.Length == 0 ? key : path + "." + key;
            var v = obj[key];
            if (v == null) { p.Add("\"" + full + "\" が無い。"); yield break; }
            if (v.Kind != JsonKind.Array) { p.Add("\"" + full + "\" は配列であること。"); yield break; }
            if (requireNonEmpty && v.Items.Count == 0) p.Add("\"" + full + "\" は1つ以上必要。");
            for (var i = 0; i < v.Items.Count; i++) yield return (v.Items[i], full + "[" + i + "]");
        }

        private static bool Object(JsonValue v, string path, string[] allowed, List<string> p)
        {
            if (v.Kind != JsonKind.Object) { p.Add(path + " はオブジェクトであること。"); return false; }
            UnknownKeys(v, allowed, path, p);
            return true;
        }

        private static void UnknownKeys(JsonValue obj, string[] allowed, string path, List<string> p)
        {
            foreach (var m in obj.Members)
                if (System.Array.IndexOf(allowed, m.Key) < 0)
                    p.Add("\"" + (path.Length == 0 ? m.Key : path + "." + m.Key) + "\" は知らないキー（綴りを確認）。");
        }
    }
}
