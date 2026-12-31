using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;

namespace ILW.Lab.Content
{
    /// <summary>計算量（変種ごと）。O 記法の文字列と、回数の説明。</summary>
    public sealed class Complexity
    {
        public string Best, Average, Worst, Space, Comparisons, Swaps, Notes;
        /// <summary>安定か・その場で並べ替えるか（並べ替えの教材だけ。それ以外は null）。</summary>
        public bool? Stable, InPlace;
    }

    /// <summary>アルゴリズムの書き方（変種）1つ：表示する C のコードと計算量。</summary>
    /// <summary>
    /// 画面の「回数」に出す名前（監査 T1）。エンジンの比較・交換・書き込みの記録を、その教材では何と呼ぶか。
    /// null の回数は出さない（その教材のエンジンは、その記録をしないことをテストで確かめる）。書き込みは 1 回以上のときだけ出す。
    /// </summary>
    public sealed class CountNames
    {
        public string Compare, Swap, Write;

        /// <summary>「辺を調べた 6 回・書き込み 2 回」の形。数はエンジンの記録をそのまま使う。</summary>
        public string Text(int comparisons, int swaps, int writes)
        {
            var parts = new List<string>();
            if (Compare != null) parts.Add(Compare + " " + comparisons + " 回");
            if (Swap != null) parts.Add(Swap + " " + swaps + " 回");
            if (writes > 0) parts.Add((Write ?? "書き込み") + " " + writes + " 回");
            return parts.Count > 0 ? string.Join("・", parts) : "値どうしの比較・交換・書き込みは無い";
        }
    }

    public sealed class AlgorithmVariant
    {
        public string Id, Label, CodeFile;
        /// <summary>この書き方だけの回数の名前（無ければ教材の counts）。</summary>
        public CountNames Counts;
        /// <summary>データ構造の教材：テスト用の main（操作を読んで関数を呼び、中身を出す）の C のファイル。表示はしない。</summary>
        public string Harness;
        /// <summary>C のコードの関数の名前（gcc の検証で呼ぶ。引数は (int a[], int n)）。</summary>
        public string Entry;
        public Complexity Complexity;
    }

    /// <summary>STEP 1 理論（設計書 §7.1）。どの項目も必須。</summary>
    public sealed class Theory
    {
        public string Definition, Purpose, Principle, Scope;
        public IReadOnlyList<string> Flow, Preconditions, Pros, Cons;
        public IReadOnlyList<int[]> Examples;
        /// <summary>例ごとの探す値（探索の教材だけ。無ければ null）。</summary>
        public IReadOnlyList<int> Targets;
        /// <summary>データ構造の教材の例（操作の文字の並び）。</summary>
        public IReadOnlyList<IReadOnlyList<string>> OpExamples;
    }

    /// <summary>コードの行の説明（STEP 4）。Match を含む行に付く。</summary>
    public sealed class LineNote
    {
        public string Match, Kind, Text;
    }

    /// <summary>問題の選択肢の主張を、機械で確かめる方法（テストが読む）。</summary>
    public sealed class Verify
    {
        /// <summary>"engine"（エンジンの回数）・"c"（C のコードを gcc で実行）・"stable"（安定かどうか）。</summary>
        public string Mode;
        /// <summary>確かめるアルゴリズム（省略するとこの教材のアルゴリズム）。比べる問題で使う。</summary>
        public string Algorithm;
        public string Variant;
        public IReadOnlyList<(string from, string to)> Replace = new (string, string)[0];
        public int[] Input;
        public string Make;
        public int N;
        public int[] Output;
        public bool? Sorted, Descending, ExpectStable;
        public int? Comparisons, Swaps, Writes;
        /// <summary>探す値（探索）と、返す値の期待。</summary>
        public int? Target, Result;
        /// <summary>データ構造：操作の並び（文字）・返す値の並び・最後の中身（C の main が出す形、例 "3 5"）。</summary>
        public IReadOnlyList<string> Ops;
        public int[] Returns;
        public string Dump;
        public string Op;
        /// <summary>行の印 Line の処理（C では記録の行）が Count 回あること。</summary>
        public string Line;
        public int? LineCount;
    }

