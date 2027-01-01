using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Algo.Core;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
using ILW.Learning.Core.Guided;
using ILW.Lessons.Math.Sets;
using ILW.Lessons.Physics.Electrostatics;
using ILW.Models.Math.Sets;
using ILW.Tests.Pure.Architecture;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    public sealed class GuidedPilotSourceTests
    {
        [TestCase(PacingMode.Manual)]
        [TestCase(PacingMode.Auto)]
        public void RelationAllSteps(PacingMode pacing) =>
            Run(() => new GuidedRelationSource(GuidedRelationContent.Parse(LessonTestData.Load(BinaryRelationLesson.IdText).GuidedLearning)), pacing, RelationGrade);

        [Test]
        public void RelationEveryCheckRecoversAndRetriesWithoutChangingQuestion()
        {
            Run(() => new GuidedRelationSource(GuidedRelationContent.Parse(LessonTestData.Load(BinaryRelationLesson.IdText).GuidedLearning)),
                PacingMode.Manual, RelationGrade, failGuidedChecks:true);
        }

        [TestCase(PacingMode.Manual)]
        [TestCase(PacingMode.Auto)]
        public void BubbleAllSteps(PacingMode pacing)
        {
            var path = Path.Combine(AsmdefCatalog.FindProjectRoot(), "Assets", "ILW", "Resources", "Lab", "Algorithms", "info.sort.bubble", "content.json");
            var content = GuidedBubbleContent.Parse(AlgorithmContent.Parse(File.ReadAllText(path),path,null,null));
            Run(() => new GuidedBubbleSource(content),pacing,BubbleGrade);
        }

        [TestCase(PacingMode.Manual)]
        [TestCase(PacingMode.Auto)]
        public void CoulombAllSteps(PacingMode pacing) =>
            Run(() => new GuidedCoulombSource(GuidedCoulombContent.Parse(LessonTestData.Load(CoulombLesson.IdText))),pacing,CoulombGrade);

        [Test]
        public void FreeRelationRestoresAfterMatrixResize()
        {
            var src=new GuidedRelationSource(GuidedRelationContent.Parse(LessonTestData.Load(BinaryRelationLesson.IdText).GuidedLearning));
            FreeRoundtrip(src,()=>{src.TogglePair(0,1);src.ResizeFree(4);});
        }
        [Test]
        public void FreeBubbleRestoresAfterNewArrayAndVariant()
        {
            var path=Path.Combine(AsmdefCatalog.FindProjectRoot(),"Assets","ILW","Resources","Lab","Algorithms","info.sort.bubble","content.json");
            var d=AlgorithmContent.Parse(File.ReadAllText(path),path,null,null);
            var src=new GuidedBubbleSource(GuidedBubbleContent.Parse(d));
            FreeRoundtrip(src,()=>{src.SetFreeInput("early",new[]{3,2,1},d.MinSize,d.MaxSize);src.SeekFree(1);});
        }
        [Test]
        public void FreeCoulombRestoresAndRejectsZeroDistance()
        {
            var src=new GuidedCoulombSource(GuidedCoulombContent.Parse(LessonTestData.Load(CoulombLesson.IdText)));
            FreeRoundtrip(src,()=>{Assert.Throws<ArgumentException>(()=>src.ApplyFreeSetting(new CoulombSetting(1,2,0)));
                src.ApplyFreeSetting(new CoulombSetting(-2,2,10));});
        }
        private static void FreeRoundtrip<TScenario,TState>(GuidedPilotSource<TScenario,TState> src,Action change)
            where TScenario:class where TState:class
        {
            var flow=new LearningFlowController(src.Definition);flow.Start(src.Position);
            Assert.IsTrue(src.TryPrepare(flow.State.Frame,flow.CurrentPhaseDefinition,out var reason),reason);
            Assert.IsTrue(flow.BindSource(flow.State.Frame.Token,src.Position));
            var position=src.Position;var fingerprint=src.InputFingerprint;
            flow.SetMode(LearningMode.FreeExperiment);
            change();
            Assert.IsFalse(flow.ReturnFromFreeExperiment(LearningMode.Guided,src.Position));
            Assert.IsTrue(src.TryRestore(position));
            Assert.Greater(src.Position.Revision,position.Revision);
            Assert.AreEqual(fingerprint,src.InputFingerprint);
            Assert.IsTrue(flow.ReturnFromRestoredFreeExperiment(LearningMode.Guided,src.Position));
            Assert.AreEqual(src.Position,flow.State.LiveSource);
        }

        private static void Run<TScenario,TState>(Func<GuidedPilotSource<TScenario,TState>> create,PacingMode pacing,
            Func<TState,GuidedAssessmentDefinition,bool> grade, bool failGuidedChecks=false) where TScenario:class where TState:class
        {
            var source=create();
            var flow = new LearningFlowController(source.Definition);
            flow.Start(source.Position); flow.SetPacing(pacing);
            var steps = new HashSet<string>();
            var failed = new Dictionary<string,string>();
            var retried = new HashSet<string>();
            var finals = new HashSet<string>();
            var guidedFailed = new Dictionary<string,string>();
            var guidedRetried = new HashSet<string>();
            for (int i=0; i<500 && flow.State.Status!=LearningRunStatus.Finished;i++)
            {
                var frame = flow.State.Frame;
                var phase = flow.CurrentPhaseDefinition;
                steps.Add(frame.StepId);
                Assert.IsTrue(source.TryPrepare(frame,phase,out var reason),frame.StepId+" "+frame.Phase+" "+reason);
                if (!source.Position.Equals(flow.State.LiveSource))
                    Assert.IsTrue(flow.BindSource(frame.Token,source.Position),frame.StepId+" bind");
                frame=flow.State.Frame;
                var position=source.Position;
                var fingerprint=source.InputFingerprint;

                // 表示切替で論理状態の再設定や問題の再抽選を行わない。
                flow.SetPresentation(PresentationStyle.Blackboard);
                Assert.IsTrue(source.TryPrepare(flow.State.Frame,phase,out reason),reason);
                Assert.AreEqual(position,source.Position);
                Assert.AreEqual(fingerprint,source.InputFingerprint);
                flow.SetPresentation(PresentationStyle.Simulator);
                if (flow.State.IsPaused) flow.Resume();
                frame=flow.State.Frame;
                VerifyRestore(create,source,flow);

                if(frame.Phase==LearningPhase.Reveal && source.Definition.StepsById[frame.StepId].Phases.Any(p=>p.Phase==LearningPhase.Predict))
                    Assert.IsNotEmpty(frame.VerifiedPredictions);
                if ((frame.PendingConditions & LearningCondition.AcceptedOperation)!=0)
                {
                    var token=frame.Token;
                    Assert.IsFalse(flow.Next(),"操作待ちのスキップ");
                    Assert.IsTrue(source.TryOperate(frame,phase,out reason),frame.StepId+" "+reason);
                    Assert.IsFalse(source.TryOperate(frame,phase,out _),"操作の重複");
                    Assert.IsTrue(flow.Accept(LearningFlowSignal.OperationAccepted(token,source.Position)).Accepted);
                    Assert.IsFalse(flow.Accept(LearningFlowSignal.AnimationCompleted(token)).Accepted);
                    Assert.IsTrue(source.TryAt(position,out _),"履歴の操作前位置");
                    frame=flow.State.Frame;
                    VerifyRestore(create,source,flow);
                }
                if ((frame.PendingConditions & (LearningCondition.PredictionSubmitted|LearningCondition.AnswerSubmitted))!=0)
                {
                    Assert.IsFalse(flow.Next(),"回答待ちのスキップ");
                    var assessment=source.Definition.Assessments[frame.AssessmentRef];
                    var q=flow.State.Question;
                    if (q==null)
                    {
                        q=source.NewQuestion(frame);
                        Assert.IsTrue(flow.Accept(LearningFlowSignal.QuestionReady(frame.Token,q)).Accepted,frame.StepId+" question");
                    }
                    VerifyRestore(create,source,flow);
                    Assert.IsTrue(grade(source.Current,assessment),assessment.EvaluatorId);
                    bool correct=true;
                    if (assessment.Visibility==LearningAssessmentVisibility.Final)
                    {
                        finals.Add(frame.StepId);
                        Assert.IsTrue(frame.HideAnswerAids);
                        Assert.IsEmpty(frame.VerifiedPredictions);
                        Assert.IsNull(frame.NarrationKey);
                        Assert.IsNull(frame.DetailKey);
                        Assert.IsEmpty(frame.FocusIds);
                        if (!failed.ContainsKey(frame.StepId))
                        {
                            failed.Add(frame.StepId,q.Fingerprint);
                            correct=false;
                        }
                        else
                        {
                            Assert.AreNotEqual(failed[frame.StepId],q.Fingerprint,"同じ最終問題を再出題");
                            retried.Add(frame.StepId);
                        }
                    }
                    else if(failGuidedChecks && frame.Phase==LearningPhase.Check)
                    {
                        if(!guidedFailed.TryGetValue(frame.StepId,out var original))
                        {guidedFailed.Add(frame.StepId,q.Fingerprint);correct=false;}
                        else
                        {Assert.AreEqual(original,q.Fingerprint,"通常確認の再挑戦は元の問題");guidedRetried.Add(frame.StepId);}
                    }
                    var token=flow.State.Frame.Token;
                    var signal=frame.Phase==LearningPhase.Predict?
                        LearningFlowSignal.Prediction(token,q.InstanceId,correct):
                        LearningFlowSignal.Answer(token,q.InstanceId,correct);
                    var answer=flow.Accept(signal);
                    Assert.IsTrue(answer.Accepted,frame.StepId+" answer "+answer.Reason);
                    Assert.IsFalse(flow.Accept(signal).Accepted,"回答の重複");
                    if ((retried.Contains(frame.StepId) || guidedRetried.Contains(frame.StepId)) && correct)
                    {
                        Assert.IsFalse(flow.State.Assessment.FirstTryCorrect.Value);
                        Assert.IsTrue(flow.State.Assessment.EventuallyCorrect);
                        Assert.AreEqual(2,flow.State.Assessment.AttemptCount);
                    }
                    if (!correct) continue;
                }
                frame=flow.State.Frame;
                if ((frame.PendingConditions & LearningCondition.AnimationCompleted)!=0)
                {
                    Assert.IsFalse(flow.Next(),"演出待ちのスキップ");
                    Assert.IsTrue(flow.Accept(LearningFlowSignal.AnimationCompleted(frame.Token)).Accepted);
                }
                VerifyRestore(create,source,flow);
                if (flow.State.Status==LearningRunStatus.AwaitingRetry)
                {
                    Assert.IsTrue(flow.Retry()); continue;
                }
                Assert.AreEqual(LearningRunStatus.Completed,flow.State.Status,frame.StepId+" "+frame.Phase);
                Assert.IsTrue(pacing==PacingMode.Manual ? flow.Next():flow.Tick());
            }
            Assert.AreEqual(LearningRunStatus.Finished,flow.State.Status);
            Assert.AreEqual(source.Definition.Steps.Count,steps.Count);
            Assert.IsNotEmpty(finals);
            CollectionAssert.AreEquivalent(finals,retried);
            if(failGuidedChecks)
            {
                Assert.AreEqual(11,guidedFailed.Count);
                CollectionAssert.AreEquivalent(guidedFailed.Keys,guidedRetried);
            }
        }

        private static void VerifyRestore<TScenario,TState>(Func<GuidedPilotSource<TScenario,TState>> create,
            GuidedPilotSource<TScenario,TState> current, LearningFlowController flow) where TScenario:class where TState:class
        {
            var checkpoint=flow.Checkpoint(current.InputFingerprint);
            var restored=create();
            Assert.IsTrue(restored.TryLoadCheckpoint(checkpoint),checkpoint.StepId+" "+checkpoint.Phase+" "+checkpoint.InputFingerprint);
            var resume=new LearningFlowController(restored.Definition);
            Assert.IsTrue(resume.TryRestore(checkpoint,restored.Position,restored.InputFingerprint));
            Assert.IsTrue(resume.State.IsPaused);
            Assert.AreEqual(flow.State.Status,resume.State.Status);
            Assert.AreEqual(flow.State.Frame.PendingConditions,resume.State.Frame.PendingConditions);
            Assert.AreEqual(current.InputFingerprint,restored.InputFingerprint);
            Assert.AreEqual(flow.State.Question?.Fingerprint,resume.State.Question?.Fingerprint);
            Assert.IsFalse(resume.State.Frame.Token.Equals(flow.State.Frame.Token));
        }

        private static bool RelationGrade(GuidedRelationState state,GuidedAssessmentDefinition a)
        {
            var r=state.Result;
            var properties=GuidedRelationAssessment.CheckProperties(r).Where(p=>p.Holds).Select(p=>p.Property);
            switch(a.EvaluatorId)
            {
                case "relation.element-count": return GuidedRelationAssessment.GradeElementCount(r,r.Set.Size);
                case "relation.properties": return GuidedRelationAssessment.GradeProperties(r,properties);
                case "relation.symmetric-antisymmetric": return GuidedRelationAssessment.GradeSymmetryPair(r,properties.Where(p=>p==RelationProperty.Symmetric||p==RelationProperty.Antisymmetric));
                case "relation.transitive-additions": return GuidedRelationAssessment.GradeTransitiveAdditions(r,GuidedRelationAssessment.TransitiveAdditions(r));
                case "relation.partition": return GuidedRelationAssessment.GradePartition(r,r.Equivalence.IsEquivalence,r.Equivalence.Classes);
                case "relation.contains-reverse": return GuidedRelationAssessment.GradeBoolean(r,a.EvaluatorId,r.Relation.Contains(1,0));
                case "relation.is-equivalence": return GuidedRelationAssessment.GradeBoolean(r,a.EvaluatorId,r.Equivalence.IsEquivalence);
                case "relation.reflexive": return GuidedRelationAssessment.GradeBoolean(r,a.EvaluatorId,properties.Contains(RelationProperty.Reflexive));
                case "relation.symmetric": return GuidedRelationAssessment.GradeBoolean(r,a.EvaluatorId,properties.Contains(RelationProperty.Symmetric));
                case "relation.antisymmetric": return GuidedRelationAssessment.GradeBoolean(r,a.EvaluatorId,properties.Contains(RelationProperty.Antisymmetric));
                case "relation.transitive": return GuidedRelationAssessment.GradeBoolean(r,a.EvaluatorId,properties.Contains(RelationProperty.Transitive));
                default: return false;
            }
        }

        private static bool BubbleGrade(GuidedBubbleState state,GuidedAssessmentDefinition a)
        {
            var s=state.Scenario;
            switch(a.EvaluatorId)
            {
                case "bubble.next": return s.GradeSwap(s.Trace.EventAt(s.FocusPosition+1)?.Kind==EventKind.Swap);
                case "bubble.next-state": return s.GradeNextState(s.AfterDecision.Values);
                case "bubble.cost": return s.GradeCounts(s.Trace.Totals.Comparisons,s.Trace.Totals.Swaps);
                case "bubble.state": return s.GradeState(s.After.Values);
                case "bubble.fixed-index": return s.GradeFixedIndex(s.FocusEvent.A);
                case "bubble.counts": return s.GradeCounts(s.Trace.Totals.Comparisons,s.Trace.Totals.Swaps);
                case "bubble.origin-order": return s.GradeOrders(s.Origins.OriginsAt(s.Trace.Length));
                default: return false;
            }
        }

        private static bool CoulombGrade(GuidedCoulombState state,GuidedAssessmentDefinition a)
        {
            var s=state.Scenario; var r=s.After;
            switch(a.EvaluatorId)
            {
                case "coulomb.direction": return s.GradeDirection(r.Kind);
                case "coulomb.ratio": return s.Comparison.Ratio.HasValue && s.GradeRatio(s.Comparison.Ratio.Value);
                case "coulomb.reaction": return s.GradeReaction(System.Math.Sign(r.ForceOn1.X),System.Math.Sign(r.ForceOn2.X),true);
                case "coulomb.si": return s.GradeSi(r.Q1,r.Q2,r.Distance,r.Magnitude);
                default: return false;
            }
        }
    }
}
