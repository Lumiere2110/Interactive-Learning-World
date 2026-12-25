using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ILW.Learning.Core.Data;
using ILW.Save;

namespace ILW.Study
{
    /// <summary>
    /// 学習の履歴 ⇄ JSON。形式：
    /// {
    ///   "format": 1,
    ///   "app": "ILW study log",
    ///   "events": [ {"at": "2026-12-25T15:02:03+09:00", "lesson": "…", "kind": "exercise", "item": "flux", "correct": false, "mistake": "…", "hints": 1} ],
    ///   "days": [ {"date": "2026-11-20", "lesson": "…", "kind": "exercise", "item": "flux", "attempts": 4, "correct": 3, "clean": 2, "hints": 1, "mistakes": {"…": 1}} ]
    /// }
    /// 読み込みの不備は 1 つで止まらずすべて集め、<see cref="SaveDataException"/> にする。
    /// </summary>
    public static class StudySerializer
    {
        public const int Format = 1;
        public const string App = "ILW study log";
        private const string AtFormat = "yyyy-MM-dd'T'HH:mm:sszzz", DateFormat = "yyyy-MM-dd";

        public static string ToJson(StudyLog log)
        {
            if (log == null) throw new ArgumentNullException(nameof(log));
            var sb = new StringBuilder("{\n  \"format\": ").Append(Format).Append(",\n  \"app\": ").Append(Q(App)).Append(",\n  \"events\": [");
            sb.Append(string.Join(",", log.Events.Select(e => "\n    {\"at\": " + Q(e.At.ToString(AtFormat, CultureInfo.InvariantCulture)) + ", " + Key(e.Key)
                + ", \"correct\": " + (e.Correct ? "true" : "false") + (e.Mistake == null ? "" : ", \"mistake\": " + Q(e.Mistake)) + (e.Hints == 0 ? "" : ", \"hints\": " + e.Hints) + "}")));
            sb.Append("\n  ],\n  \"days\": [");
            sb.Append(string.Join(",", log.Days.Select(d => "\n    {\"date\": " + Q(d.Date.ToString(DateFormat, CultureInfo.InvariantCulture)) + ", " + Key(d.Key)
                + ", \"attempts\": " + d.Attempts + ", \"correct\": " + d.Correct + ", \"clean\": " + d.Clean + ", \"hints\": " + d.Hints
                + (d.Mistakes.Count == 0 ? "" : ", \"mistakes\": {" + string.Join(", ", d.Mistakes.OrderBy(m => m.Key, StringComparer.Ordinal).Select(m => Q(m.Key) + ": " + m.Value)) + "}") + "}")));
            return sb.Append("\n  ]\n}\n").ToString();
        }

        private static string Q(string s) => ProgressSerializer.Quote(s);
        private static string Key(StudyKey k) => "\"lesson\": " + Q(k.Lesson) + ", \"kind\": " + Q(k.Kind.ToString().ToLowerInvariant()) + (k.Item == "" ? "" : ", \"item\": " + Q(k.Item));

