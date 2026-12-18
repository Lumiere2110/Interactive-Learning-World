using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Algo.Basics;
using ILW.Algo.Core;
using ILW.Algo.Searching;
using ILW.Algo.Sorting;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
using NUnit.Framework;

namespace ILW.Tests.Pure.Lab
{
    /// <summary>
    /// LAB の教材データ（理論・コードの説明・文章・問題）と、問題の主張の機械による確認。
    /// エンジンの一覧（AlgorithmCatalog）のすべての教材について同じことを確かめる。
    /// </summary>
    public class AlgorithmContentTests
    {
        public static IEnumerable<TestCaseData> Algorithms() =>
            AlgorithmCatalog.All.Select(a => new TestCaseData(a.Id).SetName("{m}(" + a.Id + ")"));

        private static AlgorithmContent Load(string id) => CVerifyTests.Content(AlgorithmCatalog.Get(id));

        [TestCaseSource(nameof(Algorithms))]
        public void 教材データに不備が無く_理論の項目とすべての変種の計算量がそろっている(string id)
        {
            AlgorithmContent c = null;
            try { c = Load(id); }
            catch (LabContentException e) { Assert.Fail(string.Join("\n", e.Problems)); }
            Assert.AreEqual(id, c.Id);
            Assert.AreEqual("verified", c.Status);
            Assert.IsNotEmpty(c.Theory.Preconditions);
            Assert.IsTrue(c.Variants.All(v => v.Complexity != null && v.Entry != null));
        }

        [TestCaseSource(nameof(Algorithms))]
        public void 処理の説明の文は_すべての処理で値が埋まり_鍵と値の名前はエンジンの宣言どおり(string id)
        {
            var a = AlgorithmCatalog.Get(id);
            var c = Load(id);
            var cases = CVerifyTests.CasesFor(a).Take(200).ToList();
            var targets = CVerifyTests.TargetsFor(cases);
            foreach (var v in a.VariantIds)
                for (var ci = 0; ci < cases.Count; ci++)
                {
                    var t = a.Run(cases[ci], v, targets[ci]);
                    for (var k = 0; k <= t.Length; k++)
                    {
                        var e = t.EventAt(k);
                        if (e != null)
                        {
                            Assert.IsTrue(a.TextKeys.ContainsKey(e.TextKey), e.ToString());
                            CollectionAssert.AreEquivalent(a.TextKeys[e.TextKey], e.TextArgs.Keys, e.TextKey);
                        }
                        var s = Narration.Describe(c, t, k);
                        Assert.IsFalse(s.Contains("{"), s);
                    }
                }
        }

        [TestCaseSource(nameof(Algorithms))]
        public void 例の入力は実験で使える長さ(string id)
        {
            var c = Load(id);
            Assert.IsTrue(c.Theory.Examples.All(x => x.Length >= c.MinSize && x.Length <= c.MaxSize));
        }

        [Test]
        public void バブルソートの説明の文の例()
        {
            var c = Load(BubbleSort.Id);
            var t = BubbleSort.Run(new[] { 5, 1, 4, 4, 2, 8 }, BubbleVariant.Basic);
            StringAssert.Contains("a[0] = 5 と a[1] = 1 を比べる。5 > 1 なので入れ替える", Narration.Describe(c, t, 2));
            Assert.AreEqual("O(n²)", c.Variant("basic").Complexity.Best, "基本形は最良でも n(n−1)/2 回比べる");
            Assert.AreEqual("O(n)", c.Variant("early").Complexity.Best, "途中で終わる形は整列済みで n−1 回");
        }

        [Test]
        public void 選択ソートの説明の文の例と_安定でないという記述()
        {
            var c = Load(SelectionSort.Id);
            var t = SelectionSort.Instance.Run(new[] { 5, 1, 4 }, "basic");
            // 位置 3：最初の比較（パス → 最小の候補 → 比較）
            StringAssert.Contains("a[1] = 1 と最小の候補 a[0] = 5 を比べる。1 < 5 なので、最小の候補を a[1] にする", Narration.Describe(c, t, 3));
            Assert.AreEqual(false, c.Variant("basic").Complexity.Stable);
            Assert.AreEqual("最小の候補（min）", c.Texts["pointer_min"]);
        }

