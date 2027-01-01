using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core;

namespace ILW.Explainer
{
    /// <summary>
    /// 計算エンジンとのつなぎ口。教材データの state（文字列）を受け取り、既存の計算エンジンで計算した結果を返す。
    /// 教材データには答えを書かず、字幕の値と演出の対象は、ここで計算したものだけを使う。
    /// </summary>
    public interface IExplainerModelSource
    {
        /// <summary>state が正しくなければ <see cref="FormatException"/>（読み込み時に教材データの不備として報告する）。</summary>
        ExplainerFrame Evaluate(IReadOnlyDictionary<string, string> state);
    }

    /// <summary>ある時点に見せる計算結果。</summary>
    public sealed class ExplainerFrame
    {
        public ExplainerFrame(object model, IReadOnlyDictionary<string, string> values,
            IReadOnlyDictionary<string, IReadOnlyList<ExplainerEffectKind>> targets)
        {
            Model = model ?? throw new ArgumentNullException(nameof(model));
            Values = values ?? throw new ArgumentNullException(nameof(values));
            Targets = targets ?? throw new ArgumentNullException(nameof(targets));
        }

        /// <summary>舞台が描くもの（教材ごとの型）。</summary>
        public object Model { get; }
        /// <summary>字幕の {名前} に入る値。その状態で意味のあるものだけ。</summary>
        public IReadOnlyDictionary<string, string> Values { get; }
        /// <summary>演出の対象の名前と、使える演出。その状態で実際にあるものだけ。</summary>
        public IReadOnlyDictionary<string, IReadOnlyList<ExplainerEffectKind>> Targets { get; }
    }

    /// <summary>再生する 1 区切り（字幕 1 つ。計算と字幕の穴埋めは済んでいる）。</summary>
    public sealed class ExplainerStep
    {
        internal ExplainerStep(int index, int scene, double start, double duration, string caption, ExplainerFrame frame, IReadOnlyList<ExplainerEffect> effects)
        {
            Index = index;
            Scene = scene;
            Start = start;
            Duration = duration;
            Caption = caption;
            Frame = frame;
            Effects = effects;
        }

        public int Index { get; }
        /// <summary>場面の番号（0 始まり）。</summary>
        public int Scene { get; }
        public double Start { get; }
        public double Duration { get; }
        public double End => Start + Duration;
        public string Caption { get; }
        public ExplainerFrame Frame { get; }
        public IReadOnlyList<ExplainerEffect> Effects { get; }
    }

    /// <summary>
    /// 教材データを計算エンジンにかけて、再生できる並びにしたもの（不変）。
    /// 全部の字幕を始める前に計算するので、データの不備が再生の途中で見つかることはない。
    /// </summary>
    public sealed class ExplainerTimeline
    {
        private ExplainerTimeline(ExplainerDefinition definition, IReadOnlyList<ExplainerStep> steps)
        {
            Definition = definition;
            Steps = steps;
            SceneTitles = definition.Scenes.Select(s => s.Title).ToList().AsReadOnly();
            Duration = steps[steps.Count - 1].End;
        }

        public ExplainerDefinition Definition { get; }
        public IReadOnlyList<ExplainerStep> Steps { get; }
        public IReadOnlyList<string> SceneTitles { get; }
        public double Duration { get; }

        public ExplainerStep FirstOf(int scene) => Steps.First(s => s.Scene == scene);
        public ExplainerStep LastOf(int scene) => Steps.Last(s => s.Scene == scene);

        /// <summary>秒数の指定が無い字幕を見せる長さ（1 秒に 7 字。短い字幕でも 3 秒）。</summary>
        public static double ReadingSeconds(string caption) => System.Math.Max(3.0, 1.5 + caption.Count(c => !char.IsWhiteSpace(c)) / 7.0);

        /// <summary>不備はすべて集めて <see cref="LessonDataException"/> にする。</summary>
        public static ExplainerTimeline Build(ExplainerDefinition definition, IExplainerModelSource source)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (source == null) throw new ArgumentNullException(nameof(source));
            var problems = new List<string>();
            var steps = new List<ExplainerStep>();
            var start = 0.0;
            for (var s = 0; s < definition.Scenes.Count; s++)
            {
                var scene = definition.Scenes[s];
                for (var c = 0; c < scene.Cues.Count; c++)
                {
                    var cue = scene.Cues[c];
                    var where = "場面 " + scene.Id + " の " + (c + 1) + " 番目の字幕";
                    string caption;
                    ExplainerFrame frame;
                    try
                    {
                        frame = source.Evaluate(Merge(scene.State, cue.State));
                        caption = TextTemplate.Fill(cue.Caption, frame.Values);
                    }
                    catch (Exception e) when (e is FormatException || e is KeyNotFoundException)
                    {
                        problems.Add(where + "：" + e.Message);
                        continue;
                    }
                    var duration = cue.Seconds ?? ReadingSeconds(caption);
                    foreach (var e in cue.Effects)
                    {
                        if (!frame.Targets.TryGetValue(e.Target, out var kinds)) problems.Add(where + "：演出の対象 \"" + e.Target + "\" は、この状態には無い。");
                        else if (!kinds.Contains(e.Kind)) problems.Add(where + "：対象 \"" + e.Target + "\" に " + e.Kind + " は使えない。");
                        if (e.At >= duration) problems.Add(where + "：演出が始まる " + e.At + " 秒より先に、字幕が " + duration + " 秒で終わる。");
                    }
                    steps.Add(new ExplainerStep(steps.Count, s, start, duration, caption, frame, cue.Effects));
                    start += duration;
                }
            }
            if (problems.Count == 0 && steps.Count == 0) problems.Add("字幕が 1 つも無い。");
            if (problems.Count > 0) throw new LessonDataException("解説 " + definition.Lesson, problems);
            return new ExplainerTimeline(definition, steps.AsReadOnly());
        }

        private static IReadOnlyDictionary<string, string> Merge(IReadOnlyDictionary<string, string> scene, IReadOnlyDictionary<string, string> cue)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in scene) d[kv.Key] = kv.Value;
            foreach (var kv in cue) d[kv.Key] = kv.Value;
            foreach (var k in d.Where(kv => kv.Value.Length == 0).Select(kv => kv.Key).ToList()) d.Remove(k);
            return d;
        }
    }
}