        public static StudyLog FromJson(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            JsonValue root;
            try { root = JsonValue.Parse(json); }
            catch (JsonFormatException e) { throw new SaveDataException(new[] { "JSON の書き方が正しくない：" + e.Message }); }
            if (root.Kind != JsonKind.Object) throw new SaveDataException(new[] { "一番外側はオブジェクトであること。" });
            var p = new List<string>();
            var app = root["app"];
            if (app == null || app.Kind != JsonKind.String || app.AsString != App) p.Add("学習の履歴のファイルではない（\"app\" が \"" + App + "\" でない）。");
            var format = root["format"];
            if (format == null || format.Kind != JsonKind.Number) p.Add("\"format\"（形式の番号）が無い。");
            else if (format.AsNumber != Format) p.Add("形式 " + format.AsNumber.ToString(CultureInfo.InvariantCulture) + " は読めない（このゲームは形式 " + Format + "）。");
            var events = root["events"];
            var days = root["days"];
            if (events == null || events.Kind != JsonKind.Array) p.Add("\"events\" は配列であること。");
            if (days == null || days.Kind != JsonKind.Array) p.Add("\"days\" は配列であること。");
            if (p.Count > 0) throw new SaveDataException(p);

            var log = new StudyLog();
            for (var i = 0; i < events.Items.Count; i++)
            {
                var r = new Reader(events.Items[i], "events[" + i + "]", p);
                var key = r.Key();
                var at = r.Text("at");
                var correct = r.Flag("correct");
                var mistake = r.Text("mistake", false);
                var hints = r.Count("hints", 0);
                var time = default(DateTimeOffset);
                if (at != null && !DateTimeOffset.TryParseExact(at, AtFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out time)) r.Bad("at は 2026-12-25T15:02:03+09:00 の形であること（" + at + "）。");
                if (r.Ok && key.Value.Kind == StudyKind.Experiment) r.Bad("実験は days にだけ書ける。");
                if (r.Ok) log.Add(new StudyEvent(time, key.Value, correct, mistake, hints));
            }
            for (var i = 0; i < days.Items.Count; i++)
            {
                var r = new Reader(days.Items[i], "days[" + i + "]", p);
                var key = r.Key();
                var text = r.Text("date");
                int attempts = r.Count("attempts"), correct = r.Count("correct"), clean = r.Count("clean"), hints = r.Count("hints");
                var date = default(DateTime);
                if (text != null && !DateTime.TryParseExact(text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) r.Bad("date は 2026-12-25 の形であること（" + text + "）。");
                if (correct > attempts || clean > correct) r.Bad("ヒントなしの正解 ≤ 正解 ≤ 回数 であること（" + clean + "/" + correct + "/" + attempts + "）。");
                var mistakes = r.Counts("mistakes");
                if (!r.Ok) continue;
                var d = new StudyDay(date, key.Value, attempts, correct, clean, hints);
                foreach (var m in mistakes) d.AddMistake(m.Key, m.Value);
                log.AddDay(d);
            }
            if (p.Count > 0) throw new SaveDataException(p);
            return log;
        }

        /// <summary>1 件を読む。不備は path を付けて集める。</summary>
        private sealed class Reader
        {
            private readonly JsonValue v;
            private readonly string path;
            private readonly List<string> problems;

            public Reader(JsonValue v, string path, List<string> problems)
            {
                this.v = v; this.path = path; this.problems = problems;
                if (v.Kind != JsonKind.Object) Bad("オブジェクトであること。");
            }

            public bool Ok { get; private set; } = true;
            public void Bad(string why) { Ok = false; problems.Add(path + "：" + why); }
            private JsonValue Get(string name) => v.Kind == JsonKind.Object ? v[name] : null;

            public string Text(string name, bool required = true)
            {
                var x = Get(name);
                if (x == null && !required) return null;
                if (x != null && x.Kind == JsonKind.String) return x.AsString;
                Bad(name + " は文字列であること。");
                return null;
            }

            public bool Flag(string name)
            {
                var x = Get(name);
                if (x != null && x.Kind == JsonKind.Boolean) return x.AsBoolean;
                Bad(name + " は true か false であること。");
                return false;
            }

            public int Count(string name, int? missing = null)
            {
                var x = Get(name);
                if (x == null && missing.HasValue) return missing.Value;
                if (IsCount(x)) return (int)x.AsNumber;
                Bad(name + " は 0 以上の整数であること。");
                return 0;
            }

            private static bool IsCount(JsonValue x) => x != null && x.Kind == JsonKind.Number && x.AsNumber >= 0 && x.AsNumber <= int.MaxValue && Math.Floor(x.AsNumber) == x.AsNumber;

            public Dictionary<string, int> Counts(string name)
            {
                var d = new Dictionary<string, int>();
                var x = Get(name);
                if (x == null) return d;
                if (x.Kind != JsonKind.Object || x.Members.Any(m => !IsCount(m.Value))) { Bad(name + " は {文: 回数} の形であること。"); return d; }
                foreach (var m in x.Members) d[m.Key] = (int)m.Value.AsNumber;
                return d;
            }

            public StudyKey? Key()
            {
                var lesson = Text("lesson");
                var kind = Text("kind");
                var item = Text("item", false);
                if (!Ok) return null;
                if (lesson == "") { Bad("lesson が空。"); return null; }
                foreach (StudyKind k in Enum.GetValues(typeof(StudyKind)))
                    if (k.ToString().ToLowerInvariant() == kind) return new StudyKey(lesson, k, item);
                Bad("kind は exercise・prediction・experiment のどれかであること（" + kind + "）。");
                return null;
            }
        }
    }
}
