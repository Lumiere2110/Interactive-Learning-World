using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Algo.Sorting;
using ILW.Lab.Content;

namespace ILW.Lab.Quiz
{
    /// <summary>理解度テストの問題の種類（依頼の STEP 5 の 6 種類）。</summary>
    public static class QuizKinds
    {
        public const string Predict = "predict";
        public const string Next = "next";
        public const string Choose = "choose";
        public const string Fill = "fill";
        public const string Bug = "bug";
        public const string Problem = "problem";

        public static readonly string[] All = { Predict, Next, Choose, Fill, Bug, Problem };

        public static string Title(string kind)
        {
            switch (kind)
            {
                case Predict: return "処理結果の予測";
                case Next: return "次の処理の予測";
                case Choose: return "アルゴリズムの選択";
                case Fill: return "コードの穴埋め";
                case Bug: return "バグの発見";
                case Problem: return "実際の問題の解決";
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }
    }

    public sealed class QuizChoice
    {
        public QuizChoice(string id, string text, bool correct, string reason)
        {
            Id = id; Text = text; Correct = correct; Reason = reason;
        }
        public string Id { get; }
        public string Text { get; }
        public bool Correct { get; }
        /// <summary>この選択肢が正しい／正しくない理由（すべての選択肢に必ずある）。</summary>
        public string Reason { get; }
    }

    /// <summary>出題する問題（不変）。Number は同じ問題をもう一度出すための番号。</summary>
    public sealed class QuizQuestion
    {
        public QuizQuestion(string kind, int number, string prompt, IReadOnlyList<int> array, IReadOnlyList<string> code, IReadOnlyList<QuizChoice> choices)
        {
            if (choices.Count < 2) throw new ArgumentException("選択肢は 2 つ以上。");
            if (choices.Count(c => c.Correct) != 1) throw new ArgumentException("正解はちょうど 1 つ。");
            if (choices.Any(c => string.IsNullOrWhiteSpace(c.Reason))) throw new ArgumentException("すべての選択肢に理由が要る。");
            Kind = kind; Number = number; Prompt = prompt; Array = array; Code = code; Choices = choices;
        }

        public string Kind { get; }
        public int Number { get; }
        public string Prompt { get; }
        /// <summary>問題で見せる配列（無ければ null）。</summary>
        public IReadOnlyList<int> Array { get; }
        /// <summary>問題で見せるコード（無ければ null）。</summary>
        public IReadOnlyList<string> Code { get; }
        public IReadOnlyList<QuizChoice> Choices { get; }
        public QuizChoice CorrectChoice => Choices.Single(c => c.Correct);

        /// <summary>採点：正解かどうかと、選んだものの理由・正解の理由（間違えたときは両方）。</summary>
        public QuizGrade Grade(string choiceId)
        {
            var chosen = Choices.FirstOrDefault(c => c.Id == choiceId) ?? throw new ArgumentException("選択肢 " + choiceId + " は無い。");
            if (chosen.Correct) return new QuizGrade(true, "正解", new[] { chosen.Reason });
            return new QuizGrade(false, "不正解。正解は「" + CorrectChoice.Text + "」",
                new[] { "選んだ「" + chosen.Text + "」：" + chosen.Reason, "正解「" + CorrectChoice.Text + "」：" + CorrectChoice.Reason });
        }
    }

    public sealed class QuizGrade
    {
        public QuizGrade(bool correct, string summary, IReadOnlyList<string> details)
        {
            Correct = correct; Summary = summary; Details = details;
        }
        public bool Correct { get; }
        public string Summary { get; }
        public IReadOnlyList<string> Details { get; }
    }

