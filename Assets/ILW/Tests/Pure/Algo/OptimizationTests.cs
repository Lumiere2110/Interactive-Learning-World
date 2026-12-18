using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Applied;
using ILW.Algo.Core;
using NUnit.Framework;

namespace ILW.Tests.Pure.Algo
{
    /// <summary>最適化研究室（第 6 段階②）を確かめるための、エンジンとは別に書いた計算（すべての組み合わせを試す総当たり）。</summary>
    public static class OptimizationModels
    {
        /// <summary>硬貨ごとの枚数をすべて試して、ちょうど x になる最少の枚数（無ければ −1）。</summary>
        public static int MinCoinsBrute(IReadOnlyList<int> coins, int x)
        {
            var best = int.MaxValue;
            void Go(int k, int left, int used)
            {
                if (k == coins.Count) { if (left == 0) best = System.Math.Min(best, used); return; }
                for (var m = 0; m * coins[k] <= left; m++) Go(k + 1, left - m * coins[k], used + m);
            }
            Go(0, x, 0);
            return best == int.MaxValue ? -1 : best;
        }

        /// <summary>大きい硬貨から払える限り使う（払いきれなければ −1）。</summary>
        public static int LargestFirst(IReadOnlyList<int> coins, int x) => Greedy(coins.OrderByDescending(c => c), x);

        /// <summary>小さい硬貨から払える限り使う（払いきれなければ −1）。</summary>
        public static int SmallestFirst(IReadOnlyList<int> coins, int x) => Greedy(coins.OrderBy(c => c), x);

        private static int Greedy(IEnumerable<int> order, int x)
        {
            var n = 0;
            foreach (var c in order) { n += x / c; x %= c; }
            return x == 0 ? n : -1;
        }

        private static bool Apart((int a, int b) p, (int a, int b) q) => p.b <= q.a || q.b <= p.a;

        /// <summary>重ならない予定の数の最大（すべての部分集合を試す）。</summary>
        public static int MaxIntervals(IReadOnlyList<(int a, int b)> t)
        {
            var best = 0;
            for (var mask = 0; mask < 1 << t.Count; mask++)
            {
                var chosen = Enumerable.Range(0, t.Count).Where(i => (mask >> i & 1) == 1).Select(i => t[i]).ToList();
                var ok = true;
                for (var i = 0; i < chosen.Count && ok; i++)
                    for (var j = i + 1; j < chosen.Count && ok; j++)
                        if (!Apart(chosen[i], chosen[j])) ok = false;
                if (ok) best = System.Math.Max(best, chosen.Count);
            }
            return best;
        }

        /// <summary>予定を並べた順（同じなら番号の小さい順）に見て、選んだどれとも重ならなければ選ぶ。</summary>
        public static int PickInOrder(IReadOnlyList<(int a, int b)> t, Comparison<(int a, int b)> order)
        {
            var idx = Enumerable.Range(0, t.Count).ToList();
            idx.Sort((i, j) => { var c = order(t[i], t[j]); return c != 0 ? c : i.CompareTo(j); });
            var chosen = new List<(int a, int b)>();
            foreach (var i in idx)
                if (chosen.All(c => Apart(c, t[i]))) chosen.Add(t[i]);
            return chosen.Count;
        }

        /// <summary>0/1 ナップサック：すべての部分集合を試した価値の最大。</summary>
        public static int KnapsackBrute(IReadOnlyList<(int w, int v)> items, int cap)
        {
            var best = 0;
            for (var mask = 0; mask < 1 << items.Count; mask++)
            {
                int w = 0, v = 0;
                for (var i = 0; i < items.Count; i++)
                    if ((mask >> i & 1) == 1) { w += items[i].w; v += items[i].v; }
                if (w <= cap) best = System.Math.Max(best, v);
            }
            return best;
        }

        /// <summary>同じ品物を何個でも入れられるときの価値の最大（個数をすべて試す）。</summary>
        public static int UnboundedBrute(IReadOnlyList<(int w, int v)> items, int cap)
        {
            var best = 0;
            void Go(int k, int left, int value)
            {
                if (k == items.Count) { best = System.Math.Max(best, value); return; }
                for (var m = 0; m * items[k].w <= left; m++) Go(k + 1, left - m * items[k].w, value + m * items[k].v);
            }
            Go(0, cap, 0);
            return best;
        }