    public sealed class QuizChoiceData
    {
        public string Text, Reason;
        public bool Correct;
        public Verify Verify;
    }

    /// <summary>手で作る問題（選ぶ・穴埋め・バグ・実際の問題）。</summary>
    public sealed class QuizItemData
    {
        public string Id, Kind, Question, CodeVariant;
        public IReadOnlyList<(string from, string to)> CodeReplace = new (string, string)[0];
        public IReadOnlyList<QuizChoiceData> Choices;
    }

    /// <summary>
    /// アルゴリズムの教材データ（Resources/Lab/Algorithms/&lt;id&gt;/content.json）。
    /// 必須の項目・文章の差し込み・コードの説明の抜け・問題の理由と確かめ方を、読み込むときにすべて調べる。
    /// </summary>
    public sealed class AlgorithmContent
    {
        public const int Format = 1;
        public static readonly string[] QuizKinds = { "choose", "fill", "bug", "problem" };
        public static readonly string[] NoteKinds = { "関数", "変数", "繰り返し", "条件分岐", "データの更新", "処理の流れ", "説明" };

        public string Id, Room, Title, Summary, Status;
        public IReadOnlyList<AlgorithmVariant> Variants;
        public Theory Theory;
        public int MinSize, MaxSize, DefaultSize;
        public IReadOnlyDictionary<string, string> Texts;
        public IReadOnlyDictionary<string, string> Variables;
        public IReadOnlyList<LineNote> LineNotes;
        public IReadOnlyList<QuizItemData> Quiz;
        /// <summary>回数の名前（教材の既定。書き方ごとに上書きできる）。</summary>
        public CountNames Counts;
        /// <summary>ガイド無しの既存教材では null。</summary>
        public GuidedLessonDefinition GuidedLearning { get; private set; }

        /// <summary>書き方 variant の回数の名前。</summary>
        public CountNames CountsFor(string variant)
        {
            var v = variant == null ? null : Variants.FirstOrDefault(x => x.Id == variant);
            return v?.Counts ?? Counts ?? new CountNames { Compare = "比較", Swap = "交換" };
        }

        /// <summary>書き方 variant の回数の文（画面の「回数」）。</summary>
        public string CountText(string variant, int comparisons, int swaps, int writes) => CountsFor(variant).Text(comparisons, swaps, writes);

        public AlgorithmVariant Variant(string id) =>
            Variants.FirstOrDefault(v => v.Id == id) ?? throw new KeyNotFoundException("変種 " + id + " が無い。");

        /// <summary>行に付く説明（無ければ null）。</summary>
        public LineNote NoteFor(string line) => NotesFor(LineNotes, line).FirstOrDefault();

        /// <summary>行に合う説明：行とちょうど同じ match があればそれだけ、無ければ match を含むもの（{ や /* の付いた行のため）。</summary>
        public static IEnumerable<LineNote> NotesFor(IEnumerable<LineNote> notes, string line)
        {
            line = line.Trim();
            var bare = line.TrimEnd('{').TrimEnd(); // 行の終わりの「{」は比べない
            var exact = notes.Where(n => n.Match != null && (n.Match == line || n.Match == bare)).ToList();
            return exact.Count > 0 ? exact : notes.Where(n => n.Match != null && line.Contains(n.Match)).ToList();
        }

        /// <summary>文章の {名前} に値を入れる。足りない名前・知らない鍵は例外（隠さない）。</summary>
        public string Text(string key, IReadOnlyDictionary<string, string> args)
        {
            if (!Texts.TryGetValue(key, out var template)) throw new KeyNotFoundException("文章 " + key + " が無い。");
            return Placeholder.Replace(template, m =>
                args.TryGetValue(m.Groups[1].Value, out var v) ? v : throw new KeyNotFoundException("文章 " + key + " の {" + m.Groups[1].Value + "} の値が無い。"));
        }

        public static readonly Regex Placeholder = new Regex(@"\{([a-z0-9]+)\}");

        // ---------------------------------------------------------------- 読み込み

