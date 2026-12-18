using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Algo.Graphs;
using NUnit.Framework;

namespace ILW.Tests.Pure.Algo
{
    /// <summary>
    /// 第 5 段階（グラフ）のエンジンとは別に書いた、確かめ用の計算（エンジンのコードは使わない）。
    /// 最短距離は「変わらなくなるまで全部の辺で短くする」（ベルマン・フォードの形）、最小全域木は経路の短縮つきのクラスカル法と、小さいグラフでの総当たり。
    /// </summary>
    public static class GraphModels
    {
        public const int Inf = 1000;

        private static IEnumerable<int> Neighbors(GraphSpec g, int u) => Enumerable.Range(0, g.N).Where(v => g.W[u, v] != 0);

        public static (List<int> order, int[] dist) Bfs(GraphSpec g, int s)
        {
            var dist = Enumerable.Repeat(-1, g.N).ToArray();
            var order = new List<int>();
            var q = new Queue<int>();
            dist[s] = 0;
            q.Enqueue(s);
            while (q.Count > 0)
            {
                var u = q.Dequeue();
                order.Add(u);
                foreach (var v in Neighbors(g, u).Where(v => dist[v] < 0))
                {
                    dist[v] = dist[u] + 1;
                    q.Enqueue(v);
                }
            }
            return (order, dist);
        }

        public static List<int> DfsRecursive(GraphSpec g, int s)
        {
            var order = new List<int>();
            void Go(int u)
            {
                order.Add(u);
                foreach (var v in Neighbors(g, u))
                    if (!order.Contains(v)) Go(v);
            }
            Go(s);
            return order;
        }

        /// <summary>スタックの書き方：取り出して訪れていなければ訪れ、まだ訪れていない隣を番号の小さい順に積む。</summary>
        public static (List<int> order, int pushes) DfsStack(GraphSpec g, int s)
        {
            var order = new List<int>();
            var st = new Stack<int>();
            st.Push(s);
            var pushes = 0;
            while (st.Count > 0)
            {
                var u = st.Pop();
                if (order.Contains(u)) continue;
                order.Add(u);
                foreach (var v in Neighbors(g, u).Where(v => !order.Contains(v)))
                {
                    st.Push(v);
                    pushes++;
                }
            }
            return (order, pushes);
        }

        /// <summary>最短距離（届かなければ Inf）：全部の辺で短くできなくなるまで繰り返す。</summary>
        public static int[] ShortestDistances(GraphSpec g, int s)
        {
            var d = Enumerable.Repeat(Inf, g.N).ToArray();
            d[s] = 0;
            for (var changed = true; changed;)
            {
                changed = false;
                for (var u = 0; u < g.N; u++)
                for (var v = 0; v < g.N; v++)
                    if (g.W[u, v] != 0 && d[u] < Inf && d[u] + g.W[u, v] < d[v])
                    {
                        d[v] = d[u] + g.W[u, v];
                        changed = true;
                    }
            }
            return d;
        }

        public static List<(int u, int v, int w)> UndirectedEdges(GraphSpec g) =>
            Enumerable.Range(0, g.N).SelectMany(u => Enumerable.Range(u + 1, g.N - u - 1).Where(v => g.W[u, v] != 0).Select(v => (u, v, g.W[u, v]))).ToList();

        /// <summary>最小全域木の重みの合計（つながっていなければ -1）。経路の短縮つきのクラスカル法。</summary>
        public static int MstTotal(GraphSpec g)
        {
            var root = Enumerable.Range(0, g.N).ToArray();
            int Find(int x) => root[x] == x ? x : root[x] = Find(root[x]);
            int total = 0, used = 0;
            foreach (var (u, v, w) in UndirectedEdges(g).OrderBy(e => e.w))
            {
                int a = Find(u), b = Find(v);
                if (a == b) continue;
                root[a] = b;
                total += w;
                used++;
            }
            return used == g.N - 1 ? total : -1;
        }

        /// <summary>総当たり：n − 1 本の辺の組で、全部の頂点がつながるものの重みの合計の最小（無ければ -1）。小さいグラフだけ。</summary>
        public static int MstBrute(GraphSpec g)
        {
            var edges = UndirectedEdges(g);
            var k = g.N - 1;
            if (k == 0) return 0;
            var best = -1;
            foreach (var pick in Choose(edges.Count, k))
            {
                var reach = new HashSet<int> { 0 };
                for (var grew = true; grew;)
                {
                    grew = false;
                    foreach (var i in pick)
                    {
                        var (u, v, _) = edges[i];
                        if (reach.Contains(u) != reach.Contains(v)) { reach.Add(u); reach.Add(v); grew = true; }
                    }
                }
                if (reach.Count != g.N) continue;
                var sum = pick.Sum(i => edges[i].w);
                if (best < 0 || sum < best) best = sum;
            }
            return best;
        }

