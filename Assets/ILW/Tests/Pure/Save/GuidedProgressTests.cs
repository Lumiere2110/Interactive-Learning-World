using System;
using System.Collections.Generic;
using System.IO;
using ILW.Learning.Core;
using ILW.Learning.Core.Guided;
using ILW.Save;
using ILW.Study;
using ILW.Tests.Pure.Learning;
using NUnit.Framework;

namespace ILW.Tests.Pure.Save
{
    public sealed class GuidedProgressTests
    {
        private static readonly LessonId Id = LessonId.Parse("math.test.sample");
        private static readonly Dictionary<string, string> Texts = new Dictionary<string, string>
        { ["short"] = "短い説明", ["detail"] = "詳しい説明", ["review"] = "復習" };
        private static GuidedLessonDefinition Definition() => GuidedLessonParser.Parse(GuidedLearningTests.Guide, Id, Texts, "fake");
        private static LearningSourcePosition Position(int position) => new LearningSourcePosition("fake", position + 1, position);
        private static LearningFlowController Start()
        {
            var flow = new LearningFlowController(Definition());
            flow.Start(Position(0));
            return flow;
        }
        private static LearningFrameToken Token(LearningFlowController flow) => flow.State.Frame.Token;
        private static void Question(LearningFlowController flow, string id, string fingerprint) =>
            Assert.IsTrue(flow.Accept(LearningFlowSignal.QuestionReady(Token(flow), new LearningQuestion(id, 10, fingerprint))).Accepted);

        private static void AdvanceToFinal(LearningFlowController flow, GuidedAssessmentBridge bridge = null)
        {
            Question(flow, "p", "prediction-input");
            var prediction = LearningFlowSignal.Prediction(Token(flow), "p", false);
            if (bridge == null) Assert.IsTrue(flow.Accept(prediction).Accepted);
            else
            {
                Assert.IsTrue(bridge.Accept(flow, prediction, out var outcome).Accepted);
                Assert.IsNull(outcome, "実験で検証するまでは予測成績を記録しない");
            }
            Assert.IsTrue(flow.Next());
            Assert.IsTrue(flow.Accept(LearningFlowSignal.OperationAccepted(Token(flow), Position(1))).Accepted);
            Assert.IsTrue(flow.Accept(LearningFlowSignal.AnimationCompleted(Token(flow))).Accepted);
            Assert.IsTrue(flow.Next());
            Assert.IsTrue(flow.Next());
            Assert.AreEqual(LearningPhase.Check, flow.State.Frame.Phase);
        }

        [Test]
        public void 出題と表示形式と論理位置を保存復元し旧通知を拒否する()
        {
            var flow = Start();
            AdvanceToFinal(flow);
            Question(flow, "f1", "original");
            flow.SetPresentation(PresentationStyle.Blackboard);
            flow.SetPacing(PacingMode.Auto);
            var token = Token(flow);
            var saved = flow.Checkpoint("input:1");
            var record = new GuidedProgressRecord().WithCheckpoint(saved);
            var restored = GuidedProgressSerializer.FromJson(GuidedProgressSerializer.ToJson(record)).Lessons[Id];
            var fresh = new LearningFlowController(Definition());
            Assert.IsFalse(fresh.TryRestore(restored, Position(1), "different"));
            Assert.IsFalse(fresh.TryRestore(restored, Position(2), "input:1"));
            Assert.IsTrue(fresh.TryRestore(restored, new LearningSourcePosition("new-session", 1, 1), "input:1"));
            Assert.AreEqual(flow.State.RunId, fresh.State.RunId);
            Assert.AreEqual(PresentationStyle.Blackboard, fresh.State.Presentation);
            Assert.AreEqual(PacingMode.Auto, fresh.State.Pacing);
            Assert.IsTrue(fresh.State.IsPaused);
            Assert.AreEqual("f1", fresh.State.Question.InstanceId);
            Assert.AreEqual(10, fresh.State.Question.Seed);
            Assert.IsTrue(fresh.State.Frame.HideAnswerAids);
            Assert.IsFalse(fresh.Accept(LearningFlowSignal.Answer(token, "f1", true)).Accepted);
            Assert.IsFalse(fresh.Accept(LearningFlowSignal.HintShown(Token(fresh), 1)).Accepted);
            Assert.IsTrue(fresh.Accept(LearningFlowSignal.Answer(Token(fresh), "f1", true)).FirstAnswer);
            Assert.IsFalse(fresh.Tick());
            fresh.Resume();
            Assert.IsTrue(fresh.Tick());
            Assert.AreEqual(LearningRunStatus.Finished, fresh.State.Status);
        }

