using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Models.Info.Graph;
using NUnit.Framework;

namespace ILW.Tests.Pure.Info
{
    /// <summary>
    /// ダイクストラ法。正しさは、手で計算した例と、別の方法（ベルマン–フォード法・ワーシャル–フロイド法）を
    /// このテストの中で素朴に書いたものとの照合で確かめる。
    /// </summary>
    public class DijkstraTests
    {
        private const int A = 0, B = 1, C = 2, D = 3, E = 4, F = 5;

        private static WeightedGraph Undirected(int n, params (int a, int b, int w)[] edges)
        {
            var m = new int?[n, n];
            foreach (var (a, b, w) in edges) { m[a, b] = w; m[b, a] = w; }
            return new WeightedGraph(m, directed: false);
        }

        private static WeightedGraph Directed(int n, params (int a, int b, int w)[] edges)
        {
            var m = new int?[n, n];
            foreach (var (a, b, w) in edges) m[a, b] = w;
            return new WeightedGraph(m, directed: true);
        }

        // ---------------- 手で計算した例 ----------------

        [Test]
        public void 手計算_6頂点の無向グラフ()
        {
            // A-B 4, A-C 2, B-C 1, B-D 5, C-D 8, C-E 10, D-E 2, D-F 6, E-F 3
            var g = Undirected(6, (A, B, 4), (A, C, 2), (B, C, 1), (B, D, 5), (C, D, 8), (C, E, 10), (D, E, 2), (D, F, 6), (E, F, 3));
            var r = Dijkstra.Run(g, A);
            // A0, C2, B=min(4, 2+1)=3, D=min(3+5, 2+8)=8, E=min(2+10, 8+2)=10, F=min(8+6, 10+3)=13
            CollectionAssert.AreEqual(new int?[] { 0, 3, 2, 8, 10, 13 }, r.Distances);
            CollectionAssert.AreEqual(new[] { A, C, B, D, E, F }, r.PathTo(F));
            Assert.AreEqual(13, g.PathLength(r.PathTo(F)));
            // 確定の順：A(0) → C(2) → B(3) → D(8) → E(10) → F(13)
            CollectionAssert.AreEqual(new[] { A, C, B, D, E, F }, r.Steps.Select(s => s.Settled));
            // 2ステップ目（C を確定）：B を 4 → 3 に更新、D を ∞ → 10、E を ∞ → 12
            var s2 = r.Steps[1];
            var toB = s2.Relaxations.Single(x => x.To == B);
            Assert.AreEqual(4, toB.Before);
            Assert.AreEqual(3, toB.Candidate);
            Assert.IsTrue(toB.Updated);
            Assert.IsNull(s2.Relaxations.Single(x => x.To == D).Before);
            Assert.AreEqual(12, s2.Relaxations.Single(x => x.To == E).Candidate);
            Assert.IsFalse(s2.Relaxations.Any(x => x.To == A), "確定済みの A は調べない");
        }

        [Test]
        public void 手計算_遠回りの方が近い()
        {
            var g = Undirected(4, (A, D, 9), (A, B, 2), (B, C, 3), (C, D, 2));
            var r = Dijkstra.Run(g, A);
            Assert.AreEqual(7, r.Distances[D], "直接の 9 より A-B-C-D の 2+3+2 = 7");
            CollectionAssert.AreEqual(new[] { A, B, C, D }, r.PathTo(D));
            // D は最初 9 になり、C を確定したときに 7 に更新される
            var fromC = r.Steps.Single(s => s.Settled == C).Relaxations.Single(x => x.To == D);
            Assert.AreEqual(9, fromC.Before);
            Assert.AreEqual(7, fromC.Candidate);
            Assert.IsTrue(fromC.Updated);
        }

