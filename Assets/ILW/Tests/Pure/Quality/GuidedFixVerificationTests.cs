using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;
using ILW.Save;
using ILW.Tests.Pure.Learning;
using NUnit.Framework;

namespace ILW.Tests.Pure.Quality
{
    /// <summary>品質監査 QA-09〜13（docs/CLAUDE_QUALITY_AUDIT.md）の回帰テスト。</summary>
    public class GuidedFixVerificationTests
    {
        private static readonly LessonId Id = LessonId.Parse("math.test.sample");
        private static readonly Dictionary<string, string> Texts = new Dictionary<string, string>
        { ["short"] = "短い説明", ["detail"] = "詳しい説明", ["review"] = "復習" };
        private static readonly string AnswerThenAnimation = GuidedLearningTests.Guide.Replace(
            "\"waitFor\":[\"answer-submitted\"]", "\"waitFor\":[\"answer-submitted\",\"animation-completed\"]");

        private static LearningSourcePosition At(int position, long revision, string id = "qa") => new LearningSourcePosition(id, revision, position);
        private static LearningFrameToken Token(LearningFlowController c) => c.State.Frame.Token;
        private static void Ok(LearningFlowController c, LearningFlowSignal s) => Assert.IsTrue(c.Accept(s).Accepted);

        private static LearningFlowController AtFinal()
        {
            var c = new LearningFlowController(GuidedLessonParser.Parse(AnswerThenAnimation, Id, Texts, "qa"));
            c.Start(At(0, 1));
            Ok(c, LearningFlowSignal.QuestionReady(Token(c), new LearningQuestion("p", 1, "p")));
            Ok(c, LearningFlowSignal.Prediction(Token(c), "p", true));
            Assert.IsTrue(c.Next());
            Ok(c, LearningFlowSignal.OperationAccepted(Token(c), At(1, 2)));
            Ok(c, LearningFlowSignal.AnimationCompleted(Token(c)));
            Assert.IsTrue(c.Next());
            Assert.IsTrue(c.Next());
            Ok(c, LearningFlowSignal.QuestionReady(Token(c), new LearningQuestion("f", 1, "f")));
            return c;
        }

        [TestCase("back")]
        [TestCase("mode")]
        [TestCase("free")]
        public void 最終確認に正解した後の演出中に離れても_復習へ送らず修了できる(string how)
        {
            var c = AtFinal();
            Assert.IsTrue(c.HasUnansweredFinal);
            Ok(c, LearningFlowSignal.Answer(Token(c), "f", true));
            Assert.IsFalse(c.HasUnansweredFinal);
            if (how == "back") { Assert.IsTrue(c.Back()); Assert.AreEqual(LearningRunStatus.Reviewing, c.State.Status); Assert.IsTrue(c.Next()); }
            else if (how == "mode") c.SetMode(Enum.GetValues(typeof(LearningMode)).Cast<LearningMode>().First(m => m != LearningMode.Guided && m != LearningMode.FreeExperiment));
            else { c.SetMode(LearningMode.FreeExperiment); Assert.IsTrue(c.ReturnFromFreeExperiment(LearningMode.Guided, c.State.LiveSource)); }
            Assert.IsNull(c.State.Frame.RecoveryRef);
            Ok(c, LearningFlowSignal.AnimationCompleted(Token(c)));
            Assert.IsTrue(c.Next());
            Assert.AreEqual(LearningRunStatus.Finished, c.State.Status);
            Assert.AreEqual(true, c.State.Assessment?.EventuallyCorrect ?? true);
        }

        [TestCase("mode", false)]
        [TestCase("free", false)]
        [TestCase("back", false)]
        [TestCase("style", false)]
        [TestCase("mode", true)]
        [TestCase("free", true)]
        [TestCase("back", true)]
        [TestCase("style", true)]
        public void 切り替えで自動的に止まった分は操作で解け_学習者が止めた分は残る(string how, bool byLearner)
        {
            var c = new LearningFlowController(GuidedLessonParser.Parse(AnswerThenAnimation, Id, Texts, "qa"));
            c.Start(At(0, 1));
            Ok(c, LearningFlowSignal.QuestionReady(Token(c), new LearningQuestion("p", 1, "p")));
            Ok(c, LearningFlowSignal.Prediction(Token(c), "p", true));
            Assert.IsTrue(c.Next());
            if (byLearner) c.Pause();
            if (how == "mode") { c.SetMode(LearningMode.Exercise); c.SetMode(LearningMode.Guided); }
            else if (how == "free") { c.SetMode(LearningMode.FreeExperiment); Assert.IsTrue(c.ReturnFromFreeExperiment(LearningMode.Guided, c.State.LiveSource)); }
            else if (how == "back") { Assert.IsTrue(c.Back()); Assert.IsTrue(c.Next()); }
            else c.SetPresentation(PresentationStyle.Blackboard);
            Ok(c, LearningFlowSignal.OperationAccepted(Token(c), At(1, 2)));
            Assert.AreEqual(byLearner, c.State.IsPaused);
        }

