using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Algo.Core;
using ILW.Algo.Sorting;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
using ILW.Learning.Core.Guided;
using ILW.Tests.Pure.Architecture;
using NUnit.Framework;

namespace ILW.Tests.Pure.Algo
{
    /// <summary>バブルソートの盤（くり返し・比較の地図・自分で決める練習・回数の比較・誤答の見立て）。期待値はここで独立に数える。</summary>
    public sealed class BubbleBoardModelTests
    {
        private static AlgorithmContent Load()
        {
            var path = Path.Combine(AsmdefCatalog.FindProjectRoot(), "Assets", "ILW", "Resources", "Lab", "Algorithms", "info.sort.bubble", "content.json");
            return AlgorithmContent.Parse(File.ReadAllText(path), path, null, null);
        }
        private static GuidedBubbleScenario All(string variant, params int[] input) => GuidedBubbleScenario.ForExperiment(variant, input, 2, 16);

        private static IEnumerable<int[]> Inputs()
        {
            yield return new[] { 1, 2, 3, 4 };
            yield return new[] { 4, 3, 2, 1 };
            yield return new[] { 2, 1, 2, 1 };
            yield return new[] { 5, 5, 5 };
            yield return new[] { 2, 1 };
            var r = new Random(20270101);
            for (var k = 0; k < 60; k++) yield return Enumerable.Range(0, r.Next(2, 9)).Select(_ => r.Next(-4, 5)).ToArray();
        }

        // 配列を自分で並べ替えながら、比べた場所と入れ替えたかを並べる（本体のコードを使わない）
        private static List<(int pass, int j, bool swap)> Oracle(int[] input, bool early)
        {
            var a = input.ToList(); var log = new List<(int, int, bool)>();
            for (var last = a.Count - 1; last > 0; last--)
            {
                var any = false;
                for (var j = 0; j < last; j++)
                {
                    var swap = a[j + 1] < a[j];
                    if (swap) { var v = a[j]; a.RemoveAt(j); a.Insert(j + 1, v); any = true; }
                    log.Add((a.Count - 1 - last, j, swap));
                }
                if (early && !any) break;
            }
            return log;
        }

        [Test]
        public void 比較の地図は_記録の最後で_独立に数えた比較と交換に一致する([Values("basic", "early")] string variant)
        {
            foreach (var input in Inputs())
            {
                var trace = BubbleSort.Run(input, BubbleSort.VariantOf(variant));
                var model = new BubbleBoardModel(trace, trace.Length);
                var log = Oracle(input, variant == "early");
                var name = variant + " [" + string.Join(",", input) + "]";
                for (var i = 0; i < input.Length - 1; i++)
                    for (var j = 0; j < input.Length - 1 - i; j++)
                    {
                        var hit = log.Where(x => x.pass == i && x.j == j).ToList();
                        Assert.AreEqual(hit.Count == 0 ? BubbleCell.Skipped : hit[0].swap ? BubbleCell.Swapped : BubbleCell.Kept, model.Map[i][j], name + " " + i + "," + j);
                    }
                Assert.AreEqual(trace.Totals.Comparisons, model.CountOf(BubbleCell.Kept) + model.CountOf(BubbleCell.Swapped), name);
                Assert.AreEqual(trace.Totals.Swaps, model.CountOf(BubbleCell.Swapped), name);
                Assert.IsTrue(model.Finished);
            }
        }

        [Test]
        public void どの位置でも_まだ実行していない結果を地図に出さず_回数と合う()
        {
            foreach (var input in Inputs())
                foreach (var variant in new[] { "basic", "early" })
                {
                    var trace = BubbleSort.Run(input, BubbleSort.VariantOf(variant));
                    for (var k = 0; k <= trace.Length; k++)
                    {
                        var m = new BubbleBoardModel(trace, k); var c = trace.CountersAt(k);
                        Assert.AreEqual(c.Swaps, m.CountOf(BubbleCell.Swapped));
                        Assert.AreEqual(c.Comparisons, m.CountOf(BubbleCell.Swapped) + m.CountOf(BubbleCell.Kept) + m.CountOf(BubbleCell.Current));
                        Assert.AreEqual(trace.EventAt(k)?.Kind == EventKind.Compare ? 1 : 0, m.CountOf(BubbleCell.Current));
                        var e = trace.EventAt(k);
                        bool? expected = e?.Kind == EventKind.Compare ? trace.StateAt(k)[e.A] > trace.StateAt(k)[e.B] : e?.Kind == EventKind.Swap ? true : (bool?)null;
                        Assert.AreEqual(expected, m.Condition);
                        if (!m.StoppedEarly) Assert.AreEqual(0, m.CountOf(BubbleCell.Skipped));
                    }
                }
        }