        public static AlgorithmContent Parse(string json, string source,
            IReadOnlyDictionary<string, IReadOnlyCollection<string>> requiredTexts, Func<string, CCode> loadCode)
        {
            var p = new List<string>();
            JsonValue root;
            try { root = JsonValue.Parse(json); }
            catch (JsonFormatException e) { throw new LabContentException(new[] { source + "：JSON の書き方が正しくない：" + e.Message }); }
            if (root.Kind != JsonKind.Object) throw new LabContentException(new[] { source + "：一番外側はオブジェクトであること。" });
            Known(root, source, p, "format", "id", "room", "title", "summary", "status", "variants", "theory", "experiment", "texts", "variables", "lineNotes", "quiz", "counts", "guidedLearning");
            var f = root["format"];
            if (f == null || f.Kind != JsonKind.Number || f.AsNumber != Format) p.Add(source + "：format は " + Format + " であること。");

            var c = new AlgorithmContent
            {
                Id = Str(root, "id", source, p),
                Room = Str(root, "room", source, p),
                Title = Str(root, "title", source, p),
                Summary = Str(root, "summary", source, p),
                Status = Str(root, "status", source, p),
            };
            if (c.Status != null && c.Status != "draft" && c.Status != "verified") p.Add(source + "：status は draft か verified。");

            // 変種と計算量
            var variants = new List<AlgorithmVariant>();
            foreach (var (v, path) in Objects(root, "variants", source, p))
            {
                Known(v, path, p, "id", "label", "code", "entry", "harness", "complexity", "counts");
                var cx = Obj(v, "complexity", path, p);
                Complexity complexity = null;
                if (cx != null)
                {
                    Known(cx, path + ".complexity", p, "best", "average", "worst", "space", "stable", "inPlace", "comparisons", "swaps", "notes");
                    complexity = new Complexity
                    {
                        Best = Str(cx, "best", path + ".complexity", p), Average = Str(cx, "average", path + ".complexity", p),
                        Worst = Str(cx, "worst", path + ".complexity", p), Space = Str(cx, "space", path + ".complexity", p),
                        Comparisons = Str(cx, "comparisons", path + ".complexity", p), Swaps = Str(cx, "swaps", path + ".complexity", p),
                        Notes = OptStr(cx, "notes"),
                        Stable = cx["stable"] != null ? Bool(cx, "stable", path + ".complexity", p) : (bool?)null,
                        InPlace = cx["inPlace"] != null ? Bool(cx, "inPlace", path + ".complexity", p) : (bool?)null,
                    };
                }
                var entry = Str(v, "entry", path, p);
                if (entry != null && !Regex.IsMatch(entry, "^[a-z_][a-z0-9_]*$")) p.Add(path + ".entry は C の関数名（英小文字・数字・_）。");
                variants.Add(new AlgorithmVariant { Id = Str(v, "id", path, p), Label = Str(v, "label", path, p), CodeFile = Str(v, "code", path, p), Entry = entry, Harness = OptStr(v, "harness"), Complexity = complexity, Counts = v["counts"] != null ? ReadCounts(v, path, p) : null });
            }
            if (variants.Count == 0) p.Add(source + "：variants が 1 つも無い。");
            c.Variants = variants;
            // 回数の名前（必須。比較・交換の意味は教材ごとに違うので、名前を教材が決める）
            if (root["counts"] == null) p.Add(source + "：counts（回数の名前）が無い。");
            else c.Counts = ReadCounts(root, source, p);

            // 理論（すべて必須）
            var th = Obj(root, "theory", source, p);
            if (th != null)
            {
                var tp = source + ".theory";
                Known(th, tp, p, "definition", "purpose", "principle", "flow", "preconditions", "scope", "pros", "cons", "examples", "targets", "opExamples");
                c.Theory = new Theory
                {
                    Definition = Str(th, "definition", tp, p), Purpose = Str(th, "purpose", tp, p),
                    Principle = Str(th, "principle", tp, p), Scope = Str(th, "scope", tp, p),
                    Flow = Strings(th, "flow", tp, p), Preconditions = Strings(th, "preconditions", tp, p),
                    Pros = Strings(th, "pros", tp, p), Cons = Strings(th, "cons", tp, p),
                    // データ構造の教材は examples の代わりに opExamples（操作の並び。例 ["push 3", "pop"]）
                    Examples = th["opExamples"] != null && th["examples"] == null ? new int[0][] : Arrays(th, "examples", tp, p),
                    OpExamples = th["opExamples"] != null ? StringLists(th["opExamples"], tp + ".opExamples", p) : null,
                    Targets = th["targets"] != null ? IntArray(th["targets"], tp + ".targets", p) : null,
                };
            }

            if (c.Theory?.Targets != null && c.Theory.Targets.Count != c.Theory.Examples.Count)
                p.Add(source + ".theory：targets の数は examples の数と同じにする。");
            var ex = Obj(root, "experiment", source, p);
            if (ex != null)
            {
                Known(ex, source + ".experiment", p, "minSize", "maxSize", "defaultSize");
                c.MinSize = Int(ex, "minSize", source + ".experiment", p);
                c.MaxSize = Int(ex, "maxSize", source + ".experiment", p);
                c.DefaultSize = Int(ex, "defaultSize", source + ".experiment", p);
                if (!(c.MinSize >= 0 && c.MinSize <= c.DefaultSize && c.DefaultSize <= c.MaxSize))
                    p.Add(source + ".experiment：minSize ≤ defaultSize ≤ maxSize であること。");
            }

            // 処理の説明の文章：表示側が使う鍵がすべてあり、{名前} は渡す値だけ
            c.Texts = StringMap(root, "texts", source, p);
            c.GuidedLearning = GuidedLessonParser.ParseOptional(root["guidedLearning"], c.Id, c.Texts, p);
            if (requiredTexts != null && c.Texts != null)
                foreach (var kv in requiredTexts)
                {
                    if (!c.Texts.TryGetValue(kv.Key, out var t)) { p.Add(source + "：texts." + kv.Key + " が無い。"); continue; }
                    foreach (Match m in Placeholder.Matches(t))
                        if (!kv.Value.Contains(m.Groups[1].Value)) p.Add(source + "：texts." + kv.Key + " の {" + m.Groups[1].Value + "} には値を渡さない。");
                }
            c.Variables = StringMap(root, "variables", source, p);

            // コードの行の説明：説明の要る行（空行・かっこだけ・コメントだけの行を除く）にちょうど1つずつ
            var notes = new List<LineNote>();
            foreach (var (n, path) in Objects(root, "lineNotes", source, p))
            {
                Known(n, path, p, "match", "kind", "text");
                var note = new LineNote { Match = Str(n, "match", path, p), Kind = Str(n, "kind", path, p), Text = Str(n, "text", path, p) };
                if (note.Kind != null && !NoteKinds.Contains(note.Kind)) p.Add(path + ".kind は " + string.Join("・", NoteKinds) + " のどれか。");
                notes.Add(note);
            }
            c.LineNotes = notes;
            if (loadCode != null)
                foreach (var v in variants.Where(v => v.CodeFile != null))
                {
                    CCode code;
                    try { code = loadCode(v.CodeFile); }
                    catch (Exception e) when (e is FormatException || e is KeyNotFoundException) { p.Add(source + "：" + v.CodeFile + " を読めない：" + e.Message); continue; }
                    foreach (var line in code.Lines.Select(l => l.Trim()).Where(NeedsNote))
                    {
                        var hits = NotesFor(notes, line).Count();
                        if (hits != 1) p.Add(source + "：" + v.CodeFile + " の行「" + line + "」に合う説明が " + hits + " 個（ちょうど1つにする）。");
                    }
                }

            // 問題
            var quiz = new List<QuizItemData>();
            foreach (var (q, path) in Objects(root, "quiz", source, p))
            {
                Known(q, path, p, "id", "kind", "question", "code", "choices");
                var item = new QuizItemData { Id = Str(q, "id", path, p), Kind = Str(q, "kind", path, p), Question = Str(q, "question", path, p) };
                if (item.Kind != null && !QuizKinds.Contains(item.Kind)) p.Add(path + ".kind は " + string.Join("・", QuizKinds) + " のどれか。");
                var code = q["code"];
                if (code != null)
                {
                    if (code.Kind != JsonKind.Object) p.Add(path + ".code はオブジェクト。");
                    else
                    {
                        Known(code, path + ".code", p, "variant", "replace");
                        item.CodeVariant = Str(code, "variant", path + ".code", p);
                        item.CodeReplace = Replacements(code, path + ".code", p);
                    }
                }
                var choices = new List<QuizChoiceData>();
                foreach (var (ch, cp) in Objects(q, "choices", path, p))
                {
                    Known(ch, cp, p, "text", "correct", "reason", "verify");
                    var choice = new QuizChoiceData
                    {
                        Text = Str(ch, "text", cp, p), Reason = Str(ch, "reason", cp, p), Correct = Bool(ch, "correct", cp, p),
                        Verify = ParseVerify(ch["verify"], cp + ".verify", p),
                    };
                    if (choice.Verify == null) p.Add(cp + "：verify が無い（選択肢の理由はすべて機械で確かめる）。");
                    choices.Add(choice);
                }
                if (choices.Count < 2) p.Add(path + "：選択肢は 2 つ以上。");
                if (choices.Count(x => x.Correct) != 1) p.Add(path + "：正解はちょうど 1 つ。");
                if (choices.Select(x => x.Text).Distinct().Count() != choices.Count) p.Add(path + "：同じ選択肢が 2 つある。");
                item.Choices = choices;
                quiz.Add(item);
            }
            foreach (var g in quiz.GroupBy(x => x.Id).Where(g => g.Count() > 1)) p.Add(source + "：問題 " + g.Key + " が 2 つある。");
            foreach (var kind in QuizKinds) if (quiz.All(x => x.Kind != kind)) p.Add(source + "：" + kind + " の問題が 1 つも無い。");
            c.Quiz = quiz;

            if (p.Count > 0) throw new LabContentException(p);
            return c;
        }

