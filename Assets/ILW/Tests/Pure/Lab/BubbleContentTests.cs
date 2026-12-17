using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Algo.Core;
using ILW.Algo.Sorting;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
using ILW.Tests.Pure.Architecture;
using NUnit.Framework;

namespace ILW.Tests.Pure.Lab
{
    /// <summary>バブルソートの教材データ（理論・コードの説明・文章・問題）と、問題の主張の機械による確認。</summary>
    public class BubbleContentTests
    {
        private static string Dir => Path.Combine(AsmdefCatalog.FindProjectRoot(), "Assets", "ILW", "Resources", "Lab", "Algorithms", BubbleSort.Id);
        public static CCode LoadCode(string file) => CCode.Parse(File.ReadAllText(Path.Combine(Dir, file)));
        public static AlgorithmContent Load() =>
            AlgorithmContent.Parse(File.ReadAllText(Path.Combine(Dir, "content.json")), "content.json", SortNarration.RequiredTexts, LoadCode);

        private static BubbleVariant V(string id) => id == "basic" ? BubbleVariant.Basic : id == "early" ? BubbleVariant.EarlyExit
            : throw new ArgumentException("変種 " + id);

        [Test]
        public void 教材データに不備が無く_理論の項目とすべての変種の計算量がそろっている()
        {
            AlgorithmContent c = null;
            try { c = Load(); }
            catch (LabContentException e) { Assert.Fail(string.Join("\n", e.Problems)); }
            Assert.AreEqual(BubbleSort.Id, c.Id);
            Assert.AreEqual("verified", c.Status);
            Assert.AreEqual("sorting", c.Room);
            CollectionAssert.AreEquivalent(new[] { "basic", "early" }, c.Variants.Select(v => v.Id));
            Assert.IsNotEmpty(c.Theory.Preconditions);
            Assert.AreEqual("O(n²)", c.Variant("basic").Complexity.Best, "基本形は最良でも n(n−1)/2 回比べる");
            Assert.AreEqual("O(n)", c.Variant("early").Complexity.Best, "途中で終わる形は整列済みで n−1 回");
            Assert.IsTrue(c.Variants.All(v => v.Complexity.Stable && v.Complexity.InPlace));
        }

        [Test]
        public void 計算量の説明の数値は_エンジンで出した回数と一致する()
        {
            // 「基本形はいつも n(n−1)/2 回」「途中で終わる形は整列済みで n−1 回」「交換は転倒数」
            for (var n = 2; n <= 12; n++)
            {
                var random = ArrayInputs.Make(InputKind.Random, n, (ulong)n);
                Assert.AreEqual(n * (n - 1) / 2, BubbleSort.Run(random, BubbleVariant.Basic).Totals.Comparisons);
                Assert.AreEqual(n - 1, BubbleSort.Run(Enumerable.Range(1, n).ToArray(), BubbleVariant.EarlyExit).Totals.Comparisons);
                Assert.AreEqual(BubbleSort.Run(random, BubbleVariant.Basic).Totals.Swaps, BubbleSort.Run(random, BubbleVariant.EarlyExit).Totals.Swaps,
                    "途中で終えても、入れ替えの回数は変わらない");
            }
        }

        [Test]
        public void 処理の説明の文は_すべての処理で値が埋まる()
        {
            var c = Load();
            foreach (var v in new[] { BubbleVariant.Basic, BubbleVariant.EarlyExit })
            {
                var t = BubbleSort.Run(new[] { 5, 1, 4, 4, 2, 8 }, v);
                for (var k = 0; k <= t.Length; k++)
                {
                    var s = SortNarration.Describe(c, t, k);
                    Assert.IsFalse(s.Contains("{"), s);
                }
                StringAssert.Contains("a[0] = 5 と a[1] = 1 を比べる。5 > 1 なので入れ替える", SortNarration.Describe(c, t, 2));
            }
        }

        [Test]
        public void 例の入力は理論で使える長さ()
        {
            var c = Load();
            Assert.IsTrue(c.Theory.Examples.All(x => x.Length >= c.MinSize && x.Length <= c.MaxSize));
        }

        // ---------------------------------------------------------------- 問題の主張を機械で確かめる