        private static IEnumerable<int[]> Choose(int n, int k)
        {
            var idx = Enumerable.Range(0, k).ToArray();
            if (k > n) yield break;
            while (true)
            {
                yield return (int[])idx.Clone();
                var i = k - 1;
                while (i >= 0 && idx[i] == n - k + i) i--;
                if (i < 0) yield break;
                idx[i]++;
                for (var j = i + 1; j < k; j++) idx[j] = idx[j - 1] + 1;
            }
        }

        /// <summary>よくある勘違い（予測の問題の選択肢）：d がまだ Inf のときだけ書き、後で書き直さない。</summary>
        public static int[] NoUpdate(GraphSpec g, int s)
        {
            var d = Enumerable.Repeat(Inf, g.N).ToArray();
            var fixedSet = new HashSet<int>();
            d[s] = 0;
            while (true)
            {
                var cand = Enumerable.Range(0, g.N).Where(i => !fixedSet.Contains(i)).OrderBy(i => d[i]).ThenBy(i => i).ToList();
                if (cand.Count == 0 || d[cand[0]] >= Inf) break;
                var u = cand[0];
                fixedSet.Add(u);
                foreach (var v in Neighbors(g, u).Where(v => !fixedSet.Contains(v) && d[v] >= Inf)) d[v] = d[u] + g.W[u, v];
            }
            return d;
        }

