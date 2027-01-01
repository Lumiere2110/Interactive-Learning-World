using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Lab.Content;
using ILW.Lab.Runtime;
using ILW.Game;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.Lessons.Math.Sets;
using ILW.Lessons.Physics.Electrostatics;
using ILW.LessonViews.Math.Sets;
using ILW.LessonViews.Physics.Electrostatics;
using ILW.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>3 つの実教材で、共通基盤（進行・演出・復元・保存）の約束を確かめる。</summary>
    [Timeout(240000)]
    public sealed class GuidedFoundationTests
    {
        /// <summary>途中から保存に失敗する保存先。</summary>
        private sealed class BreakableStore : IGuidedProgressStore
        {
            private readonly MemoryGuidedProgressStore inner = new MemoryGuidedProgressStore();
            public bool Broken;
            public GuidedProgressRecord Load() => inner.Load();
            public void Save(GuidedProgressRecord record)
            {
                if (Broken) throw new IOException("試験用の保存失敗");
                inner.Save(record);
            }
        }

        private GuidedLessonCoordinator guide;
        private BreakableStore store;
        private bool oldSmall;
        private IExerciseProgress progress;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            oldSmall = UiKit.SmallScreen; UiKit.SmallScreen = false;
            store = new BreakableStore();
            progress = new UnsavedExerciseProgress();
            GuidedPilotHost.StoreFactory = () => store;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (guide != null) UnityEngine.Object.Destroy(guide.gameObject);
            GuidedPilotHost.StoreFactory = null; UiKit.SmallScreen = oldSmall;
            yield return null;
        }

        private T Find<T>(string name) where T : Component => guide.GetComponentsInChildren<T>().FirstOrDefault(x => x.name == name);

        private void Press(string name)
        {
            var b = Find<Button>(name);
            Assert.IsNotNull(b, name);
            Assert.IsTrue(b.interactable, name);
            b.onClick.Invoke();
        }

        private static LessonDefinition Lesson(string id) =>
            LessonDefinitionParser.Parse(Resources.Load<TextAsset>("Lessons/" + id).text, id);

        private void Open(int index)
        {
            if (index == 0)
            {
                var d = Lesson(BinaryRelationLesson.IdText);
                guide = GuidedPilotHost.Open(d.GuidedLearning, d.Texts, new GuidedRelationAdapter(GuidedRelationContent.Parse(d.GuidedLearning)), progress, false);
            }
            else if (index == 1)
            {
                var d = AlgorithmContent.Parse(Resources.Load<TextAsset>("Lab/Algorithms/info.sort.bubble/content").text, "info.sort.bubble/content.json", null, null);
                guide = GuidedPilotHost.Open(d.GuidedLearning, d.Texts, new GuidedBubbleAdapter(d, f => GameBootstrap.LoadLabCode(d.Id, f)), progress, false);
            }
            else
            {
                var d = Lesson(CoulombLesson.IdText);
                guide = GuidedPilotHost.Open(d.GuidedLearning, d.Texts, new GuidedCoulombAdapter(GuidedCoulombContent.Parse(d)), progress, false);
            }
            Assert.IsNull(guide.Error, guide.Error);
        }

        private static bool Waits(LearningRunState s, LearningCondition c) => (s.Frame.PendingConditions & c) != 0;
        private bool Marked() => guide.GetComponentsInChildren<RectTransform>().Any(t => t.name.StartsWith("GuideFocus_"));

        /// <summary>1 手だけ進める。採点器は Pure のテストで確かめるので、ここでは正答の通知を入れる。</summary>
        private void Step()
        {
            var s = guide.State;
            if (Waits(s, LearningCondition.AcceptedOperation))
            {
                if (Find<Button>("ApplyOperation") != null) Press("ApplyOperation");
                else Press("JudgeChoice" + (SwapNext() ? "0" : "1"));
            }
            else if (Waits(s, LearningCondition.AnimationCompleted)) guide.Tick(0.4f);
            else if (Waits(s, LearningCondition.PredictionSubmitted))
                guide.Receive(LearningFlowSignal.Prediction(s.Frame.Token, s.Question.InstanceId, true));
            else if (Waits(s, LearningCondition.AnswerSubmitted))
                guide.Receive(LearningFlowSignal.Answer(s.Frame.Token, s.Question.InstanceId, true));
            else Press("GuideNext");
            Assert.IsNull(guide.Error, guide.Error);
        }

        // 「自分で決める」段階の問いかけ「a[1] = 3 と a[2] = 2。入れ替える？」から、正しい方を読む。
        private bool SwapNext()
        {
            var text = guide.GetComponentsInChildren<Text>().First(t => t.text.Contains("入れ替える？") && t.text.Contains(" と ")).text;
            var v = System.Text.RegularExpressions.Regex.Matches(text, @"= (-?\d+)");
            return int.Parse(v[0].Groups[1].Value) > int.Parse(v[1].Groups[1].Value);
        }

        private void Until(Func<LearningRunState, bool> target)
        {
            for (var i = 0; i < 600; i++) { if (target(guide.State)) return; Step(); }
            Assert.Fail("目的の状態に着かない：" + guide.State.Frame.StepId);
        }

        [UnityTest]
        public IEnumerator 三教材の全34ステップを_演出中も強調を保って終えられる([Values(false, true)] bool blackboard)
        {
            var total = 0;
            for (var lesson = 0; lesson < 3; lesson++)
            {
                Open(lesson);
                if (blackboard) Press("GuideBlackboard");
                if (guide.State.IsPaused) Press("GuidePauseResume");
                var seen = new HashSet<string>();
                for (var i = 0; i < 900 && guide.State.Status != LearningRunStatus.Finished; i++)
                {
                    var s = guide.State;
                    seen.Add(s.Frame.StepId);
                    if (s.Frame.HideAnswerAids) Assert.IsFalse(Marked(), "最終確認では強調しない：" + s.Frame.StepId);
                    else if (s.Frame.FocusIds.Count > 0) Assert.IsTrue(Marked(), "強調が消えた：" + s.Frame.StepId + " " + s.Frame.Phase + " 待機 " + s.Frame.PendingConditions);
                    Step();
                    if (i % 40 == 0) yield return null;
                }
                Assert.AreEqual(LearningRunStatus.Finished, guide.State.Status);
                total += seen.Count;
                guide.RequestClose();
                yield return null;
            }
            Assert.AreEqual(34, total);
        }

        [UnityTest]
        public IEnumerator 自由実験や形式の切り替えから戻った後_操作した演出はそのまま動く([Values(0, 1, 2)] int lesson, [Values("free", "style", "review")] string how)
        {
            Open(lesson);
            Until(s => Waits(s, LearningCondition.AcceptedOperation));
            if (how == "free") { Press("GuideFreeMode"); Press("GuideRestore"); }
            else if (how == "style") Press("GuideBlackboard");
            else
            {
                // 最初の段階には履歴が無いので、次の操作の段階まで進めてから見る
                while (!Find<Button>("GuideBack").interactable || !Waits(guide.State, LearningCondition.AcceptedOperation)) Step();
                Press("GuideBack"); Press("GuideNext");
            }
            Step();
            if (Waits(guide.State, LearningCondition.AnimationCompleted)) Assert.IsFalse(guide.State.IsPaused, "止めていないのに演出が止まる");
            for (var i = 0; i < 200 && guide.State.Frame.PendingConditions != LearningCondition.None; i++) Step();
            Assert.AreEqual(LearningCondition.None, guide.State.Frame.PendingConditions);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 学習者が止めた一時停止は_操作しても止まったまま()
        {
            Open(2);
            Until(s => Waits(s, LearningCondition.AcceptedOperation));
            Press("GuidePauseResume");
            Press("ApplyOperation");
            Assert.IsTrue(guide.State.IsPaused);
            guide.Tick(5f);
            Assert.IsTrue(Waits(guide.State, LearningCondition.AnimationCompleted));
            yield return null;
        }

        [UnityTest]
        public IEnumerator 履歴を見て戻っても_形式を変えても_書きかけの回答が残る()
        {
            Open(2);
            Until(s => s.Frame.StepId == "coulomb.si" && Waits(s, LearningCondition.AnswerSubmitted) && s.Question != null);
            Find<InputField>("SiInput_q1").text = "7e-9";
            Press("GuideBlackboard");
            Assert.AreEqual("7e-9", Find<InputField>("SiInput_q1").text);
            Press("GuideBack");
            Press("GuideNext");
            Assert.AreEqual("7e-9", Find<InputField>("SiInput_q1").text, "クーロン");
            guide.RequestClose();
            yield return null;
            Open(0);
            Until(s => s.Question != null && Find<InputField>("AnswerInput") != null && s.Frame.Phase == LearningPhase.Check);
            Find<InputField>("AnswerInput").text = "書きかけ";
            Press("GuideBack");
            Press("GuideNext");
            Assert.AreEqual("書きかけ", Find<InputField>("AnswerInput").text, "集合");
        }

        /// <summary>初回の記録だけを数える成績の受け口。</summary>
        private sealed class CountingProgress : IGuidedExerciseProgress
        {
            public int Checks, Predictions;
            public bool FailAfterWrite;
            public ExerciseScore Score(string kindId) => new UnsavedExerciseProgress().Score(kindId);
            public void Record(string kindId, bool correct, string mistake = null, int hints = 0) => Assert.Fail("成否を返さない旧 API");
            public void RecordPrediction(bool hit) => Assert.Fail("成否を返さない旧 API");
            public bool TryRecordGuidedCheck(string kindId, bool correct, string mistake, int hints) { Checks++; return !FailAfterWrite; }
            public bool TryRecordGuidedPrediction(bool correct) { Predictions++; return true; }
        }

        [UnityTest]
        public IEnumerator でたらめに操作しても_壊れず_成績は1度だけ_部品も残らない([Values(0, 1, 2)] int lesson, [Values(1, 2, 3)] int seed)
        {
            var score = new CountingProgress();
            progress = score;
            Open(lesson);
            var random = new System.Random(seed * 31 + lesson);
            var runs = new HashSet<Guid>();
            var most = 0;
            for (var i = 0; i < 400; i++)
            {
                runs.Add(guide.State.RunId);
                var buttons = guide.GetComponentsInChildren<Button>().Where(b => b.interactable && b.name != "GuideClose").ToArray();
                var pick = buttons[random.Next(buttons.Length)];
                var before = guide.State.Frame.StepId + " " + guide.State.Frame.Phase + " " + guide.State.Mode + " → " + pick.name;
                pick.onClick.Invoke();
                guide.Tick(0.4f);
                // 自由実験で変えたまま「授業」を押したときの案内だけは、正しい知らせ。
                if (guide.Error != null)
                {
                    StringAssert.Contains("自由実験で状態が変化しました", guide.Error, before);
                    Press("GuideRestore");
                    Assert.IsNull(guide.Error, before);
                }
                var s = guide.State;
                if (s.Frame.HideAnswerAids && s.Mode != LearningMode.FreeExperiment)
                {
                    Assert.IsNull(Find<Button>("Hint"), before);
                    Assert.IsFalse(Marked(), before);
                }
                if (i % 20 == 0) { yield return null; most = System.Math.Max(most, guide.GetComponentsInChildren<Transform>(true).Length); }
            }
            Assert.Less(most, 1500, "画面の部品が増え続ける");
            var intents = store.Load().Intents;
            Assert.AreEqual(intents.Count, score.Checks + score.Predictions, "成績の記録は、評価単位ごとに 1 度だけ");
            Assert.IsTrue(intents.Values.All(v => v == GuidedRecordIntent.Completed));
            // どこで止めても、閉じて開き直せば続きから終えられる。
            guide.RequestClose();
            yield return null;
            Open(lesson);
            if (guide.State.Mode != LearningMode.Guided) Press("GuideGuidedMode"); // 操作は授業モードで行う
            for (var i = 0; i < 900 && guide.State.Status != LearningRunStatus.Finished; i++)
            {
                if (guide.State.Status == LearningRunStatus.AwaitingRetry) Press("GuideRetry");
                else Step();
            }
            Assert.AreEqual(LearningRunStatus.Finished, guide.State.Status);
        }

        [UnityTest]
        public IEnumerator 成績の書き込みが途中で止まった教材を_ボタンで再開でき_二重に数えない([Values(false, true)] bool small)
        {
            UiKit.SmallScreen = small;
            var score = new CountingProgress { FailAfterWrite = true };
            progress = score;
            Open(2);
            Until(s => s.Frame.Phase == LearningPhase.Check && s.Question != null);
            var step = guide.State.Frame.StepId;
            guide.Receive(LearningFlowSignal.Answer(guide.State.Frame.Token, guide.State.Question.InstanceId, true));
            Assert.AreEqual(1, score.Checks);
            Assert.IsNotNull(guide.Error);
            guide.RequestClose();
            guide = null;
            yield return null;

            score.FailAfterWrite = false;
            var session = new LessonSession(new CoulombLesson(), Lesson(CoulombLesson.IdText), new LessonContext());
            var stage = new GameObject("ResumeStage");
            var panel = LessonPanel.Create();
            Button Entry(string name) => panel.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name && b.transform.parent.parent.name != "Closed");
            try
            {
                panel.Open(session, stage.transform, score);
                Assert.IsNull(Entry("PilotAcknowledge"), "止まっていると分かるまでは出さない");
                Entry("PilotResume").onClick.Invoke();
                Entry("PilotResume").onClick.Invoke();
                Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<GuidedLessonCoordinator>(), "勝手には開かない");
                Assert.AreEqual(1, panel.GetComponentsInChildren<Button>(true).Count(b => b.name == "PilotAcknowledge" && b.transform.parent.parent.name != "Closed"));
                yield return null; yield return null;
                var note = panel.GetComponentsInChildren<Text>(true).First(t => t.name == "PilotResumeNote");
                StringAssert.Contains("二重には数えません", note.text.Replace("\n", ""));
                Assert.LessOrEqual(note.preferredHeight, note.rectTransform.rect.height + 1f, "説明が切れない");
                Entry("PilotAcknowledge").onClick.Invoke();
                guide = UnityEngine.Object.FindFirstObjectByType<GuidedLessonCoordinator>();
                Assert.IsNotNull(guide);
                Assert.IsNull(guide.Error, guide.Error);
                Assert.AreEqual(step, guide.State.Frame.StepId, "止まった所から続ける");
                Assert.AreEqual(1, score.Checks);
                Until(s => s.Frame.StepId != step);
                Assert.AreEqual(1, score.Checks, "同じ問題に答え直しても、二重に数えない");
                Until(s => s.Status == LearningRunStatus.Finished);
                Assert.AreEqual(store.Load().Intents.Keys.Count(k => k.Phase == LearningPhase.Check), score.Checks);
                guide.RequestClose();
                yield return null;
                Assert.IsNull(Entry("PilotAcknowledge"), "再開した後は消える");
            }
            finally
            {
                panel.Close(); session.End();
                UnityEngine.Object.Destroy(panel.gameObject); UnityEngine.Object.Destroy(stage);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator LABの入口でも_止まった教材をボタンで再開でき_保存できないときは止まったままにする()
        {
            var id = LessonId.Parse("info.sort.bubble");
            new GuidedProgressJournal(store).RecordFirst(
                new LearningAssessmentKey(id, Guid.NewGuid(), "step", "group", LearningPhase.Check), () => throw new IOException("試験用の中断"));
            var score = new CountingProgress();
            var d = AlgorithmContent.Parse(Resources.Load<TextAsset>("Lab/Algorithms/info.sort.bubble/content").text, "info.sort.bubble/content.json", null, null);
            var stage = new GameObject("ResumeStage");
            var panel = AlgoLessonPanel.Create();
            try
            {
                panel.Open(d, f => GameBootstrap.LoadLabCode(d.Id, f), stage.transform, score);
                Assert.IsNull(panel.FindButton("PilotAcknowledge"));
                panel.FindButton("PilotResume").onClick.Invoke();
                Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<GuidedLessonCoordinator>());
                store.Broken = true;
                panel.FindButton("PilotAcknowledge").onClick.Invoke();
                Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<GuidedLessonCoordinator>(), "保存できないうちは開かない");
                Assert.IsTrue(new GuidedProgressJournal(store).HasUnresolvedIntent(id));
                store.Broken = false;
                panel.FindButton("PilotAcknowledge").onClick.Invoke();
                guide = UnityEngine.Object.FindFirstObjectByType<GuidedLessonCoordinator>();
                Assert.IsNotNull(guide);
                Assert.IsNull(guide.Error, guide.Error);
                Assert.AreEqual(0, score.Checks);
                guide.RequestClose();
                yield return null;
                Assert.IsNull(panel.FindButton("PilotAcknowledge"));
            }
            finally
            {
                panel.Close();
                UnityEngine.Object.Destroy(panel.gameObject); UnityEngine.Object.Destroy(stage);
            }
            yield return null;
        }

        private static (int objects, int meshes, int materials) Count() =>
            (Resources.FindObjectsOfTypeAll<GameObject>().Length, Resources.FindObjectsOfTypeAll<Mesh>().Length, Resources.FindObjectsOfTypeAll<Material>().Length);

        [UnityTest]
        public IEnumerator 三教材を切り替えながら開け閉めしても_部品とメッシュと材質が増えない()
        {
            var counts = new List<(int objects, int meshes, int materials)>();
            for (var round = 0; round < 5; round++)
            {
                for (var lesson = 0; lesson < 3; lesson++)
                {
                    store = new BreakableStore(); // 毎回はじめから
                    Open(lesson);
                    for (var i = 0; i < 12; i++) Step();
                    Press("GuideBlackboard");
                    yield return null;
                    guide.RequestClose();
                    yield return null;
                }
                yield return Resources.UnloadUnusedAssets();
                counts.Add(Count());
            }
            Debug.Log("[ILW] 開け閉めの前後 " + counts[1] + " → " + counts[4]);
            Assert.AreEqual(counts[1], counts[4], "1 周目は文字などの準備で増えるので、2 周目と 5 周目を比べる");
        }

        [UnityTest]
        public IEnumerator 単位換算の入力例は_その問題の正解と違う()
        {
            Open(2);
            Until(s => s.Frame.StepId == "coulomb.si" && Waits(s, LearningCondition.AnswerSubmitted) && s.Question != null);
            foreach (var n in new[] { "q1", "q2", "r", "f" })
                Find<InputField>("SiInput_" + n).text = ((Text)Find<InputField>("SiInput_" + n).placeholder).text.Replace("例：", "");
            Press("SubmitAnswer");
            Assert.AreNotEqual(true, guide.State.Assessment?.EventuallyCorrect, "例を写すだけで正解になる");
            yield return null;
        }

        [UnityTest]
        public IEnumerator 保存できなくても_最終問題から閉じられ_開き直すと同じ問題は出ない()
        {
            Open(2);
            Until(s => s.Frame.HideAnswerAids && s.Question != null);
            var shown = guide.State.Question.Fingerprint;
            store.Broken = true;
            var closed = false;
            guide.CloseRequested += () => closed = true;
            Press("GuideClose");
            Assert.IsFalse(closed, "1 回目は、保存できないことを知らせる");
            Assert.IsNotNull(guide.Error);
            Press("GuideClose");
            Assert.IsTrue(closed, "2 回目は閉じる");
            yield return null;
            store.Broken = false;
            Open(2);
            Assert.AreEqual(LearningPhase.Remedy, guide.State.Frame.Phase);
            Press("GuideRetry");
            Assert.AreNotEqual(shown, guide.State.Question.Fingerprint);
        }

        [UnityTest]
        public IEnumerator 段階が変わると_先頭から表示する([Values(0, 1, 2)] int lesson)
        {
            UiKit.SmallScreen = true;
            Open(lesson);
            yield return null; yield return null;
            var scroll = guide.GetComponentInChildren<ScrollRect>();
            for (var i = 0; i < 12; i++)
            {
                var at = (guide.State.Frame.StepId, guide.State.Frame.PhaseIndex);
                scroll.verticalNormalizedPosition = 0f;
                yield return null;
                while (at.Equals((guide.State.Frame.StepId, guide.State.Frame.PhaseIndex))) Step();
                yield return null; yield return null;
                Assert.GreaterOrEqual(scroll.content.anchoredPosition.y, -1f);
                Assert.LessOrEqual(scroll.content.anchoredPosition.y, 1f, guide.State.Frame.StepId + " " + guide.State.Frame.Phase);
            }
        }
    }
}
