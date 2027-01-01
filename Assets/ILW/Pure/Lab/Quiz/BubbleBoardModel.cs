using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Algo.Sorting;

namespace ILW.Lab.Quiz
{
    /// <summary>比較 1 回分のマスの状態。</summary>
    public enum BubbleCell
    {
        /// <summary>まだ比べていない。</summary>
        Pending,
        /// <summary>いま比べたところ（入れ替えるかは、まだ実行していない）。</summary>
        Current,
        /// <summary>比べて、入れ替えなかった。</summary>
        Kept,
        /// <summary>比べて、入れ替えた。</summary>
        Swapped,
        /// <summary>途中で終わったので、比べずに済んだ。</summary>
        Skipped,
    }

    /// <summary>
    /// 記録のある位置での、くり返しの様子（外側 i・内側 j・比べる範囲）と、比較の地図（パス×比較）。
    /// すべて既存の記録（Trace）から読む。並べ替えや比較はやり直さない。
    /// </summary>
    public sealed class BubbleBoardModel
    {
        private readonly BubbleCell[][] map;

        public BubbleBoardModel(Trace trace, int position)
        {
            if (trace == null) throw new ArgumentNullException(nameof(trace));
            if (position < 0 || position > trace.Length) throw new ArgumentOutOfRangeException(nameof(position));
            Count = trace.Initial.Count;
            map = Enumerable.Range(0, System.Math.Max(0, Count - 1)).Select(i => new BubbleCell[Count - 1 - i]).ToArray();
            Pass = -1; Inner = -1;
            for (var k = 1; k <= position; k++)
            {
                var e = trace.EventAt(k);
                switch (e.Kind)
                {
                    case EventKind.Pass: Pass = e.A; Inner = -1; PassEnded = false; break;
                    case EventKind.Compare:
                        Inner = e.A;
                        // 入れ替えるときは、次の処理が Swap になる。まだ実行していない結果は「比べたところ」に留める
                        map[Pass][e.A] = k == position ? BubbleCell.Current : BubbleCell.Kept;
                        break;
                    case EventKind.Swap: map[Pass][e.A] = BubbleCell.Swapped; break;
                    case EventKind.Fix: PassEnded = true; break;
                    case EventKind.CheckSwapped: StoppedEarly = e.Result == 0; break;
                    case EventKind.Done: Finished = true; break;
                }
            }
            var now = trace.EventAt(position);
            if (now?.Kind == EventKind.Compare) Condition = trace.EventAt(position + 1)?.Kind == EventKind.Swap;
            else if (now?.Kind == EventKind.Swap) Condition = true;
            if (StoppedEarly)
                foreach (var row in map.Skip(Pass + 1))
                    for (var j = 0; j < row.Length; j++) row[j] = BubbleCell.Skipped;
        }

        public int Count { get; }
        /// <summary>外側のくり返しの i（まだ始まっていなければ −1）。</summary>
        public int Pass { get; }
        /// <summary>外側のくり返しの回数（n−1）。</summary>
        public int PassCount => map.Length;
        /// <summary>内側のくり返しの j（このパスでまだ比べていなければ −1）。</summary>
        public int Inner { get; }
        public bool PassEnded { get; }
        public bool StoppedEarly { get; }
        public bool Finished { get; }
        /// <summary>このパスで比べる範囲の最後の位置（n−1−i）。始まる前と終わった後は −1。</summary>
        public int RangeLast => Pass < 0 || Finished ? -1 : Count - 1 - Pass;
        public IReadOnlyList<IReadOnlyList<BubbleCell>> Map => map;
        /// <summary>いまの処理の条件 a[j] > a[j + 1] の真偽（比較・交換のときだけ）。次に入れ替えが記録されているかで決まる。</summary>
        public bool? Condition { get; }
        public int CountOf(BubbleCell cell) => map.Sum(r => r.Count(c => c == cell));
    }

    /// <summary>同じ値を見分ける名前（2a・2b）。値が 1 つしか無ければ値だけ。入力の並びから決める。</summary>
    public static class BubbleLabels
    {
        public static IReadOnlyList<string> Of(IReadOnlyList<int> input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            return input.Select((v, i) => v + Tag(input, i)).ToList().AsReadOnly();
        }

        public static string Tag(IReadOnlyList<int> input, int origin)
        {
            if (input.Count(v => v == input[origin]) < 2) return "";
            return ((char)('a' + input.Take(origin).Count(v => v == input[origin]))).ToString();
        }
    }

    /// <summary>
    /// 学習者が、比較のたびに「入れ替える・入れ替えない」を自分で決める練習。正しいかは、次の処理が Swap かどうか（記録）で決まる。
    /// 間違えても進まない（理由を見て、もう一度決める）。成績には残さない。
    /// </summary>
    public sealed class BubbleJudge
    {
        private readonly Trace trace;
        private readonly int end;
        private bool missedHere;

