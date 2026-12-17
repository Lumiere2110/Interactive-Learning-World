using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Algo.Sorting;
using NUnit.Framework;

namespace ILW.Tests.Pure.Algo
{
    /// <summary>
    /// バブルソートのエンジン（設計書 §4.7）。期待値はエンジンとは別の方法（標準の並べ替え・転倒数の数え上げ・公式）で出す。
    /// </summary>
    public class BubbleSortTests
    {
        private static readonly BubbleVariant[] Both = { BubbleVariant.Basic, BubbleVariant.EarlyExit };

        /// <summary>決まった種で作る多数の入力（長さ 0〜14、同じ値・負の値も含む）。</summary>
        private static IEnumerable<int[]> ManyInputs()
        {
            yield return new int[0];
            yield return new[] { 7 };
            yield return new[] { 5, 1, 4, 2, 8 };
            yield return new[] { 3, 3, 3 };
            yield return new[] { -2, 5, -9, 0, 5 };
            var rng = new SplitMix64(12345);
            for (var t = 0; t < 2000; t++)
            {
                var n = rng.NextInt(0, 14);
                var range = rng.NextInt(1, 20);
                yield return Enumerable.Range(0, n).Select(_ => rng.NextInt(-range, range)).ToArray();
            }
        }

        private static int Inversions(IReadOnlyList<int> a)
        {
            var c = 0;
            for (var x = 0; x < a.Count; x++)
                for (var y = x + 1; y < a.Count; y++)
                    if (a[x] > a[y]) c++;
            return c;
        }

        [Test]
        public void 結果は標準の並べ替えと同じで_値の組は変わらない()
        {
            foreach (var v in Both)
                foreach (var input in ManyInputs())
                {
                    var t = BubbleSort.Run(input, v);
                    CollectionAssert.AreEqual(input.OrderBy(x => x).ToArray(), t.Final.Values.ToArray(), v + " " + string.Join(",", input));
                    Assert.IsTrue(t.Final.FixedFlags.All(f => f), "終わりにはすべて確定");
                }
        }

        [Test]
        public void 記録した各状態は_最初の状態に処理を順に当てたものと一致する()
        {
            foreach (var v in Both)
                foreach (var input in ManyInputs().Take(300))
                {
                    var t = BubbleSort.Run(input, v);
                    // エンジンと別に、ここで配列を動かしてみる
                    var a = input.ToArray();
                    for (var k = 0; k < t.Length; k++)
                    {
                        var e = t.Events[k];
                        if (e.Kind == EventKind.Compare)
                            Assert.AreEqual(System.Math.Sign(a[e.A].CompareTo(a[e.B])), e.Result, "比較の結果は、その時点の値どうしの大小");
                        if (e.Kind == EventKind.Swap) (a[e.A], a[e.B]) = (a[e.B], a[e.A]);
                        CollectionAssert.AreEqual(a, t.StatesAfter[k].Values.ToArray());
                        Assert.AreEqual(t.Events.Take(k + 1).Count(x => x.Kind == EventKind.Compare), t.CountersAfter[k].Comparisons);
                        Assert.AreEqual(t.Events.Take(k + 1).Count(x => x.Kind == EventKind.Swap), t.CountersAfter[k].Swaps);
                    }
                }
        }

        [Test]
        public void 交換は左が大きいときだけ_交換の回数は転倒数と等しい()
        {
            foreach (var v in Both)
                foreach (var input in ManyInputs())
                {
                    var t = BubbleSort.Run(input, v);
                    for (var k = 0; k < t.Length; k++)
                    {
                        if (t.Events[k].Kind != EventKind.Compare) continue;
                        var swapNext = k + 1 < t.Length && t.Events[k + 1].Kind == EventKind.Swap;
                        Assert.AreEqual(t.Events[k].Result > 0, swapNext, "左が大きいとき、そのときだけ次に交換");
                    }
                    Assert.AreEqual(Inversions(input), t.Totals.Swaps, string.Join(",", input));
                }
        }

        [Test]
        public void 基本形の比較の回数はいつも_n_n減1_割る2()
        {
            foreach (var input in ManyInputs())
            {
                var n = input.Length;
                Assert.AreEqual(n * (n - 1) / 2, BubbleSort.Run(input, BubbleVariant.Basic).Totals.Comparisons, string.Join(",", input));
            }
        }

