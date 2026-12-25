using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Models.Math.Graphs;
using ILW.Models.Math.Numbers;
using ILW.Models.Math.Probability;
using NUnit.Framework;

namespace ILW.Tests.Pure.Math
{
    /// <summary>離散確率とグラフ理論の計算。手計算の値か、定義どおりの総当たり・知られている個数と比べる（同じ式では確かめない）。</summary>
    public class ProbabilityAndGraphTests
    {
        private static Ratio R(int a, int b) => new Ratio(a, b);

        // ---- 分数 ----

        [Test]
        public void 分数は約分され_四捨五入は分数のまま行う()
        {
            Assert.AreEqual("−2/3", R(4, -6).ToString());
            Assert.AreEqual("5", R(10, 2).ToString());
            Assert.AreEqual(R(5, 6), R(1, 2) + R(1, 3));
            Assert.AreEqual(R(1, 6), R(1, 2) - R(1, 3));
            Assert.AreEqual(R(3, 2), R(1, 2) / R(1, 3));
            Assert.IsTrue(R(1, 3) < R(34, 100) && R(-1, 2) < Ratio.Zero);
            Assert.AreEqual("0.17", R(1, 6).ToFixed(2));
            Assert.AreEqual("1.01", R(1005, 1000).ToFixed(2), "double だと 1.00 になる値");
            Assert.AreEqual("0", R(-1, 5).ToFixed(0), "−0 とは書かない");
            Assert.AreEqual("−2.5", R(-5, 2).ToFixed(1));
            Assert.AreEqual(Ratio.Zero, default(Ratio));
            Assert.AreEqual(R(1, 2), default(Ratio) + R(1, 2));
            Assert.AreEqual(1.0 / 3, R(1, 3).ToDouble(), 1e-15);
            Assert.AreEqual(0.5, (R(1, 2).Pow(2000) / R(1, 2).Pow(1999)).ToDouble());
            Assert.AreEqual(1.0, (new Ratio(System.Numerics.BigInteger.Pow(10, 400) + 1, System.Numerics.BigInteger.Pow(10, 400))).ToDouble(), 1e-12);
            Assert.Throws<DivideByZeroException>(() => R(1, 0).ToString());
        }

        // ---- 確率 ----

        [Test]
        public void 条件付き確率は_全部の場合を数えた割合と同じ()
        {
            // 2 個のさいころ。A＝和が 8、B＝1 個目が偶数
            var all = (from x in Enumerable.Range(1, 6) from y in Enumerable.Range(1, 6) select (a: x + y == 8, b: x % 2 == 0)).ToList();
            var t = JointTable.OfCounts(all.Count(x => x.a && x.b), all.Count(x => x.a && !x.b), all.Count(x => !x.a && x.b), all.Count(x => !x.a && !x.b));
            Assert.AreEqual(R(5, 36), t.A);
            Assert.AreEqual(R(3, 5), t.BGivenA);
            Assert.AreEqual(R(1, 6), t.AGivenB);
            Assert.IsFalse(t.Independent);
            Assert.AreEqual(R(20, 36), t.Either);
        }

        [Test]
        public void 独立と排反は別のこと()
        {
            Assert.IsTrue(JointTable.OfCounts(1, 1, 1, 1).Independent);
            Assert.IsFalse(JointTable.OfCounts(1, 1, 1, 1).Exclusive);
            var exclusive = JointTable.OfCounts(0, 1, 1, 2);
            Assert.IsTrue(exclusive.Exclusive);
            Assert.IsFalse(exclusive.Independent);
            Assert.IsNull(JointTable.OfCounts(0, 1, 0, 1).AGivenB, "起きない事象を条件にした確率は決まらない");
            Assert.Throws<ArgumentException>(() => new JointTable(R(1, 2), R(1, 2), R(1, 2), R(-1, 2)));
            Assert.Throws<ArgumentException>(() => new JointTable(R(1, 2), R(1, 2), R(1, 2), Ratio.Zero));
        }