        // ---------------------------------------------------------------- 問題の主張を機械で確かめる

        [TestCaseSource(nameof(Algorithms))]
        public void 手で作った問題の選択肢の主張は_エンジン_gcc_安定性の確認ですべて正しい(string id)
        {
            var c = Load(id);
            var checkedCount = 0;
            foreach (var item in c.Quiz)
                foreach (var choice in item.Choices)
                {
                    var where = item.Id + "「" + choice.Text + "」";
                    var v = choice.Verify;
                    var algorithm = AlgorithmCatalog.Get(v.Algorithm ?? id);
                    var target = v.Target ?? 0;
                    if (algorithm is IStructureAlgorithm st)
                    {
                        CheckStructure(st, c, v, where);
                        checkedCount++;
                        continue;
                    }
                    var input = v.Input ?? Make(v.Make, v.N);
                    switch (v.Mode)
                    {
                        case "engine":
                            var (cmp, sw, sorted) = algorithm.Count(input, v.Variant, target);
                            if (v.Comparisons.HasValue) Assert.AreEqual(v.Comparisons.Value, cmp, where + "：比較の回数");
                            if (v.Swaps.HasValue) Assert.AreEqual(v.Swaps.Value, sw, where + "：入れ替えの回数");
                            if (v.Output != null) CollectionAssert.AreEqual(v.Output, sorted, where);
                            if (v.Writes.HasValue || v.Result.HasValue || v.LineCount.HasValue)
                            {
                                var tr = algorithm.Run(input, v.Variant, target);
                                if (v.Writes.HasValue) Assert.AreEqual(v.Writes.Value, tr.Totals.Writes, where + "：書き込みの回数");
                                if (v.Result.HasValue) Assert.AreEqual(v.Result.Value, tr.ReturnValue(), where + "：返す値");
                                if (v.LineCount.HasValue) Assert.AreEqual(v.LineCount.Value, tr.Events.Count(e => e.LineId == v.Line), where + "：" + v.Line + " の回数");
                            }
                            break;
                        case "stable":
                            var stable = v.Op != null ? BubbleWithOpIsStable(input, v.Op) : EngineIsStable(algorithm, v.Variant, input);
                            Assert.AreEqual(v.ExpectStable, stable, where);
                            break;
                        case "c":
                            Gcc.RequireOrIgnore();
                            var variant = AlgorithmContentOf(algorithm, c).Variant(v.Variant);
                            var raw = string.Join("\n", CVerifyTests.LoadCode(algorithm.Id, variant.CodeFile).RawLines);
                            var code = CCode.Parse(AlgorithmContent.ApplyReplace(raw, v.Replace));
                            var run = Gcc.RunSort(code.Instrumented(), new[] { input }, true, variant.Entry, algorithm.ReturnsValue,
                                algorithm.UsesTarget ? new[] { target } : null)[0];
                            var output = Gcc.Output(run);
                            if (v.Output != null) CollectionAssert.AreEqual(v.Output, output, where);
                            if (v.Sorted.HasValue) Assert.AreEqual(v.Sorted.Value, output.SequenceEqual(output.OrderBy(x => x)), where + "：小さい順か");
                            if (v.Descending.HasValue) Assert.AreEqual(v.Descending.Value, output.SequenceEqual(output.OrderByDescending(x => x)), where);
                            if (v.Comparisons.HasValue) Assert.AreEqual(v.Comparisons.Value, run.Count(l => l.StartsWith("@cmp", StringComparison.Ordinal)), where + "：比較の回数");
                            if (v.Swaps.HasValue) Assert.AreEqual(v.Swaps.Value, run.Count(l => l.StartsWith("@swap", StringComparison.Ordinal)), where + "：入れ替えの回数");
                            Assert.IsNull(v.Writes, where + "：書き込みの回数は engine で確かめる");
                            if (v.Result.HasValue) Assert.AreEqual("ret " + v.Result.Value, run.Single(l => l.StartsWith("ret ", StringComparison.Ordinal)), where + "：返す値");
                            if (v.LineCount.HasValue) Assert.AreEqual(v.LineCount.Value, run.Count(l => l.StartsWith("@" + v.Line + " ", StringComparison.Ordinal)), where + "：" + v.Line + " の回数");
                            break;
                        default:
                            Assert.Fail(where + "：確かめ方 " + v.Mode + " を知らない");
                            break;
                    }
                    checkedCount++;
                }
            Assert.AreEqual(c.Quiz.Sum(q => q.Choices.Count), checkedCount);
        }