        [Test]
        public void 途中で終わる形は_整列済みならn減1回の比較で終わり_逆順なら基本形と同じ()
        {
            for (var n = 2; n <= 20; n++)
            {
                var sorted = Enumerable.Range(1, n).ToArray();
                var t = BubbleSort.Run(sorted, BubbleVariant.EarlyExit);
                Assert.AreEqual(n - 1, t.Totals.Comparisons);
                Assert.AreEqual(0, t.Totals.Swaps);
                Assert.AreEqual(1, t.Events.Count(e => e.Kind == EventKind.Pass), "1回だけまわる");
                var reversed = sorted.Reverse().ToArray();
                Assert.AreEqual(n * (n - 1) / 2, BubbleSort.Run(reversed, BubbleVariant.EarlyExit).Totals.Comparisons);
                Assert.AreEqual(n * (n - 1) / 2, BubbleSort.Run(reversed, BubbleVariant.EarlyExit).Totals.Swaps);
            }
        }

        [Test]
        public void 途中で終わる形の比較は基本形より多くならない()
        {
            foreach (var input in ManyInputs())
                Assert.LessOrEqual(BubbleSort.Run(input, BubbleVariant.EarlyExit).Totals.Comparisons,
                    BubbleSort.Run(input, BubbleVariant.Basic).Totals.Comparisons);
        }

        [Test]
        public void 安定_同じ値の順番は変わらない()
        {
            foreach (var input in ManyInputs())
            {
                var t = BubbleSort.Run(input, BubbleVariant.Basic);
                var origin = Enumerable.Range(0, input.Length).ToArray(); // 各位置の値が、もとは何番目だったか
                foreach (var e in t.Events.Where(e => e.Kind == EventKind.Swap)) (origin[e.A], origin[e.B]) = (origin[e.B], origin[e.A]);
                for (var p = 0; p + 1 < input.Length; p++)
                    if (t.Final[p] == t.Final[p + 1]) Assert.Less(origin[p], origin[p + 1], "同じ値は、もとの順");
            }
        }

        [Test]
        public void 各回の後_末尾から確定した位置には残りの最大が入っている()
        {
            foreach (var input in ManyInputs().Take(500))
            {
                var t = BubbleSort.Run(input, BubbleVariant.Basic);
                for (var k = 0; k < t.Length; k++)
                {
                    if (t.Events[k].Kind != EventKind.Fix) continue;
                    var s = t.StatesAfter[k];
                    var p = t.Events[k].A;
                    for (var q = 0; q < p; q++) Assert.LessOrEqual(s[q], s[p], "確定した位置より前の値はそれ以下");
                    CollectionAssert.AreEqual(input.OrderBy(x => x).Skip(p).ToArray(), s.Values.Skip(p).ToArray(), "確定した部分は最終結果と同じ");
                }
            }
        }

        [Test]
        public void 記録せずに数えた回数と結果は_記録した実行と同じ()
        {
            foreach (var v in Both)
                foreach (var input in ManyInputs())
                {
                    var t = BubbleSort.Run(input, v);
                    var (c, s, sorted) = BubbleSort.Count(input, v);
                    Assert.AreEqual(t.Totals.Comparisons, c);
                    Assert.AreEqual(t.Totals.Swaps, s);
                    CollectionAssert.AreEqual(t.Final.Values.ToArray(), sorted);
                }
        }

        [Test]
        public void 逆順の1000個を基本形で並べると比較は499500回()
        {
            var reversed = Enumerable.Range(1, 1000).Reverse().ToArray();
            var (c, s, _) = BubbleSort.Count(reversed, BubbleVariant.Basic);
            Assert.AreEqual(499500, c);
            Assert.AreEqual(499500, s);
        }

