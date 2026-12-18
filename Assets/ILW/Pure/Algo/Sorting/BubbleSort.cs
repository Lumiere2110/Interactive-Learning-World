using System;
using System.Collections.Generic;
using System.Globalization;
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
    public sealed class BubbleSort : SortAlgorithmBase, IArrayAlgorithm
    {
        public const string Id = "info.sort.bubble";
        public static readonly BubbleSort Instance = new BubbleSort();

        // 行の印（C のコードの /*@...*/ と同じ名前）
        public const string LinePass = "pass";
        public const string LineCompare = "cmp";
        public const string LineSwap = "swap";
        public const string LineStop = "stop";

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "basic", "early" };
        public IReadOnlyList<string> PointerNames { get; } = new string[0];
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("compare_swap", "compare_keep") };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } =
            new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0],
                ["pass"] = new[] { "k", "i", "last" },
                ["compare_swap"] = new[] { "j", "j1", "a", "b" },
                ["compare_keep"] = new[] { "j", "j1", "a", "b" },
                ["swap"] = new[] { "j", "j1", "a", "b" },
                ["fix"] = new[] { "p", "v" },
                ["check_swapped"] = new[] { "k" },
                ["check_none"] = new[] { "k" },
                ["done"] = new string[0],
            };

        public static BubbleVariant VariantOf(string id) =>
            id == "basic" ? BubbleVariant.Basic : id == "early" ? BubbleVariant.EarlyExit
                : throw new ArgumentException("バブルソートの変種 " + id + " は無い（basic・early）。");

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0) => Run(input, VariantOf(variantId));
        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0) => Count(input, VariantOf(variantId));

        private static string S(int v) => v.ToString(CultureInfo.InvariantCulture);

        public static Trace Run(IReadOnlyList<int> input, BubbleVariant variant)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            var a = new int[input.Count];
            for (var k = 0; k < a.Length; k++) a[k] = input[k];
            var n = a.Length;
            var events = new List<AlgoEvent>();

            for (var i = 0; i < n - 1; i++)
            {
                events.Add(new AlgoEvent(EventKind.Pass, i, lineId: LinePass, vars: V("i", i),
                    textKey: "pass", textArgs: T("k", S(i + 1), "i", S(i), "last", S(n - 1 - i))));
                var swapped = 0;
                for (var j = 0; j < n - 1 - i; j++)
                {
                    var r = a[j].CompareTo(a[j + 1]);
                    var args = T("j", S(j), "j1", S(j + 1), "a", S(a[j]), "b", S(a[j + 1]));
                    events.Add(new AlgoEvent(EventKind.Compare, j, j + 1, Math.Sign(r), LineCompare, V("i", i, "j", j),
                        a[j] > a[j + 1] ? "compare_swap" : "compare_keep", args));
                    if (a[j] > a[j + 1])
                    {
                        events.Add(new AlgoEvent(EventKind.Swap, j, j + 1, 0, LineSwap, V("i", i, "j", j), "swap", args));
                        (a[j], a[j + 1]) = (a[j + 1], a[j]);
                        swapped = 1;
                    }
                }
                // この回で、まだ確定していない範囲の最大の値が末尾 n−1−i に来た（コードの行には対応しない説明の印）
                events.Add(new AlgoEvent(EventKind.Fix, n - 1 - i, textKey: "fix", textArgs: T("p", S(n - 1 - i), "v", S(a[n - 1 - i]))));
                if (variant == BubbleVariant.EarlyExit)
                {
                    events.Add(new AlgoEvent(EventKind.CheckSwapped, i, result: swapped, lineId: LineStop, vars: V("i", i, "swapped", swapped),
                        textKey: swapped != 0 ? "check_swapped" : "check_none", textArgs: T("k", S(i + 1))));
                    if (swapped == 0) break; // 交換が無かった：残りは並んでいる
                }
            }
            events.Add(new AlgoEvent(EventKind.Done, textKey: "done"));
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

        internal static IReadOnlyDictionary<string, int> V(string k1, int v1) => new Dictionary<string, int> { [k1] = v1 };
        internal static IReadOnlyDictionary<string, int> V(string k1, int v1, string k2, int v2) =>
            new Dictionary<string, int> { [k1] = v1, [k2] = v2 };
        internal static IReadOnlyDictionary<string, int> V(string k1, int v1, string k2, int v2, string k3, int v3) =>
            new Dictionary<string, int> { [k1] = v1, [k2] = v2, [k3] = v3 };

        internal static IReadOnlyDictionary<string, string> T(params string[] kv)
        {
            var d = new Dictionary<string, string>();
            for (var i = 0; i + 1 < kv.Length; i += 2) d[kv[i]] = kv[i + 1];
            return d;
        }
    }
}