        [Test]
        public void 誤答と復習と再挑戦の初回答状態は再起動後も維持する()
        {
            var flow = Start();
            AdvanceToFinal(flow);
            Question(flow, "f1", "original");
            Assert.IsTrue(flow.Accept(LearningFlowSignal.Answer(Token(flow), "f1", false, "unknown")).FirstAnswer);
            Assert.AreEqual(LearningPhase.Remedy, flow.State.Frame.Phase);
            Assert.IsTrue(flow.Accept(LearningFlowSignal.HintShown(Token(flow), 1)).Accepted);
            var saved = flow.Checkpoint("review-input");
            var newFlow = new LearningFlowController(Definition());
            Assert.IsTrue(newFlow.TryRestore(saved, Position(1), "review-input"));
            Assert.AreEqual(1, newFlow.State.Assessment.HintsShown);
            Assert.IsTrue(newFlow.Retry());
            Assert.IsFalse(newFlow.Accept(LearningFlowSignal.QuestionReady(Token(newFlow), new LearningQuestion("f2", 99, "original"))).Accepted);
            Question(newFlow, "f2", "different");
            var retry = newFlow.Accept(LearningFlowSignal.Answer(Token(newFlow), "f2", true));
            Assert.IsTrue(retry.Accepted);
            Assert.IsFalse(retry.FirstAnswer);
            Assert.AreEqual(false, newFlow.State.Assessment.FirstTryCorrect);
            Assert.IsTrue(newFlow.State.Assessment.EventuallyCorrect);
        }

        private sealed class FakeSink : IGuidedScoreSink
        {
            public ProgressRecord Progress = new ProgressRecord();
            public StudyLog Study = new StudyLog();
            public void RecordCheck(string kindId, bool correct, string mistake, int hints)
            {
                Progress.Lesson(Id).Record(kindId, correct);
                Study.Add(new StudyEvent(DateTimeOffset.Parse("2026-12-31T18:00:00+09:00"),
                    new StudyKey(Id.Value, StudyKind.Exercise, kindId), correct, mistake, hints));
            }
            public void RecordPrediction(bool correct)
            {
                Study.Add(new StudyEvent(DateTimeOffset.Parse("2026-12-31T18:01:00+09:00"),
                    new StudyKey(Id.Value, StudyKind.Prediction, ""), correct));
            }
        }

