using System;
using System.IO;
using ILW.Learning.Core.Guided;
using ILW.Save;

namespace ILW.LearningUI.Guided
{
    /// <summary>
    /// ガイド用の記録経路は永続化の成否を返す。失敗時にも一部の記録が残り得るため、再送は禁止。
    /// 従来の IExerciseProgress の利用者には追加の実装を要求しない。
    /// </summary>
    public interface IGuidedExerciseProgress : IExerciseProgress
    {
        bool TryRecordGuidedCheck(string kindId, bool correct, string mistake, int hints);
        bool TryRecordGuidedPrediction(bool correct);
    }

    /// <summary>既存の教材成績の記録経路に接続する。保存ファイルを直接編集・補正しない。</summary>
    public sealed class GuidedProgressBridge
    {
        private sealed class ExistingScoreSink : IGuidedScoreSink
        {
            private readonly IExerciseProgress progress;
            public ExistingScoreSink(IExerciseProgress progress) { this.progress = progress; }
            public void RecordCheck(string kindId, bool correct, string mistake, int hints)
            {
                if (progress is IGuidedExerciseProgress checkedProgress)
                {
                    if (!checkedProgress.TryRecordGuidedCheck(kindId, correct, mistake, hints))
                        throw new IOException("既存成績・履歴の永続化が確認できない。");
                }
                else progress.Record(kindId, correct, mistake, hints); // 明示した保存なしテスト用のみ
            }
            public void RecordPrediction(bool correct)
            {
                if (progress is IGuidedExerciseProgress checkedProgress)
                {
                    if (!checkedProgress.TryRecordGuidedPrediction(correct))
                        throw new IOException("既存予測履歴の永続化が確認できない。");
                }
                else progress.RecordPrediction(correct);
            }
        }

        private readonly GuidedAssessmentBridge assessment;
        public GuidedProgressBridge(IGuidedProgressStore store, IExerciseProgress progress)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            if (!(progress is IGuidedExerciseProgress) && !(progress is UnsavedExerciseProgress))
                throw new ArgumentException("ガイドには成績保存の成否を返すAPIが必要。", nameof(progress));
            assessment = new GuidedAssessmentBridge(new GuidedProgressJournal(store), new ExistingScoreSink(progress));
        }
        public GuidedProgressJournal Journal => assessment.Journal;

        internal LearningSignalResult Accept(LearningFlowController flow, LearningFlowSignal signal, out string error)
        {
            var result = assessment.Accept(flow, signal, out var outcome);
            error = OutcomeError(outcome);
            return result;
        }

        internal string VerifyPrediction(LearningFlowController flow, LearningAssessmentKey key) =>
            OutcomeError(assessment.RecordVerifiedPrediction(flow, key));

        private string OutcomeError(GuidedRecordOutcome? outcome)
        {
            if (outcome == GuidedRecordOutcome.NotRecorded || outcome == GuidedRecordOutcome.Uncertain)
                return Journal.Error ?? "成績の記録結果を確認できません。自動で再送しません。";
            return null;
        }
    }

    /// <summary>
    /// 教材Adapterの任意機能。指紋には復元可能な入力・教材定義・問題生成規則を含める。
    /// SessionのVersionやハッシュコードのみを指紋にしない。復元前に既存モデルを無断変更しない。
    /// </summary>
    public interface ILearningCheckpointSource
    {
        string InputFingerprint { get; }
    }
}
