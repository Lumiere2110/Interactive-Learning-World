using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using ILW.Visualization.Graph;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LessonViews.Math.Sets
{
    /// <summary>
    /// 教材「集合と二項関係」の画面。
    /// 左：要素数・関係の例・関係行列（押して対を出し入れ）。右：見方の切り替え・性質の判定（押すと反例を強調）・説明。
    /// 中央：3D の矢印の図／閉包／同値類／ハッセ図。
    /// 計算はしない。操作はパラメータの変更として教材に渡し、返ってきたスナップショットを描くだけ。
    /// </summary>
    [LessonView(BinaryRelationLesson.IdText)]
    public sealed class BinaryRelationView : ILessonView
    {
        private static readonly Color CellOn = new Color(0.25f, 0.48f, 0.85f);
        private static readonly Color CellOff = new Color(0.14f, 0.18f, 0.24f);
        private static readonly Color CellViolation = new Color(0.85f, 0.22f, 0.20f);
        private static readonly Color CellMissing = new Color(0.45f, 0.12f, 0.12f);
        private static readonly Color CellAdded = new Color(0.22f, 0.65f, 0.35f);
        private static readonly Color CellNew = new Color(0.85f, 0.68f, 0.15f);

        private LessonViewContext context;
        private Text sizeText;
        private readonly Dictionary<string, Button> presetButtons = new Dictionary<string, Button>();
        private GridLayoutGroup matrixGrid;
        private Button[,] cells;
        private readonly Dictionary<RelationViewMode, Button> modeButtons = new Dictionary<RelationViewMode, Button>();
        private RectTransform closureRow;
        private RectTransform stepRow;
        private readonly Dictionary<ClosureKind, Button> closureButtons = new Dictionary<ClosureKind, Button>();
        private Text stepText;
        private readonly Dictionary<RelationProperty, Button> propertyButtons = new Dictionary<RelationProperty, Button>();
        private Text info;
        private Text caption;
        private LessonSnapshot snapshot;

        public RelationViewState State { get; } = new RelationViewState();
        public BinaryRelationResult Result { get; private set; }
        public GraphView Graph { get; private set; }
        public RelationGraph CurrentGraph { get; private set; }
        public string InfoText => info.text;
        public string CaptionText => caption.text;
        /// <summary>関係行列のマス（テスト用）。</summary>
        public Button Cell(int row, int column) => cells[row, column];
        public int MatrixSize => cells?.GetLength(0) ?? 0;

        public void Build(LessonViewContext ctx)
        {
            context = ctx ?? throw new ArgumentNullException(nameof(ctx));
            var def = ctx.Definition;
            BuildLeft(ctx.Left, def);
            BuildRight(ctx.Right);
            Graph = GraphView.Create(ctx.Stage);
        }

        // ---------------- 左の列 ----------------

        private void BuildLeft(Transform left, LessonDefinition def)
        {
            UiKit.Heading(left, ParamLabel(def, BinaryRelationLesson.SizeParameter));
            var sizeRow = UiKit.Row(left, "SizeRow", 44);
            UiKit.Button(sizeRow, "SizeMinus", "−", () => ChangeSize(-1), 28).gameObject.AddComponent<LayoutElement>().preferredWidth = 60;
            sizeText = UiKit.Label(sizeRow, "SizeText", "", 22, UiKit.TextColor, TextAnchor.MiddleCenter);
            sizeText.gameObject.AddComponent<LayoutElement>().preferredWidth = 380;
            UiKit.Button(sizeRow, "SizePlus", "+", () => ChangeSize(+1), 28).gameObject.AddComponent<LayoutElement>().preferredWidth = 60;

            UiKit.Heading(left, ParamLabel(def, BinaryRelationLesson.PresetParameter));
            var presets = UiKit.Grid(left, "Presets", new Vector2(258, 34), 2);
            def.Parameters.TryGetValue(BinaryRelationLesson.PresetParameter, out var presetText);
            foreach (var id in RelationPresets.AllChoices)
            {
                var label = presetText != null && presetText.ChoiceLabels.TryGetValue(id, out var l) ? l : id;
                var captured = id;
                presetButtons[id] = UiKit.Button(presets.transform, "Preset_" + id, label,
                    () => context.Change(BinaryRelationLesson.PresetParameter, ParameterValue.Choice(captured)), 18);
            }
            Fit(presets, RelationPresets.AllChoices.Count / 2 + RelationPresets.AllChoices.Count % 2, 34);

            UiKit.Heading(left, ParamLabel(def, BinaryRelationLesson.RelationParameter) + "（a 行 b 列のマス ＝ 対 (a, b)）");
            matrixGrid = UiKit.Grid(left, "Matrix", new Vector2(44, 44), 1);
        }

        private static void Fit(GridLayoutGroup grid, int rows, float cell)
        {
            var le = grid.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = rows * (cell + grid.spacing.y);
            le.flexibleHeight = 0f;
        }

        private void RebuildMatrix(int n, Universe set)
        {
            for (var i = matrixGrid.transform.childCount - 1; i >= 0; i--)
            {
                var c = matrixGrid.transform.GetChild(i).gameObject;
                c.SetActive(false);
                UnityEngine.Object.Destroy(c);
            }
            matrixGrid.constraintCount = n + 1;
            var le = matrixGrid.GetComponent<LayoutElement>() ?? matrixGrid.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = (n + 1) * (matrixGrid.cellSize.y + matrixGrid.spacing.y);
            le.flexibleHeight = 0f;
            cells = new Button[n, n];

            UiKit.Label(matrixGrid.transform, "Corner", "R", 20, UiKit.SubTextColor, TextAnchor.MiddleCenter);
            for (var b = 0; b < n; b++)
                UiKit.Label(matrixGrid.transform, "Col_" + b, set.LabelOf(b), 20, UiKit.SubTextColor, TextAnchor.MiddleCenter);
            for (var a = 0; a < n; a++)
            {
                UiKit.Label(matrixGrid.transform, "Row_" + a, set.LabelOf(a), 20, UiKit.SubTextColor, TextAnchor.MiddleCenter);
                for (var b = 0; b < n; b++)
                {
                    int ca = a, cb = b;
                    cells[a, b] = UiKit.Button(matrixGrid.transform, "Cell_" + a + "_" + b, "", () => ToggleCell(ca, cb), 20);
                }
            }
        }

        private void ChangeSize(int delta)
        {
            var n = snapshot.Parameters[BinaryRelationLesson.SizeParameter].AsInteger + delta;
            // 範囲外も教材に渡し、拒否の理由をそのまま画面に出す（画面側で黙って止めない）
            context.Change(BinaryRelationLesson.SizeParameter, ParameterValue.Integer(n));
        }

        private void ToggleCell(int a, int b)
        {
            var m = snapshot.Parameters[BinaryRelationLesson.RelationParameter].ToMatrix();
            m[a, b] = !m[a, b];
            context.Change(BinaryRelationLesson.RelationParameter, ParameterValue.Matrix(m));
        }

        // ---------------- 右の列 ----------------

        private void BuildRight(Transform right)
        {
            UiKit.Heading(right, "3D 表示");
            var modes = UiKit.Row(right, "Modes", 42);
            AddMode(modes, RelationViewMode.Relation, "矢印の図");
            AddMode(modes, RelationViewMode.Closure, "閉包");
            AddMode(modes, RelationViewMode.Equivalence, "同値類");
            AddMode(modes, RelationViewMode.Hasse, "ハッセ図");

            closureRow = UiKit.Row(right, "ClosureKinds", 38);
            AddClosure(ClosureKind.Reflexive, "反射閉包");
            AddClosure(ClosureKind.Symmetric, "対称閉包");
            AddClosure(ClosureKind.Transitive, "推移閉包");
            AddClosure(ClosureKind.Equivalence, "同値閉包");

            stepRow = UiKit.Row(right, "Steps", 38);
            UiKit.Button(stepRow, "StepPrev", "◀ 前", () => MoveStep(-1), 18);
            stepText = UiKit.Label(stepRow, "StepText", "", 18, UiKit.TextColor, TextAnchor.MiddleCenter);
            UiKit.Button(stepRow, "StepNext", "次 ▶", () => MoveStep(+1), 18);
            UiKit.Button(stepRow, "StepAll", "最後まで", () => { State.Step = null; Refresh(); }, 18);

            UiKit.Heading(right, "性質（押すと反例を図に出す）");
            var props = UiKit.Grid(right, "Properties", new Vector2(236, 36), 2);
            foreach (RelationProperty p in Enum.GetValues(typeof(RelationProperty)))
            {
                var captured = p;
                propertyButtons[p] = UiKit.Button(props.transform, "Prop_" + p, Names.Of(p), () => FocusProperty(captured), 20);
            }
            Fit(props, 3, 36);

            caption = UiKit.Label(right, "Caption", "", 18, UiKit.WarningColor);
            info = UiKit.Label(right, "Info", "", 20, UiKit.TextColor);
            info.lineSpacing = 1.1f;
        }

        private void AddMode(Transform row, RelationViewMode mode, string label)
        {
            modeButtons[mode] = UiKit.Button(row, "Mode_" + mode, label, () => SetMode(mode), 20);
        }

        private void AddClosure(ClosureKind kind, string label)
        {
            closureButtons[kind] = UiKit.Button(closureRow, "Closure_" + kind, label, () =>
            {
                State.Closure = kind;
                State.Step = null;
                Refresh();
            }, 18);
        }

        public void SetMode(RelationViewMode mode)
        {
            State.Mode = mode;
            if (mode != RelationViewMode.Relation) State.Focus = null;
            Refresh();
        }

        public void FocusProperty(RelationProperty p)
        {
            State.Mode = RelationViewMode.Relation;
            State.Focus = State.Focus == p ? (RelationProperty?)null : p;
            Refresh();
        }

        private void MoveStep(int delta)
        {
            var count = Result.TransitiveSteps.Count;
            if (count == 0) return;
            var current = State.Step ?? count; // 「最後まで」の次は無い／前は最後のステップ
            State.Step = Mathf.Clamp(current + delta, 0, count - 1);
            Refresh();
        }

        // ---------------- 描画 ----------------

        public void Render(LessonSnapshot s)
        {
            snapshot = s ?? throw new ArgumentNullException(nameof(s));
            var r = s.ResultAs<BinaryRelationResult>();
            var sizeChanged = Result == null || Result.Set.Size != r.Set.Size;
            Result = r;
            if (sizeChanged)
            {
                RebuildMatrix(r.Set.Size, r.Set);
                if (State.Step.HasValue && State.Step >= r.TransitiveSteps.Count) State.Step = null;
            }
            Refresh();
        }

        private void Refresh()
        {
            if (Result == null) return;
            var r = Result;
            sizeText.text = "n = " + r.Set.Size + "　　A = " + r.Set;
            var preset = snapshot.Parameters[BinaryRelationLesson.PresetParameter].AsChoice;
            foreach (var kv in presetButtons) UiKit.SetSelected(kv.Value, kv.Key == preset);
            foreach (var kv in modeButtons) UiKit.SetSelected(kv.Value, kv.Key == State.Mode);
            closureRow.gameObject.SetActive(State.Mode == RelationViewMode.Closure);
            stepRow.gameObject.SetActive(State.Mode == RelationViewMode.Closure && State.Closure == ClosureKind.Transitive);
            foreach (var kv in closureButtons) UiKit.SetSelected(kv.Value, kv.Key == State.Closure);
            foreach (var check in r.Properties)
            {
                var b = propertyButtons[check.Property];
                UiKit.SetButtonText(b, (check.Holds ? "<color=#7CE38B>○</color> " : "<color=#FF6B5E>×</color> ") + Names.Of(check.Property));
                UiKit.SetSelected(b, State.Mode == RelationViewMode.Relation && State.Focus == check.Property);
            }
            var steps = r.TransitiveSteps.Count;
            stepText.text = State.Step.HasValue ? "ステップ " + (State.Step.Value + 1) + " / " + steps : "全 " + steps + " ステップ後";

            CurrentGraph = RelationGraphMapper.Map(r, State);
            Graph.Show(CurrentGraph.Model);
            caption.text = CurrentGraph.Caption ?? "";
            PaintMatrix(CurrentGraph.Model);
            info.text = Describe(r);
        }

        /// <summary>関係行列のマスを、図と同じ意味の色で塗る（図のモデルから塗るので図と食い違わない）。</summary>
        private void PaintMatrix(GraphModel model)
        {
            var n = MatrixSize;
            var styles = new Dictionary<(int, int), EdgeStyle>();
            if (State.Mode == RelationViewMode.Relation || State.Mode == RelationViewMode.Closure)
                foreach (var e in model.Edges) styles[(e.From, e.To)] = e.Style;
            for (var a = 0; a < n; a++)
                for (var b = 0; b < n; b++)
                {
                    var inR = Result.Relation.Contains(a, b);
                    Color color;
                    string text;
                    if (styles.TryGetValue((a, b), out var st) && st != EdgeStyle.Normal)
                    {
                        switch (st)
                        {
                            case EdgeStyle.Violation: color = CellViolation; text = "1"; break;
                            case EdgeStyle.Missing: color = CellMissing; text = "0"; break;
                            case EdgeStyle.NewlyAdded: color = CellNew; text = "+"; break;
                            default: color = CellAdded; text = "+"; break;
                        }
                    }
                    else
                    {
                        color = inR ? CellOn : CellOff;
                        text = inR ? "1" : "0";
                    }
                    UiKit.SetButtonColor(cells[a, b], color);
                    UiKit.SetButtonText(cells[a, b], text);
                }
        }

        private string Describe(BinaryRelationResult r)
        {
            var u = r.Set;
            var sb = new StringBuilder();
            switch (State.Mode)
            {
                case RelationViewMode.Relation:
                    if (State.Focus.HasValue)
                    {
                        var check = r.Properties.Single(p => p.Property == State.Focus.Value);
                        AppendTerm(sb, Names.Of(check.Property));
                        sb.AppendLine(Counterexample(check, u));
                    }
                    else
                    {
                        sb.AppendLine("R = " + PairSet(r.Relation.Pairs, u));
                        sb.AppendLine("対の数 |R| = " + r.Relation.Count + "（A×A の " + u.Size * u.Size + " 個のうち）");
                    }
                    break;
                case RelationViewMode.Closure:
                    var closure = RelationGraphMapper.ClosureOf(r, State.Closure);
                    var added = closure.Pairs.Where(p => !r.Relation.Contains(p)).ToList();
                    if (State.Closure == ClosureKind.Transitive && State.Step.HasValue && snapshot.Steps.Count > State.Step.Value)
                    {
                        var step = snapshot.Steps[State.Step.Value];
                        sb.AppendLine(step.Title);
                        sb.AppendLine(step.Detail);
                    }
                    else
                    {
                        AppendTerm(sb, "閉包");
                        sb.AppendLine("加わる対：" + (added.Count == 0 ? "無い（もとから性質を満たしている）" : PairSet(added, u)));
                    }
                    break;
                case RelationViewMode.Equivalence:
                    AppendTerm(sb, "同値類");
                    if (r.Equivalence.IsEquivalence)
                        foreach (var c in r.Equivalence.Classes)
                            sb.AppendLine("[" + u.LabelOf(c.Elements[0]) + "] = {" + string.Join(", ", c.Elements.Select(u.LabelOf)) + "}");
                    else
                        foreach (var f in r.Equivalence.FailedProperties) sb.AppendLine(Names.Of(f.Property) + "：" + Counterexample(f, u));
                    break;
                case RelationViewMode.Hasse:
                    AppendTerm(sb, "ハッセ図");
                    var po = r.PartialOrder;
                    if (po.IsPartialOrder)
                    {
                        sb.AppendLine("極小元：" + Set(po.Minimal.Elements, u) + "　極大元：" + Set(po.Maximal.Elements, u));
                        sb.AppendLine("最小元：" + (po.Least.HasValue ? u.LabelOf(po.Least.Value) : "無い") +
                                      "　最大元：" + (po.Greatest.HasValue ? u.LabelOf(po.Greatest.Value) : "無い"));
                    }
                    else
                    {
                        foreach (var f in po.FailedProperties) sb.AppendLine(Names.Of(f.Property) + "：" + Counterexample(f, u));
                    }
                    break;
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>教材データの用語の定義と数式を書く（無ければそう書く：黙って省かない）。</summary>
        private void AppendTerm(StringBuilder sb, string term)
        {
            var def = context.Definition;
            var t = def.Terms.FirstOrDefault(x => x.Term == term);
            var f = def.Formulas.FirstOrDefault(x => x.Name == term);
            sb.AppendLine("<b>" + term + "</b>");
            sb.AppendLine(t != null ? t.Definition : "（教材データに用語「" + term + "」が無い）");
            if (f != null) sb.AppendLine("<color=#9CC8FF>" + f.Expression + "</color>");
            sb.AppendLine();
        }

        public static string Counterexample(PropertyCheck check, Universe u)
        {
            if (check.Holds) return "成り立つ。";
            var ce = check.Counterexample;
            var present = string.Join("、", ce.Present.Select(p => p.ToString(u)));
            var missing = string.Join("、", ce.Missing.Select(p => p.ToString(u)));
            if (ce.Missing.Count == 0) return "成り立たない。反例：" + present + " が R に入っている。";
            if (ce.Present.Count == 0) return "成り立たない。反例：" + missing + " が R に無い。";
            return "成り立たない。反例：" + present + " はあるのに " + missing + " が無い。";
        }

        private static string PairSet(IEnumerable<OrderedPair> pairs, Universe u) =>
            "{" + string.Join(", ", pairs.Select(p => p.ToString(u))) + "}";

        private static string Set(IEnumerable<int> elements, Universe u) => "{" + string.Join(", ", elements.Select(u.LabelOf)) + "}";

        private static string ParamLabel(LessonDefinition def, string id) =>
            def.Parameters.TryGetValue(id, out var t) ? t.Label : id;

        public void Dispose()
        {
            if (Graph != null) UnityEngine.Object.Destroy(Graph.gameObject);
            Graph = null;
        }
    }
}
