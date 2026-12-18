using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using static ILW.Algo.Core.AlgoArgs;

namespace ILW.Algo.Graphs
{
    /// <summary>
    /// 幅優先探索：出発点から、キューを使って近い順に頂点を訪れ、dist[v]（何本の辺で行けるか）を求める。隣は番号の小さい順に調べる。
    /// 返す値は訪れた頂点の数。隣接行列（matrix）と隣接リスト（list）を切り替える。
    /// </summary>
    public sealed class BreadthFirst : GraphBase, IGraphAlgorithm
    {
        public const string Id = "info.graph.bfs";
        public static readonly BreadthFirst Instance = new BreadthFirst();

        private BreadthFirst() : base(false, true, (new StructureOp(3, "bfs", "幅優先でたどる", "s"), new[] { "matrix", "list" }))
        {
            var keys = CommonKeys();
            foreach (var kv in new Dictionary<string, string[]>
                     {
                         ["reset_seen"] = new[] { "n" }, ["reset_dist"] = new[] { "n" }, ["reset"] = new string[0],
                         ["begin"] = new[] { "s" }, ["begin_dist"] = new[] { "s" }, ["enq_start"] = new[] { "s" },
                         ["loop_yes"] = new[] { "head", "tail" }, ["loop_no"] = new[] { "head", "tail" },
                         ["deq"] = new[] { "u" }, ["deq_next"] = new[] { "u" }, ["visit"] = new[] { "u", "c" },
                         ["edge_yes"] = new[] { "u", "v", "a", "s" }, ["edge_no"] = new[] { "u", "v", "a", "s" },
                         ["nb"] = new[] { "u", "k", "v" }, ["ledge_yes"] = new[] { "u", "v" }, ["ledge_no"] = new[] { "u", "v" },
                         ["found"] = new[] { "u", "v" }, ["found_dist"] = new[] { "v", "d" }, ["enq"] = new[] { "v" },
                     })
                keys[kv.Key] = kv.Value;
            TextKeys = keys;
        }

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; }
        public IReadOnlyList<string> PointerNames { get; } = new[] { "u", "v" };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("edge_yes", "edge_no"), ("ledge_yes", "ledge_no") };

        internal override int RunAlgorithm(GraphRecorder r, string variantId, int s)
        {
            var matrix = Rep(variantId) == "matrix";
            var n = r.Ptr["n"];
            r.Fill("seen", n, 0, 0, null, null, "reset_seen", T("n", S(n)));
            r.Fill("dist", n, -1, 0, null, null, "reset_dist", T("n", S(n)));
            r.Clear("order", "reset", null, "reset", T());
            int head = 0, tail = 0;
            r.Set("seen", s, 1, "start", V("s", s), "begin", T("s", S(s)));
            r.Set("dist", s, 0, null, null, "begin_dist", T("s", S(s)));
            r.Push("queue", s, null, null, "enq_start", T("s", S(s)));
            tail++;
            while (true)
            {
                var go = head < tail;
                r.Step("loop", V("head", head, "tail", tail), go ? "loop_yes" : "loop_no", T("head", S(head), "tail", S(tail)));
                if (!go) break;
                var u = r.ListOf("queue")[0];
                r.Point("u", u, "deq", V("head", head), "deq", T("u", S(u)));
                r.Shift("queue", null, null, "deq_next", T("u", S(u)));
                head++;
                r.Push("order", u, "visit", V("u", u), "visit", T("u", S(u), "c", S(r.ListOf("order").Count + 1)));
                if (matrix)
                {
                    for (var v = 0; v < n; v++)
                    {
                        int a = r.Get("adj", u * MaxV + v), seen = r.Get("seen", v);
                        var yes = a == 1 && seen == 0;
                        r.Compare(u, v, yes, "edge", V("u", u, "v", v), yes ? "edge_yes" : "edge_no", T("u", S(u), "v", S(v), "a", S(a), "s", S(seen)));
                        if (yes) Discover(r, u, v, ref tail);
                    }
                }
                else
                {
                    for (var k = 0; k < r.Get("deg", u); k++)
                    {
                        var v = r.Get("adj", u * MaxV + k);
                        r.Point("v", v, "nb", V("u", u, "k", k), "nb", T("u", S(u), "k", S(k), "v", S(v)));
                        var yes = r.Get("seen", v) == 0;
                        r.Compare(u, v, yes, "edge", V("u", u, "v", v), yes ? "ledge_yes" : "ledge_no", T("u", S(u), "v", S(v)));
                        if (yes) Discover(r, u, v, ref tail);
                    }
                }
            }
            return r.ListOf("order").Count;
        }

        private static void Discover(GraphRecorder r, int u, int v, ref int tail)
        {
            r.Set("seen", v, 1, "found", V("v", v), "found", T("u", S(u), "v", S(v)));
            var d = r.Get("dist", u) + 1;
            r.Set("dist", v, d, null, null, "found_dist", T("v", S(v), "d", S(d)));
            r.Push("queue", v, null, null, "enq", T("v", S(v)));
            tail++;
        }

        public string Dump(ArrayState s, string variantId) =>
            DumpGraph(s, variantId) + Arr(s, "seen", N(s)) + Arr(s, "dist", N(s)) + Arr(s, "order", s.List("order").Count);

        public string Show(ArrayState s, string variantId) =>
            GraphText(s, variantId) + "。seen = " + Seq(Enumerable.Range(0, N(s)).Select(i => Get(s, "seen", i))) +
            "、キュー " + Seq(s.List("queue")) + "、訪れた順 " + Seq(s.List("order"));

        public GraphView View(ArrayState s, string variantId)
        {
            var view = BaseView(s, variantId);
            var ran = s.List("dist").Count >= N(s);
            view.ValueName = "dist";
            for (var i = 0; i < N(s); i++)
            {
                var d = Get(s, "dist", i);
                view.Values.Add(!ran ? "" : d < 0 ? "−" : S(d));
                view.Marked.Add(Get(s, "seen", i) == 1);
            }
            view.MarkedLabel = "見つけた（seen = 1）";
            view.Lists.Add(("キュー（左が先頭）", s.List("queue").ToList()));
            view.Lists.Add(("訪れた順", s.List("order").ToList()));
            return view;
        }
    }

    /// <summary>
    /// 深さ優先探索：行けるところまで進み、行き止まりで戻る。再帰（rec）と、自分で作ったスタック（stack）を切り替える。
    /// スタックの書き方は、隣を番号の小さい順に積み、取り出すときに訪れたかを調べる（そのため、訪れる順は再帰と違うことがある）。
    /// 返す値は訪れた頂点の数。隣接行列（matrix）と隣接リスト（list）も切り替える。
    /// </summary>
    public sealed class DepthFirst : GraphBase, IGraphAlgorithm
    {
        public const string Id = "info.graph.dfs";
        public static readonly DepthFirst Instance = new DepthFirst();

        private DepthFirst() : base(false, true, (new StructureOp(3, "dfs", "深さ優先でたどる", "s"), new[] { "matrix.rec", "list.rec", "matrix.stack", "list.stack" }))
        {
            var keys = CommonKeys();
            foreach (var kv in new Dictionary<string, string[]>
                     {
                         ["reset_seen"] = new[] { "n" }, ["reset"] = new string[0],
                         ["first"] = new[] { "s" }, ["enter"] = new[] { "u" }, ["leave"] = new[] { "u" },
                         ["visit"] = new[] { "u" }, ["visit_order"] = new[] { "u", "c" },
                         ["edge_yes"] = new[] { "u", "v", "a", "s" }, ["edge_no"] = new[] { "u", "v", "a", "s" },
                         ["nb"] = new[] { "u", "k", "v" }, ["ledge_yes"] = new[] { "u", "v" }, ["ledge_no"] = new[] { "u", "v" },
                         ["call"] = new[] { "v" },
                         ["first_push"] = new[] { "s" }, ["loop_yes"] = new[] { "top" }, ["loop_no"] = new[] { "top" },
                         ["pop_top"] = new[] { "u" }, ["pop"] = new[] { "u" }, ["seen_yes"] = new[] { "u" }, ["seen_no"] = new[] { "u" },
                         ["push"] = new[] { "v" },
                     })
                keys[kv.Key] = kv.Value;
            TextKeys = keys;
        }

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; }
        public IReadOnlyList<string> PointerNames { get; } = new[] { "u", "v" };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("edge_yes", "edge_no"), ("ledge_yes", "ledge_no"), ("seen_yes", "seen_no") };

        private static bool Recursive(string variantId) => variantId.EndsWith(".rec", System.StringComparison.Ordinal);

        internal override int RunAlgorithm(GraphRecorder r, string variantId, int s)
        {
            var n = r.Ptr["n"];
            r.Fill("seen", n, 0, 0, null, null, "reset_seen", T("n", S(n)));
            r.Clear("order", "reset", null, "reset", T());
            if (Recursive(variantId))
            {
                r.Step("first", V("s", s), "first", T("s", S(s)));
                Visit(r, Rep(variantId) == "matrix", s);
                return r.ListOf("order").Count;
            }
            r.Push("stack", s, "first", V("s", s), "first_push", T("s", S(s)));
            while (true)
            {
                var top = r.ListOf("stack").Count;
                var go = top > 0;
                r.Step("loop", V("top", top), go ? "loop_yes" : "loop_no", T("top", S(top)));
                if (!go) break;
                var u = r.ListOf("stack")[top - 1];
                r.Pop("stack", null, null, "pop_top", T("u", S(u)));
                r.Point("u", u, "pop", V("top", top - 1), "pop", T("u", S(u)));
                var seen = r.Get("seen", u) == 1;
                r.Step("seen", V("u", u), seen ? "seen_yes" : "seen_no", T("u", S(u)));
                if (seen) continue;
                VisitHere(r, u);
                Neighbors(r, Rep(variantId) == "matrix", u, v =>
                    r.Push("stack", v, "push", V("v", v, "top", r.ListOf("stack").Count), "push", T("v", S(v))));
            }
            return r.ListOf("order").Count;
        }

        private static void VisitHere(GraphRecorder r, int u)
        {
            r.Set("seen", u, 1, "visit", V("u", u), "visit", T("u", S(u)));
            r.Push("order", u, null, null, "visit_order", T("u", S(u), "c", S(r.ListOf("order").Count + 1)));
        }

        /// <summary>再帰の visit(u)。</summary>
        private static void Visit(GraphRecorder r, bool matrix, int u)
        {
            r.Call("visit", u, null, null, "enter", T("u", S(u)));
            VisitHere(r, u);
            Neighbors(r, matrix, u, v =>
            {
                r.Step("call", V("v", v), "call", T("v", S(v)));
                Visit(r, matrix, v);
            });
            r.Leave(0, null, null, "leave", T("u", S(u)));
        }

        /// <summary>u の隣を番号の小さい順に調べ、まだ訪れていない頂点について found を呼ぶ（条件を調べるたびに記録する）。</summary>
        private static void Neighbors(GraphRecorder r, bool matrix, int u, System.Action<int> found)
        {
            var n = r.Ptr["n"];
            if (matrix)
            {
                for (var v = 0; v < n; v++)
                {
                    int a = r.Get("adj", u * MaxV + v), seen = r.Get("seen", v);
                    var yes = a == 1 && seen == 0;
                    r.Compare(u, v, yes, "edge", V("u", u, "v", v), yes ? "edge_yes" : "edge_no", T("u", S(u), "v", S(v), "a", S(a), "s", S(seen)));
                    if (yes) found(v);
                }
                return;
            }
            for (var k = 0; k < r.Get("deg", u); k++)
            {
                var v = r.Get("adj", u * MaxV + k);
                r.Point("v", v, "nb", V("u", u, "k", k), "nb", T("u", S(u), "k", S(k), "v", S(v)));
                var yes = r.Get("seen", v) == 0;
                r.Compare(u, v, yes, "edge", V("u", u, "v", v), yes ? "ledge_yes" : "ledge_no", T("u", S(u), "v", S(v)));
                if (yes) found(v);
            }
        }

        public string Dump(ArrayState s, string variantId) =>
            DumpGraph(s, variantId) + Arr(s, "seen", N(s)) + Arr(s, "order", s.List("order").Count);

        public string Show(ArrayState s, string variantId) =>
            GraphText(s, variantId) + "。seen = " + Seq(Enumerable.Range(0, N(s)).Select(i => Get(s, "seen", i))) + "、訪れた順 " + Seq(s.List("order")) +
            (Recursive(variantId)
                ? (s.Frames.Count > 0 ? "、呼び出し " + string.Join(" → ", s.Frames.Select(f => f.Function + "(" + f.Node + ")")) : "")
                : "、スタック " + Seq(s.List("stack")));

        public GraphView View(ArrayState s, string variantId)
        {
            var view = BaseView(s, variantId);
            if (Recursive(variantId)) view.Current = s.Frames.Count > 0 ? s.Frames[s.Frames.Count - 1].Node : -1;
            for (var i = 0; i < N(s); i++) view.Marked.Add(Get(s, "seen", i) == 1);
            view.MarkedLabel = "訪れた（seen = 1）";
            if (!Recursive(variantId)) view.Lists.Add(("スタック（右が上）", s.List("stack").ToList()));
            view.Lists.Add(("訪れた順", s.List("order").ToList()));
            return view;
        }
    }
}