        private static bool NeedsNote(string trimmed) =>
            trimmed.Length > 0 && trimmed != "{" && trimmed != "}" && !trimmed.StartsWith("/*", StringComparison.Ordinal);

        private static Verify ParseVerify(JsonValue v, string path, List<string> p)
        {
            if (v == null) return null;
            if (v.Kind != JsonKind.Object) { p.Add(path + " はオブジェクト。"); return null; }
            Known(v, path, p, "mode", "algorithm", "variant", "replace", "input", "make", "n", "output", "sorted", "descending", "comparisons", "swaps", "writes", "op", "expectStable", "target", "result", "line", "count", "ops", "returns", "dump");
            var r = new Verify { Mode = Str(v, "mode", path, p) };
            if (r.Mode != null && r.Mode != "engine" && r.Mode != "c" && r.Mode != "stable") p.Add(path + ".mode は engine・c・stable のどれか。");
            r.Variant = OptStr(v, "variant");
            r.Algorithm = OptStr(v, "algorithm");
            r.Replace = Replacements(v, path, p);
            r.Input = v["input"] != null ? IntArray(v["input"], path + ".input", p) : null;
            r.Make = OptStr(v, "make");
            r.N = v["n"] != null ? Int(v, "n", path, p) : 0;
            r.Output = v["output"] != null ? IntArray(v["output"], path + ".output", p) : null;
            r.Sorted = v["sorted"] != null ? Bool(v, "sorted", path, p) : (bool?)null;
            r.Descending = v["descending"] != null ? Bool(v, "descending", path, p) : (bool?)null;
            r.ExpectStable = v["expectStable"] != null ? Bool(v, "expectStable", path, p) : (bool?)null;
            r.Comparisons = v["comparisons"] != null ? Int(v, "comparisons", path, p) : (int?)null;
            r.Swaps = v["swaps"] != null ? Int(v, "swaps", path, p) : (int?)null;
            r.Writes = v["writes"] != null ? Int(v, "writes", path, p) : (int?)null;
            r.Target = v["target"] != null ? Int(v, "target", path, p) : (int?)null;
            r.Result = v["result"] != null ? Int(v, "result", path, p) : (int?)null;
            r.Line = OptStr(v, "line");
            r.LineCount = v["count"] != null ? Int(v, "count", path, p) : (int?)null;
            if ((r.Line == null) != (r.LineCount == null)) p.Add(path + "：line と count は両方書く。");
            r.Op = OptStr(v, "op");
            if (v["ops"] != null)
            {
                var list = v["ops"];
                if (list.Kind != JsonKind.Array || list.Items.Any(x => x.Kind != JsonKind.String)) p.Add(path + ".ops は文字列の配列。");
                else r.Ops = list.Items.Select(x => x.AsString).ToList();
            }
            r.Returns = v["returns"] != null ? IntArray(v["returns"], path + ".returns", p) : null;
            r.Dump = OptStr(v, "dump");
            if (r.Input == null && r.Make == null && r.Ops == null) p.Add(path + "：input か make か ops が必要。");
            if (r.Output == null && r.Sorted == null && r.Descending == null && r.ExpectStable == null && r.Comparisons == null && r.Swaps == null && r.Writes == null && r.Result == null && r.LineCount == null && r.Returns == null && r.Dump == null)
                p.Add(path + "：確かめる結果（output・sorted・descending・expectStable・comparisons・swaps・writes・result・count）が無い。");
            return r;
        }