        [Test]
        public void 既存成績と履歴には初回答だけを記録し予測は検証後に記録する()
        {
            var store = new MemoryGuidedProgressStore();
            var sink = new FakeSink();
            var bridge = new GuidedAssessmentBridge(new GuidedProgressJournal(store), sink);
            var flow = Start();
            var predict = flow.CurrentAssessmentKey.Value;
            AdvanceToFinal(flow, bridge);
            Assert.AreEqual(0, sink.Study.Events.Count);
            Assert.AreEqual(GuidedRecordOutcome.Recorded, bridge.RecordVerifiedPrediction(flow, predict));
            Assert.AreEqual(GuidedRecordOutcome.AlreadyRecorded, bridge.RecordVerifiedPrediction(flow, predict));
            Question(flow, "f1", "original");
            var key = flow.CurrentAssessmentKey.Value;
            Assert.IsTrue(bridge.Accept(flow, LearningFlowSignal.Answer(Token(flow), "f1", false, "unknown"), out var answer).FirstAnswer);
            Assert.AreEqual(GuidedRecordOutcome.Recorded, answer);
            Assert.IsTrue(bridge.Journal.SaveCheckpoint(flow.Checkpoint("review")));
            var restored = new LearningFlowController(Definition());
            var restarted = new GuidedAssessmentBridge(new GuidedProgressJournal(store), sink);
            Assert.IsTrue(restored.TryRestore(restarted.Journal.Record.Lessons[Id], Position(1), "review"));
            Assert.IsTrue(restored.Retry());
            Question(restored, "f2", "different");
            Assert.IsTrue(restarted.Accept(restored, LearningFlowSignal.Answer(Token(restored), "f2", true), out var retry).Accepted);
            Assert.IsNull(retry);
            Assert.AreEqual(1, sink.Progress.Lesson(Id).Score("check").Attempts);
            Assert.AreEqual(0, sink.Progress.Lesson(Id).Score("check").Correct);
            Assert.AreEqual(2, sink.Study.Events.Count);
            Assert.AreEqual(GuidedRecordOutcome.AlreadyRecorded, restarted.Journal.RecordFirst(key, () => Assert.Fail("成績を再送した")));
            Assert.AreEqual(1, ProgressSerializer.FromJson(ProgressSerializer.ToJson(sink.Progress)).Lesson(Id).Score("check").Attempts);
            Assert.AreEqual(2, StudySerializer.FromJson(StudySerializer.ToJson(sink.Study)).Events.Count);
        }