        [Test]
        public void 手計算_一方通行と到達できない頂点()
        {
            // A→B 3, A→D 8, B→C 2, C→D 2, D→E 1, E→B 4, B→E 9
            var g = Directed(5, (A, B, 3), (A, D, 8), (B, C, 2), (C, D, 2), (D, E, 1), (E, B, 4), (B, E, 9));
            var r = Dijkstra.Run(g, A);
            CollectionAssert.AreEqual(new int?[] { 0, 3, 5, 7, 8 }, r.Distances);
            CollectionAssert.AreEqual(new[] { A, B, C, D, E }, r.PathTo(E));
            var back = Dijkstra.Run(g, E);
            Assert.IsNull(back.Distances[A], "E から A へは向きが逆で行けない");
            Assert.IsNull(back.PathTo(A));
            Assert.AreEqual(4, back.Steps.Count, "到達できる頂点だけ確定する");

            var split = Undirected(5, (A, B, 1), (B, C, 2), (A, C, 4), (D, E, 3));
            var rs = Dijkstra.Run(split, A);
            CollectionAssert.AreEqual(new int?[] { 0, 1, 3, null, null }, rs.Distances);
        }

        [Test]
        public void 同じ距離なら番号の小さい頂点から確定し_同点の頂点を記録する()
        {
            var g = Undirected(4, (A, B, 2), (A, C, 2), (B, D, 1), (C, D, 1));
            var r = Dijkstra.Run(g, A);
            Assert.AreEqual(B, r.Steps[1].Settled);
            CollectionAssert.AreEqual(new[] { C }, r.Steps[1].TiedWith);
            Assert.AreEqual(3, r.Distances[D]);
            Assert.AreEqual(B, r.Previous[D], "C 経由も 3 だが、同じ長さでは更新しない（先に来た B のまま）");
        }

        [Test]
        public void 重み0の辺も扱える()
        {
            var g = Directed(3, (A, B, 0), (B, C, 0));
            CollectionAssert.AreEqual(new int?[] { 0, 0, 0 }, Dijkstra.Run(g, A).Distances);
        }

        [Test]
        public void 不正な入力は理由付きの例外()
        {
            var neg = Directed(2, (A, B, -1));
            var e = Assert.Throws<ArgumentException>(() => Dijkstra.Run(neg, A));
            StringAssert.Contains("負", e.Message);
            Assert.Throws<ArgumentOutOfRangeException>(() => Dijkstra.Run(Undirected(2, (A, B, 1)), 2));
            var asym = new int?[2, 2];
            asym[0, 1] = 1;
            Assert.Throws<ArgumentException>(() => new WeightedGraph(asym, directed: false), "無向なのに片方向だけ");
            var loop = new int?[2, 2];
            loop[1, 1] = 1;
            Assert.Throws<ArgumentException>(() => new WeightedGraph(loop, directed: true), "ループは持てない");
        }

        // ---------------- 別の方法との照合 ----------------

        /// <summary>ベルマン–フォード法（すべての辺で n−1 回ゆるめる）。</summary>
        private static long?[] BellmanFord(WeightedGraph g, int s)
        {
            var n = g.VertexCount;
            var d = new long?[n];
            d[s] = 0;
            for (var round = 0; round < n - 1; round++)
                for (var a = 0; a < n; a++)
                    for (var b = 0; b < n; b++)
                    {
                        var w = g.Weight(a, b);
                        if (w.HasValue && d[a].HasValue && (!d[b].HasValue || d[a].Value + w.Value < d[b].Value)) d[b] = d[a].Value + w.Value;
                    }
            return d;
        }

        /// <summary>ワーシャル–フロイド法（すべての2頂点間）。</summary>
        private static long?[,] FloydWarshall(WeightedGraph g)
        {
            var n = g.VertexCount;
            var d = new long?[n, n];
            for (var a = 0; a < n; a++)
                for (var b = 0; b < n; b++)
                    d[a, b] = a == b ? 0 : g.Weight(a, b);
            for (var k = 0; k < n; k++)
                for (var a = 0; a < n; a++)
                    for (var b = 0; b < n; b++)
                        if (d[a, k].HasValue && d[k, b].HasValue && (!d[a, b].HasValue || d[a, k].Value + d[k, b].Value < d[a, b].Value))
                            d[a, b] = d[a, k].Value + d[k, b].Value;
            return d;
        }

