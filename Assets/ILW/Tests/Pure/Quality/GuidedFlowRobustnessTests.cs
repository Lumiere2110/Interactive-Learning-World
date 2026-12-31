using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;
using ILW.Tests.Pure.Learning;
using NUnit.Framework;

namespace ILW.Tests.Pure.Quality
{
    using Math = System.Math;
    /// <summary>ガイド進行の堅さ。連打・順不同・遅れて届く通知・途中の切替を乱数で混ぜ、守るべき性質が崩れないかを見る。</summary>
    public class GuidedFlowRobustnessTests
    {
        private static readonly LessonId Id = LessonId.Parse("math.test.sample");
        private static readonly Dictionary<string, string> Texts = new Dictionary<string, string>
        { ["short"] = "短い説明", ["detail"] = "詳しい説明", ["review"] = "復習" };
        private const string AnswerOnly = "\"waitFor\":[\"answer-submitted\"]";
        private const string AnswerThenAnimation = "\"waitFor\":[\"answer-submitted\",\"animation-completed\"]";

        private static GuidedLessonDefinition Parse(string json) => GuidedLessonParser.Parse(json, Id, Texts, "qa");
        private static LearningSourcePosition At(int position, long revision) => new LearningSourcePosition("qa", revision, position);
        private static LearningFrameToken Token(LearningFlowController c) => c.State.Frame.Token;

        [TestCase(false)]
        [TestCase(true)]
        public void 乱数の操作列でも_古い通知を通さず_初回は1度だけ_未正解で修了しない(bool animationAfterAnswer)
        {
            var definition = Parse(animationAfterAnswer ? GuidedLearningTests.Guide.Replace(AnswerOnly, AnswerThenAnimation) : GuidedLearningTests.Guide);
            int finished = 0, stale = 0, accepted = 0;
            for (var seed = 0; seed < 400; seed++)
            {
                var random = new Random(seed);
                var c = new LearningFlowController(definition);
                c.Start(At(0, 1));
                var tokens = new List<LearningFrameToken>();
                var first = new HashSet<string>();
                var solved = false;
                var revision = 1L;
                var questions = 0;
                for (var i = 0; i < 250; i++)
                {
                    var where = "seed " + seed + " 手 " + i;
                    var before = c.State;
                    var current = before.Frame.Token;
                    tokens.Add(current);
                    var token = random.Next(4) == 0 ? tokens[random.Next(tokens.Count)] : current;
                    var correct = random.Next(2) == 0;
                    var instance = before.Question?.InstanceId ?? "none";
                    LearningFlowSignal signal = null;
                    switch (random.Next(16))
                    {
                        case 0: case 1: signal = LearningFlowSignal.QuestionReady(token, new LearningQuestion("q" + ++questions, questions, "f" + questions)); break;
                        case 2: case 3: signal = LearningFlowSignal.Prediction(token, instance, correct); break;
                        case 4: case 5: signal = LearningFlowSignal.Answer(token, instance, correct, random.Next(2) == 0 ? "known" : null); break;
                        case 6: case 7: signal = LearningFlowSignal.OperationAccepted(token, At(random.Next(5), ++revision)); break;
                        case 8: case 9: signal = LearningFlowSignal.AnimationCompleted(token); break;
                        case 10: signal = LearningFlowSignal.HintShown(token, random.Next(1, 4)); break;
                        case 11: if (random.Next(5) == 0) signal = LearningFlowSignal.AnimationFailed(token, "失敗"); else c.Resume(); break;
                        case 12: c.Next(); break;
                        case 13: c.SetPacing(random.Next(2) == 0 ? PacingMode.Auto : PacingMode.Manual); c.Tick(); break;
                        case 14: if (random.Next(3) == 0) c.Back(); else c.Retry(); break;
                        default:
                            if (random.Next(2) == 0) c.SetPresentation(random.Next(2) == 0 ? PresentationStyle.Blackboard : PresentationStyle.Simulator);
                            else if (before.Mode == LearningMode.FreeExperiment) Assert.IsTrue(c.ReturnFromFreeExperiment(LearningMode.Guided, before.LiveSource), where);
                            else if (random.Next(3) == 0) c.SetMode(LearningMode.FreeExperiment);
                            break;
                    }
                    if (signal != null)
                    {
                        var result = c.Accept(signal);
                        if (!token.Equals(current)) { stale++; Assert.IsFalse(result.Accepted, "古い通知を受理した。" + where); }
                        if (result.Accepted) accepted++;
                        if (result.FirstAnswer)
                            Assert.IsTrue(first.Add(before.Frame.StepId + "/" + signal.Kind), "初回の回答が 2 度数えられた。" + where);
                        if (result.Accepted && signal.Kind == LearningSignalKind.AnswerSubmitted && correct) solved = true;
                    }
                    var after = c.State;
                    if (after.Status == LearningRunStatus.Finished) { Assert.IsTrue(solved, "最終確認に正解せず修了した。" + where); finished++; break; }
                    if (after.Frame.HideAnswerAids)
                    {
                        Assert.IsNull(after.Frame.NarrationKey, where);
                        Assert.IsNull(after.Frame.DetailKey, where);
                        CollectionAssert.IsEmpty(after.Frame.FocusIds, where);
                    }
                    if (after.Status == LearningRunStatus.Reviewing) Assert.AreEqual(before.LiveSource, after.LiveSource, "履歴の表示で計算位置が動いた。" + where);
                    if (after.Status == LearningRunStatus.AwaitingCondition) Assert.IsFalse(c.Next(), "待機条件を飛び越えた。" + where);
                }
            }
            // 性質の確認が空振りしていないこと。
            Assert.Greater(finished, 20);
            Assert.Greater(stale, 1000);
            Assert.Greater(accepted, 1000);
        }

