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

        // タブと練習問題（共通部品）
        private LessonTabs tabs;
        private ExercisePanel exercises;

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

        public bool ExerciseMode => tabs != null && tabs.ExerciseSelected;
        public ExercisePanel Exercises => exercises;
        public IExercise CurrentExercise => exercises?.Current;
        public GradeResult LastGrade => exercises?.LastGrade;
        public string PromptText => exercises.PromptText;
        public string FeedbackText => exercises.FeedbackText;
        public string ScoreText => exercises.ScoreText;
        public int NumberAnswer => exercises.Number;
        public bool UnreachableAnswer => exercises.NoNumber;
        public string ChosenVertex => exercises.Selected.FirstOrDefault();
        public bool[,] Marks => exercises.Marks;

        public void Build(LessonViewContext ctx)
        {
            context = ctx ?? throw new ArgumentNullException(nameof(ctx));
            texts = new ShortestPathTexts(ctx.Definition);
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
            Graph = GraphView.Create(ctx.Stage);
            Graph.gameObject.AddComponent<FrameTicker>().Tick += TickPlayback;
            tabs.Select(false);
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
            var steps = UiKit.Row(right, "Steps", UiKit.Pick(38f, 58f)); // スマホは手順の文が 2 行になる
            playButton = UiKit.Button(steps, "StepPlay", "▶ 再生", TogglePlay, 18);
            UiKit.Button(steps, "StepPrev", "◀ 前", () => { StopPlaying(); MoveStep(-1); }, 18);
            stepText = UiKit.Label(steps, "StepText", "", 17, UiKit.TextColor, TextAnchor.MiddleCenter);
            UiKit.Button(steps, "StepNext", "次 ▶", () => { StopPlaying(); MoveStep(+1); }, 18);
            UiKit.Button(steps, "StepAll", "最後まで", () => { StopPlaying(); Step = null; Refresh(); }, 18);
            if (UiKit.SmallScreen)
            {
                // スマホ：手順の文（長い）に幅を取られてボタンの文字が縮みすぎないよう、5 つを同じ幅にする
                foreach (Transform c in steps)
                {
                    var le = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
                    le.preferredWidth = 1f;
                    le.flexibleWidth = 1f;
                }
            }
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

        // ---------------- 練習問題（共通部品に、この教材の表と図の描き方を渡す） ----------------

        private static ShortestPathExerciseData DataOf(IExercise e) => (ShortestPathExerciseData)e.Data;

        private ExerciseHooks ExerciseHooks() => new ExerciseHooks
        {
            MatrixLabels = e => DataOf(e).Graph.Labels,
            NoNumberLabel = "到達できない",
            MatrixHeading = e => e.Format == AnswerFormat.Matrix ? "解答：最短経路の辺に印（a 行 b 列 ＝ a→b）" : "辺の重み（問題）",
            Legend = e =>
                e.KindId == ShortestPathExercises.Next ? "図：緑の頂点＝確定、頂点の横の数＝いまの距離、辺の数＝重み"
                : e.Format == AnswerFormat.Matrix ? "図：辺の数＝重み、太い緑＝印を付けた辺"
                : "図：辺の数＝重み（" + (DataOf(e).Graph.Directed ? "有向：矢印の向きにだけ通れる" : "無向：どちら向きにも通れる") + "）",
            // 自分自身への辺は置けない
            CellEnabled = (e, a, b) => a != b,
            // 無向グラフでは (a,b) と (b,a) は同じ辺なので、両方のマスをそろえる
            Toggle = (e, m, a, b) =>
            {
                var on = !m[a, b];
                m[a, b] = on;
                if (!DataOf(e).Graph.Directed) m[b, a] = on;
            },
            PaintCell = (e, marks, cell, a, b) =>
            {
                var w = DataOf(e).Graph.Weight(a, b);
                if (e.Format == AnswerFormat.Matrix)
                {
                    UiKit.SetButtonColor(cell, a == b ? CellDisabled : marks[a, b] ? CellMarked : w.HasValue ? CellOff : CellDisabled);
                    UiKit.SetButtonText(cell, a == b ? "－" : w.HasValue ? w.Value.ToString() : "");
                }
                else
                {
                    UiKit.SetButtonColor(cell, a == b ? CellDisabled : w.HasValue ? CellOn : CellOff);
                    UiKit.SetButtonText(cell, a == b ? "－" : w.HasValue ? w.Value.ToString() : "0");
                }
            },
            Draw = (e, marks) =>
            {
                CurrentGraph = ShortestPathGraphMapper.MapExercise(DataOf(e), e.KindId == ShortestPathExercises.Next, marks);
                Graph.Show(CurrentGraph);
            },
            Graded = g => { if (g.Correct) Graph.PlayCorrect(); else Graph.PlayWrong(); },
        };

        public void SetExerciseMode(bool on)
        {
            StopPlaying();
            if (on && exercises == null) { context.ShowMessage("この教材には練習問題が無い。"); return; }
            tabs.Select(on);
            if (on) exercises.EnsureStarted();
            Refresh();
        }

        public void StartExercise(string kindId, int seed) => exercises.Start(kindId, seed);

        public void CheckAnswer() => exercises.Check();

        /// <summary>数の答えを直接入れる（テスト用）。null は「到達できない」。</summary>
        public void SetNumberAnswer(int? value)
        {
            if (value.HasValue) exercises.SetNumber(value.Value);
            else exercises.SetNoNumber(true);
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
            if (ExerciseMode) exercises.Refresh();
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

        public void Dispose()
        {
            if (Graph != null) UnityEngine.Object.Destroy(Graph.gameObject);
            Graph = null;
        }
    }
}
