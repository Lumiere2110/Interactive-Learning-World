using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Basics;
using ILW.Algo.Core;
using ILW.Algo.Searching;
using NUnit.Framework;

namespace ILW.Tests.Pure.Algo
{
    /// <summary>第 1 段階（条件分岐・繰り返し・線形探索・二分探索）のエンジン。期待値はエンジンとは別の方法で出す。</summary>
    public class StageOneTests
    {
        private static IEnumerable<int[]> ManyInputs(bool sorted)
        {
            yield return new int[0];
            yield return new[] { 7 };
            yield return new[] { 2, 2, 2, 5 };
            var rng = new SplitMix64(31337);
            for (var t = 0; t < 1500; t++)
            {
                var n = rng.NextInt(0, 16);
                var a = Enumerable.Range(0, n).Select(_ => rng.NextInt(1, 99)).ToArray();
                yield return sorted ? a.OrderBy(v => v).ToArray() : a;
            }
        }

        private static IEnumerable<int> Targets(int[] a)
        {
            foreach (var v in a.Distinct()) yield return v;
            yield return 0;
            yield return 100;
            yield return 50;
        }

        [Test]
        public void 条件分岐_80以上は3_60以上は2_それ以外は1_比較は80以上なら1回それ以外は2回()
        {
            foreach (var input in ManyInputs(false))
            {
                var t = BranchProgram.Instance.Run(input, "basic");
                CollectionAssert.AreEqual(input.Select(v => v >= 80 ? 3 : v >= 60 ? 2 : 1).ToArray(), t.Final.Values.ToArray());
                Assert.AreEqual(input.Sum(v => v >= 80 ? 1 : 2), t.Totals.Comparisons);
                Assert.AreEqual(input.Length, t.Totals.Writes);
                Assert.AreEqual(t.Totals.Comparisons, BranchProgram.Instance.Count(input, "basic").comparisons);
            }
            // 境目
            CollectionAssert.AreEqual(new[] { 1, 2, 2, 3 }, BranchProgram.Instance.Run(new[] { 59, 60, 79, 80 }, "basic").Final.Values.ToArray());
        }

        [Test]
        public void 繰り返し_合計を返し_条件はn足す1回_足し算はn回_配列は変えない()
        {
            foreach (var input in ManyInputs(false))
            {
                var t = LoopProgram.Instance.Run(input, "basic");
                Assert.AreEqual(input.Sum(), t.ReturnValue());
                Assert.AreEqual(input.Length + 1, t.Events.Count(e => e.LineId == "loop"));
                Assert.AreEqual(input.Length, t.Events.Count(e => e.LineId == "add"));
                CollectionAssert.AreEqual(input, t.Final.Values.ToArray());
                Assert.AreEqual(0, t.Totals.Comparisons, "添字の比較は数えない");
            }
        }

        [Test]
        public void 線形探索_最初に等しい位置を返し_比較は位置足す1回_無ければn回で_負の1()
        {
            foreach (var input in ManyInputs(false))
                foreach (var x in Targets(input))
                {
                    var t = LinearSearch.Instance.Run(input, "basic", x);
                    var expected = Array.IndexOf(input, x);
                    Assert.AreEqual(expected, t.ReturnValue(), string.Join(",", input) + " x=" + x);
                    Assert.AreEqual(expected >= 0 ? expected + 1 : input.Length, t.Totals.Comparisons);
                    Assert.AreEqual(t.Totals.Comparisons, LinearSearch.Instance.Count(input, "basic", x).comparisons);
                }
        }

        [Test]
        public void 二分探索_見つかれば等しい位置_無ければ負の1_絞り込みは多くても_log2nの切り捨て足す1回()
        {
            foreach (var input in ManyInputs(true))
                foreach (var x in Targets(input))
                {
                    var t = BinarySearch.Instance.Run(input, "basic", x);
                    var r = t.ReturnValue().Value;
                    if (input.Contains(x)) Assert.AreEqual(x, input[r], string.Join(",", input) + " x=" + x);
                    else Assert.AreEqual(-1, r);
                    var steps = t.Events.Count(e => e.LineId == "mid");
                    var bound = input.Length == 0 ? 0 : (int)System.Math.Floor(System.Math.Log(input.Length, 2) + 1e-9) + 1;
                    Assert.LessOrEqual(steps, bound, "n = " + input.Length);
                    Assert.AreEqual(t.Totals.Comparisons, BinarySearch.Instance.Count(input, "basic", x).comparisons);
                    // 見つからないとき、終わったときの lo は「x より小さい値の数」（問題の理由に書いていること）
                    if (r < 0)
                    {
                        var last = t.Events.Last(e => e.LineId == "loop");
                        Assert.AreEqual(input.Count(v => v < x), last.Vars["lo"]);
                    }
                    // 探す範囲は記録され、見つからずに終わると空になる
                    if (r < 0 && input.Length > 0) Assert.IsTrue(t.Final.Range.Value.hi < t.Final.Range.Value.lo);
                }
        }

        [Test]
        public void 二分探索_並んでいない入力は理由つきで受け付けない()
        {
            var e = Assert.Throws<ArgumentException>(() => BinarySearch.Instance.Run(new[] { 3, 1, 2 }, "basic", 1));
            StringAssert.Contains("小さい順", e.Message);
        }

        [Test]
        public void 線形探索の範囲は_まだ調べていない部分()
        {
            var t = LinearSearch.Instance.Run(new[] { 5, 1, 4 }, "basic", 9);
            var ranges = t.StatesAfter.Where((s, k) => t.Events[k].LineId == "loop").Select(s => s.Range.Value).ToList();
            CollectionAssert.AreEqual(new[] { (0, 2), (1, 2), (2, 2), (3, 2) }, ranges);
        }
    }
}