        private sealed class FaultStore : IGuidedProgressStore
        {
            public string Json;
            public int Saves;
            public int FailSave;
            public bool FailAfterWrite;
            public GuidedProgressRecord Load() => Json == null ? new GuidedProgressRecord() : GuidedProgressSerializer.FromJson(Json);
            public void Save(GuidedProgressRecord value)
            {
                Saves++;
                if (Saves == FailSave && !FailAfterWrite) throw new IOException("injected before");
                Json = GuidedProgressSerializer.ToJson(value);
                if (Saves == FailSave && FailAfterWrite) throw new IOException("injected after");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void 意図の保存障害では既存記録を呼ばず再送しない(bool afterWrite)
        {
            var key = Start().CurrentAssessmentKey.Value;
            var store = new FaultStore { FailSave = 1, FailAfterWrite = afterWrite };
            var journal = new GuidedProgressJournal(store);
            var calls = 0;
            Assert.AreEqual(GuidedRecordOutcome.NotRecorded, journal.RecordFirst(key, () => calls++));
            Assert.IsTrue(journal.Blocked);
            Assert.AreEqual(0, calls);
            if (afterWrite)
                Assert.AreEqual(GuidedRecordOutcome.Uncertain, new GuidedProgressJournal(store).RecordFirst(key, () => calls++));
            Assert.AreEqual(0, calls);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void 完了保存障害後は既存成績を二重記録しない(bool afterWrite)
        {
            var key = Start().CurrentAssessmentKey.Value;
            var store = new FaultStore { FailSave = 2, FailAfterWrite = afterWrite };
            var journal = new GuidedProgressJournal(store);
            var calls = 0;
            Assert.AreEqual(GuidedRecordOutcome.Uncertain, journal.RecordFirst(key, () => calls++));
            Assert.AreEqual(1, calls);
            Assert.IsTrue(journal.Blocked);
            var restarted = new GuidedProgressJournal(store);
            Assert.AreEqual(afterWrite ? GuidedRecordOutcome.AlreadyRecorded : GuidedRecordOutcome.Uncertain,
                restarted.RecordFirst(key, () => calls++));
            Assert.AreEqual(1, calls);
        }

        [Test]
        public void 既存APIで一部書込み後に例外が起きても再実行しない()
        {
            var key = Start().CurrentAssessmentKey.Value;
            var store = new MemoryGuidedProgressStore();
            var calls = 0;
            var journal = new GuidedProgressJournal(store);
            Assert.AreEqual(GuidedRecordOutcome.Uncertain, journal.RecordFirst(key, () => { calls++; throw new IOException("unknown"); }));
            Assert.IsTrue(journal.Blocked);
            Assert.IsFalse(journal.SaveCheckpoint(Start().Checkpoint("input")));
            Assert.AreEqual(GuidedRecordIntent.Pending, journal.Record.Intents[key]);
            Assert.AreEqual(GuidedRecordOutcome.Uncertain, new GuidedProgressJournal(store).RecordFirst(key, () => calls++));
            Assert.AreEqual(1, calls);
        }

        [Test]
        public void 未確定の教材は別runでも上書きせず他教材は記録できる()
        {
            var original = Start();
            var key = original.CurrentAssessmentKey.Value;
            var store = new FaultStore { FailSave = 3 };
            var journal = new GuidedProgressJournal(store);
            Assert.IsTrue(journal.SaveCheckpoint(original.Checkpoint("original")));
            var calls = 0;
            Assert.AreEqual(GuidedRecordOutcome.Uncertain, journal.RecordFirst(key, () => calls++));
            var before = store.Json;
            var reopened = new GuidedProgressJournal(store);
            Assert.IsTrue(reopened.HasUnresolvedIntent(Id));
            Assert.IsFalse(reopened.SaveCheckpoint(Start().Checkpoint("new run")));
            Assert.AreEqual(GuidedRecordOutcome.NotRecorded, reopened.RecordFirst(Start().CurrentAssessmentKey.Value, () => calls++));
            Assert.AreEqual(GuidedRecordOutcome.Uncertain, reopened.RecordFirst(key, () => calls++));
            Assert.AreEqual(1, calls);
            Assert.AreEqual(before, store.Json);
            var other = LessonId.Parse("math.test.other");
            var otherKey = new LearningAssessmentKey(other, Guid.NewGuid(), "step", "group", LearningPhase.Check);
            Assert.AreEqual(GuidedRecordOutcome.Recorded, reopened.RecordFirst(otherKey, () => calls++));
            Assert.AreEqual(2, calls);
            Assert.IsTrue(reopened.HasUnresolvedIntent(Id));
            Assert.IsFalse(reopened.HasUnresolvedIntent(other));
            Assert.AreEqual(original.State.RunId, store.Load().Lessons[Id].RunId);
        }

        [Test]
        public void 承知して再開すると_その教材だけ記録済みになり_既存成績へは送らない()
        {
            var original = Start();
            var key = original.CurrentAssessmentKey.Value;
            var other = new LearningAssessmentKey(LessonId.Parse("math.test.other"), Guid.NewGuid(), "step", "group", LearningPhase.Check);
            var store = new MemoryGuidedProgressStore();
            var calls = 0;
            foreach (var k in new[] { key, other })
            {
                var broken = new GuidedProgressJournal(store);
                Assert.AreEqual(GuidedRecordOutcome.Uncertain, broken.RecordFirst(k, () => { calls++; throw new IOException("unknown"); }));
            }
            var journal = new GuidedProgressJournal(store);
            Assert.IsTrue(journal.AcknowledgeUnresolved(Id));
            Assert.AreEqual(2, calls, "再開の操作では既存成績へ送らない");
            Assert.IsFalse(journal.HasUnresolvedIntent(Id));
            Assert.IsTrue(journal.HasUnresolvedIntent(other.Lesson), "ほかの教材の記録は変えない");
            var reopened = new GuidedProgressJournal(store);
            Assert.AreEqual(GuidedRecordOutcome.AlreadyRecorded, reopened.RecordFirst(key, () => calls++));
            Assert.IsTrue(reopened.SaveCheckpoint(original.Checkpoint("input")));
            Assert.AreEqual(GuidedRecordIntent.Pending, reopened.Record.Intents[other]);
            Assert.AreEqual(2, calls);
        }

        [Test]
        public void 再開の保存に失敗したら_止まったままにする()
        {
            var key = Start().CurrentAssessmentKey.Value;
            var store = new FaultStore { FailSave = 2 };
            new GuidedProgressJournal(store).RecordFirst(key, () => { });
            store.FailSave = 3;
            var journal = new GuidedProgressJournal(store);
            Assert.IsFalse(journal.AcknowledgeUnresolved(Id));
            Assert.IsNotNull(journal.Error);
            Assert.IsTrue(new GuidedProgressJournal(store).HasUnresolvedIntent(Id));
        }

        [Test]
        public void ガイド保存ファイルの破損と競合を検出し旧データを書き換えない()
        {
            var dir = Path.Combine(Path.GetTempPath(), "ilw-guided-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var progress = Path.Combine(dir, "progress.json");
                var study = Path.Combine(dir, "study-log.json");
                File.WriteAllText(progress, "original progress"); File.WriteAllText(study, "original study");
                var a = new FileGuidedProgressStore(dir);
                var b = new FileGuidedProgressStore(dir);
                var start = a.Load();
                b.Load();
                a.Save(start.WithCheckpoint(Start().Checkpoint("input")));
                Assert.Throws<IOException>(() => b.Save(start));
                a.Save(start);
                Assert.IsTrue(File.Exists(a.Path + FileGuidedProgressStore.BackupSuffix));
                File.WriteAllText(a.Path, "broken");
                Assert.Throws<SaveDataException>(() => new FileGuidedProgressStore(dir).Load());
                Assert.AreEqual("broken", File.ReadAllText(a.Path));
                File.Delete(a.Path);
                Assert.Throws<IOException>(() => new FileGuidedProgressStore(dir).Load());
                Assert.AreEqual("original progress", File.ReadAllText(progress));
                Assert.AreEqual("original study", File.ReadAllText(study));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void 保存JSONの未知キーや重複意図を拒絶する()
        {
            var record = new GuidedProgressRecord().WithCheckpoint(Start().Checkpoint("input"));
            var json = GuidedProgressSerializer.ToJson(record);
            Assert.Throws<SaveDataException>(() => GuidedProgressSerializer.FromJson(json.Replace("\"format\":1", "\"format\":2")));
            Assert.Throws<SaveDataException>(() => GuidedProgressSerializer.FromJson(json.Replace("\"format\":1", "\"format\":1,\"other\":true")));
            Assert.Throws<SaveDataException>(() => GuidedProgressSerializer.FromJson("not json"));
            Assert.Throws<SaveDataException>(() => GuidedProgressSerializer.FromJson(json.Replace("\"mode\":\"Guided\"", "\"mode\":\"FreeExperiment\"")));
            var journal = new GuidedProgressJournal(new MemoryGuidedProgressStore());
            journal.RecordFirst(Start().CurrentAssessmentKey.Value, () => { });
            var withIntent = GuidedProgressSerializer.ToJson(journal.Record);
            var marker = "\"intents\":[";
            var item = withIntent.Substring(withIntent.IndexOf(marker, StringComparison.Ordinal) + marker.Length).TrimEnd('}', ']') + "}";
            Assert.Throws<SaveDataException>(() => GuidedProgressSerializer.FromJson(withIntent.Replace(marker, marker + item + ",")));
        }

        [Test]
        public void 最終問題中断の保存からは同じ出題を復元しない()
        {
            var flow = Start();
            AdvanceToFinal(flow);
            Question(flow, "f1", "original");
            Assert.IsTrue(flow.Back());
            var saved = flow.Checkpoint("prior-input", phasePrepared: false);
            var roundTrip = GuidedProgressSerializer.FromJson(GuidedProgressSerializer.ToJson(new GuidedProgressRecord().WithCheckpoint(saved))).Lessons[Id];
            Assert.IsFalse(roundTrip.PhasePrepared);
            var fresh = new LearningFlowController(Definition());
            Assert.IsTrue(fresh.TryRestore(roundTrip, Position(1), "prior-input"));
            Assert.AreEqual(LearningPhase.Remedy, fresh.State.Frame.Phase);
            Assert.IsNull(fresh.State.Question);
            Assert.IsTrue(fresh.Retry());
            Assert.IsFalse(fresh.Accept(LearningFlowSignal.QuestionReady(Token(fresh), new LearningQuestion("f2", 20, "original"))).Accepted);
        }

        [Test]
        public void 完了していない確認問題を保存変更で通過できない()
        {
            var flow = Start();
            AdvanceToFinal(flow);
            var data = flow.Checkpoint("input");
            var json = GuidedProgressSerializer.ToJson(new GuidedProgressRecord().WithCheckpoint(data));
            var tampered = json.Replace("\"pending\":4", "\"pending\":0").Replace("\"finished\":false", "\"finished\":true");
            var restored = GuidedProgressSerializer.FromJson(tampered).Lessons[Id];
            Assert.IsFalse(flow.TryRestore(restored, Position(1), "input"));
            Assert.AreEqual(LearningRunStatus.AwaitingCondition, flow.State.Status);
        }
        [Test]
        public void 本体が正常な場合だけ中断されたtmpを隔離して再開する()
        {
            var dir = Path.Combine(Path.GetTempPath(), "ilw-guided-tmp-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var a = new FileGuidedProgressStore(dir);
                var record = a.Load().WithCheckpoint(Start().Checkpoint("input"));
                a.Save(record);
                var original = File.ReadAllText(a.Path);
                File.WriteAllText(a.Path + ".tmp", "partial");
                var b = new FileGuidedProgressStore(dir);
                var loaded = b.Load();
                Assert.AreEqual(original, GuidedProgressSerializer.ToJson(loaded));
                Assert.IsFalse(File.Exists(a.Path + ".tmp"));
                var quarantined = Directory.GetFiles(dir, "*.interrupted-*");
                Assert.AreEqual(1, quarantined.Length);
                Assert.AreEqual("partial", File.ReadAllText(quarantined[0]));
                b.Save(loaded);
                File.WriteAllText(a.Path + ".tmp", "other partial");
                File.WriteAllText(a.Path, "broken");
                Assert.Throws<SaveDataException>(() => new FileGuidedProgressStore(dir).Load());
                Assert.AreEqual("other partial", File.ReadAllText(a.Path + ".tmp"));
                File.Delete(a.Path);
                Assert.Throws<IOException>(() => new FileGuidedProgressStore(dir).Load());
                Assert.AreEqual("other partial", File.ReadAllText(a.Path + ".tmp"));
            }
            finally { Directory.Delete(dir, true); }
        }

        [TestCase(100)]
        [TestCase(1000)]
        [TestCase(2000)]
        public void QA14_確定位置が同じときは過去の成績意図を再書込みしない(int count)
        {
            var flow = Start();
            var checkpoint = flow.Checkpoint("input");
            var json = GuidedProgressSerializer.ToJson(new GuidedProgressRecord().WithCheckpoint(checkpoint));
            var intents = new List<string>();
            for (int i = 0; i < count; i++)
                intents.Add("{\"lesson\":\"math.test.sample\",\"run\":\"" + Guid.NewGuid().ToString("D") +
                    "\",\"step\":\"demo.predict\",\"group\":\"p\",\"phase\":\"Predict\",\"intent\":\"Completed\"}");
            json = json.Replace("\"intents\":[]", "\"intents\":[" + string.Join(",", intents) + "]");
            var store = new FaultStore { Json = json };
            var journal = new GuidedProgressJournal(store);
            Assert.AreEqual(count, journal.Record.Intents.Count);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 100; i++) Assert.IsTrue(journal.SaveCheckpoint(checkpoint));
            watch.Stop();
            var unchangedMs = watch.Elapsed.TotalMilliseconds;
            Assert.AreEqual(0, store.Saves);
            flow.SetPacing(PacingMode.Auto);
            watch.Restart();
            Assert.IsTrue(journal.SaveCheckpoint(flow.Checkpoint("input")));
            watch.Stop();
            Assert.AreEqual(1, store.Saves);
            Assert.AreEqual(count, journal.Record.Intents.Count);
            TestContext.Progress.WriteLine("QA14 intents=" + count + " jsonChars=" + store.Json.Length +
                " unchanged100ms=" + unchangedMs + " changedMemorySaveMs=" + watch.Elapsed.TotalMilliseconds);
        }

    }
}
