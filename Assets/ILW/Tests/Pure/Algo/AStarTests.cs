using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Applied;
using ILW.Algo.Core;
using NUnit.Framework;

namespace ILW.Tests.Pure.Algo
{
    /// <summary>A* 探索（第 6 段階③）を確かめるための、エンジンとは別に書いた計算。</summary>
    public static class AStarModels
    {
        public const int W = 8, H = 6;

        /// <summary>キューを使う幅優先探索で、スタートからゴールまでの最少の歩数（道が無ければ −1）。</summary>
        public static int BfsDistance(MapSpec m)
        {
            var dist = new int[W, H];
            for (var x = 0; x < W; x++) for (var y = 0; y < H; y++) dist[x, y] = -1;
            var q = new Queue<(int x, int y)>();
            dist[m.Sx, m.Sy] = 0;
            q.Enqueue((m.Sx, m.Sy));
            while (q.Count > 0)
            {
                var (x, y) = q.Dequeue();
                foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                {
                    if (nx < 0 || nx >= W || ny < 0 || ny >= H || m.Walls[nx, ny] || dist[nx, ny] >= 0) continue;
                    dist[nx, ny] = dist[x, y] + 1;
                    q.Enqueue((nx, ny));
                }
            }
            return dist[m.Gx, m.Gy];
        }

        /// <summary>
        /// 仕様の文のとおりに別に書いた A*：候補を (f, h, y, x) の小さい順に並べて先頭を取り出す。ゴールを取り出したら終わり。
        /// 取り出した順のマス（y * W + x）と、返す値を返す。
        /// </summary>
        public static (List<int> order, int result) Search(MapSpec m, bool astar)
        {
            int Hf(int x, int y) => astar ? System.Math.Abs(x - m.Gx) + System.Math.Abs(y - m.Gy) : 0;
            var g = new Dictionary<(int x, int y), int> { [(m.Sx, m.Sy)] = 0 };
            var open = new HashSet<(int x, int y)> { (m.Sx, m.Sy) };
            var closed = new HashSet<(int x, int y)>();
            var order = new List<int>();
            while (open.Count > 0)
            {
                var c = open.OrderBy(p => g[p] + Hf(p.x, p.y)).ThenBy(p => Hf(p.x, p.y)).ThenBy(p => p.y).ThenBy(p => p.x).First();
                open.Remove(c);
                closed.Add(c);
                order.Add(c.y * W + c.x);
                if (c.x == m.Gx && c.y == m.Gy) return (order, g[c]);
                foreach (var n in new[] { (c.x, c.y - 1), (c.x, c.y + 1), (c.x - 1, c.y), (c.x + 1, c.y) })
                {
                    if (n.Item1 < 0 || n.Item1 >= W || n.Item2 < 0 || n.Item2 >= H || m.Walls[n.Item1, n.Item2] || closed.Contains(n)) continue;
                    if (!g.TryGetValue(n, out var old) || g[c] + 1 < old)
                    {
                        g[n] = g[c] + 1;
                        open.Add(n);
                    }
                }
            }
            return (order, -1);
        }
    }

    public class AStarTests
    {
        private static readonly AStar A = AStar.Instance;

        /// <summary>最後の操作（search）が返した値。</summary>
        private static int Ret(Trace t) => t.Events.Last(e => e.Kind == EventKind.Return).Result;

        private static List<MapSpec> RandomMaps(ulong seed, int count)
        {
            var rng = new SplitMix64(seed);
            return Enumerable.Range(0, count).Select(_ => A.MapOf(A.RandomOps(rng, 0, "astar"))).ToList();
        }

        private static List<int> Taken(Trace t) => t.Events.Where(e => e.LineId == "take").Select(e => e.Vars["by"] * AStar.W + e.Vars["bx"]).ToList();

        [Test]
        public void 乱数の地図で_返す値は幅優先探索の最少の歩数と一致し_調べる順は別に書いたA星と一致する()
        {
            var noPath = 0;
            foreach (var m in RandomMaps(7070, 300))
            {
                var ops = A.OpsOfMap(m, "astar");
                var d = AStarModels.BfsDistance(m);
                if (d < 0) noPath++;
                foreach (var v in A.VariantIds)
                {
                    var t = A.Run(ops, v);
                    var (order, result) = AStarModels.Search(m, v == "astar");
                    Assert.AreEqual(d, Ret(t), v + " " + StructureOps.FormatAll(A, ops));
                    Assert.AreEqual(result, d);
                    CollectionAssert.AreEqual(order, Taken(t), v + " 調べる順 " + StructureOps.FormatAll(A, ops));
                    Assert.AreEqual(order.Count, t.Final.Pointers["count"]);
                }
            }
            Assert.Greater(noPath, 0, "道が無い地図も試す");
        }

