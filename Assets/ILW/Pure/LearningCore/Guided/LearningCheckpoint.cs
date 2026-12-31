using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Learning.Core.Guided
{
    /// <summary>成績の単位。出題seedや再挑戦回数ではなく、同一runの論理評価単位を識別する。</summary>
    public readonly struct LearningAssessmentKey : IEquatable<LearningAssessmentKey>
    {
        public LearningAssessmentKey(LessonId lesson, Guid run, string step, string group, LearningPhase phase)
        {
            if (string.IsNullOrEmpty(lesson.Value) || run == Guid.Empty || string.IsNullOrWhiteSpace(step) ||
                string.IsNullOrWhiteSpace(group) || (phase != LearningPhase.Check && phase != LearningPhase.Predict))
                throw new ArgumentException("評価単位が不正。");
            Lesson = lesson; Run = run; Step = step; Group = group; Phase = phase;
        }
        public bool IsValid => !string.IsNullOrEmpty(Lesson.Value) && Run != Guid.Empty && !string.IsNullOrWhiteSpace(Step) &&
            !string.IsNullOrWhiteSpace(Group) && (Phase == LearningPhase.Check || Phase == LearningPhase.Predict);
        public LessonId Lesson { get; }
        public Guid Run { get; }
        public string Step { get; }
        public string Group { get; }
        public LearningPhase Phase { get; }
        public bool Equals(LearningAssessmentKey other) => Lesson.Equals(other.Lesson) && Run == other.Run &&
            Step == other.Step && Group == other.Group && Phase == other.Phase;
        public override bool Equals(object obj) => obj is LearningAssessmentKey key && Equals(key);
        public override int GetHashCode() => Lesson.GetHashCode() ^ Run.GetHashCode() ^ (Step?.GetHashCode() ?? 0) ^ (Group?.GetHashCode() ?? 0) ^ (int)Phase;
    }

    public sealed class LearningAssessmentCheckpoint
    {
        public LearningAssessmentCheckpoint(string step, string group, LearningPhase phase, int attempts, bool? firstCorrect,
            bool eventuallyCorrect, int hints, IEnumerable<string> fingerprints)
        {
            if (string.IsNullOrWhiteSpace(step) || string.IsNullOrWhiteSpace(group) ||
                (phase != LearningPhase.Check && phase != LearningPhase.Predict) || attempts < 0 || hints < 0 ||
                (attempts == 0) != !firstCorrect.HasValue || (firstCorrect == true && !eventuallyCorrect) ||
                (attempts == 0 && eventuallyCorrect)) throw new ArgumentException("評価の保存状態が不正。");
            Step = step; Group = group; Phase = phase; Attempts = attempts; FirstCorrect = firstCorrect;
            EventuallyCorrect = eventuallyCorrect; Hints = hints;
            Fingerprints = Unique(fingerprints);
        }
        public string Step { get; }
        public string Group { get; }
        public LearningPhase Phase { get; }
        public int Attempts { get; }
        public bool? FirstCorrect { get; }
        public bool EventuallyCorrect { get; }
        public int Hints { get; }
        public IReadOnlyList<string> Fingerprints { get; }

        internal static IReadOnlyList<string> Unique(IEnumerable<string> values)
        {
            var array = (values ?? throw new ArgumentNullException(nameof(values))).ToArray();
            if (array.Any(string.IsNullOrWhiteSpace) || array.Distinct(StringComparer.Ordinal).Count() != array.Length)
                throw new ArgumentException("保存IDが空または重複。");
            return Array.AsReadOnly(array);
        }
    }

    /// <summary>
    /// 確定済みの論理位置と評価履歴。Unityオブジェクトや補間途中の姿勢を保存しない。
    /// 指紋は教材Adapterが現在の入力・問題生成規則から作る。Snapshot.Versionだけで復元を許さない。
    /// </summary>
    public sealed class LearningCheckpoint
    {
        public LearningCheckpoint(LessonId lesson, Guid runId, string stepId, int phaseIndex, LearningPhase phase,
            string recoveryRef, LearningSourcePosition source, string inputFingerprint, long generation,
            LearningMode mode, PresentationStyle presentation, PacingMode pacing, LearningCondition pending,
            bool finished, LearningQuestion question, bool? grade, string mistakeId, int hintNumber,
            IEnumerable<string> questionIds, IEnumerable<LearningAssessmentCheckpoint> assessments, bool phasePrepared = true)
        {
            var all = LearningCondition.AcceptedOperation | LearningCondition.PredictionSubmitted |
                LearningCondition.AnswerSubmitted | LearningCondition.AnimationCompleted;
            if (string.IsNullOrEmpty(lesson.Value) || runId == Guid.Empty || string.IsNullOrWhiteSpace(stepId) ||
                phaseIndex < 0 || !Enum.IsDefined(typeof(LearningPhase), phase) || !source.IsValid ||
                string.IsNullOrWhiteSpace(inputFingerprint) || generation < 0 || generation > 1000000000000L ||
                !Enum.IsDefined(typeof(LearningMode), mode) || mode == LearningMode.FreeExperiment ||
                !Enum.IsDefined(typeof(PresentationStyle), presentation) || !Enum.IsDefined(typeof(PacingMode), pacing) ||
                (pending & ~all) != 0 || hintNumber < 0 || (finished && pending != LearningCondition.None))
                throw new ArgumentException("ガイドの保存状態が不正。");
            Lesson = lesson; RunId = runId; StepId = stepId; PhaseIndex = phaseIndex; Phase = phase;
            RecoveryRef = recoveryRef; Source = source; InputFingerprint = inputFingerprint; Generation = generation;
            Mode = mode; Presentation = presentation; Pacing = pacing; Pending = pending; Finished = finished;
            Question = question; Grade = grade; MistakeId = mistakeId; HintNumber = hintNumber; PhasePrepared = phasePrepared;
            QuestionIds = LearningAssessmentCheckpoint.Unique(questionIds);
            Assessments = (assessments ?? throw new ArgumentNullException(nameof(assessments))).ToList().AsReadOnly();
            if (Assessments.Any(x => x == null) || Assessments.GroupBy(x => (x.Step, x.Group, x.Phase)).Any(g => g.Count() != 1) ||
                (question != null && !QuestionIds.Contains(question.InstanceId))) throw new ArgumentException("評価の保存状態が重複または欠落。");
        }

        public LessonId Lesson { get; }
        public Guid RunId { get; }
        public string StepId { get; }
        public int PhaseIndex { get; }
        public LearningPhase Phase { get; }
        public string RecoveryRef { get; }
        public LearningSourcePosition Source { get; }
        public string InputFingerprint { get; }
        public long Generation { get; }
        public LearningMode Mode { get; }
        public PresentationStyle Presentation { get; }
        public PacingMode Pacing { get; }
        public LearningCondition Pending { get; }
        public bool Finished { get; }
        // 最終問題を中断して閉じる場合だけ、復習シナリオの準備前の安全な論理状態を保存。
        public bool PhasePrepared { get; }
        public LearningQuestion Question { get; }
        public bool? Grade { get; }
        public string MistakeId { get; }
        public int HintNumber { get; }
        public IReadOnlyList<string> QuestionIds { get; }
        public IReadOnlyList<LearningAssessmentCheckpoint> Assessments { get; }
    }
}
