using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Plots;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.ExperimentUI
{
    /// <summary>
    /// 「実験の教材」（<see cref="ILabLesson"/>）の画面。値を変える行・よく使う設定・予測・比較・グラフ・計算の手順はすべてここで作り、
    /// 教材ごとの画面は 3D の図（<see cref="Draw"/>）だけを書く。計算はしない。
    /// ボタンの名前：Cyc_値・Bit_値_番号・Pred_選択肢・Pred_new・Pred_commit・Preset_*・Group_*・Val_*・Opt_値_番号・Exp_apply・Exp_compare・Cmp_again。
    /// </summary>
    public abstract class LabView : ExperimentFlowView
    {
        private readonly Dictionary<string, Text> valueTexts = new Dictionary<string, Text>();
        private readonly Dictionary<string, GameObject> rows = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, List<Button>> optionButtons = new Dictionary<string, List<Button>>();
        private readonly Dictionary<string, Button> groupButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> cycleButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, List<Button>> bitButtons = new Dictionary<string, List<Button>>();
        private readonly List<(GameObject part, string group)> groupParts = new List<(GameObject, string)>();
        private readonly Dictionary<string, Button> choiceButtons = new Dictionary<string, Button>();
        private readonly List<PlotView> plots = new List<PlotView>();
        private GridLayoutGroup choiceGrid;
        private Transform plotColumn;
        private Text plotHeading;
        private Text predictPrompt, experimentText, compareText, resultText, stepsText, legendText, idealText, plotNote;
        private Button commitButton, applyButton, compareButton;
        private int seedCounter = 1;

        protected ILabLesson Lab { get; private set; }
        public LabPrediction Task { get; private set; }
        public string Predicted { get; private set; }
        public bool Committed { get; private set; }
        public bool Applied { get; private set; }
        /// <summary>値を変える対象のまとまり。</summary>
        public string Editing { get; private set; }
        public IReadOnlyList<PlotView> PlotViews => plots;
        /// <summary>予測の答えになる図・グラフを出してよいか（予測を考えている間と、決めてから確かめる前は出さない）。</summary>
        public bool AnswersShown => !((Step == ExperimentStep.Predict && !Applied) || (Committed && !Applied && Task != null && Same(Lab.CurrentValues, Task.Before)));
        public string ResultText => UiKit.Plain(resultText);
        public string PromptText => UiKit.Plain(predictPrompt);
        public string CompareText => UiKit.Plain(compareText);

        /// <summary>3D の図を描き直す。answers が false なら、予測・問題の答えになる物（電場・電位など）を出さない。</summary>
        protected abstract void Draw(object result, bool answers);
        /// <summary>確認問題の図。特別な図（図を読む問題）が無ければ、答えを出さない図。</summary>
        protected virtual void DrawExercise(string kind, object result) => Draw(result, false);
        /// <summary>設定の無い問題（文だけの問題）のとき、図を消す。</summary>
        protected abstract void ClearStage();
        /// <summary>図の見方のボタンなど、教材だけの部品（実験の段階の下）。</summary>
        protected virtual void BuildViewOptions(Transform left) { }

        protected override string TheoryHeading => "理論：" + Context.Definition.Title;
        protected override string TheoryNext => "次は「2 予測」：値を変えると何が起こるかを、実験する前に答える。";

        protected override void OnBuild(LessonDefinition def)
        {
            Lab = Context.Session.Feature<ILabLesson>();
            Editing = Lab.Fields[0].Group;
        }

        private static bool Same(IReadOnlyDictionary<string, int> a, IReadOnlyDictionary<string, int> b) => a.All(kv => b[kv.Key] == kv.Value);

        protected override void BuildPredict(Transform left)
        {
            UiKit.Heading(left, "予測：どう変わる？");
            predictPrompt = UiKit.Label(left, "PredictPrompt", "", 18, UiKit.TextColor);
            choiceGrid = UiKit.Grid(left, "PredChoices", new Vector2(UiKit.Pick(212f, 258f), UiKit.Pick(36f, 42f)), 2);
            var actions = UiKit.Row(left, "PredActions", UiKit.Pick(38f, 42f));
            UiKit.Button(actions, "Pred_new", "別の問題にする", NewTask, 17);
            commitButton = UiKit.Button(actions, "Pred_commit", "予測を決めて実験へ", Commit, 17);
        }

        protected override void BuildExperiment(Transform left)
        {
            UiKit.Heading(left, "実験：値を変えて確かめる");
            for (var i = 0; i < Lab.Presets.Count; i += 3)
            {
                var row = UiKit.ChoiceRow(left, "Presets_" + i / 3, 32, 3);
                foreach (var p in Lab.Presets.Skip(i).Take(3))
                {
                    var values = p.Values;
                    UiKit.Button(row, "Preset_" + p.Id, Lab.Text("preset." + p.Id), () => ChangeAll(values), 15);
                }
            }
            var groups = Lab.Fields.Select(f => f.Group).Distinct().ToList();
            if (groups.Count > 1)
            {
                var row = UiKit.ChoiceRow(left, "Groups", 34, 4);
                foreach (var g in groups)
                {
                    var captured = g;
                    groupButtons[g] = UiKit.Button(row, "Group_" + g, Lab.Text("group." + g), () => SelectGroup(captured), 16);
                }
            }
            for (var i = 0; i < Lab.Fields.Count; i++)
            {
                var f = Lab.Fields[i];
                if (f.Kind == LabFieldKind.Cycle)
                {
                    // 同じまとまりで続く記号は、1 行に並べて式に見せる
                    var same = Lab.Fields.Skip(i).TakeWhile(x => x.Kind == LabFieldKind.Cycle && x.Group == f.Group).ToList();
                    BuildCycles(left, same);
                    i += same.Count - 1;
                    continue;
                }
                if (f.Kind == LabFieldKind.Bits) { BuildBits(left, f); continue; }
                if (f.Kind == LabFieldKind.Number)
                {
                    valueTexts[f.Id] = ValueRow(left, f.Id, f.Format, f.BigStep);
                    rows[f.Id] = valueTexts[f.Id].transform.parent.gameObject;
                    continue;
                }
                var row = UiKit.ChoiceRow(left, "Option_" + f.Id, 34, f.OptionCount > 3 ? 2 : f.OptionCount);
                rows[f.Id] = row.gameObject;
                optionButtons[f.Id] = Enumerable.Range(0, f.OptionCount).Select(k =>
                {
                    var id = f.Id;
                    return UiKit.Button(row, "Opt_" + id + "_" + k, Lab.Text("option." + id + "." + k), () => Context.Change(id, ParameterValue.Integer(k)), 15);
                }).ToList();
            }
            BuildViewOptions(left);
            applyButton = UiKit.Button(UiKit.Row(left, "ExpApplyRow", 44), "Exp_apply", "", ApplyPrediction, 16);
            experimentText = UiKit.Label(left, "ExperimentText", "", 16, UiKit.TextColor);
            compareButton = UiKit.Button(UiKit.Row(left, "ExpCompareRow", 38), "Exp_compare", "比較へ（予測と計算を並べる）", () => SelectStep(ExperimentStep.Compare), 17);
        }

        private void BuildCycles(Transform left, List<LabField> fields)
        {
            var row = UiKit.ChoiceRow(left, "Cycles_" + fields[0].Group, 38, fields.Count, 4f);
            groupParts.Add((row.gameObject, fields[0].Group));
            foreach (var f in fields)
            {
                var field = f;
                var b = UiKit.Button(row, "Cyc_" + f.Id, "", () => Context.Change(field.Id, ParameterValue.Integer((Lab.CurrentValues[field.Id] + 1) % (field.Max + 1))), 20);
                cycleButtons[f.Id] = b;
                rows[f.Id] = b.gameObject;
            }
            groupParts.Add((UiKit.Label(left, "CyclesNote_" + fields[0].Group, "押すと、次の記号に変わる。", 15, UiKit.SubTextColor).gameObject, fields[0].Group));
        }

        private void BuildBits(Transform left, LabField f)
        {
            var wide = f.BitMax > f.BitColumns;
            Transform row;
            if (wide) row = UiKit.Grid(left, "Bits_" + f.Id, new Vector2(UiKit.Pick(105f, 128f), UiKit.Pick(32f, 42f)), f.BitColumns).transform;
            else
            {
                row = UiKit.Row(left, "Bits_" + f.Id, UiKit.Pick(32f, 42f), 4);
                var name = UiKit.Label(row, "Name", Context.Definition.Parameters[f.Id].Label, 17, UiKit.SubTextColor, TextAnchor.MiddleLeft);
                name.gameObject.AddComponent<LayoutElement>().preferredWidth = 60;
            }
            rows[f.Id] = row.gameObject;
            var id = f.Id;
            bitButtons[id] = Enumerable.Range(0, f.BitMax).Select(i =>
                UiKit.Button(row, "Bit_" + id + "_" + i, "", () => Context.Change(id, ParameterValue.Integer(Lab.CurrentValues[id] ^ (1 << i))), 17)).ToList();
        }

        protected override void BuildCompare(Transform left)
        {
            UiKit.Heading(left, "比較：予測と計算");
            compareText = UiKit.Label(left, "CompareText", "", 17, UiKit.TextColor);
            compareText.lineSpacing = 1.1f;
            UiKit.Button(UiKit.Row(left, "CmpAgainRow", 38), "Cmp_again", "次の予測へ（いまの設定から）", () => { NewTask(); SelectStep(ExperimentStep.Predict); }, 17);
        }

        /// <summary>グラフ・手順・ヒントで長くなるので流せる列にする（スマホの欄はもともと流せる）。</summary>
        protected override Transform RightColumn(Transform right, string name) => UiKit.SmallScreen ? right : UiKit.ScrollColumn(right, name, 8f);

        protected override void BuildRight(Transform right)
        {
            UiKit.Heading(right, "結果");
            resultText = UiKit.Label(right, "Result", "", 17, UiKit.TextColor);
            plotHeading = UiKit.Heading(right, "グラフ");
            plotNote = UiKit.Label(right, "PlotNote", "", 16, UiKit.SubTextColor);
            plotColumn = UiKit.PlainColumn(right, "Plots", 8f);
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
            Legend = e => ((e as SingleChoice)?.Data as LabExerciseData)?.Result == null ? "" : Lab.Text("exercise.legend"),
            Draw = (e, marks) =>
            {
                if ((e as SingleChoice)?.Data is LabExerciseData d && d.Result != null) DrawExercise(e.KindId, d.Result);
                else ClearStage();
            },
        };

        // ---------------- 操作 ----------------

        public void SelectGroup(string group)
        {
            Editing = group;
            Refresh();
        }

        protected override void EnsureTask()
        {
            if (!Committed && (Task == null || !Same(Lab.CurrentValues, Task.Before))) CreateTask();
        }

        private void CreateTask()
        {
            Predicted = null; Committed = false; Applied = false;
            Task = Lab.CreatePrediction(Lab.CurrentValues, seedCounter++);
            foreach (var b in choiceButtons.Values) { b.gameObject.SetActive(false); Object.Destroy(b.gameObject); }
            choiceButtons.Clear();
            if (Task == null) return;
            foreach (var c in Task.Choices)
            {
                var id = c.Id;
                choiceButtons[id] = UiKit.Button(choiceGrid.transform, "Pred_" + id, c.Label, () => Choose(id), 17);
            }
            UiKit.Height(choiceGrid, (Task.Choices.Count + 1) / 2 * (choiceGrid.cellSize.y + choiceGrid.spacing.y));
        }

        public void NewTask()
        {
            CreateTask();
            Refresh();
        }

        public void Choose(string id)
        {
            if (Committed) { Context.ShowMessage("予測は決めたあとは変えられない。「次の予測へ」で新しい問題にする。"); return; }
            Predicted = id;
            Refresh();
        }

        public void Commit()
        {
            if (Task == null) { Context.ShowMessage("いまの設定から出せる予測の問題が無い。「3 実験」で設定を変える。"); return; }
            if (Predicted == null) { Context.ShowMessage("1つ選んでから決める。"); return; }
            Committed = true;
            var changed = Lab.Fields.First(f => Task.Before[f.Id] != Task.After[f.Id]);
            Editing = changed.Group;
            SelectStep(ExperimentStep.Experiment);
        }

        public void ApplyPrediction()
        {
            if (!Committed || Applied || Task == null || !ChangeAll(Task.After) || Applied) return;
            MarkApplied();
            Refresh();
        }

        private void MarkApplied()
        {
            Applied = true;
            Context.Progress.RecordPrediction(Task.IsCorrect(Predicted));
        }

        // ---------------- 描画 ----------------

        protected override void OnSnapshot(LessonSnapshot s)
        {
            if (!Committed)
            {
                if (Step == ExperimentStep.Predict) EnsureTask();
            }
            else if (!Applied && Task != null && Same(Lab.CurrentValues, Task.After)) MarkApplied();
        }

        protected override void RefreshObserve()
        {
            var v = Lab.CurrentValues;
            // 使う値が 1 つも無いまとまりは、ボタンも出さない
            bool Used(string group) => Lab.Fields.Any(f => f.Group == group && Lab.Uses(f.Id, v));
            if (!Used(Editing)) Editing = Lab.Fields.First(f => Lab.Uses(f.Id, v)).Group;
            foreach (var kv in groupButtons) kv.Value.gameObject.SetActive(Used(kv.Key));
            foreach (var (part, group) in groupParts) part.SetActive(Step == ExperimentStep.Experiment && group == Editing);
            foreach (var f in Lab.Fields)
            {
                rows[f.Id].SetActive(Step == ExperimentStep.Experiment && f.Group == Editing && Lab.Uses(f.Id, v));
                if (f.Kind == LabFieldKind.Number) valueTexts[f.Id].text = f.Format(v[f.Id]);
                else if (f.Kind == LabFieldKind.Cycle) UiKit.SetButtonText(cycleButtons[f.Id], f.Format(v[f.Id]));
                else if (f.Kind == LabFieldKind.Bits)
                {
                    var count = f.BitCount(v);
                    for (var i = 0; i < f.BitMax; i++)
                    {
                        var b = bitButtons[f.Id][i];
                        b.gameObject.SetActive(i < count);
                        if (i >= count) continue;
                        var on = (v[f.Id] >> i & 1) == 1;
                        UiKit.SetButtonText(b, f.BitText(i, on, v));
                        UiKit.SetSelected(b, on);
                    }
                }
                else for (var i = 0; i < f.OptionCount; i++) UiKit.SetSelected(optionButtons[f.Id][i], v[f.Id] == i);
            }
            foreach (var kv in groupButtons) UiKit.SetSelected(kv.Value, kv.Key == Editing);
            UiKit.SetWrapped(predictPrompt, Task == null ? "いまの設定から出せる予測の問題が無い。「3 実験」で設定を変えてから戻る。"
                : Task.Prompt + (Committed ? "\n<color=#7CE38C>予測を決めた。「3 実験」で確かめる。</color>" : ""));
            choiceGrid.gameObject.SetActive(Task != null && Step == ExperimentStep.Predict);
            foreach (var kv in choiceButtons) UiKit.SetSelected(kv.Value, Predicted == kv.Key);
            commitButton.interactable = Task != null && !Committed;

            var waiting = Committed && !Applied && Task != null;
            applyButton.transform.parent.gameObject.SetActive(waiting && Step == ExperimentStep.Experiment);
            if (waiting) UiKit.SetButtonText(applyButton, "実験する（" + Task.Change + "）");
            compareButton.transform.parent.gameObject.SetActive(Applied && Step == ExperimentStep.Experiment);
            UiKit.SetWrapped(experimentText, Applied && Same(v, Task.After) ? Task.Fact
                : waiting && Same(v, Task.Before) ? "予測は決まった。上のボタンで値を変える（答えの図はそのあと出る）。"
                : "よく使う設定を選ぶか、値を 1 つずつ変えて、図と右の結果を見る。");
            UiKit.SetWrapped(compareText, !Applied || Task == null
                ? "<color=#9AA8BA>まだ比べる結果が無い。「2 予測」で答えを決め、「3 実験」で値を変えると、ここに予測と計算が並ぶ。</color>"
                : Mark(Task.IsCorrect(Predicted)) + "　予測「" + Task.Label(Predicted) + "」 → 計算「" + Task.Label(Task.Correct) + "」\n" + Task.Change + "\n" + Task.Fact + "\n\n<b>理由</b>　" + Task.Why);

            UiKit.SetWrapped(resultText, Lab.ResultText(Snapshot.Result));
            UiKit.SetWrapped(stepsText, string.Join("\n", Snapshot.Steps.Select(st => "<b>" + st.Title + "</b>\n" + st.Detail)));
            UiKit.SetWrapped(legendText, "表示の約束：" + Lab.Text("legend"));
            UiKit.SetWrapped(idealText, Lab.Text("ideal"));
            RefreshPlots();
            Draw(Snapshot.Result, AnswersShown);
        }

        private void RefreshPlots()
        {
            var data = Lab.Plots(Snapshot.Result);
            plotHeading.gameObject.SetActive(data.Count > 0);
            plotColumn.gameObject.SetActive(AnswersShown && data.Count > 0);
            plotNote.gameObject.SetActive(!AnswersShown && data.Count > 0);
            if (data.Count == 0) return;
            if (!AnswersShown) { UiKit.SetWrapped(plotNote, "予測を決めて実験するまで出さない。"); return; }
            while (plots.Count < data.Count) plots.Add(PlotView.Create(plotColumn, "Plot_" + plots.Count));
            for (var i = 0; i < plots.Count; i++)
            {
                plots[i].gameObject.SetActive(i < data.Count);
                if (i < data.Count) plots[i].Show(data[i]);
            }
        }
    }
}
