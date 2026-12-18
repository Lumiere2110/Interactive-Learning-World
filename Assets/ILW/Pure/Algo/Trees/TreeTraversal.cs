using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using static ILW.Algo.Core.AlgoArgs;

namespace ILW.Algo.Trees
{
    /// <summary>
    /// 木の探索（たどり方）：行きがけ順（pre）・通りがけ順（in）・帰りがけ順（post）は再帰、幅優先（level）はキューで、
    /// すべてのノードを 1 回ずつ訪れ、訪れた順に値を order に書く。木は add（小さい値は左、そうでなければ右へ下りて空いた所につなぐ）で作る。
    /// </summary>
    public sealed class TreeTraversal : TreeBase, ITreeAlgorithm
    {
        public const string Id = "info.tree.traverse";
        public const int Pool = 15;
        public static readonly TreeTraversal Instance = new TreeTraversal();
        private static readonly Dictionary<string, string> Functions = new Dictionary<string, string> { ["pre"] = "preorder", ["in"] = "inorder", ["post"] = "postorder" };

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "pre", "in", "post", "level" };
        public int Capacity => Pool;
        public bool UsesLinks(string variantId) => true;
        public string ArrayName(string variantId) => "node";
        public IReadOnlyList<(string label, string pointer)> Chains(string variantId) => NoChains;
        public string RootPointer(string variantId) => "root";
        public string SizePointer(string variantId) => null;
        public IReadOnlyList<(string list, string label)> ShownLists(string variantId) =>
            variantId == "level" ? new[] { ("queue", "キュー（先頭から）"), ("order", "訪れた順") } : new[] { ("order", "訪れた順") };
        public IReadOnlyList<string> PointerNames { get; } = new[] { "root", "p", "t" };
        public IReadOnlyList<StructureOp> Operations { get; } = new[] { new StructureOp(1, "add", "足す", "x"), new StructureOp(2, "walk", "たどる") };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("aless_yes", "aless_no") };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["start"] = new string[0], ["op"] = new[] { "k", "op" }, ["ret"] = new[] { "op", "r" },
            ["alloc"] = new[] { "x" }, ["isempty_yes"] = new string[0], ["isempty_no"] = new string[0], ["p_start"] = new[] { "to" },
            ["aless_yes"] = new[] { "v", "x" }, ["aless_no"] = new[] { "v", "x" },
            ["lfree_yes"] = new[] { "pv", "x" }, ["lfree_no"] = new[] { "pv" }, ["rfree_yes"] = new[] { "pv", "x" }, ["rfree_no"] = new[] { "pv" },
            ["go_left"] = new[] { "to" }, ["go_right"] = new[] { "to" },
            ["reset"] = new string[0], ["tcall"] = new[] { "f", "to" }, ["tnull_yes"] = new string[0], ["tnull_no"] = new[] { "v" },
            ["tret0"] = new[] { "f" }, ["tret"] = new[] { "f", "v" }, ["visit"] = new[] { "v", "k" },
            ["lempty_yes"] = new string[0], ["lempty_no"] = new string[0], ["qinit"] = new string[0], ["enq_root"] = new[] { "to" },
            ["loop_yes"] = new[] { "c" }, ["loop_no"] = new string[0], ["deq"] = new[] { "to" }, ["t_set"] = new[] { "to" },
            ["hasl_yes"] = new[] { "v", "to" }, ["hasl_no"] = new[] { "v" }, ["hasr_yes"] = new[] { "v", "to" }, ["hasr_no"] = new[] { "v" },
        };

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            if (!VariantIds.Contains(variantId)) throw new ArgumentException("変種 " + variantId + " は無い（pre・in・post・level）。");
            var r = new TreeRecorder(Pool, true);
            var root = -1;
            r.Ptr["root"] = -1;
            for (var k = 0; k < input.Count; k++)
            {
                var (code, x, _) = StructureOps.Decode(input[k]);
                var opText = StructureOps.Format(this, input[k]);
                r.Op(k, opText);
                if (code == 1) r.Return(Add(r, ref root, x), opText);
                else if (code == 2) r.Return(variantId == "level" ? Level(r, root) : Walk(r, root, variantId), opText);
                else throw new ArgumentException("操作の種類 " + code + " は無い。");
            }
            return r.Build(ArrayState.EmptyTree(Pool, new Dictionary<string, int> { ["root"] = -1 }));
        }

        private static int Add(TreeRecorder r, ref int root, int x)
        {
            var q = r.FreeSlot();
            r.Write(q, x, "alloc", V("x", x), "alloc", T("x", S(x)));
            if (root < 0)
            {
                root = q;
                r.Point("root", q, "isempty", null, "isempty_yes", T());
                return 1;
            }
            r.Step("isempty", null, "isempty_no", T());
            var p = root;
            r.Point("p", p, null, null, "p_start", T("to", r.NodeText(p)));
            while (true)
            {
                var v = r.Values[p];
                var less = x < v;
                r.Compare(p, x, "aless", V("p->value", v), less ? "aless_yes" : "aless_no", T("v", S(v), "x", S(x)));
                var next = less ? r.Left[p] : r.Right[p];
                var line = less ? "lfree" : "rfree";
                if (next < 0)
                {
                    r.Link(p, less, q, line, null, line + "_yes", T("pv", S(v), "x", S(x)));
                    return 1;
                }
                r.Step(line, null, line + "_no", T("pv", S(v)));
                p = next;
                r.Point("p", p, null, null, less ? "go_left" : "go_right", T("to", r.NodeText(p)));
            }
        }

        private static int Walk(TreeRecorder r, int root, string variant)
        {
            r.Clear("order", "reset", null, "reset", T());
            Visit(r, root, variant, Functions[variant]);
            return r.ListOf("order").Count;
        }

        private static void Visit(TreeRecorder r, int t, string variant, string f)
        {
            r.Call(f, t, "tin", null, "tcall", T("f", f, "to", r.NodeText(t)));
            if (t < 0)
            {
                r.Step("tnull", null, "tnull_yes", T());
                r.Leave(0, null, null, "tret0", T("f", f));
                return;
            }
            r.Step("tnull", null, "tnull_no", T("v", S(r.Values[t])));
            if (variant == "pre") Mark(r, t);
            Visit(r, r.Left[t], variant, f);
            if (variant == "in") Mark(r, t);
            Visit(r, r.Right[t], variant, f);
            if (variant == "post") Mark(r, t);
            r.Leave(0, null, null, "tret", T("f", f, "v", S(r.Values[t])));
        }

        /// <summary>訪れる：order[n] = t->value; n++。</summary>
        private static void Mark(TreeRecorder r, int t)
        {
            var k = r.ListOf("order").Count + 1;
            r.Push("order", t, "visit", V("t->value", r.Values[t]), "visit", T("v", S(r.Values[t]), "k", S(k)));
        }

        private static int Level(TreeRecorder r, int root)
        {
            r.Clear("order", "reset", null, "reset", T());
            if (root < 0)
            {
                r.Step("lempty", null, "lempty_yes", T());
                return 0;
            }
            r.Step("lempty", null, "lempty_no", T());
            r.Clear("queue", null, null, "qinit", T());
            int head = 0, tail = 0;
            r.Push("queue", root, "enq", V("tail", tail), "enq_root", T("to", r.NodeText(root)));
            tail++;
            while (true)
            {
                var go = head < tail;
                r.Step("loop", V("head", head, "tail", tail), go ? "loop_yes" : "loop_no", go ? T("c", S(tail - head)) : T());
                if (!go) break;
                var t = r.ListOf("queue")[0];
                r.Shift("queue", "deq", V("head", head), "deq", T("to", r.NodeText(t)));
                head++;
                r.Point("t", t, null, null, "t_set", T("to", r.NodeText(t)));
                Mark(r, t);
                var v = S(r.Values[t]);
                foreach (var (left, line) in new[] { (true, "hasl"), (false, "hasr") })
                {
                    var c = left ? r.Left[t] : r.Right[t];
                    if (c >= 0)
                    {
                        r.Push("queue", c, line, V("tail", tail), line + "_yes", T("v", v, "to", r.NodeText(c)));
                        tail++;
                    }
                    else r.Step(line, V("tail", tail), line + "_no", T("v", v));
                }
            }
            return r.ListOf("order").Count;
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var t = Run(input, variantId);
            return (t.Totals.Comparisons, t.Totals.Swaps, Order(t.Final).ToArray());
        }

        /// <summary>最後にたどったときに訪れた値の順。</summary>
        public static IEnumerable<int> Order(ArrayState s) => s.List("order").Select(n => s[n]);

        public string Dump(ArrayState s, string v) => TreeShape.Dump(s, s.Pointers["root"]) + " /" + string.Concat(Order(s).Select(x => " " + S(x)));
        public string Show(ArrayState s, string v)
        {
            var order = s.List("order");
            return TreeShape.Show(s, s.Pointers["root"]) + (order.Count > 0 ? "　訪れた順：" + string.Join(", ", Order(s).Select(S)) : "");
        }

        public int[] RandomOps(SplitMix64 rng, int count, string variantId)
        {
            var ops = new List<int>();
            var values = new HashSet<int>();
            for (var k = 0; k < count; k++)
            {
                if (rng.NextInt(1, 10) <= 7 && values.Count < Pool)
                {
                    int x;
                    do x = rng.NextInt(1, 30); while (values.Contains(x));
                    values.Add(x);
                    ops.Add(StructureOps.Encode(1, x));
                }
                else ops.Add(StructureOps.Encode(2));
            }
            return ops.ToArray();
        }
    }
}
