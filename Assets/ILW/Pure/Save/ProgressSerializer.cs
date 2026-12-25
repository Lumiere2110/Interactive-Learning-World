using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;

namespace ILW.Save
{
    /// <summary>
    /// 進捗 ⇄ JSON。形式：
    /// {
    ///   "format": 1,
    ///   "lessons": {
    ///     "math.sets.binary-relation": {
    ///       "state": { "size": {"integer": 4}, "preset": {"choice": "leq"}, "relation": {"matrix": ["1111", "0111", "0011", "0001"]} },
    ///       "exercises": { "properties": {"attempts": 3, "correct": 2} }
    ///     }
    ///   }
    /// }
    /// 読み込みの不備は1つで止まらずすべて集め、<see cref="SaveDataException"/> にする。
    /// </summary>
    public static class ProgressSerializer
    {
        public const int Format = 1;

        public static string ToJson(ProgressRecord record)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));
            var sb = new StringBuilder();
            sb.Append("{\n  \"format\": ").Append(Format).Append(",\n  \"lessons\": {");
            var firstLesson = true;
            foreach (var id in record.LessonIds.OrderBy(x => x, StringComparer.Ordinal))
            {
                var lesson = record.Lesson(id);
                sb.Append(firstLesson ? "\n" : ",\n");
                firstLesson = false;
                sb.Append("    ").Append(Quote(id)).Append(": {");
                var parts = new List<string>();
                if (lesson.State != null)
                    parts.Add("\n      \"state\": {" + string.Join(",", lesson.State.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                        .Select(kv => " " + Quote(kv.Key) + ": " + Value(kv.Value))) + " }");
                parts.Add("\n      \"exercises\": {" + string.Join(",", lesson.Exercises.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => " " + Quote(kv.Key) + ": {\"attempts\": " + kv.Value.Attempts + ", \"correct\": " + kv.Value.Correct + "}")) + " }");
                sb.Append(string.Join(",", parts)).Append("\n    }");
            }
            sb.Append(firstLesson ? "}" : "\n  }");
            // コード実験室で書いたコード（無ければキーを書かない。形式 1 のまま、前の版の保存データも読める）
            if (record.Codes.Count > 0)
                sb.Append(",\n  \"code\": {").Append(string.Join(",", record.Codes.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => "\n    " + Quote(kv.Key) + ": " + Quote(kv.Value)))).Append("\n  }");
            sb.Append("\n}\n");
            return sb.ToString();
        }

        private static string Value(ParameterValue v)
        {
            switch (v.Kind)
            {
                case ParameterKind.Integer: return "{\"integer\": " + v.AsInteger.ToString(CultureInfo.InvariantCulture) + "}";
                case ParameterKind.Choice: return "{\"choice\": " + Quote(v.AsChoice) + "}";
                case ParameterKind.BooleanMatrix:
                    var rows = new List<string>();
                    for (var a = 0; a < v.MatrixSize; a++)
                    {
                        var row = new StringBuilder();
                        for (var b = 0; b < v.MatrixSize; b++) row.Append(v.Cell(a, b) ? '1' : '0');
                        rows.Add(Quote(row.ToString()));
                    }
                    return "{\"matrix\": [" + string.Join(", ", rows) + "]}";
                case ParameterKind.IntegerMatrix:
                    var intRows = new List<string>();
                    for (var a = 0; a < v.MatrixSize; a++)
                    {
                        var cells = new List<string>();
                        for (var b = 0; b < v.MatrixSize; b++) cells.Add(v.IntCell(a, b).ToString(CultureInfo.InvariantCulture));
                        intRows.Add("[" + string.Join(", ", cells) + "]");
                    }
                    return "{\"intMatrix\": [" + string.Join(", ", intRows) + "]}";
                default:
                    throw new ArgumentOutOfRangeException(nameof(v), v.Kind, "保存できない種類の値。");
            }
        }

        /// <summary>JSON の文字列にする。</summary>
        public static string Quote(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        public static ProgressRecord FromJson(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            JsonValue root;
            try { root = JsonValue.Parse(json); }
            catch (JsonFormatException e) { throw new SaveDataException(new[] { "JSON の書き方が正しくない：" + e.Message }); }

            var p = new List<string>();
            var record = new ProgressRecord();
            if (root.Kind != JsonKind.Object) throw new SaveDataException(new[] { "一番外側はオブジェクトであること。" });
            var format = root["format"];
            if (format == null || format.Kind != JsonKind.Number) p.Add("\"format\"（形式の番号）が無い。");
            else if (format.AsNumber != Format) p.Add("形式 " + format.AsNumber + " は読めない（このゲームは形式 " + Format + "）。");
            var lessons = root["lessons"];
            if (lessons == null || lessons.Kind != JsonKind.Object) p.Add("\"lessons\" はオブジェクトであること。");
            if (p.Count > 0) throw new SaveDataException(p);

            var code = root["code"];
            if (code != null)
            {
                if (code.Kind != JsonKind.Object) p.Add("\"code\" はオブジェクトであること。");
                else
                    foreach (var c in code.Members)
                    {
                        if (!ProgressRecord.IsCodeSlot(c.Key)) p.Add("code." + c.Key + " は知らない保存の場所（" + string.Join("・", ProgressRecord.CodeSlots) + "・lesson:教材/変種）。");
                        else if (c.Value.Kind != JsonKind.String) p.Add("code." + c.Key + " は文字列であること。");
                        else if (c.Value.AsString.Length > ProgressRecord.MaxCodeLength) p.Add("code." + c.Key + " が長すぎる（" + ProgressRecord.MaxCodeLength + " 文字まで）。");
                        else record.SetCode(c.Key, c.Value.AsString);
                    }
            }

            foreach (var m in lessons.Members)
            {
                var path = "lessons." + m.Key;
                if (!LessonId.TryParse(m.Key, out _, out var idError)) { p.Add(path + "：" + idError); continue; }
                if (m.Value.Kind != JsonKind.Object) { p.Add(path + " はオブジェクトであること。"); continue; }
                var lesson = record.Lesson(m.Key);
                foreach (var k in m.Value.Members)
                    if (k.Key != "state" && k.Key != "exercises") p.Add(path + "." + k.Key + " は知らないキー。");

                var state = m.Value["state"];
                if (state != null)
                {
                    if (state.Kind != JsonKind.Object) p.Add(path + ".state はオブジェクトであること。");
                    else
                    {
                        var values = new Dictionary<string, ParameterValue>(StringComparer.Ordinal);
                        foreach (var s in state.Members)
                        {
                            var v = ReadValue(s.Value, path + ".state." + s.Key, p);
                            if (v != null) values[s.Key] = v;
                        }
                        lesson.SetState(values);
                    }
                }

                var exercises = m.Value["exercises"];
                if (exercises != null)
                {
                    if (exercises.Kind != JsonKind.Object) p.Add(path + ".exercises はオブジェクトであること。");
                    else
                        foreach (var e in exercises.Members)
                        {
                            var ep = path + ".exercises." + e.Key;
                            if (e.Value.Kind != JsonKind.Object) { p.Add(ep + " はオブジェクトであること。"); continue; }
                            var attempts = Count(e.Value["attempts"], ep + ".attempts", p);
                            var correct = Count(e.Value["correct"], ep + ".correct", p);
                            if (attempts == null || correct == null) continue;
                            if (correct > attempts) { p.Add(ep + "：正解数 " + correct + " が解いた数 " + attempts + " より多い。"); continue; }
                            lesson.SetScore(e.Key, new ExerciseScore(attempts.Value, correct.Value));
                        }
                }
            }
            if (p.Count > 0) throw new SaveDataException(p);
            return record;
        }

        private static int? Count(JsonValue v, string path, List<string> p)
        {
            if (v == null || v.Kind != JsonKind.Number) { p.Add(path + " は数であること。"); return null; }
            var d = v.AsNumber;
            if (d < 0 || d > int.MaxValue || Math.Floor(d) != d) { p.Add(path + " は 0 以上の整数であること（" + d + "）。"); return null; }
            return (int)d;
        }

        private static ParameterValue ReadValue(JsonValue v, string path, List<string> p)
        {
            if (v.Kind != JsonKind.Object || v.Members.Count != 1) { p.Add(path + " は {\"integer\"|\"choice\"|\"matrix\"|\"intMatrix\": 値} の形であること。"); return null; }
            var m = v.Members[0];
            switch (m.Key)
            {
                case "integer":
                    if (m.Value.Kind != JsonKind.Number || Math.Floor(m.Value.AsNumber) != m.Value.AsNumber
                        || m.Value.AsNumber < int.MinValue || m.Value.AsNumber > int.MaxValue) { p.Add(path + ".integer は整数であること。"); return null; }
                    return ParameterValue.Integer((int)m.Value.AsNumber);
                case "choice":
                    if (m.Value.Kind != JsonKind.String) { p.Add(path + ".choice は文字列であること。"); return null; }
                    return ParameterValue.Choice(m.Value.AsString);
                case "matrix":
                    if (m.Value.Kind != JsonKind.Array) { p.Add(path + ".matrix は配列であること。"); return null; }
                    var rows = m.Value.Items;
                    var n = rows.Count;
                    var cells = new bool[n, n];
                    for (var a = 0; a < n; a++)
                    {
                        if (rows[a].Kind != JsonKind.String || rows[a].AsString.Length != n || rows[a].AsString.Any(c => c != '0' && c != '1'))
                        {
                            p.Add(path + ".matrix[" + a + "] は 0 と 1 だけの長さ " + n + " の文字列であること。");
                            return null;
                        }
                        for (var b = 0; b < n; b++) cells[a, b] = rows[a].AsString[b] == '1';
                    }
                    return ParameterValue.Matrix(cells);
                case "intMatrix":
                    if (m.Value.Kind != JsonKind.Array) { p.Add(path + ".intMatrix は配列であること。"); return null; }
                    var intRows = m.Value.Items;
                    var size = intRows.Count;
                    var ints = new int[size, size];
                    for (var a = 0; a < size; a++)
                    {
                        if (intRows[a].Kind != JsonKind.Array || intRows[a].Items.Count != size)
                        {
                            p.Add(path + ".intMatrix[" + a + "] は長さ " + size + " の配列であること。");
                            return null;
                        }
                        for (var b = 0; b < size; b++)
                        {
                            var cell = intRows[a].Items[b];
                            if (cell.Kind != JsonKind.Number || Math.Floor(cell.AsNumber) != cell.AsNumber || cell.AsNumber < int.MinValue || cell.AsNumber > int.MaxValue)
                            {
                                p.Add(path + ".intMatrix[" + a + "][" + b + "] は整数であること。");
                                return null;
                            }
                            ints[a, b] = (int)cell.AsNumber;
                        }
                    }
                    return ParameterValue.IntMatrix(ints);
                default:
                    p.Add(path + "." + m.Key + " は知らない種類（integer / choice / matrix / intMatrix）。");
                    return null;
            }
        }
    }

    /// <summary>保存データの不備。見つかった問題をすべて持つ。</summary>
    public sealed class SaveDataException : Exception
    {
        public SaveDataException(IReadOnlyList<string> problems)
            : base("保存データに問題がある:\n- " + string.Join("\n- ", problems))
        {
            Problems = problems;
        }

        public IReadOnlyList<string> Problems { get; }
    }
}