        public static string Seq(IEnumerable<int> xs) => string.Join(", ", xs);
        public static string DistSeq(IEnumerable<int> xs) => string.Join(", ", xs.Select(x => x >= Inf ? "∞" : x.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    public class StageFiveTests
    {
        private static IEnumerable<GraphSpec> Specs(IGraphAlgorithm g, int count, ulong seed)
        {
            var rng = new SplitMix64(seed);
            for (var i = 0; i < count; i++) yield return GraphSpec.FromOps(g, g.RandomOps(rng, 0, g.VariantIds[0]));
        }

        private static ArrayState Final(IGraphAlgorithm g, string variant, GraphSpec spec) => g.Run(spec.ToOps(g, variant), variant).Final;
        private static int Returned(IGraphAlgorithm g, string variant, GraphSpec spec) =>
            g.Run(spec.ToOps(g, variant), variant).Events.Last(e => e.Kind == EventKind.Return).Result;

        [Test]
        public void 幅優先探索は_どの書き方でも別に求めた訪れる順と辺の本数に一致する()
        {
            foreach (var spec in Specs(BreadthFirst.Instance, 400, 11))
            {
                var (order, dist) = GraphModels.Bfs(spec, spec.Source);
                foreach (var v in BreadthFirst.Instance.VariantIds)
                {
                    var f = Final(BreadthFirst.Instance, v, spec);
                    CollectionAssert.AreEqual(order, f.List("order"), v);
                    CollectionAssert.AreEqual(dist, f.List("dist").Take(spec.N), v);
                    Assert.AreEqual(order.Count, Returned(BreadthFirst.Instance, v, spec));
                }
            }
        }

        [Test]
        public void 深さ優先探索は_再帰とスタックでそれぞれ別に求めた順に一致する()
        {
            var differ = 0;
            foreach (var spec in Specs(DepthFirst.Instance, 400, 12))
            {
                var rec = GraphModels.DfsRecursive(spec, spec.Source);
                var (stack, pushes) = GraphModels.DfsStack(spec, spec.Source);
                foreach (var v in DepthFirst.Instance.VariantIds)
                {
                    var t = DepthFirst.Instance.Run(spec.ToOps(DepthFirst.Instance, v), v);
                    var expected = v.EndsWith(".rec", StringComparison.Ordinal) ? rec : stack;
                    CollectionAssert.AreEqual(expected, t.Final.List("order"), v);
                    if (!v.EndsWith(".rec", StringComparison.Ordinal)) Assert.AreEqual(pushes, t.Events.Count(e => e.LineId == "push"), v + " 積む回数");
                    else Assert.AreEqual(rec.Count - 1, t.Events.Count(e => e.LineId == "call"), v + " 呼び出しは訪れた数 − 1");
                }
                // どちらも同じ頂点の集まりを訪れる（順だけが違うことがある）
                CollectionAssert.AreEquivalent(rec, stack);
                if (!rec.SequenceEqual(stack)) differ++;
            }
            Assert.Greater(differ, 0, "再帰とスタックで順が違う例がある（理論の説明どおり）");
        }

        [Test]
        public void ダイクストラ法は_別の方法で求めた最短距離と_直前の頂点をたどった長さに一致する()
        {
            foreach (var spec in Specs(Dijkstra.Instance, 400, 13))
            {
                var d = GraphModels.ShortestDistances(spec, spec.Source);
                foreach (var v in Dijkstra.Instance.VariantIds)
                {
                    var f = Final(Dijkstra.Instance, v, spec);
                    CollectionAssert.AreEqual(d, Dijkstra.Distances(f), v);
                    var prev = Dijkstra.Previous(f);
                    for (var x = 0; x < spec.N; x++)
                    {
                        if (x == spec.Source || d[x] >= GraphModels.Inf) { Assert.AreEqual(-1, prev[x], v); continue; }
                        Assert.AreEqual(d[x], d[prev[x]] + spec.W[prev[x], x], v + "：prev の辺は最短経路の最後の辺");
                    }
                    Assert.AreEqual(d.Count(x => x < GraphModels.Inf), Returned(Dijkstra.Instance, v, spec), v + "：確定した数");
                }
            }
        }

        [Test]
        public void ダイクストラ法は_情報棟の教材の例と乱数のグラフで_情報棟の教材の計算と同じ最短距離になる()
        {
            // 情報棟の教材（Models.Info.Graph.Dijkstra）とは別に書いたエンジン。同じグラフで同じ距離になること（届かない頂点は null と INF）
            void Same(int[,] w, bool directed, int source, string where)
            {
                var spec = new GraphSpec { N = w.GetLength(0), Directed = directed, Source = source };
                for (var u = 0; u < spec.N; u++)
                for (var v = 0; v < spec.N; v++)
                    spec.W[u, v] = w[u, v];
                var old = ILW.Models.Info.Graph.Dijkstra.Run(ILW.Lessons.Info.Graph.GraphPresets.ToGraph(w, directed), source).Distances.Select(x => x ?? GraphModels.Inf).ToList();
                foreach (var v in Dijkstra.Instance.VariantIds)
                    CollectionAssert.AreEqual(old, Dijkstra.Distances(Final(Dijkstra.Instance, v, spec)), where + " " + v);
            }
            foreach (var id in new[] { ILW.Lessons.Info.Graph.GraphPresets.Basic, ILW.Lessons.Info.Graph.GraphPresets.Detour, ILW.Lessons.Info.Graph.GraphPresets.OneWay, ILW.Lessons.Info.Graph.GraphPresets.Unreachable })
            {
                var p = ILW.Lessons.Info.Graph.GraphPresets.Get(id);
                Same(p.Weights(), p.Directed, p.Source, id);
            }
            foreach (var spec in Specs(Dijkstra.Instance, 200, 17))
            {
                var w = new int[spec.N, spec.N];
                for (var u = 0; u < spec.N; u++)
                for (var v = 0; v < spec.N; v++)
                    w[u, v] = spec.W[u, v];
                Same(w, spec.Directed, spec.Source, "乱数");
            }
            // 路線図の例：A→F は 13（情報棟の教材のテストの手計算と同じ）
            var basic = ILW.Lessons.Info.Graph.GraphPresets.Get(ILW.Lessons.Info.Graph.GraphPresets.Basic);
            var bs = new GraphSpec { N = 6, Source = 0 };
            foreach (var (u, v, w) in basic.Edges) bs.W[u, v] = bs.W[v, u] = w;
            Assert.AreEqual(13, Dijkstra.Distances(Final(Dijkstra.Instance, "list", bs))[5]);
        }

        [Test]
        public void 最小全域木は_3つの書き方とも別のクラスカル法と総当たりの合計に一致し_木の辺は頂点の数より1本少ない()
        {
            var brute = 0;
            foreach (var spec in Specs(SpanningTree.Instance, 400, 14))
            {
                var total = GraphModels.MstTotal(spec);
                if (spec.N <= 6) { Assert.AreEqual(GraphModels.MstBrute(spec), total, "総当たり"); brute++; }
                foreach (var v in SpanningTree.Instance.VariantIds)
                {
                    Assert.AreEqual(total, Returned(SpanningTree.Instance, v, spec), v);
                    var f = Final(SpanningTree.Instance, v, spec);
                    if (total < 0) continue;
                    var tree = SpanningTree.Instance.View(f, v).TreeEdges;
                    Assert.AreEqual(spec.N - 1, tree.Count, v);
                    Assert.AreEqual(total, tree.Sum(e => spec.W[e.u, e.v]), v + "：木の辺の重みの合計");
                    Assert.AreEqual(total, SpanningTree.TreeWeight(f, v), v);
                }
            }
            Assert.Greater(brute, 100);
        }

        [Test]
        public void 装置に出す木の辺と並びは_どの処理の時点でもグラフの辺と頂点だけ()
        {
            foreach (var g in new IGraphAlgorithm[] { BreadthFirst.Instance, DepthFirst.Instance, Dijkstra.Instance, SpanningTree.Instance })
                foreach (var v in g.VariantIds)
                    foreach (var spec in Specs(g, 40, 18))
                    {
                        var t = g.Run(spec.ToOps(g, v), v);
                        for (var k = 0; k <= t.Length; k++)
                        {
                            var view = g.View(t.StateAt(k), v);
                            bool IsEdge(int a, int b) => view.Edges.Any(e => (e.u == a && e.v == b) || (!view.Directed && e.u == b && e.v == a));
                            foreach (var (a, b) in view.TreeEdges) Assert.IsTrue(a != b && IsEdge(a, b), g.Id + " " + v + " 処理 " + k + "：木の辺 " + a + "–" + b);
                            Assert.LessOrEqual(view.TreeEdges.Count, System.Math.Max(0, view.N - 1), g.Id + " " + v + " 処理 " + k);
                            Assert.IsTrue(view.Lists.All(l => l.items.All(x => x >= 0 && x < view.N)), g.Id + " " + v + " 処理 " + k + "：並びは頂点の番号");
                            Assert.IsTrue(view.Values.Count == 0 || view.Values.Count == view.N, g.Id + " " + v + " 処理 " + k);
                        }
                    }
        }

        [Test]
        public void 辺を調べる回数は_隣接行列で訪れた数かけるn_隣接リストで訪れた頂点の隣の数の合計()
        {
            foreach (var spec in Specs(BreadthFirst.Instance, 200, 15))
            {
                var (order, _) = GraphModels.Bfs(spec, spec.Source);
                var degSum = order.Sum(u => Enumerable.Range(0, spec.N).Count(v => spec.W[u, v] != 0));
                Assert.AreEqual(order.Count * spec.N, BreadthFirst.Instance.Run(spec.ToOps(BreadthFirst.Instance, "matrix"), "matrix").Events.Count(e => e.LineId == "edge"));
                Assert.AreEqual(degSum, BreadthFirst.Instance.Run(spec.ToOps(BreadthFirst.Instance, "list"), "list").Events.Count(e => e.LineId == "edge"));
            }
        }

        [Test]
        public void 操作の並びとグラフの形は行き来でき_おかしな操作は例外になる()
        {
            foreach (var g in new IGraphAlgorithm[] { BreadthFirst.Instance, DepthFirst.Instance, Dijkstra.Instance, SpanningTree.Instance })
                foreach (var v in g.VariantIds)
                    foreach (var spec in Specs(g, 50, 16))
                    {
                        var ops = spec.ToOps(g, v);
                        CollectionAssert.AreEqual(ops, GraphSpec.FromOps(g, ops).ToOps(g, v), g.Id + " " + v);
                    }
            var bfs = BreadthFirst.Instance;
            int[] P(params string[] s) => s.Select(x => StructureOps.Parse(bfs, x)).ToArray();
            Assert.Throws<InvalidOperationException>(() => bfs.Run(P("add_edge 0 1"), "matrix"), "init より前");
            Assert.Throws<InvalidOperationException>(() => bfs.Run(P("init 3 0", "add_edge 0 0"), "matrix"), "自分への辺");
            Assert.Throws<InvalidOperationException>(() => bfs.Run(P("init 3 0", "add_edge 0 1", "add_edge 1 0"), "matrix"), "無向の同じ辺");
            Assert.DoesNotThrow(() => bfs.Run(P("init 3 1", "add_edge 0 1", "add_edge 1 0"), "matrix"), "有向なら反対向きは別の辺");
            Assert.Throws<InvalidOperationException>(() => bfs.Run(P("init 3 0", "bfs 3"), "list"), "出発点が範囲の外");
            Assert.Throws<InvalidOperationException>(() => bfs.Run(P("init 9 0"), "list"), "頂点は 8 個まで");
            var mst = SpanningTree.Instance;
            Assert.Throws<ArgumentException>(() => mst.Run(new[] { StructureOps.Parse(mst, "init 3"), StructureOps.Parse(mst, "kruskal") }, "matrix.prim"), "プリム法の書き方で kruskal は使えない");
            Assert.Throws<InvalidOperationException>(() => mst.Run(new[] { StructureOps.Parse(mst, "init 3"), StructureOps.Parse(mst, "add_edge 0 1 10") }, "edges.kruskal"), "重みは 1〜9");
        }
    }
}
