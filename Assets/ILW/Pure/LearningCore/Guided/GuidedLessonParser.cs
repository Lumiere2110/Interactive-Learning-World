using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ILW.Learning.Core.Data;

namespace ILW.Learning.Core.Guided
{
    /// <summary>既存 JsonValue を利用する共通の厳格パーサー。教材固有の入力の意味は検証しない。</summary>
    public static class GuidedLessonParser
    {
        private static readonly Regex IdPattern = new Regex(@"^[a-zA-Z0-9][a-zA-Z0-9_.-]*\z");

        public static GuidedLessonDefinition Parse(string json, LessonId lessonId,
            IReadOnlyDictionary<string, string> texts, string sourceName)
        {
            var problems = new List<string>();
            JsonValue value;
            try { value = JsonValue.Parse(json); }
            catch (JsonFormatException e) { throw new LessonDataException(sourceName, new[] { "JSON の書き方が正しくない：" + e.Message }); }
            var result = ParseOptional(value, lessonId.Value, texts, problems);
            if (problems.Count != 0) throw new LessonDataException(sourceName, problems);
            return result;
        }

        // root["guidedLearning"] が無いときだけ null を許可する。明示的な JSON null は不正。
        public static GuidedLessonDefinition ParseOptional(JsonValue value, string lessonId,
            IReadOnlyDictionary<string, string> texts, List<string> problems)
        {
            if (problems == null) throw new ArgumentNullException(nameof(problems));
            if (value == null) return null;
            var reader = new Reader(texts, problems);
            return reader.Read(value, lessonId);
        }

        private sealed class Reader
        {
            private const string Root = "guidedLearning";
            private readonly IReadOnlyDictionary<string, string> texts;
            private readonly List<string> problems;
            public Reader(IReadOnlyDictionary<string, string> texts, List<string> problems)
            { this.texts = texts; this.problems = problems; }

