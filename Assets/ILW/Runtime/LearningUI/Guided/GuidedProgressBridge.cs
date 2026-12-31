using System;
using ILW.Learning.Core.Guided;
using ILW.Save;

namespace ILW.LearningUI.Guided
{
    /// <summary>既存の教材成績の記録経路に接続する。保存ファイルを直接編集・補正しない。</summary>
    public sealed class GuidedProgressBridge
    {
        private sealed class ExistingScoreSink : IGuidedScoreSink
        {
            private readonly IExerciseProgress progress;
            public ExistingScoreSink(IExerciseProgress progress) { this.progress = progress; }
            public void RecordCheck(string kindId, bool correct, string mistake, int hints) =>
                progress.Record(kindId, correct, mistake, hints);
            public void RecordPrediction(bool correct) => progress.RecordPrediction(correct);
        }

        private readonly GuidedAssessmentBridge assessment;
        public GuidedProgressBridge(IGuidedProgressStore store, IExerciseProgress progress)
        {
            if (progress == null) throw new ArgumentNullException(nameof(progress));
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
