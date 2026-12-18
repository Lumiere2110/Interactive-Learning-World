using System;
using System.Collections.Generic;
using System.Globalization;
using ILW.Algo.Core;
using static ILW.Algo.Sorting.BubbleSort;

namespace ILW.Algo.Sorting
{
    /// <summary>
    /// 選択ソート（小さい順に並べる）。まだ確定していない範囲 a[i]〜a[n−1] から最小の値の位置 min を探し、
    /// min が i と違えば a[i] と a[min] を入れ替えて、a[i] を確定する。これを i = 0〜n−2 で行う。
    /// 最小の候補の更新は「a[j] &lt; a[min]」のときだけ（等しいときは前の候補のまま）。
    /// 離れた位置どうしを入れ替えるので、安定な並べ替えではない（例：2, 2, 1）。
    /// 処理と行の印は、表示する C のコード（Resources/Lab/Algorithms/info.sort.selection/code-basic.c.txt）と一対一で、
    /// gcc で実行した処理の列と一致することをテストで確かめている。
    /// </summary>
    public sealed class SelectionSort : IArrayAlgorithm
    {
        public const string Id = "info.sort.selection";
        public static readonly SelectionSort Instance = new SelectionSort();
        public const string PointerMin = "min";

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "basic" };
        public IReadOnlyList<string> PointerNames { get; } = new[] { PointerMin };
        public EventKind CompareConsequence => EventKind.Point;

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } =
            new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0],
                ["pass"] = new[] { "k", "i", "last" },
                ["min_start"] = new[] { "i", "v" },
                ["compare_new"] = new[] { "j", "m", "a", "b" },
                ["compare_keep"] = new[] { "j", "m", "a", "b" },
                ["new_min"] = new[] { "j", "v" },
                ["swap"] = new[] { "i", "m", "a", "b" },
                ["fix"] = new[] { "p", "v" },
                ["fix_noswap"] = new[] { "p", "v" },
                ["done"] = new string[0],
                ["q_next_yes"] = new[] { "x", "y" },
                ["q_next_no"] = new[] { "x", "y" },
            };

        private static string S(int v) => v.ToString(CultureInfo.InvariantCulture);

        public Trace Run(IReadOnlyList<int> input, string variantId)
        {
            Check(variantId);
            if (input == null) throw new ArgumentNullException(nameof(input));
            var a = new int[input.Count];
            for (var k = 0; k < a.Length; k++) a[k] = input[k];
            var n = a.Length;
            var events = new List<AlgoEvent>();
            for (var i = 0; i < n - 1; i++)
            {
                events.Add(new AlgoEvent(EventKind.Pass, i, lineId: "pass", vars: V("i", i),
                    textKey: "pass", textArgs: T("k", S(i + 1), "i", S(i), "last", S(n - 1))));
                var min = i;
                events.Add(new AlgoEvent(EventKind.Point, i, lineId: "minstart", vars: V("i", i), name: PointerMin,
                    textKey: "min_start", textArgs: T("i", S(i), "v", S(a[i]))));
                for (var j = i + 1; j < n; j++)
                {
                    var r = a[j].CompareTo(a[min]);
                    events.Add(new AlgoEvent(EventKind.Compare, j, min, Math.Sign(r), "cmp", V("i", i, "j", j, "min", min),
                        a[j] < a[min] ? "compare_new" : "compare_keep", T("j", S(j), "m", S(min), "a", S(a[j]), "b", S(a[min]))));
                    if (a[j] < a[min])
                    {
                        events.Add(new AlgoEvent(EventKind.Point, j, lineId: "newmin", vars: V("i", i, "j", j), name: PointerMin,
                            textKey: "new_min", textArgs: T("j", S(j), "v", S(a[j]))));
                        min = j;
                    }
                }
                if (min != i)
                {
                    events.Add(new AlgoEvent(EventKind.Swap, i, min, 0, "swap", V("i", i, "min", min), "swap",
                        T("i", S(i), "m", S(min), "a", S(a[i]), "b", S(a[min]))));
                    (a[i], a[min]) = (a[min], a[i]);
                    events.Add(new AlgoEvent(EventKind.Fix, i, textKey: "fix", textArgs: T("p", S(i), "v", S(a[i]))));
                }
                else
                {
                    events.Add(new AlgoEvent(EventKind.Fix, i, textKey: "fix_noswap", textArgs: T("p", S(i), "v", S(a[i]))));
                }
            }
            events.Add(new AlgoEvent(EventKind.Done, textKey: "done"));
            return new Trace(new ArrayState(input), events);
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId)
        {
            Check(variantId);
            var a = new int[input.Count];
            for (var k = 0; k < a.Length; k++) a[k] = input[k];
            var n = a.Length;
            int comparisons = 0, swaps = 0;
            for (var i = 0; i < n - 1; i++)
            {
                var min = i;
                for (var j = i + 1; j < n; j++)
                {
                    comparisons++;
                    if (a[j] < a[min]) min = j;
                }
                if (min != i)
                {
                    (a[i], a[min]) = (a[min], a[i]);
                    swaps++;
                }
            }
            return (comparisons, swaps, a);
        }

        private static void Check(string variantId)
        {
            if (variantId != "basic") throw new ArgumentException("選択ソートの変種 " + variantId + " は無い（basic）。");
        }
    }
}
