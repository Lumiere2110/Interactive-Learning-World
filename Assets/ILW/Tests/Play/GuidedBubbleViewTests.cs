using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Game;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
using ILW.Lab.Runtime;
using ILW.Learning.Core;
using ILW.Learning.Core.Guided;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>バブルソートのガイド授業を、実際のボタンで最初から最後まで動かす。</summary>
    [Timeout(180000)]
    public sealed class GuidedBubbleViewTests
    {
        private GuidedLessonCoordinator guide;
        private MemoryGuidedProgressStore store;
        private AlgorithmContent content;
        private GuidedScenarioCatalog<GuidedBubbleScenario> lesson;
        private HashSet<GameObject> before;
        private bool oldSmall;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            oldSmall = UiKit.SmallScreen; UiKit.SmallScreen = false;
            store = new MemoryGuidedProgressStore();
            GuidedPilotHost.StoreFactory = () => store;
            content = AlgorithmContent.Parse(Resources.Load<TextAsset>("Lab/Algorithms/info.sort.bubble/content").text, "info.sort.bubble/content.json", null, null);
            lesson = GuidedBubbleContent.Parse(content);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GuidedPilotHost.StoreFactory = null; UiKit.SmallScreen = oldSmall;
            GameBootstrap.FacilityOverride = null;
            GameBootstrap.SceneLoader = name => SceneManager.LoadScene(name);
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) UnityEngine.Object.Destroy(go);
            yield return null;
        }

        private void Open(bool fresh = true) => guide = GuidedPilotHost.Open(content.GuidedLearning, content.Texts,
            new GuidedBubbleAdapter(content, f => GameBootstrap.LoadLabCode(content.Id, f)), new UnsavedExerciseProgress(), fresh);

        private T Find<T>(string name) where T : Component => guide.GetComponentsInChildren<T>().FirstOrDefault(x => x.name == name);
        private string TextOf(string name) { var t = Find<Text>(name); return t == null ? null : UiKit.Plain(t); }
        private void Press(string name)
        {
            var b = Find<Button>(name);
            Assert.IsNotNull(b, name + "（" + guide.State.Frame.StepId + " " + guide.State.Frame.Phase + "）");
            Assert.IsTrue(b.interactable, name);
            b.onClick.Invoke();
            Assert.IsNull(guide.Error, guide.Error);
        }
        private bool Pending(LearningCondition c) => (guide.State.Frame.PendingConditions & c) != 0;

        private void PlayToEnd()
        {
            for (var k = 0; k < 200 && Pending(LearningCondition.AnimationCompleted); k++) guide.Tick(0.4f);
            Assert.IsFalse(Pending(LearningCondition.AnimationCompleted), "再生が終わらない");
        }

        private GuidedBubbleScenario Asked() => lesson.Scenarios.Values.First(s => s.Fingerprint == guide.State.Question.Fingerprint);

        private void SetCounts(int p, int q)
        {
            for (var i = 0; i <= p; i++) Press("CountUp_0");
            for (var i = 0; i <= q; i++) Press("CountUp_1");
        }
        private void PickAll(IEnumerable<int> order) { foreach (var i in order) Press("Pick_" + i); }

        /// <summary>画面のボタンだけで答える。correct でなければ、原因が 1 つに決まる誤答を選ぶ。</summary>
        private void Answer(bool correct)
        {
            var s = Asked(); var a = lesson.Definition.Assessments[guide.State.Frame.AssessmentRef];
            var n = s.Input.Count;
            switch (a.EvaluatorId)
            {
                case "bubble.next": Press(s.GradeSwap(true) == correct ? "SwapChoice0" : "SwapChoice1"); return;
                case "bubble.fixed-index": Press("IndexChoice" + (correct ? n - 1 : 0)); return;
                case "bubble.counts":
                case "bubble.cost":
                    var t = s.Trace.Totals;
                    Assert.IsFalse(Find<Button>("SubmitAnswer").interactable, "選ぶ前に確定できない");
                    SetCounts(correct ? t.Comparisons : t.Comparisons + 1, t.Swaps);
                    if (a.EvaluatorId == "bubble.cost")
                    {
                        Assert.IsFalse(Find<Button>("SubmitAnswer").interactable);
                        Press("Order_" + Array.IndexOf(new[] { "O(1)", "O(n)", "O(n log n)", "O(n²)" }, content.Variant(s.Variant).Complexity.Best));
                    }
                    break;
                case "bubble.origin-order":
                    // 誤答：値の順は正しいが、同じ値の順序を逆にする
                    PickAll(correct ? s.Origins.OriginsAt(s.Trace.Length) : Enumerable.Range(0, n).OrderBy(i => s.Input[i]).ThenByDescending(i => i));
                    break;
                case "bubble.state":
                case "bubble.next-state":
                    var target = a.EvaluatorId == "bubble.state" ? s.After.Values : s.AfterDecision.Values;
                    var order = target.Select(v => s.Before.Values.ToList().IndexOf(v)).ToArray();
                    if (!correct) (order[s.FocusEvent.A], order[s.FocusEvent.B]) = (order[s.FocusEvent.B], order[s.FocusEvent.A]);
                    PickAll(order);
                    break;
                default: Assert.Fail(a.EvaluatorId); break;
            }
            Press("SubmitAnswer");
        }

        private void AssertNoLeak()
        {
            foreach (var name in new[] { "Counters", "CodeLine", "CodeText", "Condition", "Event", "LoopInfo", "MapTitle", "Stability", "VariantComparison", "Complexity", "RangeText", "CostText", "JudgeProgress" })
                Assert.IsNull(Find<Text>(name), guide.State.Frame.StepId + " の問題中に " + name + " が見える");
            Assert.IsFalse(guide.GetComponentsInChildren<Text>().Any(t => t.name.StartsWith("FixedMark_")), "確定が見える");
            Assert.IsNull(Find<Button>("ReviewStep0"));
        }

        /// <summary>いまの段階を 1 つ進める。問題のところでは進めず false。</summary>
        private bool Advance()
        {
            Assert.IsNull(guide.Error, guide.Error);
            if (Pending(LearningCondition.AcceptedOperation)) { Press("ApplyOperation"); return true; }
            if (Pending(LearningCondition.AnimationCompleted)) { PlayToEnd(); return true; }
            if (Pending(LearningCondition.PredictionSubmitted) || Pending(LearningCondition.AnswerSubmitted)) return false;
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");
            return true;
        }

        private void GoTo(string step, LearningPhase phase)
        {
            for (var k = 0; k < 300; k++)
            {
                if (guide.State.Frame.StepId == step && guide.State.Frame.Phase == phase) return;
                if (!Advance()) Answer(true);
            }
            Assert.Fail(step + " に着かない");
        }

        [UnityTest]
        public IEnumerator 十の段階をボタンだけで終え_問題中は答えが見えず_誤答は原因に合う復習へ進む([Values(false, true)] bool small)
        {
            UiKit.SmallScreen = small;
            Open();
            var steps = new HashSet<string>(); var wrong = new HashSet<string>(); var recoveries = new List<string>();
            for (var k = 0; k < 600 && guide.State.Status != LearningRunStatus.Finished; k++)
            {
                steps.Add(guide.State.Frame.StepId);
                if (guide.State.Status == LearningRunStatus.AwaitingRetry)
                {
                    recoveries.Add(guide.State.Frame.StepId + ":" + guide.State.Frame.RecoveryRef);
                    Assert.IsNotNull(Find<Text>("Counters"), "復習では図が見える");
                    Press("ReviewStep0"); Press("ReviewStep2"); Press("ReviewStep3");
                    Press("GuideRetry");
                    continue;
                }
                if (Advance()) continue;
                AssertNoLeak();
                var final = guide.State.Frame.HideAnswerAids;
                Assert.AreEqual(!final, Find<Button>("Hint") != null, guide.State.Frame.StepId);
                var check = guide.State.Frame.Phase == LearningPhase.Check;
                Answer(!(check && wrong.Add(guide.State.Frame.StepId)));
                yield return null;
            }
            Assert.AreEqual(LearningRunStatus.Finished, guide.State.Status);
            Assert.AreEqual(10, steps.Count);
            Assert.AreEqual(7, recoveries.Count, string.Join("\n", recoveries));
            CollectionAssert.Contains(recoveries, "bubble.final.stable:bubble.order.equals");
            Assert.IsTrue(recoveries.Any(r => r == "bubble.final.next:bubble.next.unchanged" || r == "bubble.final.next:bubble.next.anyway"), string.Join("\n", recoveries));
        }

        [UnityTest]
        public IEnumerator 入れ替えは動きながら進み_終わるまで次へ進めず_一時停止で止まる()
        {
            Open();
            GoTo("bubble.swap", LearningPhase.Act);
            Press("ApplyOperation");
            for (var k = 0; k < 10 && !Find<BubbleBars>("BubbleBarsPane").Moving; k++) guide.Tick(0.4f);
            var bars = Find<BubbleBars>("BubbleBarsPane");
            Assert.IsTrue(bars.Moving, "動きが始まらない");
            Assert.IsFalse(Find<Button>("GuideNext").interactable);
            // [3,1,2] の 1 回目の交換：元の 0 番（3）が右へ、1 番（1）が左へ
            Assert.AreEqual(3, guide.GetComponentsInChildren<Text>().Count(t => t.name == "CodeLine"), "入れ替えの 3 行が光る");
            StringAssert.Contains("3 > 1 は真", TextOf("Condition"));
            Press("GuidePauseResume");
            bars = Find<BubbleBars>("BubbleBarsPane");
            var stopped = bars.Progress;
            for (var i = 0; i < 5; i++) { guide.Tick(0.4f); yield return null; }
            Assert.AreEqual(stopped, bars.Progress, 1e-6f, "一時停止中は動かない");
            Press("GuidePauseResume");
            var seen = new List<float>();
            var limit = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < limit && Pending(LearningCondition.AnimationCompleted))
            {
                var b = Find<BubbleBars>("BubbleBarsPane");
                if (b.Moving) seen.Add(b.SlotOf(0));
                yield return null;
            }
            Assert.IsFalse(Pending(LearningCondition.AnimationCompleted));
            CollectionAssert.IsOrdered(seen, "途中で戻らない");
            bars = Find<BubbleBars>("BubbleBarsPane");
            Assert.IsFalse(bars.Moving);
            Assert.AreEqual(1f, bars.SlotOf(0), 1e-3f); Assert.AreEqual(0f, bars.SlotOf(1), 1e-3f); Assert.AreEqual(2f, bars.SlotOf(2), 1e-3f);
        }

        [UnityTest]
        public IEnumerator 自由実験で_全処理の図とコードと条件と回数が記録に一致する([Values("basic", "early")] string variant)
        {
            Open();
            Press("GuideFreeMode");
            Press(variant == "basic" ? "FreeCases0" : "FreeCases1");
            foreach (var input in new[] { new[] { 3, 1, 2 }, new[] { 2, 1, 2, 1 }, new[] { 1, 2, 3, 4 }, new[] { 5, -1, 5, 0, 3 } })
            {
                Find<InputField>("AnswerInput").text = string.Join(",", input);
                Press("SubmitAnswer");
                var s = GuidedBubbleScenario.ForExperiment(variant, input, content.MinSize, content.MaxSize);
                var code = GameBootstrap.LoadLabCode(content.Id, content.Variant(variant).CodeFile);
                for (var k = 0; k <= s.Trace.Length; k++)
                {
                    if (k > 0) Press("FreeTrace2");
                    var e = s.Trace.EventAt(k); var c = s.Trace.CountersAt(k); var name = variant + " " + string.Join(",", input) + " の " + k;
                    Assert.AreEqual("比較 " + c.Comparisons + " 回　交換 " + c.Swaps + " 回", TextOf("Counters"), name);
                    var mark = e?.LineId == null ? null : code.Mark(e.LineId);
                    var lines = guide.GetComponentsInChildren<Text>().Where(t => t.name == "CodeLine").ToList();
                    Assert.AreEqual(mark == null ? 0 : e.Kind == EventKind.Swap ? 3 : 1, lines.Count, name);
                    if (mark != null) StringAssert.Contains(code.Lines[mark.Line].Trim().Replace(' ', ' '), lines[0].text, name);
                    if (e?.Kind == EventKind.Compare)
                    {
                        var a = s.Trace.StateAt(k);
                        StringAssert.Contains(a[e.A] + " > " + a[e.B] + (a[e.A] > a[e.B] ? " は真" : " は偽"), TextOf("Condition"), name);
                        Assert.IsNotNull(Find<Text>("PointerJ"), name); Assert.IsNotNull(Find<Text>("PointerJ1"), name);
                    }
                    Assert.AreEqual(s.Trace.StateAt(k).FixedFlags.Count(f => f), guide.GetComponentsInChildren<Text>().Count(t => t.name.StartsWith("FixedMark_")), name);
                }
                yield return new WaitForSecondsRealtime(0.7f);
                var bars = Find<BubbleBars>("BubbleBarsPane"); var order = s.Origins.OriginsAt(s.Trace.Length);
                for (var i = 0; i < order.Count; i++) Assert.AreEqual(i, bars.SlotOf(order[i]), 1e-3f);
            }
        }

        [UnityTest]
        public IEnumerator 自分で決める練習は_間違いでは進まず_終えると授業が進み_途中で閉じてもやり直せる()
        {
            Open();
            GoTo("bubble.pass", LearningPhase.Act);
            var start = guide.State.LiveSource;
            Assert.IsNotNull(TextOf("JudgeQuestion"));
            Press("JudgeChoice1"); // [3,1,2] の最初は入れ替えるので、間違い
            StringAssert.Contains("もう一度", TextOf("JudgeMessage"));
            StringAssert.Contains("0 / 2", TextOf("JudgeProgress"));
            Press("JudgeChoice0");
            StringAssert.Contains("1 / 2（1 回で正解 0）", TextOf("JudgeProgress"));
            // 動いている間は動く 2 つ（0・1）、着いたら次に比べる 2 つ（1・2）に印が付く
            float Pointer() => Find<Text>("PointerJ").rectTransform.anchorMin.x * 3f;
            Assert.AreEqual(0f, Pointer(), 1e-3f);
            yield return new WaitForSecondsRealtime(1f);
            Assert.AreEqual(1f, Pointer(), 1e-3f);
            Assert.AreEqual(1, guide.GetComponentsInChildren<Text>().Count(t => t.name == "JudgeQuestion"), "問いが重ならない");
            Assert.AreEqual(start, guide.State.LiveSource, "決めている途中は、授業の位置を変えない");
            guide.RequestClose();
            yield return null;
            Open(false);
            Assert.AreEqual("bubble.pass", guide.State.Frame.StepId);
            if (guide.State.IsPaused) Press("GuidePauseResume");
            StringAssert.Contains("0 / 2", TextOf("JudgeProgress"));
            Press("JudgeChoice0"); Press("JudgeChoice0");
            Assert.IsFalse(Pending(LearningCondition.AcceptedOperation));
            PlayToEnd();
            StringAssert.Contains("2 / 2（1 回で正解 2）", TextOf("JudgeProgress"));
            Press("GuideNext");
            Assert.AreEqual(LearningPhase.Reveal, guide.State.Frame.Phase);
        }

        [UnityTest]
        public IEnumerator 自由実験でも自分で決めて並べられ_計算量の図を変えられる()
        {
            Open();
            Press("GuideFreeMode");
            Press("FreeCases2"); // 同じ値を含む
            var s = GuidedBubbleScenario.ForExperiment("basic", new[] { 2, 1, 2, 1 }, 2, 16);
            Press("FreeJudge0");
            for (var k = 1; k <= s.Trace.Length; k++)
                if (s.Trace.EventAt(k).Kind == EventKind.Compare) Press(s.Trace.EventAt(k + 1).Kind == EventKind.Swap ? "JudgeChoice0" : "JudgeChoice1");
            StringAssert.Contains("6 / 6（1 回で正解 6）", TextOf("JudgeProgress"));
            StringAssert.Contains("2a → 2b（元のまま）", TextOf("Stability"));
            Press("CostCase_Sorted"); Press("CostMore");
            StringAssert.Contains("基本形：比較 10・交換 0", TextOf("CostText"));
            StringAssert.Contains("早期終了形：比較 4・交換 0", TextOf("CostText"));
            for (var k = 0; k < 3; k++) Press("CostMore");
            Assert.IsFalse(Find<Button>("CostMore").interactable);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 図の文字は枠からはみ出さない([Values(false, true)] bool small)
        {
            UiKit.SmallScreen = small;
            Open();
            foreach (var (step, phase) in new[] { ("bubble.pass", LearningPhase.Act), ("bubble.early", LearningPhase.Reveal), ("bubble.stable", LearningPhase.Reveal), ("bubble.cost", LearningPhase.Reveal) })
            {
                GoTo(step, phase);
                yield return null; yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var pane in guide.GetComponentsInChildren<RectTransform>().Where(r => r.name == "BubbleBarsPane" || r.name == "BubbleCodePane" || r.name == "BubbleMapPane" || r.name == "BubbleCountPane" || r.name == "CostChart"))
                {
                    Assert.Greater(pane.rect.width, 200f, pane.name);
                    foreach (var t in pane.GetComponentsInChildren<Text>())
                    {
                        // 文字の実際の幅を、置いた場所から左右へ広げて、欄の中に入っているか見る
                        var r = t.rectTransform; var c = new Vector3[4]; r.GetWorldCorners(c);
                        var x0 = pane.InverseTransformPoint(c[0]).x; var x1 = pane.InverseTransformPoint(c[2]).x; var w = t.preferredWidth;
                        float left, right;
                        if (t.alignment == TextAnchor.MiddleCenter) { var m = (x0 + x1) / 2f; left = m - w / 2f; right = m + w / 2f; } else { left = x0; right = x0 + w; }
                        Assert.GreaterOrEqual(left, pane.rect.xMin - 1f, step + " " + pane.name + "「" + t.text + "」");
                        Assert.LessOrEqual(right, pane.rect.xMax + 1f, step + " " + pane.name + "「" + t.text + "」");
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator 開け閉めと教材の切り替えで_授業の部品が残らず_通常画面へ戻る()
        {
            GameBootstrap.SceneLoader = _ => { };
            GameBootstrap.FacilityOverride = GameBootstrap.Facility.AlgorithmLab;
            var game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.ReadDeviceInput = false;
            yield return null;
            int Objects() => Resources.FindObjectsOfTypeAll<GameObject>().Length;
            int Meshes() => Resources.FindObjectsOfTypeAll<Mesh>().Count(m => m.name != "Backdrop" && m.name != "Frame");
            int Materials() => Resources.FindObjectsOfTypeAll<Material>().Length;
            (int, int, int) first = default;
            for (var round = 0; round < 6; round++)
            {
                if (round == 2) first = (Objects(), Meshes(), Materials());
                game.OpenAlgorithm(LessonId.Parse("info.sort.bubble"));
                yield return null;
                var stage = game.Stage;
                game.AlgoPanel.FindButton("PilotNewRun").onClick.Invoke();
                guide = UnityEngine.Object.FindAnyObjectByType<GuidedLessonCoordinator>();
                Assert.IsNotNull(guide); Assert.IsNull(guide.Error); Assert.IsFalse(stage.gameObject.activeSelf); Assert.IsTrue(game.AlgoPanel.Hidden);
                Press("SwapChoice0"); Press("GuideNext"); Press("ApplyOperation");
                guide.Tick(0.4f);
                if (round % 2 == 0)
                {
                    // 再生の途中で閉じて、通常の画面へ戻る
                    guide.RequestClose();
                    yield return null;
                    Assert.IsTrue(stage.gameObject.activeSelf); Assert.IsFalse(game.AlgoPanel.Hidden);
                    Assert.IsNotNull(game.AlgoPanel.Player);
                }
                // 奇数回は、授業を開いたまま教材ごと閉じる
                game.CloseLesson();
                yield return null; yield return null;
                Assert.IsNull(UnityEngine.Object.FindAnyObjectByType<GuidedLessonCoordinator>(FindObjectsInactive.Include), "授業の画面が残った");
                game.OpenAlgorithm(LessonId.Parse("info.sort.selection"));
                yield return null;
                Assert.IsFalse(game.AlgoPanel.Hidden); Assert.IsTrue(game.Stage.gameObject.activeSelf);
                game.CloseLesson();
                yield return null; yield return null;
            }
            var last = (Objects(), Meshes(), Materials());
            Debug.Log("[QA] ガイド授業を 4 回開け閉め：GameObject " + first.Item1 + "→" + last.Item1 + "、Mesh " + first.Item2 + "→" + last.Item2 + "、Material " + first.Item3 + "→" + last.Item3);
            Assert.LessOrEqual(last.Item1, first.Item1, "GameObject が増えた");
            Assert.LessOrEqual(last.Item2, first.Item2, "Mesh が増えた");
            Assert.LessOrEqual(last.Item3, first.Item3, "Material が増えた");
        }
    }
}