        /// <summary>品物を並べた順（同じなら番号の小さい順）に見て、入るものを入れた価値の合計。</summary>
        public static int KnapInOrder(IReadOnlyList<(int w, int v)> items, int cap, Comparison<(int w, int v)> order)
        {
            var idx = Enumerable.Range(0, items.Count).ToList();
            idx.Sort((i, j) => { var c = order(items[i], items[j]); return c != 0 ? c : i.CompareTo(j); });
            var total = 0;
            foreach (var i in idx)
                if (items[i].w <= cap) { cap -= items[i].w; total += items[i].v; }
            return total;
        }

        /// <summary>列の並べ方（順列）をすべて作り、どの 2 つも斜めに並ばないものを辞書順に（oneDiagonal なら右下がりの斜めだけ調べる）。</summary>
        public static List<int[]> QueensByPermutations(int n, bool oneDiagonal = false)
        {
            var list = new List<int[]>();
            var perm = Enumerable.Range(0, n).ToArray();
            void Go(int k)
            {
                if (k == n)
                {
                    for (var i = 0; i < n; i++)
                        for (var j = i + 1; j < n; j++)
                            if (perm[j] - perm[i] == j - i || (!oneDiagonal && perm[i] - perm[j] == j - i)) return;
                    list.Add((int[])perm.Clone());
                    return;
                }
                for (var i = k; i < n; i++)
                {
                    (perm[k], perm[i]) = (perm[i], perm[k]);
                    Go(k + 1);
                    (perm[k], perm[i]) = (perm[i], perm[k]);
                }
            }
            Go(0);
            return list.OrderBy(p => string.Concat(p)).ToList();
        }

        public static int Factorial(int n) => n <= 1 ? 1 : n * Factorial(n - 1);
    }

    /// <summary>最適化研究室のエンジン：答え・表・解・例外を、総当たりの計算と突き合わせる。</summary>
    public class OptimizationTests
    {
        private static int E(int code, int a = 0, int b = 0) => StructureOps.Encode(code, a, b);
        private static int Ret(Trace t) => t.Events.Last(e => e.Kind == EventKind.Return).Result;
        private static List<(int, int)> Pairs(IEnumerable<int> ops, int code) =>
            ops.Select(StructureOps.Decode).Where(d => d.code == code).Select(d => (d.a, d.b)).ToList();

