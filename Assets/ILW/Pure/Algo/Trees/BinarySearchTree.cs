using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using static ILW.Algo.Core.AlgoArgs;

namespace ILW.Algo.Trees
{
    /// <summary>
    /// 二分探索木（構造体とポインタ）：どのノードでも、左の子孫の値は小さく、右の子孫の値は大きい。
    /// insert（同じ値は入れない）・search・remove_value（子が 2 つなら、右の部分木の最小の値を写してそのノードを消す）。
    /// </summary>
    public sealed class BinarySearchTree : TreeBase, ITreeAlgorithm
    {
        public const string Id = "info.tree.bst";
        public const int Pool = 15;
        private static readonly string[] Cmp = { "v", "x" };
        public static readonly BinarySearchTree Instance = new BinarySearchTree();

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "basic" };
        public int Capacity => Pool;
        public bool UsesLinks(string variantId) => true;
        public string ArrayName(string variantId) => "node";
        public IReadOnlyList<(string label, string pointer)> Chains(string variantId) => NoChains;
        public string RootPointer(string variantId) => "root";
        public string SizePointer(string variantId) => null;
        public IReadOnlyList<(string list, string label)> ShownLists(string variantId) => NoLists;
        public IReadOnlyList<string> PointerNames { get; } = new[] { "root", "p", "parent", "s", "sp", "child" };
        public IReadOnlyList<StructureOp> Operations { get; } = new[]
        {
            new StructureOp(1, "insert", "入れる", "x"), new StructureOp(2, "search", "探す", "x"), new StructureOp(3, "remove_value", "消す", "x"),
        };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[]
        {
            ("eq_yes", "eq_no"), ("lt_yes", "lt_no"), ("ieq_yes", "ieq_no"), ("ilt_yes", "ilt_no"), ("req_yes", "req_no"), ("rlt_yes", "rlt_no"),
        };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["start"] = new string[0], ["op"] = new[] { "k", "op" }, ["ret"] = new[] { "op", "r" },
            ["p_start"] = new[] { "to" }, ["parent_start"] = new string[0],
            ["scan_yes"] = new[] { "v" }, ["scan_no"] = new string[0], ["iscan_no"] = new string[0], ["rscan_no"] = new string[0],
            ["eq_yes"] = Cmp, ["eq_no"] = Cmp, ["lt_yes"] = Cmp, ["lt_no"] = Cmp,
            ["ieq_yes"] = Cmp, ["ieq_no"] = Cmp, ["ilt_yes"] = Cmp, ["ilt_no"] = Cmp,
            ["req_yes"] = Cmp, ["req_no"] = Cmp, ["rlt_yes"] = Cmp, ["rlt_no"] = Cmp,
            ["go_left"] = new[] { "to" }, ["go_right"] = new[] { "to" }, ["parent_move"] = new[] { "v" },
            ["alloc"] = new[] { "x" }, ["isroot_yes"] = new string[0], ["isroot_no"] = new[] { "pv" },
            ["side_yes"] = Cmp, ["side_no"] = Cmp, ["link_left"] = new[] { "pv", "x" }, ["link_right"] = new[] { "pv", "x" },
            ["notfound_yes"] = new string[0], ["notfound_no"] = new[] { "v" },
            ["two_yes"] = new[] { "v" }, ["two_no"] = new[] { "v" }, ["sp_start"] = new[] { "v" }, ["s_start"] = new[] { "to" },
            ["minwalk_yes"] = new[] { "v" }, ["minwalk_no"] = new[] { "v" }, ["sp_move"] = new[] { "v" }, ["s_move"] = new[] { "to" },
            ["copy"] = new[] { "v", "old" }, ["parent_succ"] = new[] { "v" }, ["p_succ"] = new[] { "v" },
            ["pick_yes"] = new[] { "to" }, ["pick_no"] = new[] { "to" },
            ["rroot_yes"] = new[] { "to" }, ["rroot_no"] = new string[0],
            ["which_yes"] = new[] { "pv", "to" }, ["which_no"] = new[] { "pv", "to" }, ["free"] = new[] { "v" },
        };

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            CheckBasic(variantId);
            var r = new TreeRecorder(Pool, true);
            var root = -1;
            r.Ptr["root"] = -1;
            for (var k = 0; k < input.Count; k++)
            {
                var (code, x, _) = StructureOps.Decode(input[k]);
                var opText = StructureOps.Format(this, input[k]);
                r.Op(k, opText);
                switch (code)
                {
                    case 1: r.Return(Insert(r, ref root, x), opText); break;
                    case 2: r.Return(Search(r, root, x), opText); break;
                    case 3: r.Return(Remove(r, ref root, x), opText); break;
                    default: throw new ArgumentException("操作の種類 " + code + " は無い。");
                }
            }
            return r.Build(ArrayState.EmptyTree(Pool, new Dictionary<string, int> { ["root"] = -1 }));
        }

        /// <summary>根から x を探して下りる（search・insert・remove_value で同じ形。印と文の鍵だけが違う）。見つかったノード（無ければ −1）と、最後に通ったノード（parent）。</summary>
        private static (int found, int parent) Descend(TreeRecorder r, int root, int x, string begin, string scan, string scanNo, string eq, string lt, string cmpLine, string lessLine, bool trackParent)
        {
            var parent = -1;
            var p = root;
            if (trackParent) r.Point("parent", -1, null, null, "parent_start", T());
            r.Point("p", p, begin, null, "p_start", T("to", r.NodeText(p)));
            while (true)
            {
                var go = p >= 0;
                r.Step(scan, null, go ? "scan_yes" : scanNo, go ? T("v", S(r.Values[p])) : T());
                if (!go) return (-1, parent);
                var v = r.Values[p];
                r.Compare(p, x, cmpLine, V("p->value", v), x == v ? eq + "_yes" : eq + "_no", T("v", S(v), "x", S(x)));
                if (x == v) return (p, parent);
                if (trackParent)
                {
                    parent = p;
                    r.Point("parent", p, null, null, "parent_move", T("v", S(v)));
                }
                var less = x < v;
                r.Compare(p, x, lessLine, V("p->value", v), less ? lt + "_yes" : lt + "_no", T("v", S(v), "x", S(x)));
                p = less ? r.Left[p] : r.Right[p];
                r.Point("p", p, null, null, less ? "go_left" : "go_right", T("to", r.NodeText(p)));
            }
        }

        private static int Search(TreeRecorder r, int root, int x) =>
            Descend(r, root, x, "sbegin", "scan", "scan_no", "eq", "lt", "cmp", "less", false).found >= 0 ? 1 : 0;

        private static int Insert(TreeRecorder r, ref int root, int x)
        {
            var (found, parent) = Descend(r, root, x, "ibegin", "iscan", "iscan_no", "ieq", "ilt", "icmp", "iless", true);
            if (found >= 0) return 0;
            var q = r.FreeSlot();
            r.Write(q, x, "alloc", V("x", x), "alloc", T("x", S(x)));
            if (parent < 0)
            {
                root = q;
                r.Point("root", q, "isroot", null, "isroot_yes", T());
                return 1;
            }
            var pv = r.Values[parent];
            r.Step("isroot", null, "isroot_no", T("pv", S(pv)));
            var left = x < pv;
            r.Compare(parent, x, "side", V("parent->value", pv), left ? "side_yes" : "side_no", T("v", S(pv), "x", S(x)));
            r.Link(parent, left, q, null, null, left ? "link_left" : "link_right", T("pv", S(pv), "x", S(x)));
            return 1;
        }

        private static int Remove(TreeRecorder r, ref int root, int x)
        {
            var (p, parent) = Descend(r, root, x, "rbegin", "rscan", "rscan_no", "req", "rlt", "rcmp", "rless", true);
            if (p < 0)
            {
                r.Step("notfound", null, "notfound_yes", T());
                return 0;
            }
            r.Step("notfound", null, "notfound_no", T("v", S(r.Values[p])));
            var two = r.Left[p] >= 0 && r.Right[p] >= 0;
            r.Step("two", null, two ? "two_yes" : "two_no", T("v", S(r.Values[p])));
            if (two)
            {
                // 右の部分木の最小（左へ下りきったノード）s と、その親 sp
                var sp = p;
                r.Point("sp", sp, null, null, "sp_start", T("v", S(r.Values[sp])));
                var s = r.Right[p];
                r.Point("s", s, "succ", null, "s_start", T("to", r.NodeText(s)));
                while (true)
                {
                    var go = r.Left[s] >= 0;
                    r.Step("minwalk", null, go ? "minwalk_yes" : "minwalk_no", T("v", S(r.Values[s])));
                    if (!go) break;
                    sp = s;
                    r.Point("sp", sp, null, null, "sp_move", T("v", S(r.Values[sp])));
                    s = r.Left[s];
                    r.Point("s", s, null, null, "s_move", T("to", r.NodeText(s)));
                }
                var old = r.Values[p];
                r.Write(p, r.Values[s], "copy", V("s->value", r.Values[s]), "copy", T("v", S(r.Values[s]), "old", S(old)), s);
                parent = sp;
                r.Point("parent", parent, null, null, "parent_succ", T("v", S(r.Values[parent])));
                p = s;
                r.Point("p", p, "moveto", null, "p_succ", T("v", S(r.Values[p])));
            }
            var hasLeft = r.Left[p] >= 0;
            var child = hasLeft ? r.Left[p] : r.Right[p];
            r.Point("child", child, "pick", null, hasLeft ? "pick_yes" : "pick_no", T("to", r.NodeText(child)));
            if (parent < 0)
            {
                root = child;
                r.Point("root", child, "rroot", null, "rroot_yes", T("to", r.NodeText(child)));
            }
            else
            {
                r.Step("rroot", null, "rroot_no", T());
                var isLeft = r.Left[parent] == p;
                r.Link(parent, isLeft, child, "which", null, isLeft ? "which_yes" : "which_no", T("pv", S(r.Values[parent]), "to", r.NodeText(child)));
            }
            r.Erase(p, "free", null, "free", T("v", S(r.Values[p])));
            return 1;
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var t = Run(input, variantId);
            return (t.Totals.Comparisons, t.Totals.Swaps, t.Final.Values.ToArray());
        }

        public string Dump(ArrayState s, string v) => TreeShape.Dump(s, s.Pointers["root"]);
        public string Show(ArrayState s, string v) => TreeShape.Show(s, s.Pointers["root"]);

        public int[] RandomOps(SplitMix64 rng, int count, string variantId)
        {
            var ops = new List<int>();
            var values = new HashSet<int>(); // 今木にある値（ノードを置ける数を超えないように）
            for (var k = 0; k < count; k++)
            {
                var c = rng.NextInt(1, 10);
                var x = values.Count > 0 && rng.NextInt(0, 2) > 0 ? values.ElementAt(rng.NextInt(0, values.Count - 1)) : rng.NextInt(1, 30);
                if (c <= 5 && values.Count >= Pool && !values.Contains(x)) c = 6;
                if (c <= 5) { ops.Add(StructureOps.Encode(1, x)); values.Add(x); }
                else if (c <= 7) ops.Add(StructureOps.Encode(2, x));
                else { ops.Add(StructureOps.Encode(3, x)); values.Remove(x); }
            }
            return ops.ToArray();
        }
    }

    /// <summary>木の教材の共通部分。</summary>
    public abstract class TreeBase : StructureBase
    {
        internal static readonly (string, string)[] NoChains = new (string, string)[0];
        internal static readonly (string, string)[] NoLists = new (string, string)[0];

        internal static void CheckBasic(string variantId)
        {
            if (variantId != "basic") throw new ArgumentException("変種 " + variantId + " は無い（basic）。");
        }
    }
}
