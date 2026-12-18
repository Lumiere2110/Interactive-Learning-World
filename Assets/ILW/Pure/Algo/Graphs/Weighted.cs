using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using static ILW.Algo.Core.AlgoArgs;

namespace ILW.Algo.Graphs
{
    /// <summary>
    /// 「未確定の中で一番小さい値の頂点を選んで確定し、その頂点から出る辺で値を更新する」を n 回繰り返す形（配列で最小を探す O(V²) の書き方）。
    /// ダイクストラ法（値は距離 d）とプリム法（値は木につなぐ辺の重み key）で共通。同じ値なら番号の小さい頂点を先に選ぶ（条件が &lt; のため）。
    /// </summary>
    public abstract class SelectMinBase : GraphBase
    {
        private readonly string value, from, flag;

        protected SelectMinBase(string value, string from, string flag, bool allowsDirected, params (StructureOp op, string[] variants)[] runs)
            : base(true, allowsDirected, runs)
        {
            this.value = value;
            this.from = from;
            this.flag = flag;
        }

        protected Dictionary<string, IReadOnlyCollection<string>> SelectKeys()
        {
            var keys = CommonKeys();
            foreach (var kv in new Dictionary<string, string[]>
                     {
                         ["reset_value"] = new[] { "n" }, ["reset_from"] = new[] { "n" }, ["reset_flag"] = new[] { "n" },
                         ["begin"] = new[] { "s" }, ["pick"] = new[] { "j" },
                         ["less_first"] = new[] { "i", "di" }, ["less_flag"] = new[] { "i" },
                         ["less_yes"] = new[] { "i", "di", "u", "du" }, ["less_no"] = new[] { "i", "di", "u", "du" },
                         ["newmin"] = new[] { "u", "du" },
                         ["far_yes"] = new[] { "u", "du" }, ["far_no"] = new[] { "u", "du" },
                         ["settle"] = new[] { "u", "du" },
                         ["nb"] = new[] { "u", "k", "v" },
                         ["relax_noedge"] = new[] { "u", "v" }, ["relax_flag"] = new[] { "u", "v" },
                         ["relax_yes"] = new[] { "u", "v", "du", "w", "nd", "dv" }, ["relax_no"] = new[] { "u", "v", "du", "w", "nd", "dv" },
                         ["upd"] = new[] { "v", "nd" }, ["upd_from"] = new[] { "v", "u" },
                     })
                keys[kv.Key] = kv.Value;
            return keys;
        }

        /// <summary>辺 u → v（重み w）で v の値の候補を作る（ダイクストラ法は d[u] + w、プリム法は w）。</summary>
        protected abstract int Candidate(int du, int w);

        /// <summary>選んで確定したときの数え方（ダイクストラ法は cnt、プリム法は合計）と、その行の説明の文の鍵・値。</summary>
        internal abstract (string key, IReadOnlyDictionary<string, string> args) OnSettle(GraphRecorder r, int u, int du);

        /// <summary>最小が INF だったとき（どこにも行けない）に返す値。null ならループを抜けて最後まで続ける（ダイクストラ法）。</summary>
        internal abstract int? OnFar(GraphRecorder r);

        internal abstract int Result(GraphRecorder r);

