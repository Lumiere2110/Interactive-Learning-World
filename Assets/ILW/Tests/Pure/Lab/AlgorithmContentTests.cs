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
            foreach (var v in a.VariantIds)
            {
                // グラフの最小全域木は書き方で実行の操作が違う（prim・kruskal）ので、ケースは書き方ごとに作る
                var cases = CVerifyTests.CasesFor(a, v).Take(200).ToList();
                var targets = CVerifyTests.TargetsFor(cases);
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
                var run = Gcc.RunProgram(program, new[] { ops }, st is IGraphAlgorithm)[0];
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
            // グラフは中身が長いので、「…」で始まる dump は終わりの部分（調べた結果の配列）だけを比べる
            if (v.Dump != null && v.Dump.StartsWith("…", StringComparison.Ordinal))
                StringAssert.EndsWith(" " + v.Dump.Substring(1).Trim(), dump.Trim(), where + "：最後の中身（終わりの部分）");
            else if (v.Dump != null) Assert.AreEqual(v.Dump, dump.Trim(), where + "：最後の中身");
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
                if (a is ILW.Algo.Core.IGraphAlgorithm graph)
                {
                    CheckGraphQuestion(graph, c, q);
                    continue;
                }
                if (a is IGridAlgorithm grid)
                {
                    CheckOptimizationQuestion(grid, q);
                    continue;
                }
                if (a is IRecursionAlgorithm || a is IStringSearchAlgorithm)
                {
                    CheckAppliedQuestion(a, c, q);
                    continue;
                }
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
        /// グラフの予測の問題：正解と、間違いの理由に書いた計算を、エンジンとは別の計算（GraphModels）で確かめる。
        /// </summary>
        /// <summary>
        /// 第 6 段階の予測の問題：正解と間違いの理由の計算を、エンジンとは別の計算（定義どおりの式・.NET の文字列の比較）で確かめる。
        /// </summary>
        /// <summary>
        /// 最適化研究室の予測の問題：正解と、間違いの理由に書いた勘違いの計算を、総当たりの計算（OptimizationModels）で確かめる。
        /// </summary>
        private static void CheckOptimizationQuestion(IGridAlgorithm g, QuizQuestion q)
        {
            string R(int v) => v < 0 ? "−1（払えない）" : v.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var d = q.Array.Select(StructureOps.Decode).ToList();
            var last = d.Last();
            var wrong = q.Choices.Where(x => !x.Correct).ToList();
            StringAssert.EndsWith(StructureOps.Format(g, q.Array.Last()) + " が返す値は？", q.Prompt);
            void Wrong(string key, int value)
            {
                var w = wrong.Where(x => x.Reason.Contains(key)).ToList();
                Assert.LessOrEqual(w.Count, 1, key);
                // 正解や別の間違いと同じ値になった選択肢は出さない（その場合は見つからなくてよい）
                if (w.Count == 1) Assert.AreEqual(R(value), w[0].Text, q.Prompt + "：" + key);
            }
            if (g is ILW.Algo.Applied.AStar astar)
            {
                string Way(int v) => v < 0 ? "−1（道が無い）" : v.ToString(System.Globalization.CultureInfo.InvariantCulture);
                var m = astar.MapOf(q.Array);
                var dist = ILW.Tests.Pure.Algo.AStarModels.BfsDistance(m);
                var isAstar = !q.Prompt.Contains("h = 0");
                Assert.AreEqual(Way(dist), q.CorrectChoice.Text, q.Prompt);
                void WrongWay(string key, int value)
                {
                    var w = wrong.Where(x => x.Reason.Contains(key)).ToList();
                    Assert.LessOrEqual(w.Count, 1, key);
                    if (w.Count == 1) Assert.AreEqual(Way(value), w[0].Text, q.Prompt + "：" + key);
                }
                WrongWay("マンハッタン距離", System.Math.Abs(m.Sx - m.Gx) + System.Math.Abs(m.Sy - m.Gy));
                WrongWay("調べたマスの数", ILW.Tests.Pure.Algo.AStarModels.Search(m, isAstar).order.Count);
                if (dist >= 0) WrongWay("スタートも数えた", dist + 1);
                Assert.AreEqual(wrong.Count, wrong.Count(x => x.Reason.Contains("マンハッタン距離") || x.Reason.Contains("調べたマスの数") || x.Reason.Contains("スタートも数えた")));
                return;
            }
            if (g is ILW.Algo.Applied.Queens)
            {
                var n = last.a;
                Assert.AreEqual(R(ILW.Tests.Pure.Algo.OptimizationModels.QueensByPermutations(n).Count), q.CorrectChoice.Text, q.Prompt);
                Wrong("斜めを調べず", ILW.Tests.Pure.Algo.OptimizationModels.Factorial(n));
                Wrong("片方の向き", ILW.Tests.Pure.Algo.OptimizationModels.QueensByPermutations(n, true).Count);
                Wrong("最初の解", 1);
                Assert.AreEqual(wrong.Count, wrong.Count(x => x.Reason.Contains("斜めを調べず") || x.Reason.Contains("片方の向き") || x.Reason.Contains("最初の解")));
                return;
            }
            if (last.code == 2)
            {
                var coins = d.Where(x => x.code == 1).Select(x => x.a).ToList();
                var x0 = last.a;
                StringAssert.Contains("硬貨 " + string.Join("・", coins) + " で " + x0 + " を払う", q.Prompt);
                var min = ILW.Tests.Pure.Algo.OptimizationModels.MinCoinsBrute(coins, x0);
                var largest = ILW.Tests.Pure.Algo.OptimizationModels.LargestFirst(coins, x0);
                Wrong("小さい硬貨から", ILW.Tests.Pure.Algo.OptimizationModels.SmallestFirst(coins, x0));
                if (g is ILW.Algo.Applied.Greedy)
                {
                    Assert.AreEqual(R(largest), q.CorrectChoice.Text, q.Prompt);
                    Wrong("最少の枚数", min);
                    Wrong("いちばん大きい硬貨の枚数だけ", x0 / coins.Max());
                    return;
                }
                Assert.AreEqual(R(min), q.CorrectChoice.Text, q.Prompt);
                Wrong("大きい硬貨から", largest);
                Wrong("dp[0] = 1", min < 0 ? -1 : min + 1);
                return;
            }
            if (last.code == 4 && g is ILW.Algo.Applied.Greedy)
            {
                var tasks = d.Where(x => x.code == 3).Select(x => (x.a, x.b)).ToList();
                Assert.AreEqual(R(ILW.Tests.Pure.Algo.OptimizationModels.MaxIntervals(tasks)), q.CorrectChoice.Text, q.Prompt);
                Wrong("開始がいちばん早い", ILW.Tests.Pure.Algo.OptimizationModels.PickInOrder(tasks, (s, t) => s.a != t.a ? s.a.CompareTo(t.a) : s.b.CompareTo(t.b)));
                Wrong("いちばん短い", ILW.Tests.Pure.Algo.OptimizationModels.PickInOrder(tasks, (s, t) => s.b - s.a != t.b - t.a ? (s.b - s.a).CompareTo(t.b - t.a) : s.a.CompareTo(t.a)));
                Wrong("予定の数", tasks.Count);
                return;
            }
            var items = d.Where(x => x.code == 3).Select(x => (x.a, x.b)).ToList();
            var cap = last.a;
            Assert.AreEqual(R(ILW.Tests.Pure.Algo.OptimizationModels.KnapsackBrute(items, cap)), q.CorrectChoice.Text, q.Prompt);
            Wrong("価値の大きい", ILW.Tests.Pure.Algo.OptimizationModels.KnapInOrder(items, cap, (s, t) => s.Item2 != t.Item2 ? t.Item2.CompareTo(s.Item2) : s.Item1.CompareTo(t.Item1)));
            Wrong("重さあたり", ILW.Tests.Pure.Algo.OptimizationModels.KnapInOrder(items, cap, (s, t) => (t.Item2 * s.Item1).CompareTo(s.Item2 * t.Item1)));
            Wrong("何個でも", ILW.Tests.Pure.Algo.OptimizationModels.UnboundedBrute(items, cap));
        }

        private static void CheckAppliedQuestion(IArrayAlgorithm a, AlgorithmContent c, QuizQuestion q)
        {
            string Text(QuizChoice x) => x.Text;
            var wrong = q.Choices.Where(x => !x.Correct).ToList();
            if (a is IRecursionAlgorithm r)
            {
                var (code, n, _) = StructureOps.Decode(q.Array[0]);
                Assert.AreEqual(1, q.Array.Count);
                if (code == 1)
                {
                    StringAssert.Contains("返す値", q.Prompt);
                    Assert.AreEqual(ILW.Tests.Pure.Algo.AppliedModels.Factorial(n).ToString(), q.CorrectChoice.Text, q.Prompt);
                    foreach (var w in wrong)
                    {
                        var v = long.Parse(w.Text);
                        if (w.Reason.Contains("足し算")) Assert.AreEqual(n * (n + 1) / 2, v, q.Prompt);
                        else if (w.Reason.Contains("掛けるのを忘れて")) Assert.AreEqual(ILW.Tests.Pure.Algo.AppliedModels.Factorial(n - 1), v, q.Prompt);
                        else { StringAssert.Contains("1 つ多く", w.Reason); Assert.AreEqual(ILW.Tests.Pure.Algo.AppliedModels.Factorial(n + 1), v, q.Prompt); }
                    }
                    return;
                }
                StringAssert.Contains("calls", q.Prompt);
                Assert.AreEqual(ILW.Tests.Pure.Algo.AppliedModels.FibCallsByCounting(n).ToString(), q.CorrectChoice.Text, q.Prompt);
                foreach (var w in wrong)
                {
                    var v = int.Parse(w.Text);
                    if (w.Reason.Contains("1 回ずつ")) Assert.AreEqual(n + 1, v, q.Prompt);
                    else if (w.Reason.Contains("返す値")) Assert.AreEqual(ILW.Tests.Pure.Algo.AppliedModels.Fib(n), v, q.Prompt);
                    else { StringAssert.Contains("2^", w.Reason); Assert.AreEqual((1 << n) - 1, v, q.Prompt); }
                }
                return;
            }
            var g = (IStringSearchAlgorithm)a;
            var spec = StringSpec.FromOps(g, q.Array.ToArray());
            StringAssert.Contains("\"" + spec.Text + "\"", q.Prompt);
            var occ = ILW.Tests.Pure.Algo.AppliedModels.Occurrences(spec.Text, spec.Pattern);
            string P(IEnumerable<int> x) => x.Any() ? string.Join(", ", x) : "なし";
            Assert.AreEqual(P(occ), q.CorrectChoice.Text, q.Prompt);
            foreach (var w in wrong)
            {
                if (w.Reason.Contains("飛ばした")) Assert.AreEqual(P(ILW.Tests.Pure.Algo.AppliedModels.NonOverlapping(spec.Text, spec.Pattern)), Text(w), q.Prompt);
                else if (w.Reason.Contains("最後の文字")) Assert.AreEqual(P(occ.Select(s => s + spec.Pattern.Length - 1)), Text(w), q.Prompt);
                else
                {
                    StringAssert.Contains("1 文字目", w.Reason);
                    Assert.AreEqual(P(Enumerable.Range(0, spec.Text.Length - spec.Pattern.Length + 1).Where(i => spec.Text[i] == spec.Pattern[0])), Text(w), q.Prompt);
                }
            }
        }

        private static void CheckGraphQuestion(ILW.Algo.Core.IGraphAlgorithm g, AlgorithmContent c, QuizQuestion q)
        {
            var spec = ILW.Algo.Core.GraphSpec.FromOps(g, q.Array.ToArray());
            StringAssert.StartsWith(c.Title + "（" + c.Variant(g.VariantIds[0]).Label + "）：", q.Prompt);
            var s = spec.Source;
            var bfs = ILW.Tests.Pure.Algo.GraphModels.Bfs(spec, s);
            string correct;
            switch (g.Id)
            {
                case ILW.Algo.Graphs.BreadthFirst.Id: correct = ILW.Tests.Pure.Algo.GraphModels.Seq(bfs.order); break;
                case ILW.Algo.Graphs.DepthFirst.Id: correct = ILW.Tests.Pure.Algo.GraphModels.Seq(ILW.Tests.Pure.Algo.GraphModels.DfsRecursive(spec, s)); break;
                case ILW.Algo.Graphs.Dijkstra.Id: correct = ILW.Tests.Pure.Algo.GraphModels.DistSeq(ILW.Tests.Pure.Algo.GraphModels.ShortestDistances(spec, s)); break;
                default: correct = ILW.Tests.Pure.Algo.GraphModels.MstTotal(spec).ToString(System.Globalization.CultureInfo.InvariantCulture); break;
            }
            Assert.AreEqual(correct, q.CorrectChoice.Text, q.Prompt);
            var edges = ILW.Tests.Pure.Algo.GraphModels.UndirectedEdges(spec);
            foreach (var w in q.Choices.Where(x => !x.Correct))
            {
                string expected;
                if (w.Reason.Contains("深さ優先探索（再帰）") || (g.Id == ILW.Algo.Graphs.BreadthFirst.Id && w.Reason.Contains("再帰")))
                    expected = ILW.Tests.Pure.Algo.GraphModels.Seq(ILW.Tests.Pure.Algo.GraphModels.DfsRecursive(spec, s));
                else if (w.Reason.Contains("スタック")) expected = ILW.Tests.Pure.Algo.GraphModels.Seq(ILW.Tests.Pure.Algo.GraphModels.DfsStack(spec, s).order);
                else if (w.Reason.Contains("幅優先探索の順")) expected = ILW.Tests.Pure.Algo.GraphModels.Seq(bfs.order);
                else if (w.Reason.Contains("番号の小さい順に並べただけ")) expected = ILW.Tests.Pure.Algo.GraphModels.Seq(bfs.order.OrderBy(v => v)); // 行ける頂点はどの探索でも同じ
                else if (w.Reason.Contains("辺の本数を数えた")) expected = ILW.Tests.Pure.Algo.GraphModels.DistSeq(bfs.dist.Select(d => d < 0 ? 1000 : d));
                else if (w.Reason.Contains("書き直さなかった")) expected = ILW.Tests.Pure.Algo.GraphModels.DistSeq(ILW.Tests.Pure.Algo.GraphModels.NoUpdate(spec, s));
                else if (w.Reason.Contains("直接の辺の重みだけ")) expected = ILW.Tests.Pure.Algo.GraphModels.DistSeq(Enumerable.Range(0, spec.N).Select(v => v == s ? 0 : spec.W[s, v] != 0 ? spec.W[s, v] : 1000));
                else if (w.Reason.Contains("すべての辺の重みの合計")) expected = edges.Sum(e => e.w).ToString(System.Globalization.CultureInfo.InvariantCulture);
                else if (w.Reason.Contains("最短距離の合計")) expected = ILW.Tests.Pure.Algo.GraphModels.ShortestDistances(spec, s).Sum().ToString(System.Globalization.CultureInfo.InvariantCulture);
                else if (w.Reason.Contains("輪を考えずに")) expected = edges.Select(e => e.w).OrderBy(x => x).Take(spec.N - 1).Sum().ToString(System.Globalization.CultureInfo.InvariantCulture);
                else { Assert.Fail("理由の確かめ方が無い：" + w.Reason); return; }
                Assert.AreEqual(expected, w.Text, w.Reason);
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
                    // グラフ：条件を、文に入れた値からここで別に計算する（∞ は INF = 1000）
                    case ILW.Algo.Graphs.BreadthFirst.Id:
                    case ILW.Algo.Graphs.DepthFirst.Id:
                        Assert.IsTrue(e.TextKey.StartsWith("edge_", StringComparison.Ordinal), e.TextKey + "（最初の書き方は隣接行列）");
                        yes = e.TextArgs["a"] == "1" && e.TextArgs["s"] == "0"; // adj[u][v] == 1 && !seen[v]
                        Assert.AreEqual(int.Parse(e.TextArgs["u"]), e.Vars["u"], q.Prompt);
                        break;
                    case ILW.Algo.Graphs.Dijkstra.Id:
                    case ILW.Algo.Graphs.SpanningTree.Id:
                    {
                        int Num(string k) => e.TextArgs[k] == "∞" ? 1000 : int.Parse(e.TextArgs[k]);
                        if (e.TextKey.StartsWith("less_", StringComparison.Ordinal)) { yes = Num("di") < Num("du"); break; }
                        Assert.IsTrue(e.TextKey.StartsWith("relax_", StringComparison.Ordinal), e.TextKey);
                        // ダイクストラ法は候補 d[u] + w、プリム法は候補 w
                        Assert.AreEqual(id == ILW.Algo.Graphs.Dijkstra.Id ? Num("du") + Num("w") : Num("w"), Num("nd"), q.Prompt);
                        Assert.IsTrue(Num("w") >= 1 && Num("w") <= 9, q.Prompt);
                        yes = Num("nd") < Num("dv");
                        break;
                    }
                    // 第 6 段階：条件を、処理に付いた変数・文に入れた文字からここで別に計算する
                    case ILW.Algo.Applied.Recursion.Id:
                        yes = e.TextKey.StartsWith("fact", StringComparison.Ordinal) ? e.Vars["n"] == 0 : e.Vars["n"] <= 1;
                        break;
                    case ILW.Algo.Applied.StringSearch.Id:
                    {
                        // T[i] と P[j] が同じか（文の文字が、操作で作った文字列の文字と合っていることも確かめる）
                        // 今の中身（問題の文の T と P）から読む
                        var m = System.Text.RegularExpressions.Regex.Match(q.Prompt, "T = \"([abc]*)\"、パターン P = \"([abc]*)\"");
                        Assert.IsTrue(m.Success, q.Prompt);
                        var spec = new StringSpec { Text = m.Groups[1].Value, Pattern = m.Groups[2].Value };
                        int ti = int.Parse(e.TextArgs["i"]), pj = int.Parse(e.TextArgs["j"]);
                        Assert.AreEqual(spec.Text[ti].ToString(), e.TextArgs["a"], q.Prompt);
                        Assert.AreEqual(spec.Pattern[pj].ToString(), e.TextArgs["b"], q.Prompt);
                        yes = spec.Text[ti] == spec.Pattern[pj];
                        break;
                    }
                    // 最適化研究室（最初の書き方）：文に入れた値から条件を別に計算する（∞ は INF = 99）
                    case ILW.Algo.Applied.Greedy.Id:
                        yes = int.Parse(e.TextArgs["c"]) <= int.Parse(e.TextArgs["r"]); // coins[i] <= r
                        break;
                    case ILW.Algo.Applied.DynamicProgramming.Id:
                    {
                        int Num(string k) => e.TextArgs[k] == "∞" ? 99 : int.Parse(e.TextArgs[k]);
                        Assert.IsTrue(int.Parse(e.TextArgs["c"]) <= int.Parse(e.TextArgs["v"]), "使えない硬貨は問題にしない（use_big は結果の鍵ではない）");
                        yes = Num("d") + 1 < Num("cur"); // dp[v - c] + 1 < dp[v]
                        break;
                    }
                    case ILW.Algo.Applied.Queens.Id:
                    {
                        int row = int.Parse(e.TextArgs["row"]), col = int.Parse(e.TextArgs["col"]), r = int.Parse(e.TextArgs["r"]), qr = int.Parse(e.TextArgs["q"]);
                        Assert.Less(r, row, q.Prompt);
                        yes = qr == col || System.Math.Abs(qr - col) == row - r; // 同じ列か、同じ斜め
                        break;
                    }
                    case ILW.Algo.Applied.AStar.Id:
                    {
                        // f < bf、または f が同じで h < bh（∞ は INF = 99）。f = g + h も確かめる
                        int Num(string k) => e.TextArgs[k] == "∞" ? 99 : int.Parse(e.TextArgs[k]);
                        // 隣の歩数の比べ：進んだ歩数 ng < 今の g
                        if (e.TextKey.StartsWith("relax_", StringComparison.Ordinal)) { yes = Num("ng") < Num("gv"); break; }
                        Assert.IsTrue(e.TextKey.StartsWith("cand_", StringComparison.Ordinal), e.TextKey);
                        Assert.AreEqual(Num("g") + Num("h"), Num("f"), q.Prompt);
                        yes = Num("f") < Num("bf") || (Num("f") == Num("bf") && Num("h") < Num("bh"));
                        break;
                    }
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