    /// <summary>
    /// バブルソートの理解度テスト。予測の問題はエンジンの記録から作り（答えも理由の数値もエンジンの結果）、
    /// ほかの種類は教材データの問題（選択肢の理由はテストで機械的に確かめてある）から出す。
    /// 同じ種類・同じ番号なら同じ問題になる。
    /// </summary>
    public static class BubbleQuiz
    {
        public static QuizQuestion Make(string kind, int number, AlgorithmContent content, Func<string, CCode> code)
        {
            switch (kind)
            {
                case QuizKinds.Predict: return Predict(number);
                case QuizKinds.Next: return Next(number);
                default: return Authored(kind, number, content, code);
            }
        }

        private static string Arr(IEnumerable<int> a) => string.Join(", ", a);

        /// <summary>処理結果の予測：「k 回目のパスが終わった後の配列は？」</summary>
        public static QuizQuestion Predict(int number)
        {
            for (var attempt = 0; ; attempt++)
            {
                var rng = new SplitMix64((ulong)(number * 7919 + attempt * 104729 + 17));
                var n = rng.NextInt(5, 6);
                var input = Enumerable.Range(1, 9).OrderBy(_ => rng.Next()).Take(n).ToArray();
                var pass = rng.NextInt(0, 1);
                var t = BubbleSort.Run(input, BubbleVariant.Basic);
                var fixIndex = t.Events.Select((e, k) => (e, k)).Where(x => x.e.Kind == EventKind.Fix).ElementAt(pass).k;
                var correct = t.StatesAfter[fixIndex].Values.ToArray();

                // よくある間違いから作る選択肢（それぞれ、その間違いをした場合の実際の結果）
                var sorted = input.OrderBy(x => x).ToArray();
                var firstSwapOnly = FirstSwapOfPass(input, pass);
                var reversedRule = PassesWithLess(input, pass + 1);
                var candidates = new List<QuizChoice>
                {
                    new QuizChoice("a", Arr(correct), true,
                        "パスでは先頭から末尾まで隣どうしを比べ、左が大きければ入れ替える。" + (pass + 1) + " 回目のパスが終わると、後ろの " + (pass + 1) +
                        " 個（" + Arr(correct.Skip(n - 1 - pass)) + "）が確定する。"),
                    new QuizChoice("b", Arr(sorted), false,
                        "全体が並ぶのは、必要なパスがすべて終わった後。" + (pass + 1) + " 回のパスで確実に確定するのは後ろの " + (pass + 1) + " 個だけ。"),
                    new QuizChoice("c", Arr(firstSwapOnly), false,
                        "最初に入れ替えたところで止めた場合の結果。パスでは末尾まで、隣どうしの比較と入れ替えを続ける。"),
                    new QuizChoice("d", Arr(reversedRule), false,
                        "左が小さいときに入れ替えた場合（大きい順に並べる向き）の結果。a[j] > a[j+1] のときに入れ替えるので、大きい値が後ろへ移る。"),
                };
                var distinct = candidates.GroupBy(c => c.Text).Select(g => g.OrderByDescending(c => c.Correct).First()).ToList();
                if (distinct.Count < 3 || distinct.Count(c => c.Correct) != 1) continue; // 選択肢が重なる入力は作り直す
                return new QuizQuestion(QuizKinds.Predict, number,
                    "配列 " + Arr(input) + " を基本形のバブルソートで並べる。" + (pass + 1) + " 回目のパス（i = " + pass + "）が終わった後の配列は？",
                    input, null, Shuffle(distinct, number));
            }
        }

        private static int[] FirstSwapOfPass(int[] input, int pass)
        {
            var t = BubbleSort.Run(input, BubbleVariant.Basic);
            var passStart = t.Events.Select((e, k) => (e, k)).Where(x => x.e.Kind == EventKind.Pass).ElementAt(pass).k;
            for (var k = passStart; k < t.Length; k++)
            {
                if (t.Events[k].Kind == EventKind.Swap) return t.StatesAfter[k].Values.ToArray();
                if (t.Events[k].Kind == EventKind.Fix) return t.StatesAfter[k].Values.ToArray();
            }
            return t.Final.Values.ToArray();
        }

