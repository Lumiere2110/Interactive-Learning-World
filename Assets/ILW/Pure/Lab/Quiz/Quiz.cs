using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ILW.Algo.Core;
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
    /// 理解度テストの問題を作る（どの配列のアルゴリズムでも同じ）。予測の問題はエンジンの記録から作り
    /// （答えも、間違いの選択肢も、理由の数値も、すべてその記録の中の本当の状態）、
    /// ほかの種類は教材データの問題（選択肢の理由はテストで機械的に確かめてある）から出す。
    /// 同じ種類・同じ番号なら同じ問題になる。
    /// </summary>
    public static class AlgorithmQuiz
    {
        public static QuizQuestion Make(IArrayAlgorithm algorithm, string kind, int number, AlgorithmContent content, Func<string, CCode> code)
        {
            switch (kind)
            {
                case QuizKinds.Predict: return Predict(algorithm, content, number);
                case QuizKinds.Next: return Next(algorithm, content, number);
                default: return Authored(kind, number, content, code);
            }
        }

        private static string Arr(IEnumerable<int> a) => string.Join(", ", a);

        private static IReadOnlyList<int> FixIndices(Trace t) =>
            t.Events.Select((e, k) => (e, k)).Where(x => x.e.Kind == EventKind.Fix).Select(x => x.k).ToList();

        private static string FixedText(ArrayState s) =>
            string.Join("、", Enumerable.Range(0, s.Count).Where(s.IsFixed).Select(i => "a[" + i + "] = " + s[i]));

        /// <summary>処理結果の予測：「k 回目のパスが終わった後の配列は？」</summary>
        public static QuizQuestion Predict(IArrayAlgorithm algorithm, AlgorithmContent content, int number)
        {
            var variant = algorithm.VariantIds[0];
            var label = content.Variant(variant).Label;
            for (var attempt = 0; ; attempt++)
            {
                var rng = new SplitMix64((ulong)(number * 7919 + attempt * 104729 + 17));
                var n = rng.NextInt(5, 6);
                var input = Enumerable.Range(1, 9).OrderBy(_ => rng.Next()).Take(n).ToArray();
                var pass = rng.NextInt(0, 1);
                var t = algorithm.Run(input, variant);
                var fixes = FixIndices(t);
                if (fixes.Count < pass + 2) continue;
                var after = t.StatesAfter[fixes[pass]];
                var correct = after.Values.ToArray();
                var candidates = new List<QuizChoice>
                {
                    new QuizChoice("a", Arr(correct), true,
                        (pass + 1) + " 回目のパスが終わった後の配列。このとき確定している位置は " + FixedText(after) + "。"),
                    new QuizChoice("b", Arr(t.Final.Values), false,
                        "これは最後まで並べ終えた後の配列。" + (pass + 1) + " 回のパスで確定するのは " + (pass + 1) + " か所だけ。"),
                    new QuizChoice("c", Arr(t.StatesAfter[fixes[pass + 1]].Values), false,
                        "これは " + (pass + 2) + " 回目のパスが終わった後の配列（1 回多い）。"),
                    new QuizChoice("d", Arr(pass == 0 ? input : t.StatesAfter[fixes[pass - 1]].Values.ToArray()), false,
                        pass == 0 ? "これは始める前の配列。1 回目のパスでも、少なくとも 1 か所は確定する。" : "これは " + pass + " 回目のパスが終わった後の配列（1 回少ない）。"),
                };
                var distinct = candidates.GroupBy(c => c.Text).Where(g => g.Count() == 1 || g.Any(c => c.Correct))
                    .Select(g => g.OrderByDescending(c => c.Correct).First()).ToList();
                // 正解と同じ配列になる間違いの選択肢は出さない（そうなる入力では作り直す）
                if (distinct.Count < 3 || candidates.Count(c => c.Text == Arr(correct)) > 1) continue;
                return new QuizQuestion(QuizKinds.Predict, number,
                    "配列 " + Arr(input) + " を" + content.Title + "（" + label + "）で並べる。" + (pass + 1) + " 回目のパス（i = " + pass + "）が終わった後の配列は？",
                    input, null, Shuffle(distinct, number));
            }
        }

        /// <summary>次の処理の予測：「次に比べる 2 つについて、この後どうなる？」</summary>
        public static QuizQuestion Next(IArrayAlgorithm algorithm, AlgorithmContent content, int number)
        {
            var rng = new SplitMix64((ulong)(number * 6151 + 3));
            var n = rng.NextInt(5, 7);
            var input = Enumerable.Range(0, n).Select(_ => rng.NextInt(1, 9)).ToArray();
            var t = algorithm.Run(input, algorithm.VariantIds[0]);
            var compares = t.Events.Select((e, k) => (e, k)).Where(x => x.e.Kind == EventKind.Compare).ToList();
            var (e0, k0) = compares[rng.NextInt(0, compares.Count - 1)];
            var before = t.StateAt(k0);
            var happens = k0 + 1 < t.Length && t.Events[k0 + 1].Kind == algorithm.CompareConsequence;
            var args = new Dictionary<string, string> { ["x"] = e0.A.ToString(CultureInfo.InvariantCulture), ["y"] = e0.B.ToString(CultureInfo.InvariantCulture) };
            // 理由は、その比較の説明の文（エンジンの記録の値で、なぜそうなるかを言う）
            var why = Narration.Describe(content, t, k0 + 1);
            var choices = new List<QuizChoice>
            {
                new QuizChoice("yes", content.Text("q_next_yes", args), happens, happens ? why : "実際は：" + why),
                new QuizChoice("no", content.Text("q_next_no", args), !happens, !happens ? why : "実際は：" + why),
            };
            var vars = string.Join("、", e0.Vars.Select(kv => kv.Key + " = " + kv.Value));
            return new QuizQuestion(QuizKinds.Next, number,
                "今の配列は " + Arr(before.Values) + "（" + vars + "）。次に a[" + e0.A + "] = " + before[e0.A] +
                " と a[" + e0.B + "] = " + before[e0.B] + " を比べる。この後に起きることは？",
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
