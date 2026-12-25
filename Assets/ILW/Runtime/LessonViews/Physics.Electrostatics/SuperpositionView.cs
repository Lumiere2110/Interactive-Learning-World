using System.Collections.Generic;
using System.Linq;
using System.Text;
using ILW.Assessment;
using ILW.Experiments;
using ILW.ExperimentUI;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Physics.Electrostatics;
using ILW.Models.Physics;
using ILW.Models.Physics.Display;
using ILW.PhysicsBoard;
using UnityEngine;
using UnityEngine.UI;
using Compass = ILW.Models.Physics.Display.Compass;

namespace ILW.LessonViews.Physics.Electrostatics
{
    /// <summary>
    /// 実験 3「電場の重ね合わせと電気力線」の画面。中央：電荷 A・B・C、電気力線、点 P の各電荷からの電場（電荷の色の細い矢印）と合成電場（緑の太い矢印）。
    /// 予測を決めて実験するまで、電気力線と P の矢印は出さない（答えになるので）。
    /// ボタンの名前：Pred_dir_*・Pred_new・Pred_commit・Preset_*・Edit_{a,b,c,p}・Val_*・Exp_apply・Exp_compare・Cmp_again。
    /// </summary>
    [LessonView(SuperpositionLesson.IdText)]
    public sealed class SuperpositionView : ExperimentFlowView
    {
        private SuperpositionTexts texts;
        private readonly Dictionary<Compass, Button> dirButtons = new Dictionary<Compass, Button>();
        private readonly Dictionary<string, Button> editButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Text> valueTexts = new Dictionary<string, Text>();
        private readonly Dictionary<string, GameObject> valueRows = new Dictionary<string, GameObject>();
        private Text predictPrompt, experimentText, compareText, resultText, stepsText, legendText, idealText;
        private Button commitButton, applyButton, compareButton;
        private int seedCounter = 1;

        public SuperpositionResult Result { get; private set; }
        public BoardStage Stage { get; private set; }
        public SuperpositionPredictionTask Task { get; private set; }
        public Compass? Predicted { get; private set; }
        public bool Committed { get; private set; }
        public bool Applied { get; private set; }
        /// <summary>実験で値を変える対象（"a"・"b"・"c"・"p"）。</summary>
        public string Editing { get; private set; } = "a";
        private bool HidingForPrediction =>
            Result != null && (
                (Step == ExperimentStep.Predict && !Applied)
                || (Committed && !Applied && Task != null && Result.Setting.Equals(Task.Before))
            );
        /// <summary>電気力線と P の矢印を出しているか（予測を決める前や、課題の答えがまだ見えていない段階では出さない）。</summary>
        public bool AnswersShown => !HidingForPrediction;
        public string ResultText => UiKit.Plain(resultText);
        public string LegendText => UiKit.Plain(legendText);
        public string PromptText => UiKit.Plain(predictPrompt);
        public string ExperimentText => UiKit.Plain(experimentText);
        public string CompareText => UiKit.Plain(compareText);

        protected override string TheoryHeading => "理論：重ね合わせと電気力線";
        protected override string TheoryNext => "次は「2 予測」：点 P の合成電場の向きを、実験する前に答える。";

        protected override void OnBuild(LessonDefinition def) => texts = new SuperpositionTexts(def);
        protected override void CreateStage(Transform stage) => Stage = BoardStage.Create(stage, "SuperpositionStage");

