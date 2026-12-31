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
        public GuidedProgressJournal(IGuidedProgressStore store)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            Record = store.Load() ?? throw new InvalidOperationException("ガイド保存の読み込みに失敗。");
        }
        public GuidedProgressRecord Record { get; private set; }
        public bool Blocked => blocked;
        public string Error { get; private set; }

        public bool SaveCheckpoint(LearningCheckpoint checkpoint)
        {
            if (blocked) return false;
            if (checkpoint == null) throw new ArgumentNullException(nameof(checkpoint));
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
                return existing == GuidedRecordIntent.Completed ? GuidedRecordOutcome.AlreadyRecorded : GuidedRecordOutcome.Uncertain;
            if (blocked || !Commit(Record.WithIntent(key, GuidedRecordIntent.Pending))) return GuidedRecordOutcome.NotRecorded;
            try { writeExisting(); }
            catch (Exception e)
            {
                blocked = true;
                Error = "既存成績の書込み結果が不明。自動再送しない：" + e.Message;
                return GuidedRecordOutcome.Uncertain;
            }
            return Commit(Record.WithIntent(key, GuidedRecordIntent.Completed)) ?
                GuidedRecordOutcome.Recorded : GuidedRecordOutcome.Uncertain;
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
