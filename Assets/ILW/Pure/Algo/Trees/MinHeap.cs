using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using static ILW.Algo.Core.AlgoArgs;

namespace ILW.Algo.Trees
{
    /// <summary>
    /// 最小ヒープ（配列で作る完全二分木。どの親の値も子の値以下）。位置 i の子は 2i+1・2i+2、親は (i−1)/2。
    /// insert（末尾に置いて、親より小さい間は上へ入れ替える）と pop_min（根を取り出し、末尾を根に移して、小さい子と入れ替えながら下へ）。
    /// </summary>
    public sealed class MinHeap : TreeBase, ITreeAlgorithm
    {
        public const string Id = "info.tree.heap";
        public const int Cap = 15;
        public static readonly MinHeap Instance = new MinHeap();

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "basic" };
        public int Capacity => Cap;
        public bool UsesLinks(string variantId) => false;
        public string ArrayName(string variantId) => "heap";
        public IReadOnlyList<(string label, string pointer)> Chains(string variantId) => NoChains;
        public string RootPointer(string variantId) => null;
        public string SizePointer(string variantId) => "n";
        public IReadOnlyList<(string list, string label)> ShownLists(string variantId) => NoLists;
        public IReadOnlyList<string> PointerNames { get; } = new[] { "i", "parent", "child" };
        public IReadOnlyList<StructureOp> Operations { get; } = new[] { new StructureOp(1, "insert", "入れる", "x"), new StructureOp(2, "pop_min", "最小を取り出す") };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("upcmp_yes", "upcmp_no"), ("pick_yes", "pick_no"), ("downcmp_yes", "downcmp_no") };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["start"] = new string[0], ["op"] = new[] { "k", "op" }, ["ret"] = new[] { "op", "r" },
            ["full_yes"] = new[] { "n" }, ["full_no"] = new[] { "n" }, ["i_start"] = new[] { "i" }, ["put"] = new[] { "i", "x" }, ["n_up"] = new[] { "n" },
            ["up_yes"] = new[] { "i" }, ["up_no"] = new[] { "i" }, ["parent_at"] = new[] { "p", "i" },
            ["upcmp_yes"] = new[] { "p", "pv", "i", "v" }, ["upcmp_no"] = new[] { "p", "pv", "i", "v" },
            ["upswap"] = new[] { "pv", "v" }, ["i_up"] = new[] { "i" },
            ["empty_yes"] = new string[0], ["empty_no"] = new[] { "n" }, ["min_take"] = new[] { "v" }, ["n_down"] = new[] { "n" },
            ["last"] = new[] { "n", "v" }, ["last_only"] = new string[0], ["shrink"] = new[] { "n" }, ["i_root"] = new string[0],
            ["down_yes"] = new[] { "i", "c", "n" }, ["down_no"] = new[] { "i", "c", "n" }, ["child_left"] = new[] { "c" },
            ["pick_yes"] = new[] { "l", "lv", "r", "rv" }, ["pick_no"] = new[] { "l", "lv", "r", "rv" }, ["pick_none"] = new[] { "c" },
            ["child_right"] = new[] { "c" },
            ["downcmp_yes"] = new[] { "i", "v", "c", "cv" }, ["downcmp_no"] = new[] { "i", "v", "c", "cv" },
            ["downswap"] = new[] { "v", "cv" }, ["i_down"] = new[] { "i" },
        };

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            CheckBasic(variantId);
            var r = new TreeRecorder(Cap, false);
            var n = 0;
            r.Ptr["n"] = 0;
            for (var k = 0; k < input.Count; k++)
            {
                var (code, x, _) = StructureOps.Decode(input[k]);
                var opText = StructureOps.Format(this, input[k]);
                r.Op(k, opText);
                if (code == 1) r.Return(Insert(r, ref n, x), opText);
                else if (code == 2) r.Return(PopMin(r, ref n), opText);
                else throw new ArgumentException("操作の種類 " + code + " は無い。");
            }
            return r.Build(ArrayState.EmptyCells(Cap, false, new Dictionary<string, int> { ["n"] = 0 }));
        }

        private static int Insert(TreeRecorder r, ref int n, int x)
        {
            var full = n == Cap;
            r.Step("full", null, full ? "full_yes" : "full_no", T("n", S(n)));
            if (full) return 0;
            var i = n;
            r.Point("i", i, null, null, "i_start", T("i", S(i)));
            r.Write(i, x, "put", V("i", i), "put", T("i", S(i), "x", S(x)));
            n++;
            r.Point("n", n, null, null, "n_up", T("n", S(n)));
            while (true)
            {
                var go = i > 0;
                r.Step("up", V("i", i), go ? "up_yes" : "up_no", T("i", S(i)));
                if (!go) break;
                var parent = (i - 1) / 2;
                r.Point("parent", parent, null, null, "parent_at", T("p", S(parent), "i", S(i)));
                int pv = r.Values[parent], v = r.Values[i];
                var stop = pv <= v;
                r.Add(new AlgoEvent(EventKind.Compare, parent, i, Math.Sign(pv.CompareTo(v)), "upcmp", V("i", i, "parent", parent),
                    stop ? "upcmp_yes" : "upcmp_no", T("p", S(parent), "pv", S(pv), "i", S(i), "v", S(v))));
                if (stop) break;
                r.Swap(parent, i, "upswap", V("i", i, "parent", parent), "upswap", T("pv", S(pv), "v", S(v)));
                i = parent;
                r.Point("i", i, null, null, "i_up", T("i", S(i)));
            }
            return 1;
        }

        private static int PopMin(TreeRecorder r, ref int n)
        {
            if (n == 0)
            {
                r.Step("empty", null, "empty_yes", T());
                return -1;
            }
            r.Step("empty", null, "empty_no", T("n", S(n)));
            var min = r.Values[0];
            r.Step(null, null, "min_take", T("v", S(min)));
            n--;
            r.Point("n", n, null, null, "n_down", T("n", S(n)));
            if (n > 0) r.Write(0, r.Values[n], "last", V("n", n), "last", T("n", S(n), "v", S(r.Values[n])), n);
            else r.Write(0, r.Values[0], "last", V("n", n), "last_only", T(), 0);
            r.Erase(n, null, null, "shrink", T("n", S(n)));
            var i = 0;
            r.Point("i", 0, null, null, "i_root", T());
            while (true)
            {
                var go = 2 * i + 1 < n;
                r.Step("down", V("i", i, "n", n), go ? "down_yes" : "down_no", T("i", S(i), "c", S(2 * i + 1), "n", S(n)));
                if (!go) break;
                var child = 2 * i + 1;
                r.Point("child", child, null, null, "child_left", T("c", S(child)));
                if (child + 1 < n)
                {
                    int lv = r.Values[child], rv = r.Values[child + 1];
                    var right = rv < lv;
                    r.Add(new AlgoEvent(EventKind.Compare, child + 1, child, Math.Sign(rv.CompareTo(lv)), "pick", V("child", child),
                        right ? "pick_yes" : "pick_no", T("l", S(child), "lv", S(lv), "r", S(child + 1), "rv", S(rv))));
                    if (right)
                    {
                        child++;
                        r.Point("child", child, null, null, "child_right", T("c", S(child)));
                    }
                }
                else r.Step("pick", V("child", child), "pick_none", T("c", S(child)));
                int v = r.Values[i], cv = r.Values[child];
                var stop = v <= cv;
                r.Add(new AlgoEvent(EventKind.Compare, i, child, Math.Sign(v.CompareTo(cv)), "downcmp", V("i", i, "child", child),
                    stop ? "downcmp_yes" : "downcmp_no", T("i", S(i), "v", S(v), "c", S(child), "cv", S(cv))));
                if (stop) break;
                r.Swap(i, child, "downswap", V("i", i, "child", child), "downswap", T("v", S(v), "cv", S(cv)));
                i = child;
                r.Point("i", i, null, null, "i_down", T("i", S(i)));
            }
            return min;
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var t = Run(input, variantId);
            return (t.Totals.Comparisons, t.Totals.Swaps, Items(t.Final).ToArray());
        }

        /// <summary>ヒープに入っている値（位置 0〜n−1）。</summary>
        public static IEnumerable<int> Items(ArrayState s) => Enumerable.Range(0, s.Pointers["n"]).Select(k => s[k]);

        public string Dump(ArrayState s, string v) => string.Concat(Items(s).Select(x => " " + S(x)));
        public string Show(ArrayState s, string v) => "[" + string.Join(", ", Items(s).Select(S)) + "]";

        public int[] RandomOps(SplitMix64 rng, int count, string variantId)
        {
            var ops = new List<int>();
            var size = 0;
            for (var k = 0; k < count; k++)
            {
                var insert = rng.NextInt(1, 10) <= 6 && size < Cap;
                if (insert) { ops.Add(StructureOps.Encode(1, rng.NextInt(1, 30))); size++; }
                else { ops.Add(StructureOps.Encode(2)); size = Math.Max(0, size - 1); }
            }
            return ops.ToArray();
        }
    }
}
