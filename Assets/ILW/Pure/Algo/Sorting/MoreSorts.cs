using System;
using System.Collections.Generic;
using System.Globalization;
using ILW.Algo.Core;
using static ILW.Algo.Sorting.BubbleSort;

namespace ILW.Algo.Sorting
{
    /// <summary>
    /// 挿入ソート（小さい順）。a[i] を key に取っておき、左の並んだ部分 a[0]〜a[i−1] の中で、key より大きい値を右へ 1 つずつずらし、
    /// 空いた位置に key を書き込む。比較は「a[j] &lt;= key ならやめる」（等しい値は追い越さない：安定）。
    /// 処理と行の印は表示する C のコード（code-basic.c.txt）と一対一で、gcc で一致をテストしている。
    /// </summary>
    public sealed class InsertionSort : SortAlgorithmBase, IArrayAlgorithm
    {
        public const string Id = "info.sort.insertion";
        public static readonly InsertionSort Instance = new InsertionSort();

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "basic" };
        public IReadOnlyList<string> PointerNames { get; } = new[] { "i" };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("compare_shift", "compare_stop") };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } =
            new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0],
                ["pass"] = new[] { "k", "i", "last" },
                ["key"] = new[] { "i", "v" },
                ["compare_shift"] = new[] { "j", "j1", "a", "key" },
                ["compare_stop"] = new[] { "j", "j1", "a", "key" },
                ["shift"] = new[] { "j", "j1", "a" },
                ["insert"] = new[] { "p", "v", "i" },
                ["done"] = new string[0],
            };

        private static string S(int v) => v.ToString(CultureInfo.InvariantCulture);

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            Basic(variantId);
            var a = Copy(input);
            var n = a.Length;
            var events = new List<AlgoEvent>();
            for (var i = 1; i < n; i++)
            {
                events.Add(new AlgoEvent(EventKind.Pass, i - 1, lineId: "pass", vars: V("i", i),
                    textKey: "pass", textArgs: T("k", S(i), "i", S(i), "last", S(i - 1))));
                var key = a[i];
                events.Add(new AlgoEvent(EventKind.Point, i, lineId: "key", vars: V("i", i), name: "i",
                    textKey: "key", textArgs: T("i", S(i), "v", S(key))));
                var j = i - 1;
                while (j >= 0)
                {
                    var args = T("j", S(j), "j1", S(j + 1), "a", S(a[j]), "key", S(key));
                    var stop = a[j] <= key;
                    events.Add(new AlgoEvent(EventKind.Compare, j, -1, Math.Sign(a[j].CompareTo(key)), "cmp", V("i", i, "j", j, "key", key),
                        stop ? "compare_stop" : "compare_shift", args));
                    if (stop) break;
                    events.Add(new AlgoEvent(EventKind.Write, j + 1, j, a[j], "shift", V("i", i, "j", j), "shift",
                        T("j", S(j), "j1", S(j + 1), "a", S(a[j]))));
                    a[j + 1] = a[j];
                    j--;
                }
                events.Add(new AlgoEvent(EventKind.Write, j + 1, -1, key, "insert", V("i", i, "j", j), "insert",
                    T("p", S(j + 1), "v", S(key), "i", S(i))));
                a[j + 1] = key;
            }
            events.Add(new AlgoEvent(EventKind.Done, textKey: "done"));
            return new Trace(new ArrayState(input), events);
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            Basic(variantId);
            var a = Copy(input);
            var comparisons = 0;
            for (var i = 1; i < a.Length; i++)
            {
                var key = a[i];
                var j = i - 1;
                while (j >= 0)
                {
                    comparisons++;
                    if (a[j] <= key) break;
                    a[j + 1] = a[j];
                    j--;
                }
                a[j + 1] = key;
            }
            return (comparisons, 0, a);
        }

        internal static int[] Copy(IReadOnlyList<int> input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            var a = new int[input.Count];
            for (var k = 0; k < a.Length; k++) a[k] = input[k];
            return a;
        }

        internal static void Basic(string variantId)
        {
            if (variantId != "basic") throw new ArgumentException("変種 " + variantId + " は無い（basic）。");
        }
    }

    /// <summary>
    /// マージソート（ボトムアップ：繰り返しで書く形）。幅 1, 2, 4, … の並んだ区間を 2 つずつ併合（マージ）していく。
    /// 併合は作業用の配列 b に小さい方から取り出して並べ、最後に a へ書き戻す。比較は「a[i] &lt;= a[j] なら左から取る」（安定）。
    /// 再帰で書く形（トップダウン）とは併合する区間の組み方が違うことがある（比較の回数も違うことがある）。
    /// 処理と行の印は表示する C のコードと一対一で、gcc で一致をテストしている。
    /// </summary>
    public sealed class MergeSort : SortAlgorithmBase, IArrayAlgorithm
    {
        public const string Id = "info.sort.merge";
        public static readonly MergeSort Instance = new MergeSort();

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "basic" };
        public IReadOnlyList<string> PointerNames { get; } = new[] { "lo", "mid" };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("compare_left", "compare_right") };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } =
            new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0],
                ["pass"] = new[] { "k", "w", "w2" },
                ["merge"] = new[] { "lo", "m1", "mid", "h1" },
                ["mid"] = new[] { "mid" },
                ["compare_left"] = new[] { "i", "j", "a", "b" },
                ["compare_right"] = new[] { "i", "j", "a", "b" },
                ["write"] = new[] { "k", "v" },
                ["done"] = new string[0],
            };

        private static string S(int v) => v.ToString(CultureInfo.InvariantCulture);

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            InsertionSort.Basic(variantId);
            var a = InsertionSort.Copy(input);
            var n = a.Length;
            var b = new int[n];
            var events = new List<AlgoEvent>();
            var pass = 0;
            for (var width = 1; width < n; width *= 2)
            {
                events.Add(new AlgoEvent(EventKind.Pass, pass, lineId: "pass", vars: V("width", width),
                    textKey: "pass", textArgs: T("k", S(pass + 1), "w", S(width), "w2", S(2 * width))));
                pass++;
                for (var lo = 0; lo < n - width; lo += 2 * width)
                {
                    var mid = lo + width;
                    var hi = Math.Min(lo + 2 * width, n);
                    events.Add(new AlgoEvent(EventKind.Point, lo, lineId: "merge", vars: V("lo", lo, "mid", mid, "hi", hi), name: "lo",
                        textKey: "merge", textArgs: T("lo", S(lo), "m1", S(mid - 1), "mid", S(mid), "h1", S(hi - 1))));
                    events.Add(new AlgoEvent(EventKind.Point, mid, name: "mid", textKey: "mid", textArgs: T("mid", S(mid))));
                    int i = lo, j = mid, k = lo;
                    while (i < mid && j < hi)
                    {
                        var left = a[i] <= a[j];
                        events.Add(new AlgoEvent(EventKind.Compare, i, j, Math.Sign(a[i].CompareTo(a[j])), "cmp", V("i", i, "j", j),
                            left ? "compare_left" : "compare_right", T("i", S(i), "j", S(j), "a", S(a[i]), "b", S(a[j]))));
                        if (left) b[k++] = a[i++];
                        else b[k++] = a[j++];
                    }
                    while (i < mid) b[k++] = a[i++];
                    while (j < hi) b[k++] = a[j++];
                    for (k = lo; k < hi; k++)
                    {
                        events.Add(new AlgoEvent(EventKind.Write, k, -1, b[k], "write", V("k", k), "write", T("k", S(k), "v", S(b[k]))));
                        a[k] = b[k];
                    }
                }
            }
            events.Add(new AlgoEvent(EventKind.Done, textKey: "done"));
            return new Trace(new ArrayState(input), events);
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            InsertionSort.Basic(variantId);
            var a = InsertionSort.Copy(input);
            var n = a.Length;
            var b = new int[n];
            var comparisons = 0;
            for (var width = 1; width < n; width *= 2)
                for (var lo = 0; lo < n - width; lo += 2 * width)
                {
                    var mid = lo + width;
                    var hi = Math.Min(lo + 2 * width, n);
                    int i = lo, j = mid, k = lo;
                    while (i < mid && j < hi)
                    {
                        comparisons++;
                        if (a[i] <= a[j]) b[k++] = a[i++];
                        else b[k++] = a[j++];
                    }
                    while (i < mid) b[k++] = a[i++];
                    while (j < hi) b[k++] = a[j++];
                    for (k = lo; k < hi; k++) a[k] = b[k];
                }
            return (comparisons, 0, a);
        }
    }

    /// <summary>
    /// クイックソート（末尾の値をピボットにする分け方：Lomuto の分割）。a[lo]〜a[hi] を、ピボットより小さい値と、それ以外に分け、
    /// ピボットを間に置く（その位置は確定）。左の部分、右の部分の順に、同じことを繰り返す（再帰）。
    /// C のコードは i と j が同じでも入れ替えの文を実行するので、その入れ替え（値は変わらない）も交換の回数に数える。
    /// 処理と行の印は表示する C のコードと一対一で、gcc で一致をテストしている。
    /// </summary>
    public sealed class QuickSort : SortAlgorithmBase, IArrayAlgorithm
    {
        public const string Id = "info.sort.quick";
        public static readonly QuickSort Instance = new QuickSort();

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "basic" };
        public IReadOnlyList<string> PointerNames { get; } = new[] { "pivot", "i" };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("compare_less", "compare_notless") };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } =
            new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0],
                ["part"] = new[] { "k", "lo", "hi", "v" },
                ["pivot"] = new[] { "p", "v" },
                ["i_start"] = new[] { "i" },
                ["compare_less"] = new[] { "j", "a", "p", "b", "i" },
                ["compare_notless"] = new[] { "j", "a", "p", "b", "i" },
                ["swap"] = new[] { "i", "j", "a", "b" },
                ["swap_same"] = new[] { "i", "a" },
                ["i_move"] = new[] { "i" },
                ["place"] = new[] { "i", "p", "a", "b" },
                ["fix_pivot"] = new[] { "p", "v" },
                ["fix_single"] = new[] { "p", "v" },
                ["done"] = new string[0],
            };

        private static string S(int v) => v.ToString(CultureInfo.InvariantCulture);

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            InsertionSort.Basic(variantId);
            var a = InsertionSort.Copy(input);
            var events = new List<AlgoEvent>();
            var parts = 0;
            Quick(a, 0, a.Length - 1, events, ref parts);
            events.Add(new AlgoEvent(EventKind.Done, textKey: "done"));
            return new Trace(new ArrayState(input), events);
        }

        private static void Quick(int[] a, int lo, int hi, List<AlgoEvent> events, ref int parts)
        {
            if (lo >= hi)
            {
                // 1 つだけの部分：その値はもう動かない（a[lo] は確定）
                if (lo == hi) events.Add(new AlgoEvent(EventKind.Fix, lo, textKey: "fix_single", textArgs: T("p", S(lo), "v", S(a[lo]))));
                return;
            }
            var pivot = a[hi];
            events.Add(new AlgoEvent(EventKind.Pass, parts, lineId: "part", vars: V("lo", lo, "hi", hi),
                textKey: "part", textArgs: T("k", S(parts + 1), "lo", S(lo), "hi", S(hi), "v", S(pivot))));
            parts++;
            events.Add(new AlgoEvent(EventKind.Point, hi, name: "pivot", textKey: "pivot", textArgs: T("p", S(hi), "v", S(pivot))));
            var i = lo;
            events.Add(new AlgoEvent(EventKind.Point, i, name: "i", textKey: "i_start", textArgs: T("i", S(i))));
            for (var j = lo; j < hi; j++)
            {
                var less = a[j] < pivot;
                events.Add(new AlgoEvent(EventKind.Compare, j, hi, Math.Sign(a[j].CompareTo(pivot)), "cmp", V("j", j, "i", i),
                    less ? "compare_less" : "compare_notless", T("j", S(j), "a", S(a[j]), "p", S(hi), "b", S(pivot), "i", S(i))));
                if (!less) continue;
                events.Add(i == j
                    ? new AlgoEvent(EventKind.Swap, i, j, 0, "swap", V("i", i, "j", j), "swap_same", T("i", S(i), "a", S(a[i])))
                    : new AlgoEvent(EventKind.Swap, i, j, 0, "swap", V("i", i, "j", j), "swap", T("i", S(i), "j", S(j), "a", S(a[i]), "b", S(a[j]))));
                (a[i], a[j]) = (a[j], a[i]);
                i++;
                events.Add(new AlgoEvent(EventKind.Point, i, name: "i", textKey: "i_move", textArgs: T("i", S(i))));
            }
            events.Add(new AlgoEvent(EventKind.Swap, i, hi, 0, "place", V("i", i, "hi", hi), "place", T("i", S(i), "p", S(hi), "a", S(a[i]), "b", S(a[hi]))));
            (a[i], a[hi]) = (a[hi], a[i]);
            events.Add(new AlgoEvent(EventKind.Fix, i, textKey: "fix_pivot", textArgs: T("p", S(i), "v", S(a[i]))));
            Quick(a, lo, i - 1, events, ref parts);
            Quick(a, i + 1, hi, events, ref parts);
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            InsertionSort.Basic(variantId);
            var a = InsertionSort.Copy(input);
            int comparisons = 0, swaps = 0;
            // 深い再帰を避けるため、範囲を積み上げて処理する（左の部分を先に：Run と同じ順）
            var stack = new Stack<(int lo, int hi)>();
            stack.Push((0, a.Length - 1));
            while (stack.Count > 0)
            {
                var (lo, hi) = stack.Pop();
                if (lo >= hi) continue;
                var pivot = a[hi];
                var i = lo;
                for (var j = lo; j < hi; j++)
                {
                    comparisons++;
                    if (a[j] < pivot)
                    {
                        (a[i], a[j]) = (a[j], a[i]);
                        swaps++;
                        i++;
                    }
                }
                (a[i], a[hi]) = (a[hi], a[i]);
                swaps++;
                stack.Push((i + 1, hi));
                stack.Push((lo, i - 1));
            }
            return (comparisons, swaps, a);
        }
    }
}