        [Test]
        public void 手で作った問題の選択肢の主張は_エンジン_gcc_安定性の確認ですべて正しい()
        {
            var c = Load();
            var checkedCount = 0;
            foreach (var item in c.Quiz)
                foreach (var choice in item.Choices)
                {
                    var where = item.Id + "「" + choice.Text + "」";
                    var v = choice.Verify;
                    var input = v.Input ?? Make(v.Make, v.N);
                    switch (v.Mode)
                    {
                        case "engine":
                            var (cmp, sw, sorted) = BubbleSort.Count(input, V(v.Variant));
                            if (v.Comparisons.HasValue) Assert.AreEqual(v.Comparisons.Value, cmp, where);
                            if (v.Swaps.HasValue) Assert.AreEqual(v.Swaps.Value, sw, where);
                            if (v.Output != null) CollectionAssert.AreEqual(v.Output, sorted, where);
                            break;
                        case "stable":
                            Assert.AreEqual(v.ExpectStable, IsStable(input, v.Op), where);
                            break;
                        case "c":
                            Gcc.RequireOrIgnore();
                            var raw = string.Join("\n", LoadCode(c.Variant(v.Variant).CodeFile).RawLines);
                            var code = CCode.Parse(AlgorithmContent.ApplyReplace(raw, v.Replace));
                            var run = Gcc.RunSort(code.Instrumented(), new[] { input }, instrumented: true)[0];
                            var output = Gcc.Output(run);
                            if (v.Output != null) CollectionAssert.AreEqual(v.Output, output, where);
                            if (v.Sorted.HasValue) Assert.AreEqual(v.Sorted.Value, output.SequenceEqual(output.OrderBy(x => x)), where + "：小さい順か");
                            if (v.Descending.HasValue) Assert.AreEqual(v.Descending.Value, output.SequenceEqual(output.OrderByDescending(x => x)), where);
                            if (v.Comparisons.HasValue) Assert.AreEqual(v.Comparisons.Value, run.Count(l => l.StartsWith("@cmp", StringComparison.Ordinal)), where + "：比較の回数");
                            if (v.Swaps.HasValue) Assert.AreEqual(v.Swaps.Value, run.Count(l => l.StartsWith("@swap", StringComparison.Ordinal)), where + "：入れ替えの回数");
                            break;
                        default:
                            Assert.Fail(where + "：確かめ方 " + v.Mode + " を知らない");
                            break;
                    }
                    checkedCount++;
                }
            Assert.AreEqual(c.Quiz.Sum(q => q.Choices.Count), checkedCount);
        }

        private static int[] Make(string make, int n)
        {
            switch (make)
            {
                case "sorted": return Enumerable.Range(1, n).ToArray();
                case "reversed": return Enumerable.Range(1, n).Reverse().ToArray();
                default: throw new ArgumentException("make " + make);
            }
        }

        /// <summary>
        /// 安定かどうか（テストの中で別に書いた確認：値に元の順番の印を付けて、比較 op で基本形のバブルソートを行い、
        /// 同じ値どうしの印の順が保たれるか）。
        /// </summary>
        private static bool IsStable(int[] input, string op)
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

        [Test]
        public void 問題に見せるコードは置き換えが当たり_印は残らない()
        {
            var c = Load();
            foreach (var item in c.Quiz.Where(q => q.CodeVariant != null))
            {
                var q = BubbleQuiz.Authored(item.Kind, c.Quiz.Where(x => x.Kind == item.Kind).ToList().IndexOf(item), c, LoadCode);
                Assert.IsNotNull(q.Code, item.Id);
                Assert.IsFalse(q.Code.Any(l => l.Contains("/*@")), item.Id);
            }
        }

        // ---------------------------------------------------------------- 読み込みの検査が働くこと

        [Test]
        public void 不備のあるデータはすべて並べて知らせる()
        {
            var json = File.ReadAllText(Path.Combine(Dir, "content.json"))
                .Replace("\"definition\":", "\"definitionX\":")                       // 理論の項目が無い
                .Replace("\"reason\": \"この行は、a[j] に右の値を入れる正しい行。\"", "\"reason\": \"\"") // 理由が空
                .Replace("{k} 回目のパス（i = {i}）", "{k} 回目のパス（i = {zz}）");           // 渡さない値
            var e = Assert.Throws<LabContentException>(() => AlgorithmContent.Parse(json, "x.json", SortNarration.RequiredTexts, LoadCode));
            var text = string.Join("\n", e.Problems);
            StringAssert.Contains("definitionX", text);
            StringAssert.Contains("definition", text);
            StringAssert.Contains("reason", text);
            StringAssert.Contains("{zz}", text);
        }