        public BubbleJudge(Trace trace, int start, int end)
        {
            this.trace = trace ?? throw new ArgumentNullException(nameof(trace));
            if (start < 0 || end > trace.Length || start > end) throw new ArgumentOutOfRangeException(nameof(start));
            this.end = end;
            Position = start;
            Total = Enumerable.Range(start + 1, end - start).Count(k => trace.EventAt(k).Kind == EventKind.Compare);
            SkipToCompare();
        }

        /// <summary>記録のどこまで進んだか（次の比較の直前、または終わり）。</summary>
        public int Position { get; private set; }
        public int Total { get; }
        public int Decided { get; private set; }
        /// <summary>1 回で正しく決められた数。</summary>
        public int FirstTry { get; private set; }
        public int Mistakes { get; private set; }
        public bool Finished => Position >= end;
        /// <summary>いま決める比較（終わったら null）。</summary>
        public AlgoEvent Question => Finished ? null : trace.EventAt(Position + 1);

        public bool Decide(bool swap)
        {
            if (Finished) throw new InvalidOperationException("決める比較が残っていない。");
            var answer = trace.EventAt(Position + 2)?.Kind == EventKind.Swap;
            if (swap != answer) { Mistakes++; missedHere = true; return false; }
            Decided++;
            if (!missedHere) FirstTry++;
            missedHere = false;
            Position += swap ? 2 : 1;
            SkipToCompare();
            return true;
        }

        private void SkipToCompare()
        {
            while (Position < end && trace.EventAt(Position + 1).Kind != EventKind.Compare) Position++;
            if (Position > end) Position = end;
        }
    }

    public enum BubbleCase { Sorted, Reversed, Mixed }

    /// <summary>入力の並びと大きさを変えたときの回数。数えるのは既存の <see cref="BubbleSort.Count(IReadOnlyList{int},BubbleVariant)"/>。</summary>
    public static class BubbleCost
    {
        public const int MinSize = 2, MaxSize = 8;

        public static int[] Input(BubbleCase kind, int n)
        {
            if (n < MinSize || n > MaxSize) throw new ArgumentOutOfRangeException(nameof(n));
            var up = Enumerable.Range(1, n);
            switch (kind)
            {
                case BubbleCase.Sorted: return up.ToArray();
                case BubbleCase.Reversed: return up.Reverse().ToArray();
                // 混ざった並び：偶数を先に、奇数を後に置く（例 n=4：2, 4, 1, 3）
                case BubbleCase.Mixed: return up.Where(x => x % 2 == 0).Concat(up.Where(x => x % 2 != 0)).ToArray();
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        public static (int comparisons, int swaps) Count(BubbleCase kind, int n, string variant)
        {
            var c = BubbleSort.Count(Input(kind, n), BubbleSort.VariantOf(variant));
            return (c.comparisons, c.swaps);
        }
    }

    /// <summary>
    /// 誤答の見立て。答えの形から 1 つに決まるときだけ原因を返し、複数考えられるときは null（原因不明の復習へ）。
    /// </summary>
    public static class GuidedBubbleMistakes
    {
        public const string CountsReversed = "counts-reversed";
        public const string OtherVariant = "other-variant";
        public const string EqualsFlipped = "equals-flipped";
        public const string NotSorted = "not-sorted";
        public const string Unchanged = "unchanged";
        public const string SwappedAnyway = "swapped-anyway";

        /// <summary>教材ファイルの復習の割り当てに書いてよい名前。</summary>
        public static readonly IReadOnlyList<string> All =
            new[] { CountsReversed, OtherVariant, EqualsFlipped, NotSorted, Unchanged, SwappedAnyway };

        public static string Counts(GuidedBubbleScenario s, int comparisons, int swaps)
        {
            if (s.GradeCounts(comparisons, swaps)) return null;
            var t = s.Trace.Totals;
            var o = s.CompareVariant(s.Variant == "basic" ? "early" : "basic");
            var reversed = comparisons == t.Swaps && swaps == t.Comparisons;
            var other = comparisons == o.Comparisons && swaps == o.Swaps;
            return reversed == other ? null : reversed ? CountsReversed : OtherVariant;
        }

        public static string Orders(GuidedBubbleScenario s, IReadOnlyList<int> origins)
        {
            if (origins == null || s.GradeOrders(origins) || !origins.OrderBy(x => x).SequenceEqual(Enumerable.Range(0, s.Input.Count))) return null;
            return origins.Select(o => s.Input[o]).SequenceEqual(s.Trace.Final.Values) ? EqualsFlipped : NotSorted;
        }

        public static string NextState(GuidedBubbleScenario s, IReadOnlyList<int> values)
        {
            if (values == null || s.GradeNextState(values)) return null;
            if (values.SequenceEqual(s.Before.Values)) return Unchanged;
            var swapped = s.Before.Values.ToArray();
            (swapped[s.FocusEvent.A], swapped[s.FocusEvent.B]) = (swapped[s.FocusEvent.B], swapped[s.FocusEvent.A]);
            return values.SequenceEqual(swapped) ? SwappedAnyway : null;
        }
    }
}
