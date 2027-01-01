using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Guided;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>実教材を複製しないFake。計算位置・通知・表示の契約を確認する。</summary>
    public sealed class GuidedLessonPresenterTests
    {
        private const string Guide = @"{
          ""format"":1,""startStepId"":""unit.one"",""scenarios"":{},
          ""recoveries"":{""review"":{""explanationKey"":""short"",""focusIds"":[],""waitFor"":[]}},
          ""equivalentPools"":{""pool"":{""generatorId"":""fake""}},
          ""assessments"":{""final"":{""evaluatorId"":""fake"",""kindId"":""fake"",""questionGroupId"":""final"",
            ""inputFormat"":""choice"",""seedPolicy"":""distinct-equivalent"",""visibility"":""final"",
            ""recoveryRefs"":{""unknown"":""review""},""equivalentPoolRef"":""pool""}},
          ""steps"":[{""id"":""unit.one"",""phases"":[
            {""phase"":""act"",""explanationKey"":""short"",""detailKey"":""detail"",""focusIds"":[""value""],
              ""waitFor"":[""accepted-operation"",""animation-completed""]},
            {""phase"":""reveal"",""explanationKey"":""short"",""focusIds"":[],""waitFor"":[]},
            {""phase"":""check"",""explanationKey"":""short"",""detailKey"":""detail"",""focusIds"":[""value""],
              ""waitFor"":[""answer-submitted""],""assessmentRef"":""final""}],""next"":null}]}";
        private static readonly Dictionary<string, string> Texts = new Dictionary<string, string>
        { ["short"] = "位置：{position}", ["detail"] = "変化した箇所：{position}" };

        private GuidedLessonCoordinator coordinator;
        private Fake adapter;
        private bool oldSmall;

        private sealed class Fake : ILearningSourceAdapter, ILearningCheckpointSource
        {
            public LearningSourcePosition Position { get; private set; } = new LearningSourcePosition("fake", 1, 0);
            public string InputFingerprint => "fake-v1:" + Position.Position;
            public int EnterCount { get; private set; }
            public bool Paused { get; private set; }
            public bool MaskAllowed = true;
            public LearningRenderContext Last { get; private set; }
            private int questions;
            public bool TryEnterPhase(LearningFrame frame, LearningPhaseDefinition phase, out string reason)
            { EnterCount++; reason = null; return true; }
            public IDictionary<string, string> NarrationArguments(LearningFrame frame) =>
                new Dictionary<string, string> { ["position"] = frame.After.Position.ToString() };
            public bool TryRestore(LearningSourcePosition position, out string reason)
            { Position = position; reason = null; return true; }
            public void SetAnimationPaused(bool paused) => Paused = paused;
            public void Dispose() { }

            private static void Clear(Transform root)
            {
                foreach (Transform child in root)
                { child.gameObject.SetActive(false); UnityEngine.Object.Destroy(child.gameObject); }
            }

            public LearningProjection Render(LearningRenderContext context)
            {
                Last = context;
                Clear(context.Model); Clear(context.Assessment); Clear(context.Operations);
                var value = context.AllowsFreeOperation ? Position.Position : context.Frame.After.Position;
                var label = UiKit.Label(context.Model, "FakeValue",
                    (context.State.Presentation == PresentationStyle.Blackboard ? "黒板：" : "モデル：") + value, 24, UiKit.TextColor);
                var token = context.Frame.Token;
                if (!context.Frame.HideAnswerAids)
                    UiKit.Label(context.Model, "FakeAnswerAid", "結果の解説", 22, UiKit.TextColor);
                if (context.AllowsGuidedOperation)
                    UiKit.Button(context.Operations, "FakeOperate", "操作", () =>
                    {
                        if (!Last.Frame.Token.Equals(token)) return;
                        Position = new LearningSourcePosition("fake", Position.Revision + 1, Position.Position + 1);
                        context.Emit(LearningFlowSignal.OperationAccepted(token, Position));
                    });
                if (context.AllowsAnswer)
                {
                    UiKit.Label(context.Assessment, "FakeQuestion", "必要な前提：値 " + value, 20, UiKit.TextColor);
                    if (context.State.Question == null)
                    {
                        questions++;
                        context.Emit(LearningFlowSignal.QuestionReady(token, new LearningQuestion(Guid.NewGuid().ToString("N"), questions, Guid.NewGuid().ToString("N"))));
                    }
                }
                return new LearningProjection(new Dictionary<string, RectTransform> { ["value"] = label.rectTransform },
                    context.Frame.HideAnswerAids && MaskAllowed);
            }

            public void TickAnimation(float deltaTime)
            {
                if (!Paused) Last.Emit(LearningFlowSignal.AnimationCompleted(Last.Frame.Token));
            }
            public void FreeChange() => Position = new LearningSourcePosition("fake", Position.Revision + 1, Position.Position + 1);
        }

        private sealed class FailedCheckedProgress : IGuidedExerciseProgress
        {
            public int Attempts { get; private set; }
            public ExerciseScore Score(string kindId) => new UnsavedExerciseProgress().Score(kindId);
            public void Record(string kindId, bool correct, string mistake = null, int hints = 0) =>
                Assert.Fail("成否を返さない旧APIが呼ばれた。");
            public void RecordPrediction(bool hit) => Assert.Fail("成否を返さない旧APIが呼ばれた。");
            public bool TryRecordGuidedCheck(string kindId, bool correct, string mistake, int hints) { Attempts++; return false; }
            public bool TryRecordGuidedPrediction(bool correct) => false;
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            oldSmall = UiKit.SmallScreen;
            UiKit.SmallScreen = false;
            adapter = new Fake();
            var definition = GuidedLessonParser.Parse(Guide, LessonId.Parse("math.test.guide"), Texts, "fake");
            coordinator = GuidedLessonCoordinator.Create(definition, Texts, adapter);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            UiKit.SmallScreen = oldSmall;
            if (coordinator != null) UnityEngine.Object.Destroy(coordinator.gameObject);
            yield return null;
        }

        private T Find<T>(string name) where T : Component => coordinator.GetComponentsInChildren<T>()
            .FirstOrDefault(t => t.name == name);
        private void Press(string name)
        {
            var b = Find<Button>(name);
            Assert.IsNotNull(b, name);
            Assert.IsTrue(b.interactable, name);
            b.onClick.Invoke();
        }
        private void OperateAndComplete()
        {
            Press("FakeOperate");
            coordinator.Tick(0.1f);
            Assert.AreEqual(LearningCondition.None, coordinator.State.Frame.PendingConditions);
        }

        [UnityTest]
        public IEnumerator 形式切替は操作位置と解説を維持して旧演出終了を拒否する()
        {
            Assert.IsNotNull(Find<RectTransform>("GuideFocus_value"));
            StringAssert.Contains("0", Find<Text>("Narration").text);
            Press("FakeOperate");
            var old = coordinator.State.Frame.Token;
            Assert.AreEqual(1, coordinator.State.Frame.After.Position);
            StringAssert.Contains("1", Find<Text>("Narration").text);
            Assert.IsFalse(Find<Button>("GuideNext").interactable);
            Press("GuideBlackboard");
            Assert.IsTrue(coordinator.State.IsPaused);
            Assert.AreEqual(1, adapter.EnterCount, "画面再構築でシナリオを再適用しない");
            StringAssert.Contains("黒板：1", Find<Text>("FakeValue").text);
            coordinator.Receive(LearningFlowSignal.AnimationCompleted(old));
            Assert.AreEqual(LearningCondition.AnimationCompleted, coordinator.State.Frame.PendingConditions);
            Press("GuidePauseResume");
            coordinator.Tick(0.1f);
            Press("GuideNext");
            Assert.AreEqual(LearningPhase.Reveal, coordinator.State.Frame.Phase);
            Assert.IsNull(Find<RectTransform>("GuideFocus_value"));
            Press("GuideBack");
            Assert.AreEqual(LearningRunStatus.Reviewing, coordinator.State.Status);
            Assert.IsNull(Find<Button>("FakeOperate"));
            Assert.AreEqual(1, adapter.Position.Position, "履歴は元のモデルを変更しない");
            Press("GuideNext");
            Assert.AreEqual(LearningPhase.Reveal, coordinator.State.Frame.Phase);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 自動進行は操作待ちを越えず最終確認の答え強調を隠す()
        {
            Press("GuideAuto");
            coordinator.Tick(100f);
            Assert.AreEqual(LearningPhase.Act, coordinator.State.Frame.Phase);
            OperateAndComplete();
            coordinator.TogglePause();
            coordinator.Tick(100f);
            Assert.AreEqual(LearningPhase.Act, coordinator.State.Frame.Phase);
            coordinator.TogglePause();
            coordinator.Tick(100f);
            coordinator.Tick(100f);
            Assert.AreEqual(LearningPhase.Reveal, coordinator.State.Frame.Phase);
            coordinator.Tick(100f);
            coordinator.Tick(100f);
            Assert.AreEqual(LearningPhase.Check, coordinator.State.Frame.Phase);
            Assert.IsTrue(coordinator.State.Frame.HideAnswerAids);
            Assert.IsNull(Find<Text>("FakeAnswerAid"));
            Assert.IsNull(Find<RectTransform>("GuideFocus_value"));
            Assert.IsNull(Find<Button>("GuideDetail"));
            Assert.IsNotNull(Find<Text>("FakeQuestion"));
            Assert.IsNotNull(coordinator.State.Question);
            var id = coordinator.State.Question.InstanceId;
            Press("GuideBlackboard");
            Assert.AreEqual(id, coordinator.State.Question.InstanceId);
            Assert.IsNotNull(Find<Text>("FakeQuestion"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator 自由実験で変更後は明示的な復元を要求する()
        {
            Press("GuideFreeMode");
            adapter.FreeChange();
            Press("GuideGuidedMode");
            Assert.AreEqual(LearningMode.FreeExperiment, coordinator.State.Mode);
            StringAssert.Contains("状態が変化", coordinator.Error);
            Press("GuideRestore");
            Assert.AreEqual(LearningMode.Guided, coordinator.State.Mode);
            Assert.AreEqual(0, adapter.Position.Position);
            Assert.IsNull(coordinator.Error);
            Assert.IsNotNull(Find<Button>("FakeOperate"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator 保存と再挑戦の初回成績は画面を閉じても二重計上しない()
        {
            coordinator.RequestClose();
            var store = new MemoryGuidedProgressStore();
            var score = new UnsavedExerciseProgress();
            adapter = new Fake();
            var definition = GuidedLessonParser.Parse(Guide, LessonId.Parse("math.test.guide"), Texts, "fake");
            coordinator = GuidedLessonCoordinator.Create(definition, Texts, adapter, new GuidedProgressBridge(store, score));
            OperateAndComplete();
            Press("GuideNext");
            Press("GuideNext");
            var run = coordinator.State.RunId;
            coordinator.Receive(LearningFlowSignal.Answer(coordinator.State.Frame.Token, coordinator.State.Question.InstanceId, false));
            Assert.AreEqual(1, score.Score("fake").Attempts);
            Assert.AreEqual(LearningPhase.Remedy, coordinator.State.Frame.Phase);
            var at = adapter.Position;
            coordinator.RequestClose();
            adapter = new Fake();
            Assert.IsTrue(adapter.TryRestore(at, out _));
            coordinator = GuidedLessonCoordinator.Create(definition, Texts, adapter, new GuidedProgressBridge(store, score));
            Assert.AreEqual(run, coordinator.State.RunId);
            Assert.AreEqual(LearningPhase.Remedy, coordinator.State.Frame.Phase);
            Assert.AreEqual(0, adapter.EnterCount, "復元時にシナリオを再実行しない");
            Press("GuideRetry");
            coordinator.Receive(LearningFlowSignal.Answer(coordinator.State.Frame.Token, coordinator.State.Question.InstanceId, true));
            Assert.AreEqual(1, score.Score("fake").Attempts);
            Assert.AreEqual(0, score.Score("fake").Correct);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 既存成績の保存失敗を完了扱いせず再送を停止する()
        {
            coordinator.RequestClose();
            var store = new MemoryGuidedProgressStore();
            var progress = new FailedCheckedProgress();
            var bridge = new GuidedProgressBridge(store, progress);
            adapter = new Fake();
            var definition = GuidedLessonParser.Parse(Guide, LessonId.Parse("math.test.guide"), Texts, "fake");
            coordinator = GuidedLessonCoordinator.Create(definition, Texts, adapter, bridge);
            OperateAndComplete();
            Press("GuideNext");
            Press("GuideNext");
            var answer = LearningFlowSignal.Answer(coordinator.State.Frame.Token, coordinator.State.Question.InstanceId, true);
            coordinator.Receive(answer);
            Assert.AreEqual(1, progress.Attempts);
            Assert.IsTrue(bridge.Journal.Blocked);
            Assert.IsNotNull(coordinator.Error);
            Assert.AreEqual(GuidedRecordIntent.Pending, store.Load().Intents.Values.Single());
            coordinator.Receive(answer);
            Assert.AreEqual(1, progress.Attempts);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 最終問題中断の復元では復習を準備して別問題を出す()
        {
            coordinator.RequestClose();
            var store = new MemoryGuidedProgressStore();
            var score = new UnsavedExerciseProgress();
            adapter = new Fake();
            var id = LessonId.Parse("math.test.guide");
            var definition = GuidedLessonParser.Parse(Guide, id, Texts, "fake");
            coordinator = GuidedLessonCoordinator.Create(definition, Texts, adapter, new GuidedProgressBridge(store, score));
            OperateAndComplete();
            Press("GuideNext");
            Press("GuideNext");
            var original = coordinator.State.Question.Fingerprint;
            var at = adapter.Position;
            coordinator.RequestClose();
            var saved = store.Load().Lessons[id];
            Assert.IsFalse(saved.PhasePrepared);
            Assert.AreEqual(LearningPhase.Remedy, saved.Phase);
            Assert.IsNull(saved.Question);
            adapter = new Fake();
            Assert.IsTrue(adapter.TryRestore(at, out _));
            coordinator = GuidedLessonCoordinator.Create(definition, Texts, adapter, new GuidedProgressBridge(store, score));
            Assert.AreEqual(1, adapter.EnterCount);
            Assert.IsTrue(store.Load().Lessons[id].PhasePrepared);
            Press("GuideRetry");
            Assert.AreNotEqual(original, coordinator.State.Question.Fingerprint);
            Assert.AreEqual(0, score.Score("fake").Attempts);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 最終問題のマスク失敗時は表示を停止し進めない()
        {
            OperateAndComplete();
            Press("GuideNext");
            adapter.MaskAllowed = false;
            Press("GuideNext");
            Assert.IsTrue(coordinator.State.IsPaused);
            StringAssert.Contains("安全な最終問題", coordinator.Error);
            Assert.IsNull(Find<Text>("FakeQuestion"), "安全を確認できないときは一切表示しない");
            Assert.IsFalse(Find<Button>("GuideNext").interactable);
            yield return null;
        }
    }
}