        // ---------------------------------------------------------------- 小さな読み取り

        private static void Known(JsonValue o, string path, List<string> p, params string[] keys)
        {
            foreach (var m in o.Members) if (!keys.Contains(m.Key)) p.Add(path + "：" + m.Key + " は知らないキー。");
        }

        private static string Str(JsonValue o, string key, string path, List<string> p)
        {
            var v = o[key];
            if (v == null || v.Kind != JsonKind.String || string.IsNullOrWhiteSpace(v.AsString)) { p.Add(path + "：" + key + " は空でない文字列。"); return null; }
            return v.AsString;
        }

        /// <summary>counts：compare・swap・write はどれも省略できる（省略＝その教材では数えない。write は既定「書き込み」）。</summary>
        private static CountNames ReadCounts(JsonValue o, string path, List<string> p)
        {
            var c = o["counts"];
            if (c.Kind != JsonKind.Object) { p.Add(path + ".counts はオブジェクト。"); return null; }
            Known(c, path + ".counts", p, "compare", "swap", "write");
            string Name(string key)
            {
                if (c[key] == null) return null;
                if (c[key].Kind != JsonKind.String || string.IsNullOrWhiteSpace(c[key].AsString)) { p.Add(path + ".counts." + key + " は空でない文字列。"); return null; }
                return c[key].AsString;
            }
            return new CountNames { Compare = Name("compare"), Swap = Name("swap"), Write = Name("write") };
        }

