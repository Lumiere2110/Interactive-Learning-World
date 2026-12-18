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
        public QuizQuestion(string kind, int number, string prompt, IReadOnlyList<int> array, IReadOnlyList<string> code, IReadOnlyList<QuizChoice> choices,
            AlgoEvent source = null)
        {
            Source = source;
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
        /// <summary>問題のもとになった処理（「次の処理の予測」の比較。テストで答えを別に確かめるため）。</summary>
        public AlgoEvent Source { get; }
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
    public static partial class AlgorithmQuiz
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

        private static string FixedText(ArrayState s) =>
            string.Join("、", Enumerable.Range(0, s.Count).Where(s.IsFixed).Select(i => "a[" + i + "] = " + s[i]));

        /// <summary>処理結果の予測：「k 回目のパスが終わった後の配列は？」</summary>
        /// <summary>
        /// 問題に使う入力（同じ番号なら同じ）。値は 1〜9。探す値を使うなら、配列にある値か無い値を半々で選ぶ。
        /// 整列済みが前提のアルゴリズムでは、小さい順にする（前提を満たさない入力では出題しない）。
        /// </summary>
        public static (int[] input, int target) QuizInput(IArrayAlgorithm algorithm, SplitMix64 rng, int n, bool distinct)
        {
            // データ構造：操作の並び
            if (algorithm is IStructureAlgorithm st) return (st.RandomOps(rng, n, st.VariantIds[0]), 0);
            var input = distinct ? Enumerable.Range(1, 9).OrderBy(_ => rng.Next()).Take(n).ToArray()
                                 : Enumerable.Range(0, n).Select(_ => rng.NextInt(1, 9)).ToArray();
            if (algorithm.NeedsSortedInput) input = input.OrderBy(v => v).ToArray();
            var target = 0;
            if (algorithm.UsesTarget)
            {
                var absent = Enumerable.Range(0, 11).Where(v => !input.Contains(v)).ToList();
                target = rng.NextInt(0, 1) == 0 || absent.Count == 0 ? input[rng.NextInt(0, input.Length - 1)] : absent[rng.NextInt(0, absent.Count - 1)];
            }
            return (input, target);
        }

        private static string S(int v) => v.ToString(CultureInfo.InvariantCulture);

        /// <summary>状態を問題に出す形（データ構造は中身、それ以外は配列）。</summary>
        public static string ShowState(IArrayAlgorithm algorithm, ArrayState state) =>
            algorithm is IStructureAlgorithm st ? st.Show(state, st.VariantIds[0]) : Arr(state.Values);

        /// <summary>処理結果の予測：値を返すアルゴリズムは「返す値は？」、それ以外は「k 回目の区切りの後の配列は？」。</summary>
        public static QuizQuestion Predict(IArrayAlgorithm algorithm, AlgorithmContent content, int number) =>
            algorithm is IGraphAlgorithm g ? PredictGraph(g, content, number)
            : algorithm is IRecursionAlgorithm rec ? PredictRecursion(rec, content, number)
            : algorithm is IStringSearchAlgorithm str ? PredictString(str, content, number)
            : algorithm is IGridAlgorithm grid ? PredictGrid(grid, content, number)
            : algorithm.ReturnsValue ? PredictReturn(algorithm, content, number) : PredictPass(algorithm, content, number);

        /// <summary>
        /// 返す値の予測。正解の理由は、返すときの処理の説明の文。間違いの答えと理由はエンジンが記録から出す（WrongReturns）。
        /// </summary>
        public static QuizQuestion PredictReturn(IArrayAlgorithm algorithm, AlgorithmContent content, int number)
        {
            var variant = algorithm.VariantIds[0];
            for (var attempt = 0; ; attempt++)
            {
                var rng = new SplitMix64((ulong)(number * 7919 + attempt * 104729 + 29));
                var (input, target) = QuizInput(algorithm, rng, rng.NextInt(5, 7), false);
                var t = algorithm.Run(input, variant, target);
                var r = t.ReturnValue().Value;
                var choices = new List<QuizChoice> { new QuizChoice("a", S(r), true, Narration.Describe(content, t, t.Length) + "（" + CountText(t) + "）") };
                foreach (var (value, key, args) in algorithm.WrongReturns(t, target))
                    if (choices.All(c => c.Text != S(value)))
                        choices.Add(new QuizChoice(((char)('b' + choices.Count - 1)).ToString(), S(value), false, content.Text(key, args)));
                if (choices.Count < 3) continue;
                var prompt = content.Text("q_predict", new Dictionary<string, string> { ["arr"] = Arr(input), ["x"] = S(target) });
                return new QuizQuestion(QuizKinds.Predict, number, prompt, input, null, Shuffle(choices, number));
            }
        }

        private static string CountText(Trace t) => "比較 " + t.Totals.Comparisons + " 回";

        public static QuizQuestion PredictPass(IArrayAlgorithm algorithm, AlgorithmContent content, int number)
        {
            var variant = algorithm.VariantIds[0];
            var label = content.Variant(variant).Label;
            var word = content.Text("pass_word", new Dictionary<string, string>());
            for (var attempt = 0; ; attempt++)
            {
                var rng = new SplitMix64((ulong)(number * 7919 + attempt * 104729 + 17));
                var n = rng.NextInt(5, 6);
                var structure = algorithm as IStructureAlgorithm;
                var input = structure != null ? QuizInput(algorithm, rng, n, false).input : Enumerable.Range(1, 9).OrderBy(_ => rng.Next()).Take(n).ToArray();
                var pass = structure != null ? rng.NextInt(1, n - 2) : rng.NextInt(0, 1);
                var t = algorithm.Run(input, variant);
                var ends = t.PassEnds();
                if (ends.Count < pass + 2) continue;
                var after = t.StateAt(ends[pass]);
                string Show(ArrayState x) => ShowState(algorithm, x);
                var correctText = Show(after);
                var fixedNow = structure != null ? "" : FixedText(after);
                var what = structure != null ? "中身" : "配列";
                var candidates = new List<QuizChoice>
                {
                    new QuizChoice("a", correctText, true,
                        (pass + 1) + " 回目の" + word + "が終わった後の" + what + "。" + (fixedNow.Length > 0 ? "このとき確定している位置は " + fixedNow + "。" : "")),
                    new QuizChoice("b", Show(t.Final), false,
                        "これは最後まで終えた後の" + what + "。" + (pass + 1) + " 回目の" + word + "の後には、まだ続きがある。"),
                    new QuizChoice("c", Show(t.StateAt(ends[pass + 1])), false,
                        "これは " + (pass + 2) + " 回目の" + word + "が終わった後の" + what + "（1 回多い）。"),
                    new QuizChoice("d", Show(t.StateAt(pass == 0 ? 0 : ends[pass - 1])), false,
                        pass == 0 ? "これは始める前の" + what + "。" : "これは " + pass + " 回目の" + word + "が終わった後の" + what + "（1 回少ない）。"),
                };
                var distinct = candidates.GroupBy(c => c.Text).Where(g => g.Count() == 1 || g.Any(c => c.Correct))
                    .Select(g => g.OrderByDescending(c => c.Correct).First()).ToList();
                // 正解と同じ配列になる間違いの選択肢は出さない（そうなる入力では作り直す）
                if (distinct.Count < 3 || candidates.Count(c => c.Text == correctText) > 1) continue;
                var prompt = structure != null
                    ? "空の" + content.Title + (algorithm.VariantIds.Count > 1 ? "（" + label + "）" : "") + "に、" + StructureOps.FormatAll(structure, input) + " の順に操作する。" + (pass + 1) + " 回目の" + word + "が終わった後の中身は？"
                    : "配列 " + Arr(input) + " を" + content.Title + "（" + label + "）で並べる。" + (pass + 1) + " 回目の" + word + "が終わった後の配列は？";
                return new QuizQuestion(QuizKinds.Predict, number, prompt, input, null, Shuffle(distinct, number));
            }
        }

        /// <summary>次の処理の予測：「次に比べる 2 つについて、この後どうなる？」</summary>
        public static QuizQuestion Next(IArrayAlgorithm algorithm, AlgorithmContent content, int number)
        {
            var yesKeys = algorithm.Outcomes.Select(o => o.yes).ToList();
            var keys = yesKeys.Concat(algorithm.Outcomes.Select(o => o.no)).ToList();
            SplitMix64 rng;
            int[] input;
            Trace t;
            List<(AlgoEvent e, int k)> decisions;
            // 条件を調べる処理（結果の鍵が Outcomes にある処理）が入るまで、入力を作り直す（同じ番号なら同じ問題）
            for (var attempt = 0; ; attempt++)
            {
                rng = new SplitMix64((ulong)(number * 6151 + attempt * 92821 + 3));
                int target;
                (input, target) = QuizInput(algorithm, rng, rng.NextInt(5, 7), false);
                t = algorithm.Run(input, algorithm.VariantIds[0], target);
                decisions = t.Events.Select((e, k) => (e, k)).Where(x => x.e.TextKey != null && keys.Contains(x.e.TextKey)).ToList();
                if (decisions.Count > 0) break;
            }
            var (e0, k0) = decisions[rng.NextInt(0, decisions.Count - 1)];
            var before = t.StateAt(k0);
            var happens = yesKeys.Contains(e0.TextKey);
            var args = e0.TextArgs;
            // 条件ごとの文（q_compare_2 など）があればそれを使う
            var o = Enumerable.Range(0, algorithm.Outcomes.Count).First(i => algorithm.Outcomes[i].yes == e0.TextKey || algorithm.Outcomes[i].no == e0.TextKey);
            string Key(string k) => o > 0 && content.Texts.ContainsKey(k + "_" + (o + 1)) ? k + "_" + (o + 1) : k;
            // 理由は、その比較の説明の文（エンジンの記録の値で、なぜそうなるかを言う）
            var why = Narration.Describe(content, t, k0 + 1);
            var choices = new List<QuizChoice>
            {
                new QuizChoice("yes", content.Text(Key("q_next_yes"), args), happens, happens ? why : "実際は：" + why),
                new QuizChoice("no", content.Text(Key("q_next_no"), args), !happens, !happens ? why : "実際は：" + why),
            };
            var vars = string.Join("、", e0.Vars.Select(kv => kv.Key + " = " + kv.Value));
            return new QuizQuestion(QuizKinds.Next, number,
                (algorithm is IStructureAlgorithm ? "今の中身は " : "今の配列は ") + ShowState(algorithm, before) + (vars.Length > 0 ? "（" + vars + "）" : "") +
                "。次に、" + content.Text(Key("q_compare"), args) + "。この後に起きることは？",
                before.Values.ToArray(), null, choices, e0);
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
