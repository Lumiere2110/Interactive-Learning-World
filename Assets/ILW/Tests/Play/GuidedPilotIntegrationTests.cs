using System;
using System.Collections;
using System.Linq;
using ILW.Game;
using ILW.Lab.Content;
using ILW.Lab.Runtime;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.Lessons.Math.Sets;
using ILW.LessonViews.Math.Sets;
using ILW.Lessons.Physics.Electrostatics;
using ILW.LessonViews.Physics.Electrostatics;
using ILW.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    // 実教材Adapterの表示・論理同期の通過試験。採点の正答内容はPure全ステップ試験で検証する。
    public sealed class GuidedPilotIntegrationTests
    {
        private GuidedLessonCoordinator guide;
        private MemoryGuidedProgressStore store;
        private bool oldSmall;
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            oldSmall=UiKit.SmallScreen;UiKit.SmallScreen=false;store=new MemoryGuidedProgressStore();
            GuidedPilotHost.StoreFactory=()=>store;
            yield return null;
        }
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if(guide!=null) UnityEngine.Object.Destroy(guide.gameObject);
            GuidedPilotHost.StoreFactory=null;UiKit.SmallScreen=oldSmall;
            yield return null;
        }

        private T Find<T>(string name) where T:Component=>guide.GetComponentsInChildren<T>().FirstOrDefault(x=>x.name==name);
        private void Press(string name)
        {
            var button=Find<Button>(name);
            Assert.IsNotNull(button,name);
            Assert.IsTrue(button.interactable,name);
            button.onClick.Invoke();
            Assert.IsNull(guide.Error,guide.Error);
        }
        private static LessonDefinition Lesson(string id)
        {
            var asset=Resources.Load<TextAsset>("Lessons/"+id);
            Assert.IsNotNull(asset,id);
            return LessonDefinitionParser.Parse(asset.text,id);
        }
        private void Open(int index)
        {
            if(index==0)
            {
                var d=Lesson(BinaryRelationLesson.IdText);
                guide=GuidedPilotHost.Open(d.GuidedLearning,d.Texts,new GuidedRelationAdapter(GuidedRelationContent.Parse(d.GuidedLearning)),new UnsavedExerciseProgress(),false);
            }
            else if(index==1)
            {
                var asset=Resources.Load<TextAsset>("Lab/Algorithms/info.sort.bubble/content");
                Assert.IsNotNull(asset);
                var d=AlgorithmContent.Parse(asset.text,"info.sort.bubble/content.json",null,null);
                guide=GuidedPilotHost.Open(d.GuidedLearning,d.Texts,new GuidedBubbleAdapter(d,f=>GameBootstrap.LoadLabCode(d.Id,f)),new UnsavedExerciseProgress(),false);
            }
            else
            {
                var d=Lesson(CoulombLesson.IdText);
                guide=GuidedPilotHost.Open(d.GuidedLearning,d.Texts,new GuidedCoulombAdapter(GuidedCoulombContent.Parse(d)),new UnsavedExerciseProgress(),false);
            }
            Assert.IsNull(guide.Error,guide.Error);
        }

        private void ReachFirstFinal() => AdvanceUntil(s=>s.Frame.HideAnswerAids && s.Status==LearningRunStatus.AwaitingCondition);

        private void AdvanceUntil(Func<LearningRunState,bool> target)
        {
            for(int i=0;i<300;i++)
            {
                Assert.IsNull(guide.Error,guide.Error);
                var s=guide.State;
                if(target(s))return;
                if((s.Frame.PendingConditions&LearningCondition.AcceptedOperation)!=0){Press("ApplyOperation");continue;}
                if((s.Frame.PendingConditions&LearningCondition.AnimationCompleted)!=0){guide.Tick(1);continue;}
                if(s.Question!=null && (s.Frame.PendingConditions&(LearningCondition.PredictionSubmitted|LearningCondition.AnswerSubmitted))!=0)
                {
                    // 描画・通知の試験では回答内容を注入。各教材の採点器・入力値はPureテストで別途検証。
                    guide.Receive(s.Frame.Phase==LearningPhase.Predict?
                        LearningFlowSignal.Prediction(s.Frame.Token,s.Question.InstanceId,true):
                        LearningFlowSignal.Answer(s.Frame.Token,s.Question.InstanceId,true));
                    continue;
                }
                if(s.Status==LearningRunStatus.Completed){Press("GuideNext");continue;}
                Assert.Fail("予期しない状態："+s.Frame.StepId+" "+s.Status);
            }
            Assert.Fail("対象の学習状態に到達できない");
        }

        [UnityTest]
        public IEnumerator ThreeRealAdaptersSwitchAndResumeWithoutAnswerLeak()
        {
            for(int i=0;i<3;i++)
            {
                Open(i);
                ReachFirstFinal();
                var token=guide.State.Frame.Token;
                var question=guide.State.Question;
                Assert.IsNotNull(question);
                Assert.IsNull(Find<Text>("ResultSummary"));
                Assert.IsNull(Find<Text>("Counters"));
                Assert.IsNull(Find<Text>("CodeLine"));
                Assert.IsNull(Find<Text>("Force"));
                Assert.IsNull(Find<Text>("Ratio"));
                Assert.IsNull(Find<Button>("Hint"));
                Assert.IsFalse(guide.GetComponentsInChildren<RectTransform>().Any(t=>t.name.StartsWith("GuideFocus_")));
                Assert.IsNotNull(Find<Text>(i==0?"SetLabels":i==1?"Variant":"AfterSetting"));
                Press("GuideBlackboard");
                Assert.AreEqual(question.InstanceId,guide.State.Question.InstanceId);
                Assert.IsFalse(token.Equals(guide.State.Frame.Token));
                Assert.IsNull(Find<Button>("Hint"));
                guide.RequestClose();
                yield return null;
                Open(i);
                Assert.AreEqual(LearningPhase.Remedy,guide.State.Frame.Phase);
                Assert.AreEqual(LearningRunStatus.AwaitingRetry,guide.State.Status);
                Assert.IsTrue(guide.State.IsPaused);
                Press("GuideRetry");
                Assert.IsNotNull(guide.State.Question);
                Assert.AreNotEqual(question.Fingerprint,guide.State.Question.Fingerprint);
                guide.RequestClose();
                yield return null;
            }
            Assert.AreEqual(3,store.Load().Lessons.Count);
        }

        [UnityTest]
        public IEnumerator RelationDisplaysCounterexampleClosureAndClassesFromSameModel()
        {
            Open(0);
            AdvanceUntil(s=>s.Frame.StepId=="relation.symmetric" && s.Frame.Phase==LearningPhase.Reveal);
            // mutualから(2,1)を削除したため、元の対は1、逆向きの欠落対は0。
            var present=Find<Button>("Cell_0_1");var missing=Find<Button>("Cell_1_0");
            Assert.AreEqual("1",present.GetComponentInChildren<Text>().text);
            Assert.AreEqual("0",missing.GetComponentInChildren<Text>().text);
            Assert.AreEqual(present.targetGraphic.GetComponent<Image>().color,missing.targetGraphic.GetComponent<Image>().color);
            Assert.IsNotNull(Find<RectTransform>("MissingEdge"));
            StringAssert.Contains("対称律：不成立",Find<Text>("ResultSummary").text);
            StringAssert.DoesNotContain("反射律",Find<Text>("ResultSummary").text);
            Press("GuideBlackboard");
            Assert.AreEqual("0",Find<Button>("Cell_1_0").GetComponentInChildren<Text>().text);
            Assert.IsNotNull(Find<RectTransform>("MissingEdge"));
            if(guide.State.IsPaused)Press("GuidePauseResume");

            AdvanceUntil(s=>s.Frame.StepId=="relation.closure" && s.Frame.Phase==LearningPhase.Reveal);
            Assert.AreEqual("1",Find<Button>("Cell_0_2").GetComponentInChildren<Text>().text);
            StringAssert.Contains("Warshall",Find<Text>("ResultSummary").text);
            StringAssert.Contains("中継点",Find<Text>("ResultSummary").text);
            Press("GuideNext");
            Assert.AreEqual(LearningPhase.Check,guide.State.Frame.Phase);
            // 確認では元の関係に戻す。追加すべき対を1として表示しない。
            Assert.AreEqual("0",Find<Button>("Cell_0_2").GetComponentInChildren<Text>().text);
            Assert.IsNull(Find<Text>("ResultSummary"));

            AdvanceUntil(s=>s.Frame.StepId=="relation.classes" && s.Frame.Phase==LearningPhase.Reveal);
            Assert.IsNotNull(Find<Text>("ResultSummary"));
            StringAssert.Contains("同値類",Find<Text>("ResultSummary").text);
            Press("GuideNext");
            Assert.IsNull(Find<Text>("ResultSummary"));
            ReachFirstFinal();
            Assert.IsNull(Find<Text>("ResultSummary"));
            Assert.IsNull(Find<RectTransform>("MissingEdge"));
            Assert.IsNotNull(Find<Text>("SetLabels"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator CrashDuringFinalNeverReusesExposedQuestion()
        {
            Open(0);ReachFirstFinal();
            var old=guide.State.Question.Fingerprint;
            // RequestCloseを通らない異常終了を再現。最後に保存した未提出問題からの復元。
            UnityEngine.Object.Destroy(guide.gameObject);
            yield return null;
            Open(0);
            Assert.AreEqual(LearningPhase.Remedy,guide.State.Frame.Phase);
            Assert.AreEqual(LearningRunStatus.AwaitingRetry,guide.State.Status);
            Press("GuideRetry");
            Assert.AreNotEqual(old,guide.State.Question.Fingerprint);
        }

        [UnityTest]
        public IEnumerator RealRelationEntryPreservesNormalLessonSnapshot()
        {
            var d=Lesson(BinaryRelationLesson.IdText);
            var session=new LessonSession(new BinaryRelationLesson(),d,new LessonContext());
            var stage=new GameObject("PilotEntryStage");
            var panel=LessonPanel.Create();
            try
            {
                panel.Open(session,stage.transform,new UnsavedExerciseProgress());
                var snapshot=session.Snapshot;
                var entry=panel.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name=="PilotResume");
                Assert.IsNotNull(entry);
                entry.onClick.Invoke();
                guide=UnityEngine.Object.FindFirstObjectByType<GuidedLessonCoordinator>();
                Assert.IsNotNull(guide);
                Assert.IsFalse(stage.activeSelf);
                Assert.IsNull(guide.Error);
                Press("ApplyOperation");
                guide.RequestClose();
                Assert.IsTrue(stage.activeSelf);
                Assert.IsTrue(panel.IsOpen);
                Assert.AreSame(snapshot,session.Snapshot);
            }
            finally
            {
                panel.Close();session.End();
                UnityEngine.Object.Destroy(panel.gameObject);
                UnityEngine.Object.Destroy(stage);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator RelationMatrixFreeEditRestoresActualSourceAndEmptyAnswerDoesNotGrade()
        {
            Open(0);
            var original=guide.State.LiveSource;
            Press("GuideFreeMode");
            Press("Cell_0_1");
            guide.SetMode(LearningMode.Guided);
            Assert.AreEqual(LearningMode.FreeExperiment,guide.State.Mode);
            Press("GuideRestore");
            Assert.Greater(guide.State.LiveSource.Revision,original.Revision);
            if(guide.State.IsPaused)Press("GuidePauseResume");
            Press("ApplyOperation");
            for(int k=0;k<20&&(guide.State.Frame.PendingConditions&LearningCondition.AnimationCompleted)!=0;k++) guide.Tick(1);
            Press("GuideNext");Press("GuideNext");
            Assert.AreEqual(LearningPhase.Check,guide.State.Frame.Phase);
            var q=guide.State.Question.InstanceId;
            var field=Find<InputField>("AnswerInput");
            Assert.IsNotNull(field);
            field.text="12";
            Press("GuideBlackboard");
            Assert.AreEqual("12",Find<InputField>("AnswerInput").text);
            Find<InputField>("AnswerInput").text="";
            Press("SubmitAnswer");
            Assert.AreEqual(q,guide.State.Question.InstanceId);
            Assert.AreEqual(0,guide.State.Assessment.AttemptCount);
            yield return null;
        }
    }
}