        [Test]
        public void ベイズ_1パーセントの病気で陽性でも6分の1()
        {
            // 10000 人なら、病気 100 人のうち陽性 99 人、病気でない 9900 人のうち陽性 495 人。99 / 594 = 1/6
            var t = new BayesTest(Ratio.Percent(1), Ratio.Percent(99), Ratio.Percent(95));
            Assert.AreEqual(R(1, 6), t.AfterPositive);
            Assert.AreEqual(R(1, 9406), t.AfterNegative);
            var twice = t.Update(new[] { true, true });
            Assert.AreEqual(3, twice.Count);
            Assert.AreEqual(R(99 * 99 * 100, 99 * 99 * 100 + 5 * 5 * 9900), twice[2], "2 回分をまとめて計算した値");
            CollectionAssert.AreEqual(t.Update(new[] { true, false }).Last().ToString(), t.Update(new[] { false, true }).Last().ToString(), "順番によらない");
        }

        [Test]
        public void ベイズ_端の値()
        {
            Assert.IsNull(new BayesTest(Ratio.Zero, Ratio.One, Ratio.One).AfterPositive, "陽性が起きない");
            Assert.AreEqual(1, new BayesTest(Ratio.Zero, Ratio.One, Ratio.One).Update(new[] { true, true }).Count);
            Assert.AreEqual(Ratio.One, new BayesTest(R(1, 100), R(1, 2), Ratio.One).AfterPositive, "特異度 100% なら陽性は確実");
            Assert.AreEqual(R(3, 10), new BayesTest(R(3, 10), R(1, 2), R(1, 2)).AfterPositive, "役に立たない検査では変わらない");
            Assert.Throws<ArgumentOutOfRangeException>(() => new BayesTest(R(3, 2), R(1, 2), R(1, 2)));
        }

        [Test]
        public void 二項分布は_全部の成り行きを足した確率と同じ_平均と分散はnpとnpq()
        {
            foreach (var p in new[] { Ratio.Zero, R(1, 6), R(1, 2), R(7, 10), Ratio.One })
                for (var n = 0; n <= 8; n++)
                {
                    var sum = new Ratio[n + 1];
                    for (var s = 0; s < 1 << n; s++)
                    {
                        var x = Ratio.One; var k = 0;
                        for (var i = 0; i < n; i++) { var hit = (s >> i & 1) != 0; x *= hit ? p : Ratio.One - p; if (hit) k++; }
                        sum[k] += x;
                    }
                    var b = Distribution.Binomial(n, p);
                    for (var k = 0; k <= n; k++) Assert.AreEqual(sum[k], b.Of(k), n + "," + k + "," + p);
                    Assert.AreEqual(n * p, b.Mean);
                    Assert.AreEqual(n * p * (Ratio.One - p), b.Variance);
                }
            Assert.AreEqual(Ratio.One, Distribution.Binomial(30, Ratio.Percent(37)).Between(0, 30));
        }

        [Test]
        public void さいころの平均と分散_2個の和()
        {
            var d = Distribution.Die(6);
            Assert.AreEqual(R(7, 2), d.Mean);
            Assert.AreEqual(R(35, 12), d.Variance);
            var two = d.Plus(d);
            Assert.AreEqual(R(6, 36), two.Of(7));
            Assert.AreEqual(R(1, 36), two.Of(12));
            Assert.AreEqual(Ratio.Zero, two.Of(13));
            Assert.AreEqual(R(35, 6), two.Variance);
            Assert.Throws<ArgumentException>(() => new Distribution(new[] { new KeyValuePair<int, Ratio>(1, R(1, 2)) }));
        }

        // ---- グラフ ----

        private static IEnumerable<SimpleGraph> All(int n)
        {
            var pairs = (from a in Enumerable.Range(0, n) from b in Enumerable.Range(0, a) select (a, b)).ToList();
            for (var s = 0; s < 1 << pairs.Count; s++) yield return new SimpleGraph(n, pairs.Where((e, i) => (s >> i & 1) != 0));
        }

