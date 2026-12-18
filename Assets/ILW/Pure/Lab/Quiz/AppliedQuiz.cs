using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Applied;
using ILW.Algo.Core;
using ILW.Lab.Content;

namespace ILW.Lab.Quiz
{
    /// <summary>
    /// 第 6 段階の教材の「処理結果の予測」。正解はエンジンの記録。間違いの選択肢は、理由に書いたとおりの計算（よくある勘違い）で作る
    /// （テストで、正解と間違いの計算をエンジンとは別の計算で確かめる）。
    /// </summary>
    public static partial class AlgorithmQuiz
    {
        public static QuizQuestion PredictRecursion(IRecursionAlgorithm r, AlgorithmContent content, int number)
        {
            var variant = r.VariantIds[number % r.VariantIds.Count];
            var rng = new SplitMix64((ulong)(number * 7919 + 97));
            var n = rng.NextInt(3, r.MaxArg(variant));
            var op = StructureOps.Encode(r.RunCode(variant), n);
            var t = r.Run(new[] { op }, variant);
            var result = t.Events.Last(e => e.Kind == EventKind.Return).Result;
            var calls = t.Final.Pointers["calls"];
            string what, correct, why;
            var wrongs = new List<(string, string)>();
            if (r.Function(variant) == "fact")
            {
                what = "返す値";
                correct = S(result);
                why = n + "! = " + string.Join(" × ", Enumerable.Range(1, n).Reverse().Select(S)) + " = " + S(result) + "。fact(0) = 1 まで呼んでから、戻りながら掛ける。";
                wrongs.Add((S(Recursion.Factorial(n - 1)), "fact(" + (n - 1) + ") の値。最後に n = " + n + " を掛けるのを忘れている。"));
                wrongs.Add((S(n * (n + 1) / 2), n + " + " + (n - 1) + " + … + 1 の足し算をした場合。階乗は掛け算。"));
                wrongs.Add((S(Recursion.Factorial(n + 1)), "fact(" + (n + 1) + ") の値。1 つ多く掛けている。"));
            }
            else
            {
                what = "calls（fib を呼んだ回数）";
                correct = S(calls);
                why = "fib(" + n + ") は fib(" + (n - 1) + ") と fib(" + (n - 2) + ") を呼び、それぞれがまた 2 回ずつ呼ぶ。全部で 2 × fib(" + (n + 1) + ") − 1 = " + S(calls) + " 回。";
                wrongs.Add((S(n + 1), "fib(" + n + ")、fib(" + (n - 1) + ")、…、fib(0) を 1 回ずつ呼ぶと思った場合。同じ fib(k) を何度も呼ぶ。"));
                wrongs.Add((S(result), "これは fib(" + n + ") の値（返す値）。呼んだ回数とは違う。"));
                wrongs.Add((S((1 << n) - 1), "どの呼び出しも深さ " + n + " まで 2 回ずつ呼ぶと思った場合（2^" + n + " − 1）。fib(n-2) の側は早く基底の場合に着く。"));
            }
            var prompt = content.Title + "（" + content.Variant(variant).Label + "）：calls = 0 から " + StructureOps.Format(r, op) + " を行う。" + what + "は？";
            return new QuizQuestion(QuizKinds.Predict, number, prompt, new[] { op }, null, Shuffle(Choices(correct, why, wrongs), number));
        }

        public static QuizQuestion PredictString(IStringSearchAlgorithm g, AlgorithmContent content, int number)
        {
            var variant = g.VariantIds[number % g.VariantIds.Count];
            for (var attempt = 0; ; attempt++)
            {
                var rng = new SplitMix64((ulong)(number * 7919 + attempt * 104729 + 53));
                var ops = g.RandomOps(rng, 0, variant);
                var t = g.Run(ops, variant);
                var text = StringSearch.Text(t.Final);
                var pat = StringSearch.Pattern(t.Final);
                var found = StringSearch.FoundPositions(t.Final);
                var wrongs = new List<(string, string)>
                {
                    (Positions(NonOverlapping(text, pat)), "見つけたら P の長さだけ先へ飛ばした場合。重なった現れ方を数えない。"),
                    (Positions(found.Select(s => s + pat.Length - 1)), "P の最後の文字の位置を書いた場合。found には P の先頭の位置を書く。"),
                    (Positions(FirstLetter(text, pat)), "P の 1 文字目だけが同じ位置。全部の文字がそろった位置だけを数える。"),
                };
                var correct = Positions(found);
                var choices = Choices(correct, found.Count == 0 ? "P と同じ並びは T のどこにも無い。" : "位置 " + correct + " で P の " + pat.Length + " 文字すべてがそろう（重なった現れ方も数える）。", wrongs);
                if (choices.Count < 3) continue;
                var prompt = content.Title + "（" + content.Variant(variant).Label + "）：" + g.StringsText(t.Final) + " で search を行う。found に書かれる位置は？";
                return new QuizQuestion(QuizKinds.Predict, number, prompt, ops, null, Shuffle(choices, number));
            }
        }

        private static List<QuizChoice> Choices(string correct, string why, IEnumerable<(string text, string reason)> wrongs)
        {
            var choices = new List<QuizChoice> { new QuizChoice("a", correct, true, why) };
            foreach (var (text, reason) in wrongs)
                if (choices.All(c => c.Text != text))
                    choices.Add(new QuizChoice(((char)('b' + choices.Count - 1)).ToString(), text, false, reason));
            return choices;
        }

        /// <summary>位置の並びの文字（無ければ「なし」）。</summary>
        public static string Positions(IEnumerable<int> items)
        {
            var l = items.ToList();
            return l.Count == 0 ? "なし" : string.Join(", ", l.Select(S));
        }

        /// <summary>よくある勘違い：見つけたら P の長さだけ飛ばす（重なりを数えない）。</summary>
        public static List<int> NonOverlapping(string t, string p)
        {
            var list = new List<int>();
            for (var i = 0; i + p.Length <= t.Length;)
            {
                if (string.CompareOrdinal(t, i, p, 0, p.Length) == 0) { list.Add(i); i += p.Length; }
                else i++;
            }
            return list;
        }

        /// <summary>よくある勘違い：P の 1 文字目だけを比べる（P が T からはみ出さない位置）。</summary>
        public static List<int> FirstLetter(string t, string p) =>
            Enumerable.Range(0, System.Math.Max(0, t.Length - p.Length + 1)).Where(i => t[i] == p[0]).ToList();
    }
}
