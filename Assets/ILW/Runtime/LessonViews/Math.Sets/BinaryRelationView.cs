using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using ILW.Visualization.Audio;
using ILW.Visualization.Graph;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LessonViews.Math.Sets
{
    /// <summary>
    /// 教材「集合と二項関係」の画面。右上のタブで「観察する」と「練習問題」を切り替える。
    /// 観察：左＝要素数・関係の例・関係行列、右＝見方の切り替え・性質の判定（押すと反例と理由）・解説。
    /// 練習問題：右＝問題の種類・問題文・選択肢・答え合わせ、左＝解答の関係行列。
    /// 中央：3D の図。計算も採点もしない（解説・正誤は教材が返したものを表示するだけ）。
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
        private static readonly Color CorrectColor = new Color(0.49f, 0.89f, 0.55f);
        private static readonly Color WrongColor = new Color(1f, 0.42f, 0.37f);

        private LessonViewContext context;
        private LessonSnapshot snapshot;

        // 観察
        private Text sizeText;
        private readonly Dictionary<string, Button> presetButtons = new Dictionary<string, Button>();
        private GridLayoutGroup matrixGrid;
        private Button[,] cells;
        private readonly Dictionary<RelationViewMode, Button> modeButtons = new Dictionary<RelationViewMode, Button>();
        private RectTransform closureRow;
        private RectTransform stepRow;
        private readonly Dictionary<ClosureKind, Button> closureButtons = new Dictionary<ClosureKind, Button>();
        private Text stepText;
        private Button playButton;
        private float playTimer;

        /// <summary>推移閉包のステップを自動で進める間隔（秒）。</summary>
        public const float PlayInterval = 1.4f;
        /// <summary>推移閉包のステップを自動で進めているか。</summary>
        public bool IsPlaying { get; private set; }
        private readonly Dictionary<RelationProperty, Button> propertyButtons = new Dictionary<RelationProperty, Button>();
        private Text info;
        private Text caption;

        // タブと、それぞれのタブで見せる部品
        private Button observeTab;
        private Button exerciseTab;
        private readonly List<GameObject> observeParts = new List<GameObject>();
        private readonly List<GameObject> exerciseParts = new List<GameObject>();

        // 練習問題
        private IAssessable assessable;
        private readonly Dictionary<string, Button> kindButtons = new Dictionary<string, Button>();
        private Text exScore;
        private Text exPrompt;
        private Text exLegend;
        private GridLayoutGroup exChoiceGrid;
        private readonly Dictionary<string, Button> choiceButtons = new Dictionary<string, Button>();
        private Text exFeedback;
        private Text exMatrixHeading;
        private GridLayoutGroup exMatrixGrid;
        private Button[,] exCells;
        private bool[,] answer;
        private readonly HashSet<string> selected = new HashSet<string>(StringComparer.Ordinal);
        private bool recorded;
        private int seedCounter;

        public RelationViewState State { get; } = new RelationViewState();
        public BinaryRelationResult Result { get; private set; }
        public GraphView Graph { get; private set; }
        public RelationGraph CurrentGraph { get; private set; }
        public string InfoText => UiKit.Plain(info);
        public string CaptionText => UiKit.Plain(caption);
        /// <summary>関係行列のマス（テスト用）。</summary>
        public Button Cell(int row, int column) => cells[row, column];
        public int MatrixSize => cells?.GetLength(0) ?? 0;

        public bool ExerciseMode { get; private set; }
        public IExercise CurrentExercise { get; private set; }
        public GradeResult LastGrade { get; private set; }
        public string PromptText => UiKit.Plain(exPrompt);
        public string FeedbackText => UiKit.Plain(exFeedback);
        public string ScoreText => UiKit.Plain(exScore);
        public IReadOnlyCollection<string> SelectedChoices => selected;
        /// <summary>解答の関係行列（複製）。</summary>
        public bool[,] AnswerMatrix => answer == null ? null : (bool[,])answer.Clone();
        public Button ExerciseCell(int row, int column) => exCells[row, column];

        public void Build(LessonViewContext ctx)
        {
            context = ctx ?? throw new ArgumentNullException(nameof(ctx));
            assessable = ctx.Session.Feature<IAssessable>();
            var def = ctx.Definition;

            BuildTabs(ctx.Right);
            Collect(ctx.Left, observeParts, () => BuildLeft(ctx.Left, def));
            Collect(ctx.Right, observeParts, () => BuildRight(ctx.Right));
            if (assessable != null)
            {
                Collect(ctx.Left, exerciseParts, () => BuildExerciseLeft(ctx.Left));
                Collect(ctx.Right, exerciseParts, () => BuildExerciseRight(ctx.Right));
            }
            Graph = GraphView.Create(ctx.Stage);
            Graph.gameObject.AddComponent<FrameTicker>().Tick += TickPlayback;
            ApplyTab();
        }

        /// <summary>build の間に parent に増えた子を list に集める（タブの切り替えで出し入れするため）。</summary>
        private static void Collect(Transform parent, List<GameObject> list, Action build)
        {
            var before = parent.childCount;
            build();
            for (var i = before; i < parent.childCount; i++) list.Add(parent.GetChild(i).gameObject);
        }

        private void BuildTabs(Transform right)
        {
            var tabs = UiKit.Row(right, "ViewTabs", 44);
            observeTab = UiKit.Button(tabs, "ViewTab_Observe", "観察する", () => SetExerciseMode(false), 22);
            exerciseTab = UiKit.Button(tabs, "ViewTab_Exercise", assessable != null ? "練習問題" : "練習問題（この教材には無い）",
                () => SetExerciseMode(true), 22);
            exerciseTab.interactable = assessable != null;
        }

        // ---------------- 左の列（観察） ----------------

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
            var le = grid.gameObject.GetComponent<LayoutElement>() ?? grid.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = rows * (cell + grid.spacing.y);
            le.flexibleHeight = 0f;
        }

        /// <summary>行列のマスを作り直す（見出しの行と列も）。onClick が null ならマスは押せない。</summary>
        private static Button[,] BuildMatrix(GridLayoutGroup grid, Universe set, string corner, string prefix, Action<int, int> onClick)
        {
            for (var i = grid.transform.childCount - 1; i >= 0; i--)
            {
                var c = grid.transform.GetChild(i).gameObject;
                c.SetActive(false);
                UnityEngine.Object.Destroy(c);
            }
            var n = set.Size;
            grid.constraintCount = n + 1;
            Fit(grid, n + 1, grid.cellSize.y);
            var result = new Button[n, n];
            UiKit.Label(grid.transform, "Corner", corner, 20, UiKit.SubTextColor, TextAnchor.MiddleCenter);
            for (var b = 0; b < n; b++)
                UiKit.Label(grid.transform, "Col_" + b, set.LabelOf(b), 20, UiKit.SubTextColor, TextAnchor.MiddleCenter);
            for (var a = 0; a < n; a++)
            {
                UiKit.Label(grid.transform, "Row_" + a, set.LabelOf(a), 20, UiKit.SubTextColor, TextAnchor.MiddleCenter);
                for (var b = 0; b < n; b++)
                {
                    int ca = a, cb = b;
                    result[a, b] = UiKit.Button(grid.transform, prefix + a + "_" + b, "", onClick == null ? (Action)null : () => onClick(ca, cb), 20);
                    if (onClick == null)
                    {
                        // 見せるだけのマス。押せない色（半透明）にせず、塗った色をそのまま見せる
                        result[a, b].interactable = false;
                        var colors = result[a, b].colors;
                        colors.disabledColor = Color.white;
                        result[a, b].colors = colors;
                    }
                }
            }
            return result;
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

        // ---------------- 右の列（観察） ----------------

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
            playButton = UiKit.Button(stepRow, "StepPlay", "▶ 再生", TogglePlay, 18);
            UiKit.Button(stepRow, "StepPrev", "◀ 前", () => { StopPlaying(); MoveStep(-1); }, 18);
            stepText = UiKit.Label(stepRow, "StepText", "", 18, UiKit.TextColor, TextAnchor.MiddleCenter);
            UiKit.Button(stepRow, "StepNext", "次 ▶", () => { StopPlaying(); MoveStep(+1); }, 18);
            UiKit.Button(stepRow, "StepAll", "最後まで", () => { StopPlaying(); State.Step = null; Refresh(); }, 18);

            UiKit.Heading(right, "性質（押すと理由と反例を出す）");
            var props = UiKit.Grid(right, "Properties", new Vector2(236, 36), 2);
            foreach (RelationProperty p in Enum.GetValues(typeof(RelationProperty)))
            {
                var captured = p;
                propertyButtons[p] = UiKit.Button(props.transform, "Prop_" + p, Names.Of(p), () => FocusProperty(captured), 20);
            }
            Fit(props, 3, 36);

            caption = UiKit.Label(right, "Caption", "", 18, UiKit.WarningColor);
            info = UiKit.Label(right, "Info", "", 19, UiKit.TextColor);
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
                StopPlaying();
                State.Closure = kind;
                State.Step = null;
                Refresh();
            }, 18);
        }

        public void SetMode(RelationViewMode mode)
        {
            StopPlaying();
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

        // ---------------- 推移閉包の自動再生（設計書 §4.3：Warshall の k ループを順に見せる） ----------------

        /// <summary>再生／停止。最後まで見ていたら最初のステップから再生する。</summary>
        public void TogglePlay()
        {
            if (IsPlaying) { StopPlaying(); return; }
            var count = Result?.TransitiveSteps.Count ?? 0;
            if (count == 0) { context.ShowMessage("要素が無いので、推移閉包のステップは無い。"); return; }
            IsPlaying = true;
            playTimer = 0f;
            if (!State.Step.HasValue || State.Step.Value >= count - 1) State.Step = 0;
            Sfx.Play(Sfx.Kind.Step);
            Refresh();
        }

        private void StopPlaying()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            if (playButton != null) UiKit.SetButtonText(playButton, "▶ 再生");
        }

        /// <summary>時間を dt 秒進める（再生中なら一定の間隔で次のステップへ。最後のステップで止まる）。</summary>
        public void TickPlayback(float dt)
        {
            if (!IsPlaying || Result == null) return;
            playTimer += dt;
            if (playTimer < PlayInterval) return;
            playTimer -= PlayInterval;
            var count = Result.TransitiveSteps.Count;
            var next = (State.Step ?? count - 1) + 1;
            if (next >= count) { StopPlaying(); Refresh(); return; }
            State.Step = next;
            Sfx.Play(Sfx.Kind.Step);
            if (next == count - 1) StopPlaying();
            Refresh();
        }

        // ---------------- 練習問題の部品 ----------------

        private void BuildExerciseLeft(Transform left)
        {
            exMatrixHeading = UiKit.Heading(left, "");
            exMatrixHeading.name = "ExerciseMatrixHeading";
            exMatrixGrid = UiKit.Grid(left, "ExerciseMatrix", new Vector2(44, 44), 1);
        }

        private void BuildExerciseRight(Transform right)
        {
            UiKit.Heading(right, "問題の種類");
            var kinds = UiKit.Row(right, "ExerciseKinds", 42);
            foreach (var k in assessable.ExerciseKinds)
            {
                var id = k.Id;
                kindButtons[id] = UiKit.Button(kinds, "ExKind_" + id, k.Title, () => StartExercise(id, NewSeed()), 18);
            }
            exScore = UiKit.Label(right, "ExerciseScore", "", 17, UiKit.SubTextColor);
            exPrompt = UiKit.Label(right, "ExercisePrompt", "", 20, UiKit.TextColor);
            exPrompt.lineSpacing = 1.1f;
            exLegend = UiKit.Label(right, "ExerciseLegend", "", 17, UiKit.WarningColor);
            exChoiceGrid = UiKit.Grid(right, "ExerciseChoices", new Vector2(236, 36), 2);
            Fit(exChoiceGrid, 3, 36);
            var actions = UiKit.Row(right, "ExerciseActions", 42);
            UiKit.Button(actions, "ExCheck", "答え合わせ", CheckAnswer, 20);
            UiKit.Button(actions, "ExRetry", "解答を戻す", ResetAnswer, 18);
            UiKit.Button(actions, "ExNext", "次の問題 ▶", () => StartExercise(CurrentExercise.KindId, NewSeed()), 20);
            exFeedback = UiKit.Label(right, "ExerciseFeedback", "", 18, UiKit.TextColor);
            exFeedback.lineSpacing = 1.1f;
        }

        /// <summary>種（問題番号）。同じ番号なら同じ問題になる。</summary>
        private int NewSeed() => unchecked(Environment.TickCount * 31 + ++seedCounter * 7919) & int.MaxValue;

        public void SetExerciseMode(bool on)
        {
            StopPlaying();
            if (on && assessable == null)
            {
                context.ShowMessage("この教材には練習問題が無い。");
                return;
            }
            ExerciseMode = on;
            if (on && CurrentExercise == null) StartExercise(assessable.ExerciseKinds[0].Id, NewSeed());
            ApplyTab();
            Refresh();
        }

        private void ApplyTab()
        {
            foreach (var g in observeParts) g.SetActive(!ExerciseMode);
            foreach (var g in exerciseParts) g.SetActive(ExerciseMode);
            UiKit.SetSelected(observeTab, !ExerciseMode);
            UiKit.SetSelected(exerciseTab, ExerciseMode);
            if (!ExerciseMode) RefreshObserveOnly();
        }

        /// <summary>問題を出す（同じ種類・同じ種なら同じ問題）。</summary>
        public void StartExercise(string kindId, int seed)
        {
            CurrentExercise = assessable.CreateExercise(kindId, seed);
            LastGrade = null;
            recorded = false;
            selected.Clear();
            answer = CurrentExercise.Format == AnswerFormat.Matrix || CurrentExercise.InitialMatrix != null
                ? CurrentExercise.InitialMatrix
                : null;

            // 選択肢
            for (var i = exChoiceGrid.transform.childCount - 1; i >= 0; i--)
            {
                var c = exChoiceGrid.transform.GetChild(i).gameObject;
                c.SetActive(false);
                UnityEngine.Object.Destroy(c);
            }
            choiceButtons.Clear();
            foreach (var choice in CurrentExercise.Choices)
            {
                var id = choice.Id;
                choiceButtons[id] = UiKit.Button(exChoiceGrid.transform, "ExChoice_" + id, choice.Label, () => ToggleChoice(id), 20);
            }
            exChoiceGrid.gameObject.SetActive(ExerciseMode && CurrentExercise.Format == AnswerFormat.MultipleChoice);

            // 解答の表（性質の問題では問題の関係を見せるだけで押せない）
            var data = (RelationExerciseData)CurrentExercise.Data;
            var editable = CurrentExercise.Format == AnswerFormat.Matrix;
            exCells = BuildMatrix(exMatrixGrid, data.Set, editable ? "答" : "R", "ExCell_", editable ? ToggleAnswerCell : (Action<int, int>)null);
            Refresh();
        }

        private void ToggleChoice(string id)
        {
            if (!selected.Remove(id)) selected.Add(id);
            LastGrade = null; // 解答を変えたら前の答え合わせは消す（古い結果を残さない）
            Refresh();
        }

        private void ToggleAnswerCell(int a, int b)
        {
            answer[a, b] = !answer[a, b];
            LastGrade = null;
            Refresh();
        }

        private void ResetAnswer()
        {
            selected.Clear();
            answer = CurrentExercise.InitialMatrix;
            LastGrade = null;
            Refresh();
        }

        /// <summary>採点は問題（教材）が行う。成績に数えるのは1問につき最初の答え合わせだけ。</summary>
        public void CheckAnswer()
        {
            if (CurrentExercise == null) return;
            var a = CurrentExercise.Format == AnswerFormat.MultipleChoice ? Answer.Choices(selected) : Answer.Matrix(answer);
            LastGrade = CurrentExercise.Grade(a);
            // 演出：正解なら頂点が跳ね、不正解なら図が揺れる（採点結果を見せるだけ）
            if (LastGrade.Correct) Graph.PlayCorrect(); else Graph.PlayWrong();
            Sfx.Play(LastGrade.Correct ? Sfx.Kind.Correct : Sfx.Kind.Wrong);
            if (!recorded)
            {
                context.Progress.Record(CurrentExercise.KindId, LastGrade.Correct);
                recorded = true;
            }
            Refresh();
        }

        // ---------------- 描画 ----------------

        public void Render(LessonSnapshot s)
        {
            snapshot = s ?? throw new ArgumentNullException(nameof(s));
            StopPlaying(); // 関係が変わったらステップの自動再生は止める（別の関係のステップになるため）
            var r = s.ResultAs<BinaryRelationResult>();
            var sizeChanged = Result == null || Result.Set.Size != r.Set.Size;
            Result = r;
            if (sizeChanged)
            {
                cells = BuildMatrix(matrixGrid, r.Set, "R", "Cell_", ToggleCell);
                if (State.Step.HasValue && State.Step >= r.TransitiveSteps.Count) State.Step = null;
            }
            Refresh();
        }

        private void Refresh()
        {
            if (ExerciseMode) RefreshExercise();
            else RefreshObserveOnly();
        }

        private void RefreshObserveOnly()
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
            UiKit.SetButtonText(playButton, IsPlaying ? "■ 停止" : "▶ 再生");
            UiKit.SetSelected(playButton, IsPlaying);

            CurrentGraph = RelationGraphMapper.Map(r, State);
            Graph.Show(CurrentGraph.Model);
            UiKit.SetWrapped(caption, CurrentGraph.Caption);
            PaintMatrix(CurrentGraph.Model);
            UiKit.SetWrapped(info, Describe(r));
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
                    PaintCell(cells[a, b], inR, styles.TryGetValue((a, b), out var st) ? st : EdgeStyle.Normal);
                }
        }

        private static void PaintCell(Button cell, bool on, EdgeStyle style)
        {
            Color color;
            string text;
            switch (style)
            {
                case EdgeStyle.Violation: color = CellViolation; text = "1"; break;
                case EdgeStyle.Missing: color = CellMissing; text = "0"; break;
                case EdgeStyle.NewlyAdded: color = CellNew; text = "+"; break;
                case EdgeStyle.Added: color = CellAdded; text = on ? "1" : "+"; break;
                default: color = on ? CellOn : CellOff; text = on ? "1" : "0"; break;
            }
            UiKit.SetButtonColor(cell, color);
            UiKit.SetButtonText(cell, text);
        }

        /// <summary>
        /// 説明欄。順番は「定義 → 数式 → 数式の意味 → いまの関係での判定理由」（設計書 §4.5）。
        /// 判定理由の文は教材の解説（IExplainable）をそのまま使う。
        /// </summary>
        private string Describe(BinaryRelationResult r)
        {
            var explanations = context.Session.Explanations;
            string Body(string key) => explanations.FirstOrDefault(e => e.Key == key)?.Body ?? "（解説 \"" + key + "\" が無い）";
            var sb = new StringBuilder();
            switch (State.Mode)
            {
                case RelationViewMode.Relation:
                    if (State.Focus.HasValue)
                    {
                        AppendTerm(sb, Names.Of(State.Focus.Value));
                        sb.AppendLine(Body("property." + State.Focus.Value));
                    }
                    else
                    {
                        sb.AppendLine(Body("relation"));
                        sb.AppendLine("<color=#9AA8BA>性質のボタンを押すと、成り立つ理由・成り立たない理由（反例）が出る。</color>");
                    }
                    break;
                case RelationViewMode.Closure:
                    if (State.Closure == ClosureKind.Transitive && State.Step.HasValue && snapshot.Steps.Count > State.Step.Value)
                    {
                        var step = snapshot.Steps[State.Step.Value];
                        sb.AppendLine(step.Title);
                        sb.AppendLine(step.Detail);
                    }
                    else
                    {
                        AppendTerm(sb, "閉包");
                        sb.AppendLine(Body("closure." + State.Closure));
                    }
                    break;
                case RelationViewMode.Equivalence:
                    AppendTerm(sb, "同値類");
                    sb.AppendLine(Body("equivalence"));
                    break;
                case RelationViewMode.Hasse:
                    AppendTerm(sb, "ハッセ図");
                    sb.AppendLine(Body("partial-order"));
                    break;
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>教材データの用語の定義と数式・その意味を書く（無ければそう書く：黙って省かない）。</summary>
        private void AppendTerm(StringBuilder sb, string term)
        {
            var def = context.Definition;
            var t = def.Terms.FirstOrDefault(x => x.Term == term);
            var f = def.Formulas.FirstOrDefault(x => x.Name == term);
            sb.AppendLine("<b>" + term + "</b>");
            sb.AppendLine(t != null ? t.Definition : "（教材データに用語「" + term + "」が無い）");
            if (f != null)
            {
                sb.AppendLine("<color=#9CC8FF>" + f.Expression + "</color>");
                sb.AppendLine("<color=#9AA8BA>" + f.Meaning + "</color>");
            }
            sb.AppendLine();
        }

        private void RefreshExercise()
        {
            if (CurrentExercise == null) return;
            var e = CurrentExercise;
            var data = (RelationExerciseData)e.Data;
            foreach (var kv in kindButtons) UiKit.SetSelected(kv.Value, kv.Key == e.KindId);
            var score = context.Progress.Score(e.KindId);
            UiKit.SetWrapped(exScore, "成績：1回目の答え合わせで正解 " + score.Correct + " / " + score.Attempts + " 問\n問題番号 " + e.Seed + "（同じ番号なら同じ問題）");
            UiKit.SetWrapped(exPrompt, e.Prompt);

            exChoiceGrid.gameObject.SetActive(e.Format == AnswerFormat.MultipleChoice);
            foreach (var c in e.Choices)
                UiKit.SetSelected(choiceButtons[c.Id], selected.Contains(c.Id));

            // 3D の図と解答の表
            var original = data.Relation;
            switch (e.KindId)
            {
                case RelationExercises.Hasse:
                    exMatrixHeading.text = "解答：≤ の関係行列（マスを押して 0／1）";
                    UiKit.SetWrapped(exLegend, "図：ハッセ図。下にあるほど小さい。線は「間に何も挟まない上下関係」だけ");
                    CurrentGraph = RelationGraphMapper.Hasse(data.Order, data.Set);
                    PaintAnswer(null);
                    break;
                case RelationExercises.Equivalence:
                    exMatrixHeading.text = "解答：加えたあとの関係行列（マスを押して 0／1）";
                    UiKit.SetWrapped(exLegend, "図と表：白＝もとの R の対／緑＝加えた対／赤い点線＝消してしまったもとの対");
                    var shown = BinaryRelation.FromPredicate(data.Set, (a, b) => answer[a, b]);
                    CurrentGraph = RelationGraphMapper.Answer(shown, original);
                    PaintAnswer(original);
                    break;
                default:
                    exMatrixHeading.text = "問題の関係 R の関係行列";
                    UiKit.SetWrapped(exLegend, "図：問題の関係 R の矢印の図");
                    CurrentGraph = RelationGraphMapper.Answer(original, original);
                    PaintAnswer(original);
                    break;
            }
            Graph.Show(CurrentGraph.Model);

            if (LastGrade == null)
            {
                UiKit.SetWrapped(exFeedback, "<color=#9AA8BA>答えたら「答え合わせ」。成績に数えるのは1問につき最初の答え合わせだけ。</color>");
            }
            else
            {
                var sb = new StringBuilder();
                var color = LastGrade.Correct ? CorrectColor : WrongColor;
                sb.AppendLine("<color=#" + ColorUtility.ToHtmlStringRGB(color) + "><b>" + LastGrade.Summary + "</b></color>");
                foreach (var d in LastGrade.Details) sb.AppendLine("・" + d);
                UiKit.SetWrapped(exFeedback, sb.ToString().TrimEnd());
            }
        }

        /// <summary>解答の表を塗る。original があれば、それに無い対を「加えた」、消した対を「消した」として塗る。</summary>
        private void PaintAnswer(BinaryRelation original)
        {
            var n = exCells.GetLength(0);
            for (var a = 0; a < n; a++)
                for (var b = 0; b < n; b++)
                {
                    var on = answer[a, b];
                    var style = EdgeStyle.Normal;
                    if (original != null && on && !original.Contains(a, b)) style = EdgeStyle.Added;
                    if (original != null && !on && original.Contains(a, b)) style = EdgeStyle.Missing;
                    PaintCell(exCells[a, b], on, style);
                }
        }

        private static string ParamLabel(LessonDefinition def, string id) =>
            def.Parameters.TryGetValue(id, out var t) ? t.Label : id;

        public void Dispose()
        {
            if (Graph != null) UnityEngine.Object.Destroy(Graph.gameObject);
            Graph = null;
        }
    }
}
