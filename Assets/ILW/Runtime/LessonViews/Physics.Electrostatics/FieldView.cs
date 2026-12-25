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
using ES = ILW.Models.Physics.Electrostatics.Electrostatics;

namespace ILW.LessonViews.Physics.Electrostatics
{
    /// <summary>
    /// 実験 2「電場と試験電荷」の画面。中央：盤の中心の Q、点 P の試験電荷 q、P の電場 E（水色）と q が受ける力 F（黄）、盤全体の電場の目安（薄い矢印）。
    /// ボタンの名前：Pred_ratio_*・Pred_same_yes/no・Pred_new・Pred_commit・Val_{source,test,x,y}_*・Exp_apply・Exp_compare・Cmp_again。
    /// </summary>
    [LessonView(FieldLesson.IdText)]
    public sealed class FieldView : ExperimentFlowView
    {
        private FieldTexts texts;
        private readonly Dictionary<string, Button> ratioButtons = new Dictionary<string, Button>();
        private readonly Dictionary<bool, Button> sameButtons = new Dictionary<bool, Button>();
        private readonly Dictionary<string, Text> valueTexts = new Dictionary<string, Text>();
        private Text predictPrompt, experimentText, compareText, resultText, stepsText, legendText, idealText;
        private Button commitButton, applyButton, compareButton;
        private int seedCounter = 1;

        public FieldResult Result { get; private set; }
        public BoardStage Stage { get; private set; }
        public FieldPredictionTask Task { get; private set; }
        public string PredictedRatio { get; private set; }
        public bool? PredictedSame { get; private set; }
        public bool Committed { get; private set; }
        public bool Applied { get; private set; }
        public FieldComparison Comparison { get; private set; }
        public string ResultText => UiKit.Plain(resultText);
        public string StepsText => UiKit.Plain(stepsText);
        public string LegendText => UiKit.Plain(legendText);
        public string PromptText => UiKit.Plain(predictPrompt);
        public string ExperimentText => UiKit.Plain(experimentText);
        public string CompareText => UiKit.Plain(compareText);

        protected override string TheoryHeading => "理論：電場 E = F / q";
        protected override string TheoryNext => "次は「2 予測」：設定を変えたら点 P の電場がどうなるかを、実験する前に答える。";

        protected override void OnBuild(LessonDefinition def) => texts = new FieldTexts(def);
        protected override void CreateStage(Transform stage) => Stage = BoardStage.Create(stage, "FieldStage");

        protected override void BuildPredict(Transform left)
        {
            UiKit.Heading(left, "予測：E は何倍？");
            predictPrompt = UiKit.Label(left, "PredictPrompt", "", 18, UiKit.TextColor);
            var ratios = UiKit.Grid(left, "PredRatios", new Vector2(UiKit.Pick(84f, 98f), 34f), 5);
            foreach (var c in CoulombPrediction.RatioChoices)
            {
                var captured = c;
                ratioButtons[c] = UiKit.Button(ratios.transform, "Pred_ratio_" + c.Replace("/", "_"), c + " 倍", () => ChooseRatio(captured), 17);
            }
            UiKit.Height(ratios, 2 * 38);
            var same = UiKit.Row(left, "PredSame", 36);
            sameButtons[true] = UiKit.Button(same, "Pred_same_yes", "E の向きは変わらない", () => ChooseSame(true), 16);
            sameButtons[false] = UiKit.Button(same, "Pred_same_no", "E は逆向きになる", () => ChooseSame(false), 16);
            var actions = UiKit.Row(left, "PredActions", 38);
            UiKit.Button(actions, "Pred_new", "問題を作り直す", NewTask, 17);
            commitButton = UiKit.Button(actions, "Pred_commit", "予測を決めて実験へ", Commit, 17);
        }

        protected override void BuildExperiment(Transform left)
        {
            UiKit.Heading(left, "実験：Q・q・P を変えて確かめる");
            valueTexts[FieldLesson.Source] = ValueRow(left, FieldLesson.Source, CoulombTexts.NanoCoulomb);
            valueTexts[FieldLesson.Test] = ValueRow(left, FieldLesson.Test, CoulombTexts.NanoCoulomb);
            valueTexts[FieldLesson.X] = ValueRow(left, FieldLesson.X, v => v + " cm");
            valueTexts[FieldLesson.Y] = ValueRow(left, FieldLesson.Y, v => v + " cm");
            applyButton = UiKit.Button(UiKit.Row(left, "ExpApplyRow", 40), "Exp_apply", "", ApplyPrediction, 16);
            experimentText = UiKit.Label(left, "ExperimentText", "", 17, UiKit.TextColor);
            compareButton = UiKit.Button(UiKit.Row(left, "ExpCompareRow", 38), "Exp_compare", "比較へ（予測と計算を並べる）", () => SelectStep(ExperimentStep.Compare), 17);
        }