        private static IEnumerable<WeightedGraph> RandomGraphs(int count)
        {
            var rng = new Random(12345); // テストの入力を作るだけ（結果の期待値はほかの方法で計算する）
            for (var i = 0; i < count; i++)
            {
                var n = rng.Next(1, 9);
                var directed = rng.Next(2) == 0;
                var density = rng.NextDouble();
                var m = new int?[n, n];
                for (var a = 0; a < n; a++)
                    for (var b = directed ? 0 : a + 1; b < n; b++)
                    {
                        if (a == b || rng.NextDouble() > density) continue;
                        var w = rng.Next(0, 10);
                        m[a, b] = w;
                        if (!directed) m[b, a] = w;
                    }
                yield return new WeightedGraph(m, directed);
            }
        }

        [Test]
        public void ランダムな2000個のグラフで_全頂点の距離が別の2つの方法と一致する()
        {
            var checkedPairs = 0;
            foreach (var g in RandomGraphs(2000))
            {
                var fw = FloydWarshall(g);
                for (var s = 0; s < g.VertexCount; s++)
                {
                    var r = Dijkstra.Run(g, s);
                    var bf = BellmanFord(g, s);
                    for (var t = 0; t < g.VertexCount; t++)
                    {
                        Assert.AreEqual(bf[t], (long?)r.Distances[t], "ベルマン–フォード法と違う");
                        Assert.AreEqual(fw[s, t], (long?)r.Distances[t], "ワーシャル–フロイド法と違う");
                        checkedPairs++;
                    }
                }
            }
            Assert.Greater(checkedPairs, 20000);
        }

        [Test]
        public void ランダムなグラフで_経路は実在する辺だけを通り長さが距離と等しい()
        {
            foreach (var g in RandomGraphs(500))
                for (var s = 0; s < g.VertexCount; s++)
                {
                    var r = Dijkstra.Run(g, s);
                    for (var t = 0; t < g.VertexCount; t++)
                    {
                        var path = r.PathTo(t);
                        if (!r.Distances[t].HasValue) { Assert.IsNull(path); continue; }
                        Assert.AreEqual(s, path[0]);
                        Assert.AreEqual(t, path[path.Count - 1]);
                        Assert.AreEqual(path.Count, path.Distinct().Count(), "同じ頂点を2回通らない");
                        Assert.AreEqual(r.Distances[t], g.PathLength(path));
                    }
                }
        }

        [Test]
        public void ランダムなグラフで_各ステップは手順どおり()
        {
            foreach (var g in RandomGraphs(500))
            {
                var r = Dijkstra.Run(g, 0);
                var last = -1;
                foreach (var step in r.Steps)
                {
                    // 確定するのは未確定の中で距離が最小の頂点（同点なら番号が小さい）
                    var candidates = Enumerable.Range(0, g.VertexCount)
                        .Where(v => !step.SettledBefore[v] && step.DistancesBefore[v].HasValue).ToList();
                    var min = candidates.Min(v => step.DistancesBefore[v].Value);
                    Assert.AreEqual(candidates.Where(v => step.DistancesBefore[v] == min).Min(), step.Settled);
                    Assert.AreEqual(min, step.Distance);
                    Assert.GreaterOrEqual(step.Distance, last, "確定する距離は減らない");
                    last = step.Distance;
                    Assert.AreEqual(r.Distances[step.Settled], step.Distance, "確定した距離は最後まで変わらない");
                    foreach (var x in step.Relaxations)
                    {
                        Assert.AreEqual(step.Distance + x.Weight, x.Candidate, "候補 = d(u) + w(u,v)");
                        Assert.AreEqual(!x.Before.HasValue || x.Candidate < x.Before.Value, x.Updated);
                        Assert.AreEqual(x.Updated ? x.Candidate : x.Before, step.DistancesAfter[x.To]);
                    }
                }
                var reachable = Enumerable.Range(0, g.VertexCount).Count(v => r.Distances[v].HasValue);
                Assert.AreEqual(reachable, r.Steps.Count, "到達できる頂点の数だけステップがある");
            }
        }
    }
}