        [Test]
        public void 演出の途中で形式を変えると止まり_自動を選ぶと動く()
        {
            var c = new LearningFlowController(GuidedLessonParser.Parse(AnswerThenAnimation, Id, Texts, "qa"));
            c.Start(At(0, 1));
            Ok(c, LearningFlowSignal.QuestionReady(Token(c), new LearningQuestion("p", 1, "p")));
            Ok(c, LearningFlowSignal.Prediction(Token(c), "p", true));
            Assert.IsTrue(c.Next());
            Ok(c, LearningFlowSignal.OperationAccepted(Token(c), At(1, 2)));
            c.SetPresentation(PresentationStyle.Blackboard);
            Assert.IsTrue(c.State.IsPaused);
            c.SetPacing(PacingMode.Auto);
            Assert.IsFalse(c.State.IsPaused);
        }

        [Test]
        public void 回答する前に離れたら_今までどおり復習へ移る()
        {
            var c = AtFinal();
            Assert.IsTrue(c.Back());
            Assert.IsNotNull(c.State.Frame.RecoveryRef);
        }

        [Test]
        public void 誤答した後の演出中に戻っても_演出が終われば復習へ進む()
        {
            var c = AtFinal();
            Ok(c, LearningFlowSignal.Answer(Token(c), "f", false));
            Assert.IsTrue(c.Back());
            Assert.IsTrue(c.Next());
            Ok(c, LearningFlowSignal.AnimationCompleted(Token(c)));
            Assert.IsNotNull(c.State.Frame.RecoveryRef);
        }

        [Test]
        public void 回答の前に出た演出の完了は_回答の後に受け取らない()
        {
            var c = AtFinal();
            var old = Token(c);
            Ok(c, LearningFlowSignal.Answer(old, "f", true));
            Assert.IsFalse(c.Accept(LearningFlowSignal.AnimationCompleted(old)).Accepted);
            Ok(c, LearningFlowSignal.AnimationCompleted(Token(c)));
        }

        [Test]
        public void 復元で版が進んでも_同じ位置なら授業へ戻り_出題は変わらない()
        {
            var c = AtFinal();
            Ok(c, LearningFlowSignal.Answer(Token(c), "f", true));
            var old = Token(c);
            c.SetMode(LearningMode.FreeExperiment);
            Assert.IsFalse(c.ReturnFromRestoredFreeExperiment(LearningMode.Guided, At(2, 9)), "位置が違う");
            Assert.IsFalse(c.ReturnFromRestoredFreeExperiment(LearningMode.Guided, At(1, 9, "other")), "計算元が違う");
            Assert.IsFalse(c.ReturnFromRestoredFreeExperiment(LearningMode.Guided, At(1, 1)), "版が古い");
            Assert.AreEqual(LearningMode.FreeExperiment, c.State.Mode);
            Assert.IsTrue(c.ReturnFromRestoredFreeExperiment(LearningMode.Guided, At(1, 9)));
            Assert.AreEqual(At(1, 9), c.State.LiveSource);
            Assert.AreEqual("f", c.State.Question.InstanceId);
            Assert.IsFalse(c.Accept(LearningFlowSignal.AnimationCompleted(old)).Accepted, "離れる前の通知は受け取らない");
            Assert.IsFalse(c.ReturnFromRestoredFreeExperiment(LearningMode.Guided, At(1, 9)), "自由実験の外では使えない");
        }

        [Test]
        public void 通常の段階にremedyは書けない() => Assert.Throws<LessonDataException>(() =>
            GuidedLessonParser.Parse(GuidedLearningTests.Guide.Replace("\"phase\":\"reveal\"", "\"phase\":\"remedy\""), Id, Texts, "qa"));

        [Test]
        public void 書きかけが残っていても_本体が正しければ別名で残して続ける()
        {
            var dir = Path.Combine(Path.GetTempPath(), "ilw-guided-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var store = new FileGuidedProgressStore(dir);
                store.Save(store.Load());
                var body = File.ReadAllText(store.Path);
                for (var i = 0; i < 2; i++)
                {
                    File.WriteAllText(store.Path + ".tmp", "{ 書きかけ");
                    var next = new FileGuidedProgressStore(dir);
                    next.Save(next.Load());
                }
                Assert.AreEqual(body, File.ReadAllText(store.Path));
                var aside = Directory.GetFiles(dir, "*.interrupted-*");
                Assert.AreEqual(2, aside.Length, "同じ秒に 2 回でも両方残る");
                Assert.IsTrue(aside.All(f => File.ReadAllText(f) == "{ 書きかけ"));

                File.WriteAllText(store.Path + ".tmp", "{ 書きかけ");
                File.WriteAllText(store.Path, "{ 壊れた本体");
                Assert.Throws<SaveDataException>(() => new FileGuidedProgressStore(dir).Load());
                Assert.IsTrue(File.Exists(store.Path + ".tmp"), "本体が壊れているときは触らない");
                File.Delete(store.Path);
                Assert.Throws<IOException>(() => new FileGuidedProgressStore(dir).Load(), "本体が無いときは今までどおり止める");
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