        protected override void BuildCompare(Transform left)
        {
            UiKit.Heading(left, "比較：予測と計算");
            compareText = UiKit.Label(left, "CompareText", "", 17, UiKit.TextColor);
            compareText.lineSpacing = 1.1f;
            UiKit.Button(UiKit.Row(left, "CmpAgainRow", 38), "Cmp_again", "次の予測へ（いまの設定から）", () => { NewTask(); SelectStep(ExperimentStep.Predict); }, 17);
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
            Legend = e => "図は出題した配置（電場・力の矢印と値は答えになるので出さない）",
            Draw = (e, marks) => Draw(((FieldExerciseData)e.Data).Result, false),
        };

        // ---------------- 操作 ----------------

        protected override void EnsureTask()
        {
            if (!Committed && (Task == null || (Result != null && !Task.Before.Equals(Result.Setting)))) CreateTask();
        }

        private void CreateTask()
        {
            if (Result == null) return;
            PredictedRatio = null; PredictedSame = null; Committed = false; Applied = false; Comparison = null;
            Task = FieldPrediction.Create(Result.Setting, seedCounter++);
        }

        public void NewTask()
        {
            if (Result == null) return;
            CreateTask();
            Refresh();
        }

        public void ChooseRatio(string ratio)
        {
            if (Committed) { Context.ShowMessage("予測は決めたあとは変えられない。「次の予測へ」で新しい問題にする。"); return; }
            PredictedRatio = ratio;
            Refresh();
        }

        public void ChooseSame(bool same)
        {
            if (Committed) { Context.ShowMessage("予測は決めたあとは変えられない。"); return; }
            PredictedSame = same;
            Refresh();
        }

        public void Commit()
        {
            if (Task == null) { Context.ShowMessage(texts.T("predict.unavailable")); return; }
            if (PredictedRatio == null || !PredictedSame.HasValue) { Context.ShowMessage("倍率と向きの両方を選んでから決める。"); return; }
            Committed = true;
            SelectStep(ExperimentStep.Experiment);
        }

        public void ApplyPrediction()
        {
            if (!Committed || Applied || Task == null) return;
            if (!ChangeAll(FieldLesson.ValuesOf(Task.After))) return;
            if (!Applied)
            {
                Applied = true;
                Comparison = Task.Compare(PredictedRatio, PredictedSame); Context.Progress.RecordPrediction(Comparison.RatioCorrect && Comparison.DirectionCorrect);
                Refresh();
            }
        }

        // ---------------- 描画 ----------------

        protected override void OnSnapshot(LessonSnapshot s)
        {
            Result = s.ResultAs<FieldResult>();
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
            {
                Applied = true;
                Comparison = Task.Compare(PredictedRatio, PredictedSame); Context.Progress.RecordPrediction(Comparison.RatioCorrect && Comparison.DirectionCorrect);
            }
        }

        protected override void RefreshObserve()
        {
            var r = Result;
            foreach (var kv in valueTexts)
            {
                var v = Snapshot.Parameters[kv.Key].AsInteger;
                kv.Value.text = kv.Key == FieldLesson.Source || kv.Key == FieldLesson.Test ? CoulombTexts.NanoCoulomb(v) : v + " cm";
            }
            UiKit.SetWrapped(predictPrompt, Task == null ? texts.T("predict.unavailable")
                : texts.Prompt(Task) + (Committed ? "\n<color=#7CE38C>予測を決めた。「3 実験」で確かめる。</color>" : ""));
            foreach (var kv in ratioButtons) UiKit.SetSelected(kv.Value, kv.Key == PredictedRatio);
            foreach (var kv in sameButtons) UiKit.SetSelected(kv.Value, PredictedSame == kv.Key);
            commitButton.interactable = Task != null && !Committed;

            var showApply = Committed && !Applied && Task != null;
            applyButton.transform.parent.gameObject.SetActive(showApply && Step == ExperimentStep.Experiment);
            if (showApply) UiKit.SetButtonText(applyButton, "予測した変更を実験台で行う（" + texts.ChangeText(Task) + "）");
            compareButton.transform.parent.gameObject.SetActive(Applied && Step == ExperimentStep.Experiment);
            var atTaskAfter = Applied && Task != null && r.Setting.Equals(Task.After);
            UiKit.SetWrapped(experimentText, atTaskAfter
                ? "変えた後：" + texts.ResultField(r) + "\n変える前の E " + FieldTexts.Field(Task.BeforeResult.Field.Length) + " の "
                  + SiFormat.RoundSig(Task.MeasuredRatio, 4).ToString(System.Globalization.CultureInfo.InvariantCulture) + " 倍。"
                : showApply ? "予測は決まった。上のボタンで予測した変更を行う（自分で値を変えて試してもよい）。"
                : "Q・q・P を変えて、E と F がどう変わるかを見る。q を変えても E が変わらないことを確かめる。");
            UiKit.SetWrapped(compareText, Comparison == null
                ? "<color=#9AA8BA>まだ比べる結果が無い。「2 予測」で予測を決め、「3 実験」で予測した変更を行うと、ここに予測と計算が並ぶ。</color>"
                : CompareBody(Comparison));

            UiKit.SetWrapped(resultText, texts.ResultField(r) + texts.ResultForce(r));
            UiKit.SetWrapped(stepsText, string.Join("\n", Snapshot.Steps.Select(st => "<b>" + st.Title + "</b>\n" + st.Detail)));
            var clipped = (r.Field.Length > 0 && FieldDisplay.FieldScale.Clipped(r.Field.Length)) || (r.Force.Length > 0 && CoulombDisplay.ForceScale.Clipped(r.Force.Length));
            UiKit.SetWrapped(legendText, "表示の約束：盤の 1 cm を 3D で 2 cm に拡大。奥が +y。赤＝正、青＝負の電荷。紫の印＝点 P。薄い矢印＝盤全体の電場の向きの目安。"
                + texts.Fill("arrow.legend", "per", (FieldDisplay.FieldScale.LengthPerDecade / CoulombDisplay.BoardToWorld * 100).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " cm（盤の目盛りで）")
                + (clipped ? texts.T("arrow.clipped") : ""));
            UiKit.SetWrapped(idealText, string.Join("\n", Context.Session.Explanations.Where(e => e.Key == "ideal").Select(e => e.Body)));
            Draw(r, true);
        }

