using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Info.Graph;
using ILW.Visualization.Audio;
using ILW.Visualization.Graph;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LessonViews.Info.Graph
{
    /// <summary>
    /// 教材「最短経路（ダイクストラ法）」の画面。右上のタブで「観察する」と「練習問題」を切り替える。
    /// 観察：左＝頂点の数・例・向き・出発点・目的地・重みの表、右＝ステップ操作・距離の表・解説。
    /// 練習問題：右＝問題の種類・問題文・答え（数／頂点／辺の印）・答え合わせ、左＝辺の印の表。
    /// 計算も採点もしない（距離・経路・解説・正誤は教材が返したものを表示するだけ）。
    /// </summary>
    [LessonView(ShortestPathLesson.IdText)]
    public sealed class ShortestPathView : ILessonView
    {
        public const float PlayInterval = 1.6f;

        private static readonly Color CellOn = new Color(0.25f, 0.48f, 0.85f);
        private static readonly Color CellOff = new Color(0.14f, 0.18f, 0.24f);
        private static readonly Color CellDisabled = new Color(0.10f, 0.12f, 0.16f);
        private static readonly Color CellMarked = new Color(0.22f, 0.65f, 0.35f);
        private static readonly Color CorrectColor = new Color(0.49f, 0.89f, 0.55f);
        private static readonly Color WrongColor = new Color(1f, 0.42f, 0.37f);

        private LessonViewContext context;
        private ShortestPathTexts texts;
        private LessonSnapshot snapshot;

        // 観察
        private Text sizeText;
        private readonly Dictionary<string, Button> presetButtons = new Dictionary<string, Button>();
        private Button undirectedButton, directedButton;
        private RectTransform sourceRow, targetRow;
        private readonly List<Button> sourceButtons = new List<Button>();
        private readonly List<Button> targetButtons = new List<Button>();
        private GridLayoutGroup weightGrid;
        private Button[,] weightCells;
        private Button playButton;
        private Text stepText;
        private Text caption;
        private Text table;
        private Text info;
        private float playTimer;

        // タブ
        private Button observeTab, exerciseTab;
        private readonly List<GameObject> observeParts = new List<GameObject>();
        private readonly List<GameObject> exerciseParts = new List<GameObject>();

        // 練習問題
        private IAssessable assessable;
        private readonly Dictionary<string, Button> kindButtons = new Dictionary<string, Button>();
        private Text exScore, exPrompt, exLegend, exFeedback, exMatrixHeading, exNumberText;
        private GridLayoutGroup exChoiceGrid, exMatrixGrid;
        private RectTransform exNumberRow;
        private Button exUnreachable;
        private readonly Dictionary<string, Button> choiceButtons = new Dictionary<string, Button>();
        private Button[,] exCells;
        private bool[,] marks;
        private string chosen;
        private int number;
        private bool unreachable;
        private bool recorded;
        private int seedCounter;

        /// <summary>見ているステップ：null＝最後まで、-1＝最初の状態、k＝k 番目（0 始まり）のステップの後。</summary>
        public int? Step { get; private set; }
        public bool IsPlaying { get; private set; }
        public ShortestPathResult Result { get; private set; }
        public GraphView Graph { get; private set; }
        public GraphModel CurrentGraph { get; private set; }
        public string InfoText => UiKit.Plain(info);
        public string TableText => UiKit.Plain(table);
        public string CaptionText => UiKit.Plain(caption);
        public Button WeightCell(int a, int b) => weightCells[a, b];

        public bool ExerciseMode { get; private set; }
        public IExercise CurrentExercise { get; private set; }
        public GradeResult LastGrade { get; private set; }
        public string PromptText => UiKit.Plain(exPrompt);
        public string FeedbackText => UiKit.Plain(exFeedback);
        public string ScoreText => UiKit.Plain(exScore);
        public int NumberAnswer => number;
        public bool UnreachableAnswer => unreachable;
        public string ChosenVertex => chosen;
        public bool[,] Marks => marks == null ? null : (bool[,])marks.Clone();

        public void Build(LessonViewContext ctx)
        {
            context = ctx ?? throw new ArgumentNullException(nameof(ctx));
            texts = new ShortestPathTexts(ctx.Definition);
            assessable = ctx.Session.Feature<IAssessable>();
            BuildTabs(ctx.Right);
            Collect(ctx.Left, observeParts, () => BuildLeft(ctx.Left, ctx.Definition));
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
            exerciseTab = UiKit.Button(tabs, "ViewTab_Exercise", "練習問題", () => SetExerciseMode(true), 22);
            exerciseTab.interactable = assessable != null;
        }

        // ---------------- 左の列（観察） ----------------

        private void BuildLeft(Transform left, LessonDefinition def)
        {
            UiKit.Heading(left, Label(def, ShortestPathLesson.SizeParameter));
            var sizeRow = UiKit.Row(left, "SizeRow", 40);
            UiKit.Button(sizeRow, "SizeMinus", "−", () => ChangeSize(-1), 26).gameObject.AddComponent<LayoutElement>().preferredWidth = 60;
            sizeText = UiKit.Label(sizeRow, "SizeText", "", 20, UiKit.TextColor, TextAnchor.MiddleCenter);
            sizeText.gameObject.AddComponent<LayoutElement>().preferredWidth = 380;
            UiKit.Button(sizeRow, "SizePlus", "+", () => ChangeSize(+1), 26).gameObject.AddComponent<LayoutElement>().preferredWidth = 60;

            UiKit.Heading(left, Label(def, ShortestPathLesson.PresetParameter));
            var presets = UiKit.Grid(left, "Presets", new Vector2(258, 32), 2);
            def.Parameters.TryGetValue(ShortestPathLesson.PresetParameter, out var pt);
            foreach (var id in GraphPresets.AllChoices)
            {
                var captured = id;
                var text = pt != null && pt.ChoiceLabels.TryGetValue(id, out var l) ? l : id;
                presetButtons[id] = UiKit.Button(presets.transform, "Preset_" + id, text,
                    () => context.Change(ShortestPathLesson.PresetParameter, ParameterValue.Choice(captured)), 17);
            }
            Fit(presets, 3, 32);

            var dirRow = UiKit.Row(left, "DirectedRow", 34);
            def.Parameters.TryGetValue(ShortestPathLesson.DirectedParameter, out var dt);
            undirectedButton = UiKit.Button(dirRow, "Dir_undirected", Choice(dt, ShortestPathLesson.Undirected),
                () => context.Change(ShortestPathLesson.DirectedParameter, ParameterValue.Choice(ShortestPathLesson.Undirected)), 17);
            directedButton = UiKit.Button(dirRow, "Dir_directed", Choice(dt, ShortestPathLesson.DirectedChoice),
                () => context.Change(ShortestPathLesson.DirectedParameter, ParameterValue.Choice(ShortestPathLesson.DirectedChoice)), 17);

            sourceRow = UiKit.Row(left, "SourceRow", 32, 4);
            targetRow = UiKit.Row(left, "TargetRow", 32, 4);

            UiKit.Heading(left, Label(def, ShortestPathLesson.WeightsParameter) + "（a 行 b 列 ＝ a→b、0 は辺なし）");
            weightGrid = UiKit.Grid(left, "Weights", new Vector2(40, 34), 1, 3);
        }

        private static string Label(LessonDefinition def, string id) => def.Parameters.TryGetValue(id, out var t) ? t.Label : id;
        private static string Choice(ParameterText t, string id) => t != null && t.ChoiceLabels.TryGetValue(id, out var l) ? l : id;

        private static void Fit(GridLayoutGroup grid, int rows, float cell)
        {
            var le = grid.gameObject.GetComponent<LayoutElement>() ?? grid.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = rows * (cell + grid.spacing.y);
            le.flexibleHeight = 0f;
        }

        private static void Clear(Transform t)
        {
            for (var i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i).gameObject;
                c.SetActive(false);
                UnityEngine.Object.Destroy(c);
            }
        }

        /// <summary>行列のマス（見出しの行と列も）。onClick が null なら押せない。</summary>
        private static Button[,] BuildMatrix(GridLayoutGroup grid, IReadOnlyList<string> labels, string prefix, Action<int, int> onClick)
        {
            Clear(grid.transform);
            var n = labels.Count;
            grid.constraintCount = n + 1;
            Fit(grid, n + 1, grid.cellSize.y);
            var cells = new Button[n, n];
            UiKit.Label(grid.transform, "Corner", "", 18, UiKit.SubTextColor, TextAnchor.MiddleCenter);
            for (var b = 0; b < n; b++) UiKit.Label(grid.transform, "Col_" + b, labels[b], 18, UiKit.SubTextColor, TextAnchor.MiddleCenter);
            for (var a = 0; a < n; a++)
            {
                UiKit.Label(grid.transform, "Row_" + a, labels[a], 18, UiKit.SubTextColor, TextAnchor.MiddleCenter);
                for (var b = 0; b < n; b++)
                {
                    int ca = a, cb = b;
                    cells[a, b] = UiKit.Button(grid.transform, prefix + a + "_" + b, "", a == b || onClick == null ? (Action)null : () => onClick(ca, cb), 18);
                    if (a == b)
                    {
                        // 自分自身への辺は置けない（押せないマスにする）
                        cells[a, b].interactable = false;
                        var colors = cells[a, b].colors;
                        colors.disabledColor = Color.white;
                        cells[a, b].colors = colors;
                    }
                }
            }
            return cells;
        }

        private void RebuildEndpointRows(int n)
        {
            Clear(sourceRow);
            Clear(targetRow);
            sourceButtons.Clear();
            targetButtons.Clear();
            var sl = UiKit.Label(sourceRow, "SourceLabel", Label(context.Definition, ShortestPathLesson.SourceParameter), 17, UiKit.SubTextColor, TextAnchor.MiddleLeft);
            sl.gameObject.AddComponent<LayoutElement>().preferredWidth = 90;
            var tl = UiKit.Label(targetRow, "TargetLabel", Label(context.Definition, ShortestPathLesson.TargetParameter), 17, UiKit.SubTextColor, TextAnchor.MiddleLeft);
            tl.gameObject.AddComponent<LayoutElement>().preferredWidth = 90;
            for (var v = 0; v < n; v++)
            {
                var captured = v;
                var name = Result.Graph.LabelOf(v);
                sourceButtons.Add(UiKit.Button(sourceRow, "Src_" + v, name, () => context.Change(ShortestPathLesson.SourceParameter, ParameterValue.Integer(captured)), 17));
                targetButtons.Add(UiKit.Button(targetRow, "Dst_" + v, name, () => context.Change(ShortestPathLesson.TargetParameter, ParameterValue.Integer(captured)), 17));
            }
        }

        private void ChangeSize(int delta)
        {
            var n = snapshot.Parameters[ShortestPathLesson.SizeParameter].AsInteger + delta;
            // 範囲外も教材に渡し、拒否の理由をそのまま出す
            context.Change(ShortestPathLesson.SizeParameter, ParameterValue.Integer(n));
        }

        /// <summary>重みのマスを押すと 0→1→…→9→0。無向なら反対側のマスも同じにする。</summary>
        public void CycleWeight(int a, int b)
        {
            var m = snapshot.Parameters[ShortestPathLesson.WeightsParameter].ToIntMatrix();
            var next = m[a, b] >= ShortestPathLesson.MaxWeight ? 0 : m[a, b] + 1;
            m[a, b] = next;
            if (!Result.Graph.Directed) m[b, a] = next;
            context.Change(ShortestPathLesson.WeightsParameter, ParameterValue.IntMatrix(m));
        }

        // ---------------- 右の列（観察） ----------------

        private void BuildRight(Transform right)
        {
            UiKit.Heading(right, "ダイクストラ法のステップ");
            var steps = UiKit.Row(right, "Steps", 38);
            playButton = UiKit.Button(steps, "StepPlay", "▶ 再生", TogglePlay, 18);
            UiKit.Button(steps, "StepPrev", "◀ 前", () => { StopPlaying(); MoveStep(-1); }, 18);
            stepText = UiKit.Label(steps, "StepText", "", 17, UiKit.TextColor, TextAnchor.MiddleCenter);
            UiKit.Button(steps, "StepNext", "次 ▶", () => { StopPlaying(); MoveStep(+1); }, 18);
            UiKit.Button(steps, "StepAll", "最後まで", () => { StopPlaying(); Step = null; Refresh(); }, 18);
            caption = UiKit.Label(right, "Caption", "", 16, UiKit.WarningColor);
            UiKit.Heading(right, "距離の表");
            table = UiKit.Label(right, "Table", "", 17, UiKit.TextColor);
            info = UiKit.Label(right, "Info", "", 18, UiKit.TextColor);
            info.lineSpacing = 1.1f;
        }

        /// <summary>ステップを動かす。最初の状態（-1）〜最後のステップ。最後まで（null）の前は最後のステップ。</summary>
        public void MoveStep(int delta)
        {
            var count = Result.Dijkstra.Steps.Count;
            var current = Step ?? count;
            Step = Mathf.Clamp(current + delta, -1, count - 1);
            Refresh();
        }

        public void TogglePlay()
        {
            if (IsPlaying) { StopPlaying(); Refresh(); return; }
            IsPlaying = true;
            playTimer = 0f;
            var count = Result.Dijkstra.Steps.Count;
            if (!Step.HasValue || Step.Value >= count - 1) Step = -1;
            Sfx.Play(Sfx.Kind.Step);
            Refresh();
        }

        private void StopPlaying()
        {
            IsPlaying = false;
        }

        /// <summary>再生中なら一定の間隔で次のステップへ（最後のステップを見せたら「最後まで」にして止まる）。</summary>
        public void TickPlayback(float dt)
        {
            if (!IsPlaying || Result == null) return;
            playTimer += dt;
            if (playTimer < PlayInterval) return;
            playTimer -= PlayInterval;
            var count = Result.Dijkstra.Steps.Count;
            var next = (Step ?? count) + 1;
            if (next >= count) { Step = null; StopPlaying(); }
            else { Step = next; Sfx.Play(Sfx.Kind.Step); }
            Refresh();
        }

        // ---------------- 練習問題の部品 ----------------

        private void BuildExerciseLeft(Transform left)
        {
            exMatrixHeading = UiKit.Heading(left, "");
            exMatrixHeading.name = "ExerciseMatrixHeading";
            exMatrixGrid = UiKit.Grid(left, "ExerciseMatrix", new Vector2(44, 40), 1, 3);
        }

        private void BuildExerciseRight(Transform right)
        {
            UiKit.Heading(right, "問題の種類");
            var kinds = UiKit.Row(right, "ExerciseKinds", 40);
            foreach (var k in assessable.ExerciseKinds)
            {
                var id = k.Id;
                kindButtons[id] = UiKit.Button(kinds, "ExKind_" + id, k.Title, () => StartExercise(id, NewSeed()), 17);
            }
            exScore = UiKit.Label(right, "ExerciseScore", "", 16, UiKit.SubTextColor);
            exPrompt = UiKit.Label(right, "ExercisePrompt", "", 19, UiKit.TextColor);
            exPrompt.lineSpacing = 1.1f;
            exLegend = UiKit.Label(right, "ExerciseLegend", "", 16, UiKit.WarningColor);
            exChoiceGrid = UiKit.Grid(right, "ExerciseChoices", new Vector2(58, 36), 8);
            Fit(exChoiceGrid, 1, 36);
            exNumberRow = UiKit.Row(right, "ExerciseNumber", 40);
            UiKit.Button(exNumberRow, "ExNumMinus", "−", () => SetNumber(number - 1), 24);
            exNumberText = UiKit.Label(exNumberRow, "ExNumText", "", 24, UiKit.TextColor, TextAnchor.MiddleCenter);
            UiKit.Button(exNumberRow, "ExNumPlus", "+", () => SetNumber(number + 1), 24);
            exUnreachable = UiKit.Button(exNumberRow, "ExUnreachable", "到達できない", () => { unreachable = !unreachable; LastGrade = null; Refresh(); }, 17);
            var actions = UiKit.Row(right, "ExerciseActions", 40);
            UiKit.Button(actions, "ExCheck", "答え合わせ", CheckAnswer, 20);
            UiKit.Button(actions, "ExRetry", "解答を戻す", ResetAnswer, 18);
            UiKit.Button(actions, "ExNext", "次の問題 ▶", () => StartExercise(CurrentExercise.KindId, NewSeed()), 20);
            exFeedback = UiKit.Label(right, "ExerciseFeedback", "", 17, UiKit.TextColor);
            exFeedback.lineSpacing = 1.1f;
        }

        private int NewSeed() => unchecked(Environment.TickCount * 31 + ++seedCounter * 7919) & int.MaxValue;

        public void SetExerciseMode(bool on)
        {
            StopPlaying();
            if (on && assessable == null) { context.ShowMessage("この教材には練習問題が無い。"); return; }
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
        }

        public void StartExercise(string kindId, int seed)
        {
            CurrentExercise = assessable.CreateExercise(kindId, seed);
            LastGrade = null;
            recorded = false;
            var d = (ShortestPathExerciseData)CurrentExercise.Data;
            Clear(exChoiceGrid.transform);
            choiceButtons.Clear();
            foreach (var c in CurrentExercise.Choices)
            {
                var id = c.Id;
                choiceButtons[id] = UiKit.Button(exChoiceGrid.transform, "ExChoice_" + id, c.Label, () => { chosen = chosen == id ? null : id; LastGrade = null; Refresh(); }, 20);
            }
            exCells = BuildMatrix(exMatrixGrid, d.Graph.Labels, "ExCell_",
                CurrentExercise.Format == AnswerFormat.Matrix ? ToggleMark : (Action<int, int>)null);
            ResetAnswer();
        }

        private void SetNumber(int value)
        {
            number = Mathf.Clamp(value, 0, 99);
            unreachable = false;
            LastGrade = null;
            Refresh();
        }

        /// <summary>辺の印を付け外しする。無向なら反対側のマスも同じにする（同じ辺なので）。</summary>
        public void ToggleMark(int a, int b)
        {
            var d = (ShortestPathExerciseData)CurrentExercise.Data;
            var on = !marks[a, b];
            marks[a, b] = on;
            if (!d.Graph.Directed) marks[b, a] = on;
            LastGrade = null;
            Refresh();
        }

        private void ResetAnswer()
        {
            marks = CurrentExercise.InitialMatrix;
            chosen = null;
            number = 0;
            unreachable = false;
            LastGrade = null;
            Refresh();
        }

        /// <summary>採点は問題（教材）が行う。成績に数えるのは1問につき最初の答え合わせだけ。</summary>
        public void CheckAnswer()
        {
            if (CurrentExercise == null) return;
            Answer a;
            switch (CurrentExercise.Format)
            {
                case AnswerFormat.Integer: a = Answer.Integer(unreachable ? (int?)null : number); break;
                case AnswerFormat.SingleChoice: a = chosen == null ? Answer.Choices(new string[0]) : Answer.Single(chosen); break;
                default: a = Answer.Matrix(marks); break;
            }
            LastGrade = CurrentExercise.Grade(a);
            if (LastGrade.Correct) Graph.PlayCorrect(); else Graph.PlayWrong();
            Sfx.Play(LastGrade.Correct ? Sfx.Kind.Correct : Sfx.Kind.Wrong);
            if (!recorded)
            {
                context.Progress.Record(CurrentExercise.KindId, LastGrade.Correct);
                recorded = true;
            }
            Refresh();
        }

        /// <summary>数の答えを直接入れる（テスト用）。</summary>
        public void SetNumberAnswer(int? value)
        {
            if (value.HasValue) SetNumber(value.Value);
            else { unreachable = true; LastGrade = null; Refresh(); }
        }

        // ---------------- 描画 ----------------

        public void Render(LessonSnapshot s)
        {
            snapshot = s ?? throw new ArgumentNullException(nameof(s));
            StopPlaying(); // グラフが変わったらステップの再生は止める（別のグラフのステップになるため）
            var r = s.ResultAs<ShortestPathResult>();
            var rebuild = Result == null || Result.Graph.VertexCount != r.Graph.VertexCount;
            Result = r;
            if (rebuild)
            {
                weightCells = BuildMatrix(weightGrid, r.Graph.Labels, "W_", CycleWeight);
                RebuildEndpointRows(r.Graph.VertexCount);
            }
            if (Step.HasValue && Step.Value >= r.Dijkstra.Steps.Count) Step = null;
            Refresh();
        }

        private void Refresh()
        {
            if (ExerciseMode) RefreshExercise();
            else RefreshObserve();
        }

        private void RefreshObserve()
        {
            if (Result == null) return;
            var r = Result;
            var g = r.Graph;
            sizeText.text = "頂点 " + g.VertexCount + " 個　{" + string.Join(", ", g.Labels) + "}";
            var preset = snapshot.Parameters[ShortestPathLesson.PresetParameter].AsChoice;
            foreach (var kv in presetButtons) UiKit.SetSelected(kv.Value, kv.Key == preset);
            UiKit.SetSelected(undirectedButton, !g.Directed);
            UiKit.SetSelected(directedButton, g.Directed);
            for (var v = 0; v < sourceButtons.Count; v++)
            {
                UiKit.SetSelected(sourceButtons[v], v == r.Source);
                UiKit.SetSelected(targetButtons[v], v == r.Target);
            }
            var w = snapshot.Parameters[ShortestPathLesson.WeightsParameter];
            for (var a = 0; a < g.VertexCount; a++)
                for (var b = 0; b < g.VertexCount; b++)
                {
                    var x = w.IntCell(a, b);
                    var onPath = r.Path != null && Enumerable.Range(0, r.Path.Count - 1).Any(i => r.Path[i] == a && r.Path[i + 1] == b
                        || (!g.Directed && r.Path[i] == b && r.Path[i + 1] == a));
                    UiKit.SetButtonColor(weightCells[a, b], a == b ? CellDisabled : onPath && !Step.HasValue ? CellMarked : x > 0 ? CellOn : CellOff);
                    UiKit.SetButtonText(weightCells[a, b], a == b ? "－" : x.ToString());
                }

            var steps = r.Dijkstra.Steps.Count;
            stepText.text = !Step.HasValue ? "結果（全 " + steps + " ステップ）" : Step.Value < 0 ? "最初の状態" : "ステップ " + (Step.Value + 1) + " / " + steps;
            UiKit.SetButtonText(playButton, IsPlaying ? "■ 停止" : "▶ 再生");
            UiKit.SetSelected(playButton, IsPlaying);

            CurrentGraph = ShortestPathGraphMapper.Map(r, Step);
            Graph.Show(CurrentGraph);
            UiKit.SetWrapped(caption, !Step.HasValue
                ? "太い緑：最短経路／緑の線：最短経路の木（前の頂点）／頂点の横の数：出発点からの最短距離"
                : "緑の頂点：確定／強調：いま確定した頂点／黄色く点滅：距離を更新した辺／黄：調べたが更新しなかった辺");
            UiKit.SetWrapped(table, texts.Table(r, Step));
            UiKit.SetWrapped(info, Describe(r));
        }

        /// <summary>説明欄：ステップごとの計算過程の文（教材が作ったもの）、最後まで見たら結果と用語。</summary>
        private string Describe(ShortestPathResult r)
        {
            var sb = new StringBuilder();
            if (Step.HasValue)
            {
                var st = snapshot.Steps[Step.Value + 1]; // Steps[0] は最初の状態
                sb.AppendLine("<b>" + st.Title + "</b>");
                sb.AppendLine(st.Detail);
                return sb.ToString().TrimEnd();
            }
            var result = context.Session.Explanations.FirstOrDefault(e => e.Key == "result");
            sb.AppendLine("<b>" + (result?.Title ?? "結果") + "</b>");
            sb.AppendLine(result?.Body ?? "（解説 \"result\" が無い）");
            sb.AppendLine();
            AppendTerm(sb, "距離の更新");
            sb.AppendLine("<color=#9AA8BA>「▶ 再生」で、最初の状態から1ステップずつ見られる。</color>");
            return sb.ToString().TrimEnd();
        }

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
        }

        private void RefreshExercise()
        {
            if (CurrentExercise == null) return;
            var e = CurrentExercise;
            var d = (ShortestPathExerciseData)e.Data;
            foreach (var kv in kindButtons) UiKit.SetSelected(kv.Value, kv.Key == e.KindId);
            var score = context.Progress.Score(e.KindId);
            UiKit.SetWrapped(exScore, "成績：1回目の答え合わせで正解 " + score.Correct + " / " + score.Attempts + " 問\n問題番号 " + e.Seed + "（同じ番号なら同じ問題）");
            UiKit.SetWrapped(exPrompt, e.Prompt);

            exChoiceGrid.gameObject.SetActive(e.Format == AnswerFormat.SingleChoice);
            exNumberRow.gameObject.SetActive(e.Format == AnswerFormat.Integer);
            foreach (var kv in choiceButtons) UiKit.SetSelected(kv.Value, kv.Key == chosen);
            exNumberText.text = unreachable ? "－" : number.ToString();
            UiKit.SetSelected(exUnreachable, unreachable);

            var showState = e.KindId == ShortestPathExercises.Next;
            exMatrixHeading.text = e.Format == AnswerFormat.Matrix ? "解答：最短経路の辺に印（a 行 b 列 ＝ a→b）" : "辺の重み（問題）";
            UiKit.SetWrapped(exLegend, showState
                ? "図：緑の頂点＝確定、頂点の横の数＝いまの距離、辺の数＝重み"
                : e.Format == AnswerFormat.Matrix ? "図：辺の数＝重み、太い緑＝印を付けた辺" : "図：辺の数＝重み（" + (d.Graph.Directed ? "有向：矢印の向きにだけ通れる" : "無向：どちら向きにも通れる") + "）");
            var n = d.Graph.VertexCount;
            for (var a = 0; a < n; a++)
                for (var b = 0; b < n; b++)
                {
                    var wv = d.Graph.Weight(a, b);
                    if (e.Format == AnswerFormat.Matrix)
                    {
                        UiKit.SetButtonColor(exCells[a, b], a == b ? CellDisabled : marks[a, b] ? CellMarked : wv.HasValue ? CellOff : CellDisabled);
                        UiKit.SetButtonText(exCells[a, b], a == b ? "－" : wv.HasValue ? wv.Value.ToString() : "");
                    }
                    else
                    {
                        UiKit.SetButtonColor(exCells[a, b], a == b ? CellDisabled : wv.HasValue ? CellOn : CellOff);
                        UiKit.SetButtonText(exCells[a, b], a == b ? "－" : wv.HasValue ? wv.Value.ToString() : "0");
                    }
                }

            CurrentGraph = ShortestPathGraphMapper.MapExercise(d, showState, e.Format == AnswerFormat.Matrix ? marks : null);
            Graph.Show(CurrentGraph);

            if (LastGrade == null)
            {
                UiKit.SetWrapped(exFeedback, "<color=#9AA8BA>答えたら「答え合わせ」。成績に数えるのは1問につき最初の答え合わせだけ。</color>");
            }
            else
            {
                var sb = new StringBuilder();
                var color = LastGrade.Correct ? CorrectColor : WrongColor;
                sb.AppendLine("<color=#" + ColorUtility.ToHtmlStringRGB(color) + "><b>" + LastGrade.Summary + "</b></color>");
                foreach (var line in LastGrade.Details) sb.AppendLine("・" + line);
                UiKit.SetWrapped(exFeedback, sb.ToString().TrimEnd());
            }
        }

        public void Dispose()
        {
            if (Graph != null) UnityEngine.Object.Destroy(Graph.gameObject);
            Graph = null;
        }
    }
}
