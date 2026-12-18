using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ILW.Algo.Core;
using static ILW.Algo.Core.AlgoArgs;

namespace ILW.Algo.Graphs
{
    /// <summary>
    /// グラフの教材の共通部分：操作 1 = init（頂点の数・有向か）、2 = add_edge（辺）、3 = 実行（bfs s など）。
    /// グラフの持ち方は書き方の ID の最初の部分（matrix・list・edges）で、表示する C のコードと同じ配列（adj・w・deg・wt・e）を記録の配列に持つ。
    /// 辺を足す側の約束（同じ辺を 2 回足さない・自分への辺は無い・重みは 1〜9）を守らない操作は例外にする（C のコードは調べないため）。
    /// </summary>
    public abstract class GraphBase : StructureBase
    {
        public const int MaxV = 8;
        public const int MaxE = 28;
        /// <summary>C のコードの INF（まだ道が見つかっていない距離）。</summary>
        public const int Inf = 1000;

        private readonly (StructureOp op, string[] variants)[] runs;

        /// <param name="runs">実行の操作（種類の番号 3 以上）と、それを使う書き方。</param>
        protected GraphBase(bool weighted, bool allowsDirected, params (StructureOp op, string[] variants)[] runs)
        {
            Weighted = weighted;
            AllowsDirected = allowsDirected;
            this.runs = runs;
            VariantIds = runs.SelectMany(x => x.variants).ToArray();
            Operations = new[]
            {
                allowsDirected ? new StructureOp(1, "init", "グラフを作り直す", "n", "dir") : new StructureOp(1, "init", "グラフを作り直す", "n"),
                weighted ? new StructureOp(2, "add_edge", "辺を足す", "u", "v", "weight") : new StructureOp(2, "add_edge", "辺を足す", "u", "v"),
            }.Concat(runs.Select(x => x.op)).ToArray();
        }

        private StructureOp RunOp(string variantId) => runs.First(x => x.variants.Contains(variantId)).op;
        public int RunCode(string variantId) => RunOp(variantId).Code;
        public bool UsesSource(string variantId) => RunOp(variantId).ArgNames.Count > 0;

        public IReadOnlyList<string> VariantIds { get; }
        public IReadOnlyList<StructureOp> Operations { get; }
        public bool Weighted { get; }
        public bool AllowsDirected { get; }
        public int Capacity => MaxV;
        public bool UsesLinks(string variantId) => false;
        public string ArrayName(string variantId) => null;
        public IReadOnlyList<(string label, string pointer)> Chains(string variantId) => new (string, string)[0];

        /// <summary>グラフの持ち方（matrix・list・edges）。</summary>
        public static string Rep(string variantId) => variantId.Split('.')[0];

        /// <summary>辺の重みを持つ配列の名前（隣接行列）。</summary>
        protected string MatrixName => Weighted ? "w" : "adj";