            public GuidedLessonDefinition Read(JsonValue value, string lessonId)
            {
                var startCount = problems.Count;
                if (!Object(value, Root, "format", "startStepId", "scenarios", "assessments", "recoveries", "equivalentPools", "steps")) return null;
                if (!LessonId.TryParse(lessonId, out var id, out var error)) Add(Root, error);
                if (value["format"] == null || value["format"].Kind != JsonKind.Number || value["format"].AsNumber != GuidedLessonDefinition.Format)
                    Add(Root + ".format", "1 であること。");
                var start = Id(value, "startStepId", Root);
                var scenarios = Objects(value["scenarios"], Root + ".scenarios", true);
                foreach (var entry in scenarios)
                    Id(entry.Value, "adapter", Root + ".scenarios." + entry.Key);
                var pools = Objects(value["equivalentPools"], Root + ".equivalentPools", false);
                var recoveries = new Dictionary<string, GuidedRecoveryDefinition>(StringComparer.Ordinal);
                foreach (var entry in Objects(value["recoveries"], Root + ".recoveries", false))
                {
                    var path = Root + ".recoveries." + entry.Key;
                    var v = entry.Value;
                    Object(v, path, "scenarioRef", "explanationKey", "detailKey", "focusIds", "waitFor", "operation", "eventSelector");
                    var scenario = Id(v, "scenarioRef", path, false);
                    Reference(scenario, scenarios, path + ".scenarioRef");
                    var phase = ReadPhase(v, path, LearningPhase.Remedy);
                    recoveries.Add(entry.Key, new GuidedRecoveryDefinition(entry.Key, scenario, phase));
                }
                var assessments = new Dictionary<string, GuidedAssessmentDefinition>(StringComparer.Ordinal);
                foreach (var entry in Objects(value["assessments"], Root + ".assessments", true))
                {
                    var v = entry.Value; var path = Root + ".assessments." + entry.Key;
                    Object(v, path, "evaluatorId", "scenarioRef", "kindId", "questionGroupId", "inputFormat", "seedPolicy",
                        "visibility", "recoveryRefs", "equivalentPoolRef");
                    var evaluator = Id(v, "evaluatorId", path);
                    var scenario = Id(v, "scenarioRef", path, false);
                    var kind = Id(v, "kindId", path);
                    var group = Id(v, "questionGroupId", path);
                    var inputFormat = Id(v, "inputFormat", path);
                    var seedPolicy = Id(v, "seedPolicy", path);
                    var visibilityText = String(v, "visibility", path);
                    var visibility = visibilityText == "final" ? LearningAssessmentVisibility.Final : LearningAssessmentVisibility.Guided;
                    if (visibilityText != "final" && visibilityText != "guided") Add(path + ".visibility", "guided または final。");
                    var pool = Id(v, "equivalentPoolRef", path, visibility == LearningAssessmentVisibility.Final);
                    Reference(pool, pools, path + ".equivalentPoolRef");
                    Reference(scenario, scenarios, path + ".scenarioRef");
                    var refs = new Dictionary<string, string>(StringComparer.Ordinal);
                    var rv = v["recoveryRefs"];
                    if (Object(rv, path + ".recoveryRefs"))
                        foreach (var m in rv.Members)
                        {
                            var target = ValidId(m.Value, path + ".recoveryRefs." + m.Key);
                            if (!IdPattern.IsMatch(m.Key)) Add(path + ".recoveryRefs", "誤答原因IDが不正：" + m.Key);
                            Reference(target, recoveries, path + ".recoveryRefs." + m.Key);
                            if (target != null) refs.Add(m.Key, target);
                        }
                    if (!refs.ContainsKey("unknown")) Add(path + ".recoveryRefs.unknown", "原因不明時の復習を指定すること。");
                    assessments.Add(entry.Key, new GuidedAssessmentDefinition(entry.Key, evaluator, scenario, kind, group,
                        inputFormat, seedPolicy, visibility, refs, pool));
                }
                var steps = new List<LearningStepDefinition>();
                var byId = new Dictionary<string, LearningStepDefinition>(StringComparer.Ordinal);
                int index = 0;
                foreach (var item in Array(value["steps"], Root + ".steps", true))
                {
                    var path = Root + ".steps[" + index++ + "]";
                    if (!Object(item, path, "id", "scenarioRef", "phases", "next")) continue;
                    var stepId = Id(item, "id", path);
                    var scenario = Id(item, "scenarioRef", path, false);
                    Reference(scenario, scenarios, path + ".scenarioRef");
                    var phases = new List<LearningPhaseDefinition>();
                    int pi = 0;
                    foreach (var phaseValue in Array(item["phases"], path + ".phases", true))
                    {
                        var pp = path + ".phases[" + pi++ + "]";
                        if (!Object(phaseValue, pp, "phase", "explanationKey", "detailKey", "focusIds", "waitFor",
                            "assessmentRef", "operation", "eventSelector")) continue;
                        var phaseText = String(phaseValue, "phase", pp);
                        if (!TryPhase(phaseText, out var phase) || phase == LearningPhase.Remedy) { Add(pp + ".phase", "通常ステップは predict・act・reveal・check のどれか。復習は recoveries に定義する。"); continue; }
                        var definition = ReadPhase(phaseValue, pp, phase);
                        Reference(definition.AssessmentRef, assessments, pp + ".assessmentRef");
                        if (definition.AssessmentRef != null && assessments.TryGetValue(definition.AssessmentRef, out var a) &&
                            a.Visibility == LearningAssessmentVisibility.Final && phase != LearningPhase.Check)
                            Add(pp + ".assessmentRef", "final の評価は check で使用すること。");
                        phases.Add(definition);
                    }
                    var nextValue = item["next"];
                    string next = null;
                    if (nextValue == null) Add(path + ".next", "次のステップIDか null が必要。");
                    else if (nextValue.Kind != JsonKind.Null) next = ValidId(nextValue, path + ".next");
                    if (stepId == null || phases.Count == 0) continue;
                    var step = new LearningStepDefinition(stepId, scenario, phases, next);
                    if (byId.ContainsKey(stepId)) Add(path + ".id", "学習ステップIDが重複：" + stepId);
                    else { byId.Add(stepId, step); steps.Add(step); }
                }
                Reference(start, byId, Root + ".startStepId");
                foreach (var step in steps) Reference(step.Next, byId, Root + ".steps." + step.Id + ".next");
                // 通常の進行は一本の鎖。復習→再挑戦は Controller が明示的に管理する。
                var visited = new HashSet<string>(StringComparer.Ordinal);
                var cursor = start;
                while (cursor != null && byId.TryGetValue(cursor, out var s))
                {
                    if (!visited.Add(cursor)) { Add(Root + ".steps", "通常の進行が循環：" + cursor); break; }
                    cursor = s.Next;
                }
                foreach (var step in steps.Where(s => !visited.Contains(s.Id))) Add(Root + ".steps", "到達不能：" + step.Id);

                return problems.Count == startCount
                    ? new GuidedLessonDefinition(id, start, steps, scenarios, assessments, recoveries, pools)
                    : null;
            }