        [Test]
        public void 五頂点までの全部のグラフ_連結_二部_木の個数が知られている値と合う()
        {
            int[] connected = { 1, 1, 4, 38, 728 }, bipartite = { 1, 2, 7, 41, 376 }, trees = { 1, 1, 3, 16, 125 }; // 木は n^(n−2)
            for (var n = 1; n <= 5; n++)
            {
                var all = All(n).ToList();
                Assert.AreEqual(connected[n - 1], all.Count(g => g.Connected), "連結 " + n);
                Assert.AreEqual(bipartite[n - 1], all.Count(g => g.TryTwoColor(out _, out _)), "二部 " + n);
                Assert.AreEqual(trees[n - 1], all.Count(g => g.IsTree), "木 " + n);
            }
        }

        [Test]
        public void 五頂点までの全部のグラフ_理由と道が本当に正しい()
        {
            for (var n = 1; n <= 5; n++)
                foreach (var g in All(n))
                {
                    Assert.AreEqual(2 * g.EdgeCount, g.DegreeSum);
                    Assert.AreEqual(0, g.OddVertices.Count % 2);
                    if (g.TryTwoColor(out var colors, out var cycle)) Assert.IsTrue(g.Edges.All(e => colors[e.a] != colors[e.b]));
                    else
                    {
                        Assert.IsTrue(cycle.Count % 2 == 1 && cycle.Distinct().Count() == cycle.Count);
                        for (var i = 0; i < cycle.Count; i++) Assert.IsTrue(g.Has(cycle[i], cycle[(i + 1) % cycle.Count]));
                    }
                    var trail = g.EulerTrail();
                    Assert.AreEqual(BruteTrail(g), trail != null, "オイラー路");
                    if (trail != null)
                    {
                        var used = trail.Zip(trail.Skip(1), (a, b) => (System.Math.Min(a, b), System.Math.Max(a, b))).ToList();
                        CollectionAssert.AreEquivalent(g.Edges, used);
                        Assert.AreEqual(g.Euler == EulerKind.Circuit, trail[0] == trail.Last());
                    }
                    foreach (var closed in new[] { false, true })
                    {
                        var path = g.HamiltonPath(closed);
                        Assert.AreEqual(BruteHamilton(g, closed), path != null, "ハミルトン");
                        if (path != null) Assert.IsTrue(path.Distinct().Count() == n && path.Zip(path.Skip(1), g.Has).All(x => x) && (!closed || g.Has(path[0], path[n - 1])));
                    }
                    var coloring = g.MinimumColoring();
                    Assert.IsTrue(g.Edges.All(e => coloring[e.a] != coloring[e.b]));
                    Assert.AreEqual(BruteChromatic(g), g.ChromaticNumber);
                }
        }

        private static bool BruteTrail(SimpleGraph g)
        {
            var edges = g.Edges;
            bool Go(int v, int used) => used == (1 << edges.Count) - 1 || Enumerable.Range(0, edges.Count).Any(i => (used >> i & 1) == 0
                && (edges[i].a == v && Go(edges[i].b, used | 1 << i) || edges[i].b == v && Go(edges[i].a, used | 1 << i)));
            // 奇数次数が 3 個以上なら無いことは、別に小さいグラフ（4 頂点まで）で総当たりだけで確かめる
            if (g.VertexCount == 5 && g.OddVertices.Count > 2) return false;
            return Enumerable.Range(0, g.VertexCount).Any(v => Go(v, 0));
        }

        private static IEnumerable<int[]> Orders(int n) => n == 0 ? new[] { new int[0] } : Orders(n - 1).SelectMany(o => Enumerable.Range(0, n).Select(i => o.Take(i).Concat(new[] { n - 1 }).Concat(o.Skip(i)).ToArray()));
        private static readonly int[][][] AllOrders = Enumerable.Range(0, 6).Select(n => Orders(n).ToArray()).ToArray();

        private static bool BruteHamilton(SimpleGraph g, bool closed)
        {
            var n = g.VertexCount;
            if (closed && n < 3) return false;
            return AllOrders[n].Any(o => { for (var i = 1; i < n; i++) if (!g.Has(o[i - 1], o[i])) return false; return !closed || g.Has(o[0], o[n - 1]); });
        }

