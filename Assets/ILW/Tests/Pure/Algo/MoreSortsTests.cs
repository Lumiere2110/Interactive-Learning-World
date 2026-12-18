using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Algo.Sorting;
using NUnit.Framework;

namespace ILW.Tests.Pure.Algo
{
    /// <summary>
    /// 挿入・マージ・クイックソートのエンジン。期待値はエンジンとは別の方法（標準の並べ替え・転倒数・公式・ここで書いた数え方）で出す。
    /// </summary>
    public class MoreSortsTests
    {
        private static readonly IArrayAlgorithm[] All = { InsertionSort.Instance, MergeSort.Instance, QuickSort.Instance };

        private static IEnumerable<int[]> ManyInputs()
        {
            yield return new int[0];
            yield return new[] { 7 };
            yield return new[] { 5, 1, 4, 2, 8 };
            yield return new[] { 2, 2, 1 };
            yield return new[] { 1, 2, 2 };
            var rng = new SplitMix64(4242);
            for (var t = 0; t < 1500; t++)
            {
                var n = rng.NextInt(0, 16);
                var r = rng.NextInt(1, 20);
                yield return Enumerable.Range(0, n).Select(_ => rng.NextInt(-r, r)).ToArray();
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
        public void 結果は標準の並べ替えと同じで_終わりにはすべて確定()
        {
            foreach (var alg in All)
                foreach (var input in ManyInputs())
                {
                    var t = alg.Run(input, "basic");
                    CollectionAssert.AreEqual(input.OrderBy(x => x).ToArray(), t.Final.Values.ToArray(), alg.Id + " " + string.Join(",", input));
                    Assert.IsTrue(t.Final.FixedFlags.All(f => f));
                }
        }

        [Test]
        public void 記録した各状態は_最初の状態に処理を順に当てたものと一致し_回数も定義どおり()
        {
            foreach (var alg in All)
                foreach (var input in ManyInputs().Take(300))
                {
                    var t = alg.Run(input, "basic");
                    var a = input.ToArray();
                    int cmp = 0, sw = 0, wr = 0;
                    for (var k = 0; k < t.Length; k++)
                    {
                        var e = t.Events[k];
                        switch (e.Kind)
                        {
                            case EventKind.Compare:
                                cmp++;
                                // 比べた相手（挿入ソートは key、ほかは配列の位置 B）との大小
                                var other = e.B >= 0 ? a[e.B] : e.Vars["key"];
                                Assert.AreEqual(System.Math.Sign(a[e.A].CompareTo(other)), e.Result, alg.Id);
                                break;
                            case EventKind.Swap: sw++; (a[e.A], a[e.B]) = (a[e.B], a[e.A]); break;
                            case EventKind.Write: wr++; a[e.A] = e.Result; break;
                        }
                        CollectionAssert.AreEqual(a, t.StatesAfter[k].Values.ToArray(), alg.Id + " 処理 " + k);
                        Assert.AreEqual(new Counters(cmp, sw, wr, k + 1), t.CountersAfter[k]);
                    }
                }
        }

        [Test]
        public void 記録せずに数えた回数と結果は_記録した実行と同じ()
        {
            foreach (var alg in All)
                foreach (var input in ManyInputs())
                {
                    var t = alg.Run(input, "basic");
                    var (c, s, sorted) = alg.Count(input, "basic");
                    Assert.AreEqual(t.Totals.Comparisons, c, alg.Id);
                    Assert.AreEqual(t.Totals.Swaps, s, alg.Id);
                    CollectionAssert.AreEqual(t.Final.Values.ToArray(), sorted);
                }
        }

        [Test]
        public void 挿入ソート_ずらす回数は転倒数で_書き込みは転倒数足すn減1_整列済みはn減1回の比較()
        {
            foreach (var input in ManyInputs())
            {
                var n = input.Length;
                var t = InsertionSort.Instance.Run(input, "basic");
                var shifts = t.Events.Count(e => e.LineId == "shift");
                Assert.AreEqual(Inversions(input), shifts, string.Join(",", input));
                Assert.AreEqual(Inversions(input) + System.Math.Max(0, n - 1), t.Totals.Writes);
            }
            for (var n = 2; n <= 20; n++)
            {
                Assert.AreEqual(n - 1, InsertionSort.Instance.Count(Enumerable.Range(1, n).ToArray(), "basic").comparisons);
                Assert.AreEqual(n * (n - 1) / 2, InsertionSort.Instance.Count(Enumerable.Range(1, n).Reverse().ToArray(), "basic").comparisons);
            }
        }

        [Test]
        public void マージソート_比較は_n掛けるパスの数_以下で_2のべき乗なら書き込みはn掛けるパスの数()
        {
            foreach (var input in ManyInputs())
            {
                var n = input.Length;
                var t = MergeSort.Instance.Run(input, "basic");
                var passes = 0;
                for (var w = 1; w < n; w *= 2) passes++;
                Assert.AreEqual(passes, t.Events.Count(e => e.Kind == EventKind.Pass));
                Assert.LessOrEqual(t.Totals.Comparisons, n * passes);
                if (n > 0 && (n & (n - 1)) == 0) Assert.AreEqual(n * passes, t.Totals.Writes, "n = " + n);
            }
        }

        [Test]
        public void クイックソート_整列済みは最悪のn_n減1_割る2回_ピボットの確定位置には最終の値()
        {
            for (var n = 1; n <= 30; n++)
                Assert.AreEqual(n * (n - 1) / 2, QuickSort.Instance.Count(Enumerable.Range(1, n).ToArray(), "basic").comparisons);
            foreach (var input in ManyInputs().Take(500))
            {
                var t = QuickSort.Instance.Run(input, "basic");
                var sorted = input.OrderBy(x => x).ToArray();
                for (var k = 0; k < t.Length; k++)
                    if (t.Events[k].Kind == EventKind.Fix)
                        Assert.AreEqual(sorted[t.Events[k].A], t.StatesAfter[k][t.Events[k].A], "確定した位置には最終の値");
            }
        }

        [Test]
        public void 安定性_挿入とマージは安定_クイックは1_2_2で安定でない()
        {
            foreach (var input in ManyInputs())
            {
                Assert.IsTrue(Stable(InsertionSort.Instance, input), string.Join(",", input));
                Assert.IsTrue(Stable(MergeSort.Instance, input), string.Join(",", input));
            }
            Assert.IsFalse(Stable(QuickSort.Instance, new[] { 1, 2, 2 }));
        }

        /// <summary>値に元の位置の印を付けて、処理（入れ替え・書き込み）を当て、同じ値の印の順が保たれるか（エンジンとは別に動かす）。</summary>
        public static bool Stable(IArrayAlgorithm alg, int[] input)
        {
            var t = alg.Run(input, "basic");
            var tags = Enumerable.Range(0, input.Length).ToArray();
            int? keyTag = null;
            var buffer = new Dictionary<int, int>(); // マージ：書き込む値の印（b に並べた順）
            var a = input.ToArray();
            var mergeQueue = new Queue<int>();
            foreach (var e in t.Events)
            {
                switch (e.Kind)
                {
                    case EventKind.Swap: (tags[e.A], tags[e.B]) = (tags[e.B], tags[e.A]); (a[e.A], a[e.B]) = (a[e.B], a[e.A]); break;
                    case EventKind.Point when alg == InsertionSort.Instance: keyTag = tags[e.A]; break;
                    case EventKind.Write when alg == InsertionSort.Instance:
                        tags[e.A] = e.B >= 0 ? tags[e.B] : keyTag.Value;
                        a[e.A] = e.Result;
                        break;
                    case EventKind.Point when alg == MergeSort.Instance && e.Name == "lo":
                        // この併合で b に入る順の印を、ここで別に作る（小さい方から、等しければ左から）
                        mergeQueue.Clear();
                        var lo = e.Vars["lo"]; var mid = e.Vars["mid"]; var hi = e.Vars["hi"];
                        int i = lo, j = mid;
                        while (i < mid && j < hi) mergeQueue.Enqueue(a[i] <= a[j] ? i++ : j++);
                        while (i < mid) mergeQueue.Enqueue(i++);
                        while (j < hi) mergeQueue.Enqueue(j++);
                        buffer = mergeQueue.Select((src, idx) => (src, idx)).ToDictionary(x => lo + x.idx, x => tags[x.src]);
                        break;
                    case EventKind.Write when alg == MergeSort.Instance:
                        tags[e.A] = buffer[e.A];
                        a[e.A] = e.Result;
                        break;
                }
            }
            var final = t.Final;
            for (var p = 0; p + 1 < input.Length; p++)
                if (final[p] == final[p + 1] && tags[p] > tags[p + 1]) return false;
            return true;
        }
    }
}
