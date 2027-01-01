using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Learning.Core.Guided
{
    /// <summary>同じ論理位置の表示データ。最終問題では解説・強調を渡さない。</summary>
    public sealed class LearningFrame
    {
        internal LearningFrame(LearningFrameToken token, LearningSourcePosition before, LearningPhaseDefinition phase,
            int phaseIndex, IReadOnlyDictionary<string, string> narrationArgs, LearningCondition pending, string scenarioRef, string recoveryRef, GuidedAssessmentDefinition assessment,
            bool reviewing, bool hideAnswerAids, IEnumerable<string> usedQuestionFingerprints, IReadOnlyDictionary<string,bool> verifiedPredictions)
        {
            Token = token; PhaseIndex = phaseIndex; Before = before; After = token.Source; ScenarioRef = scenarioRef; RecoveryRef = recoveryRef;
            PendingConditions = pending; AssessmentRef = phase.AssessmentRef;
            AssessmentVisibility = assessment?.Visibility ?? LearningAssessmentVisibility.Guided;
            IsReviewing = reviewing; HideAnswerAids = hideAnswerAids;
            NarrationKey = hideAnswerAids ? null : phase.ExplanationKey;
            DetailKey = hideAnswerAids ? null : phase.DetailKey;
            NarrationArgs = hideAnswerAids ? GuidedLessonDefinition.Freeze(new Dictionary<string, string>()) : narrationArgs;
            FocusIds = hideAnswerAids ? Array.Empty<string>() : phase.FocusIds;
            UsedQuestionFingerprints = Array.AsReadOnly((usedQuestionFingerprints ?? Array.Empty<string>()).OrderBy(x => x, StringComparer.Ordinal).ToArray());
            VerifiedPredictions = hideAnswerAids ? GuidedLessonDefinition.Freeze(new Dictionary<string,bool>()) : verifiedPredictions;
        }

        public LearningFrameToken Token { get; }
        public Guid RunId => Token.RunId;
        public string StepId => Token.StepId;
        public LearningPhase Phase => Token.Phase;
        public long Generation => Token.Generation;
        public int PhaseIndex { get; }
        public LearningSourcePosition Before { get; }
        public LearningSourcePosition After { get; }
        public string ScenarioRef { get; }
        public string RecoveryRef { get; }
        public string NarrationKey { get; }
        public IReadOnlyDictionary<string, string> NarrationArgs { get; }
        public string DetailKey { get; }
        public IReadOnlyList<string> FocusIds { get; }
        public LearningCondition PendingConditions { get; }
        public string AssessmentRef { get; }
        public LearningAssessmentVisibility AssessmentVisibility { get; }
        public bool IsReviewing { get; }
        public bool HideAnswerAids { get; }
        public IReadOnlyList<string> UsedQuestionFingerprints { get; }
        public IReadOnlyDictionary<string,bool> VerifiedPredictions { get; }
    }
}