        protected override void BuildPredict(Transform left)
        {
            UiKit.Heading(left, "予測：合成電場の向きは？");
            predictPrompt = UiKit.Label(left, "PredictPrompt", "", 18, UiKit.TextColor);
            // 方位の並び（上が奥）：↖ ↑ ↗ / ← 0 → / ↙ ↓ ↘
            var grid = UiKit.Grid(left, "PredDirs", new Vector2(UiKit.Pick(140f, 150f), 34f), 3);
            foreach (var c in new[] { Compass.NorthWest, Compass.North, Compass.NorthEast, Compass.West, Compass.Zero, Compass.East, Compass.SouthWest, Compass.South, Compass.SouthEast })
            {
                var captured = c;
                dirButtons[c] = UiKit.Button(grid.transform, "Pred_dir_" + CompassDirection.Id(c), texts.CompassLabel(c), () => Choose(captured), 16);
            }
            UiKit.Height(grid, 3 * 38);
            var actions = UiKit.Row(left, "PredActions", 38);
            UiKit.Button(actions, "Pred_new", "問題を作り直す", NewTask, 17);
            commitButton = UiKit.Button(actions, "Pred_commit", "予測を決めて実験へ", Commit, 17);
        }

        protected override void BuildExperiment(Transform left)
        {
            UiKit.Heading(left, "実験：電荷を置いて確かめる");
            var presets = UiKit.ChoiceRow(left, "Presets", 32, 3);
            foreach (var (id, label) in new[] { ("dipole", "双極子"), ("same", "同符号"), ("unequal", "大きさ違い"), ("three", "3つ"), ("single", "1つ") })
            {
                var captured = id;
                UiKit.Button(presets, "Preset_" + id, label, () => ApplyPreset(captured), 15);
            }
            var edit = UiKit.ChoiceRow(left, "EditTargets", 32, 4);
            foreach (var (id, label) in new[] { ("a", "電荷 A"), ("b", "電荷 B"), ("c", "電荷 C"), ("p", "点 P") })
            {
                var captured = id;
                editButtons[id] = UiKit.Button(edit, "Edit_" + id, label, () => { Editing = captured; Refresh(); }, 16);
            }
            foreach (var id in new[] { "qa", "xa", "ya", "qb", "xb", "yb", "qc", "xc", "yc", SuperpositionLesson.PX, SuperpositionLesson.PY })
            {
                valueTexts[id] = ValueRow(left, id, v => v.ToString());
                valueRows[id] = valueTexts[id].transform.parent.gameObject;
            }
            applyButton = UiKit.Button(UiKit.Row(left, "ExpApplyRow", 40), "Exp_apply", "", ApplyPrediction, 16);
            experimentText = UiKit.Label(left, "ExperimentText", "", 16, UiKit.TextColor);
            compareButton = UiKit.Button(UiKit.Row(left, "ExpCompareRow", 38), "Exp_compare", "比較へ（予測と計算を並べる）", () => SelectStep(ExperimentStep.Compare), 17);
        }

        protected override void BuildCompare(Transform left)
        {
            UiKit.Heading(left, "比較：予測と計算");
            compareText = UiKit.Label(left, "CompareText", "", 17, UiKit.TextColor);
            compareText.lineSpacing = 1.1f;
            UiKit.Button(UiKit.Row(left, "CmpAgainRow", 38), "Cmp_again", "次の予測へ（いまの配置から）", () => { NewTask(); SelectStep(ExperimentStep.Predict); }, 17);
        }

        protected override void BuildRight(Transform right)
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

        protected override ExerciseHooks ExerciseHooks() => new ExerciseHooks
        {
            MatrixLabels = _ => new string[0],
            MatrixHeading = _ => "",
            ShowNoNumber = false,
            PaintCell = (e, m, cell, a, b) => { },
            Legend = e => "図は出題した配置（電気力線・電場の矢印は答えになるので出さない）。↑ は盤の奥",
            Draw = (e, marks) => Draw(((SuperpositionExerciseData)e.Data).Result, false, null),
        };

        // ---------------- 操作 ----------------

        protected override void EnsureTask()
        {
            if (!Committed && (Task == null || (Result != null && !Task.Before.Equals(Result.Setting)))) CreateTask();
        }

        private void CreateTask()
        {
            if (Result == null) return;
            Predicted = null; Committed = false; Applied = false;
            Task = SuperpositionPrediction.Create(Result.Setting, seedCounter++);
        }