        private static string OptStr(JsonValue o, string key) => o[key] != null && o[key].Kind == JsonKind.String ? o[key].AsString : null;

        private static bool Bool(JsonValue o, string key, string path, List<string> p)
        {
            var v = o[key];
            if (v == null || v.Kind != JsonKind.Boolean) { p.Add(path + "：" + key + " は true か false。"); return false; }
            return v.AsBoolean;
        }

        private static int Int(JsonValue o, string key, string path, List<string> p)
        {
            var v = o[key];
            if (v == null || v.Kind != JsonKind.Number || Math.Floor(v.AsNumber) != v.AsNumber) { p.Add(path + "：" + key + " は整数。"); return 0; }
            return (int)v.AsNumber;
        }

        private static JsonValue Obj(JsonValue o, string key, string path, List<string> p)
        {
            var v = o[key];
            if (v == null || v.Kind != JsonKind.Object) { p.Add(path + "：" + key + " はオブジェクト。"); return null; }
            return v;
        }

        private static IEnumerable<(JsonValue, string)> Objects(JsonValue o, string key, string path, List<string> p)
        {
            var v = o[key];
            if (v == null || v.Kind != JsonKind.Array) { p.Add(path + "：" + key + " は配列。"); yield break; }
            for (var i = 0; i < v.Items.Count; i++)
            {
                if (v.Items[i].Kind != JsonKind.Object) { p.Add(path + "." + key + "[" + i + "] はオブジェクト。"); continue; }
                yield return (v.Items[i], path + "." + key + "[" + i + "]");
            }
        }