        internal override int RunAlgorithm(GraphRecorder r, string variantId, int s)
        {
            var matrix = Rep(variantId) == "matrix";
            var n = r.Ptr["n"];
            r.Fill(value, n, Inf, 0, null, null, "reset_value", T("n", S(n)));
            r.Fill(from, n, -1, 0, null, null, "reset_from", T("n", S(n)));
            r.Fill(flag, n, 0, 0, null, null, "reset_flag", T("n", S(n)));
            r.Set(value, s, 0, "start", V("s", s), "begin", T("s", S(s)));
            Begin(r);
            for (var j = 0; j < n; j++)
            {
                var u = -1;
                r.Point("u", -1, "pick", V("j", j), "pick", T("j", S(j)));
                for (var i = 0; i < n; i++)
                {
                    var di = r.Get(value, i);
                    var vars = V("i", i, "u", u);
                    if (r.Get(flag, i) == 1) { r.Compare(i, u, false, "less", vars, "less_flag", T("i", S(i))); continue; }
                    if (u == -1) r.Compare(i, u, true, "less", vars, "less_first", T("i", S(i), "di", DistText(di)));
                    else
                    {
                        var du0 = r.Get(value, u);
                        var yes = di < du0;
                        r.Compare(i, u, yes, "less", vars, yes ? "less_yes" : "less_no", T("i", S(i), "di", DistText(di), "u", S(u), "du", DistText(du0)));
                        if (!yes) continue;
                    }
                    u = i;
                    r.Point("u", u, null, null, "newmin", T("u", S(u), "du", DistText(di)));
                }
                var du = r.Get(value, u);
                var far = du == Inf;
                r.Step("far", V("u", u), far ? "far_yes" : "far_no", T("u", S(u), "du", DistText(du)));
                if (far)
                {
                    var ret = OnFar(r);
                    if (ret.HasValue) return ret.Value;
                    break;
                }
                var (settleKey, settleArgs) = OnSettle(r, u, du);
                r.Set(flag, u, 1, "settle", V("u", u), settleKey, settleArgs);
                if (matrix)
                {
                    for (var v = 0; v < n; v++) Relax(r, u, v, r.Get("w", u * MaxV + v));
                }
                else
                {
                    for (var k = 0; k < r.Get("deg", u); k++)
                    {
                        var v = r.Get("adj", u * MaxV + k);
                        r.Point("v", v, "nb", V("u", u, "k", k), "nb", T("u", S(u), "k", S(k), "v", S(v)));
                        Relax(r, u, v, r.Get("wt", u * MaxV + k));
                    }
                }
            }
            return Result(r);
        }

        /// <summary>出発点の値を書いた後の処理（ダイクストラ法は cnt = 0、プリム法は total = 0。どちらも配列を変えない）。</summary>
        internal abstract void Begin(GraphRecorder r);

        private void Relax(GraphRecorder r, int u, int v, int w)
        {
            var vars = V("u", u, "v", v);
            if (w == 0) { r.Compare(u, v, false, "relax", vars, "relax_noedge", T("u", S(u), "v", S(v))); return; }
            if (r.Get(flag, v) == 1) { r.Compare(u, v, false, "relax", vars, "relax_flag", T("u", S(u), "v", S(v))); return; }
            int du = r.Get(value, u), dv = r.Get(value, v), nd = Candidate(du, w);
            var yes = nd < dv;
            r.Compare(u, v, yes, "relax", vars, yes ? "relax_yes" : "relax_no",
                T("u", S(u), "v", S(v), "du", DistText(du), "w", S(w), "nd", S(nd), "dv", DistText(dv)));
            if (!yes) return;
            r.Set(value, v, nd, "upd", V("v", v), "upd", T("v", S(v), "nd", S(nd)));
            r.Set(from, v, u, null, null, "upd_from", T("v", S(v), "u", S(u)));
        }

        public string Dump(ArrayState s, string variantId) =>
            DumpGraph(s, variantId) + Arr(s, value, N(s)) + Arr(s, from, N(s)) + Arr(s, flag, N(s));

        public string Show(ArrayState s, string variantId) =>
            GraphText(s, variantId) + "。" + value + " = [" + string.Join(", ", Enumerable.Range(0, N(s)).Select(i => s.List(value).Count >= N(s) ? DistText(Get(s, value, i)) : "?")) + "]、" +
            FlagWord + " " + List(Enumerable.Range(0, N(s)).Where(i => Get(s, flag, i) == 1).Select(S));

        /// <summary>並び（空なら「なし」）。問題文に「{」を出さないため、かっこは使わない。</summary>
        protected static string List(IEnumerable<string> items)
        {
            var l = items.ToList();
            return l.Count == 0 ? "なし" : string.Join("、", l);
        }

        /// <summary>印の付いた頂点の呼び方（確定した・木に入った）。</summary>
        protected abstract string FlagWord { get; }

