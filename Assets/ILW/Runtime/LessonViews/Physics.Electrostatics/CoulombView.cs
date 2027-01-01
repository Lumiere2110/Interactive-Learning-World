using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ILW.Assessment;
using ILW.Experiments;
using ILW.ExperimentUI;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.Lessons.Physics.Electrostatics;
using ILW.Models.Physics;
using ILW.Models.Physics.Display;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LessonViews.Physics.Electrostatics
{
    /// <summary>
    /// 実験 1「クーロンの法則」の画面。左：段階（理論・予測・実験・比較）ごとの操作。右：結果・計算の手順・理想化と現実のずれ・表示の約束。
    /// 中央：実験台の上の電荷と力の矢印（<see cref="CoulombStage"/>）。計算も採点もしない（予測の比較も教材の純C# が行う）。
    /// ボタンの名前：Step_*・Pred_ratio_*・Pred_kind_*・PredNum_*・Pred_new・Pred_commit・Val_*_minus/plus・Exp_apply・Exp_compare・Cmp_again。
    /// </summary>
    [LessonView(CoulombLesson.IdText)]
    public sealed class CoulombView : ILessonView, IObservePreference, IPilotLessonView
    {
        /// <summary>実験台の上の盤は上から見下ろした方が分かる。</summary>
        public float ObservePitch => 40f;

        private LessonViewContext context;
        private CoulombTexts texts;
        private LessonSnapshot snapshot;
        private LessonTabs tabs;
        private ExercisePanel exercises;

        private readonly Dictionary<ExperimentStep, Button> stepButtons = new Dictionary<ExperimentStep, Button>();
        private readonly Dictionary<ExperimentStep, List<GameObject>> stepParts = new Dictionary<ExperimentStep, List<GameObject>>();
        private readonly Dictionary<string, Button> ratioButtons = new Dictionary<string, Button>();
        private readonly Dictionary<Interaction, Button> kindButtons = new Dictionary<Interaction, Button>();
        private readonly Dictionary<string, Text> valueTexts = new Dictionary<string, Text>();
        private Text theoryText, predictPrompt, numericText, experimentText, compareText;
        private Button numericToggle, commitButton, applyButton, compareButton;
        private Text resultText, stepsText, idealText, legendText;
        private int seedCounter = 1;

        public const int MinExponent = -12;
        public const int MaxExponent = 0;

        public CoulombResult Result { get; private set; }
        public CoulombStage Stage { get; private set; }
        public ExperimentStep Step { get; private set; } = ExperimentStep.Theory;
        public PredictionTask Task { get; private set; }
        public string PredictedRatio { get; private set; }
        public Interaction? PredictedKind { get; private set; }
        public bool NumericOn { get; private set; }
        public int Mantissa { get; private set; } = 10;
        public int Exponent { get; private set; } = -6;
        /// <summary>予測を決めた（変えられない）。</summary>
        public bool Committed { get; private set; }
        /// <summary>予測した変更を実験台で行った。</summary>
        public bool Applied { get; private set; }
        public PredictionComparison Comparison { get; private set; }

        public bool ExerciseMode => tabs != null && tabs.ExerciseSelected;
        public ExercisePanel Exercises => exercises;
        public string ResultText => UiKit.Plain(resultText);
        public string StepsText => UiKit.Plain(stepsText);
        public string LegendText => UiKit.Plain(legendText);
        public string PromptText => UiKit.Plain(predictPrompt);
        public string ExperimentText => UiKit.Plain(experimentText);
        public string CompareText => UiKit.Plain(compareText);
        public string TheoryText => UiKit.Plain(theoryText);

        public IPilotCheckpointAdapter CreatePilotAdapter() =>
            new GuidedCoulombAdapter(GuidedCoulombContent.Parse(context.Definition));

        public void Build(LessonViewContext ctx)
        {
            context = ctx ?? throw new ArgumentNullException(nameof(ctx));
            texts = new CoulombTexts(ctx.Definition);
            var assessable = ctx.Session.Feature<IAssessable>();
            tabs = LessonTabs.Build(ctx.Right, assessable != null, SetExerciseMode);
            tabs.Observe(ctx.Left, () => BuildLeft(ctx.Left, ctx.Definition));
            tabs.Observe(ctx.Right, () => BuildRight(ctx.Right));
            if (assessable != null)
            {
                exercises = new ExercisePanel(ctx, assessable, ExerciseHooks());
                tabs.Exercise(ctx.Left, () => exercises.BuildLeft(ctx.Left));
                tabs.Exercise(ctx.Right, () => exercises.BuildRight(ctx.Right));
            }
            Stage = CoulombStage.Create(ctx.Stage);
            tabs.Select(false);
            ApplyStep();
        }

        // ---------------- 左の列 ----------------

        private static string Label(LessonDefinition def, string id) => def.Parameters.TryGetValue(id, out var t) ? t.Label : id;

        private void Part(ExperimentStep step, Transform parent, Action build)
        {
            if (!stepParts.TryGetValue(step, out var list)) stepParts[step] = list = new List<GameObject>();
            var before = parent.childCount;
            build();
            for (var i = before; i < parent.childCount; i++) list.Add(parent.GetChild(i).gameObject);
        }

        private void BuildLeft(Transform left, LessonDefinition def)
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
                UiKit.Heading(left, "理論：クーロンの法則");
                theoryText = TheoryBox.Create(left);
            });

            Part(ExperimentStep.Predict, left, () =>
            {
                UiKit.Heading(left, "予測：変えたら何倍？");
                predictPrompt = UiKit.Label(left, "PredictPrompt", "", 18, UiKit.TextColor);
                var ratios = UiKit.Grid(left, "PredRatios", new Vector2(UiKit.Pick(84f, 98f), 34f), 5);
                foreach (var c in CoulombPrediction.RatioChoices)
                {
                    var captured = c;
                    ratioButtons[c] = UiKit.Button(ratios.transform, "Pred_ratio_" + c.Replace("/", "_"), c + " 倍", () => ChooseRatio(captured), 17);
                }
                UiKit.Height(ratios, 2 * 38);
                var kinds = UiKit.Row(left, "PredKinds", 36);
                kindButtons[Interaction.Attract] = UiKit.Button(kinds, "Pred_kind_attract", "引き合う", () => ChooseKind(Interaction.Attract), 17);
                kindButtons[Interaction.Repel] = UiKit.Button(kinds, "Pred_kind_repel", "しりぞけ合う", () => ChooseKind(Interaction.Repel), 17);
                numericToggle = UiKit.Button(UiKit.Row(left, "PredNumToggleRow", 34), "PredNum_on", "", ToggleNumeric, 16);
                var num = UiKit.Row(left, "PredNum", 36, 4);
                UiKit.Button(num, "PredNum_m_minus", "−", () => SetMantissa(Mantissa - 1), 20);
                UiKit.Button(num, "PredNum_m_plus", "+", () => SetMantissa(Mantissa + 1), 20);
                numericText = UiKit.Label(num, "PredNumText", "", 18, UiKit.TextColor, TextAnchor.MiddleCenter);
                numericText.gameObject.AddComponent<LayoutElement>().preferredWidth = 170;
                UiKit.Button(num, "PredNum_e_minus", "10^−", () => SetExponent(Exponent - 1), 16);
                UiKit.Button(num, "PredNum_e_plus", "10^+", () => SetExponent(Exponent + 1), 16);
                var actions = UiKit.Row(left, "PredActions", 38);
                UiKit.Button(actions, "Pred_new", "問題を作り直す", NewTask, 17);
                commitButton = UiKit.Button(actions, "Pred_commit", "予測を決めて実験へ", Commit, 17);
            });

            Part(ExperimentStep.Experiment, left, () =>
            {
                UiKit.Heading(left, "実験：値を変えて確かめる");
                foreach (var id in new[] { CoulombLesson.Q1, CoulombLesson.Q2, CoulombLesson.R })
                {
                    var captured = id;
                    var row = UiKit.Row(left, "Value_" + id, 34, 4);
                    var name = UiKit.Label(row, "Name", Label(def, id), 17, UiKit.SubTextColor, TextAnchor.MiddleLeft);
                    name.gameObject.AddComponent<LayoutElement>().preferredWidth = 120;
                    UiKit.Button(row, "Val_" + id + "_minus5", "−5", () => StepValue(captured, -5), 16);
                    UiKit.Button(row, "Val_" + id + "_minus", "−", () => StepValue(captured, -1), 20);
                    valueTexts[id] = UiKit.Label(row, "Value", "", 20, UiKit.TextColor, TextAnchor.MiddleCenter);
                    UiKit.Button(row, "Val_" + id + "_plus", "+", () => StepValue(captured, +1), 20);
                    UiKit.Button(row, "Val_" + id + "_plus5", "+5", () => StepValue(captured, +5), 16);
                }
                applyButton = UiKit.Button(UiKit.Row(left, "ExpApplyRow", 40), "Exp_apply", "", ApplyPrediction, 17);
                experimentText = UiKit.Label(left, "ExperimentText", "", 17, UiKit.TextColor);
                compareButton = UiKit.Button(UiKit.Row(left, "ExpCompareRow", 38), "Exp_compare", "比較へ（予測と計算を並べる）", () => SelectStep(ExperimentStep.Compare), 17);
            });

            Part(ExperimentStep.Compare, left, () =>
            {
                UiKit.Heading(left, "比較：予測と計算");
                compareText = UiKit.Label(left, "CompareText", "", 17, UiKit.TextColor);
                compareText.lineSpacing = 1.1f;
                UiKit.Button(UiKit.Row(left, "CmpAgainRow", 38), "Cmp_again", "次の予測へ（いまの設定から）", () => { ResetPrediction(); NewTask(); SelectStep(ExperimentStep.Predict); }, 17);
            });
        }

        // ---------------- 右の列 ----------------

        private void BuildRight(Transform right)
        {
            UiKit.Heading(right, "結果");
            resultText = UiKit.Label(right, "Result", "", 18, UiKit.TextColor);
            UiKit.Heading(right, "計算の手順");
            stepsText = UiKit.Label(right, "Steps", "", 16, UiKit.TextColor);
            stepsText.lineSpacing = 1.1f;
            legendText = UiKit.Label(right, "Legend", "", 15, UiKit.WarningColor);
            UiKit.Heading(right, "理想化と現実のずれ");
            idealText = UiKit.Label(right, "Ideal", "", 16, UiKit.SubTextColor);
        }

        // ---------------- 操作 ----------------

        public void SelectStep(ExperimentStep step)
        {
            if (step == ExperimentStep.Predict && !Committed && (Task == null || (Result != null && !Task.Before.Equals(Result.Setting)))) CreateTask();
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

        private void CreateTask()
        {
            if (Result == null) return;
            ResetPrediction();
            Task = CoulombPrediction.Create(Result.Setting, seedCounter++);
        }

        /// <summary>いまの設定から予測の問題を作る（決めた予測は消す）。</summary>
        public void NewTask()
        {
            if (Result == null) return;
            CreateTask();
            Refresh();
        }

        private void ResetPrediction()
        {
            PredictedRatio = null;
            PredictedKind = null;
            Committed = false;
            Applied = false;
            Comparison = null;
        }

        public void ChooseRatio(string ratio)
        {
            if (Committed) { context.ShowMessage("予測は決めたあとは変えられない。「次の予測へ」で新しい問題にする。"); return; }
            PredictedRatio = ratio;
            Refresh();
        }

        public void ChooseKind(Interaction kind)
        {
            if (Committed) { context.ShowMessage("予測は決めたあとは変えられない。"); return; }
            PredictedKind = kind;
            Refresh();
        }

        public void ToggleNumeric()
        {
            if (Committed) return;
            NumericOn = !NumericOn;
            Refresh();
        }

        public void SetMantissa(int m)
        {
            if (Committed) return;
            if (m > 99)
            {
                if (Exponent < MaxExponent) { m = 10; Exponent++; }
                else m = 99;
            }
            else if (m < 10)
            {
                if (Exponent > MinExponent) { m = 99; Exponent--; }
                else m = 10;
            }
            Mantissa = m;
            Refresh();
        }

        public void SetExponent(int e)
        {
            if (Committed) return;
            Exponent = Mathf.Clamp(e, MinExponent, MaxExponent);
            Refresh();
        }

        public double? NumericPrediction => NumericOn ? CoulombPrediction.NumericValue(Mantissa, Exponent) : (double?)null;

        public void Commit()
        {
            if (Task == null) { context.ShowMessage(texts.T("predict.unavailable")); return; }
            if (PredictedRatio == null || !PredictedKind.HasValue) { context.ShowMessage("倍率と向きの両方を選んでから決める。"); return; }
            Committed = true;
            SelectStep(ExperimentStep.Experiment);
        }

        /// <summary>予測した変更を実験台で行う（まとめて変える）。</summary>
        public void ApplyPrediction()
        {
            if (!Committed || Applied || Task == null) return;
            var a = Task.After;
            var res = context.Session.Restore(new Dictionary<string, ParameterValue>
            {
                { CoulombLesson.Q1, ParameterValue.Integer(a.Q1) },
                { CoulombLesson.Q2, ParameterValue.Integer(a.Q2) },
                { CoulombLesson.R, ParameterValue.Integer(a.R) },
            });
            if (!res.Accepted) { context.ShowMessage("変更できなかった：" + res.Reason); return; }
            if (!Applied)
            {
                Applied = true;
                Comparison = Task.Compare(PredictedRatio, PredictedKind, NumericPrediction);
                context.Progress.RecordPrediction(Comparison.RatioCorrect && Comparison.KindCorrect);
                Refresh();
            }
        }

        private void StepValue(string id, int delta)
        {
            var v = snapshot.Parameters[id].AsInteger + delta;
            // 範囲外も教材に渡し、拒否の理由をそのまま出す
            context.Change(id, ParameterValue.Integer(v));
        }

        // ---------------- 練習問題 ----------------

        private ExerciseHooks ExerciseHooks() => new ExerciseHooks
        {
            MatrixLabels = _ => new string[0],
            MatrixHeading = _ => "",
            ShowNoNumber = false,
            PaintCell = (e, m, cell, a, b) => { },
            Legend = e => "図は出題した電荷の配置（力の矢印と値は答えになるので出さない）",
            // 力の矢印・値は答えになるので出さない
            Draw = (e, marks) => Stage.Show(((CoulombExerciseData)e.Data).Result, new CoulombStageOptions { ShowArrows = false, ShowForceLabels = false }),
        };

        public void SetExerciseMode(bool on)
        {
            if (on && exercises == null) { context.ShowMessage("この教材には確認問題が無い。"); return; }
            tabs.Select(on);
            if (on) exercises.EnsureStarted();
            else ApplyStep();
            Refresh();
        }

        public void StartExercise(string kindId, int seed) => exercises.Start(kindId, seed);

        // ---------------- 描画 ----------------

        public void Render(LessonSnapshot s)
        {
            snapshot = s ?? throw new ArgumentNullException(nameof(s));
            Result = s.ResultAs<CoulombResult>();
            SyncPredictionState();
            Refresh();
        }

        private void SyncPredictionState()
        {
            if (Result == null) return;
            if (!Committed)
            {
                if (Step == ExperimentStep.Predict && (Task == null || !Task.Before.Equals(Result.Setting)))
                    CreateTask();
                return;
            }
            if (!Applied && Task != null && Result.Setting.Equals(Task.After))
            {
                Applied = true;
                Comparison = Task.Compare(PredictedRatio, PredictedKind, NumericPrediction);
                context.Progress.RecordPrediction(Comparison.RatioCorrect && Comparison.KindCorrect);
            }
        }

        private void Refresh()
        {
            if (Result == null) return;
            if (ExerciseMode) { exercises.Refresh(); return; }
            var r = Result;
            foreach (var kv in valueTexts)
                kv.Value.text = kv.Key == CoulombLesson.R ? CoulombTexts.Centimeter(snapshot.Parameters[kv.Key].AsInteger) : CoulombTexts.NanoCoulomb(snapshot.Parameters[kv.Key].AsInteger);

            UiKit.SetWrapped(theoryText, Theory());
            RefreshPredict();
            RefreshExperiment();
            UiKit.SetWrapped(compareText, Comparison == null
                ? "<color=#9AA8BA>まだ比べる結果が無い。「2 予測」で予測を決め、「3 実験」で予測した変更を行うと、ここに予測と計算が並ぶ。</color>"
                : CompareBody(Comparison));

            UiKit.SetWrapped(resultText, texts.Result(r));
            UiKit.SetWrapped(stepsText, string.Join("\n", snapshot.Steps.Select(st => "<b>" + st.Title + "</b>\n" + st.Detail)));
            var clipped = r.Magnitude > 0 && CoulombDisplay.ForceScale.Clipped(r.Magnitude);
            UiKit.SetWrapped(legendText, "表示の約束：盤の 1 cm を 3D で 2 cm に拡大。赤＝正、青＝負の電荷（球の大きさは電気量の目安）。黄の矢印＝力（2 つの電荷の外側に描く。引き合うときは外から電荷を指す）。"
                + texts.Fill("arrow.legend", "per", Mathf.RoundToInt((float)(CoulombDisplay.ForceScale.LengthPerDecade / CoulombDisplay.BoardToWorld * 100)) + " cm（盤の目盛りで）")
                + (clipped ? texts.T("arrow.clipped") : ""));
            var ex = context.Session.Explanations;
            UiKit.SetWrapped(idealText, string.Join("\n", ex.Where(e => e.Key == "ideal" || e.Key == "near").Select(e => e.Body)));
            Stage.Show(r);
        }

        private string Theory()
        {
            var def = context.Definition;
            var sb = new StringBuilder();
            foreach (var f in def.Formulas)
                sb.AppendLine("<b>" + f.Name + "</b>　<color=#9CC8FF>" + f.Expression + "</color>").AppendLine(f.Meaning).AppendLine();
            sb.AppendLine("<b>定数（CODATA 2022）</b>　ε0 = " + SiFormat.Scientific(PhysicalConstants.VacuumPermittivity, 11) + " F/m、k = 1/(4πε0) = "
                          + SiFormat.Scientific(PhysicalConstants.Coulomb, 5) + " N·m²/C²");
            sb.AppendLine();
            foreach (var s in def.Sections.Take(2)) sb.AppendLine("<b>" + s.Heading + "</b>").AppendLine(s.Body).AppendLine();
            var about = AboutText.Of(def);
            if (about.Length > 0) sb.AppendLine(about).AppendLine();
            sb.Append("<color=#9AA8BA>次は「2 予測」：設定を変えたら力がどうなるかを、実験する前に答える。</color>");
            return sb.ToString();
        }

        private void RefreshPredict()
        {
            UiKit.SetWrapped(predictPrompt, Task == null ? texts.T("predict.unavailable")
                : texts.Prompt(Task) + (Committed ? "\n<color=#7CE38C>予測を決めた。「3 実験」で確かめる。</color>" : ""));
            foreach (var kv in ratioButtons) UiKit.SetSelected(kv.Value, kv.Key == PredictedRatio);
            foreach (var kv in kindButtons) UiKit.SetSelected(kv.Value, PredictedKind == kv.Key);
            UiKit.SetButtonText(numericToggle, NumericOn ? "数値でも予測する：する（押すとしない）" : "数値でも予測する：しない（任意。押すとする）");
            UiKit.SetSelected(numericToggle, NumericOn);
            numericText.transform.parent.gameObject.SetActive(NumericOn && Step == ExperimentStep.Predict);
            numericText.text = (Mantissa / 10.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ×10^" + Exponent + " N";
            commitButton.interactable = Task != null && !Committed;
        }

        private void RefreshExperiment()
        {
            var r = Result;
            var showApply = Committed && !Applied && Task != null;
            applyButton.transform.parent.gameObject.SetActive(showApply && Step == ExperimentStep.Experiment);
            if (showApply) UiKit.SetButtonText(applyButton, "予測した変更を実験台で行う（" + texts.ChangeText(Task) + "）");
            compareButton.transform.parent.gameObject.SetActive(Applied && Step == ExperimentStep.Experiment);
            var atTaskAfter = Applied && Task != null && r.Setting.Equals(Task.After);
            UiKit.SetWrapped(experimentText, atTaskAfter
                ? "変えた後：" + texts.Result(r) + "\n変える前の力 " + CoulombTexts.Force(Task.BeforeResult.Magnitude) + " の " + SiFormat.RoundSig(Task.MeasuredRatio, 4).ToString(System.Globalization.CultureInfo.InvariantCulture) + " 倍。"
                : showApply ? "予測は決まった。上のボタンで予測した変更を行う（自分で値を変えて試してもよい）。"
                : "値を自由に変えて、力の大きさと向きがどう変わるかを見る。予測してから確かめるときは「2 予測」へ。");
        }

        private string CompareBody(PredictionComparison c)
        {
            string Mark(bool ok) => ok ? "<color=#7CE38C>一致</color>" : "<color=#FF6B5E>外れ</color>";
            var lines = texts.Comparison(c);
            var sb = new StringBuilder();
            sb.AppendLine(Mark(c.RatioCorrect) + "　" + lines[0]);
            sb.AppendLine(Mark(c.KindCorrect) + "　" + lines[1]);
            sb.AppendLine((c.NumericCorrect.HasValue ? Mark(c.NumericCorrect.Value) + "　" : "") + lines[2]);
            sb.AppendLine();
            sb.Append("<b>理由</b>　" + lines[3]);
            return sb.ToString();
        }

        public void Dispose()
        {
            if (Stage != null) UnityEngine.Object.Destroy(Stage.gameObject);
            Stage = null;
        }
    }
}