        public void NewTask()
        {
            if (Result == null) return;
            CreateTask();
            Refresh();
        }

        public void Choose(Compass c)
        {
            if (Committed) { Context.ShowMessage("予測は決めたあとは変えられない。「次の予測へ」で新しい問題にする。"); return; }
            Predicted = c;
            Refresh();
        }

        public void Commit()
        {
            if (Task == null) { Context.ShowMessage(texts.T("predict.unavailable")); return; }
            if (!Predicted.HasValue) { Context.ShowMessage("向きを選んでから決める。"); return; }
            Committed = true;
            Editing = "p";
            SelectStep(ExperimentStep.Experiment);
        }

        public void ApplyPrediction()
        {
            if (!Committed || Applied || Task == null) return;
            if (!ChangeAll(SuperpositionLesson.ValuesOf(Task.After))) return;
            if (!Applied)
            {
                MarkApplied();
                Refresh();
            }
        }

        public void ApplyPreset(string id)
        {
            var preset = Presets.All.First(p => p.id == id).setting;
            ChangeAll(SuperpositionLesson.ValuesOf(preset));
        }

        // ---------------- 描画 ----------------

        protected override void OnSnapshot(LessonSnapshot s)
        {
            Result = s.ResultAs<SuperpositionResult>();
            SyncPredictionState();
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
                MarkApplied();
        }

        private void MarkApplied()
        {
            Applied = true;
            Context.Progress.RecordPrediction(Task.IsCorrect(Predicted));
        }

        protected override void RefreshObserve()
        {
            var r = Result;
            foreach (var kv in valueTexts)
            {
                var v = Snapshot.Parameters[kv.Key].AsInteger;
                kv.Value.text = kv.Key[0] == 'q' ? CoulombTexts.NanoCoulomb(v) : v + " cm";
                valueRows[kv.Key].SetActive(Step == ExperimentStep.Experiment && TargetOf(kv.Key) == Editing);
            }
            foreach (var kv in editButtons) UiKit.SetSelected(kv.Value, kv.Key == Editing);
            UiKit.SetWrapped(predictPrompt, Task == null ? texts.T("predict.unavailable")
                : texts.Prompt(Task) + (Committed ? "\n<color=#7CE38C>予測を決めた。「3 実験」で確かめる。</color>" : ""));
            foreach (var kv in dirButtons) UiKit.SetSelected(kv.Value, Predicted == kv.Key);
            commitButton.interactable = Task != null && !Committed;

            var showApply = Committed && !Applied && Task != null;
            applyButton.transform.parent.gameObject.SetActive(showApply && Step == ExperimentStep.Experiment);
            if (showApply) UiKit.SetButtonText(applyButton, "点 P を " + FieldTexts.Point(Task.After.PX, Task.After.PY) + " に置いて確かめる");
            compareButton.transform.parent.gameObject.SetActive(Applied && Step == ExperimentStep.Experiment);
            var atTaskAfter = Applied && Task != null && r.Setting.Equals(Task.After);
            var waitingAtBefore = showApply && r.Setting.Equals(Task.Before);
            UiKit.SetWrapped(experimentText, atTaskAfter ? texts.Result(r)
                : waitingAtBefore ? "予測は決まった。上のボタンで点 P を置く（電気力線と矢印はそのあと出る）。"
                : "配置を選ぶか、電荷・点 P を選んで位置と電気量を変える。電気力線と、P の電場の和を見る。");
            UiKit.SetWrapped(compareText, !Applied || Task == null
                ? "<color=#9AA8BA>まだ比べる結果が無い。「2 予測」で向きを決め、「3 実験」で P を置くと、ここに予測と計算が並ぶ。</color>"
                : CompareBody());

            UiKit.SetWrapped(resultText, AnswersShown ? texts.Result(r) : "<color=#9AA8BA>（予測を決めて実験するまで出さない）</color>");
            UiKit.SetWrapped(stepsText, AnswersShown ? string.Join("\n", Snapshot.Steps.Select(st => "<b>" + st.Title + "</b>\n" + st.Detail)) : "");
            UiKit.SetWrapped(legendText, "表示の約束：盤の 1 cm を 3D で 2 cm に拡大。奥が +y（↑）。赤＝正、青＝負の電荷。紫の印＝点 P。黒い線＝電気力線。"
                + texts.Fill("arrow.legend", "per", (FieldDisplay.FieldScale.LengthPerDecade / CoulombDisplay.BoardToWorld * 100).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " cm（盤の目盛りで）")
                + (r.NetField.Length > 0 && FieldDisplay.FieldScale.Clipped(r.NetField.Length) ? texts.T("arrow.clipped") : ""));
            UiKit.SetWrapped(idealText, string.Join("\n", Context.Session.Explanations.Where(e => e.Key == "ideal" || e.Key == "lines").Select(e => e.Body)));

            // 予測の段階では、課題と同じ電荷配置のときだけ問題の P の位置に印を出す（答えの矢印・線は出さない）
            var target = HidingForPrediction && Task != null && r.Setting.Equals(Task.Before) ? Task.After : null;
            Draw(r, AnswersShown, target);
        }

