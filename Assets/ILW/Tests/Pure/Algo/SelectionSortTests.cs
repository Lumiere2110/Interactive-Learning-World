using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Algo.Sorting;
using NUnit.Framework;

namespace ILW.Tests.Pure.Algo
{
    /// <summary>選択ソートのエンジン。期待値はエンジンとは別の方法（標準の並べ替え・公式・ここで書いた最小の探し方）で出す。</summary>
    public class SelectionSortTests
    {
        private static readonly SelectionSort A = SelectionSort.Instance;

        private static IEnumerable<int[]> ManyInputs()
        {
            yield return new int[0];
            yield return new[] { 7 };
            yield return new[] { 5, 1, 4, 2, 8 };
            yield return new[] { 2, 2, 1 };
            yield return new[] { 3, 3, 3 };
            var rng = new SplitMix64(777);
            for (var t = 0; t < 2000; t++)
            {
                var n = rng.NextInt(0, 14);
                var r = rng.NextInt(1, 20);
                yield return Enumerable.Range(0, n).Select(_ => rng.NextInt(-r, r)).ToArray();
            }
        }

        [Test]
        public void 結果は標準の並べ替えと同じ()
        {
            foreach (var input in ManyInputs())
            {
                var t = A.Run(input, "basic");
                CollectionAssert.AreEqual(input.OrderBy(x => x).ToArray(), t.Final.Values.ToArray(), string.Join(",", input));
                Assert.IsTrue(t.Final.FixedFlags.All(f => f));
            }
        }

        [Test]
        public void 記録した各状態は_最初の状態に処理を順に当てたものと一致し_最小の候補の位置も合う()
        {
            foreach (var input in ManyInputs().Take(300))
            {
                var t = A.Run(input, "basic");
                var a = input.ToArray();
                int? min = null;
                for (var k = 0; k < t.Length; k++)
                {
                    var e = t.Events[k];
                    switch (e.Kind)
                    {
                        case EventKind.Point: min = e.A; break;
                        case EventKind.Compare:
                            Assert.AreEqual(min, e.B, "比べる相手は今の最小の候補");
                            Assert.AreEqual(System.Math.Sign(a[e.A].CompareTo(a[e.B])), e.Result);
                            break;
                        case EventKind.Swap: (a[e.A], a[e.B]) = (a[e.B], a[e.A]); break;
                    }
                    CollectionAssert.AreEqual(a, t.StatesAfter[k].Values.ToArray());
                    if (min.HasValue && e.Kind != EventKind.Done) Assert.AreEqual(min.Value, t.StatesAfter[k].Pointers[SelectionSort.PointerMin]);
                }
            }
        }

        [Test]
        public void 比較はいつも_n_n減1_割る2回で_入れ替えは多くても_n減1回()
        {
            foreach (var input in ManyInputs())
            {
                var n = input.Length;
                var t = A.Run(input, "basic");
                Assert.AreEqual(n * (n - 1) / 2, t.Totals.Comparisons);
                Assert.LessOrEqual(t.Totals.Swaps, System.Math.Max(0, n - 1));
            }
        }

        [Test]
        public void i回目のパスの後_a_iには残りの最小の値が入り確定する()
        {
            foreach (var input in ManyInputs().Take(500))
            {
                var t = A.Run(input, "basic");
                var sorted = input.OrderBy(x => x).ToArray();
                for (var k = 0; k < t.Length; k++)
                {
                    if (t.Events[k].Kind != EventKind.Fix) continue;
                    var i = t.Events[k].A;
                    var s = t.StatesAfter[k];
                    CollectionAssert.AreEqual(sorted.Take(i + 1).ToArray(), s.Values.Take(i + 1).ToArray(), "左から i+1 個は最終結果と同じ");
                    Assert.IsTrue(s.IsFixed(i));
                }
            }
        }

        [Test]
        public void 回転した入力で入れ替えはn減1回_逆順の100個では50回_整列済みでは0回()
        {
            for (var n = 2; n <= 30; n++)
            {
                var rotated = Enumerable.Range(2, n - 1).Concat(new[] { 1 }).ToArray();
                Assert.AreEqual(n - 1, A.Count(rotated, "basic").swaps, "n = " + n);
                Assert.AreEqual(0, A.Count(Enumerable.Range(1, n).ToArray(), "basic").swaps);
            }
            Assert.AreEqual(50, A.Count(Enumerable.Range(1, 100).Reverse().ToArray(), "basic").swaps);
        }

        [Test]
        public void 安定ではない例_2_2_1()
        {
            var t = A.Run(new[] { 2, 2, 1 }, "basic");
            var origin = new[] { 0, 1, 2 };
            foreach (var e in t.Events.Where(e => e.Kind == EventKind.Swap)) (origin[e.A], origin[e.B]) = (origin[e.B], origin[e.A]);
            CollectionAssert.AreEqual(new[] { 1, 2, 2 }, t.Final.Values.ToArray());
            Assert.Greater(origin[1], origin[2], "2 つの 2 の順番が逆になる（元の 0 番目が後ろ）");
        }

        [Test]
        public void 記録せずに数えた回数と結果は_記録した実行と同じ()
        {
            foreach (var input in ManyInputs())
            {
                var t = A.Run(input, "basic");
                var (c, s, sorted) = A.Count(input, "basic");
                Assert.AreEqual(t.Totals.Comparisons, c);
                Assert.AreEqual(t.Totals.Swaps, s);
                CollectionAssert.AreEqual(t.Final.Values.ToArray(), sorted);
            }
        }

        [Test]
        public void 知らない変種は例外()
        {
            Assert.Throws<System.ArgumentException>(() => A.Run(new[] { 1 }, "early"));
        }
    }
}
