using System;
using System.Linq;
using ILW.Algo.Core;
using ILW.Algo.Sorting;
using NUnit.Framework;

namespace ILW.Tests.Pure.Algo
{
    public sealed class BubbleOriginTraceTests
    {
        [TestCase(BubbleVariant.Basic)]
        [TestCase(BubbleVariant.EarlyExit)]
        public void 同じ値の識別情報を全再生位置で正しく追跡する(BubbleVariant variant)
        {
            var inputs = new[] { new[] { 2,1,2,1 }, new[] { -1,-2,-1,-2,0 }, new[] { 4,4,4 }, new int[0], new[] { 7 } };
            foreach (var input in inputs)
            {
                var trace = BubbleSort.Run(input, variant);
                var origins = new BubbleOriginTrace(trace);
                var player = new TracePlayer(trace);
                while (true)
                {
                    var pairs = origins.ElementsAt(player.Position);
                    CollectionAssert.AreEqual(player.State.Values, pairs.Select(e => e.value));
                    CollectionAssert.AreEquivalent(Enumerable.Range(0,input.Length), pairs.Select(e => e.origin));
                    foreach (var item in pairs) Assert.AreEqual(input[item.origin], item.value);
                    Assert.IsTrue(origins.PreservesEqualOrderAt(player.Position));
                    if (!player.StepForward()) break;
                }
                var expected = input.Select((v,i) => (value:v, origin:i)).OrderBy(x => x.value).ToArray();
                CollectionAssert.AreEqual(expected, origins.ElementsAt(trace.Length));
                player.StepBack();
                CollectionAssert.AreEqual(player.State.Values, origins.ElementsAt(player.Position).Select(e => e.value));
                player.Reset();
                CollectionAssert.AreEqual(Enumerable.Range(0,input.Length), origins.OriginsAt(player.Position));
            }
        }

        [Test]
        public void 比較と交換は別段階で交換だけが識別情報を変える()
        {
            var trace = BubbleSort.Run(new[] { 3,1,2 }, BubbleVariant.Basic);
            var origins = new BubbleOriginTrace(trace);
            int compare = trace.Events.ToList().FindIndex(e => e.Kind == EventKind.Compare) + 1;
            Assert.AreEqual(EventKind.Compare, trace.EventAt(compare).Kind);
            Assert.AreSame(origins.OriginsAt(compare - 1), origins.OriginsAt(compare));
            Assert.AreEqual(1, trace.CountersAt(compare).Comparisons);
            Assert.AreEqual(0, trace.CountersAt(compare).Swaps);
            Assert.AreEqual(EventKind.Swap, trace.EventAt(compare + 1).Kind);
            CollectionAssert.AreEqual(new[] { 1,0,2 }, origins.OriginsAt(compare + 1));
            Assert.AreEqual(1, trace.CountersAt(compare + 1).Comparisons);
            Assert.AreEqual(1, trace.CountersAt(compare + 1).Swaps);
        }

        [Test]
        public void 基本形と早期終了形の整列済み入力の比較回数を記録から区別する()
        {
            var input = Enumerable.Range(1, 5).ToArray();
            var basic = BubbleSort.Run(input, BubbleVariant.Basic);
            var early = BubbleSort.Run(input, BubbleVariant.EarlyExit);
            Assert.AreEqual(10, basic.Totals.Comparisons);
            Assert.AreEqual(4, early.Totals.Comparisons);
            Assert.AreEqual(0, basic.Totals.Swaps);
            Assert.AreEqual(0, early.Totals.Swaps);
            Assert.IsFalse(basic.Events.Any(e => e.Kind == EventKind.CheckSwapped));
            Assert.AreEqual(0, early.Events.Single(e => e.Kind == EventKind.CheckSwapped).Result);
        }

        [Test]
        public void 範囲外位置や書込みを含む記録を拒否する()
        {
            var trace = BubbleSort.Run(new[] { 2,1 }, BubbleVariant.Basic);
            var origin = new BubbleOriginTrace(trace);
            Assert.Throws<ArgumentOutOfRangeException>(() => origin.OriginsAt(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => origin.OriginsAt(trace.Length+1));
            var write = new Trace(new ArrayState(new[] { 2,1 }), new[] { new AlgoEvent(EventKind.Write, 0, result: 5) });
            Assert.Throws<ArgumentException>(() => new BubbleOriginTrace(write));
        }
    }
}