        [Test]
        public void コードの行に説明が無ければ知らせる()
        {
            var json = File.ReadAllText(Path.Combine(Dir, "content.json")).Replace("\"match\": \"break;\"", "\"match\": \"breakX;\"");
            var e = Assert.Throws<LabContentException>(() => AlgorithmContent.Parse(json, "x.json", SortNarration.RequiredTexts, LoadCode));
            StringAssert.Contains("break;", string.Join("\n", e.Problems));
        }
    }

    public class BubbleQuizTests
    {
        [Test]
        public void 予測の問題は_正解がエンジンの結果で_選択肢は重ならない()
        {
            for (var number = 0; number < 300; number++)
            {
                var q = BubbleQuiz.Predict(number);
                Assert.AreEqual(1, q.Choices.Count(c => c.Correct));
                Assert.GreaterOrEqual(q.Choices.Count, 3);
                Assert.AreEqual(q.Choices.Count, q.Choices.Select(c => c.Text).Distinct().Count());
                // 問題文から入力と何回目かを取り出し、エンジンで答えを出し直す
                var input = q.Array.ToArray();
                var pass = int.Parse(q.Prompt.Split(new[] { "（i = " }, StringSplitOptions.None)[1].Split('）')[0]);
                var t = BubbleSort.Run(input, BubbleVariant.Basic);
                var fix = t.Events.Select((e, k) => (e, k)).Where(x => x.e.Kind == EventKind.Fix).ElementAt(pass).k;
                Assert.AreEqual(string.Join(", ", t.StatesAfter[fix].Values), q.CorrectChoice.Text, q.Prompt);
                Assert.IsTrue(q.Choices.All(c => c.Reason.Length > 0));
            }
        }

        [Test]
        public void 次の処理の問題は_比べる2つの大小どおりに答えが決まる()
        {
            for (var number = 0; number < 300; number++)
            {
                var q = BubbleQuiz.Next(number);
                var nums = System.Text.RegularExpressions.Regex.Matches(q.Prompt, @"a\[(\d+)\] = (-?\d+)").Cast<System.Text.RegularExpressions.Match>()
                    .Select(m => int.Parse(m.Groups[2].Value)).ToArray();
                Assert.AreEqual(2, nums.Length, q.Prompt);
                Assert.AreEqual(nums[0] > nums[1] ? "swap" : "keep", q.CorrectChoice.Id, q.Prompt);
            }
        }

        [Test]
        public void 間違えると_選んだものの理由と正解の理由の両方が出る()
        {
            var q = BubbleQuiz.Predict(1);
            var wrong = q.Choices.First(c => !c.Correct);
            var g = q.Grade(wrong.Id);
            Assert.IsFalse(g.Correct);
            Assert.AreEqual(2, g.Details.Count);
            StringAssert.Contains(wrong.Reason, g.Details[0]);
            StringAssert.Contains(q.CorrectChoice.Reason, g.Details[1]);
            var right = q.Grade(q.CorrectChoice.Id);
            Assert.IsTrue(right.Correct);
            Assert.Throws<ArgumentException>(() => q.Grade("無い"));
        }

        [Test]
        public void 同じ種類と番号なら同じ問題で_6種類すべて出せる()
        {
            var c = BubbleContentTests.Load();
            foreach (var kind in QuizKinds.All)
            {
                var a = BubbleQuiz.Make(kind, 3, c, BubbleContentTests.LoadCode);
                var b = BubbleQuiz.Make(kind, 3, c, BubbleContentTests.LoadCode);
                Assert.AreEqual(a.Prompt, b.Prompt, kind);
                CollectionAssert.AreEqual(a.Choices.Select(x => x.Text), b.Choices.Select(x => x.Text), kind);
                Assert.IsNotEmpty(QuizKinds.Title(kind));
            }
        }
    }
}