        [Test]
        public void 外側と内側のくり返しと比べる範囲()
        {
            // [3,1,2]：パス・比較・交換・比較・交換・確定・パス・比較・確定・終わり
            var trace = BubbleSort.Run(new[] { 3, 1, 2 }, BubbleVariant.Basic);
            string At(int k) { var m = new BubbleBoardModel(trace, k); return m.Pass + "," + m.Inner + "," + m.RangeLast + "," + m.PassEnded; }
            Assert.AreEqual(10, trace.Length);
            CollectionAssert.AreEqual(new[] { "-1,-1,-1,False", "0,-1,2,False", "0,0,2,False", "0,0,2,False", "0,1,2,False", "0,1,2,False", "0,1,2,True",
                "1,-1,1,False", "1,0,1,False", "1,0,1,True", "1,0,-1,True" }, Enumerable.Range(0, 11).Select(At));
            Assert.AreEqual(2, new BubbleBoardModel(trace, 0).PassCount);
            Assert.Throws<ArgumentOutOfRangeException>(() => new BubbleBoardModel(trace, 11));
        }

        [Test]
        public void 同じ値だけに印が付く()
        {
            CollectionAssert.AreEqual(new[] { "2a", "1a", "2b", "1b" }, BubbleLabels.Of(new[] { 2, 1, 2, 1 }));
            CollectionAssert.AreEqual(new[] { "3", "-1a", "-1b" }, BubbleLabels.Of(new[] { 3, -1, -1 }));
        }

        [Test]
        public void 自分で決める練習は_正しく決めた分だけ進み_間違いでは進まない()
        {
            foreach (var input in Inputs())
                foreach (var variant in new[] { "basic", "early" })
                {
                    var trace = BubbleSort.Run(input, BubbleSort.VariantOf(variant));
                    var log = Oracle(input, variant == "early");
                    var judge = new BubbleJudge(trace, 0, trace.Length);
                    Assert.AreEqual(log.Count, judge.Total);
                    for (var n = 0; n < log.Count; n++)
                    {
                        Assert.AreEqual(log[n].j, judge.Question.A);
                        var before = judge.Position;
                        if (n % 2 == 0)
                        {
                            Assert.IsFalse(judge.Decide(!log[n].swap));
                            Assert.AreEqual(before, judge.Position);
                        }
                        Assert.IsTrue(judge.Decide(log[n].swap));
                        Assert.Greater(judge.Position, before);
                    }
                    Assert.IsTrue(judge.Finished);
                    Assert.AreEqual(trace.Length, judge.Position);
                    Assert.AreEqual(log.Count, judge.Decided);
                    Assert.AreEqual(log.Count / 2, judge.FirstTry);
                    Assert.AreEqual((log.Count + 1) / 2, judge.Mistakes);
                    Assert.IsNull(judge.Question);
                    Assert.Throws<InvalidOperationException>(() => judge.Decide(true));
                }
        }

        [Test]
        public void 自分で決める練習は_途中の対象で止まる()
        {
            var s = GuidedBubbleContent.Parse(Load()).Scenarios["pass"];
            var judge = new BubbleJudge(s.Trace, 0, s.FocusPosition);
            Assert.AreEqual(2, judge.Total);
            Assert.IsTrue(judge.Decide(true)); Assert.IsTrue(judge.Decide(true));
            Assert.IsTrue(judge.Finished);
            Assert.AreEqual(s.FocusPosition, judge.Position);
        }

        [Test]
        public void 回数の比較は公式と一致する()
        {
            for (var n = BubbleCost.MinSize; n <= BubbleCost.MaxSize; n++)
            {
                var all = n * (n - 1) / 2;
                foreach (BubbleCase kind in Enum.GetValues(typeof(BubbleCase)))
                {
                    var input = BubbleCost.Input(kind, n);
                    CollectionAssert.AreEquivalent(Enumerable.Range(1, n), input);
                    var inversions = Enumerable.Range(0, n).Sum(i => Enumerable.Range(i, n - i).Count(j => input[i] > input[j]));
                    Assert.AreEqual((all, inversions), BubbleCost.Count(kind, n, "basic"));
                    var log = Oracle(input, true);
                    Assert.AreEqual((log.Count, inversions), BubbleCost.Count(kind, n, "early"));
                }
                Assert.AreEqual((n - 1, 0), BubbleCost.Count(BubbleCase.Sorted, n, "early"));
                Assert.AreEqual((all, all), BubbleCost.Count(BubbleCase.Reversed, n, "early"));
            }
            CollectionAssert.AreEqual(new[] { 2, 4, 1, 3 }, BubbleCost.Input(BubbleCase.Mixed, 4));
            Assert.Throws<ArgumentOutOfRangeException>(() => BubbleCost.Input(BubbleCase.Sorted, 9));
        }

