using System;
using System.IO;
using System.Linq;
using ILW.Algo.Core;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
using ILW.Tests.Pure.Architecture;
using NUnit.Framework;

namespace ILW.Tests.Pure.Algo
{
    public sealed class GuidedBubbleTests
    {
        private static AlgorithmContent Load()
        {
            var path = Path.Combine(AsmdefCatalog.FindProjectRoot(), "Assets", "ILW", "Resources", "Lab", "Algorithms", "info.sort.bubble", "content.json");
            return AlgorithmContent.Parse(File.ReadAllText(path), path, null, null);
        }
        [Test]
        public void 10ステップと既存記録を使った予測確認最終問題()
        {
            var data = Load();
            var content = GuidedBubbleContent.Parse(data);
            Assert.AreEqual(10, content.Definition.Steps.Count);
            var swap = content.Scenarios["swap"];
            Assert.AreEqual(EventKind.Swap, swap.FocusEvent.Kind);
            CollectionAssert.AreEqual(new[] {3,1,2}, swap.Before.Values);
            Assert.IsTrue(swap.GradeState(new[] {1,3,2}));
            Assert.IsFalse(swap.GradeState(new[] {3,1,2}));
            Assert.IsTrue(content.Scenarios["compare"].GradeSwap(true));
            Assert.IsTrue(content.Scenarios["keep"].GradeSwap(false));
            Assert.IsTrue(content.Scenarios["pass"].GradeFixedIndex(2));
            Assert.IsTrue(content.Scenarios["early"].GradeCounts(3,0));
            Assert.IsTrue(content.Scenarios["cost"].GradeCounts(6,6));
            Assert.IsTrue(content.Scenarios["stable"].GradeOrders(new[] {1,3,0,2}));
            Assert.IsFalse(content.Scenarios["stable"].GradeOrders(new[] {3,1,0,2}));
            Assert.AreEqual("O(n²)", data.Variant("basic").Complexity.Best);
            Assert.AreEqual("O(n)", data.Variant("early").Complexity.Best);
        }
        [Test]
        public void 最終問題の候補が別入力で交換予測と回数の答えが偏らない()
        {
            var c = GuidedBubbleContent.Parse(Load());
            var candidates = c.Candidates("next");
            Assert.AreEqual(2, candidates.Count(x => x.GradeSwap(true)));
            Assert.AreEqual(2, candidates.Count(x => x.GradeSwap(false)));
            Assert.IsTrue(c.TrySelect("next", 0, Array.Empty<string>(), out var first));
            Assert.IsTrue(c.TrySelect("next", 0, new[] {first.Fingerprint}, out var next));
            Assert.AreNotEqual(first.Fingerprint, next.Fingerprint);
            Assert.IsFalse(c.TrySelect("next", 0, candidates.Select(x => x.Fingerprint), out _));
            Assert.Greater(c.Candidates("counts").Select(x => (x.Trace.Totals.Comparisons,x.Trace.Totals.Swaps)).Distinct().Count(), 1);
        }
    }
}