        /// <summary>データ構造の問題：操作の並び（ops）を、エンジンか gcc（コード ＋ テスト用の main）で実行し、返す値の並び・最後の中身・行の回数を確かめる。</summary>
        private static void CheckStructure(IStructureAlgorithm st, AlgorithmContent c, Verify v, string where)
        {
            Assert.IsNotNull(v.Ops, where + "：データ構造の問題は ops で確かめる");
            Assert.IsTrue(v.Output == null && v.Sorted == null && v.Descending == null && v.Swaps == null && v.Result == null && v.ExpectStable == null,
                where + "：データ構造の問題で使えるのは returns・dump・comparisons・writes・line/count");
            var ops = v.Ops.Select(o => StructureOps.Parse(st, o)).ToArray();
            List<int> returns;
            string dump;
            Func<string, int> lineCount;
            if (v.Mode == "engine")
            {
                var tr = st.Run(ops, v.Variant);
                returns = tr.Events.Where(e => e.Kind == EventKind.Return).Select(e => e.Result).ToList();
                dump = st.Dump(tr.Final, v.Variant);
                lineCount = line => tr.Events.Count(e => e.LineId == line);
                if (v.Comparisons.HasValue) Assert.AreEqual(v.Comparisons.Value, tr.Totals.Comparisons, where + "：比較の回数");
                if (v.Writes.HasValue) Assert.AreEqual(v.Writes.Value, tr.Totals.Writes, where + "：書き込みの回数");
            }
            else if (v.Mode == "c")
            {
                Gcc.RequireOrIgnore();
                Assert.IsNull(v.Comparisons, where + "：比較の回数は engine で確かめる");
                Assert.IsNull(v.Writes, where + "：書き込みの回数は engine で確かめる");
                var variant = AlgorithmContentOf(st, c).Variant(v.Variant);
                var raw = string.Join("\n", CVerifyTests.LoadCode(st.Id, variant.CodeFile).RawLines);
                var code = CCode.Parse(AlgorithmContent.ApplyReplace(raw, v.Replace));
                var program = code.Instrumented(false) + "\n" + File.ReadAllText(Path.Combine(CVerifyTests.Dir(st.Id), variant.Harness));
                var run = Gcc.RunProgram(program, new[] { ops })[0];
                returns = run.Where(l => l.StartsWith("ret ", StringComparison.Ordinal)).Select(l => int.Parse(l.Substring(4), System.Globalization.CultureInfo.InvariantCulture)).ToList();
                dump = run.Last().Substring("end |".Length);
                lineCount = line => run.Count(l => l.StartsWith("@" + line + " ", StringComparison.Ordinal));
            }
            else
            {
                Assert.Fail(where + "：データ構造の確かめ方は engine か c");
                return;
            }
            if (v.Returns != null) CollectionAssert.AreEqual(v.Returns, returns, where + "：返す値の並び");
            if (v.Dump != null) Assert.AreEqual(v.Dump, dump.Trim(), where + "：最後の中身");
            if (v.LineCount.HasValue) Assert.AreEqual(v.LineCount.Value, lineCount(v.Line), where + "：" + v.Line + " の回数");
        }

        private static AlgorithmContent AlgorithmContentOf(IArrayAlgorithm a, AlgorithmContent current) => a.Id == current.Id ? current : Load(a.Id);

        private static int[] Make(string make, int n)
        {
            switch (make)
            {
                case "sorted": return Enumerable.Range(1, n).ToArray();
                case "reversed": return Enumerable.Range(1, n).Reverse().ToArray();
                case "rotated": return Enumerable.Range(2, n - 1).Concat(new[] { 1 }).ToArray(); // 2, 3, …, n, 1
                default: throw new ArgumentException("make " + make);
            }
        }

