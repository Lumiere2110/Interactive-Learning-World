using System;
using ILW.Learning.Core.Guided;

namespace ILW.Save
{
    /// <summary>既存Progress/Studyの所有者だけが実装する。成績・履歴の構造は変更しない。</summary>
    public interface IGuidedScoreSink
    {
        void RecordCheck(string kindId, bool correct, string mistake, int hints);
        void RecordPrediction(bool correct);
    }

    /// <summary>
    /// Controllerの受理済み初回答を既存成績に最大1回だけ流す。
    /// 予測の成績は提出時ではなく、Adapterが実験で検証した時に記録する。
    /// </summary>
    public sealed class GuidedAssessmentBridge
    {
        private readonly GuidedProgressJournal journal;
        private readonly IGuidedScoreSink sink;
        public GuidedAssessmentBridge(GuidedProgressJournal journal, IGuidedScoreSink sink)
        {
            this.journal = journal ?? throw new ArgumentNullException(nameof(journal));
            this.sink = sink ?? throw new ArgumentNullException(nameof(sink));
        }
        public GuidedProgressJournal Journal => journal;

        public LearningSignalResult Accept(LearningFlowController flow, LearningFlowSignal signal, out GuidedRecordOutcome? outcome)
        {
            if (flow == null) throw new ArgumentNullException(nameof(flow));
            outcome = null;
            var key = flow.CurrentAssessmentKey;
            var definition = flow.CurrentAssessmentDefinition;
            var hints = flow.State.Assessment?.HintsShown ?? 0;
            var result = flow.Accept(signal);
            if (result.Accepted && result.FirstAnswer && key.HasValue && key.Value.Phase == LearningPhase.Check &&
                signal.Kind == LearningSignalKind.AnswerSubmitted)
                outcome = journal.RecordFirst(key.Value, () =>
                    sink.RecordCheck(definition.KindId, signal.Correct.Value, signal.MistakeId, hints));
            return result;
        }

        public GuidedRecordOutcome RecordVerifiedPrediction(LearningFlowController flow, LearningAssessmentKey key)
        {
            if (flow == null) throw new ArgumentNullException(nameof(flow));
            if (key.Phase != LearningPhase.Predict || flow.State.Mode == LearningMode.FreeExperiment ||
                flow.State.Status == LearningRunStatus.Reviewing || !flow.TryGetFirstAssessment(key, out var correct))
                return GuidedRecordOutcome.NotRecorded;
            return journal.RecordFirst(key, () => sink.RecordPrediction(correct));
        }
    }
}