        [Test]
        public void 壊れたガイドJSONは_決めた例外だけで断る()
        {
            var source = GuidedLearningTests.Guide;
            var random = new Random(11);
            var rejected = 0;
            for (var i = 0; i < 3000; i++)
            {
                var at = random.Next(source.Length);
                var length = Math.Min(random.Next(1, 25), source.Length - at);
                var broken = random.Next(3) == 0 ? source.Remove(at, length)
                    : random.Next(2) == 0 ? source.Insert(at, "\"[]{}:,0null".Substring(random.Next(8), 3))
                    : source.Remove(at, length).Insert(at, source.Substring(random.Next(source.Length - 25), length));
                try { Parse(broken); }
                catch (LessonDataException) { rejected++; }
            }
            Assert.Greater(rejected, 2000);
        }

        // ---- 既知の不具合（PR 2 のレビューで報告済み）の再現。直ったら Explicit を外して回帰テストにする ----

        private static LearningFlowController AtFinal(string json)
        {
            var c = new LearningFlowController(Parse(json));
            c.Start(At(0, 1));
            void Ok(LearningFlowSignal s) => Assert.IsTrue(c.Accept(s).Accepted);
            Ok(LearningFlowSignal.QuestionReady(Token(c), new LearningQuestion("p", 1, "p")));
            Ok(LearningFlowSignal.Prediction(Token(c), "p", true));
            Assert.IsTrue(c.Next());
            Ok(LearningFlowSignal.OperationAccepted(Token(c), At(1, 2)));
            Ok(LearningFlowSignal.AnimationCompleted(Token(c)));
            Assert.IsTrue(c.Next());
            Assert.IsTrue(c.Next());
            Ok(LearningFlowSignal.QuestionReady(Token(c), new LearningQuestion("f", 1, "f")));
            return c;
        }

        [Test]
        [Explicit("既知の不具合：PR 2 の指摘 2")]
        public void 既知の不具合_最終確認に正解した後の演出中に戻っても復習へ送らない()
        {
            var c = AtFinal(GuidedLearningTests.Guide.Replace(AnswerOnly, AnswerThenAnimation));
            Assert.IsTrue(c.Accept(LearningFlowSignal.Answer(Token(c), "f", true)).Accepted);
            c.Back();
            Assert.IsNull(c.State.Frame.RecoveryRef, "正解したのに復習へ移った");
        }

        [Test]
        [Explicit("既知の不具合：PR 2 の指摘 4")]
        public void 既知の不具合_通常の段階にremedyは書けない() =>
            Assert.Throws<LessonDataException>(() => Parse(GuidedLearningTests.Guide.Replace("\"phase\":\"reveal\"", "\"phase\":\"remedy\"")));

        [Test]
        [Explicit("既知の不具合：PR 2 の指摘 5")]
        public void 既知の不具合_回答前の演出完了通知を_回答後に受理しない()
        {
            var c = AtFinal(GuidedLearningTests.Guide.Replace(AnswerOnly, AnswerThenAnimation));
            var old = Token(c);
            Assert.IsTrue(c.Accept(LearningFlowSignal.Answer(old, "f", true)).Accepted);
            Assert.IsFalse(c.Accept(LearningFlowSignal.AnimationCompleted(old)).Accepted);
        }
        [Test]
        public void 自由実験の明示復元は同じ論理位置と単調増加の版だけを受理する()
        {
            var c = new LearningFlowController(Parse(GuidedLearningTests.Guide));
            c.Start(At(0, 1));
            var old = Token(c);
            c.SetMode(LearningMode.FreeExperiment);
            Assert.IsFalse(c.ReturnFromFreeExperiment(LearningMode.Guided, At(0, 3)));
            Assert.IsFalse(c.ReturnFromRestoredFreeExperiment(LearningMode.Guided, At(1, 3)));
            Assert.IsFalse(c.ReturnFromRestoredFreeExperiment(LearningMode.Guided, new LearningSourcePosition("other", 3, 0)));
            Assert.IsFalse(c.ReturnFromRestoredFreeExperiment(LearningMode.Guided, At(0, 0)));
            Assert.IsTrue(c.ReturnFromRestoredFreeExperiment(LearningMode.Guided, At(0, 3)));
            Assert.AreEqual(At(0, 3), c.State.LiveSource);
            Assert.IsFalse(c.Accept(LearningFlowSignal.QuestionReady(old, new LearningQuestion("old", 0, "old"))).Accepted);
        }

        [Test]
        public void 最終問題に正解した後のモード切替は復習を起こさず回答を保持する()
        {
            var c = AtFinal(GuidedLearningTests.Guide.Replace(AnswerOnly, AnswerThenAnimation));
            Assert.IsTrue(c.Accept(LearningFlowSignal.Answer(Token(c), "f", true)).Accepted);
            c.SetMode(LearningMode.Exercise);
            Assert.IsNull(c.State.Frame.RecoveryRef);
            Assert.IsFalse(c.HasUnansweredFinal);
            Assert.IsTrue(c.Accept(LearningFlowSignal.AnimationCompleted(Token(c))).Accepted);
            Assert.IsTrue(c.Next());
            Assert.AreEqual(LearningRunStatus.Finished, c.State.Status);
        }

    }
}
