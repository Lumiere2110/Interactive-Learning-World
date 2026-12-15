using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Eng.Circuit;
using ILW.Models.Eng.Circuits;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LessonViews.Eng.Circuit
{
    /// <summary>
    /// 教材「直流回路」の画面。左：例の回路・値（－／＋）・スイッチ・部品の表。右：見せ方・合成抵抗をまとめる手順・選んで説明。
    /// 中央：机の上の回路（電位＝高さ、電流＝流れる光の粒）。計算も採点もしない。
    /// </summary>
    [LessonView(CircuitLesson.IdText)]
    public sealed class CircuitView : ILessonView, IObservePreference
    {
        /// <summary>机の上の回路は少し上から見下ろす。</summary>
        public float ObservePitch => 35f;

        private LessonViewContext context;
        private CircuitTexts texts;
        private LessonSnapshot snapshot;
        private LessonTabs tabs;
        private ExercisePanel exercises;

        private readonly Dictionary<string, Button> presetButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, RectTransform> valueRows = new Dictionary<string, RectTransform>();
        private readonly Dictionary<string, Text> valueTexts = new Dictionary<string, Text>();
        private Button switchButton;
        private Text partTable;
        private Button heightsButton;
        private Text combineCounter;
        private Text combineText;
        private GridLayoutGroup selectGrid;
        private readonly Dictionary<string, Button> selectButtons = new Dictionary<string, Button>();
        private Text caption;
        private Text info;

        public CircuitResult Result { get; private set; }
        public CircuitDisplay Display { get; private set; }
        public bool Heights { get; private set; } = true;
        /// <summary>選んでいる素子の名前、または節点（"node.A" の形）。null なら選んでいない。</summary>
        public string Selected { get; private set; }
        /// <summary>合成抵抗をまとめる手順のどこを見ているか（null なら全部）。</summary>
        public int? CombineStep { get; private set; }
        public string InfoText => UiKit.Plain(info);
        public string TableText => UiKit.Plain(partTable);
        public string CombineText => UiKit.Plain(combineText);

        public bool ExerciseMode => tabs != null && tabs.ExerciseSelected;
        public ExercisePanel Exercises => exercises;
        public IExercise CurrentExercise => exercises?.Current;
        public GradeResult LastGrade => exercises?.LastGrade;

        public void Build(LessonViewContext ctx)
        {
            context = ctx ?? throw new ArgumentNullException(nameof(ctx));
            texts = new CircuitTexts(ctx.Definition);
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
            Display = CircuitDisplay.Create(ctx.Stage);
            tabs.Select(false);
        }

        // ---------------- 左の列 ----------------

        private static string Label(LessonDefinition def, string id) => def.Parameters.TryGetValue(id, out var t) ? t.Label : id;

        private void BuildLeft(Transform left, LessonDefinition def)
        {
            UiKit.Heading(left, Label(def, CircuitLesson.PresetParameter));
            var presets = UiKit.Grid(left, "Presets", new Vector2(258, 32), 2);
            def.Parameters.TryGetValue(CircuitLesson.PresetParameter, out var pt);
            foreach (var id in CircuitPresets.AllChoices)
            {
                var captured = id;
                var text = pt != null && pt.ChoiceLabels.TryGetValue(id, out var l) ? l : id;
                presetButtons[id] = UiKit.Button(presets.transform, "Preset_" + id, text,
                    () => { Selected = null; CombineStep = null; context.Change(CircuitLesson.PresetParameter, ParameterValue.Choice(captured)); }, 17);
            }
            var le = presets.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 3 * 36;
            le.flexibleHeight = 0f;

            UiKit.Heading(left, "値（－／＋で変える）");
            foreach (var id in CircuitLesson.VoltageParameters.Concat(CircuitLesson.ResistanceParameters))
            {
                var captured = id;
                var row = UiKit.Row(left, "Value_" + id, 34, 4);
                var name = UiKit.Label(row, "Name", Label(def, id), 17, UiKit.SubTextColor, TextAnchor.MiddleLeft);
                name.gameObject.AddComponent<LayoutElement>().preferredWidth = 110;
                UiKit.Button(row, "Val_" + id + "_minus10", "−10", () => Step(captured, -10), 16);
                UiKit.Button(row, "Val_" + id + "_minus", "−", () => Step(captured, -1), 20);
                valueTexts[id] = UiKit.Label(row, "Value", "", 20, UiKit.TextColor, TextAnchor.MiddleCenter);
                UiKit.Button(row, "Val_" + id + "_plus", "+", () => Step(captured, +1), 20);
                UiKit.Button(row, "Val_" + id + "_plus10", "+10", () => Step(captured, +10), 16);
                valueRows[id] = row;
            }
            switchButton = UiKit.Button(UiKit.Row(left, "SwitchRow", 34), "Switch", "", ToggleSwitch, 17);

            UiKit.Heading(left, "部品の表（R・電圧・電流・電力）");
            partTable = UiKit.Label(left, "PartTable", "", 17, UiKit.TextColor);
        }

        private void Step(string id, int delta)
        {
            var v = snapshot.Parameters[id].AsInteger + delta;
            // 範囲外も教材に渡し、拒否の理由をそのまま出す
            context.Change(id, ParameterValue.Integer(v));
        }

        private void ToggleSwitch()
        {
            var closed = snapshot.Parameters[CircuitLesson.SwitchParameter].AsChoice == CircuitLesson.Closed;
            context.Change(CircuitLesson.SwitchParameter, ParameterValue.Choice(closed ? CircuitLesson.Open : CircuitLesson.Closed));
        }

        // ---------------- 右の列 ----------------

        private void BuildRight(Transform right)
        {
            var display = UiKit.Row(right, "DisplayRow", 36);
            heightsButton = UiKit.Button(display, "Heights", "", () => { Heights = !Heights; Refresh(); }, 17);

            UiKit.Heading(right, "合成抵抗をまとめる手順");
            var steps = UiKit.Row(right, "CombineSteps", 34);
            UiKit.Button(steps, "CombPrev", "◀ 前", () => MoveCombine(-1), 17);
            combineCounter = UiKit.Label(steps, "CombText", "", 16, UiKit.TextColor, TextAnchor.MiddleCenter);
            UiKit.Button(steps, "CombNext", "次 ▶", () => MoveCombine(+1), 17);
            UiKit.Button(steps, "CombAll", "全部", () => { CombineStep = null; Refresh(); }, 17);
            combineText = UiKit.Label(right, "Combine", "", 17, UiKit.TextColor);

            UiKit.Heading(right, "押すと説明（素子・節点）");
            selectGrid = UiKit.Grid(right, "Select", new Vector2(58, 32), 8);
            var le = selectGrid.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 2 * 36;
            le.flexibleHeight = 0f;
            caption = UiKit.Label(right, "Caption", "", 15, UiKit.WarningColor);
            info = UiKit.Label(right, "Info", "", 17, UiKit.TextColor);
            info.lineSpacing = 1.1f;
        }

        public void MoveCombine(int delta)
        {
            var count = snapshot.Steps.Count;
            var current = CombineStep ?? count;
            CombineStep = Mathf.Clamp(current + delta, 0, count - 1);
            Refresh();
        }

        /// <summary>素子か節点（"node.A"）を選ぶ。同じものをもう一度選ぶと外す。</summary>
        public void Select(string key)
        {
            Selected = Selected == key ? null : key;
            Refresh();
        }

        private void RebuildSelect()
        {
            for (var i = selectGrid.transform.childCount - 1; i >= 0; i--)
            {
                var c = selectGrid.transform.GetChild(i).gameObject;
                c.SetActive(false);
                UnityEngine.Object.Destroy(c);
            }
            selectButtons.Clear();
            foreach (var t in Result.Preset.Parts)
            {
                var key = t.Name;
                selectButtons[key] = UiKit.Button(selectGrid.transform, "Sel_" + key, key, () => Select(key), 17);
            }
            foreach (var n in Result.Preset.Nodes)
            {
                var key = "node." + n;
                selectButtons[key] = UiKit.Button(selectGrid.transform, "Sel_node_" + n, n, () => Select(key), 17);
            }
        }

        // ---------------- 練習問題 ----------------

        private static CircuitExerciseData DataOf(IExercise e) => (CircuitExerciseData)e.Data;

        private string Values(CircuitResult r) =>
            "値：" + string.Join("、", r.Preset.Parts.Select(t => t.Name + " " + r.Values[t.Parameter] + (t.Kind == ElementKind.Resistor ? " Ω" : " V")));

        private ExerciseHooks ExerciseHooks() => new ExerciseHooks
        {
            MatrixLabels = _ => new string[0],
            MatrixHeading = _ => "",
            ShowNoNumber = false,
            PaintCell = (e, m, cell, a, b) => { },
            Legend = e =>
            {
                var d = DataOf(e);
                var hint = e.KindId == CircuitExercises.Kcl ? "（図の「？」が聞いている電流。ほかの電流は図に出している）"
                    : e.KindId == CircuitExercises.ElementValue ? "（図の「？」が聞いている抵抗）" : "";
                return Values(d.Result) + hint;
            },
            Draw = (e, marks) =>
            {
                var d = DataOf(e);
                Display.Show(d.Result, new CircuitDisplayOptions
                {
                    Heights = false,           // 高さは電圧の答えになるので出さない
                    ShowCurrents = false,      // 光の粒の速さも答えになるので出さない
                    ShowCurrentLabels = e.KindId == CircuitExercises.Kcl,
                    ShowPotentials = false,    // 電位の差が電圧の答えになるので出さない
                    Hidden = d.Asked,
                });
            },
            Graded = g => { if (g.Correct) Display.PlayCorrect(); else Display.PlayWrong(); },
        };

        public void SetExerciseMode(bool on)
        {
            if (on && exercises == null) { context.ShowMessage("この教材には練習問題が無い。"); return; }
            tabs.Select(on);
            if (on) exercises.EnsureStarted();
            Refresh();
        }

        public void StartExercise(string kindId, int seed) => exercises.Start(kindId, seed);
        public void CheckAnswer() => exercises.Check();

        // ---------------- 描画 ----------------

        public void Render(LessonSnapshot s)
        {
            snapshot = s ?? throw new ArgumentNullException(nameof(s));
            var r = s.ResultAs<CircuitResult>();
            var rebuild = Result == null || Result.Preset.Id != r.Preset.Id;
            Result = r;
            if (rebuild) RebuildSelect();
            if (CombineStep.HasValue && CombineStep.Value >= s.Steps.Count) CombineStep = null;
            Refresh();
        }

        private void Refresh()
        {
            if (ExerciseMode) exercises.Refresh();
            else RefreshObserve();
        }

        private void RefreshObserve()
        {
            if (Result == null) return;
            var r = Result;
            var preset = snapshot.Parameters[CircuitLesson.PresetParameter].AsChoice;
            foreach (var kv in presetButtons) UiKit.SetSelected(kv.Value, kv.Key == preset);
            var used = new HashSet<string>(r.Preset.UsedParameters);
            foreach (var kv in valueRows) kv.Value.gameObject.SetActive(used.Contains(kv.Key));
            foreach (var kv in valueTexts)
                kv.Value.text = snapshot.Parameters[kv.Key].AsInteger + (kv.Key.StartsWith("e") ? " V" : " Ω");
            switchButton.transform.parent.gameObject.SetActive(r.Preset.Switched != null);
            if (r.Preset.Switched != null)
                UiKit.SetButtonText(switchButton, "スイッチ（" + r.Preset.Switched + " の枝）：" + (r.SwitchClosed ? "閉じている → 押すと開く" : "開いている → 押すと閉じる"));
            UiKit.SetButtonText(heightsButton, Heights ? "電位を高さで表す：あり（押すと平面）" : "電位を高さで表す：なし（押すと高さあり）");
            UiKit.SetSelected(heightsButton, Heights);
            foreach (var kv in selectButtons) UiKit.SetSelected(kv.Value, kv.Key == Selected);

            UiKit.SetWrapped(partTable, Table(r));
            var steps = snapshot.Steps;
            combineCounter.text = CombineStep.HasValue ? (CombineStep.Value + 1) + " / " + steps.Count : "全 " + steps.Count;
            UiKit.SetWrapped(combineText, CombineStep.HasValue
                ? steps[CombineStep.Value].Title + "：" + steps[CombineStep.Value].Detail
                : string.Join("\n", steps.Select(st => "・" + st.Detail)));

            Display.Show(r, new CircuitDisplayOptions { Heights = Heights, Selected = Selected });
            UiKit.SetWrapped(caption, Heights
                ? "高さ＝電位（G が 0 V）。抵抗は坂、電源は段差。光の粒＝電流（速いほど大きい）"
                : "光の粒＝電流（速いほど大きい、進む向き＝電流の向き）");
            UiKit.SetWrapped(info, Describe(r));
        }

        /// <summary>部品の表：値・電圧・電流・電力（計算結果をそのまま並べる）。</summary>
        private string Table(CircuitResult r)
        {
            var s = r.Solution;
            if (!s.Solved) return texts.Fill("unsolved", "reason", s.Problem);
            var sb = new StringBuilder();
            foreach (var t in r.Preset.Parts)
            {
                if (!r.Contains(t.Name)) { sb.AppendLine(t.Name + "　（スイッチが開いて切れている）"); continue; }
                var e = r.Circuit[t.Name];
                var unit = t.Kind == ElementKind.Resistor ? " Ω" : " V";
                sb.AppendLine(t.Name + "　" + e.Value + unit + "　" + texts.V(s.Voltage(e)) + " V　" + texts.V(s.Current(e).Abs()) + " A　" + texts.V(s.Power(e).Abs()) + " W");
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>説明欄：選んだ素子・節点の説明（教材の解説）、電圧則、電力、ブリッジの釣り合い。</summary>
        private string Describe(CircuitResult r)
        {
            var ex = context.Session.Explanations;
            string Body(string key) => ex.FirstOrDefault(e => e.Key == key)?.Body;
            var sb = new StringBuilder();
            var unsolved = Body("unsolved");
            if (unsolved != null) return unsolved;
            if (Selected != null)
            {
                if (Selected.StartsWith("node."))
                {
                    AppendTerm(sb, "キルヒホッフの電流則");
                    sb.AppendLine(Body(Selected));
                }
                else
                {
                    AppendTerm(sb, "オームの法則");
                    sb.AppendLine(Body("element." + Selected));
                    var part = r.Preset.Parts.First(t => t.Name == Selected);
                    sb.AppendLine(Body("node." + r.Preset.Nodes[part.From]));
                    sb.AppendLine(Body("node." + r.Preset.Nodes[part.To]));
                }
                sb.AppendLine();
            }
            var bridge = Body("bridge");
            if (bridge != null) sb.AppendLine(bridge).AppendLine();
            sb.AppendLine("<b>キルヒホッフの電圧則</b>");
            sb.AppendLine(Body("loops"));
            sb.AppendLine();
            sb.AppendLine(Body("power"));
            if (Selected == null) sb.AppendLine("<color=#9AA8BA>素子や節点のボタンを押すと、オームの法則・電流則の式が出る。</color>");
            return sb.ToString().TrimEnd();
        }

        private void AppendTerm(StringBuilder sb, string term)
        {
            var def = context.Definition;
            var t = def.Terms.FirstOrDefault(x => x.Term == term);
            var f = def.Formulas.FirstOrDefault(x => x.Name == term);
            sb.AppendLine("<b>" + term + "</b>");
            sb.AppendLine(t != null ? t.Definition : "（教材データに用語「" + term + "」が無い）");
            if (f != null) sb.AppendLine("<color=#9CC8FF>" + f.Expression + "</color>");
        }

        public void Dispose()
        {
            if (Display != null) UnityEngine.Object.Destroy(Display.gameObject);
            Display = null;
        }
    }
}
