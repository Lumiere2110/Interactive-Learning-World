using System;
using System.Collections.Generic;
using ILW.Learning.Core;

namespace ILW.Explainer
{
    /// <summary>演出の種類。どう見せるかは、教材ごとの舞台（IExplainerStage）が決める。</summary>
    public enum ExplainerEffectKind
    {
        /// <summary>対象を目立たせる。</summary>
        Highlight,
        /// <summary>始まる時刻まで対象を隠しておき、そこで現す。</summary>
        Reveal,
    }

    /// <summary>1 つの演出（教材データ）。時刻は、その字幕が始まってからの秒。</summary>
    public sealed class ExplainerEffect
    {
        public ExplainerEffect(ExplainerEffectKind kind, string target, double at = 0, double? seconds = null)
        {
            Kind = kind;
            Target = target ?? throw new ArgumentNullException(nameof(target));
            At = at;
            Seconds = seconds;
        }

        public ExplainerEffectKind Kind { get; }
        /// <summary>対象の名前（例：counterexample）。中身が何かは、計算した結果が決める。</summary>
        public string Target { get; }
        public double At { get; }
        /// <summary>続く長さ。null なら字幕の終わりまで。</summary>
        public double? Seconds { get; }
    }

    /// <summary>字幕 1 つと、その間に見せるもの（教材データ）。</summary>
    public sealed class ExplainerCue
    {
        public ExplainerCue(string caption, double? seconds, IReadOnlyDictionary<string, string> state, IReadOnlyList<ExplainerEffect> effects)
        {
            Caption = caption ?? throw new ArgumentNullException(nameof(caption));
            Seconds = seconds;
            State = state ?? new Dictionary<string, string>();
            Effects = effects ?? Array.Empty<ExplainerEffect>();
        }

        /// <summary>字幕。{名前} には計算した値が入る。</summary>
        public string Caption { get; }
        /// <summary>見せる秒数。null なら字幕の長さから決める。</summary>
        public double? Seconds { get; }
        /// <summary>モデルの状態（場面の状態への上書き。空文字はその指定をやめる）。</summary>
        public IReadOnlyDictionary<string, string> State { get; }
        public IReadOnlyList<ExplainerEffect> Effects { get; }
    }

    /// <summary>場面（教材データ）。</summary>
    public sealed class ExplainerScene
    {
        public ExplainerScene(string id, string title, IReadOnlyDictionary<string, string> state, IReadOnlyList<ExplainerCue> cues)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Title = title ?? throw new ArgumentNullException(nameof(title));
            State = state ?? new Dictionary<string, string>();
            Cues = cues ?? throw new ArgumentNullException(nameof(cues));
        }

        public string Id { get; }
        public string Title { get; }
        public IReadOnlyDictionary<string, string> State { get; }
        public IReadOnlyList<ExplainerCue> Cues { get; }
    }

    /// <summary>1 つの教材のモデル解説（教材データ。Resources/Explainers/教材ID.json）。</summary>
    public sealed class ExplainerDefinition
    {
        public ExplainerDefinition(LessonId lesson, string title, IReadOnlyList<ExplainerScene> scenes)
        {
            Lesson = lesson;
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Scenes = scenes ?? throw new ArgumentNullException(nameof(scenes));
        }

        public LessonId Lesson { get; }
        public string Title { get; }
        public IReadOnlyList<ExplainerScene> Scenes { get; }
    }
}
