using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;

namespace ILW.Save
{
    public static class GuidedProgressSerializer
    {
        public const int Format = 1;
        private static string Q(string s) => s == null ? "null" : ProgressSerializer.Quote(s);
        private static string B(bool b) => b ? "true" : "false";
        private static string B(bool? b) => b.HasValue ? B(b.Value) : "null";
        private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
        private static string L(long n) => Q(n.ToString(CultureInfo.InvariantCulture));
        private static string Object(params (string key, string json)[] parts) =>
            "{" + string.Join(",", parts.Select(p => Q(p.key) + ":" + p.json)) + "}";
        private static string A(IEnumerable<string> parts) => "[" + string.Join(",", parts) + "]";
        private static string Key(LearningAssessmentKey k, GuidedRecordIntent intent) => Object(
            ("lesson", Q(k.Lesson.Value)), ("run", Q(k.Run.ToString("D"))), ("step", Q(k.Step)),
            ("group", Q(k.Group)), ("phase", Q(k.Phase.ToString())), ("intent", Q(intent.ToString())));
        private static string Assessment(LearningAssessmentCheckpoint a) => Object(
            ("step", Q(a.Step)), ("group", Q(a.Group)), ("phase", Q(a.Phase.ToString())), ("attempts", N(a.Attempts)),
            ("firstCorrect", B(a.FirstCorrect)), ("eventuallyCorrect", B(a.EventuallyCorrect)), ("hints", N(a.Hints)),
            ("fingerprints", A(a.Fingerprints.Select(Q))));
        internal static string Checkpoint(LearningCheckpoint c) => Object(
            ("lesson", Q(c.Lesson.Value)), ("run", Q(c.RunId.ToString("D"))), ("step", Q(c.StepId)), ("phaseIndex", N(c.PhaseIndex)),
            ("phase", Q(c.Phase.ToString())), ("recovery", Q(c.RecoveryRef)),
            ("source", Object(("id", Q(c.Source.SourceId)), ("revision", L(c.Source.Revision)), ("position", N(c.Source.Position)))),
            ("fingerprint", Q(c.InputFingerprint)), ("generation", L(c.Generation)), ("mode", Q(c.Mode.ToString())),
            ("presentation", Q(c.Presentation.ToString())), ("pacing", Q(c.Pacing.ToString())), ("pending", N((int)c.Pending)),
            ("finished", B(c.Finished)), ("phasePrepared", B(c.PhasePrepared)),
            ("question", c.Question == null ? "null" : Object(("instance", Q(c.Question.InstanceId)), ("seed", N(c.Question.Seed)), ("fingerprint", Q(c.Question.Fingerprint)))),
            ("grade", B(c.Grade)), ("mistake", Q(c.MistakeId)), ("hintNumber", N(c.HintNumber)),
            ("questionIds", A(c.QuestionIds.Select(Q))), ("assessments", A(c.Assessments.Select(Assessment))));

