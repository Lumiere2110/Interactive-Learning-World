using System;
using System.Collections.Generic;
using ILW.Algo.Core;

namespace ILW.Algo.Sorting
{
    /// <summary>バブルソートの書き方（設計書 §4.5、2026-12-18 決定：両方を切り替えられる）。</summary>
    public enum BubbleVariant
    {
        /// <summary>基本形：外側の繰り返しを必ず n−1 回まわす。</summary>
        Basic,
        /// <summary>途中で終わる形：ある回で交換が1つも無ければ、そこで終える。</summary>
        EarlyExit,
    }

    /// <summary>
    /// バブルソート（小さい順に並べる）。隣どうしを比べ、左が大きければ入れ替える。
    /// 比較は「a[j] &gt; a[j+1]」（等しいときは入れ替えない：安定な並べ替えになる）。
    /// 出す処理（イベント）と行の印は、表示する C のコード（Resources/Lab/Algorithms/info.sort.bubble/code-*.c.txt）と一対一。
    /// この対応は、C のコードを gcc で実行して処理の列が一致することをテストで確かめている。
    /// </summary>
    public static class BubbleSort
    {
        public const string Id = "info.sort.bubble";

        // 行の印（C のコードの /*@...*/ と同じ名前）
        public const string LinePass = "pass";
        public const string LineCompare = "cmp";
        public const string LineSwap = "swap";
        public const string LineStop = "stop";

        public static Trace Run(IReadOnlyList<int> input, BubbleVariant variant)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            var a = new int[input.Count];
            for (var k = 0; k < a.Length; k++) a[k] = input[k];
            var n = a.Length;
            var events = new List<AlgoEvent>();

            for (var i = 0; i < n - 1; i++)
            {
                events.Add(new AlgoEvent(EventKind.Pass, i, lineId: LinePass, vars: V("i", i)));
                var swapped = 0;
                for (var j = 0; j < n - 1 - i; j++)
                {
                    var r = a[j].CompareTo(a[j + 1]);
                    events.Add(new AlgoEvent(EventKind.Compare, j, j + 1, Math.Sign(r), LineCompare, V("i", i, "j", j)));
                    if (a[j] > a[j + 1])
                    {
                        events.Add(new AlgoEvent(EventKind.Swap, j, j + 1, 0, LineSwap, V("i", i, "j", j)));
                        (a[j], a[j + 1]) = (a[j + 1], a[j]);
                        swapped = 1;
                    }
                }
                // この回で、まだ確定していない範囲の最大の値が末尾 n−1−i に来た（コードの行には対応しない説明の印）
                events.Add(new AlgoEvent(EventKind.Fix, n - 1 - i));
                if (variant == BubbleVariant.EarlyExit)
                {
                    events.Add(new AlgoEvent(EventKind.CheckSwapped, i, result: swapped, lineId: LineStop, vars: V("i", i, "swapped", swapped)));
                    if (swapped == 0) break; // 交換が無かった：残りは並んでいる
                }
            }
            events.Add(new AlgoEvent(EventKind.Done));
            return new Trace(new ArrayState(input), events);
        }

        /// <summary>記録せずに回数だけ数える（大きな入力の比較用。結果は Run と同じになることをテストで確かめる）。</summary>
        public static (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, BubbleVariant variant)
        {
            var a = new int[input.Count];
            for (var k = 0; k < a.Length; k++) a[k] = input[k];
            var n = a.Length;
            int comparisons = 0, swaps = 0;
            for (var i = 0; i < n - 1; i++)
            {
                var swapped = false;
                for (var j = 0; j < n - 1 - i; j++)
                {
                    comparisons++;
                    if (a[j] > a[j + 1])
                    {
                        (a[j], a[j + 1]) = (a[j + 1], a[j]);
                        swaps++;
                        swapped = true;
                    }
                }
                if (variant == BubbleVariant.EarlyExit && !swapped) break;
            }
            return (comparisons, swaps, a);
        }

        private static IReadOnlyDictionary<string, int> V(string k1, int v1) => new Dictionary<string, int> { [k1] = v1 };
        private static IReadOnlyDictionary<string, int> V(string k1, int v1, string k2, int v2) =>
            new Dictionary<string, int> { [k1] = v1, [k2] = v2 };
    }
}
