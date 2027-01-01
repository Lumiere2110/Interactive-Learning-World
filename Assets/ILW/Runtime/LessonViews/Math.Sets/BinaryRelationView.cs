using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.Learning.Core.ModelExplanation;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.LearningUI.ModelExplanation;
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
    public sealed class BinaryRelationView : ILessonView, IPilotLessonView, IModelExplanationProvider
    {
        private static readonly Color CellOn = new Color(0.25f, 0.48f, 0.85f);
        private static readonly Color CellOff = new Color(0.14f, 0.18f, 0.24f);
        private static readonly Color CellViolation = new Color(0.85f, 0.22f, 0.20f);
        private static readonly Color CellMissing = new Color(0.45f, 0.12f, 0.12f);
        private static readonly Color CellAdded = new Color(0.22f, 0.65f, 0.35f);
        private static readonly Color CellNew = new Color(0.85f, 0.68f, 0.15f);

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
        private Text arrowLegend;
        private Text diffBanner;
        private GameObject hasseSubsetPanel;
        private Transform hasseSubsetButtonsRow;
        private Text hasseBoundsText;
        private readonly HashSet<int> hasseSubset = new HashSet<int>();
        private readonly Dictionary<int, Button> hasseSubsetButtons = new Dictionary<int, Button>();
        private HasseSubsetResult lastHasseSubset;
        private BinaryRelation previousRelation;
        private string lastDiffText = "操作前 → 操作後：行列のマスを押すと差分を表示します。";
        private Text info;
        private Text caption;

        // タブと練習問題（共通部品）
        private LessonTabs tabs;
        private ExercisePanel exercises;

        public RelationViewState State { get; } = new RelationViewState();
        public BinaryRelationResult Result { get; private set; }
        public GraphView Graph { get; private set; }
        public RelationGraph CurrentGraph { get; private set; }
        public string InfoText => UiKit.Plain(info);
        public string CaptionText => UiKit.Plain(caption);
        public string ArrowLegendText => UiKit.Plain(arrowLegend);
        public string DiffBannerText => UiKit.Plain(diffBanner);
        public string HasseBoundsText => UiKit.Plain(hasseBoundsText);
        public HasseSubsetResult CurrentHasseSubset => lastHasseSubset;
        /// <summary>関係行列のマス（テスト用）。</summary>
        public Button Cell(int row, int column) => cells[row, column];
        public int MatrixSize => cells?.GetLength(0) ?? 0;

        public bool ExerciseMode => tabs != null && tabs.ExerciseSelected;
        public ExercisePanel Exercises => exercises;
        public IExercise CurrentExercise => exercises?.Current;
        public GradeResult LastGrade => exercises?.LastGrade;
        public string PromptText => exercises.PromptText;
        public string FeedbackText => exercises.FeedbackText;
        public string ScoreText => exercises.ScoreText;
        public IReadOnlyCollection<string> SelectedChoices => exercises.Selected;
        /// <summary>解答の関係行列（複製）。</summary>
        public bool[,] AnswerMatrix => exercises.Marks;
        public Button ExerciseCell(int row, int column) => exercises.Cell(row, column);

        public IPilotCheckpointAdapter CreatePilotAdapter() =>
            new GuidedRelationAdapter(GuidedRelationContent.Parse(context.Definition.GuidedLearning));

        // ---------------- モデル解説モード（IModelExplanationProvider） ----------------

        public string ExplanationTitle => "集合と二項関係";

        public IReadOnlyList<ModelExplanationScene> CreateExplanationScenes() =>
            RelationExplanationCatalog.CreateScenes();

        public void RenderExplanationModel(RectTransform stage, ModelExplanationScene scene, float progress, bool compact) =>
            RelationExplanationRenderer.Render(stage, scene, progress, compact);

        public void OpenSimulatorFromExplanation(ModelExplanationScene scene)
        {
            if (scene == null || context == null) return;
            SetExerciseMode(false);
            if (!string.IsNullOrEmpty(scene.SimulatorPreset) && scene.SimulatorPreset != "custom")
            {
                if (scene.SimulatorPreset == RelationPresets.Divides && Result != null && Result.Set.Size < 6)
                    context.Change(BinaryRelationLesson.SizeParameter, ParameterValue.Integer(6));
                context.Change(BinaryRelationLesson.PresetParameter, ParameterValue.Choice(scene.SimulatorPreset));
            }
            if (!string.IsNullOrEmpty(scene.SimulatorMode) &&
                Enum.TryParse<RelationViewMode>(scene.SimulatorMode, out var mode))
            {
                State.Mode = mode;
                if (mode == RelationViewMode.Closure)
                {
                    State.Closure = ClosureKind.Transitive;
                    State.Step = 0;
                }
                else if (mode == RelationViewMode.Hasse)
                {
                    hasseSubset.Clear();
                    if (Result != null && Result.Set.Size >= 3) { hasseSubset.Add(1); hasseSubset.Add(2); }
                }
                Refresh();
            }
        }

        public void Build(LessonViewContext ctx)
        {
            context = ctx ?? throw new ArgumentNullException(nameof(ctx));
            var assessable = ctx.Session.Feature<IAssessable>();
            var def = ctx.Definition;

            tabs = LessonTabs.Build(ctx.Right, assessable != null, SetExerciseMode);
            tabs.Observe(ctx.Left, () => BuildLeft(ctx.Left, def));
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
            UiKit.Heading(left, ParamLabel(def, BinaryRelationLesson.SizeParameter));
            var sizeRow = UiKit.Row(left, "SizeRow", 44);
            UiKit.Button(sizeRow, "SizeMinus", "−", () => ChangeSize(-1), 28).gameObject.AddComponent<LayoutElement>().preferredWidth = 60;
            sizeText = UiKit.Label(sizeRow, "SizeText", "", 22, UiKit.TextColor, TextAnchor.MiddleCenter);
            sizeText.gameObject.AddComponent<LayoutElement>().preferredWidth = 380;
            UiKit.Button(sizeRow, "SizePlus", "+", () => ChangeSize(+1), 28).gameObject.AddComponent<LayoutElement>().preferredWidth = 60;

            UiKit.Heading(left, ParamLabel(def, BinaryRelationLesson.PresetParameter));
            // スマホは 1 列（長い名前の文字が縮みすぎないように）
            var presetColumns = UiKit.Pick(2, 1);
            var presets = UiKit.Grid(left, "Presets", UiKit.SmallScreen ? new Vector2(UiKit.SmallPaneContent, 34) : new Vector2(258, 34), presetColumns);
            def.Parameters.TryGetValue(BinaryRelationLesson.PresetParameter, out var presetText);
            foreach (var id in RelationPresets.AllChoices)
            {
                var label = presetText != null && presetText.ChoiceLabels.TryGetValue(id, out var l) ? l : id;
                var captured = id;
                presetButtons[id] = UiKit.Button(presets.transform, "Preset_" + id, label,
                    () => context.Change(BinaryRelationLesson.PresetParameter, ParameterValue.Choice(captured)), 18);
            }
            Fit(presets, (RelationPresets.AllChoices.Count + presetColumns - 1) / presetColumns, 34);

            UiKit.Heading(left, ParamLabel(def, BinaryRelationLesson.RelationParameter) + "（a 行 b 列のマス ＝ 対 (a, b)）");
            diffBanner = UiKit.Label(left, "DiffBanner", lastDiffText, 16, new Color(0.95f, 0.80f, 0.30f));
            diffBanner.supportRichText = false;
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

            arrowLegend = UiKit.Label(right, "ArrowLegend", "矢印の意味：a → b は「a から b への関係 (a,b) ∈ R」", 16, new Color(0.75f, 0.90f, 1f));
            arrowLegend.supportRichText = false;

            var hasseBox = UiKit.CreatePanel("HasseSubsetPanel", right, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.11f, 0.16f, 0.25f, 0.95f));
            hasseSubsetPanel = hasseBox.gameObject;
            UiKit.MakeColumn(hasseBox.rectTransform, 4f, 8);
            var hHead = UiKit.Label(hasseBox.transform, "HasseSubsetHeading",
                "部分集合 S を選択（上界・下界・上限・下限・最大・最小・比較不能を表示）", 15, new Color(0.96f, 0.82f, 0.32f));
            hHead.supportRichText = false;
            hasseSubsetButtonsRow = UiKit.Row(hasseBox.transform, "HasseSubsetButtons", 34);
            var hQuick = UiKit.Row(hasseBox.transform, "HasseSubsetQuick", 30);
            UiKit.Button(hQuick, "HasseSubExample", "例：{2, 3} を選択", () =>
            {
                hasseSubset.Clear();
                if (Result != null && Result.Set.Size >= 3) { hasseSubset.Add(1); hasseSubset.Add(2); }
                Refresh();
            }, 14);
            UiKit.Button(hQuick, "HasseSubClear", "選択解除", () => { hasseSubset.Clear(); Refresh(); }, 14);
            hasseBoundsText = UiKit.Label(hasseBox.transform, "HasseBoundsText", "", 15, UiKit.TextColor);
            hasseBoundsText.supportRichText = false;
            hasseSubsetPanel.SetActive(false);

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

        // ---------------- 練習問題（共通部品に、この教材の表と図の描き方を渡す） ----------------

        private ExerciseHooks ExerciseHooks() => new ExerciseHooks
        {
            MatrixLabels = e => ((RelationExerciseData)e.Data).Set.Labels,
            MatrixCorner = e => e.Format == AnswerFormat.Matrix ? "答" : "R",
            MatrixHeading = e =>
                e.KindId == RelationExercises.Hasse ? "解答：≤ の関係行列（マスを押して 0／1）"
                : e.KindId == RelationExercises.Equivalence ? "解答：加えたあとの関係行列（マスを押して 0／1）"
                : "問題の関係 R の関係行列",
            Legend = e =>
                e.KindId == RelationExercises.Hasse ? "図：ハッセ図。下にあるほど小さい。線は「間に何も挟まない上下関係」だけ"
                : e.KindId == RelationExercises.Equivalence ? "図と表：白＝もとの R の対／緑＝加えた対／赤い点線＝消してしまったもとの対"
                : "図：問題の関係 R の矢印の図",
            PaintCell = (e, marks, cell, a, b) =>
            {
                // ハッセ図の問題は答えを見せないよう、もとの関係と比べた色は付けない
                var original = e.KindId == RelationExercises.Hasse ? null : ((RelationExerciseData)e.Data).Relation;
                var on = marks[a, b];
                var style = EdgeStyle.Normal;
                if (original != null && on && !original.Contains(a, b)) style = EdgeStyle.Added;
                if (original != null && !on && original.Contains(a, b)) style = EdgeStyle.Missing;
                PaintCell(cell, on, style);
            },
            Draw = (e, marks) =>
            {
                var data = (RelationExerciseData)e.Data;
                if (e.KindId == RelationExercises.Hasse) CurrentGraph = RelationGraphMapper.Hasse(data.Order, data.Set);
                else if (e.KindId == RelationExercises.Equivalence)
                    CurrentGraph = RelationGraphMapper.Answer(BinaryRelation.FromPredicate(data.Set, (a, b) => marks[a, b]), data.Relation);
                else CurrentGraph = RelationGraphMapper.Answer(data.Relation, data.Relation);
                Graph.Show(CurrentGraph.Model);
            },
            // 演出：正解なら頂点が跳ね、不正解なら図が揺れる（採点結果を見せるだけ）
            Graded = g => { if (g.Correct) Graph.PlayCorrect(); else Graph.PlayWrong(); },
        };

        public void SetExerciseMode(bool on)
        {
            StopPlaying();
            if (on && exercises == null)
            {
                context.ShowMessage("この教材には練習問題が無い。");
                return;
            }
            tabs.Select(on);
            if (on) exercises.EnsureStarted();
            Refresh();
        }

        /// <summary>問題を出す（同じ種類・同じ種なら同じ問題）。</summary>
        public void StartExercise(string kindId, int seed) => exercises.Start(kindId, seed);

        /// <summary>答え合わせ（採点は問題が行う）。</summary>
        public void CheckAnswer() => exercises.Check();

        // ---------------- 描画 ----------------

        public void ToggleHasseSubsetElement(int index)
        {
            if (Result == null || index < 0 || index >= Result.Set.Size) return;
            if (!hasseSubset.Add(index)) hasseSubset.Remove(index);
            Refresh();
        }

        private void RebuildHasseSubsetButtons(Universe set)
        {
            if (hasseSubsetButtonsRow == null) return;
            for (var i = hasseSubsetButtonsRow.childCount - 1; i >= 0; i--)
            {
                var c = hasseSubsetButtonsRow.GetChild(i).gameObject;
                c.SetActive(false);
                UnityEngine.Object.Destroy(c);
            }
            hasseSubsetButtons.Clear();
            hasseSubset.RemoveWhere(idx => idx >= set.Size);
            for (var i = 0; i < set.Size; i++)
            {
                int elem = i;
                hasseSubsetButtons[elem] = UiKit.Button(hasseSubsetButtonsRow, "HasseSub_" + elem, set.LabelOf(elem),
                    () => ToggleHasseSubsetElement(elem), 16);
            }
        }

        public void Render(LessonSnapshot s)
        {
            snapshot = s ?? throw new ArgumentNullException(nameof(s));
            StopPlaying(); // 関係が変わったらステップの自動再生は止める（別の関係のステップになるため）
            var r = s.ResultAs<BinaryRelationResult>();
            UpdateDiffText(previousRelation, r.Relation);
            previousRelation = r.Relation;
            var sizeChanged = Result == null || Result.Set.Size != r.Set.Size;
            Result = r;
            if (sizeChanged)
            {
                cells = BuildMatrix(matrixGrid, r.Set, "R", "Cell_", ToggleCell);
                RebuildHasseSubsetButtons(r.Set);
                if (State.Step.HasValue && State.Step >= r.TransitiveSteps.Count) State.Step = null;
            }
            Refresh();
        }

        private void UpdateDiffText(BinaryRelation before, BinaryRelation after)
        {
            if (before == null) { lastDiffText = "操作前 → 操作後：初期状態（行列のマスを押すと差分を表示）"; return; }
            if (before.Size != after.Size)
            {
                lastDiffText = "操作前 → 操作後：要素数 n を " + before.Size + " → " + after.Size + " に変更";
                return;
            }
            var added = after.Pairs.Where(p => !before.Contains(p)).Select(p => GuidedRelationVisuals.PairText(after.Carrier, p)).ToList();
            var removed = before.Pairs.Where(p => !after.Contains(p)).Select(p => GuidedRelationVisuals.PairText(after.Carrier, p)).ToList();
            if (added.Count == 0 && removed.Count == 0) lastDiffText = "操作前 → 操作後：変更なし";
            else
            {
                var parts = new List<string>();
                if (added.Count > 0) parts.Add("追加 +" + string.Join(" ", added.Take(4)) + (added.Count > 4 ? " ..." : ""));
                if (removed.Count > 0) parts.Add("削除 -" + string.Join(" ", removed.Take(4)) + (removed.Count > 4 ? " ..." : ""));
                lastDiffText = "操作前 → 操作後：" + string.Join(" ／ ", parts);
            }
        }

        private void Refresh()
        {
            if (ExerciseMode) exercises.Refresh();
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
            if (diffBanner != null) UiKit.SetWrapped(diffBanner, lastDiffText);
            if (arrowLegend != null)
            {
                string legend = State.Mode == RelationViewMode.Hasse
                    ? "ハッセ図の線：下から上へたどれるとき a ≤ b（上下にたどれない組は比較不能）"
                    : State.Mode == RelationViewMode.Equivalence
                        ? "矢印と島：反射・対称・推移を満たすと、同じ仲間が同値類の島にまとまる"
                        : "矢印の意味：a → b は「a から b への関係 (a,b) ∈ R」（行列の a 行 b 列＝1）";
                UiKit.SetWrapped(arrowLegend, legend);
            }

            bool showHasseSubset = State.Mode == RelationViewMode.Hasse && r.PartialOrder.IsPartialOrder;
            if (hasseSubsetPanel != null) hasseSubsetPanel.SetActive(showHasseSubset);

            if (showHasseSubset)
            {
                CurrentGraph = RelationGraphMapper.MapHasseWithSubset(r, hasseSubset, out lastHasseSubset);
                foreach (var kv in hasseSubsetButtons) UiKit.SetSelected(kv.Value, hasseSubset.Contains(kv.Key));
                if (hasseBoundsText != null) UiKit.SetWrapped(hasseBoundsText, FormatHasseBounds(r.Set, lastHasseSubset));
            }
            else
            {
                lastHasseSubset = null;
                CurrentGraph = RelationGraphMapper.Map(r, State);
            }
            Graph.Show(CurrentGraph.Model);
            UiKit.SetWrapped(caption, CurrentGraph.Caption);
            PaintMatrix(CurrentGraph.Model);
            UiKit.SetWrapped(info, Describe(r));
        }

        private static string FormatHasseBounds(Universe u, HasseSubsetResult res)
        {
            if (res == null) return "";
            if (res.Subset.Count == 0)
            {
                string allInc = res.AllIncomparablePairs.Count == 0
                    ? "なし（全順序：すべての2元が比較可能）"
                    : string.Join(" ", res.AllIncomparablePairs.Take(6).Select(p => GuidedRelationVisuals.PairText(u, p)))
                      + (res.AllIncomparablePairs.Count > 6 ? " ..." : "");
                return "上のボタンで部分集合 S の要素を選んでください。\n全体の比較不能な組：" + allInc;
            }
            string sup = res.Supremum.HasValue ? u.LabelOf(res.Supremum.Value) : "なし";
            string inf = res.Infimum.HasValue ? u.LabelOf(res.Infimum.Value) : "なし";
            string max = res.Maximum.HasValue ? u.LabelOf(res.Maximum.Value) : "なし";
            string min = res.Minimum.HasValue ? u.LabelOf(res.Minimum.Value) : "なし";
            string incInS = res.IncomparablePairsInSubset.Count == 0
                ? "なし（S 内はすべて比較可能）"
                : string.Join(" ", res.IncomparablePairsInSubset.Select(p => GuidedRelationVisuals.PairText(u, p)));
            string incOut = res.IncomparableToAllInSubset.Count == 0 ? "なし" : res.IncomparableToAllInSubset.ToString();
            return "選択 S = " + res.Subset +
                   "\n上界：" + res.UpperBounds + "　／　上限 (sup)：" + sup +
                   "\n下界：" + res.LowerBounds + "　／　下限 (inf)：" + inf +
                   "\nS の最大元：" + max + "（極大元：" + res.MaximalInSubset + "）" +
                   "\nS の最小元：" + min + "（極小元：" + res.MinimalInSubset + "）" +
                   "\n比較不能な組 (S 内)：" + incInS + "　／　S と比較不能な元：" + incOut;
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
                        if (GuidedRelationAssessment.Properties.Contains(State.Focus.Value))
                        {
                            var f = GuidedRelationVisuals.BuildPropertyFrame(r, State.Focus.Value);
                            sb.AppendLine("具体的な対の理由：" + f.Detail);
                        }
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
                        var paths = GuidedRelationVisuals.ExtractWarshallPaths(r, State.Step.Value);
                        if (paths.Count > 0)
                            sb.AppendLine("追加の原因となった 2 ホップ経路：" + string.Join(" ／ ", paths.Select(p => p.Format(r.Set))));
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

        private static string ParamLabel(LessonDefinition def, string id) =>
            def.Parameters.TryGetValue(id, out var t) ? t.Label : id;

        public void Dispose()
        {
            if (Graph != null) UnityEngine.Object.Destroy(Graph.gameObject);
            Graph = null;
        }
    }
}