        public GraphView View(ArrayState s, string variantId)
        {
            var view = BaseView(s, variantId);
            var ran = s.List(value).Count >= N(s);
            view.ValueName = value;
            for (var i = 0; i < N(s); i++)
            {
                view.Values.Add(ran ? DistText(Get(s, value, i)) : "");
                view.Marked.Add(Get(s, flag, i) == 1);
                // 直前の頂点は、from の配列を -1 で埋めた後だけ読む（埋める前の 0 を辺と見ない）
                var p = s.List(from).Count >= N(s) ? Get(s, from, i) : -1;
                if (p >= 0 && TreeEdge(s, i)) view.TreeEdges.Add((p, i));
            }
            view.MarkedLabel = FlagWord + "（" + flag + " = 1）";
            return view;
        }

        /// <summary>v への from の辺を太く出すか（ダイクストラ法は今の最短経路の直前すべて、プリム法は木に入った頂点だけ）。</summary>
        protected abstract bool TreeEdge(ArrayState s, int v);

        protected int ValueOf(ArrayState s, int v) => Get(s, value, v);
        protected bool Flag(ArrayState s, int v) => Get(s, flag, v) == 1;
    }

    /// <summary>ダイクストラ法：重みが 0 以上のグラフで、出発点から各頂点への最短距離 d と直前の頂点 prev を求める。返す値は確定した頂点の数。</summary>
    public sealed class Dijkstra : SelectMinBase, IGraphAlgorithm
    {
        public const string Id = "info.graph.dijkstra";
        public static readonly Dijkstra Instance = new Dijkstra();