        private static int BruteChromatic(SimpleGraph g)
        {
            for (var k = 1; ; k++)
            {
                var total = (int)System.Math.Pow(k, g.VertexCount);
                for (var x = 0; x < total; x++)
                {
                    var c = new int[g.VertexCount];
                    for (int i = 0, y = x; i < c.Length; i++, y /= k) c[i] = y % k;
                    if (g.Edges.All(e => c[e.a] != c[e.b])) return k;
                }
            }
        }

        [Test]
        public void 平面グラフ_六頂点の全部で知られている個数と合う()
        {
            // 名前つきの平面グラフの個数（OEIS A066537）：1, 2, 8, 64, 1023, 32071
            int[] known = { 1, 2, 8, 64, 1023, 32071 };
            for (var n = 1; n <= 6; n++) Assert.AreEqual(known[n - 1], All(n).Count(g => g.Planar), n + " 頂点");
        }

        [Test]
        public void 平面グラフ_代表的な例と面の数()
        {
            Assert.IsFalse(SimpleGraph.Complete(5).Planar);
            Assert.IsFalse(SimpleGraph.CompleteBipartite(3, 3).Planar);
            Assert.IsNull(SimpleGraph.Complete(5).Faces);
            Assert.AreEqual(4, SimpleGraph.Complete(4).Faces, "四面体");
            var cube = new SimpleGraph(8, from a in Enumerable.Range(0, 8) from i in Enumerable.Range(0, 3) select (a, a ^ 1 << i));
            Assert.AreEqual(12, cube.EdgeCount);
            Assert.AreEqual(6, cube.Faces, "立方体");
            Assert.IsTrue(cube.TryTwoColor(out _, out _));
            // K3,3 の辺の途中に頂点を 2 つ足したもの（部分として K3,3 をそのままは含まない）
            var subdivided = new SimpleGraph(8, new[] { (0, 6), (6, 3), (0, 4), (0, 5), (1, 3), (1, 4), (1, 5), (2, 3), (2, 7), (7, 4), (2, 5) });
            Assert.IsFalse(subdivided.Planar);
            Assert.AreEqual(1, new SimpleGraph(3, new (int, int)[0]).Faces, "辺が無ければ外側の 1 つだけ");
            Assert.AreEqual(3, new SimpleGraph(6, new[] { (0, 1), (1, 2), (2, 0), (3, 4), (4, 5), (5, 3) }).Faces, "離れた三角形 2 つ");
        }

        [Test]
        public void グラフ_ケーニヒスベルクに当たる形と入力の確かめ()
        {
            Assert.AreEqual(EulerKind.None, SimpleGraph.Complete(4).Euler, "4 頂点とも次数 3");
            Assert.AreEqual(EulerKind.Circuit, SimpleGraph.Complete(5).Euler);
            Assert.AreEqual(EulerKind.None, new SimpleGraph(6, new[] { (0, 1), (1, 2), (2, 0), (3, 4), (4, 5), (5, 3) }).Euler, "次数は全部偶数でも、つながっていない");
            Assert.AreEqual(3, SimpleGraph.Cycle(5).ChromaticNumber);
            Assert.AreEqual(8, SimpleGraph.Complete(8).ChromaticNumber);
            Assert.Throws<ArgumentException>(() => new SimpleGraph(3, new[] { (1, 1) }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SimpleGraph(3, new[] { (0, 3) }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SimpleGraph(9, new (int, int)[0]));
        }

        [Test]
        public void 八頂点の重いグラフでも_すぐ終わる()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var random = new Random(7);
            for (var i = 0; i < 30; i++)
            {
                var g = new SimpleGraph(8, SimpleGraph.Complete(8).Edges.Where(e => random.Next(10) < 3 + i % 6));
                Assert.AreEqual(g.Planar, g.Faces.HasValue);
                if (g.Planar && g.EdgeCount > 0) Assert.LessOrEqual(g.EdgeCount, 18, "平面グラフは E ≤ 3V − 6");
                if (g.Planar) Assert.LessOrEqual(g.ChromaticNumber, 4, "四色定理");
                g.HamiltonPath(true);
            }
            Assert.Less(clock.Elapsed.TotalSeconds, 10.0);
        }
    }
}