        /// <summary>同じ値どうしの元の順番が保たれるか（入れ替えと書き込みを、元の位置の印に当てて調べる）。</summary>
        public static bool EngineIsStable(IArrayAlgorithm a, string variant, int[] input) =>
            ILW.Tests.Pure.Algo.MoreSortsTests.Stable(a, input); // 入れ替えと書き込みの両方を追う（変種は basic だけを使う）

        /// <summary>
        /// 比較を op に変えたバブルソート（基本形）が安定かどうか（テストの中で別に書いた確認：値に元の順番の印を付けて並べ、
        /// 同じ値どうしの印の順が保たれるか）。「> を >= に変えると安定でなくなる」という問題の確認に使う。
        /// </summary>
        private static bool BubbleWithOpIsStable(int[] input, string op)
        {
            var items = input.Select((v, i) => (v, i)).ToArray();
            var n = items.Length;
            for (var i = 0; i < n - 1; i++)
                for (var j = 0; j < n - 1 - i; j++)
                {
                    var swap = op == ">" ? items[j].v > items[j + 1].v : op == ">=" ? items[j].v >= items[j + 1].v : throw new ArgumentException(op);
                    if (swap) (items[j], items[j + 1]) = (items[j + 1], items[j]);
                }
            for (var p = 0; p + 1 < n; p++)
                if (items[p].v == items[p + 1].v && items[p].i > items[p + 1].i) return false;
            return true;
        }

        [TestCaseSource(nameof(Algorithms))]
        public void 問題に見せるコードは置き換えが当たり_印は残らない(string id)
        {
            var c = Load(id);
            foreach (var item in c.Quiz.Where(q => q.CodeVariant != null))
            {
                var q = AlgorithmQuiz.Authored(item.Kind, c.Quiz.Where(x => x.Kind == item.Kind).ToList().IndexOf(item), c, f => CVerifyTests.LoadCode(id, f));
                Assert.IsNotNull(q.Code, item.Id);
                Assert.IsFalse(q.Code.Any(l => l.Contains("/*@")), item.Id);
            }
        }

        // ---------------------------------------------------------------- 読み込みの検査が働くこと

        private static string BubbleJson => File.ReadAllText(Path.Combine(CVerifyTests.Dir(BubbleSort.Id), "content.json"));

        private static AlgorithmContent ParseBubble(string json) =>
            AlgorithmContent.Parse(json, "x.json", AlgorithmCatalog.RequiredTexts(BubbleSort.Instance), f => CVerifyTests.LoadCode(BubbleSort.Id, f));

        [Test]
        public void 不備のあるデータはすべて並べて知らせる()
        {
            var json = BubbleJson
                .Replace("\"definition\":", "\"definitionX\":")                       // 理論の項目が無い
                .Replace("\"reason\": \"この行は、a[j] に右の値を入れる正しい行。\"", "\"reason\": \"\"") // 理由が空
                .Replace("{k} 回目のパス（i = {i}）", "{k} 回目のパス（i = {zz}）");           // 渡さない値
            var e = Assert.Throws<LabContentException>(() => ParseBubble(json));
            var text = string.Join("\n", e.Problems);
            StringAssert.Contains("definitionX", text);
            StringAssert.Contains("definition", text);
            StringAssert.Contains("reason", text);
            StringAssert.Contains("{zz}", text);
        }

        [Test]
        public void コードの行に説明が無ければ知らせる()
        {
            var e = Assert.Throws<LabContentException>(() => ParseBubble(BubbleJson.Replace("\"match\": \"break;\"", "\"match\": \"breakX;\"")));
            StringAssert.Contains("break;", string.Join("\n", e.Problems));
        }

        [Test]
        public void 名前の付いた位置の名前の文が無ければ知らせる()
        {
            var sel = File.ReadAllText(Path.Combine(CVerifyTests.Dir(SelectionSort.Id), "content.json")).Replace("\"pointer_min\":", "\"pointer_minX\":");
            var e = Assert.Throws<LabContentException>(() => AlgorithmContent.Parse(sel, "x.json",
                AlgorithmCatalog.RequiredTexts(SelectionSort.Instance), f => CVerifyTests.LoadCode(SelectionSort.Id, f)));
            StringAssert.Contains("pointer_min", string.Join("\n", e.Problems));
        }
    }