        private Dijkstra() : base("d", "prev", "done", true, (new StructureOp(3, "dijkstra", "最短距離を求める", "s"), new[] { "matrix", "list" }))
        {
            TextKeys = SelectKeys();
        }

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; }
        public IReadOnlyList<string> PointerNames { get; } = new[] { "u", "v" };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("relax_yes", "relax_no"), ("less_yes", "less_no") };
        protected override string FlagWord => "確定した頂点";

        protected override int Candidate(int du, int w) => du + w;
        internal override void Begin(GraphRecorder r) => r.Ptr["cnt"] = 0;
        internal override (string key, IReadOnlyDictionary<string, string> args) OnSettle(GraphRecorder r, int u, int du)
        {
            r.Ptr["cnt"]++;
            return ("settle", T("u", S(u), "du", DistText(du)));
        }
        internal override int? OnFar(GraphRecorder r) => null;
        internal override int Result(GraphRecorder r) => r.Ptr["cnt"];
        protected override bool TreeEdge(ArrayState s, int v) => true;

        /// <summary>最短距離（INF は届かない）。</summary>
        public static IReadOnlyList<int> Distances(ArrayState s) => Enumerable.Range(0, N(s)).Select(i => Get(s, "d", i)).ToList();
        public static IReadOnlyList<int> Previous(ArrayState s) => Enumerable.Range(0, N(s)).Select(i => Get(s, "prev", i)).ToList();
    }

    /// <summary>
    /// 最小全域木：プリム法（木に入った頂点から出る一番軽い辺を足す。隣接行列・隣接リスト）とクラスカル法（辺を軽い順に調べ、輪ができない辺を足す。辺の一覧）。
    /// 無向グラフだけ。返す値は木の辺の重みの合計（全部の頂点がつながっていなければ −1）。
    /// </summary>
    public sealed class SpanningTree : SelectMinBase, IGraphAlgorithm
    {
        public const string Id = "info.graph.mst";
        public static readonly SpanningTree Instance = new SpanningTree();

        private SpanningTree() : base("key", "parent", "intree", false,
            (new StructureOp(3, "prim", "プリム法で木を作る", "s"), new[] { "matrix.prim", "list.prim" }),
            (new StructureOp(4, "kruskal", "クラスカル法で木を作る"), new[] { "edges.kruskal" }))
        {
            var keys = SelectKeys();
            keys["add"] = new[] { "u", "du", "total" };
            foreach (var kv in new Dictionary<string, string[]>
                     {
                         ["sorti"] = new[] { "i" }, ["scmp_yes"] = new[] { "j", "a", "b" }, ["scmp_no"] = new[] { "j", "a", "b" }, ["scmp_end"] = new[] { "j" },
                         ["sswap"] = new[] { "j" }, ["uf_reset"] = new[] { "n" }, ["ufinit"] = new string[0],
                         ["try"] = new[] { "i", "u", "v", "w" }, ["up_yes"] = new[] { "x", "p" }, ["up_no"] = new[] { "x" },
                         ["root_u"] = new[] { "u", "r" }, ["root_v"] = new[] { "v", "r" },
                         ["diff_yes"] = new[] { "ru", "rv" }, ["diff_no"] = new[] { "ru", "u", "v" },
                         ["join"] = new[] { "ru", "rv" }, ["pick_edge"] = new[] { "u", "v", "w", "total" },
                         ["conn_yes"] = new[] { "used", "need" }, ["conn_no"] = new[] { "used", "need" },
                     })
                keys[kv.Key] = kv.Value;
            keys.Remove("settle");
            TextKeys = keys;
        }

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; }
        public IReadOnlyList<string> PointerNames { get; } = new[] { "u", "v", "ru", "rv" };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("relax_yes", "relax_no"), ("less_yes", "less_no"), ("diff_yes", "diff_no") };
        protected override string FlagWord => "木に入った頂点";

        protected override int Candidate(int du, int w) => w;
        internal override void Begin(GraphRecorder r) => r.Ptr["total"] = 0;
        internal override int? OnFar(GraphRecorder r) => -1;
        internal override int Result(GraphRecorder r) => r.Ptr["total"];
        protected override bool TreeEdge(ArrayState s, int v) => Flag(s, v);

        internal override (string key, IReadOnlyDictionary<string, string> args) OnSettle(GraphRecorder r, int u, int du)
        {
            r.Ptr["total"] += du;
            return ("add", T("u", S(u), "du", S(du), "total", S(r.Ptr["total"])));
        }

        internal override int RunAlgorithm(GraphRecorder r, string variantId, int s) =>
            Rep(variantId) == "edges" ? Kruskal(r) : base.RunAlgorithm(r, variantId, s);

        private static int Kruskal(GraphRecorder r)
        {
            int n = r.Ptr["n"], m = r.Ptr["m"];
            int W(int i) => r.Get("e", 3 * i + 2);
            for (var i = 1; i < m; i++)
            {
                var j = i;
                r.Step("sorti", V("i", i), "sorti", T("i", S(i)));
                while (true)
                {
                    var vars = V("j", j);
                    if (j == 0) { r.Compare(-1, -1, false, "scmp", vars, "scmp_end", T("j", S(j))); break; }
                    var yes = W(j - 1) > W(j);
                    r.Compare(j - 1, j, yes, "scmp", vars, yes ? "scmp_yes" : "scmp_no", T("j", S(j), "a", S(W(j - 1)), "b", S(W(j))));
                    if (!yes) break;
                    r.SwapItems("e", j, j - 1, 3, "sswap", V("j", j), "sswap", T("j", S(j)));
                    j--;
                }
            }
            r.Fill("parent", n, 0, 1, null, null, "uf_reset", T("n", S(n)));
            r.Clear("tree", "ufinit", null, "ufinit", T());
            int total = 0, used = 0;
            for (var i = 0; i < m; i++)
            {
                int u = r.Get("e", 3 * i), v = r.Get("e", 3 * i + 1), w = W(i);
                r.Step("try", V("i", i), "try", T("i", S(i), "u", S(u), "v", S(v), "w", S(w)));
                var ru = Find(r, u);
                r.Point("ru", ru, null, null, "root_u", T("u", S(u), "r", S(ru)));
                var rv = Find(r, v);
                r.Point("rv", rv, null, null, "root_v", T("v", S(v), "r", S(rv)));
                var diff = ru != rv;
                r.Compare(ru, rv, diff, "diff", V("ru", ru, "rv", rv), diff ? "diff_yes" : "diff_no", diff ? T("ru", S(ru), "rv", S(rv)) : T("ru", S(ru), "u", S(u), "v", S(v)));
                if (!diff) continue;
                r.Set("parent", ru, rv, "join", V("ru", ru, "rv", rv), "join", T("ru", S(ru), "rv", S(rv)));
                total += w;
                used++;
                r.Push("tree", i, null, null, "pick_edge", T("u", S(u), "v", S(v), "w", S(w), "total", S(total)));
            }
            var bad = used != n - 1;
            r.Step("conn", V("used", used), bad ? "conn_yes" : "conn_no", T("used", S(used), "need", S(n - 1)));
            return bad ? -1 : total;
        }

        /// <summary>find(x)：parent をたどって代表まで行く（条件を調べるたびに記録する）。</summary>
        private static int Find(GraphRecorder r, int x)
        {
            while (true)
            {
                var p = r.Get("parent", x);
                var up = p != x;
                r.Step("up", V("x", x), up ? "up_yes" : "up_no", up ? T("x", S(x), "p", S(p)) : T("x", S(x)));
                if (!up) return x;
                x = p;
            }
        }

        public new string Dump(ArrayState s, string variantId) =>
            Rep(variantId) == "edges" ? DumpGraph(s, variantId) + Arr(s, "parent", N(s)) : base.Dump(s, variantId);

        public new string Show(ArrayState s, string variantId)
        {
            if (Rep(variantId) != "edges") return base.Show(s, variantId);
            var tree = s.List("tree").Select(i => (Get(s, "e", 3 * i), Get(s, "e", 3 * i + 1)));
            return GraphText(s, variantId) + "。parent = " + Seq(Enumerable.Range(0, N(s)).Select(i => Get(s, "parent", i))) +
                   "、選んだ辺 " + List(tree.Select(e => e.Item1 + "–" + e.Item2));
        }

        public new GraphView View(ArrayState s, string variantId)
        {
            if (Rep(variantId) != "edges") return base.View(s, variantId);
            var view = BaseView(s, variantId);
            var ran = s.List("parent").Count >= N(s);
            view.ValueName = "parent";
            for (var i = 0; i < N(s); i++)
            {
                view.Values.Add(ran ? S(Get(s, "parent", i)) : "");
                view.Marked.Add(false);
            }
            foreach (var i in s.List("tree")) view.TreeEdges.Add((Get(s, "e", 3 * i), Get(s, "e", 3 * i + 1)));
            // 辺の一覧（今の並び。木に足した辺に ✓）
            var m = s.Pointers.TryGetValue("m", out var mm) ? mm : 0;
            var chosen = new HashSet<int>(s.List("tree"));
            // 辺は多くて 28 本なので、7 本ずつの行に分ける（装置の幅に収める）
            var items = Enumerable.Range(0, m).Select(i =>
                "[" + i + "] " + Get(s, "e", 3 * i) + "–" + Get(s, "e", 3 * i + 1) + " (" + Get(s, "e", 3 * i + 2) + ")" + (chosen.Contains(i) ? " ✓" : "")).ToList();
            if (m == 0) view.Rows.Add("辺の一覧 e（m = 0）：なし");
            for (var from = 0; from < m; from += RowEdges)
                view.Rows.Add((from == 0 ? "辺の一覧 e（m = " + m + "）：" : "　") + string.Join("　", items.Skip(from).Take(RowEdges)));
            return view;
        }

        /// <summary>辺の一覧の 1 行に出す辺の数。</summary>
        public const int RowEdges = 5;

        /// <summary>選んだ辺の重みの合計（クラスカル法）・木に入った頂点の key の合計（プリム法）を、記録の状態から数える。</summary>
        public static int TreeWeight(ArrayState s, string variantId)
        {
            if (Rep(variantId) == "edges") return s.List("tree").Sum(i => Get(s, "e", 3 * i + 2));
            return Enumerable.Range(0, N(s)).Where(i => Get(s, "intree", i) == 1).Sum(i => Get(s, "key", i));
        }
    }
}