        private static IReadOnlyList<string> Strings(JsonValue o, string key, string path, List<string> p)
        {
            var v = o[key];
            if (v == null || v.Kind != JsonKind.Array || v.Items.Count == 0 || v.Items.Any(x => x.Kind != JsonKind.String || string.IsNullOrWhiteSpace(x.AsString)))
            {
                p.Add(path + "：" + key + " は空でない文字列の配列（1 つ以上）。");
                return new string[0];
            }
            return v.Items.Select(x => x.AsString).ToList();
        }

        private static IReadOnlyList<IReadOnlyList<string>> StringLists(JsonValue v, string path, List<string> p)
        {
            if (v.Kind != JsonKind.Array || v.Items.Count == 0 || v.Items.Any(x => x.Kind != JsonKind.Array || x.Items.Any(y => y.Kind != JsonKind.String)))
            {
                p.Add(path + " は文字列の配列の配列（1 つ以上）。");
                return new IReadOnlyList<string>[0];
            }
            return v.Items.Select(x => (IReadOnlyList<string>)x.Items.Select(y => y.AsString).ToList()).ToList();
        }

        private static IReadOnlyList<int[]> Arrays(JsonValue o, string key, string path, List<string> p)
        {
            var v = o[key];
            if (v == null || v.Kind != JsonKind.Array || v.Items.Count == 0) { p.Add(path + "：" + key + " は配列（1 つ以上）。"); return new int[0][]; }
            return v.Items.Select((x, i) => IntArray(x, path + "." + key + "[" + i + "]", p)).ToList();
        }

        private static int[] IntArray(JsonValue v, string path, List<string> p)
        {
            if (v.Kind != JsonKind.Array || v.Items.Any(x => x.Kind != JsonKind.Number || Math.Floor(x.AsNumber) != x.AsNumber))
            {
                p.Add(path + " は整数の配列。");
                return new int[0];
            }
            return v.Items.Select(x => (int)x.AsNumber).ToArray();
        }

        private static IReadOnlyDictionary<string, string> StringMap(JsonValue o, string key, string path, List<string> p)
        {
            var v = o[key];
            if (v == null || v.Kind != JsonKind.Object) { p.Add(path + "：" + key + " はオブジェクト。"); return new Dictionary<string, string>(); }
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var m in v.Members)
            {
                if (m.Value.Kind != JsonKind.String || string.IsNullOrWhiteSpace(m.Value.AsString)) { p.Add(path + "." + key + "." + m.Key + " は空でない文字列。"); continue; }
                d[m.Key] = m.Value.AsString;
            }
            return d;
        }

        private static IReadOnlyList<(string, string)> Replacements(JsonValue o, string path, List<string> p)
        {
            var v = o["replace"];
            if (v == null) return new (string, string)[0];
            if (v.Kind != JsonKind.Array) { p.Add(path + ".replace は配列。"); return new (string, string)[0]; }
            var list = new List<(string, string)>();
            foreach (var r in v.Items)
            {
                if (r.Kind != JsonKind.Object || r["from"] == null || r["to"] == null || r["from"].Kind != JsonKind.String || r["to"].Kind != JsonKind.String)
                {
                    p.Add(path + ".replace の要素は {\"from\": 文字列, \"to\": 文字列}。");
                    continue;
                }
                list.Add((r["from"].AsString, r["to"].AsString));
            }
            return list;
        }

        /// <summary>置き換えを当てたコード（from はちょうど 1 回現れること。違えば例外）。</summary>
        public static string ApplyReplace(string code, IEnumerable<(string from, string to)> replace)
        {
            foreach (var (from, to) in replace)
            {
                var first = code.IndexOf(from, StringComparison.Ordinal);
                if (first < 0 || code.IndexOf(from, first + 1, StringComparison.Ordinal) >= 0)
                    throw new FormatException("置き換える文字列「" + from + "」はちょうど 1 回現れること。");
                code = code.Substring(0, first) + to + code.Substring(first + from.Length);
            }
            return code;
        }
    }
}