        /// <summary>比較の向きを逆（a[j] &lt; a[j+1] で入れ替え）にして passes 回のパスを行った結果（間違いの選択肢用）。</summary>
        private static int[] PassesWithLess(int[] input, int passes)
        {
            var a = input.ToArray();
            var n = a.Length;
            for (var i = 0; i < passes && i < n - 1; i++)
                for (var j = 0; j < n - 1 - i; j++)
                    if (a[j] < a[j + 1]) (a[j], a[j + 1]) = (a[j + 1], a[j]);
            return a;
        }

        /// <summary>次の処理の予測：「次に比べる 2 つについて、この後どうなる？」</summary>
        public static QuizQuestion Next(int number)
        {
            var rng = new SplitMix64((ulong)(number * 6151 + 3));
            var n = rng.NextInt(5, 7);
            var input = Enumerable.Range(0, n).Select(_ => rng.NextInt(1, 9)).ToArray();
            var t = BubbleSort.Run(input, BubbleVariant.Basic);
            var compares = t.Events.Select((e, k) => (e, k)).Where(x => x.e.Kind == EventKind.Compare).ToList();
            var (e0, k0) = compares[rng.NextInt(0, compares.Count - 1)];
            var before = t.StateAt(k0);
            int x = before[e0.A], y = before[e0.B];
            var swap = x > y;
            var cmp = x > y ? ">" : x == y ? "=" : "<";
            var choices = new List<QuizChoice>
            {
                new QuizChoice("swap", "a[" + e0.A + "] と a[" + e0.B + "] を入れ替える", swap,
                    swap ? x + " > " + y + " なので入れ替える。" : x + " " + cmp + " " + y + " で左が大きくないので、入れ替えない" + (x == y ? "（等しいときも入れ替えない）。" : "。")),
                new QuizChoice("keep", "入れ替えずに次へ進む", !swap,
                    !swap ? x + " " + cmp + " " + y + " で左が大きくないので、入れ替えない" + (x == y ? "（等しいときも入れ替えない）。" : "。") : x + " > " + y + " なので入れ替える。"),
            };
            return new QuizQuestion(QuizKinds.Next, number,
                "今の配列は " + Arr(before.Values) + "（i = " + e0.Vars["i"] + "、j = " + e0.Vars["j"] + "）。次に a[" + e0.A + "] = " + x +
                " と a[" + e0.B + "] = " + y + " を比べる。この後に起きることは？",
                before.Values.ToArray(), null, choices);
        }

        /// <summary>教材データの問題を出す（その種類の問題を番号で順に）。</summary>
        public static QuizQuestion Authored(string kind, int number, AlgorithmContent content, Func<string, CCode> code)
        {
            var items = content.Quiz.Where(q => q.Kind == kind).ToList();
            if (items.Count == 0) throw new InvalidOperationException("種類 " + kind + " の問題が教材データに無い。");
            var item = items[((number % items.Count) + items.Count) % items.Count];
            IReadOnlyList<string> lines = null;
            if (item.CodeVariant != null)
            {
                var file = content.Variant(item.CodeVariant).CodeFile;
                var raw = string.Join("\n", code(file).RawLines);
                lines = CCode.Parse(AlgorithmContent.ApplyReplace(raw, item.CodeReplace)).Lines;
            }
            var choices = item.Choices.Select((c, i) => new QuizChoice(item.Id + "-" + i, c.Text, c.Correct, c.Reason)).ToList();
            return new QuizQuestion(kind, number, item.Question, null, lines, Shuffle(choices, number));
        }

        private static IReadOnlyList<QuizChoice> Shuffle(IEnumerable<QuizChoice> choices, int number)
        {
            var rng = new SplitMix64((ulong)(number * 31 + 7));
            return choices.OrderBy(_ => rng.Next()).ToList();
        }
    }
}
