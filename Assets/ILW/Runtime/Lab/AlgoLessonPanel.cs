using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ILW.Algo.Core;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
using ILW.LearningUI;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.Lab.Runtime
{
    /// <summary>
    /// ALGORITHM LAB の教材画面（設計書 §7.4）：5 段階のタブ（理論・アニメーション・操作実験・プログラミング・理解度テスト）。
    /// 計算はしない：アルゴリズムエンジンの記録（Trace）を再生（TracePlayer）し、3D 装置・2D の表・コードの行・数値・説明の文に出すだけ。
    /// ボタンには名前を付ける（テストと自動撮影は名前で押す）。
    /// </summary>
    public sealed class AlgoLessonPanel : MonoBehaviour
    {
        public enum Tab { Theory, Animation, Experiment, Code, Quiz }

        public const float LeftWidth = 560f;
        public const float RightWidth = 560f;

        private static readonly string[] TabTitles = { "STEP 1 理論", "STEP 2 アニメーション", "STEP 3 操作実験", "STEP 4 プログラミング", "STEP 5 理解度テスト" };

        private Canvas canvas;
        private Text title, summary;
        private RectTransform left, right, controls;
        private readonly List<Button> tabButtons = new List<Button>();
        private Text speedText;
        private Button playToggle;

        private AlgorithmContent content;
        private Func<string, CCode> loadCode;
        private IExerciseProgress progress;
        private Transform stage;

        // 動的に書き換える表示
        private Text narration, counters, variables, dataLine, resultLine, lineNote, quizResult, quizScore;
        private readonly List<Text> cells = new List<Text>();
        private readonly List<Image> cellBacks = new List<Image>();
        private readonly List<Image> codeBacks = new List<Image>();
        private readonly Dictionary<string, Button> variantButtons = new Dictionary<string, Button>();
        private int selectedLine = -1;

        public event Action CloseRequested;

        public bool IsOpen => canvas != null && canvas.enabled;
        public Tab CurrentTab { get; private set; }
        public TracePlayer Player { get; private set; }
        public ArrayDevice Device { get; private set; }
        /// <summary>この教材のアルゴリズム（エンジンの一覧から）。</summary>
        public IArrayAlgorithm Algorithm { get; private set; }
        /// <summary>今の書き方（変種）の ID。</summary>
        public string Variant { get; private set; }
        /// <summary>操作実験の入力（STEP 3・4 で使う）。</summary>
        public int[] ExperimentInput { get; private set; }
        public InputKind ExperimentKind { get; private set; } = InputKind.Random;
        public ulong Seed { get; private set; } = 1;
        public int ExampleIndex { get; private set; }
        public int SelectedCell { get; private set; }
        /// <summary>探す値 x（探索の教材だけ使う）。</summary>
        public int Target { get; private set; }
        public AlgorithmContent Content => content;
        public string Title => title.text;
        public string NarrationText => narration != null ? narration.text : "";
        public string CountersText => counters != null ? counters.text : "";
        public string VariablesText => variables != null ? variables.text : "";
        public string LineNoteText => lineNote != null ? lineNote.text : "";
        /// <summary>コード表示で光らせている行（表示の行番号、0 から。無ければ -1）。</summary>
        public int HighlightedLine { get; private set; } = -1;
        public CCode CurrentCode { get; private set; }
        public string QuizKind { get; private set; } = QuizKinds.Predict;
        public QuizQuestion Question { get; private set; }
        public QuizGrade LastGrade { get; private set; }
        public string QuizResultText => quizResult != null ? quizResult.text : "";
        private readonly Dictionary<string, int> quizNumbers = new Dictionary<string, int>();

        public static AlgoLessonPanel Create()
        {
            var canvas = UiKit.CreateCanvas("AlgoLessonPanel", 20);
            var p = canvas.gameObject.AddComponent<AlgoLessonPanel>();
            p.canvas = canvas;
            p.Build();
            canvas.enabled = false;
            return p;
        }

        public Button FindButton(string name)
        {
            foreach (var b in canvas.GetComponentsInChildren<Button>(false))
                if (b.name == name) return b;
            return null;
        }

        // ---------------------------------------------------------------- 枠

        private void Build()
        {
            var t = canvas.transform;
            var top = UiKit.CreatePanel("TopBar", t, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -92), Vector2.zero, UiKit.PanelColor).transform;
            UiKit.CreatePanel("Accent", top, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 4), UiKit.AccentColor);
            title = UiKit.CreateText("Title", top, "", 38, UiKit.TextColor, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(0.3f, 1), new Vector2(28, 8), new Vector2(-12, -8));
            summary = UiKit.CreateText("Summary", top, "", 20, UiKit.SubTextColor, TextAnchor.MiddleLeft, new Vector2(0.3f, 0), new Vector2(1, 1), new Vector2(0, 8), new Vector2(-200, -8));
            var close = UiKit.Button(top, "CloseButton", "閉じる [Esc]", () => CloseRequested?.Invoke());
            var crt = (RectTransform)close.transform;
            crt.anchorMin = new Vector2(1, 0); crt.anchorMax = new Vector2(1, 1);
            crt.offsetMin = new Vector2(-180, 20); crt.offsetMax = new Vector2(-24, -20);

            // 5 段階のタブ
            var tabs = UiKit.CreateRect("Tabs", t, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -150), new Vector2(-16, -100));
            var row = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 8; row.childControlWidth = true; row.childControlHeight = true; row.childForceExpandWidth = true; row.childForceExpandHeight = true;
            for (var i = 0; i < TabTitles.Length; i++)
            {
                var tab = (Tab)i;
                tabButtons.Add(UiKit.Button(tabs, "Tab_" + tab, TabTitles[i], () => SelectTab(tab), 24));
            }

            left = UiKit.CreatePanel("LeftColumn", t, new Vector2(0, 0), new Vector2(0, 1), new Vector2(16, 76), new Vector2(16 + LeftWidth, -162), UiKit.PanelColor).rectTransform;
            UiKit.MakeColumn(left, 8f, 16);
            right = UiKit.CreatePanel("RightColumn", t, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-16 - RightWidth, 76), new Vector2(-16, -162), UiKit.PanelColor).rectTransform;
            UiKit.MakeColumn(right, 8f, 16);

            // 再生の操作（STEP 2〜4 で共通。画面の下の中央）
            controls = UiKit.CreatePanel("Playback", t, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-380, 8), new Vector2(380, 68), UiKit.PanelColor).rectTransform;
            var c = controls.gameObject.AddComponent<HorizontalLayoutGroup>();
            c.spacing = 6; c.padding = new RectOffset(8, 8, 6, 6); c.childControlWidth = true; c.childControlHeight = true; c.childForceExpandWidth = true; c.childForceExpandHeight = true;
            UiKit.Button(controls, "Play_Reset", "リセット", () => Player.Reset(), 20);
            UiKit.Button(controls, "Play_Back", "◀ 1 歩戻る", () => { Player.Pause(); Player.StepBack(); }, 20);
            playToggle = UiKit.Button(controls, "Play_Toggle", "再生", TogglePlay, 20);
            UiKit.Button(controls, "Play_Step", "1 歩進む ▶", () => { Player.Pause(); Player.StepForward(); }, 20);
            UiKit.Button(controls, "Play_Slower", "遅く", () => SetSpeed(Player.Speed / 2f), 20);
            speedText = UiKit.CreateText("Speed", controls, "", 20, UiKit.TextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.Button(controls, "Play_Faster", "速く", () => SetSpeed(Player.Speed * 2f), 20);
        }

        // ---------------------------------------------------------------- 開く・閉じる

        /// <summary>教材を開く。stage は 3D 表示の場所（その上に整列装置を置く）。</summary>
        public void Open(AlgorithmContent algorithm, Func<string, CCode> codeLoader, Transform stageRoot, IExerciseProgress exerciseProgress)
        {
            content = algorithm ?? throw new ArgumentNullException(nameof(algorithm));
            loadCode = codeLoader ?? throw new ArgumentNullException(nameof(codeLoader));
            stage = stageRoot;
            progress = exerciseProgress;
            title.text = content.Title;
            summary.text = content.Summary.Replace(' ', ' ');
            Device = ArrayDevice.Create(stage);
            // 装置の上には短い名前（C の変数名）だけを出す。何を表すかは「装置の見方」に書く（長い名前は隣の棒に重なるため）
            Device.PointerLabel = name => name;
            Device.RangeLabel = (lo, hi) => content.Texts.ContainsKey("range_label")
                ? content.Text("range_label", new Dictionary<string, string> { ["lo"] = lo.ToString(), ["hi"] = hi.ToString() }) : "範囲";
            Algorithm = AlgorithmCatalog.Get(content.Id);
            Variant = Algorithm.VariantIds[0];
            Device.ShowUnfixed = !Algorithm.ReturnsValue && !Algorithm.UsesRange && content.Room == "sorting";
            ExampleIndex = 0;
            Seed = 1;
            ExperimentKind = Algorithm.NeedsSortedInput ? InputKind.Sorted : InputKind.Random;
            ExperimentInput = MakeInput(ExperimentKind, content.DefaultSize, Seed);
            Target = ExampleTarget(0);
            Player = new TracePlayer(Run(content.Theory.Examples[0]));
            Player.Moved += OnMoved;
            quizNumbers.Clear();
            canvas.enabled = true;
            SelectTab(Tab.Theory);
        }

        public void Close()
        {
            if (Player != null) Player.Moved -= OnMoved;
            Player = null;
            if (Device != null) Destroy(Device.gameObject);
            Device = null;
            Clear(left);
            Clear(right);
            canvas.enabled = false;
        }

        private Trace Run(IReadOnlyList<int> input) => Algorithm.Run(input, Variant, Target);

        private int ExampleTarget(int index) => content.Theory.Targets != null ? content.Theory.Targets[index] : 0;

        /// <summary>例 index を装置に出す（探す値も例のもの）。</summary>
        private void LoadExample(int index)
        {
            ExampleIndex = index;
            Target = ExampleTarget(index);
            Load(content.Theory.Examples[index]);
        }

        /// <summary>実験の入力。整列済みが前提のアルゴリズムでは小さい順にする（前提を満たす入力だけを作る）。</summary>
        private int[] MakeInput(InputKind kind, int n, ulong seed)
        {
            var a = ArrayInputs.Make(kind, n, seed);
            return Algorithm.NeedsSortedInput ? a.OrderBy(v => v).ToArray() : a;
        }

        private static bool IsSorted(IReadOnlyList<int> a)
        {
            for (var k = 0; k + 1 < a.Count; k++) if (a[k] > a[k + 1]) return false;
            return true;
        }

        private void Load(IReadOnlyList<int> input)
        {
            Player.Load(Run(input));
            Device.Show(Player.Trace, 0, false);
            Refresh();
        }

        private void OnMoved(int from, int to)
        {
            Device.SwapSeconds = Mathf.Min(0.45f, Player.Interval * 0.8f);
            Device.Show(Player.Trace, to, to == from + 1);
            Refresh();
        }

        private void Update()
        {
            if (Player == null || !IsOpen) return;
            Player.Tick(Time.deltaTime); // メニューの間（時間が止まっている間）は進まない
            UiKit.SetButtonText(playToggle, Player.IsPlaying ? "一時停止" : "再生");
        }

        private void TogglePlay()
        {
            if (Player.IsPlaying) Player.Pause();
            else Player.Play();
            UiKit.SetButtonText(playToggle, Player.IsPlaying ? "一時停止" : "再生");
        }

        private void SetSpeed(float s)
        {
            Player.SetSpeed(s);
            Refresh();
        }

        // ---------------------------------------------------------------- タブ

        public void SelectTab(Tab tab)
        {
            CurrentTab = tab;
            for (var i = 0; i < tabButtons.Count; i++) UiKit.SetSelected(tabButtons[i], i == (int)tab);
            Clear(left);
            Clear(right);
            cells.Clear();
            cellBacks.Clear();
            codeBacks.Clear();
            variantButtons.Clear();
            narration = counters = variables = dataLine = resultLine = lineNote = quizResult = quizScore = null;
            Player.Pause();
            controls.gameObject.SetActive(tab == Tab.Animation || tab == Tab.Experiment || tab == Tab.Code);
            switch (tab)
            {
                case Tab.Theory: BuildTheory(); LoadExample(ExampleIndex); break;
                case Tab.Animation: BuildAnimation(); LoadExample(ExampleIndex); break;
                case Tab.Experiment: BuildExperiment(); Load(ExperimentInput); break;
                case Tab.Code: BuildCode(); Load(ExperimentInput); break;
                case Tab.Quiz: BuildQuiz(); LoadExample(0); NewQuestion(); break;
            }
        }

        // ---------------------------------------------------------------- STEP 1 理論

        private void BuildTheory()
        {
            var th = content.Theory;
            var l = UiKit.ScrollColumn(left, "TheoryScroll");
            Section(l, "定義", th.Definition);
            Section(l, "使用目的", th.Purpose);
            Section(l, "基本原理", th.Principle);
            Section(l, "処理の流れ", string.Join("\n", th.Flow.Select((s, i) => (i + 1) + ". " + s)));
            Section(l, "前提条件", string.Join("\n", th.Preconditions.Select(s => "・" + s)));
            Section(l, "適用範囲", th.Scope);

            var r = UiKit.ScrollColumn(right, "TheoryScroll2");
            Section(r, "メリット", string.Join("\n", th.Pros.Select(s => "・" + s)));
            Section(r, "デメリット", string.Join("\n", th.Cons.Select(s => "・" + s)));
            foreach (var v in content.Variants)
            {
                var c = v.Complexity;
                Section(r, "計算量：" + v.Label,
                    "最良 " + c.Best + "　平均 " + c.Average + "　最悪 " + c.Worst + "\n" +
                    "追加の記憶領域 " + c.Space + (c.Stable.HasValue ? "　安定 " + (c.Stable.Value ? "はい" : "いいえ") : "") +
                    (c.InPlace.HasValue ? "　その場で並べ替える " + (c.InPlace.Value ? "はい" : "いいえ") : "") + "\n" +
                    "比較の回数：" + c.Comparisons + "\n交換の回数：" + c.Swaps + (string.IsNullOrEmpty(c.Notes) ? "" : "\n" + c.Notes));
            }
            // 具体例：パスごとの結果と回数は、その場でエンジンを動かして出す（手書きの数値を使わない）
            for (var e = 0; e < th.Examples.Count; e++) Section(r, "具体例 " + (e + 1), ExampleText(Algorithm, content, th.Examples[e], ExampleTarget(e)));
            var row = UiKit.Row(r, "ExampleButtons", 48);
            for (var e = 0; e < th.Examples.Count; e++)
            {
                var index = e;
                UiKit.Button(row, "Ex_" + e, "例 " + (e + 1) + " を装置に出す", () => LoadExample(index), 20);
            }
        }

        /// <summary>具体例の説明（最初の変種のパスごとの結果、すべての変種の回数）。数値はすべてエンジンの結果。</summary>
        public static string ExampleText(IArrayAlgorithm algorithm, AlgorithmContent content, IReadOnlyList<int> input, int target = 0)
        {
            var t = algorithm.Run(input, algorithm.VariantIds[0], target);
            var word = content.Text("pass_word", new Dictionary<string, string>());
            var lines = new List<string> { "入力：" + string.Join(", ", input) + (algorithm.UsesTarget ? "　探す値 x = " + target : "") };
            if (algorithm.ReturnsValue)
            {
                // 値を返すプログラム：返す値と、そのときの説明（数値はエンジンの結果）
                lines.Add("返す値：" + t.ReturnValue() + "（" + Narration.Describe(content, t, t.Length) + "）");
                lines.Add(CountText(t.Totals));
                return string.Join("\n", lines);
            }
            var ends = t.PassEnds();
            var start = 0;
            for (var m = 0; m < ends.Count; m++)
            {
                var s = t.StateAt(ends[m]);
                // この区切りの中で確定した位置
                var fixedHere = new List<string>();
                for (var k = start; k < ends[m]; k++)
                    if (t.Events[k].Kind == EventKind.Fix) fixedHere.Add("a[" + t.Events[k].A + "] = " + s[t.Events[k].A]);
                lines.Add((m + 1) + " 回目の" + word + "の後：" + string.Join(", ", s.Values) + (fixedHere.Count > 0 ? "（" + string.Join("、", fixedHere) + " が確定）" : ""));
                start = ends[m];
            }
            foreach (var v in algorithm.VariantIds)
            {
                var r = algorithm.Run(input, v, target);
                lines.Add((algorithm.VariantIds.Count > 1 ? content.Variant(v).Label + "：" : "") + CountText(r.Totals) +
                          "（" + word + " " + r.Events.Count(x => x.Kind == EventKind.Pass) + " 回）");
            }
            return string.Join("\n", lines);
        }

        private static void Section(Transform parent, string heading, string body)
        {
            UiKit.Heading(parent, heading);
            var t = UiKit.Label(parent, "Body", "", 21, UiKit.TextColor);
            UiKit.SetWrapped(t, body);
        }

        // ---------------------------------------------------------------- STEP 2 アニメーション

        private void BuildAnimation()
        {
            UiKit.Heading(left, "例と書き方");
            var ex = UiKit.Row(left, "Examples", 46);
            for (var e = 0; e < content.Theory.Examples.Count; e++)
            {
                var index = e;
                UiKit.Button(ex, "Ex_" + e, "例 " + (e + 1) + "：" + string.Join(", ", content.Theory.Examples[e]), () =>
                {
                    LoadExample(index);
                }, 18);
            }
            VariantRow(left, () => LoadExample(ExampleIndex));
            Legend(left);
            Table(left);
            InfoColumn(right, false);
        }

        private void VariantRow(Transform parent, Action reload)
        {
            if (Algorithm.VariantIds.Count == 1)
            {
                UiKit.Label(parent, "VariantName", "書き方：" + content.Variant(Variant).Label, 18, UiKit.SubTextColor);
                return;
            }
            var row = UiKit.Row(parent, "Variants", 46);
            foreach (var v in Algorithm.VariantIds)
            {
                var variant = v;
                var b = UiKit.Button(row, "Var_" + v, content.Variant(v).Label, () =>
                {
                    Variant = variant;
                    foreach (var kv in variantButtons) UiKit.SetSelected(kv.Value, kv.Key == Variant);
                    reload();
                }, 17);
                variantButtons[v] = b;
                UiKit.SetSelected(b, v == Variant);
            }
        }

        private void Legend(Transform parent)
        {
            UiKit.Heading(parent, "装置の見方");
            UiKit.Label(parent, "Legend",
                "<color=#FAD14D>■ 黄色・少し浮く・上に▼</color>：今比べている 2 つ\n" +
                "<color=#FA8C40>■ 橙色（入れ替えは弧を描いて動く）</color>：今入れ替えた 2 つ・今書き込んだ位置\n" +
                "<color=#59CC80>■ 緑・台座も緑</color>：確定した位置\n" +
                (Algorithm.UsesRange ? "<color=#8CC7FF>■ 床の青い帯</color>：帯の下に書いた範囲（探す範囲など）\n"
                    : Device.ShowUnfixed ? "<color=#8CC7FF>■ 床の青い帯</color>：まだ確定していない範囲\n" : "") +
                string.Concat(Algorithm.PointerNames.Select(p => "<color=#B885F2>■ 紫・棒の上に「" + p + "」</color>：" + content.Texts["pointer_" + p] + "\n")) +
                "棒の高さと上の数字が値、下の数字が位置（添字）。", 19, UiKit.TextColor);
        }

        /// <summary>2D の表（同じ記録を、3D とは別の形で表す）。</summary>
        private void Table(Transform parent)
        {
            UiKit.Heading(parent, "現在のデータ（2D の表）");
            var grid = UiKit.Grid(parent, "Table", new Vector2(58, 58), 8, 4);
            UiKit.Height(grid, 2 * 62f);
            for (var i = 0; i < content.MaxSize; i++)
            {
                var cell = UiKit.CreatePanel("Cell" + i, grid.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UiKit.ButtonColor);
                var t = UiKit.CreateText("Text", cell.transform, "", 18, UiKit.TextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                cellBacks.Add(cell);
                cells.Add(t);
            }
        }

        private void InfoColumn(Transform parent, bool experiment)
        {
            UiKit.Heading(parent, "今の処理");
            narration = UiKit.Label(parent, "Narration", "", 24, UiKit.TextColor);
            UiKit.Heading(parent, "回数");
            counters = UiKit.Label(parent, "Counters", "", 22, UiKit.TextColor);
            UiKit.Heading(parent, "変数");
            variables = UiKit.Label(parent, "Variables", "", 22, UiKit.TextColor);
            UiKit.Heading(parent, "データ");
            dataLine = UiKit.Label(parent, "Data", "", 20, UiKit.SubTextColor);
            if (experiment)
            {
                UiKit.Heading(parent, "結果と計算量");
                resultLine = UiKit.Label(parent, "Result", "", 20, UiKit.TextColor);
            }
        }

        // ---------------------------------------------------------------- STEP 3 操作実験

        private void BuildExperiment()
        {
            UiKit.Heading(left, "データの数");
            var size = UiKit.Row(left, "SizeRow", 46);
            UiKit.Button(size, "Size_Minus", "－", () => Resize(ExperimentInput.Length - 1), 24);
            UiKit.CreateText("SizeText", size, "", 22, UiKit.TextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.Button(size, "Size_Plus", "＋", () => Resize(ExperimentInput.Length + 1), 24);
            UiKit.Heading(left, "初期状態");
            var kinds = UiKit.Row(left, "Kinds", 44);
            foreach (InputKind k in Enum.GetValues(typeof(InputKind)))
            {
                if (Algorithm.NeedsSortedInput && k == InputKind.Reversed) continue; // 前提（小さい順）を満たさない
                var kind = k;
                UiKit.Button(kinds, "Init_" + k, ArrayInputs.Label(k) + (Algorithm.NeedsSortedInput && k != InputKind.Sorted ? "（並べて使う）" : ""),
                    () => { ExperimentKind = kind; Remake(); }, 18);
            }
            if (Algorithm.UsesTarget)
            {
                UiKit.Heading(left, "探す値 x");
                var tr = UiKit.Row(left, "TargetRow", 46);
                UiKit.Button(tr, "Target_Minus", "−1", () => SetTarget(Target - 1), 20);
                UiKit.CreateText("TargetText", tr, "", 22, UiKit.TextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                UiKit.Button(tr, "Target_Plus", "+1", () => SetTarget(Target + 1), 20);
                UiKit.Button(tr, "Target_Pick", "選んだ位置の値", () => { if (SelectedCell < ExperimentInput.Length) SetTarget(ExperimentInput[SelectedCell]); }, 18);
            }
            UiKit.Height(UiKit.Button(left, "Init_Reseed", "別の乱数で作り直す", () => { Seed++; Remake(); }, 20), 42);
            VariantRow(left, () => Load(ExperimentInput));
            UiKit.Heading(left, "データの変更（位置を選んで値を変える）");
            Table(left);
            for (var i = 0; i < cells.Count; i++)
            {
                var index = i;
                var b = cellBacks[i].gameObject.AddComponent<Button>();
                b.targetGraphic = cellBacks[i];
                b.name = "Cell_" + i;
                cellBacks[i].gameObject.name = "Cell_" + i;
                b.onClick.AddListener(() => { SelectedCell = index; Refresh(); });
            }
            var val = UiKit.Row(left, "ValueRow", 46);
            UiKit.Button(val, "Val_Minus10", "−10", () => Edit(-10), 20);
            UiKit.Button(val, "Val_Minus", "−1", () => Edit(-1), 20);
            UiKit.Button(val, "Val_Plus", "+1", () => Edit(1), 20);
            UiKit.Button(val, "Val_Plus10", "+10", () => Edit(10), 20);
            InfoColumn(right, true);
        }

        /// <summary>探す値を変える（0〜100）。変えたら最初から。</summary>
        public void SetTarget(int x)
        {
            Target = Mathf.Clamp(x, 0, ArrayInputs.MaxValue + 1);
            Load(ExperimentInput);
        }

        private void Remake()
        {
            ExperimentInput = MakeInput(ExperimentKind, ExperimentInput.Length, Seed);
            SelectedCell = Mathf.Min(SelectedCell, ExperimentInput.Length - 1);
            Load(ExperimentInput);
        }

        /// <summary>データの数を変える（教材データの範囲に収める。範囲外は理由を出して変えない）。</summary>
        public void Resize(int n)
        {
            if (n < content.MinSize || n > content.MaxSize)
            {
                if (resultLine != null) resultLine.text = "データの数は " + content.MinSize + "〜" + content.MaxSize + " 個（装置に並べられる数）。";
                return;
            }
            ExperimentInput = MakeInput(ExperimentKind, n, Seed);
            SelectedCell = Mathf.Min(SelectedCell, n - 1);
            Load(ExperimentInput);
        }

        /// <summary>選んだ位置の値を変える（1〜99 に収める）。変えたら最初から。</summary>
        public void Edit(int delta)
        {
            if (SelectedCell < 0 || SelectedCell >= ExperimentInput.Length) return;
            var a = ExperimentInput.ToArray();
            a[SelectedCell] = Mathf.Clamp(a[SelectedCell] + delta, ArrayInputs.MinValue, ArrayInputs.MaxValue);
            if (Algorithm.NeedsSortedInput && !IsSorted(a))
            {
                // 前提を崩す変更は受け付けない（黙って並べ替えない）
                if (resultLine != null)
                    resultLine.text = "この変更はできない：" + content.Title + "は小さい順に並んだ配列が前提。a[" + SelectedCell + "] を " + a[SelectedCell] +
                                      " にすると小さい順でなくなる（前提は「理論」の前提条件を参照）。";
                return;
            }
            ExperimentInput = a;
            Load(ExperimentInput);
        }

        // ---------------------------------------------------------------- STEP 4 プログラミング

        private void BuildCode()
        {
            VariantRow(left, () => { BuildCodeLines(); Load(ExperimentInput); });
            UiKit.Heading(left, "C言語のコード（今の処理の行が光る。行を押すと説明）");
            BuildCodeLines();
            UiKit.Heading(right, "行の説明");
            lineNote = UiKit.Label(right, "LineNote", "", 21, UiKit.TextColor);
            UiKit.Heading(right, "変数の値");
            variables = UiKit.Label(right, "Variables", "", 22, UiKit.TextColor);
            UiKit.Heading(right, "今の処理");
            narration = UiKit.Label(right, "Narration", "", 21, UiKit.TextColor);
            counters = UiKit.Label(right, "Counters", "", 20, UiKit.SubTextColor);
            UiKit.Heading(right, "変数の役割");
            UiKit.Label(right, "Roles", string.Join("\n", content.Variables.Select(kv => kv.Key + "：" + kv.Value)), 18, UiKit.SubTextColor);
        }

        private Transform codeBox;

        private void BuildCodeLines()
        {
            if (codeBox == null || !codeBox.gameObject.activeInHierarchy)
            {
                var box = UiKit.CreatePanel("Code", left, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.05f, 0.07f, 0.10f, 1f));
                box.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
                codeBox = box.transform;
                UiKit.MakeColumn((RectTransform)codeBox, 0f, 10);
            }
            Clear(codeBox);
            codeBacks.Clear();
            CurrentCode = loadCode(content.Variant(Variant).CodeFile);
            selectedLine = -1;
            for (var i = 0; i < CurrentCode.Lines.Count; i++)
            {
                var index = i;
                var line = CurrentCode.Lines[i];
                var b = UiKit.Button(codeBox, "Line_" + i, "", () => { selectedLine = index; Refresh(); }, 18);
                UiKit.Height(b, 30f);
                var t = b.GetComponentInChildren<Text>();
                t.alignment = TextAnchor.MiddleLeft;
                t.resizeTextForBestFit = false;
                t.fontSize = 18;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                // 行番号と、字下げを保った行（改行しない空白で字下げを残す）
                t.text = "<color=#7F8FA6>" + (i + 1).ToString("00", CultureInfo.InvariantCulture) + "</color>  " + line.Replace(' ', ' ');
                var img = (Image)b.targetGraphic;
                img.color = Color.clear;
                codeBacks.Add(img);
            }
        }

        // ---------------------------------------------------------------- STEP 5 理解度テスト

        private void BuildQuiz()
        {
            UiKit.Heading(left, "問題の種類");
            var grid = UiKit.Grid(left, "Kinds", new Vector2(258, 44), 2, 6);
            UiKit.Height(grid, 3 * 50f);
            foreach (var k in QuizKinds.All)
            {
                var kind = k;
                UiKit.Button(grid.transform, "QuizKind_" + k, QuizKinds.Title(k), () => { QuizKind = kind; NewQuestion(); }, 20);
            }
            UiKit.Heading(left, "問題");
            var scroll = UiKit.ScrollColumn(left, "QuestionScroll");
            questionText = UiKit.Label(scroll, "Question", "", 22, UiKit.TextColor);
            questionCode = UiKit.Label(scroll, "QuestionCode", "", 18, new Color(0.80f, 0.88f, 1f));
            UiKit.Heading(right, "選択肢");
            choiceColumn = UiKit.CreateRect("Choices", right, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.MakeColumn(choiceColumn, 8f);
            UiKit.Heading(right, "結果と解説");
            quizResult = UiKit.Label(right, "Result", "", 20, UiKit.TextColor);
            UiKit.Height(UiKit.Button(right, "Quiz_Next", "次の問題", () =>
            {
                quizNumbers[QuizKind] = (quizNumbers.TryGetValue(QuizKind, out var n) ? n : 0) + 1;
                NewQuestion();
            }, 22), 50);
            quizScore = UiKit.Label(right, "Score", "", 18, UiKit.SubTextColor);
        }

        private Text questionText, questionCode;
        private RectTransform choiceColumn;
        private bool answered;

        public void NewQuestion()
        {
            var number = quizNumbers.TryGetValue(QuizKind, out var n) ? n : 0;
            Question = AlgorithmQuiz.Make(Algorithm, QuizKind, number, content, loadCode);
            LastGrade = null;
            answered = false;
            foreach (var k in QuizKinds.All)
            {
                var b = FindButton("QuizKind_" + k);
                if (b != null) UiKit.SetSelected(b, k == QuizKind);
            }
            questionText.text = "【" + QuizKinds.Title(QuizKind) + "】\n" + Question.Prompt;
            // 問題のコード：行番号を付けて出す（先頭の説明のコメントは長く折り返すので省く。番号は元のコードの行番号のまま）
            questionCode.text = Question.Code == null ? "" :
                string.Join("\n", Question.Code.Select((l, i) => (l, i)).Where(x => !x.l.TrimStart().StartsWith("/*", StringComparison.Ordinal))
                    .Select(x => (x.i + 1).ToString("00", CultureInfo.InvariantCulture) + "  " + x.l.Replace(' ', ' ')));
            Clear(choiceColumn);
            foreach (var c in Question.Choices)
            {
                var choice = c;
                var b = UiKit.Button(choiceColumn, "Choice_" + c.Id, c.Text, () => Answer(choice.Id), 20);
                UiKit.Height(b, 56f);
            }
            quizResult.text = "選択肢を押すと答え合わせをする。";
            // 問題の配列を装置に出す（探す値を使う問題は、答えを先に見せないよう出さない）
            if (Question.Array != null && !Algorithm.UsesTarget) Load(Question.Array);
            RefreshScore();
        }

        /// <summary>答える（1 問につき最初の 1 回だけ成績に記録する）。</summary>
        public void Answer(string choiceId)
        {
            LastGrade = Question.Grade(choiceId);
            if (!answered) progress?.Record(QuizKind, LastGrade.Correct);
            answered = true;
            quizResult.text = (LastGrade.Correct ? "<color=#6FE08F>" : "<color=#FF8A7A>") + LastGrade.Summary + "</color>\n" + string.Join("\n", LastGrade.Details);
            foreach (var c in Question.Choices)
            {
                var b = FindButton("Choice_" + c.Id);
                if (b != null) UiKit.SetButtonColor(b, c.Correct ? new Color(0.20f, 0.50f, 0.30f) : c.Id == choiceId ? new Color(0.55f, 0.22f, 0.22f) : UiKit.ButtonColor);
            }
            RefreshScore();
        }

        private void RefreshScore()
        {
            if (quizScore == null) return;
            quizScore.text = progress == null ? "" : "成績：" + string.Join("　", QuizKinds.All.Select(k =>
            {
                var s = progress.Score(k);
                return QuizKinds.Title(k) + " " + s.Correct + "/" + s.Attempts;
            }));
        }

        // ---------------------------------------------------------------- 表示の更新

        private void Refresh()
        {
            if (Player == null) return;
            var t = Player.Trace;
            var k = Player.Position;
            var state = Player.State;
            var e = Player.LastEvent;
            if (speedText != null) speedText.text = "速さ " + Player.Speed.ToString("0.##", CultureInfo.InvariantCulture) + " 倍";
            var sizeText = left.GetComponentsInChildren<Text>().FirstOrDefault(x => x.name == "SizeText");
            if (sizeText != null) sizeText.text = ExperimentInput.Length + " 個";

            if (narration != null) narration.text = Narration.Describe(content, t, k);
            if (counters != null)
                counters.text = CountText(Player.Counters) + "　（処理 " + k + " / " + t.Length + "）";
            if (variables != null) variables.text = VariableText(e, state);
            if (dataLine != null)
                dataLine.text = "[" + string.Join(", ", state.Values) + "]" + (Algorithm.UsesTarget ? "　x = " + Target : "") +
                                (Device.ShowUnfixed ? "　確定：" + state.FixedFlags.Count(f => f) + " / " + state.Count : "");
            var targetText = left.GetComponentsInChildren<Text>().FirstOrDefault(x => x.name == "TargetText");
            if (targetText != null) targetText.text = "x = " + Target;
            if (resultLine != null) resultLine.text = ResultText(t, k);

            // 2D の表：役割の色と、選んだ位置の枠（同じ記録から作る）
            for (var i = 0; i < cells.Count; i++)
            {
                var inRange = i < state.Count;
                cellBacks[i].gameObject.SetActive(inRange);
                if (!inRange) continue;
                cells[i].text = "<size=13>a[" + i + "]</size>\n" + state[i];
                var role = Device.Count > i ? Device.RoleAt(i) : BarRole.Normal;
                var c = role == BarRole.Compared ? ArrayDevice.ComparedColor : role == BarRole.Swapped ? ArrayDevice.SwappedColor
                    : role == BarRole.Fixed ? ArrayDevice.FixedColor : role == BarRole.Pointed ? ArrayDevice.PointedColor : UiKit.ButtonColor;
                cellBacks[i].color = CurrentTab == Tab.Experiment && i == SelectedCell ? Color.Lerp(c, Color.white, 0.35f) : c;
                cells[i].color = role == BarRole.Normal ? UiKit.TextColor : new Color(0.08f, 0.08f, 0.1f);
            }

            // コード：今の処理の行を光らせる。説明は押した行、無ければ光っている行
            HighlightedLine = -1;
            if (CurrentCode != null && CurrentTab == Tab.Code)
            {
                var mark = e?.LineId != null ? CurrentCode.Mark(e.LineId) : null;
                HighlightedLine = mark?.Line ?? -1;
                for (var i = 0; i < codeBacks.Count; i++)
                    codeBacks[i].color = i == HighlightedLine ? new Color(0.55f, 0.45f, 0.10f, 0.9f) : i == selectedLine ? new Color(0.20f, 0.30f, 0.45f, 0.9f) : Color.clear;
                var noteLine = selectedLine >= 0 ? selectedLine : HighlightedLine;
                if (lineNote != null)
                {
                    var note = noteLine >= 0 ? content.NoteFor(CurrentCode.Lines[noteLine].Trim()) : null;
                    lineNote.text = noteLine < 0 ? "この処理（確定・終わり）は、コードの特定の行ではなく、繰り返しが進んだ結果を表す。"
                        : note == null ? "（かっこ・空行）" : "<b>" + (noteLine + 1) + " 行目【" + note.Kind + "】</b>\n" + note.Text;
                }
            }
        }

        /// <summary>変数の値（エンジンの記録した値と、その時点の配列）。比べた・入れ替えた 2 つの値も出す。</summary>
        private static string VariableText(AlgoEvent e, ArrayState state)
        {
            if (e == null || e.Vars.Count == 0) return "—（この処理では、表示する変数の値の変化は無い）";
            var parts = e.Vars.Select(kv => kv.Key + " = " + kv.Value).ToList();
            if ((e.Kind == EventKind.Compare || e.Kind == EventKind.Swap) && e.A >= 0 && e.B >= 0 && e.A < state.Count && e.B < state.Count)
                parts.Add("a[" + e.A + "] = " + state[e.A] + "、a[" + e.B + "] = " + state[e.B] + (e.Kind == EventKind.Swap ? "（入れ替えた後）" : ""));
            else if (e.Kind == EventKind.Compare && e.A >= 0 && e.A < state.Count)
                parts.Add("a[" + e.A + "] = " + state[e.A]);
            return string.Join("　", parts);
        }

        /// <summary>回数（書き込みは、書き込みのあるアルゴリズムだけ出す）。</summary>
        public static string CountText(Counters c) =>
            "比較 " + c.Comparisons + " 回・交換 " + c.Swaps + " 回" + (c.Writes > 0 ? "・書き込み " + c.Writes + " 回" : "");

        /// <summary>結果と、教材データの計算量の説明（回数はエンジンの記録）。</summary>
        private string ResultText(Trace t, int k)
        {
            var n = t.Initial.Count;
            var cx = content.Variant(Variant).Complexity;
            var word = content.Text("pass_word", new Dictionary<string, string>());
            var text = "n = " + n + "\n比較：" + cx.Comparisons + "\n交換：" + cx.Swaps;
            if (k >= t.Length)
                text += "\n<b>結果：" + (Algorithm.ReturnsValue ? "返す値 " + t.ReturnValue() + "・" : "") + CountText(t.Totals) + "</b>" +
                        (Algorithm.ReturnsValue ? "" : "（" + word + " " + t.Events.Count(x => x.Kind == EventKind.Pass) + " 回）");
            return text;
        }

        private static void Clear(Transform t)
        {
            for (var i = t.childCount - 1; i >= 0; i--)
            {
                var child = t.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }
    }
}