        private string CompareBody(FieldComparison c)
        {
            var lines = texts.Comparison(c);
            var sb = new StringBuilder();
            sb.AppendLine(Mark(c.RatioCorrect) + "　" + lines[0]);
            sb.AppendLine(Mark(c.DirectionCorrect) + "　" + lines[1]);
            sb.AppendLine(lines[2]);
            sb.AppendLine();
            sb.Append("<b>理由</b>　" + lines[3]);
            return sb.ToString();
        }

        /// <summary>盤の上に描く。answers = false（確認問題）では E・F の矢印と値、目安の矢印を出さない。</summary>
        private void Draw(FieldResult r, bool answers)
        {
            Stage.Clear();
            var s = r.Setting;
            Stage.Charge("Source", Vec3.Zero, s.Source, "Q " + CoulombTexts.NanoCoulomb(s.Source));
            Stage.PointMark("Point", r.Point, "P", BoardStage.PointColor);
            if (s.Test != 0)
            {
                var t = Stage.Charge("Test", r.Point, s.Test, null);
                t.localScale = Vector3.one * 0.6f; // 試験電荷は小さく描く
            }
            if (!answers) return;

            // 盤全体の電場の目安（10 cm ごと。Q と P の点は除く）
            if (s.Source != 0)
                for (var x = FieldSetting.MinX; x <= FieldSetting.MaxX; x += FieldDisplay.GridStep)
                    for (var y = FieldSetting.MinY; y <= FieldSetting.MaxY; y += FieldDisplay.GridStep)
                    {
                        if ((x == 0 && y == 0) || (x == s.X && y == s.Y)) continue;
                        var at = new Vec3(x * PhysicalConstants.Centimeter, y * PhysicalConstants.Centimeter, 0);
                        if (!ES.TryFieldOf(r.SourceCharge, at, out var e)) continue;
                        var len = (float)FieldDisplay.GridScale.Length(e.Length);
                        var center = BoardStage.ToLocal(at, 0.006f);
                        var d = BoardStage.Dir(e);
                        Stage.Arrow("Grid_" + x + "_" + y, center - d * (len / 2f), e, len, BoardStage.GridColor, 0.004f);
                    }

            var p = BoardStage.ToLocal(r.Point, 0.02f);
            if (r.Field.Length > 0)
            {
                var len = (float)FieldDisplay.FieldScale.Length(r.Field.Length);
                Stage.Arrow("Field", p, r.Field, len, BoardStage.FieldColor, 0.008f);
                Stage.Label("FieldLabel", "E " + FieldTexts.Field(r.Field.Length), p + new Vector3(0f, 0f, -0.07f)); // 値は P の手前にまとめる
            }
            if (r.Force.Length > 0)
            {
                var len = (float)CoulombDisplay.ForceScale.Length(r.Force.Length);
                var start = p + new Vector3(0f, 0.025f, 0f); // E の矢印の少し上（重なっても両方見える）
                Stage.Arrow("Force", start, r.Force, len, BoardStyle.Force, 0.006f);
                Stage.Label("ForceLabel", "F " + CoulombTexts.Force(r.Force.Length), p + new Vector3(0f, 0f, -0.14f));
            }
        }

        public override void Dispose()
        {
            if (Stage != null) Object.Destroy(Stage.gameObject);
            Stage = null;
        }
    }
}
