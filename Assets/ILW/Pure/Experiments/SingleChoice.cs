using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;

namespace ILW.Experiments
{
    /// <summary>
    /// 1 つ選ぶ確認問題（科目によらない）。正解は作るときに計算で決めて渡す（手書きの正解を持たない）。
    /// 採点は選んだものと正解を比べるだけ。間違いの選択肢には、その値になる理由（よくある間違い）を付けられる。
    /// </summary>
    public sealed class SingleChoice : IExercise, IHintedExercise
    {
        private readonly Func<bool, GradeResult> grade;
        private readonly IReadOnlyDictionary<string, string> mistakes;
        private readonly string chooseOne;

        public SingleChoice(string chooseOne, string kind, int seed, string prompt, IReadOnlyList<ExerciseChoice> choices, string correct, object data,
            Func<bool, GradeResult> grade, IReadOnlyDictionary<string, string> mistakes = null, IReadOnlyList<string> hints = null)
        {
            KindId = kind; Seed = seed; Prompt = prompt; Choices = choices; Data = data; Correct = correct;
            this.grade = grade ?? throw new ArgumentNullException(nameof(grade));
            this.mistakes = mistakes ?? new Dictionary<string, string>();
            this.chooseOne = chooseOne;
            Hints = hints ?? new string[0];
            if (choices.All(c => c.Id != correct)) throw new InvalidOperationException("正解 \"" + correct + "\" が選択肢に無い。");
            if (choices.Select(c => c.Id).Distinct().Count() != choices.Count) throw new InvalidOperationException("同じ ID の選択肢がある。");
            if (choices.Select(c => c.Label).Distinct().Count() != choices.Count) throw new InvalidOperationException("同じ文字の選択肢がある：" + string.Join("／", choices.Select(c => c.Label)));
        }

        public string KindId { get; }
        public int Seed { get; }
        public string Prompt { get; }
        public AnswerFormat Format => AnswerFormat.SingleChoice;
        public IReadOnlyList<ExerciseChoice> Choices { get; }
        public int MatrixSize => 0;
        public bool[,] InitialMatrix => null;
        public object Data { get; }
        public string Correct { get; }
        /// <summary>段階的なヒント（無ければ空）。</summary>
        public IReadOnlyList<string> Hints { get; }

        public GradeResult Grade(Answer answer)
        {
            if (answer == null) throw new ArgumentNullException(nameof(answer));
            if (answer.ChoiceIds.Count != 1) return new GradeResult(false, chooseOne, new string[0]);
            var chosen = answer.ChoiceIds[0];
            var ok = chosen == Correct;
            var g = grade(ok);
            if (ok || !mistakes.TryGetValue(chosen, out var why)) return g;
            return new GradeResult(false, g.Summary, new[] { why }.Concat(g.Details), why);
        }
    }

    /// <summary>値を選ぶ問題の選択肢づくり：正解とよくある間違いの値を、表示の文字が重ならないように並べる。</summary>
    public static class ValueChoices
    {
        /// <summary>
        /// 候補（id・値・間違いの理由）から、表示の文字が同じものを除いて並べ替える。正解（最初の候補）は必ず残る。
        /// </summary>
        public static (IReadOnlyList<ExerciseChoice> choices, IReadOnlyDictionary<string, string> mistakes) Build(
            IReadOnlyList<(string id, double value, string mistake)> candidates, Func<double, string> format, SeededRandom rng)
        {
            var kept = new List<(string id, string label, string mistake)>();
            foreach (var c in candidates)
            {
                var label = format(c.value);
                if (kept.Any(k => k.label == label)) continue;
                kept.Add((c.id, label, c.mistake));
            }
            var arr = kept.ToArray();
            rng.Shuffle(arr);
            return (arr.Select(k => new ExerciseChoice(k.id, k.label)).ToList(),
                arr.Where(k => k.mistake != null).ToDictionary(k => k.id, k => k.mistake));
        }
    }
}