            private LearningPhaseDefinition ReadPhase(JsonValue v, string path, LearningPhase phase)
            {
                var explanation = TextKey(v, "explanationKey", path, true);
                var detail = TextKey(v, "detailKey", path, false);
                var focus = new List<string>();
                foreach (var item in Array(v["focusIds"], path + ".focusIds", false))
                {
                    var id = ValidId(item, path + ".focusIds");
                    if (id != null)
                    {
                        if (focus.Contains(id)) Add(path + ".focusIds", "重複：" + id);
                        else focus.Add(id);
                    }
                }
                var waits = LearningCondition.None;
                foreach (var item in Array(v["waitFor"], path + ".waitFor", false))
                {
                    if (item.Kind != JsonKind.String || !TryCondition(item.AsString, out var wait))
                    { Add(path + ".waitFor", "未知の待機条件。"); continue; }
                    if ((waits & wait) != 0) Add(path + ".waitFor", "待機条件が重複：" + item.AsString);
                    waits |= wait;
                }
                string assessment = Id(v, "assessmentRef", path, phase == LearningPhase.Predict || phase == LearningPhase.Check);
                var answerWaits = waits & (LearningCondition.PredictionSubmitted | LearningCondition.AnswerSubmitted);
                var required = phase == LearningPhase.Predict ? LearningCondition.PredictionSubmitted :
                    phase == LearningPhase.Check ? LearningCondition.AnswerSubmitted : LearningCondition.None;
                if (answerWaits != required) Add(path + ".waitFor", "処理段階と回答の待機条件が一致しない。");
                if (required == LearningCondition.None && assessment != null) Add(path + ".assessmentRef", "predict/check 以外には評価を付けないこと。");
                var operation = v["operation"];
                var selector = v["eventSelector"];
                if (operation != null && operation.Kind != JsonKind.Object) Add(path + ".operation", "オブジェクトであること。");
                if (selector != null && selector.Kind != JsonKind.Object) Add(path + ".eventSelector", "オブジェクトであること。");
                return new LearningPhaseDefinition(phase, explanation, detail, focus, waits, assessment, operation, selector);
            }

            private string TextKey(JsonValue v, string name, string path, bool required)
            {
                var key = Id(v, name, path, required);
                if (key == null) return null;
                if (texts == null || !texts.TryGetValue(key, out var t) || string.IsNullOrWhiteSpace(t))
                    Add(path + "." + name, "文章キーが無い：" + key);
                else
                    try { TextTemplate.Placeholders(t); }
                    catch (FormatException e) { Add(path + "." + name, e.Message); }
                return key;
            }

            private static bool TryPhase(string value, out LearningPhase phase)
            {
                switch (value)
                {
                    case "predict": phase = LearningPhase.Predict; return true;
                    case "act": phase = LearningPhase.Act; return true;
                    case "reveal": phase = LearningPhase.Reveal; return true;
                    case "check": phase = LearningPhase.Check; return true;
                    case "remedy": phase = LearningPhase.Remedy; return true;
                    default: phase = default; return false;
                }
            }
            private static bool TryCondition(string value, out LearningCondition condition)
            {
                switch (value)
                {
                    case "accepted-operation": condition = LearningCondition.AcceptedOperation; return true;
                    case "prediction-submitted": condition = LearningCondition.PredictionSubmitted; return true;
                    case "answer-submitted": condition = LearningCondition.AnswerSubmitted; return true;
                    case "animation-completed": condition = LearningCondition.AnimationCompleted; return true;
                    default: condition = default; return false;
                }
            }

            private bool Object(JsonValue v, string path, params string[] known)
            {
                if (v == null || v.Kind != JsonKind.Object) { Add(path, "オブジェクトであること。"); return false; }
                // known が空の場合は ID で索引づけしたオブジェクト。
                if (known.Length != 0)
                    foreach (var m in v.Members)
                        if (!known.Contains(m.Key)) Add(path + "." + m.Key, "知らないキー。");
                return true;
            }

            private Dictionary<string, JsonValue> Objects(JsonValue v, string path, bool required)
            {
                var result = new Dictionary<string, JsonValue>(StringComparer.Ordinal);
                if (v == null && !required) return result;
                if (!Object(v, path)) return result;
                foreach (var m in v.Members)
                {
                    if (!IdPattern.IsMatch(m.Key)) { Add(path, "IDが不正：" + m.Key); continue; }
                    if (Object(m.Value, path + "." + m.Key)) result.Add(m.Key, m.Value);
                }
                return result;
            }
            private IReadOnlyList<JsonValue> Array(JsonValue v, string path, bool requireNonEmpty)
            {
                if (v == null || v.Kind != JsonKind.Array) { Add(path, "配列であること。"); return System.Array.Empty<JsonValue>(); }
                if (requireNonEmpty && v.Items.Count == 0) Add(path, "1つ以上必要。");
                return v.Items;
            }
            private string Id(JsonValue o, string name, string path, bool required = true)
            {
                var v = o[name];
                if (v == null && !required) return null;
                return ValidId(v, path + "." + name);
            }
            private string ValidId(JsonValue v, string path)
            {
                if (v == null || v.Kind != JsonKind.String || !IdPattern.IsMatch(v.AsString))
                { Add(path, "空でない安定ID（英数字・_・.・ハイフン）が必要。"); return null; }
                return v.AsString;
            }
            private string String(JsonValue o, string name, string path)
            {
                var v = o[name];
                if (v == null || v.Kind != JsonKind.String || string.IsNullOrWhiteSpace(v.AsString))
                { Add(path + "." + name, "空でない文字列が必要。"); return null; }
                return v.AsString;
            }
            private void Reference<T>(string id, IDictionary<string, T> items, string path)
            {
                if (id != null && !items.ContainsKey(id)) Add(path, "未定義の参照：" + id);
            }
            private void Add(string path, string message) => problems.Add(path + "：" + message);
        }
    }
}
