using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ILW.Algo.Core;
using static ILW.Algo.Core.AlgoArgs;

namespace ILW.Algo.Searching
{
    /// <summary>探索の共通部分：探す値 x を使い、見つかった位置（無ければ −1）を返し、探す範囲を持つ。</summary>
    public abstract class SearchBase
    {
        public bool UsesTarget => true;
        public bool ReturnsValue => true;
        public bool UsesRange => true;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "basic" };

        protected static string S(int v) => v.ToString(CultureInfo.InvariantCulture);

        protected static int[] Copy(IReadOnlyList<int> input, string variantId)
        {
            if (variantId != "basic") throw new ArgumentException("変種 " + variantId + " は無い（basic）。");
            if (input == null) throw new ArgumentNullException(nameof(input));
            return input.ToArray();
        }

        /// <summary>間違いの答え：見つかったのに −1、等しくない値の位置（2 つまで）。</summary>
        protected static void AddCommonWrong(List<(int, string, IReadOnlyDictionary<string, string>)> list, IReadOnlyList<int> a, int r, int x)
        {
            if (r >= 0) list.Add((-1, "q_wrong_none", T("x", S(x), "r", S(r))));
            var others = Enumerable.Range(0, a.Count).Where(k => a[k] != x).OrderBy(k => Math.Abs(a[k] - x)).ThenBy(k => k).Take(2);
            foreach (var k in others) list.Add((k, "q_wrong_index", T("k", S(k), "v", S(a[k]), "x", S(x))));
        }
    }

    /// <summary>
    /// 線形探索：a[0] から順に x と比べ、最初に等しかった位置を返す。最後まで無ければ −1。並び方の前提は無い。
    /// 処理と行の印は表示する C のコードと一対一で、gcc で一致をテストしている。
    /// </summary>
    public sealed class LinearSearch : SearchBase, IArrayAlgorithm
    {
        public const string Id = "info.search.linear";
        // 静的な初期化は書いた順に行われるので、Instance より前に置く
        private static readonly string[] EqArgs = { "i", "v", "x", "op" };
        public static readonly LinearSearch Instance = new LinearSearch();

        string IArrayAlgorithm.Id => Id;
        public bool NeedsSortedInput => false;
        public IReadOnlyList<string> PointerNames { get; } = new[] { "i" };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("eq_yes", "eq_no") };


        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } =
            new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0],
                ["loop_yes"] = new[] { "i", "n" },
                ["loop_no"] = new[] { "i", "n" },
                ["eq_yes"] = EqArgs, ["eq_no"] = EqArgs,
                ["ret_found"] = new[] { "i", "x" },
                ["ret_none"] = new[] { "x" },
                ["q_wrong_none"] = new[] { "x", "r" },
                ["q_wrong_index"] = new[] { "k", "v", "x" },
                ["q_wrong_later"] = new[] { "k", "x", "r" },
            };

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var a = Copy(input, variantId);
            var n = a.Length;
            var x = target;
            var events = new List<AlgoEvent>();
            for (var i = 0; ; i++)
            {
                var go = i < n;
                events.Add(new AlgoEvent(EventKind.Point, i, lineId: "loop", vars: V("i", i), name: "i",
                    textKey: go ? "loop_yes" : "loop_no", textArgs: T("i", S(i), "n", S(n)), setRange: (i, n - 1)));
                if (!go) break;
                var eq = a[i] == x;
                events.Add(new AlgoEvent(EventKind.Compare, i, -1, Math.Sign(a[i].CompareTo(x)), "cmp", V("i", i),
                    eq ? "eq_yes" : "eq_no", T("i", S(i), "v", S(a[i]), "x", S(x), "op", "==")));
                if (eq)
                {
                    events.Add(new AlgoEvent(EventKind.End, i, result: i, textKey: "ret_found", textArgs: T("i", S(i), "x", S(x))));
                    return new Trace(new ArrayState(input), events);
                }
            }
            events.Add(new AlgoEvent(EventKind.End, result: -1, textKey: "ret_none", textArgs: T("x", S(x))));
            return new Trace(new ArrayState(input), events);
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var a = Copy(input, variantId);
            var c = 0;
            for (var i = 0; i < a.Length; i++)
            {
                c++;
                if (a[i] == target) break;
            }
            return (c, 0, a);
        }

        public IReadOnlyList<(int value, string textKey, IReadOnlyDictionary<string, string> args)> WrongReturns(Trace trace, int target)
        {
            var a = trace.Initial.Values;
            var r = trace.ReturnValue().Value;
            var list = new List<(int, string, IReadOnlyDictionary<string, string>)>();
            if (r >= 0)
            {
                var later = Enumerable.Range(r + 1, a.Count - r - 1).Where(k => a[k] == target).Select(k => (int?)k).FirstOrDefault();
                if (later.HasValue) list.Add((later.Value, "q_wrong_later", T("k", S(later.Value), "x", S(target), "r", S(r))));
            }
            AddCommonWrong(list, a, r, target);
            return list;
        }
    }

    /// <summary>
    /// 二分探索：小さい順に並んだ配列で、探す範囲 a[lo]〜a[hi] の真ん中 a[mid] と x を比べ、範囲を半分ずつ狭める（閉区間）。
    /// mid = lo + (hi − lo) / 2（小数点以下を切り捨て）。同じ値が複数あるときは、最初に調べて等しかった位置を返す（最初の位置とは限らない）。
    /// 前提：a は小さい順に並んでいること。処理と行の印は表示する C のコードと一対一で、gcc で一致をテストしている。
    /// </summary>
    public sealed class BinarySearch : SearchBase, IArrayAlgorithm
    {
        public const string Id = "info.search.binary";
        // 静的な初期化は書いた順に行われるので、Instance より前に置く
        private static readonly string[] CmpArgs = { "m", "v", "x", "op" };
        public static readonly BinarySearch Instance = new BinarySearch();

        string IArrayAlgorithm.Id => Id;
        public bool NeedsSortedInput => true;
        public IReadOnlyList<string> PointerNames { get; } = new[] { "mid" };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("eq_yes", "eq_no"), ("lt_yes", "lt_no") };


        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } =
            new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0],
                ["loop_yes"] = new[] { "lo", "hi" },
                ["loop_no"] = new[] { "lo", "hi" },
                ["mid"] = new[] { "m", "lo", "hi" },
                ["eq_yes"] = CmpArgs, ["eq_no"] = CmpArgs,
                ["lt_yes"] = CmpArgs, ["lt_no"] = CmpArgs,
                ["ret_found"] = new[] { "i", "x" },
                ["ret_none"] = new[] { "x" },
                ["q_wrong_none"] = new[] { "x", "r" },
                ["q_wrong_index"] = new[] { "k", "v", "x" },
                ["q_wrong_other"] = new[] { "k", "x", "r" },
                ["q_wrong_insert"] = new[] { "v", "x" },
            };

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var a = Copy(input, variantId);
            CheckSorted(a);
            var x = target;
            var events = new List<AlgoEvent>();
            int lo = 0, hi = a.Length - 1;
            while (true)
            {
                var go = lo <= hi;
                events.Add(new AlgoEvent(EventKind.Step, lineId: "loop", vars: V("lo", lo, "hi", hi),
                    textKey: go ? "loop_yes" : "loop_no", textArgs: T("lo", S(lo), "hi", S(hi)), setRange: (lo, hi)));
                if (!go) break;
                var mid = lo + (hi - lo) / 2;
                events.Add(new AlgoEvent(EventKind.Point, mid, lineId: "mid", vars: V("lo", lo, "hi", hi), name: "mid",
                    textKey: "mid", textArgs: T("m", S(mid), "lo", S(lo), "hi", S(hi))));
                var eq = a[mid] == x;
                events.Add(new AlgoEvent(EventKind.Compare, mid, -1, Math.Sign(a[mid].CompareTo(x)), "cmp", V("mid", mid),
                    eq ? "eq_yes" : "eq_no", T("m", S(mid), "v", S(a[mid]), "x", S(x), "op", "==")));
                if (eq)
                {
                    events.Add(new AlgoEvent(EventKind.End, mid, result: mid, textKey: "ret_found", textArgs: T("i", S(mid), "x", S(x))));
                    return new Trace(new ArrayState(input), events);
                }
                var lt = a[mid] < x;
                events.Add(new AlgoEvent(EventKind.Compare, mid, -1, Math.Sign(a[mid].CompareTo(x)), "cmplt", V("mid", mid),
                    lt ? "lt_yes" : "lt_no", T("m", S(mid), "v", S(a[mid]), "x", S(x), "op", "<")));
                if (lt) lo = mid + 1;
                else hi = mid - 1;
            }
            events.Add(new AlgoEvent(EventKind.End, result: -1, textKey: "ret_none", textArgs: T("x", S(x))));
            return new Trace(new ArrayState(input), events);
        }

        /// <summary>前提（小さい順）を満たさない入力は、理由つきで受け付けない（黙って並べ替えたりしない）。</summary>
        public static void CheckSorted(IReadOnlyList<int> a)
        {
            for (var k = 0; k + 1 < a.Count; k++)
                if (a[k] > a[k + 1])
                    throw new ArgumentException("二分探索は小さい順に並んだ配列が前提。a[" + k + "] = " + a[k] + " > a[" + (k + 1) + "] = " + a[k + 1] + "。");
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var a = Copy(input, variantId);
            CheckSorted(a);
            int c = 0, lo = 0, hi = a.Length - 1;
            while (lo <= hi)
            {
                var mid = lo + (hi - lo) / 2;
                c++;
                if (a[mid] == target) break;
                c++;
                if (a[mid] < target) lo = mid + 1;
                else hi = mid - 1;
            }
            return (c, 0, a);
        }

        public IReadOnlyList<(int value, string textKey, IReadOnlyDictionary<string, string> args)> WrongReturns(Trace trace, int target)
        {
            var a = trace.Initial.Values;
            var r = trace.ReturnValue().Value;
            var list = new List<(int, string, IReadOnlyDictionary<string, string>)>();
            if (r >= 0)
            {
                var other = Enumerable.Range(0, a.Count).Where(k => k != r && a[k] == target).Select(k => (int?)k).FirstOrDefault();
                if (other.HasValue) list.Add((other.Value, "q_wrong_other", T("k", S(other.Value), "x", S(target), "r", S(r))));
            }
            else
            {
                // x を入れるとしたら（小さい順を保って）入る位置 ＝ x より小さい値の数
                var insert = a.Count(v => v < target);
                list.Add((insert, "q_wrong_insert", T("v", S(insert), "x", S(target))));
            }
            AddCommonWrong(list, a, r, target);
            return list;
        }
    }
}