        public static string ToJson(GuidedProgressRecord record)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));
            return Object(("format", N(Format)), ("lessons", A(record.Lessons.OrderBy(x => x.Key.Value, StringComparer.Ordinal).Select(x => Checkpoint(x.Value)))),
                ("intents", A(record.Intents.OrderBy(x => x.Key.Lesson.Value, StringComparer.Ordinal).ThenBy(x => x.Key.Run)
                    .ThenBy(x => x.Key.Step, StringComparer.Ordinal).ThenBy(x => x.Key.Group, StringComparer.Ordinal)
                    .ThenBy(x => x.Key.Phase).Select(x => Key(x.Key, x.Value)))));
        }

        public static GuidedProgressRecord FromJson(string json)
        {
            try
            {
                var root = JsonValue.Parse(json);
                Fields(root, "format", "lessons", "intents");
                if (Int(root, "format") != Format) throw new FormatException("ガイド保存のformatが不明。");
                var lessons = new Dictionary<LessonId, LearningCheckpoint>();
                foreach (var item in root["lessons"].Items)
                {
                    var c = ReadCheckpoint(item);
                    lessons.Add(c.Lesson, c);
                }
                var intents = new Dictionary<LearningAssessmentKey, GuidedRecordIntent>();
                foreach (var v in root["intents"].Items)
                {
                    Fields(v, "lesson", "run", "step", "group", "phase", "intent");
                    intents.Add(new LearningAssessmentKey(LessonId.Parse(S(v, "lesson")), Id(v, "run"), S(v, "step"),
                        S(v, "group"), E<LearningPhase>(v, "phase")), E<GuidedRecordIntent>(v, "intent"));
                }
                return new GuidedProgressRecord(lessons, intents);
            }
            catch (Exception e) when (e is ArgumentException || e is FormatException || e is InvalidOperationException)
            { throw new SaveDataException(new[] { "ガイド保存を読み込めない（元ファイルは変更しない）：" + e.Message }); }
        }

        private static LearningCheckpoint ReadCheckpoint(JsonValue v)
        {
            var fields = new[] { "lesson", "run", "step", "phaseIndex", "phase", "recovery", "source", "fingerprint", "generation", "mode",
                "presentation", "pacing", "pending", "finished", "question", "grade", "mistake", "hintNumber", "questionIds", "assessments" };
            if (v.Kind != JsonKind.Object) throw new FormatException("ガイド保存のチェックポイントはオブジェクト。");
            var prepared = v["phasePrepared"];
            // 最初のレビュー用format1にも互換。準備前状態だけ明示的なfalseが必要。
            Fields(v, prepared == null ? fields : fields.Concat(new[] { "phasePrepared" }).ToArray());
            var src = v["source"]; Fields(src, "id", "revision", "position");
            LearningQuestion q = null;
            if (v["question"].Kind != JsonKind.Null)
            { var j = v["question"]; Fields(j, "instance", "seed", "fingerprint"); q = new LearningQuestion(S(j, "instance"), Int(j, "seed"), S(j, "fingerprint")); }
            var records = new List<LearningAssessmentCheckpoint>();
            foreach (var a in v["assessments"].Items)
            {
                Fields(a, "step", "group", "phase", "attempts", "firstCorrect", "eventuallyCorrect", "hints", "fingerprints");
                records.Add(new LearningAssessmentCheckpoint(S(a, "step"), S(a, "group"), E<LearningPhase>(a, "phase"),
                    Int(a, "attempts"), BoolOrNull(a, "firstCorrect"), a["eventuallyCorrect"].AsBoolean, Int(a, "hints"),
                    a["fingerprints"].Items.Select(x => x.AsString)));
            }
            return new LearningCheckpoint(LessonId.Parse(S(v, "lesson")), Id(v, "run"), S(v, "step"), Int(v, "phaseIndex"),
                E<LearningPhase>(v, "phase"), S(v, "recovery", true), new LearningSourcePosition(S(src, "id"), Long(src, "revision"), Int(src, "position")),
                S(v, "fingerprint"), Long(v, "generation"), E<LearningMode>(v, "mode"), E<PresentationStyle>(v, "presentation"),
                E<PacingMode>(v, "pacing"), (LearningCondition)Int(v, "pending"), v["finished"].AsBoolean, q, BoolOrNull(v, "grade"),
                S(v, "mistake", true), Int(v, "hintNumber"), v["questionIds"].Items.Select(x => x.AsString), records, prepared == null || prepared.AsBoolean);
        }

        private static void Fields(JsonValue o, params string[] names)
        {
            if (o.Kind != JsonKind.Object || o.Members.Count != names.Length || names.Any(n => o[n] == null))
                throw new FormatException("ガイド保存に未知または欠落したキーがある。");
        }
        private static string S(JsonValue v, string key, bool nullable = false) =>
            nullable && v[key].Kind == JsonKind.Null ? null : v[key].AsString;
        private static bool? BoolOrNull(JsonValue v, string key) => v[key].Kind == JsonKind.Null ? (bool?)null : v[key].AsBoolean;
        private static Guid Id(JsonValue v, string key) => Guid.ParseExact(S(v, key), "D");
        private static long Long(JsonValue v, string key) =>
            long.TryParse(S(v, key), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : throw new FormatException(key + " は整数文字列。");
        private static int Int(JsonValue v, string key)
        {
            var n = v[key].AsNumber;
            if (n < int.MinValue || n > int.MaxValue || n != Math.Truncate(n)) throw new FormatException(key + " は整数。");
            return (int)n;
        }
        private static T E<T>(JsonValue v, string key) where T : struct =>
            Enum.TryParse<T>(S(v, key), false, out var e) && Enum.IsDefined(typeof(T), e) && e.ToString() == S(v, key) ?
                e : throw new FormatException(key + " は未知の列挙値。");
    }
}