        [Test]
        public void 誤答の見立ては_答えの形から1つに決まるときだけ()
        {
            var s = All("early", 3, 1, 2); // 比較 3・交換 2。基本形も同じ（3・2）
            Assert.AreEqual((3, 2), (s.Trace.Totals.Comparisons, s.Trace.Totals.Swaps));
            Assert.IsNull(GuidedBubbleMistakes.Counts(s, 3, 2));
            Assert.AreEqual(GuidedBubbleMistakes.CountsReversed, GuidedBubbleMistakes.Counts(s, 2, 3));
            Assert.IsNull(GuidedBubbleMistakes.Counts(s, 9, 9));
            var sorted = All("early", 1, 2, 3, 4); // 早期終了形 3・0、基本形 6・0
            Assert.AreEqual(GuidedBubbleMistakes.OtherVariant, GuidedBubbleMistakes.Counts(sorted, 6, 0));
            Assert.AreEqual(GuidedBubbleMistakes.OtherVariant, GuidedBubbleMistakes.Counts(All("basic", 1, 2, 3, 4), 3, 0));

            var equal = All("basic", 2, 1, 2, 1);
            Assert.IsNull(GuidedBubbleMistakes.Orders(equal, new[] { 1, 3, 0, 2 }));
            Assert.AreEqual(GuidedBubbleMistakes.EqualsFlipped, GuidedBubbleMistakes.Orders(equal, new[] { 3, 1, 0, 2 }));
            Assert.AreEqual(GuidedBubbleMistakes.NotSorted, GuidedBubbleMistakes.Orders(equal, new[] { 0, 1, 2, 3 }));
            Assert.IsNull(GuidedBubbleMistakes.Orders(equal, new[] { 1, 1, 0, 2 }));

            var c = GuidedBubbleContent.Parse(Load());
            foreach (var x in c.Candidates("next"))
            {
                var swap = x.GradeSwap(true);
                var flipped = x.Before.Values.ToArray();
                (flipped[x.FocusEvent.A], flipped[x.FocusEvent.B]) = (flipped[x.FocusEvent.B], flipped[x.FocusEvent.A]);
                Assert.AreEqual(swap, x.GradeNextState(flipped));
                Assert.AreEqual(!swap, x.GradeNextState(x.Before.Values));
                Assert.AreEqual(swap ? GuidedBubbleMistakes.Unchanged : GuidedBubbleMistakes.SwappedAnyway,
                    GuidedBubbleMistakes.NextState(x, swap ? x.Before.Values.ToArray() : flipped));
                Assert.IsNull(GuidedBubbleMistakes.NextState(x, x.Before.Values.Reverse().ToArray()));
            }
        }

        [Test]
        public void 最終問題_途中の配列と回数と増え方()
        {
            var data = Load(); var c = GuidedBubbleContent.Parse(data);
            // 手計算：[7,3,9,2] の 1 回目のパスの後は [3,7,2,9]。2 回目のパスは (3,7) → (7,2)
            CollectionAssert.AreEqual(new[] { 3, 7, 2, 9 }, c.Scenarios["next-a"].Before.Values);
            CollectionAssert.AreEqual(new[] { 3, 7, 2, 9 }, c.Scenarios["next-a"].AfterDecision.Values);
            CollectionAssert.AreEqual(new[] { 3, 2, 7, 9 }, c.Scenarios["next-b"].AfterDecision.Values);
            Assert.IsTrue(c.Candidates("next").All(x => x.Trace.CountersAt(x.FocusPosition - 1).Comparisons >= 3), "途中の配列で問う");
            foreach (var x in c.Candidates("counts"))
            {
                var log = Oracle(x.Input.ToArray(), true); int p = log.Count, q = log.Count(e => e.swap);
                Assert.IsTrue(x.GradeCost(p, q, "O(n)", data));
                Assert.IsFalse(x.GradeCost(p, q, "O(n²)", data));
                Assert.IsFalse(x.GradeCost(p + 1, q, "O(n)", data));
            }
            Assert.AreEqual(4, c.Candidates("counts").Count);
            Assert.AreEqual(4, c.Candidates("origins").Count);
            Assert.Greater(c.Candidates("origins").Select(x => string.Join(",", x.Origins.OriginsAt(x.Trace.Length))).Distinct().Count(), 2);
        }

        [Test]
        public void 復習の例は_最終問題と同じ入力を使わない()
        {
            var c = GuidedBubbleContent.Parse(Load());
            foreach (var a in c.Definition.Assessments.Values.Where(a => a.Visibility == LearningAssessmentVisibility.Final))
            {
                var inputs = c.Candidates(a.EquivalentPoolRef).Select(x => string.Join(",", x.Input)).ToList();
                foreach (var id in a.RecoveryRefs.Values)
                    CollectionAssert.DoesNotContain(inputs, string.Join(",", c.Scenarios[c.Definition.Recoveries[id].ScenarioRef].Input), a.Id + " → " + id);
            }
        }

        [Test]
        public void 知らない誤答の原因や_決める比較の無い練習は読み込めない()
        {
            var path = Path.Combine(AsmdefCatalog.FindProjectRoot(), "Assets", "ILW", "Resources", "Lab", "Algorithms", "info.sort.bubble", "content.json");
            var json = File.ReadAllText(path);
            StringAssert.Contains("\"swapped-anyway\"", json);
            Assert.Throws<FormatException>(() => GuidedBubbleContent.Parse(AlgorithmContent.Parse(json.Replace("\"swapped-anyway\"", "\"typo\""), path, null, null)));
            Assert.Throws<FormatException>(() => GuidedBubbleContent.Parse(AlgorithmContent.Parse(json.Replace("\"judge-to-target\"", "\"jump\""), path, null, null)));
        }
    }
}