        [Test]
        public void 処理には決まった行の印と変数が付く()
        {
            var t = BubbleSort.Run(new[] { 3, 1, 2 }, BubbleVariant.EarlyExit);
            foreach (var e in t.Events)
            {
                switch (e.Kind)
                {
                    case EventKind.Pass: Assert.AreEqual("pass", e.LineId); CollectionAssert.AreEquivalent(new[] { "i" }, e.Vars.Keys); break;
                    case EventKind.Compare: Assert.AreEqual("cmp", e.LineId); CollectionAssert.AreEquivalent(new[] { "i", "j" }, e.Vars.Keys); break;
                    case EventKind.Swap: Assert.AreEqual("swap", e.LineId); Assert.AreEqual(e.A, e.Vars["j"]); break;
                    case EventKind.CheckSwapped: Assert.AreEqual("stop", e.LineId); break;
                    default: Assert.IsNull(e.LineId, "確定・終わりはコードの行に対応しない"); break;
                }
            }
        }
    }

    public class TracePlayerTests
    {
        private static Trace T() => BubbleSort.Run(new[] { 5, 1, 4, 2, 8 }, BubbleVariant.Basic);

        [Test]
        public void 進む_戻る_飛ぶ_リセットで位置と状態が合う()
        {
            var p = new TracePlayer(T());
            var moves = new List<(int, int)>();
            p.Moved += (a, b) => moves.Add((a, b));
            Assert.AreEqual(0, p.Position);
            Assert.AreSame(p.Trace.Initial, p.State);
            Assert.IsFalse(p.StepBack(), "最初より前には戻れない");
            Assert.IsTrue(p.StepForward());
            Assert.AreEqual(EventKind.Pass, p.LastEvent.Kind);
            p.StepForward(); p.StepForward();
            Assert.AreEqual(3, p.Position);
            Assert.AreSame(p.Trace.StatesAfter[2], p.State);
            p.StepBack();
            Assert.AreSame(p.Trace.StatesAfter[1], p.State, "戻ると1つ前の記録した状態（逆の計算はしない）");
            p.JumpTo(1000);
            Assert.AreEqual(p.Trace.Length, p.Position);
            Assert.IsTrue(p.AtEnd);
            Assert.IsFalse(p.StepForward());
            p.Reset();
            Assert.AreEqual(0, p.Position);
            CollectionAssert.AreEqual(new[] { (0, 1), (1, 2), (2, 3), (3, 2), (2, p.Trace.Length), (p.Trace.Length, 0) }, moves);
        }

        [Test]
        public void 再生は速さに応じて進み_終わりで止まる()
        {
            var p = new TracePlayer(T());
            p.Play();
            p.Tick(TracePlayer.BaseInterval * 2.5f);
            Assert.AreEqual(2, p.Position, "速さ 1 なら 2.5 間隔で 2 つ");
            p.SetSpeed(2f);
            p.Tick(TracePlayer.BaseInterval);
            // 前の残り 0.5 間隔（0.4 秒）＋ 0.8 秒 ＝ 1.2 秒。速さ 2 の間隔は 0.4 秒なので 3 つ進む
            Assert.AreEqual(5, p.Position);
            p.Pause();
            p.Tick(100f);
            Assert.AreEqual(5, p.Position, "一時停止中は進まない");
            p.Play();
            p.Tick(1000f);
            Assert.IsTrue(p.AtEnd);
            Assert.IsFalse(p.IsPlaying, "終わりで止まる");
            p.SetSpeed(100f);
            Assert.AreEqual(TracePlayer.MaxSpeed, p.Speed);
            p.SetSpeed(0f);
            Assert.AreEqual(TracePlayer.MinSpeed, p.Speed);
        }

        [Test]
        public void 同じ種なら同じ入力()
        {
            foreach (InputKind k in Enum.GetValues(typeof(InputKind)))
            {
                CollectionAssert.AreEqual(ArrayInputs.Make(k, 12, 7), ArrayInputs.Make(k, 12, 7));
                Assert.IsTrue(ArrayInputs.Make(k, 12, 7).All(v => v >= ArrayInputs.MinValue && v <= ArrayInputs.MaxValue));
            }
            var s = ArrayInputs.Make(InputKind.Sorted, 16, 3);
            CollectionAssert.IsOrdered(s);
            Assert.AreEqual(16, s.Distinct().Count(), "整列済みは違う値");
            CollectionAssert.IsOrdered(ArrayInputs.Make(InputKind.Reversed, 16, 3).Reverse());
            Assert.LessOrEqual(ArrayInputs.Make(InputKind.FewUnique, 16, 3).Distinct().Count(), 4);
        }
    }
}
