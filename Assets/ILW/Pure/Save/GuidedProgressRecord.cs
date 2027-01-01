using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using ILW.Learning.Core;
using ILW.Learning.Core.Guided;

namespace ILW.Save
{
    public enum GuidedRecordIntent { Pending, Completed }

    /// <summary>既存progress.json・study-log.jsonと独立した確定位置と成績書込みの意図。</summary>
    public sealed class GuidedProgressRecord
    {
        private readonly Dictionary<LessonId, LearningCheckpoint> lessons;
        private readonly Dictionary<LearningAssessmentKey, GuidedRecordIntent> intents;

        public GuidedProgressRecord() : this(new Dictionary<LessonId, LearningCheckpoint>(), new Dictionary<LearningAssessmentKey, GuidedRecordIntent>()) { }

        internal GuidedProgressRecord(IDictionary<LessonId, LearningCheckpoint> lessons, IDictionary<LearningAssessmentKey, GuidedRecordIntent> intents)
        {
            this.lessons = new Dictionary<LessonId, LearningCheckpoint>(lessons);
            this.intents = new Dictionary<LearningAssessmentKey, GuidedRecordIntent>(intents);
            Lessons = new ReadOnlyDictionary<LessonId, LearningCheckpoint>(this.lessons);
            Intents = new ReadOnlyDictionary<LearningAssessmentKey, GuidedRecordIntent>(this.intents);
        }
        public IReadOnlyDictionary<LessonId, LearningCheckpoint> Lessons { get; }
        public IReadOnlyDictionary<LearningAssessmentKey, GuidedRecordIntent> Intents { get; }

        public GuidedProgressRecord WithCheckpoint(LearningCheckpoint checkpoint)
        {
            if (checkpoint == null) throw new ArgumentNullException(nameof(checkpoint));
            var copy = new Dictionary<LessonId, LearningCheckpoint>(lessons) { [checkpoint.Lesson] = checkpoint };
            return new GuidedProgressRecord(copy, intents);
        }
        internal GuidedProgressRecord WithIntent(LearningAssessmentKey key, GuidedRecordIntent intent)
        {
            if (!Enum.IsDefined(typeof(GuidedRecordIntent), intent)) throw new ArgumentException("評価記録の状態が不正。");
            if (intents.TryGetValue(key, out var old) && old == GuidedRecordIntent.Completed && intent != old)
                throw new InvalidOperationException("完了した成績記録を未確定に戻せない。");
            var copy = new Dictionary<LearningAssessmentKey, GuidedRecordIntent>(intents) { [key] = intent };
            return new GuidedProgressRecord(lessons, copy);
        }
    }

    public enum GuidedRecordOutcome { Recorded, AlreadyRecorded, Uncertain, NotRecorded }

    /// <summary>
    /// 先に書込み意図を永続化し、既存APIを一回だけ呼び、完了の意図を保存する。
    /// API呼出後の失敗は再実行しない。既存データは直接編集しない。
    /// </summary>
    public sealed class GuidedProgressJournal
    {
        private readonly IGuidedProgressStore store;
        private bool blocked;
        private readonly HashSet<LessonId> unresolved = new HashSet<LessonId>();
        public GuidedProgressJournal(IGuidedProgressStore store)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            Record = store.Load() ?? throw new InvalidOperationException("ガイド保存の読み込みに失敗。");
            foreach (var intent in Record.Intents)
                if (intent.Value == GuidedRecordIntent.Pending) unresolved.Add(intent.Key.Lesson);
        }
        public GuidedProgressRecord Record { get; private set; }
        public bool Blocked => blocked;
        public string Error { get; private set; }

        /// <summary>中断した成績確定の意図が残る教材は、別のrunを開始しても自動再送・位置の上書きをしない。</summary>
        public bool HasUnresolvedIntent(LessonId lesson) => unresolved.Contains(lesson);
        /// <summary>
        /// 学習者が承知した上で、中断した成績の書込みを「記録済み」とみなして教材を再び使えるようにする。
        /// 既存成績へは送らない（二重計上しない）。書き込めていなかった場合、その 1 回分は成績に入らない。
        /// </summary>
        public bool AcknowledgeUnresolved(LessonId lesson)
        {
            if (!HasUnresolvedIntent(lesson)) return !blocked;
            var record = Record;
            foreach (var intent in Record.Intents)
                if (intent.Value == GuidedRecordIntent.Pending && intent.Key.Lesson.Equals(lesson))
                    record = record.WithIntent(intent.Key, GuidedRecordIntent.Completed);
            if (!Commit(record)) return false;
            unresolved.Remove(lesson);
            return true;
        }

        private bool RefuseUnresolved(LessonId lesson)
        {
            if (!HasUnresolvedIntent(lesson)) return false;
            Error = "この教材の成績確定が中断しています。記録を保護するため授業の保存・再送を停止しました。";
            return true;
        }
        public bool SaveCheckpoint(LearningCheckpoint checkpoint)
        {
            if (blocked) return false;
            if (checkpoint == null) throw new ArgumentNullException(nameof(checkpoint));
            if (RefuseUnresolved(checkpoint.Lesson)) return false;
            // 記録意図はここでは変化しない。全意図を2回シリアライズする必要はない。
            if (Record.Lessons.TryGetValue(checkpoint.Lesson, out var old) &&
                GuidedProgressSerializer.Checkpoint(checkpoint) == GuidedProgressSerializer.Checkpoint(old)) return true;
            return Commit(Record.WithCheckpoint(checkpoint));
        }

        public GuidedRecordOutcome RecordFirst(LearningAssessmentKey key, Action writeExisting)
        {
            if (!key.IsValid) throw new ArgumentException("評価単位が不正。", nameof(key));
            if (writeExisting == null) throw new ArgumentNullException(nameof(writeExisting));
            if (Record.Intents.TryGetValue(key, out var existing))
            {
                if (existing == GuidedRecordIntent.Completed) return GuidedRecordOutcome.AlreadyRecorded;
                RefuseUnresolved(key.Lesson);
                return GuidedRecordOutcome.Uncertain;
            }
            if (blocked || RefuseUnresolved(key.Lesson) || !Commit(Record.WithIntent(key, GuidedRecordIntent.Pending))) return GuidedRecordOutcome.NotRecorded;
            unresolved.Add(key.Lesson);
            try { writeExisting(); }
            catch (Exception e)
            {
                blocked = true;
                Error = "既存成績の書込み結果が不明。自動再送しない：" + e.Message;
                return GuidedRecordOutcome.Uncertain;
            }
            if (!Commit(Record.WithIntent(key, GuidedRecordIntent.Completed))) return GuidedRecordOutcome.Uncertain;
            unresolved.Remove(key.Lesson);
            return GuidedRecordOutcome.Recorded;
        }

        private bool Commit(GuidedProgressRecord record)
        {
            if (blocked) return false;
            try { store.Save(record); Record = record; Error = null; return true; }
            catch (Exception e)
            {
                // 保存の成否不明のまま次の操作で上書きしない。
                blocked = true; Error = "ガイド進捗を保存できない。既存成績は再送しない：" + e.Message;
                return false;
            }
        }
    }
}
