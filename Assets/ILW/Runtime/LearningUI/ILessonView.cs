using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ILW.Learning.Core;
using ILW.Save;
using UnityEngine;

namespace ILW.LearningUI
{
    /// <summary>
    /// 教材ごとの画面（操作部品と 3D 表示）。教材の計算はせず、<see cref="LessonSnapshot"/> を描くことと、
    /// 操作を <see cref="LessonSession.SetParameter"/> に渡すことだけをする。
    /// 実装クラスには <see cref="LessonViewAttribute"/> を付け、ILW.LessonViews.* アセンブリに置く。
    /// </summary>
    public interface ILessonView : IDisposable
    {
        /// <summary>部品を作る（1回だけ呼ばれる）。</summary>
        void Build(LessonViewContext context);

        /// <summary>スナップショットを描く（開いた直後と、受理された変更のたびに呼ばれる）。</summary>
        void Render(LessonSnapshot snapshot);
    }

    /// <summary>教材画面が使える場所と道具。</summary>
    public sealed class LessonViewContext
    {
        public LessonViewContext(LessonSession session, RectTransform left, RectTransform right, Transform stage, Action<string> showMessage,
            IExerciseProgress progress = null)
        {
            Progress = progress ?? new UnsavedExerciseProgress();
            Session = session ?? throw new ArgumentNullException(nameof(session));
            Left = left;
            Right = right;
            Stage = stage;
            ShowMessage = showMessage ?? (_ => { });
        }

        public LessonSession Session { get; }
        public LessonDefinition Definition => Session.Definition;
        /// <summary>画面左の列（パラメータ操作など）。</summary>
        public RectTransform Left { get; }
        /// <summary>画面右の列（判定結果・説明など）。</summary>
        public RectTransform Right { get; }
        /// <summary>3D 表示を置く場所（ブースの上の空間）。</summary>
        public Transform Stage { get; }
        /// <summary>画面下にお知らせを出す（拒否された操作の理由など）。</summary>
        public Action<string> ShowMessage { get; }
        /// <summary>練習問題の成績（記録すると保存される）。</summary>
        public IExerciseProgress Progress { get; }
        /// <summary>練習問題の画面（作られたら入る。無い教材では null）。質問文を作るときに、今の問題を見る。</summary>
        public ExercisePanel Exercises { get; internal set; }

        /// <summary>
        /// パラメータを変更する。拒否されたら理由を画面に出す（黙って無視しない）。受理されたかを返す。
        /// </summary>
        public bool Change(string parameterId, ParameterValue value)
        {
            var result = Session.SetParameter(parameterId, value);
            if (!result.Accepted) ShowMessage("変更できなかった：" + result.Reason);
            return result.Accepted;
        }
    }

    /// <summary>教材画面が観察のカメラの距離に望むこと（任意）。</summary>
    public interface IObserveDistance
    {
        /// <summary>図を見る距離（m）。平らな図を画面いっぱいに見せたい教材が決める。</summary>
        float ObserveDistance { get; }
    }

    /// <summary>
    /// 教材画面が観察のカメラに望むこと（任意）。例：机の上の回路は少し上から見下ろした方が分かる。
    /// Game Core はこれを見てカメラを合わせる（個々の教材画面は知らない）。
    /// </summary>
    public interface IObservePreference
    {
        /// <summary>見下ろす角度（度）。</summary>
        float ObservePitch { get; }
    }

    /// <summary>教材画面から見た練習問題の成績。保存のしかたは Game Core が決める。</summary>
    public interface IExerciseProgress
    {
        ExerciseScore Score(string kindId);
        /// <summary>1問の結果を記録する（1問につき1回。答え直しは記録しない）。mistake はよくある間違いの説明、hints は答えるまでに見たヒントの数。</summary>
        void Record(string kindId, bool correct, string mistake = null, int hints = 0);
        /// <summary>予測を実験で確かめた（1 つの予測につき 1 回）。</summary>
        void RecordPrediction(bool hit);
    }

    /// <summary>保存しない成績（教材画面を単独で使うとき用）。</summary>
    public sealed class UnsavedExerciseProgress : IExerciseProgress
    {
        private readonly LessonProgress progress = new LessonProgress();
        public ExerciseScore Score(string kindId) => progress.Score(kindId);
        public void Record(string kindId, bool correct, string mistake = null, int hints = 0) => progress.Record(kindId, correct);
        public void RecordPrediction(bool hit) { }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
    public sealed class LessonViewAttribute : Attribute
    {
        public LessonViewAttribute(string lessonId) { LessonId = lessonId; }
        public string LessonId { get; }
    }

    /// <summary>教材IDから教材画面を探す（Game Core は個々の教材画面を知らない）。</summary>
    public static class LessonViewRegistry
    {
        public const string AssemblyPrefix = "ILW.LessonViews.";

        public static IReadOnlyDictionary<string, Type> FindAll()
        {
            var map = new Dictionary<string, Type>(StringComparer.Ordinal);
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()
                         .Where(a => a.GetName().Name.StartsWith(AssemblyPrefix, StringComparison.Ordinal)))
                foreach (var type in asm.GetTypes())
                {
                    // 1 つの画面が、いくつもの教材を受け持ってよい（図を教材の側で決めている教材）
                    foreach (var attr in type.GetCustomAttributes<LessonViewAttribute>())
                    {
                        if (!typeof(ILessonView).IsAssignableFrom(type) || type.IsAbstract)
                            throw new InvalidOperationException(type.FullName + " に [LessonView] があるが ILessonView を実装していない。");
                        if (map.ContainsKey(attr.LessonId))
                            throw new InvalidOperationException("教材 \"" + attr.LessonId + "\" の画面が2つある：" + map[attr.LessonId].FullName + " と " + type.FullName);
                        map.Add(attr.LessonId, type);
                    }
                }
            return map;
        }

        /// <summary>画面があれば作る。無ければ null（暫定の画面で開く）。</summary>
        public static ILessonView Create(LessonId id)
        {
            return FindAll().TryGetValue(id.Value, out var type) ? (ILessonView)Activator.CreateInstance(type) : null;
        }
    }
}
