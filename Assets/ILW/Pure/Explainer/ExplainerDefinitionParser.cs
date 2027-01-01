using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;

namespace ILW.Explainer
{
    /// <summary>
    /// 解説の教材データ JSON → <see cref="ExplainerDefinition"/>。不備はすべて集めて <see cref="LessonDataException"/> にする（知らないキーも不備）。
    /// {
    ///   "lesson": "math.sets.binary-relation", "title": "...",
    ///   "scenes": [{
    ///     "id": "closure", "title": "...", "state": {"size": "4"},
    ///     "cues": [{"caption": "中継点は {via}", "seconds": 5, "state": {"step": "2"},
    ///               "effects": [{"kind": "highlight", "target": "via", "at": 1, "seconds": 2}]}]
    ///   }]
    /// }
    /// seconds・state・effects・at は省ける。
    /// </summary>
    public static class ExplainerDefinitionParser
    {
        public const double MaxSeconds = 120;

        public static ExplainerDefinition Parse(string json, string source)
        {
            JsonValue root;
            try { root = JsonValue.Parse(json); }
            catch (JsonFormatException e) { throw new LessonDataException(source, new[] { "JSON の書き方が正しくない：" + e.Message }); }

            var p = new List<string>();
            var scenes = new List<ExplainerScene>();
            string title = null;
            var lesson = default(LessonId);
            if (Object(root, "一番外側", p, "lesson", "title", "scenes"))
            {
                var id = Text(root, "lesson", "", p);
                if (id != null && !LessonId.TryParse(id, out lesson, out var error)) p.Add(error);
                title = Text(root, "title", "", p);
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var (s, path) in Items(root, "scenes", "", true, p))
                {
                    if (!Object(s, path, p, "id", "title", "state", "cues")) continue;
                    var sceneId = Text(s, "id", path, p);
                    if (sceneId != null && !ids.Add(sceneId)) p.Add(path + "：場面の id \"" + sceneId + "\" が 2 回ある。");
                    var sceneTitle = Text(s, "title", path, p);
                    var state = State(s, path, p);
                    var cues = Items(s, "cues", path, true, p).Select(c => Cue(c.Item1, c.Item2, p)).Where(c => c != null).ToList();
                    if (sceneId != null && sceneTitle != null) scenes.Add(new ExplainerScene(sceneId, sceneTitle, state, cues));
                }
            }
            if (p.Count > 0) throw new LessonDataException(source, p);
            return new ExplainerDefinition(lesson, title, scenes);
        }

        private static ExplainerCue Cue(JsonValue c, string path, List<string> p)
        {
            if (!Object(c, path, p, "caption", "seconds", "state", "effects")) return null;
            var caption = Text(c, "caption", path, p);
            var seconds = Seconds(c, "seconds", path, false, p);
            var effects = new List<ExplainerEffect>();
            foreach (var (e, ePath) in Items(c, "effects", path, false, p))
            {
                if (!Object(e, ePath, p, "kind", "target", "at", "seconds")) continue;
                var kindText = Text(e, "kind", ePath, p);
                var target = Text(e, "target", ePath, p);
                var at = Seconds(e, "at", ePath, true, p) ?? 0;
                var length = Seconds(e, "seconds", ePath, false, p);
                ExplainerEffectKind kind;
                if (kindText == "highlight") kind = ExplainerEffectKind.Highlight;
                else if (kindText == "reveal") kind = ExplainerEffectKind.Reveal;
                else
                {
                    if (kindText != null) p.Add(ePath + ".kind \"" + kindText + "\" は使えない（highlight か reveal）。");
                    continue;
                }
                if (kind == ExplainerEffectKind.Reveal && length.HasValue) p.Add(ePath + "：reveal に seconds は付けられない（現れたまま）。");
                if (target != null) effects.Add(new ExplainerEffect(kind, target, at, length));
            }
            var state = State(c, path, p);
            return caption == null ? null : new ExplainerCue(caption, seconds, state, effects);
        }

        private static bool Object(JsonValue v, string path, List<string> p, params string[] keys)
        {
            if (v.Kind != JsonKind.Object) { p.Add(path + " はオブジェクト { ... } であること。"); return false; }
            foreach (var m in v.Members)
                if (!keys.Contains(m.Key)) p.Add(path + " の知らないキー \"" + m.Key + "\"（使えるのは " + string.Join("・", keys) + "）。");
            return true;
        }

        private static string Text(JsonValue o, string key, string path, List<string> p)
        {
            var v = o[key];
            if (v != null && v.Kind == JsonKind.String && v.AsString.Trim().Length > 0) return v.AsString;
            p.Add(Join(path, key) + " は空でない文字列であること。");
            return null;
        }

        private static double? Seconds(JsonValue o, string key, string path, bool zero, List<string> p)
        {
            var v = o[key];
            if (v == null) return null;
            if (v.Kind == JsonKind.Number && (v.AsNumber > 0 || zero && v.AsNumber == 0) && v.AsNumber <= MaxSeconds) return v.AsNumber;
            p.Add(Join(path, key) + " は " + (zero ? "0 以上" : "0 より大きく") + "、" + MaxSeconds + " 以下の数（秒）であること。");
            return null;
        }

        private static IReadOnlyDictionary<string, string> State(JsonValue o, string path, List<string> p)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            var v = o["state"];
            if (v == null) return d;
            if (v.Kind != JsonKind.Object) { p.Add(Join(path, "state") + " はオブジェクト { ... } であること。"); return d; }
            foreach (var m in v.Members)
                if (m.Value.Kind == JsonKind.String) d[m.Key] = m.Value.AsString;
                else p.Add(Join(path, "state") + "." + m.Key + " は文字列であること。");
            return d;
        }

        private static IEnumerable<(JsonValue, string)> Items(JsonValue o, string key, string path, bool required, List<string> p)
        {
            var v = o[key];
            var at = Join(path, key);
            if (v == null && !required) yield break;
            if (v == null || v.Kind != JsonKind.Array || required && v.Items.Count == 0)
            {
                p.Add(at + " は" + (required ? " 1 つ以上の" : "") + "配列 [ ... ] であること。");
                yield break;
            }
            for (var i = 0; i < v.Items.Count; i++) yield return (v.Items[i], at + "[" + i + "]");
        }

        private static string Join(string path, string key) => path.Length == 0 ? key : path + "." + key;
    }
}
