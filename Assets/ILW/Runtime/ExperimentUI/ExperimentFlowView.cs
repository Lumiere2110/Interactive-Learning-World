using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.LearningUI;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.ExperimentUI
{
    /// <summary>
    /// 実験の教材の画面の共通部分（科目によらない）：左の列の「1 理論・2 予測・3 実験・4 比較」の切り替え、観察と練習問題のタブ、理論の文。
    /// 段階ごとの部品は派生クラスが作る。計算も採点もしない（教材の純C# が行う）。
    /// ボタンの名前：Step_theory / Step_predict / Step_experiment / Step_compare。
    /// </summary>
    public abstract class ExperimentFlowView : ILessonView, IObservePreference
    {
        public virtual float ObservePitch => 48f;

        protected LessonViewContext Context { get; private set; }
        protected LessonSnapshot Snapshot { get; private set; }
        private LessonTabs tabs;
        private ExercisePanel exercises;
        private readonly Dictionary<ExperimentStep, Button> stepButtons = new Dictionary<ExperimentStep, Button>();
        private readonly Dictionary<ExperimentStep, List<GameObject>> stepParts = new Dictionary<ExperimentStep, List<GameObject>>();
        private Text theoryText;

        public ExperimentStep Step { get; private set; } = ExperimentStep.Theory;
        public bool ExerciseMode => tabs != null && tabs.ExerciseSelected;
        public ExercisePanel Exercises => exercises;
        public string TheoryText => (TheoryBox.HasLayout(Context.Definition) ? string.Join("\n", Context.Definition.Formulas.Select(f => f.Name + "　" + f.Expression + "\n" + f.Meaning)) + "\n" : "") + UiKit.Plain(theoryText);

        public void Build(LessonViewContext ctx)
        {
            Context = ctx ?? throw new ArgumentNullException(nameof(ctx));
            OnBuild(ctx.Definition);
            var assessable = ctx.Session.Feature<IAssessable>();
            tabs = LessonTabs.Build(ctx.Right, assessable != null, SetExerciseMode);
            tabs.Observe(ctx.Left, () => BuildLeft(ctx.Left));
            tabs.Observe(ctx.Right, () => BuildRight(RightColumn(ctx.Right, "ObserveScroll")));
            if (assessable != null)
            {
                exercises = new ExercisePanel(ctx, assessable, ExerciseHooks());
                tabs.Exercise(ctx.Left, () => exercises.BuildLeft(ctx.Left));
                tabs.Exercise(ctx.Right, () => exercises.BuildRight(RightColumn(ctx.Right, "ExerciseScroll")));
            }
            CreateStage(ctx.Stage);
            tabs.Select(false);
            ApplyStep();
        }

        /// <summary>右の列の中身を置く所（ふつうは列そのもの）。中身が長い教材は、流せる列にする。</summary>
        protected virtual Transform RightColumn(Transform right, string name) => right;
        protected abstract void OnBuild(LessonDefinition def);
        protected abstract void CreateStage(Transform stage);
        protected abstract void BuildPredict(Transform left);
        protected abstract void BuildExperiment(Transform left);
        protected abstract void BuildCompare(Transform left);
        protected abstract void BuildRight(Transform right);
        protected abstract ExerciseHooks ExerciseHooks();
        /// <summary>観察のときの表示を作り直す（段階が変わったとき・値が変わったとき）。</summary>
        protected abstract void RefreshObserve();
        /// <summary>予測の段階に入るとき、問題がまだ無ければ作る。</summary>
        protected abstract void EnsureTask();
        protected abstract string TheoryHeading { get; }
        protected abstract string TheoryNext { get; }

        private void Part(ExperimentStep step, Transform parent, Action build)
        {
            if (!stepParts.TryGetValue(step, out var list)) stepParts[step] = list = new List<GameObject>();
            var before = parent.childCount;
            build();
            for (var i = before; i < parent.childCount; i++) list.Add(parent.GetChild(i).gameObject);
        }

        private void BuildLeft(Transform left)
        {
            var steps = UiKit.ChoiceRow(left, "Steps", 40, 4);
            foreach (var (step, name, label) in new[]
                     {
                         (ExperimentStep.Theory, "theory", "1 理論"), (ExperimentStep.Predict, "predict", "2 予測"),
                         (ExperimentStep.Experiment, "experiment", "3 実験"), (ExperimentStep.Compare, "compare", "4 比較"),
                     })
            {
                var captured = step;
                stepButtons[step] = UiKit.Button(steps, "Step_" + name, label, () => SelectStep(captured), 19);
            }
            Part(ExperimentStep.Theory, left, () =>
            {
                UiKit.Heading(left, TheoryHeading);
                theoryText = TheoryBox.HasLayout(Context.Definition) ? TheoryBox.Create(left, Context.Definition.Formulas) : TheoryBox.Create(left);
            });
            Part(ExperimentStep.Predict, left, () => BuildPredict(left));
            Part(ExperimentStep.Experiment, left, () => BuildExperiment(left));
            Part(ExperimentStep.Compare, left, () => BuildCompare(left));
        }

        public void SelectStep(ExperimentStep step)
        {
            if (step == ExperimentStep.Predict) EnsureTask();
            Step = step;
            if (ExerciseMode) SetExerciseMode(false);
            ApplyStep();
            Refresh();
        }

        private void ApplyStep()
        {
            if (ExerciseMode) return;
            foreach (var kv in stepParts)
                foreach (var g in kv.Value) g.SetActive(kv.Key == Step);
            foreach (var kv in stepButtons) UiKit.SetSelected(kv.Value, kv.Key == Step);
        }

        public void SetExerciseMode(bool on)
        {
            if (on && exercises == null) { Context.ShowMessage("この教材には確認問題が無い。"); return; }
            tabs.Select(on);
            if (on) exercises.EnsureStarted();
            else ApplyStep();
            Refresh();
        }

        public void StartExercise(string kindId, int seed) => exercises.Start(kindId, seed);

        public void Render(LessonSnapshot s)
        {
            Snapshot = s ?? throw new ArgumentNullException(nameof(s));
            OnSnapshot(s);
            Refresh();
        }

        protected abstract void OnSnapshot(LessonSnapshot s);

        protected void Refresh()
        {
            if (Snapshot == null) return;
            if (ExerciseMode) { exercises.Refresh(); return; }
            UiKit.SetWrapped(theoryText, Theory());
            RefreshObserve();
        }

        /// <summary>まとめて値を変える（途中の値が正しくない組み合わせになる変更：プリセット・予測した変更）。拒否されたら理由を出す。</summary>
        protected bool ChangeAll(IReadOnlyDictionary<string, int> values)
        {
            var result = Context.Session.Restore(values.ToDictionary(kv => kv.Key, kv => ParameterValue.Integer(kv.Value)));
            if (!result.Accepted) Context.ShowMessage("変更できなかった：" + result.Reason);
            return result.Accepted;
        }

        protected static string Label(LessonDefinition def, string id) => def.Parameters.TryGetValue(id, out var t) ? t.Label : id;

        /// <summary>値を 1 つずつ変える行（−5・−・値・＋・＋5。5 の所は big で変えられる）。範囲外も教材に渡し、拒否の理由をそのまま出す。</summary>
        protected Text ValueRow(Transform parent, string id, Func<int, string> format, int big = 5)
        {
            var row = UiKit.Row(parent, "Value_" + id, 32, 4);
            var name = UiKit.Label(row, "Name", Label(Context.Definition, id), 16, UiKit.SubTextColor, TextAnchor.MiddleLeft);
            name.gameObject.AddComponent<LayoutElement>().preferredWidth = 150;
            foreach (var (suffix, label, delta) in new[] { ("minus5", "−" + big, -big), ("minus", "−", -1) })
            {
                var d = delta;
                UiKit.Button(row, "Val_" + id + "_" + suffix, label, () => Step1(id, d), 16);
            }
            var value = UiKit.Label(row, "Value", "", 18, UiKit.TextColor, TextAnchor.MiddleCenter);
            foreach (var (suffix, label, delta) in new[] { ("plus", "+", 1), ("plus5", "+" + big, big) })
            {
                var d = delta;
                UiKit.Button(row, "Val_" + id + "_" + suffix, label, () => Step1(id, d), 16);
            }
            value.name = "Value_" + id;
            return value;
        }

        private void Step1(string id, int delta) => Context.Change(id, ParameterValue.Integer(Snapshot.Parameters[id].AsInteger + delta));

        private string Theory()
        {
            var def = Context.Definition;
            var sb = new StringBuilder();
            if (!TheoryBox.HasLayout(def)) foreach (var f in def.Formulas)
                sb.AppendLine("<b>" + f.Name + "</b>　<color=#9CC8FF>" + f.Expression + "</color>").AppendLine(f.Meaning).AppendLine();
            foreach (var s in def.Sections.Take(2)) sb.AppendLine("<b>" + s.Heading + "</b>").AppendLine(s.Body).AppendLine();
            var about = AboutText.Of(def);
            if (about.Length > 0) sb.AppendLine(about).AppendLine();
            sb.Append("<color=#9AA8BA>" + TheoryNext + "</color>");
            return sb.ToString();
        }

        protected static string Mark(bool ok) => ok ? "<color=#7CE38C>一致</color>" : "<color=#FF6B5E>外れ</color>";

        public abstract void Dispose();
    }
}