    public class AlgorithmQuizTests
    {
        public static IEnumerable<TestCaseData> Algorithms() => AlgorithmContentTests.Algorithms();

        [TestCaseSource(nameof(Algorithms))]
        public void 予測の問題は_正解がエンジンの結果で_選択肢は重ならない(string id)
        {
            var a = AlgorithmCatalog.Get(id);
            var c = CVerifyTests.Content(a);
            for (var number = 0; number < 200; number++)
            {
                var q = AlgorithmQuiz.Predict(a, c, number);
                Assert.AreEqual(1, q.Choices.Count(x => x.Correct));
                Assert.GreaterOrEqual(q.Choices.Count, 3);
                Assert.AreEqual(q.Choices.Count, q.Choices.Select(x => x.Text).Distinct().Count());
                Assert.IsFalse(q.Prompt.Contains("{") || q.Choices.Any(x => x.Reason.Contains("{")), q.Prompt);
                if (a.ReturnsValue)
                {
                    CheckReturnQuestion(a, q);
                    continue;
                }
                var pass = int.Parse(System.Text.RegularExpressions.Regex.Match(q.Prompt, @"(\d+) 回目の").Groups[1].Value) - 1;
                var t = a.Run(q.Array, a.VariantIds[0]);
                // パスの区切り（ここで別に数える）：Pass の処理の直前、または記録の終わり
                var starts = Enumerable.Range(0, t.Length).Where(k => t.Events[k].Kind == EventKind.Pass).ToList();
                var ends = starts.Skip(1).Concat(new[] { t.Length }).ToList();
                if (a is IStructureAlgorithm st)
                {
                    // データ構造：中身の見せ方（Show）で比べる。間違いの選択肢も同じ記録の本当の中身（始める前・各操作の後）
                    string Show(ArrayState x) => st.Show(x, st.VariantIds[0]);
                    var named = st.VariantIds.Count > 1 ? "（" + c.Variant(st.VariantIds[0]).Label + "）" : ""; // 書き方が複数なら、どの書き方かを問題に書く
                    StringAssert.StartsWith("空の" + c.Title + named + "に、" + StructureOps.FormatAll(st, q.Array) + " の順に操作する。", q.Prompt);
                    Assert.AreEqual(Show(t.StateAt(ends[pass])), q.CorrectChoice.Text, q.Prompt);
                    var realS = new HashSet<string> { Show(t.Final), Show(t.StateAt(0)) };
                    foreach (var e in ends) realS.Add(Show(t.StateAt(e)));
                    Assert.IsTrue(q.Choices.All(x => realS.Contains(x.Text)), q.Prompt);
                    continue;
                }
                Assert.AreEqual(string.Join(", ", t.StateAt(ends[pass]).Values), q.CorrectChoice.Text, q.Prompt);
                // 間違いの選択肢は、同じ記録の中の本当の状態（理由の「1 回多い／少ない」「並べ終えた後」が正しい）
                var real = new HashSet<string> { string.Join(", ", t.Final.Values), string.Join(", ", q.Array) };
                foreach (var e in ends) real.Add(string.Join(", ", t.StateAt(e).Values));
                Assert.IsTrue(q.Choices.All(x => real.Contains(x.Text)), q.Prompt);
            }
        }