        /// <summary>init・add_edge・実行の説明の文の鍵と値の名前（教材ごとの鍵に足す）。</summary>
        protected Dictionary<string, IReadOnlyCollection<string>> CommonKeys()
        {
            var d = new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0], ["op"] = new[] { "k", "op" }, ["ret"] = new[] { "op", "r" },
                ["set"] = new[] { "u", "v", "w" }, ["set_back"] = new[] { "u", "v", "w" },
            };
            if (AllowsDirected)
            {
                d["init_dir"] = new[] { "n" };
                d["init_undir"] = new[] { "n" };
                d["init_dirvar"] = new[] { "dir" };
                d["undir_yes"] = new[] { "u", "v" };
                d["undir_no"] = new[] { "u", "v" };
            }
            else d["init"] = new[] { "n" };
            if (VariantIds.Any(v => Rep(v) == "matrix")) d["init_clear_matrix"] = new[] { "n" };
            if (VariantIds.Any(v => Rep(v) == "list"))
            {
                d["init_clear_deg"] = new[] { "n" };
                d["deg_up"] = new[] { "u", "d" };
                if (Weighted) d["set_wt"] = new[] { "u", "v", "w" };
            }
            if (VariantIds.Any(v => Rep(v) == "edges"))
            {
                d["init_m"] = new string[0];
                d["set_ev"] = new[] { "v" };
                d["set_ew"] = new[] { "w" };
                d["m_up"] = new[] { "m" };
            }
            return d;
        }

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            if (!VariantIds.Contains(variantId)) throw new ArgumentException("書き方 " + variantId + " は無い。");
            var rep = Rep(variantId);
            var r = new GraphRecorder();
            var initial = new Dictionary<string, int> { ["n"] = 0 };
            if (AllowsDirected) initial["dir"] = 0;
            if (rep == "edges") initial["m"] = 0;
            foreach (var kv in initial) r.Ptr[kv.Key] = kv.Value;
            var started = false;
            for (var k = 0; k < input.Count; k++)
            {
                var (code, a, b) = StructureOps.Decode(input[k]);
                var c = StructureOps.Third(input[k]);
                var opText = StructureOps.Format((IStructureAlgorithm)this, input[k]);
                r.Op(k, opText);
                switch (code)
                {
                    case 1:
                        Init(r, rep, a, AllowsDirected ? b : 0);
                        started = true;
                        r.Return(0, opText);
                        break;
                    case 2:
                        if (!started) throw new InvalidOperationException("グラフは init で作ってから辺を足す。");
                        AddEdge(r, rep, a, b, Weighted ? c : 1);
                        r.Return(0, opText);
                        break;
                    default:
                        if (code != RunCode(variantId)) throw new ArgumentException("操作の種類 " + code + " は、書き方 " + variantId + " では使えない。");
                        if (!started) throw new InvalidOperationException("グラフは init で作ってから調べる。");
                        if (UsesSource(variantId) && (a < 0 || a >= r.Ptr["n"])) throw new InvalidOperationException("出発点 " + a + " は頂点 0〜" + (r.Ptr["n"] - 1) + " に無い。");
                        r.Return(RunAlgorithm(r, variantId, a), opText);
                        break;
                }
            }
            return r.Build(new ArrayState(new int[MaxV], pointers: initial));
        }

        /// <summary>出発点 s から（UsesSource でなければ s は使わない）、教材のアルゴリズムを記録する。返す値は C の関数の戻り値。</summary>
        internal abstract int RunAlgorithm(GraphRecorder r, string variantId, int s);

        private void Init(GraphRecorder r, string rep, int n, int dir)
        {
            if (n < 1 || n > MaxV) throw new InvalidOperationException("頂点の数は 1〜" + MaxV + "（" + n + " は作れない）。");
            if (dir != 0 && dir != 1) throw new InvalidOperationException("向きは 0（無向）か 1（有向）。");
            var args = T("n", S(n));
            var vars = AllowsDirected ? V("vertices", n, "dir", dir) : V("vertices", n);
            r.Point("n", n, "init", vars, AllowsDirected ? (dir == 1 ? "init_dir" : "init_undir") : "init", args);
            if (AllowsDirected) r.Point("dir", dir, null, null, "init_dirvar", T("dir", S(dir)));
            if (rep == "matrix") r.Clear(MatrixName, null, null, "init_clear_matrix", args);
            else if (rep == "list") r.Fill("deg", n, 0, 0, null, null, "init_clear_deg", args);
            else r.Point("m", 0, null, null, "init_m", T());
        }

        /// <summary>u から v への辺があるか（記録の配列を読む）。</summary>
        internal bool HasEdge(GraphRecorder r, string rep, int u, int v)
        {
            if (rep == "matrix") return r.Get(MatrixName, u * MaxV + v) != 0;
            if (rep == "list") return Enumerable.Range(0, r.Get("deg", u)).Any(k => r.Get("adj", u * MaxV + k) == v);
            return Enumerable.Range(0, r.Ptr["m"]).Any(i => (r.Get("e", 3 * i) == u && r.Get("e", 3 * i + 1) == v) || (r.Get("e", 3 * i) == v && r.Get("e", 3 * i + 1) == u));
        }

        private void AddEdge(GraphRecorder r, string rep, int u, int v, int weight)
        {
            var n = r.Ptr["n"];
            if (u < 0 || u >= n || v < 0 || v >= n) throw new InvalidOperationException("辺 " + u + "–" + v + " の頂点が 0〜" + (n - 1) + " に無い。");
            if (u == v) throw new InvalidOperationException("自分への辺（" + u + "–" + u + "）は足さない。");
            if (weight < 1 || weight > 9) throw new InvalidOperationException("辺の重みは 1〜9（" + weight + " は足せない）。");
            var undirected = !AllowsDirected || r.Ptr["dir"] == 0;
            if (HasEdge(r, rep, u, v) || (undirected && HasEdge(r, rep, v, u))) throw new InvalidOperationException("辺 " + u + "–" + v + " はもうある（同じ辺は 2 回足さない）。");
            var args = T("u", S(u), "v", S(v), "w", S(weight));
            var vars = Weighted ? V("u", u, "v", v, "weight", weight) : V("u", u, "v", v);
            if (rep == "edges")
            {
                var m = r.Ptr["m"];
                if (m == MaxE) throw new InvalidOperationException("辺は " + MaxE + " 本まで。");
                r.Set("e", 3 * m, u, "set", vars, "set", args);
                r.Set("e", 3 * m + 1, v, null, null, "set_ev", T("v", S(v)));
                r.Set("e", 3 * m + 2, weight, null, null, "set_ew", T("w", S(weight)));
                r.Point("m", m + 1, null, null, "m_up", T("m", S(m + 1)));
                return;
            }
            if (rep == "matrix") r.Set(MatrixName, u * MaxV + v, weight, "set", vars, "set", args);
            else Append(r, u, v, weight, "set", vars, "set", args);
            if (AllowsDirected) r.Step("undir", null, undirected ? "undir_yes" : "undir_no", T("u", S(u), "v", S(v)));
            if (!undirected) return;
            if (rep == "matrix") r.Set(MatrixName, v * MaxV + u, weight, null, null, "set_back", args);
            else Append(r, v, u, weight, null, null, "set_back", args);
        }

        /// <summary>隣接リストの u の後ろに v を足す（adj、重みつきなら wt、そして deg）。</summary>
        private void Append(GraphRecorder r, int u, int v, int weight, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            var d = r.Get("deg", u);
            r.Set("adj", u * MaxV + d, v, line, vars, key, args);
            if (Weighted) r.Set("wt", u * MaxV + d, weight, null, null, "set_wt", T("u", S(u), "v", S(v), "w", S(weight)));
            r.Set("deg", u, d + 1, null, null, "deg_up", T("u", S(u), "d", S(d + 1)));
        }

        // ---- 状態の読み方（表示・C との突き合わせ・問題で共通） ----

        protected static int Get(ArrayState s, string name, int i)
        {
            var l = s.List(name);
            return i < l.Count ? l[i] : 0;
        }

        protected static int N(ArrayState s) => s.Pointers["n"];

        protected bool IsDirected(ArrayState s) => AllowsDirected && s.Pointers["dir"] == 1;

        /// <summary>辺の一覧（無向は u &lt; v の 1 本だけ。辺の一覧の持ち方は並んでいる順）。</summary>
        public List<(int u, int v, int w)> Edges(ArrayState s, string variantId)
        {
            var rep = Rep(variantId);
            var n = N(s);
            var directed = IsDirected(s);
            var list = new List<(int, int, int)>();
            if (rep == "edges")
            {
                for (var i = 0; i < s.Pointers["m"]; i++) list.Add((Get(s, "e", 3 * i), Get(s, "e", 3 * i + 1), Get(s, "e", 3 * i + 2)));
                return list;
            }
            for (var u = 0; u < n; u++)
            {
                if (rep == "matrix")
                {
                    for (var v = 0; v < n; v++)
                    {
                        var w = Get(s, MatrixName, u * MaxV + v);
                        if (w != 0 && (directed || u < v)) list.Add((u, v, w));
                    }
                }
                else
                {
                    for (var k = 0; k < Get(s, "deg", u); k++)
                    {
                        var v = Get(s, "adj", u * MaxV + k);
                        var w = Weighted ? Get(s, "wt", u * MaxV + k) : 1;
                        if (directed || u < v) list.Add((u, v, w));
                    }
                }
            }
            return list;
        }

        /// <summary>グラフを文字で（問題の文に使う）。例「頂点 4 個の無向グラフ（辺 0–1 (3)、1–2 (5)）」。</summary>
        public string GraphText(ArrayState s, string variantId)
        {
            var directed = IsDirected(s);
            var edges = Edges(s, variantId);
            return "頂点 " + N(s) + " 個の" + (directed ? "有向" : "無向") + "グラフ（" +
                   (edges.Count == 0 ? "辺なし" : "辺 " + string.Join("、", edges.Select(e => e.u + (directed ? "→" : "–") + e.v + (Weighted ? " (" + e.w + ")" : "")))) + "）";
        }

        /// <summary>C のテスト用の main と同じ形で、グラフの部分を書く。</summary>
        protected string DumpGraph(ArrayState s, string variantId)
        {
            var rep = Rep(variantId);
            var n = N(s);
            var sb = new System.Text.StringBuilder();
            if (rep == "edges")
            {
                sb.Append(' ').Append(S(n)).Append(' ').Append(S(s.Pointers["m"]));
                for (var i = 0; i < s.Pointers["m"]; i++)
                    sb.Append(' ').Append(S(Get(s, "e", 3 * i))).Append('-').Append(S(Get(s, "e", 3 * i + 1))).Append(',').Append(S(Get(s, "e", 3 * i + 2)));
                return sb.ToString();
            }
            sb.Append(' ').Append(S(n));
            if (AllowsDirected) sb.Append(' ').Append(S(s.Pointers["dir"]));
            for (var u = 0; u < n; u++)
            {
                if (rep == "matrix")
                {
                    for (var v = 0; v < n; v++) sb.Append(' ').Append(S(Get(s, MatrixName, u * MaxV + v)));
                    continue;
                }
                var deg = Get(s, "deg", u);
                sb.Append(' ').Append(S(deg)).Append(':');
                for (var k = 0; k < deg; k++)
                {
                    sb.Append(' ').Append(S(Get(s, "adj", u * MaxV + k)));
                    if (Weighted) sb.Append(',').Append(S(Get(s, "wt", u * MaxV + k)));
                }
            }
            return sb.ToString();
        }

        /// <summary>配列 name の位置 0〜count−1 を「 / a b c」の形で（C の main と同じ）。</summary>
        protected static string Arr(ArrayState s, string name, int count) =>
            " /" + string.Concat(Enumerable.Range(0, count).Select(i => " " + S(Get(s, name, i))));

        /// <summary>距離などの値の文字（INF は ∞）。</summary>
        public static string DistText(int d) => d >= Inf ? "∞" : S(d);

        protected static string Seq(IEnumerable<int> items) => "[" + string.Join(", ", items.Select(S)) + "]";

        /// <summary>乱数のグラフ（頂点 2〜8 個、辺はそれぞれ 4 割ほどの割合、重みは 1〜9）。同じ乱数なら同じ並び。count は使わない。</summary>
        public int[] RandomOps(SplitMix64 rng, int count, string variantId)
        {
            var g = new GraphSpec { N = rng.NextInt(2, MaxV) };
            g.Directed = AllowsDirected && rng.NextInt(1, 10) <= 3;
            for (var u = 0; u < g.N; u++)
                for (var v = 0; v < g.N; v++)
                {
                    if (u == v || (!g.Directed && v < u) || rng.NextInt(1, 10) > 4) continue;
                    var w = Weighted ? rng.NextInt(1, 9) : 1;
                    g.W[u, v] = w;
                    if (!g.Directed) g.W[v, u] = w;
                }
            g.Source = rng.NextInt(0, g.N - 1);
            return g.ToOps((IGraphAlgorithm)this, variantId);
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var t = Run(input, variantId);
            return (t.Totals.Comparisons, t.Totals.Swaps, new int[0]);
        }

        /// <summary>画面の読み方の共通部分（頂点の数・向き・辺・今の頂点）。</summary>
        protected GraphView BaseView(ArrayState s, string variantId)
        {
            var view = new GraphView { N = N(s), Directed = IsDirected(s), Edges = Edges(s, variantId) };
            view.Current = s.Pointers.TryGetValue("u", out var u) ? u : -1;
            return view;
        }

    }
}
