using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Lab.Content;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;
using ILW.Tests.Pure.Architecture;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    public class GuidedLearningTests
    {
        private static readonly LessonId Id = LessonId.Parse("math.test.sample");
        private static readonly Dictionary<string, string> Texts = new Dictionary<string, string>
        { ["short"] = "短い説明", ["detail"] = "詳しい説明", ["review"] = "復習" };

        // 純C#のFake教材。実教材や手書きの採点正解を追加しない。
        internal const string Guide = @"{
          ""format"":1,""startStepId"":""demo.predict"",
          ""scenarios"":{""input"":{""adapter"":""fake"",""value"":1},""review-input"":{""adapter"":""fake"",""value"":2}},
          ""recoveries"":{
            ""general"":{""scenarioRef"":""review-input"",""explanationKey"":""review"",""focusIds"":[],""waitFor"":[]},
            ""specific"":{""explanationKey"":""review"",""focusIds"":[""item""],""waitFor"":[""accepted-operation""]}},
          ""equivalentPools"":{""same-level"":{""generatorId"":""fake""}},
          ""assessments"":{
            ""prediction"":{""evaluatorId"":""fake"",""kindId"":""predict"",""questionGroupId"":""p"",""inputFormat"":""choice"",
              ""seedPolicy"":""fixed"",""visibility"":""guided"",""recoveryRefs"":{""unknown"":""general""}},
            ""final"":{""evaluatorId"":""fake"",""kindId"":""check"",""questionGroupId"":""gate"",""inputFormat"":""choice"",
              ""seedPolicy"":""distinct-equivalent"",""visibility"":""final"",""equivalentPoolRef"":""same-level"",
              ""recoveryRefs"":{""unknown"":""general"",""known"":""specific""}}},
          ""steps"":[
            {""id"":""demo.predict"",""scenarioRef"":""input"",""phases"":[
              {""phase"":""predict"",""explanationKey"":""short"",""focusIds"":[""item""],""waitFor"":[""prediction-submitted""],""assessmentRef"":""prediction""},
              {""phase"":""act"",""explanationKey"":""short"",""focusIds"":[""item""],""waitFor"":[""accepted-operation"",""animation-completed""],
                ""operation"":{""target"":""item""},""eventSelector"":{""kind"":""move""}},
              {""phase"":""reveal"",""explanationKey"":""short"",""detailKey"":""detail"",""focusIds"":[],""waitFor"":[]}],
             ""next"":""demo.final""},
            {""id"":""demo.final"",""phases"":[
              {""phase"":""check"",""explanationKey"":""short"",""detailKey"":""detail"",""focusIds"":[""answer""],
                ""waitFor"":[""answer-submitted""],""assessmentRef"":""final""}],""next"":null}]}";

        private static GuidedLessonDefinition Parse(string json = Guide) => GuidedLessonParser.Parse(json, Id, Texts, "fake");
        private static LearningSourcePosition At(int position, long revision = 1, string id = "fake") => new LearningSourcePosition(id, revision, position);
        private static LearningFrameToken Token(LearningFlowController c) => c.State.Frame.Token;
        private static LearningFlowController Start(PacingMode pacing = PacingMode.Manual)
        {
            var c = new LearningFlowController(Parse());
            c.SetPacing(pacing);
            c.Start(At(0));
            return c;
        }

        private static void Question(LearningFlowController c, string instance, int seed, string fingerprint)
        {
            Assert.IsTrue(c.Accept(LearningFlowSignal.QuestionReady(Token(c), new LearningQuestion(instance, seed, fingerprint))).Accepted);
        }

        private static void GoToAct(LearningFlowController c)
        {
            Question(c, "p1", 1, "p");
            Assert.IsTrue(c.Accept(LearningFlowSignal.Prediction(Token(c), "p1", false)).Accepted);
            Assert.AreEqual(LearningRunStatus.Completed, c.State.Status, "誤予測でも実験へ進む");
            Assert.IsTrue(c.Next());
            Assert.AreEqual(LearningPhase.Act, c.State.Frame.Phase);
        }

        private static void GoToFinal(LearningFlowController c)
        {
            GoToAct(c);
            Assert.IsTrue(c.Accept(LearningFlowSignal.OperationAccepted(Token(c), At(1, 2))).Accepted);
            Assert.IsTrue(c.Accept(LearningFlowSignal.AnimationCompleted(Token(c))).Accepted);
            Assert.IsTrue(c.Next());
            Assert.AreEqual(LearningPhase.Reveal, c.State.Frame.Phase);
            Assert.IsTrue(c.Next());
            Assert.AreEqual(LearningPhase.Check, c.State.Frame.Phase);
        }

        [Test]
        public void 手動の待機条件は全部満たすまで進めない()
        {
            var c = Start();
            Assert.AreEqual(LearningMode.Guided, c.State.Mode);
            Assert.AreEqual(PresentationStyle.Simulator, c.State.Presentation);
            Assert.AreEqual(PacingMode.Manual, c.State.Pacing);
            Assert.IsFalse(c.Next());
            Assert.IsFalse(c.Tick());
            GoToAct(c);
            var old = Token(c);
            Assert.IsFalse(c.Accept(LearningFlowSignal.AnimationCompleted(old)).Accepted);
            Assert.IsTrue(c.Accept(LearningFlowSignal.OperationAccepted(old, At(1, 2))).Accepted);
            Assert.AreEqual(LearningCondition.AnimationCompleted, c.State.Frame.PendingConditions);
            Assert.AreEqual(At(0), c.State.Frame.Before);
            Assert.AreEqual(At(1, 2), c.State.Frame.After);
            Assert.IsFalse(c.Accept(LearningFlowSignal.AnimationCompleted(old)).Accepted);
            Assert.IsFalse(c.Next());
            var current = Token(c);
            Assert.IsTrue(c.Accept(LearningFlowSignal.AnimationCompleted(current)).Accepted);
            Assert.IsFalse(c.Accept(LearningFlowSignal.AnimationCompleted(current)).Accepted);
            Assert.IsFalse(c.Tick(), "手動");
            Assert.IsTrue(c.Next());
            Assert.AreEqual(LearningPhase.Reveal, c.State.Frame.Phase);
        }

        [Test]
        public void 自動は1回に一段階しか進まず待機と一時停止を尊重する()
        {
            var c = Start(PacingMode.Auto);
            Assert.IsFalse(c.Tick());
            Question(c, "p1", 4, "p");
            c.Pause();
            Assert.IsTrue(c.Accept(LearningFlowSignal.Prediction(Token(c), "p1", true)).Accepted);
            Assert.IsFalse(c.Tick(), "停止中も回答は保持する");
            c.Resume();
            Assert.IsTrue(c.Tick());
            Assert.AreEqual(LearningPhase.Act, c.State.Frame.Phase);
            Assert.IsFalse(c.Tick());
            Assert.IsTrue(c.Accept(LearningFlowSignal.OperationAccepted(Token(c), At(2, 2))).Accepted);
            Assert.IsFalse(c.Tick());
            Assert.IsTrue(c.Accept(LearningFlowSignal.AnimationCompleted(Token(c))).Accepted);
            Assert.IsTrue(c.Tick());
            Assert.AreEqual(LearningPhase.Reveal, c.State.Frame.Phase);
            Assert.IsTrue(c.Tick());
            Assert.AreEqual(LearningPhase.Check, c.State.Frame.Phase);
            Assert.IsFalse(c.Tick());
            Question(c, "f1", 1, "f");
            Assert.IsTrue(c.Accept(LearningFlowSignal.Answer(Token(c), "f1", true)).FirstAnswer);
            Assert.IsTrue(c.Tick());
            Assert.AreEqual(LearningRunStatus.Finished, c.State.Status);
            Assert.IsFalse(c.Tick());
        }

        [Test]
        public void 最終誤答は個別復習して別の同等問題を待ち初回成績を二重計上しない()
        {
            var c = Start(PacingMode.Auto);
            GoToFinal(c);
            Assert.IsTrue(c.State.Frame.HideAnswerAids);
            Assert.IsNull(c.State.Frame.NarrationKey);
            Assert.IsNull(c.State.Frame.DetailKey);
            CollectionAssert.IsEmpty(c.State.Frame.FocusIds);
            Question(c, "f1", 1, "f");
            Assert.IsFalse(c.Accept(LearningFlowSignal.HintShown(Token(c), 1)).Accepted);
            Assert.IsFalse(c.Accept(LearningFlowSignal.Answer(Token(c), "other", true)).Accepted);
            var old = Token(c);
            var first = c.Accept(LearningFlowSignal.Answer(old, "f1", false, "known"));
            Assert.IsTrue(first.Accepted);
            Assert.IsTrue(first.FirstAnswer);
            Assert.AreEqual("specific", c.State.Frame.RecoveryRef);
            Assert.AreEqual(LearningPhase.Remedy, c.State.Frame.Phase);
            Assert.IsFalse(c.State.Frame.HideAnswerAids);
            Assert.IsFalse(c.Accept(LearningFlowSignal.Answer(old, "f1", true)).Accepted);
            Assert.IsFalse(c.Retry());
            Assert.IsTrue(c.Accept(LearningFlowSignal.HintShown(Token(c), 1)).Accepted);
            Assert.IsFalse(c.Accept(LearningFlowSignal.HintShown(Token(c), 1)).Accepted);
            Assert.IsTrue(c.Accept(LearningFlowSignal.OperationAccepted(Token(c), At(3, 3))).Accepted);
            Assert.AreEqual(LearningRunStatus.AwaitingRetry, c.State.Status);
            Assert.IsFalse(c.Tick());
            Assert.IsTrue(c.Retry());
            Assert.IsTrue(c.State.Frame.HideAnswerAids);
            Assert.IsFalse(c.Accept(LearningFlowSignal.QuestionReady(Token(c), new LearningQuestion("f2", 2, "f"))).Accepted);
            Assert.IsFalse(c.Accept(LearningFlowSignal.QuestionReady(Token(c), new LearningQuestion("f1", 3, "other"))).Accepted);
            Question(c, "f2", 2, "other");
            var retry = c.Accept(LearningFlowSignal.Answer(Token(c), "f2", true));
            Assert.IsTrue(retry.Accepted);
            Assert.IsFalse(retry.FirstAnswer);
            Assert.AreEqual(2, c.State.Assessment.AttemptCount);
            Assert.AreEqual(false, c.State.Assessment.FirstTryCorrect);
            Assert.IsTrue(c.State.Assessment.EventuallyCorrect);
            Assert.AreEqual(1, c.State.Assessment.HintsShown);
            Assert.IsTrue(c.Tick());
            Assert.AreEqual(LearningRunStatus.Finished, c.State.Status);
        }

        [Test]
        public void 誤答してもアニメーション完了までは復習に移らない()
        {
            var guide = Guide.Replace("\"waitFor\":[\"answer-submitted\"]",
                "\"waitFor\":[\"answer-submitted\",\"animation-completed\"]");
            var c = new LearningFlowController(Parse(guide));
            c.Start(At(0));
            GoToFinal(c);
            Question(c, "f1", 1, "first");
            Assert.IsTrue(c.Accept(LearningFlowSignal.Answer(Token(c), "f1", false)).Accepted);
            Assert.AreEqual(LearningPhase.Check, c.State.Frame.Phase);
            Assert.IsFalse(c.Next());
            Assert.IsTrue(c.Accept(LearningFlowSignal.AnimationCompleted(Token(c))).Accepted);
            Assert.AreEqual(LearningPhase.Remedy, c.State.Frame.Phase);
            Assert.AreEqual(LearningAssessmentVisibility.Guided, c.State.Frame.AssessmentVisibility);
        }

        [Test]
        public void 同期解説引数のスナップショットは変更されない()
        {
            var c = Start();
            var args = new Dictionary<string, string> { ["value"] = "1" };
            Assert.IsTrue(c.SetNarrationArguments(Token(c), args));
            var frame = c.State.Frame;
            args["value"] = "2";
            Assert.AreEqual("1", frame.NarrationArgs["value"]);
            Assert.IsTrue(c.SetNarrationArguments(Token(c), args));
            Assert.AreEqual("2", c.State.Frame.NarrationArgs["value"]);
            Assert.AreEqual("1", frame.NarrationArgs["value"]);
        }

        [TestCase(null)]
        [TestCase("unclassified")]
        public void 原因不明の誤答には一般復習を利用する(string reason)
        {
            var c = Start();
            GoToFinal(c);
            Question(c, "f1", 1, "first");
            Assert.IsTrue(c.Accept(LearningFlowSignal.Answer(Token(c), "f1", false, reason)).Accepted);
            Assert.AreEqual("general", c.State.Frame.RecoveryRef);
            Assert.AreEqual("review-input", c.State.Frame.ScenarioRef);
            Assert.IsTrue(c.Retry());
        }

        [Test]
        public void 表示切替は問題と計算位置を維持し旧通知を拒否する()
        {
            var c = Start();
            Question(c, "p1", 1, "p");
            var old = Token(c);
            c.SetPresentation(PresentationStyle.Blackboard);
            Assert.AreEqual("p1", c.State.Question.InstanceId);
            Assert.AreEqual(At(0), c.State.LiveSource);
            Assert.IsFalse(c.Accept(LearningFlowSignal.Prediction(old, "p1", true)).Accepted);
            Assert.IsTrue(c.Accept(LearningFlowSignal.Prediction(Token(c), "p1", true)).Accepted);
            Assert.IsTrue(c.Next());
            var operation = Token(c);
            Assert.IsTrue(c.Accept(LearningFlowSignal.OperationAccepted(operation, At(1, 2))).Accepted);
            var anim = Token(c);
            c.SetPresentation(PresentationStyle.Simulator);
            Assert.IsTrue(c.State.IsPaused);
            Assert.IsFalse(c.Accept(LearningFlowSignal.AnimationCompleted(anim)).Accepted);
            c.Resume();
            Assert.IsTrue(c.Accept(LearningFlowSignal.AnimationCompleted(Token(c))).Accepted);
        }

        [Test]
        public void 履歴は表示のみで計算を巻き戻さず回答を再記録しない()
        {
            var c = Start();
            GoToAct(c);
            Assert.IsTrue(c.Accept(LearningFlowSignal.OperationAccepted(Token(c), At(1, 2))).Accepted);
            Assert.IsTrue(c.Accept(LearningFlowSignal.AnimationCompleted(Token(c))).Accepted);
            var active = Token(c);
            Assert.IsTrue(c.Back());
            Assert.AreEqual(LearningRunStatus.Reviewing, c.State.Status);
            Assert.IsTrue(c.State.Frame.IsReviewing);
            Assert.AreEqual(LearningPhase.Predict, c.State.Frame.Phase);
            Assert.AreEqual(At(1, 2), c.State.LiveSource);
            Assert.AreEqual(At(0), c.State.Frame.After);
            Assert.IsFalse(c.Accept(LearningFlowSignal.Prediction(Token(c), "p1", true)).Accepted);
            Assert.IsTrue(c.Next());
            Assert.AreEqual(LearningPhase.Act, c.State.Frame.Phase);
            Assert.IsFalse(c.Accept(LearningFlowSignal.AnimationCompleted(active)).Accepted);
            Assert.IsTrue(c.Next());
            Assert.AreEqual(LearningPhase.Reveal, c.State.Frame.Phase);
        }

        [Test]
        public void 最終問題から戻る操作は復習へ移り再挑戦に別問題が必要()
        {
            var c = Start();
            GoToFinal(c);
            Question(c, "f1", 1, "same");
            Assert.IsTrue(c.Back());
            Assert.AreEqual(LearningPhase.Remedy, c.State.Frame.Phase);
            Assert.AreEqual(0, c.State.Assessment.AttemptCount);
            Assert.IsTrue(c.Retry());
            Assert.IsFalse(c.Accept(LearningFlowSignal.QuestionReady(Token(c), new LearningQuestion("f2", 2, "same"))).Accepted);
        }

        [Test]
        public void 演出失敗から再開しても完了通知を省略しない()
        {
            var c = Start(PacingMode.Auto);
            GoToAct(c);
            Assert.IsTrue(c.Accept(LearningFlowSignal.OperationAccepted(Token(c), At(1, 2))).Accepted);
            var old = Token(c);
            Assert.IsTrue(c.Accept(LearningFlowSignal.AnimationFailed(old, "失敗")).Accepted);
            Assert.IsTrue(c.State.IsPaused);
            Assert.IsFalse(c.Next());
            Assert.IsFalse(c.Accept(LearningFlowSignal.AnimationCompleted(old)).Accepted);
            c.Resume();
            Assert.IsFalse(c.Tick());
            Assert.IsTrue(c.Accept(LearningFlowSignal.AnimationCompleted(Token(c))).Accepted);
            Assert.IsTrue(c.Tick());
        }

        [Test]
        public void runの再開始と計算位置の結合は古いイベントを拒絶する()
        {
            var c = Start();
            var initial = Token(c);
            Assert.IsTrue(c.BindSource(initial, At(0, 2, "other")));
            Assert.IsFalse(c.Accept(LearningFlowSignal.QuestionReady(initial, new LearningQuestion("p1", 1, "p"))).Accepted);
            Question(c, "p1", 1, "p");
            var bound = Token(c);
            Assert.IsFalse(c.BindSource(bound, At(1, 3, "other")));
            c.Start(At(0));
            Assert.IsFalse(c.Accept(LearningFlowSignal.Prediction(bound, "p1", true)).Accepted);
            Question(c, "p1", 1, "p");
            Assert.IsTrue(c.Accept(LearningFlowSignal.Prediction(Token(c), "p1", true)).FirstAnswer);
        }

        [Test]
        public void 自由実験から復帰するには元の位置の確認が必要()
        {
            var c = Start(PacingMode.Auto);
            Question(c, "p1", 1, "p");
            var old = Token(c);
            c.SetMode(LearningMode.FreeExperiment);
            Assert.IsFalse(c.Accept(LearningFlowSignal.Prediction(old, "p1", true)).Accepted);
            Assert.IsFalse(c.Tick());
            Assert.IsFalse(c.ReturnFromFreeExperiment(LearningMode.Guided, At(1, 2)));
            Assert.IsTrue(c.ReturnFromFreeExperiment(LearningMode.Guided, At(0)));
            Assert.AreEqual("p1", c.State.Question.InstanceId);
            Assert.IsTrue(c.Accept(LearningFlowSignal.Prediction(Token(c), "p1", true)).Accepted);
        }

        [Test]
        public void 通常教材とLABのガイドなし既存データとの互換性()
        {
            int usual = 0;
            foreach (var id in LessonTestData.AllIds())
            {
                var file = Path.Combine(LessonTestData.LessonsDirectory, id + ".json");
                if (JsonValue.Parse(File.ReadAllText(file))["guidedLearning"] != null) continue;
                Assert.IsNull(LessonTestData.Load(id).GuidedLearning, id);
                usual++;
            }
            Assert.Greater(usual, 0);
            var folder = Path.Combine(AsmdefCatalog.FindProjectRoot(), "Assets", "ILW", "Resources", "Lab", "Algorithms");
            int lab = 0;
            foreach (var file in Directory.GetFiles(folder, "content.json", SearchOption.AllDirectories))
            {
                var data = File.ReadAllText(file);
                if (JsonValue.Parse(data)["guidedLearning"] != null) continue;
                Assert.IsNull(AlgorithmContent.Parse(data, file, null, null).GuidedLearning, file);
                lab++;
            }
            Assert.Greater(lab, 0);
        }

        [Test]
        public void 通常JSONの任意ガイドを結合して未知キーは拒否する()
        {
            var minimal = LessonDefinitionTests.Minimal.TrimEnd();
            var withTexts = minimal.Substring(0, minimal.LastIndexOf('}')) +
                @",""texts"":{""short"":""説明"",""detail"":""詳細"",""review"":""復習""},""guidedLearning"":" + Guide + "}";
            var d = LessonDefinitionParser.Parse(withTexts, "guided lesson");
            Assert.AreEqual(Id, d.GuidedLearning.Id);
            Assert.AreEqual("demo.predict", d.GuidedLearning.StartStepId);
            Assert.AreEqual(2, d.GuidedLearning.Steps.Count);
            CollectionAssert.IsEmpty(TextRequirement.Check(d.Texts, Array.Empty<TextRequirement>()));
            var unused = LessonDefinitionParser.Parse(withTexts.Replace("\"short\":", "\"unused\":\"未使用\",\"short\":"), "unused");
            Assert.That(TextRequirement.Check(unused.Texts, Array.Empty<TextRequirement>()).Single(), Does.Contain("unused"));
            Assert.That(TextRequirement.Check(d.Texts, new[] { new TextRequirement("missing") }).Single(), Does.Contain("missing"));
            Assert.Throws<LessonDataException>(() => LessonDefinitionParser.Parse(withTexts.Replace("\"guidedLearning\"", "\"guidedLearnin\""), "bad"));
            Assert.Throws<LessonDataException>(() => LessonDefinitionParser.Parse(withTexts.Replace(Guide, "null"), "bad"));
        }

        [Test]
        public void LABの任意ガイドを結合する()
        {
            var path = Path.Combine(AsmdefCatalog.FindProjectRoot(), "Assets", "ILW", "Resources", "Lab", "Algorithms", "info.sort.insertion", "content.json");
            var source = File.ReadAllText(path).TrimEnd();
            var textStart = source.IndexOf("\"texts\"", StringComparison.Ordinal);
            var brace = source.IndexOf('{', textStart);
            var added = source.Insert(brace + 1, @"""short"":""説明"",""detail"":""詳細"",""review"":""復習"",");
            added = added.Substring(0, added.LastIndexOf('}')) + ",\"guidedLearning\":" + Guide + "}";
            var d = AlgorithmContent.Parse(added, path, null, null);
            Assert.AreEqual("info.sort.insertion", d.GuidedLearning.Id.Value);
            Assert.AreEqual("demo.predict", d.GuidedLearning.StartStepId);
            Assert.Throws<LabContentException>(() => AlgorithmContent.Parse(added.Replace(Guide, "null"), path, null, null));
        }

        [TestCase("\"format\":1", "\"format\":2")]
        [TestCase("\"startStepId\":\"demo.predict\"", "\"startStepId\":\"missing\"")]
        [TestCase("\"id\":\"demo.final\"", "\"id\":\"demo.predict\"")]
        [TestCase("\"next\":\"demo.final\"", "\"next\":\"missing\"")]
        [TestCase("\"next\":null", "\"next\":\"demo.predict\"")]
        [TestCase("\"next\":\"demo.final\"", "\"next\":null")]
        [TestCase("\"scenarioRef\":\"input\"", "\"scenarioRef\":\"missing\"")]
        [TestCase("\"assessmentRef\":\"final\"", "\"assessmentRef\":\"missing\"")]
        [TestCase("\"unknown\":\"general\"", "\"unknown\":\"missing\"")]
        [TestCase("\"unknown\":\"general\"", "\"unmapped\":\"general\"")]
        [TestCase("\"equivalentPoolRef\":\"same-level\"", "\"equivalentPoolRef\":\"missing\"")]
        [TestCase("\"explanationKey\":\"short\"", "\"explanationKey\":\"missing\"")]
        [TestCase("\"answer-submitted\"", "\"animation-completed\"")]
        [TestCase("\"animation-completed\"", "\"accepted-operation\"")]
        [TestCase("\"phase\":\"act\"", "\"phase\":\"oops\"")]
        [TestCase("\"focusIds\":[\"item\"]", "\"focusIds\":[\"item\",\"item\"]")]
        [TestCase("\"focusIds\":[\"item\"]", "\"focusIds\":null")]
        [TestCase("\"format\":1", "\"format\":1,\"format\":1")]
        [TestCase("\"format\":1", "\"format\":1,\"unknown\":true")]
        public void 不正なガイドJSONを拒否する(string before, string after)
        {
            Assert.That(Guide, Does.Contain(before), "テストの置換対象が存在すること");
            Assert.Throws<LessonDataException>(() => Parse(Guide.Replace(before, after)));
        }

        [Test]
        public void 戻る操作の可否は履歴とモードを反映する()
        {
            var c = Start();
            Assert.IsFalse(c.CanBack);
            GoToAct(c);
            Assert.IsTrue(c.CanBack);
            c.SetMode(LearningMode.FreeExperiment);
            Assert.IsFalse(c.CanBack);
            Assert.IsFalse(c.Back());
            Assert.IsTrue(c.ReturnFromFreeExperiment(LearningMode.Guided, At(0)));
            Assert.IsTrue(c.CanBack);
            Assert.IsTrue(c.Back());
            Assert.IsFalse(c.CanBack);
        }

        [Test]
        public void 定義の辞書は変更できない()
        {
            var d = Parse();
            Assert.Throws<NotSupportedException>(() => ((IDictionary<string, JsonValue>)d.Scenarios).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<LearningStepDefinition>)d.Steps).Clear());
        }

        [Test]
        public void ガイド型は既存の純CSharp共通基盤と同一アセンブリに置く()
        {
            Assert.AreEqual(typeof(LessonDefinition).Assembly, typeof(LearningFlowController).Assembly);
            Assert.AreEqual(typeof(LessonDefinition).Assembly, typeof(GuidedLessonParser).Assembly);
            Assert.AreEqual(typeof(LessonDefinition).Assembly, typeof(LearningFrame).Assembly);
        }
    }
}
