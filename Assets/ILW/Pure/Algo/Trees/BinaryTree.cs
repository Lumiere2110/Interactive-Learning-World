using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using static ILW.Algo.Core.AlgoArgs;

namespace ILW.Algo.Trees
{
    /// <summary>
    /// 二分木（構造体とポインタ）：どのノードも子が 2 つまで。形は自由に作る（set_root・add_left・add_right）。
    /// ノードの数（count）・高さ（height）・値で探す（find）を再帰で書き、呼び出しの積み重ねを記録する。
    /// 高さは根から一番深い葉までの枝の数（空の木は −1、ノード 1 つなら 0）。
    /// </summary>
    public sealed class BinaryTree : TreeBase, ITreeAlgorithm
    {
        public const string Id = "info.tree.binary";
        public const int Pool = 15;
        public static readonly BinaryTree Instance = new BinaryTree();

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "basic" };
        public int Capacity => Pool;
        public bool UsesLinks(string variantId) => true;
        public string ArrayName(string variantId) => "node";
        public IReadOnlyList<(string label, string pointer)> Chains(string variantId) => NoChains;
        public string RootPointer(string variantId) => "root";
        public string SizePointer(string variantId) => null;
        public IReadOnlyList<(string list, string label)> ShownLists(string variantId) => NoLists;
        public IReadOnlyList<string> PointerNames { get; } = new[] { "root", "t" };
        public IReadOnlyList<StructureOp> Operations { get; } = new[]
        {
            new StructureOp(1, "set_root", "根を作る", "x"), new StructureOp(2, "add_left", "左の子を足す", "p", "x"),
            new StructureOp(3, "add_right", "右の子を足す", "p", "x"), new StructureOp(4, "count", "数える"), new StructureOp(5, "height", "高さ"),
        };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("feq_yes", "feq_no"), ("hmax_yes", "hmax_no") };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["start"] = new string[0], ["op"] = new[] { "k", "op" }, ["ret"] = new[] { "op", "r" },
            ["alloc"] = new[] { "x" },
            ["fcall"] = new[] { "to", "x" }, ["fnull_yes"] = new string[0], ["fnull_no"] = new[] { "v" },
            ["feq_yes"] = new[] { "v", "x" }, ["feq_no"] = new[] { "v", "x" },
            ["fret_null"] = new string[0], ["fret_found"] = new[] { "v" },
            ["fgot_yes"] = new[] { "to" }, ["fgot_no"] = new string[0], ["fret_pass"] = new[] { "to" }, ["fret_right"] = new[] { "to" },
            ["hasroot_yes"] = new string[0], ["hasroot_no"] = new string[0], ["setroot"] = new[] { "x" },
            ["t_found"] = new[] { "to" },
            ["check_none"] = new[] { "p" }, ["check_busy"] = new[] { "p", "side" }, ["check_ok"] = new[] { "p", "side" },
            ["link_left"] = new[] { "pv", "x" }, ["link_right"] = new[] { "pv", "x" },
            ["ccall"] = new[] { "to" }, ["cnull_yes"] = new string[0], ["cnull_no"] = new[] { "v" }, ["cret0"] = new string[0],
            ["cret"] = new[] { "v", "l", "r", "s" },
            ["hcall"] = new[] { "to" }, ["hnull_yes"] = new string[0], ["hnull_no"] = new[] { "v" }, ["hret0"] = new string[0],
            ["hmax_yes"] = new[] { "l", "r", "v" }, ["hmax_no"] = new[] { "l", "r", "v" }, ["hret"] = new[] { "v", "h" },
        };

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            CheckBasic(variantId);
            var r = new TreeRecorder(Pool, true);
            var root = -1;
            r.Ptr["root"] = -1;
            for (var k = 0; k < input.Count; k++)
            {
                var (code, a, b) = StructureOps.Decode(input[k]);
                var opText = StructureOps.Format(this, input[k]);
                r.Op(k, opText);
                switch (code)
                {
                    case 1:
                    {
                        var has = root >= 0;
                        r.Step("hasroot", null, has ? "hasroot_yes" : "hasroot_no", T());
                        if (has) { r.Return(0, opText); break; }
                        root = NewNode(r, a);
                        r.Point("root", root, null, null, "setroot", T("x", S(a)));
                        r.Return(1, opText);
                        break;
                    }
                    case 2:
                    case 3:
                    {
                        var left = code == 2;
                        var t = Find(r, root, a);
                        r.Point("t", t, null, null, "t_found", T("to", r.NodeText(t)));
                        var side = left ? "左" : "右";
                        var line = left ? "lcheck" : "rcheck";
                        if (t < 0) { r.Step(line, null, "check_none", T("p", S(a))); r.Return(0, opText); break; }
                        var busy = (left ? r.Left[t] : r.Right[t]) >= 0;
                        r.Step(line, null, busy ? "check_busy" : "check_ok", T("p", S(a), "side", side));
                        if (busy) { r.Return(0, opText); break; }
                        var q = NewNode(r, b);
                        r.Link(t, left, q, null, null, left ? "link_left" : "link_right", T("pv", S(r.Values[t]), "x", S(b)));
                        r.Return(1, opText);
                        break;
                    }
                    case 4: r.Return(Count(r, root), opText); break;
                    case 5: r.Return(Height(r, root), opText); break;
                    default: throw new ArgumentException("操作の種類 " + code + " は無い。");
                }
            }
            return r.Build(ArrayState.EmptyTree(Pool, new Dictionary<string, int> { ["root"] = -1, ["t"] = -1 }));
        }

        private static int NewNode(TreeRecorder r, int x)
        {
            var q = r.FreeSlot();
            r.Write(q, x, "alloc", V("x", x), "alloc", T("x", S(x)));
            return q;
        }

        /// <summary>find（自分 → 左 → 右の順に探す再帰）。返すのは見つかったノード（無ければ −1）。</summary>
        private static int Find(TreeRecorder r, int t, int x)
        {
            r.Call("find", t, "fin", null, "fcall", T("to", r.NodeText(t), "x", S(x)));
            if (t < 0)
            {
                r.Step("fnull", null, "fnull_yes", T());
                r.Leave(-1, null, null, "fret_null", T());
                return -1;
            }
            var v = r.Values[t];
            r.Step("fnull", null, "fnull_no", T("v", S(v)));
            r.Compare(t, x, "fcmp", V("t->value", v), v == x ? "feq_yes" : "feq_no", T("v", S(v), "x", S(x)));
            if (v == x)
            {
                r.Leave(t, null, null, "fret_found", T("v", S(v)));
                return t;
            }
            var res = Find(r, r.Left[t], x);
            r.Step("fgot", null, res >= 0 ? "fgot_yes" : "fgot_no", res >= 0 ? T("to", r.NodeText(res)) : T());
            if (res >= 0)
            {
                r.Leave(res, null, null, "fret_pass", T("to", r.NodeText(res)));
                return res;
            }
            var res2 = Find(r, r.Right[t], x);
            r.Leave(res2, null, null, "fret_right", T("to", r.NodeText(res2)));
            return res2;
        }

        private static int Count(TreeRecorder r, int t)
        {
            r.Call("count", t, "cin", null, "ccall", T("to", r.NodeText(t)));
            if (t < 0)
            {
                r.Step("cnull", null, "cnull_yes", T());
                r.Leave(0, null, null, "cret0", T());
                return 0;
            }
            var v = r.Values[t];
            r.Step("cnull", null, "cnull_no", T("v", S(v)));
            var l = Count(r, r.Left[t]);
            var rr = Count(r, r.Right[t]);
            var s = 1 + l + rr;
            r.Leave(s, "csum", V("l", l, "r", rr), "cret", T("v", S(v), "l", S(l), "r", S(rr), "s", S(s)));
            return s;
        }

        private static int Height(TreeRecorder r, int t)
        {
            r.Call("height", t, "hin", null, "hcall", T("to", r.NodeText(t)));
            if (t < 0)
            {
                r.Step("hnull", null, "hnull_yes", T());
                r.Leave(-1, null, null, "hret0", T());
                return -1;
            }
            var v = r.Values[t];
            r.Step("hnull", null, "hnull_no", T("v", S(v)));
            var l = Height(r, r.Left[t]);
            var rr = Height(r, r.Right[t]);
            r.Step("hmax", V("l", l, "r", rr), l > rr ? "hmax_yes" : "hmax_no", T("l", S(l), "r", S(rr), "v", S(v)));
            var h = Math.Max(l, rr) + 1;
            r.Leave(h, null, null, "hret", T("v", S(v), "h", S(h)));
            return h;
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
            // 簡単な模型で形を追い、値は重ならないように選ぶ（find で探す相手が 1 つに決まる）
            var ops = new List<int>();
            var kids = new Dictionary<int, (bool l, bool r)>();
            int Fresh() { int x; do x = rng.NextInt(1, 40); while (kids.ContainsKey(x)); return x; }
            for (var k = 0; k < count; k++)
            {
                var c = rng.NextInt(1, 10);
                if (kids.Count == 0 && c <= 7) c = 0; // 空ならたいてい根を作る
                if (kids.Count >= Pool && c <= 7) c = 9;
                if (c == 0 || c == 1)
                {
                    var x = Fresh();
                    ops.Add(StructureOps.Encode(1, x));
                    if (kids.Count == 0) kids[x] = (false, false);
                }
                else if (c <= 7)
                {
                    var left = c <= 4;
                    var p = rng.NextInt(0, 5) == 0 ? rng.NextInt(1, 40) : kids.Keys.ElementAt(rng.NextInt(0, kids.Count - 1));
                    var x = Fresh();
                    ops.Add(StructureOps.Encode(left ? 2 : 3, p, x));
                    if (kids.TryGetValue(p, out var kp) && !(left ? kp.l : kp.r))
                    {
                        kids[p] = left ? (true, kp.r) : (kp.l, true);
                        kids[x] = (false, false);
                    }
                }
                else ops.Add(StructureOps.Encode(c == 8 ? 4 : 5));
            }
            return ops.ToArray();
        }
    }
}