        /// <summary>
        /// 返す値の問題：正解はここで別に求めた値、間違いの答えの理由に書いた数値もここで別に確かめる。
        /// </summary>
        private static void CheckReturnQuestion(IArrayAlgorithm a, QuizQuestion q)
        {
            var arr = q.Array.ToArray();
            var x = int.Parse(System.Text.RegularExpressions.Regex.Match(q.Prompt, @"x = (-?\d+)").Success
                ? System.Text.RegularExpressions.Regex.Match(q.Prompt, @"x = (-?\d+)").Groups[1].Value : "0");
            int expected;
            switch (a.Id)
            {
                case LoopProgram.Id: expected = arr.Sum(); break;
                case LinearSearch.Id: expected = System.Array.IndexOf(arr, x); break;
                case BinarySearch.Id:
                    expected = int.Parse(q.CorrectChoice.Text);
                    Assert.IsTrue(expected == -1 ? !arr.Contains(x) : arr[expected] == x, q.Prompt);
                    break;
                default: Assert.Fail("返す値の確かめ方が無い：" + a.Id); return;
            }
            Assert.AreEqual(expected.ToString(), q.CorrectChoice.Text, q.Prompt);
            foreach (var w in q.Choices.Where(z => !z.Correct))
            {
                var v = int.Parse(w.Text);
                if (w.Reason.Contains("より小さい値の数")) Assert.AreEqual(arr.Count(z => z < x), v, w.Reason);
                if (w.Reason.Contains("と等しくない")) Assert.AreNotEqual(x, arr[v], w.Reason);
                if (w.Reason.Contains("だけの合計")) Assert.AreEqual(arr.Take(arr.Length - 1).Sum(), v, w.Reason);
                if (w.Reason.Contains("繰り返した回数")) Assert.AreEqual(arr.Length, v, w.Reason);
                if (w.Reason.Contains("も " + x + " だが")) Assert.AreEqual(x, arr[v], w.Reason);
            }
        }

        [TestCaseSource(nameof(Algorithms))]
        public void 次の処理の問題は_比べた直後に起きる処理どおりに答えが決まる(string id)
        {
            var a = AlgorithmCatalog.Get(id);
            var c = CVerifyTests.Content(a);
            for (var number = 0; number < 200; number++)
            {
                var q = AlgorithmQuiz.Next(a, c, number);
                var e = q.Source;
                var s = q.Array;
                bool yes;
                switch (id)
                {
                    case BranchProgram.Id: yes = s[e.A] >= (e.TextKey.StartsWith("cond_a", StringComparison.Ordinal) ? 80 : 60); break;
                    case LoopProgram.Id: yes = e.Vars["i"] < s.Count; break;   // 条件 i < n
                    case LinearSearch.Id: yes = s[e.A] == int.Parse(e.TextArgs["x"]); break;
                    case BinarySearch.Id:
                        var bx = int.Parse(e.TextArgs["x"]);
                        yes = e.TextKey.StartsWith("eq", StringComparison.Ordinal) ? s[e.A] == bx : s[e.A] < bx;
                        break;
                    case BubbleSort.Id: yes = s[e.A] > s[e.B]; break;           // 左が大きいと入れ替える
                    case SelectionSort.Id: yes = s[e.A] < s[e.B]; break;        // 候補より小さいと候補を変える
                    case InsertionSort.Id: yes = s[e.A] > e.Vars["key"]; break; // key より大きいと右へずらす
                    case MergeSort.Id: yes = s[e.A] <= s[e.B]; break;           // 左が右以下なら左から取る
                    case QuickSort.Id: yes = s[e.A] < s[e.B]; break;            // ピボット（a[hi]）より小さいと左へ
                    // データ構造：条件を、処理に付いた変数の値からここで別に計算する
                    case ILW.Algo.Structures.Stack.Id:
                        yes = e.TextKey.StartsWith("full", StringComparison.Ordinal) ? e.Vars["top"] == 8 : e.Vars["top"] == 0;
                        break;
                    case ILW.Algo.Structures.Queue.Id:
                        yes = e.TextKey.StartsWith("full", StringComparison.Ordinal) ? e.Vars["count"] == 6 : e.Vars["count"] == 0;
                        break;
                    case ILW.Algo.Structures.ArrayList.Id:
                        int ai = e.Vars["i"], an = e.Vars["n"];
                        yes = e.TextKey.StartsWith("icheck", StringComparison.Ordinal) ? an == 8 || ai < 0 || ai > an : ai < 0 || ai >= an;
                        break;
                    case ILW.Algo.Structures.LinkedList.Id: yes = s[e.A] == int.Parse(e.TextArgs["x"]); break; // 値が x と等しいか
                    case ILW.Algo.Structures.HashTable.Id:
                        if (e.Kind == EventKind.Compare) { yes = s[e.A] == int.Parse(e.TextArgs["x"]); break; }
                        // 空かどうか：空でないと言うなら、その場所の値が文の値と同じこと
                        var slot = int.Parse(e.TextArgs["s"]);
                        yes = e.TextArgs["v"] == "空";
                        if (!yes) Assert.AreEqual(e.TextArgs["v"], s[slot].ToString(System.Globalization.CultureInfo.InvariantCulture), q.Prompt);
                        Assert.AreEqual(slot, (int.Parse(e.TextArgs["x"]) % 7 + e.Vars["i"]) % 7, q.Prompt); // 場所は (x % 7 + i) % 7
                        break;
                    case ILW.Algo.Trees.BinarySearchTree.Id:
                    {
                        // 等しいか（eq・ieq・req）、x が今のノードの値より小さいか（lt・ilt・rlt）
                        var tx = int.Parse(e.TextArgs["x"]);
                        Assert.AreEqual(e.TextArgs["v"], s[e.A].ToString(System.Globalization.CultureInfo.InvariantCulture), q.Prompt);
                        yes = e.TextKey.Contains("eq_") ? s[e.A] == tx : tx < s[e.A];
                        break;
                    }
                    case ILW.Algo.Trees.BinaryTree.Id:
                        // find：値が x と等しいか。height：左の高さ l が右の高さ r より大きいか
                        yes = e.Kind == EventKind.Compare ? s[e.A] == int.Parse(e.TextArgs["x"]) : e.Vars["l"] > e.Vars["r"];
                        break;
                    case ILW.Algo.Trees.TreeTraversal.Id: yes = int.Parse(e.TextArgs["x"]) < s[e.A]; break; // add：x が今のノードの値より小さいか
                    case ILW.Algo.Trees.MinHeap.Id:
                        // pick：右の子（A）が左の子（B）より小さいか。upcmp・downcmp：上の位置（A）の値が下の位置（B）以下か
                        yes = e.TextKey.StartsWith("pick", StringComparison.Ordinal) ? s[e.A] < s[e.B] : s[e.A] <= s[e.B];
                        if (e.TextKey.StartsWith("pick", StringComparison.Ordinal)) Assert.AreEqual(e.B + 1, e.A, q.Prompt + "：右の子は左の子の隣");
                        else Assert.AreEqual(e.A, (e.B - 1) / 2, q.Prompt + "：上の位置は下の位置の親");
                        break;
                    default: Assert.Fail("判定が無い：" + id); return;
                }
                Assert.AreEqual(yes ? "yes" : "no", q.CorrectChoice.Id, q.Prompt);
                Assert.IsFalse(q.Prompt.Contains("{"), q.Prompt);
            }
        }