        /// <summary>値の名前 → 変える対象（qa・xa・ya → "a"、px・py → "p"）。</summary>
        private static string TargetOf(string key) => key[0] == 'p' ? "p" : key.Substring(1);

        private string CompareBody()
        {
            var lines = texts.Comparison(Task, Predicted);
            var sb = new StringBuilder();
            sb.AppendLine(Mark(Task.IsCorrect(Predicted)) + "　" + lines[0]);
            sb.AppendLine(lines[1]);
            sb.AppendLine();
            sb.Append("<b>理由</b>　" + lines[2]);
            return sb.ToString();
        }

        /// <summary>盤の上に描く。answers = false では電気力線と P の矢印を出さない。target は予測の問題の P（印だけ）。</summary>
        private void Draw(SuperpositionResult r, bool answers, SuperpositionSetting target)
        {
            Stage.Clear();
            var s = r.Setting;
            for (var i = 0; i < 3; i++)
            {
                var c = s.Charges[i];
                if (c.Placed) Stage.Charge("Charge_" + SuperpositionSetting.Names[i], c.Position, c.Q, SuperpositionSetting.Names[i] + " " + CoulombTexts.NanoCoulomb(c.Q));
            }
            if (target != null)
            {
                Stage.PointMark("Point", new Vec3(target.PX * PhysicalConstants.Centimeter, target.PY * PhysicalConstants.Centimeter, 0), "P ?", BoardStage.PointColor);
                return;
            }
            Stage.PointMark("Point", r.Point, "P", BoardStage.PointColor);
            if (!answers) return;

            for (var i = 0; i < r.Lines.Count; i++) Stage.Polyline("Line_" + i, r.Lines[i].Points, BoardStage.LineColor);
            var p = BoardStage.ToLocal(r.Point, 0.02f);
            foreach (var c in r.Contributions)
                Stage.Arrow("Field_" + c.Name, p, c.Field, (float)FieldDisplay.FieldScale.Length(c.Field.Length), BoardStyle.ChargeColor(c.Charge.Q), 0.005f);
            if (r.NetDirection != Compass.Zero)
            {
                var len = (float)FieldDisplay.FieldScale.Length(r.NetField.Length);
                Stage.Arrow("Net", p + new Vector3(0f, 0.02f, 0f), r.NetField, len, BoardStage.NetColor, 0.009f);
            }
            // 値は P の手前にまとめる（矢印の先は電荷に重なりやすい）
            Stage.Label("NetLabel", r.NetDirection == Compass.Zero ? "E = 0" : "E " + FieldTexts.Field(r.NetField.Length), p + new Vector3(0f, 0f, -0.07f));
        }

        public override void Dispose()
        {
            if (Stage != null) Object.Destroy(Stage.gameObject);
            Stage = null;
        }
    }
}