        [Test]
        public void 乱数の地図で_調べたマスはどれも_fが最短の歩数以下_経路は壁を通らずに最短の歩数でつながる()
        {
            foreach (var m in RandomMaps(7171, 300))
            {
                var ops = A.OpsOfMap(m, "astar");
                var d = AStarModels.BfsDistance(m);
                foreach (var v in A.VariantIds)
                {
                    var t = A.Run(ops, v);
                    var g = t.Final.List("g");
                    foreach (var c in Taken(t))
                    {
                        int x = c % AStar.W, y = c / AStar.W;
                        var f = g[c] + AStar.Heuristic(v == "astar", x, y, m.Gx, m.Gy);
                        if (d >= 0) Assert.LessOrEqual(f, d, v + "：h は実際の歩数以下なので、f が最短の歩数より大きいマスは調べない");
                    }
                    var path = AStar.Path(t.Final);
                    if (d < 0) { Assert.AreEqual(0, path.Count); continue; }
                    Assert.AreEqual(d + 1, path.Count);
                    Assert.AreEqual(m.Sy * AStar.W + m.Sx, path.Last());
                    for (var k = 0; k + 1 < path.Count; k++)
                    {
                        int a = path[k], b = path[k + 1];
                        Assert.AreEqual(1, System.Math.Abs(a % AStar.W - b % AStar.W) + System.Math.Abs(a / AStar.W - b / AStar.W), "隣のマス");
                        Assert.IsFalse(m.Walls[a % AStar.W, a / AStar.W], "壁を通らない");
                    }
                }
            }
        }

        [Test]
        public void 乱数の地図300個で_A星の調べるマスの合計はh0より少ない()
        {
            int a = 0, z = 0;
            foreach (var m in RandomMaps(7272, 300))
            {
                var ops = A.OpsOfMap(m, "astar");
                a += A.Examined(ops, "astar");
                z += A.Examined(ops, "zero");
            }
            Assert.Less(a, z);
        }

        [Test]
        public void 壁や地図の外など_作れない地図は理由つきで断る()
        {
            int E(int code, int x = 0, int y = 0) => StructureOps.Encode(code, x, y);
            Assert.Throws<InvalidOperationException>(() => A.Run(new[] { E(3, 0, 0) }, "astar"), "スタートに壁");
            Assert.Throws<InvalidOperationException>(() => A.Run(new[] { E(3, 7, 5) }, "astar"), "ゴールに壁");
            Assert.Throws<InvalidOperationException>(() => A.Run(new[] { E(3, 2, 2), E(1, 2, 2) }, "astar"), "壁をスタートに");
            Assert.Throws<InvalidOperationException>(() => A.Run(new[] { E(3, 2, 2), E(3, 2, 2) }, "astar"), "同じ壁");
            Assert.Throws<InvalidOperationException>(() => A.Run(new[] { E(1, 7, 5), E(4) }, "astar"), "スタートとゴールが同じ");
            Assert.Throws<InvalidOperationException>(() => A.Run(new[] { E(3, 8, 0) }, "astar"), "地図の外");
            Assert.Throws<InvalidOperationException>(() => A.Run(new[] { E(2, 0, 6) }, "astar"), "地図の外");
        }

        [Test]
        public void 壁の無い地図で_A星は経路のマスだけを調べ_h0はほぼすべてのマスを調べる()
        {
            var ops = new[] { StructureOps.Encode(4) }; // スタート (0, 0)、ゴール (7, 5)
            Assert.AreEqual(12, Ret(A.Run(ops, "astar")));
            Assert.AreEqual(13, A.Examined(ops, "astar"), "f はどれも 12 で、h の小さい方（ゴールに近い方）を先に調べる");
            Assert.AreEqual(48, A.Examined(ops, "zero"), "歩数 12 のマスはゴールだけなので、ゴールの前にほかの 47 マスを調べる");
        }

        [Test]
        public void 地図の操作の並びと地図は行き来できる()
        {
            foreach (var m in RandomMaps(7373, 50))
            {
                var ops = A.OpsOfMap(m, "zero");
                var back = A.MapOf(ops);
                Assert.AreEqual((m.Sx, m.Sy, m.Gx, m.Gy), (back.Sx, back.Sy, back.Gx, back.Gy));
                CollectionAssert.AreEqual(m.Walls, back.Walls);
                Assert.AreEqual(4, StructureOps.Decode(ops.Last()).code);
            }
        }

        [Test]
        public void 装置の表は_どの処理の時点でも作れ_壁と経路を正しく出す()
        {
            foreach (var m in RandomMaps(7474, 20))
            {
                var ops = A.OpsOfMap(m, "astar");
                foreach (var v in A.VariantIds)
                {
                    var t = A.Run(ops, v);
                    for (var k = 0; k <= t.Length; k++)
                    {
                        var view = A.View(t.StateAt(k), k == 0 ? null : t.EventAt(k), v);
                        Assert.AreEqual(AStar.H, view.Rows);
                        Assert.AreEqual(AStar.W, view.Cols);
                    }
                    var last = A.View(t.Final, t.EventAt(t.Length), v);
                    for (var x = 0; x < AStar.W; x++)
                    for (var y = 0; y < AStar.H; y++)
                        Assert.AreEqual(m.Walls[x, y], last.Cells[y, x] == "壁");
                    var d = Ret(t);
                    var purple = 0;
                    foreach (var r in last.Roles) if (r == GridRole.Pointed) purple++;
                    Assert.AreEqual(d < 0 ? 0 : d + 1, purple, "終わった後の紫のマスは経路だけ");
                    Assert.AreEqual("S", last.Cells[m.Sy, m.Sx].Split('\n')[0]);
                }
            }
        }
    }
}