        [Test]
        public void 間違えると_選んだものの理由と正解の理由の両方が出る()
        {
            var a = BubbleSort.Instance;
            var q = AlgorithmQuiz.Predict(a, CVerifyTests.Content(a), 1);
            var wrong = q.Choices.First(x => !x.Correct);
            var g = q.Grade(wrong.Id);
            Assert.IsFalse(g.Correct);
            Assert.AreEqual(2, g.Details.Count);
            StringAssert.Contains(wrong.Reason, g.Details[0]);
            StringAssert.Contains(q.CorrectChoice.Reason, g.Details[1]);
            Assert.IsTrue(q.Grade(q.CorrectChoice.Id).Correct);
            Assert.Throws<ArgumentException>(() => q.Grade("無い"));
        }

        [TestCaseSource(nameof(Algorithms))]
        public void 同じ種類と番号なら同じ問題で_6種類すべて出せる(string id)
        {
            var a = AlgorithmCatalog.Get(id);
            var c = CVerifyTests.Content(a);
            foreach (var kind in QuizKinds.All)
            {
                var x = AlgorithmQuiz.Make(a, kind, 3, c, f => CVerifyTests.LoadCode(id, f));
                var y = AlgorithmQuiz.Make(a, kind, 3, c, f => CVerifyTests.LoadCode(id, f));
                Assert.AreEqual(x.Prompt, y.Prompt, kind);
                CollectionAssert.AreEqual(x.Choices.Select(z => z.Text), y.Choices.Select(z => z.Text), kind);
            }
        }
    }
}