        [Test]
        public void 硬貨1_3_4で6を払うと_貪欲法は3枚_動的計画法は2枚()
        {
            var ops = new[] { E(1, 1), E(1, 3), E(1, 4), E(2, 6) };
            Assert.AreEqual(3, Ret(Greedy.Instance.Run(ops, "coin")));
            var dp = DynamicProgramming.Instance.Run(ops, "coin");
            Assert.AreEqual(2, Ret(dp));
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 1, 1, 2, 2 }, dp.Final.List("dp").Take(7));
        }

        [Test]
        public void 乱数の硬貨で_貪欲法は大きい順の計算と_動的計画法は総当たりの最少と一致する()
        {
            var rng = new SplitMix64(9090);
            var greedyWorse = 0;
            for (var t = 0; t < 400; t++)
            {
                var ops = Greedy.Instance.RandomOps(rng, 0, "coin");
                var coins = ops.Select(StructureOps.Decode).Where(d => d.code == 1).Select(d => d.a).ToList();
                var x = StructureOps.Decode(ops.Last()).a;
                var g = Ret(Greedy.Instance.Run(ops, "coin"));
                var d = Ret(DynamicProgramming.Instance.Run(ops, "coin"));
                Assert.AreEqual(OptimizationModels.LargestFirst(coins, x), g, string.Join(",", coins) + " x=" + x);
                Assert.AreEqual(OptimizationModels.MinCoinsBrute(coins, x), d, string.Join(",", coins) + " x=" + x);
                Assert.AreEqual(d, OptimizationBase.MinCoins(coins, x));
                Assert.AreEqual(g, OptimizationBase.GreedyCoins(coins, x));
                if (d >= 0) Assert.IsTrue(g < 0 || g >= d, "貪欲法が最少より少なくなることは無い");
                if (g != d) greedyWorse++;
            }
            Assert.Greater(greedyWorse, 0, "乱数の中に、貪欲法が最少にならない例がある");
        }

        [Test]
        public void 乱数の予定で_早く終わる順の貪欲法は総当たりの最大と一致し_選んだ予定は重ならない()
        {
            var rng = new SplitMix64(9191);
            for (var t = 0; t < 400; t++)
            {
                var ops = Greedy.Instance.RandomOps(rng, 0, "interval");
                var tasks = Pairs(ops, 3);
                var tr = Greedy.Instance.Run(ops, "interval");
                Assert.AreEqual(OptimizationModels.MaxIntervals(tasks), Ret(tr));
                var picks = tr.Final.List("pick").Take(Ret(tr)).Select(i => tasks[i]).ToList();
                for (var i = 0; i + 1 < picks.Count; i++) Assert.LessOrEqual(picks[i].Item2, picks[i + 1].Item1, "選んだ順に、前の予定の終わり ≦ 次の予定の始まり");
            }
        }

        [Test]
        public void 乱数の品物で_ナップサックは総当たりの最大と一致し_さかのぼった品物で答えになる()
        {
            var rng = new SplitMix64(9292);
            for (var t = 0; t < 400; t++)
            {
                var ops = DynamicProgramming.Instance.RandomOps(rng, 0, "knap");
                var items = Pairs(ops, 3);
                var cap = StructureOps.Decode(ops.Last()).a;
                var tr = DynamicProgramming.Instance.Run(ops, "knap");
                var best = OptimizationModels.KnapsackBrute(items, cap);
                Assert.AreEqual(best, Ret(tr));
                Assert.AreEqual(best, DynamicProgramming.Knapsack(items, cap));
                var chosen = DynamicProgramming.Chosen(items, tr.Final.List("dp"), cap);
                Assert.AreEqual(chosen.Count, chosen.Distinct().Count());
                Assert.LessOrEqual(chosen.Sum(k => items[k - 1].Item1), cap);
                Assert.AreEqual(best, chosen.Sum(k => items[k - 1].Item2));
            }
        }

        [Test]
        public void Nクイーンの解の数と解の並びは_順列の総当たりと一致する()
        {
            for (var n = 1; n <= Queens.MaxN; n++)
            {
                var tr = Queens.Instance.Run(new[] { E(1, n) }, "all");
                var model = OptimizationModels.QueensByPermutations(n);
                Assert.AreEqual(model.Count, Ret(tr), "n = " + n);
                Assert.AreEqual(Queens.KnownCounts[n], model.Count, "n = " + n);
                var sols = tr.Final.List("sol").Take(model.Count).Select(c => Queens.Cols(c, n)).ToList();
                CollectionAssert.AreEqual(model.Select(p => "(" + string.Join(", ", p) + ")"), sols, "見つける順は、列の小さい順（辞書順）");
            }
        }

        [Test]
        public void Nクイーンの呼び出しは_置くたびに1段深くなり_戻ると浅くなる()
        {
            var tr = Queens.Instance.Run(new[] { E(1, 5) }, "all");
            var depth = 0;
            foreach (var e in tr.Events)
            {
                if (e.Kind == EventKind.Call) depth++;
                else if (e.Kind == EventKind.Leave) depth--;
                Assert.GreaterOrEqual(depth, 0);
                Assert.LessOrEqual(depth, 6, "呼び出しの深さは n + 1 まで");
            }
            Assert.AreEqual(0, depth);
            Assert.AreEqual(tr.Events.Count(e => e.LineId == "put") + 1, tr.Events.Count(e => e.Kind == EventKind.Call), "置いた回数 + 最初の place(0)");
        }

        [Test]
        public void 書き方に無い操作_小さい順でない硬貨_範囲の外の値は例外()
        {
            Assert.Throws<ArgumentException>(() => Greedy.Instance.Run(new[] { E(3, 0, 2) }, "coin"));
            Assert.Throws<ArgumentException>(() => DynamicProgramming.Instance.Run(new[] { E(1, 2) }, "knap"));
            Assert.Throws<ArgumentException>(() => Greedy.Instance.Run(new[] { E(1, 2) }, "none"));
            Assert.Throws<InvalidOperationException>(() => Greedy.Instance.Run(new[] { E(1, 3), E(1, 3) }, "coin"));
            Assert.Throws<InvalidOperationException>(() => Greedy.Instance.Run(new[] { E(1, 1), E(1, 2), E(1, 3), E(1, 4), E(1, 5) }, "coin"));
            Assert.Throws<InvalidOperationException>(() => Greedy.Instance.Run(new[] { E(1, 21) }, "coin"));
            Assert.Throws<InvalidOperationException>(() => DynamicProgramming.Instance.Run(new[] { E(2, 3) }, "coin"));
            Assert.Throws<InvalidOperationException>(() => DynamicProgramming.Instance.Run(new[] { E(1, 1), E(2, 21) }, "coin"));
            Assert.Throws<InvalidOperationException>(() => Greedy.Instance.Run(new[] { E(3, 4, 4) }, "interval"));
            Assert.Throws<InvalidOperationException>(() => Greedy.Instance.Run(new[] { E(3, 3, 13) }, "interval"));
            Assert.Throws<InvalidOperationException>(() => DynamicProgramming.Instance.Run(new[] { E(3, 7, 1) }, "knap"));
            Assert.Throws<InvalidOperationException>(() => DynamicProgramming.Instance.Run(new[] { E(3, 1, 31) }, "knap"));
            Assert.Throws<InvalidOperationException>(() => DynamicProgramming.Instance.Run(new[] { E(3, 1, 1), E(4, 11) }, "knap"));
            Assert.Throws<InvalidOperationException>(() => Queens.Instance.Run(new[] { E(1, 0) }, "all"));
            Assert.Throws<InvalidOperationException>(() => Queens.Instance.Run(new[] { E(1, 7) }, "all"));
        }

        [Test]
        public void 表はどの処理でも作れて_大きさと役割はそろい_問題の文に波かっこは無い()
        {
            var rng = new SplitMix64(9393);
            foreach (IGridAlgorithm g in new IGridAlgorithm[] { Greedy.Instance, DynamicProgramming.Instance, Queens.Instance })
                foreach (var v in g.VariantIds)
                    for (var t = 0; t < 30; t++)
                    {
                        var ops = g.RandomOps(rng, 0, v);
                        var tr = g.Run(ops, v);
                        Assert.IsFalse(g.ProblemText(ops, v).Contains("{"));
                        for (var k = 0; k <= tr.Length; k++)
                        {
                            var view = g.View(tr.StateAt(k), tr.EventAt(k), v);
                            Assert.AreEqual(view.Rows, view.Cells.GetLength(0));
                            Assert.AreEqual(view.Cols, view.Cells.GetLength(1));
                            Assert.AreEqual(view.Rows, view.RowLabels.Length);
                            Assert.AreEqual(view.Cols, view.ColLabels.Length);
                            Assert.IsTrue(view.Rows >= 1 && view.Cols >= 1);
                        }
                        CollectionAssert.AreEqual(ops, g.OpsOf(g.ParamsOf(ops, v), v), g.Id + " " + v + "：値の欄と操作の並びは行き来できる");
                    }
        }

        [Test]
        public void 値の欄は範囲の中で_操作の並びにすると実行できる()
        {
            foreach (IGridAlgorithm g in new IGridAlgorithm[] { Greedy.Instance, DynamicProgramming.Instance, Queens.Instance })
                foreach (var v in g.VariantIds)
                {
                    var ps = g.Params(v);
                    var values = ps.Select(p => p.Name == "count" ? p.Max : p.Min).ToArray();
                    // 硬貨は小さい順に足すので、欄の最小の値ではなく 1, 2, 3, 4 にする
                    for (var k = 0; k < ps.Count; k++) if (ps[k].Item >= 0 && ps[k].Name == "値") values[k] = ps[k].Item + 1;
                    for (var k = 0; k < ps.Count; k++) if (ps[k].Name == "終了") values[k] = values[k - 1] + 1;
                    Assert.DoesNotThrow(() => g.Run(g.OpsOf(values, v), v), g.Id + " " + v);
                }
        }
    }
}
