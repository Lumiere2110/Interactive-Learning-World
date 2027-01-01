using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ILW.Algo.Core;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.Study;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.Lab.Runtime
{
    /// <summary>
    /// ALGORITHM LAB の教材画面（設計書 §7.4）：5 段階のタブ（理論・アニメーション・操作実験・プログラミング・理解度テスト）。
    /// 計算はしない：アルゴリズムエンジンの記録（Trace）を再生（TracePlayer）し、3D 装置・2D の表・コードの行・数値・説明の文に出すだけ。
    /// ボタンには名前を付ける（テストと自動撮影は名前で押す）。
    /// </summary>
    public sealed partial class AlgoLessonPanel : MonoBehaviour
    {
        public enum Tab { Theory, Animation, Experiment, Code, Quiz }

        public const float LeftWidth = 560f;
        public const float RightWidth = 560f;

        private static readonly string[] TabTitles = { "STEP 1 理論", "STEP 2 アニメーション", "STEP 3 操作実験", "STEP 4 プログラミング", "STEP 5 理解度テスト" };
        /// <summary>スマホのタブの名前（幅が狭いので短く）。</summary>
        private static readonly string[] SmallTabTitles = { "1 理論", "2 アニメーション", "3 操作実験", "4 プログラミング", "5 理解度テスト" };
        /// <summary>スマホの上の帯（題名とタブ）の高さ。</summary>
        public const float SmallTop = 106f;
        /// <summary>スマホの窓の下の帯（再生の操作）の高さ。</summary>
        public const float SmallBottom = 60f;

        private Canvas canvas;
        private Text title, summary;
        private RectTransform left, right, controls;
        private readonly List<Button> tabButtons = new List<Button>();
        private Text speedText;
        private Button playToggle;
        /// <summary>スマホの並べ方（PC では null）。</summary>
        public SmallLessonLayout Small { get; private set; }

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
        /// <summary>STEP 4 の「このコードを書き換えて試す」（教材の ID と変種。6e）。</summary>
        public event Action<string, string> TryCodeRequested;

        public bool IsOpen => canvas != null && (canvas.enabled || hidden);
        private bool hidden;
        private GuidedLessonCoordinator pilot;

        /// <summary>開いたまま隠す・また出す（コード実験室を上に開くとき。教材の状態はそのまま）。</summary>
        public void SetHidden(bool hide)
        {
            if (canvas == null || (!canvas.enabled && !hidden)) return;
            hidden = hide;
            canvas.enabled = !hide;
        }

        public bool Hidden => hidden;
        public Tab CurrentTab { get; private set; }
        public TracePlayer Player { get; private set; }
        public ArrayDevice Device { get; private set; }
        /// <summary>連結装置（ノードで作るデータ構造の書き方のときだけ出す）。</summary>
        public ChainDevice Chain { get; private set; }
        /// <summary>データ構造の教材なら、その操作の一覧などを持つエンジン（それ以外は null）。</summary>
        public IStructureAlgorithm Structure => Algorithm as IStructureAlgorithm;
        /// <summary>データ構造の操作実験で足した操作（実験の入力 ExperimentInput と同じ並び）。</summary>
        public IReadOnlyList<int> Ops => ExperimentInput;
        /// <summary>操作に使う値 x と位置 i。</summary>
        public int OpValue { get; private set; } = 5;
        public int OpIndex { get; private set; }
        /// <summary>子を足す相手のノードの値 p（二分木の add_left・add_right）。</summary>
        public int OpParent { get; private set; } = 1;
        /// <summary>操作実験の知らせ（できない操作など）。</summary>
        public string OpMessage { get; private set; } = "";
        public bool ChainShown => Chain != null && Chain.gameObject.activeSelf;
        /// <summary>木の装置（木構造研究室の教材だけで出す）。</summary>
        public TreeDevice Tree { get; private set; }
        public bool TreeShown => Tree != null && Tree.gameObject.activeSelf;
        /// <summary>木の教材なら、その形の読み方を持つエンジン（それ以外は null）。</summary>
        public ITreeAlgorithm TreeAlgorithm => Algorithm as ITreeAlgorithm;
        /// <summary>グラフの装置（グラフ理論研究室の教材だけで出す）。</summary>
        public GraphDevice GraphBoard { get; private set; }
        public bool GraphShown => GraphBoard != null && GraphBoard.gameObject.activeSelf;
        /// <summary>グラフの教材なら、その読み方を持つエンジン（それ以外は null）。</summary>
        public IGraphAlgorithm GraphAlgorithm => Algorithm as IGraphAlgorithm;
        /// <summary>グラフの操作実験で作っているグラフ（頂点の数・向き・重みの表・出発点）。実験の入力はこれを操作の並びにしたもの。</summary>
        public GraphSpec Graph { get; private set; }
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
        public string SummaryText => summary != null ? summary.text : "";
        /// <summary>コード表示で光らせている行（表示の行番号、0 から。無ければ -1）。</summary>
        public int HighlightedLine { get; private set; } = -1;
        public CCode CurrentCode { get; private set; }
        public string QuizKind { get; private set; } = QuizKinds.Predict;
        public QuizQuestion Question { get; private set; }
        public QuizGrade LastGrade { get; private set; }
        /// <summary>選んだ答えの文字。</summary>
        public string ChosenText { get; private set; }
        public string QuizResultText => quizResult != null ? quizResult.text : "";
        private readonly Dictionary<string, int> quizNumbers = new Dictionary<string, int>();

        public static AlgoLessonPanel Create()
        {
            var canvas = UiKit.CreateCanvas("AlgoLessonPanel", 20, compact: true);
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
            var small = UiKit.SmallScreen;
            var top = UiKit.CreatePanel("TopBar", t, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, small ? -52 : -92), Vector2.zero, UiKit.PanelColor).transform;
            UiKit.CreatePanel("Accent", top, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 4), UiKit.AccentColor);
            Button close;
            if (small)
            {
                // スマホ：上の帯は題名と「閉じる」だけ。概要は欄の「概要」に出す
                title = UiKit.CreateText("Title", top, "", 26, UiKit.TextColor, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(16, 4), new Vector2(-232, -4));
                title.resizeTextForBestFit = true;
                title.resizeTextMinSize = 20;
                title.resizeTextMaxSize = 26;
                close = UiKit.Button(top, "CloseButton", "閉じる", () => CloseRequested?.Invoke());
            }
            else
            {
                title = UiKit.CreateText("Title", top, "", 38, UiKit.TextColor, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(0.3f, 1), new Vector2(28, 8), new Vector2(-12, -8));
                summary = UiKit.CreateText("Summary", top, "", 20, UiKit.SubTextColor, TextAnchor.MiddleLeft, new Vector2(0.3f, 0), new Vector2(1, 1), new Vector2(0, 8), new Vector2(-356, -8));
                close = UiKit.Button(top, "CloseButton", "閉じる [Esc]", () => CloseRequested?.Invoke());
            }
            var crt = (RectTransform)close.transform;
            crt.anchorMin = new Vector2(1, 0); crt.anchorMax = new Vector2(1, 1);
            crt.offsetMin = small ? new Vector2(-116, 8) : new Vector2(-180, 20); crt.offsetMax = small ? new Vector2(-8, -8) : new Vector2(-24, -20);

            var ask = (RectTransform)UiKit.Button(top, "AskButton", small ? "AI 質問" : "AI への質問", OpenQuestion, small ? 20 : 22).transform;
            ask.anchorMin = new Vector2(1, 0); ask.anchorMax = new Vector2(1, 1);
            ask.offsetMin = small ? new Vector2(-224, 8) : new Vector2(-346, 20); ask.offsetMax = small ? new Vector2(-124, -8) : new Vector2(-190, -20);

            // 5 段階のタブ
            var tabs = small
                ? UiKit.CreateRect("Tabs", t, new Vector2(0, 1), new Vector2(1, 1), new Vector2(8, -100), new Vector2(-8, -58))
                : UiKit.CreateRect("Tabs", t, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -150), new Vector2(-16, -100));
            var row = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 8; row.childControlWidth = true; row.childControlHeight = true; row.childForceExpandWidth = true; row.childForceExpandHeight = true;
            for (var i = 0; i < TabTitles.Length; i++)
            {
                var tab = (Tab)i;
                tabButtons.Add(UiKit.Button(tabs, "Tab_" + tab, small ? SmallTabTitles[i] : TabTitles[i], () => SelectTab(tab), small ? 20 : 24));
            }

            if (small)
            {
                // スマホ（M3 案 A）：欄を 1 つずつ左に出し、右の窓に 3D の図を映す
                Small = SmallLessonLayout.Create(canvas, SmallTop, SmallBottom);
                left = Small.Left;
                right = Small.Right;
                summary = Small.InfoText;
            }
            else
            {
                left = UiKit.CreatePanel("LeftColumn", t, new Vector2(0, 0), new Vector2(0, 1), new Vector2(16, 76), new Vector2(16 + LeftWidth, -162), UiKit.PanelColor).rectTransform;
                UiKit.MakeColumn(left, 8f, 16);
                right = UiKit.CreatePanel("RightColumn", t, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-16 - RightWidth, 76), new Vector2(-16, -162), UiKit.PanelColor).rectTransform;
                UiKit.MakeColumn(right, 8f, 16);
            }

            // 再生の操作（STEP 2〜4 で共通。PC は画面の下の中央、スマホは窓の下）
            controls = small
                ? UiKit.CreatePanel("Playback", t, Vector2.zero, new Vector2(1, 0), new Vector2(SmallLessonLayout.WindowLeft, SmallLessonLayout.Margin), new Vector2(-SmallLessonLayout.Margin, SmallBottom - 6), UiKit.PanelColor).rectTransform
                : UiKit.CreatePanel("Playback", t, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-380, 8), new Vector2(380, 68), UiKit.PanelColor).rectTransform;
            var c = controls.gameObject.AddComponent<HorizontalLayoutGroup>();
            c.spacing = small ? 4 : 6; c.padding = small ? new RectOffset(4, 4, 4, 4) : new RectOffset(8, 8, 6, 6); c.childControlWidth = true; c.childControlHeight = true; c.childForceExpandWidth = true; c.childForceExpandHeight = true;
            UiKit.Button(controls, "Play_Reset", small ? "最初" : "リセット", () => Player.Reset(), 20);
            UiKit.Button(controls, "Play_Back", small ? "◀" : "◀ 1 歩戻る", () => { Player.Pause(); Player.StepBack(); }, 20);
            playToggle = UiKit.Button(controls, "Play_Toggle", "再生", TogglePlay, 20);
            UiKit.Button(controls, "Play_Step", small ? "▶" : "1 歩進む ▶", () => { Player.Pause(); Player.StepForward(); }, 20);
            UiKit.Button(controls, "Play_Slower", small ? "遅" : "遅く", () => SetSpeed(Player.Speed / 2f), 20);
            speedText = UiKit.CreateText("Speed", controls, "", 20, UiKit.TextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.Button(controls, "Play_Faster", small ? "速" : "速く", () => SetSpeed(Player.Speed * 2f), 20);
            AskDialog = new QuestionDialog(t);
        }

        /// <summary>「AI に質問する文を作る」画面。</summary>
        public QuestionDialog AskDialog { get; private set; }

        /// <summary>Esc：小さな画面が出ていればそれだけ閉じて true。</summary>
        public bool Back()
        {
            if(pilot!=null){pilot.RequestClose();return true;}
            if (!AskDialog.IsOpen) return false;
            AskDialog.Close();
            return true;
        }

        /// <summary>今の問題・コードから、AI に質問する文を作る画面を出す。</summary>
        public void OpenQuestion()
        {
            if (content == null) return;
            Player?.Pause();
            var topics = new List<(string, string)> { ("code", "コードの考え方") };
            if (Question != null) topics.Add(("quiz", "理解度テストの問題"));
            AskDialog.Open(topics, CurrentTab == Tab.Quiz ? "quiz" : "code", id => id == "code"
                ? QuestionText.ForCode("アルゴリズム", content.Title, string.Join("\n", loadCode(content.Variant(Variant).CodeFile).Lines))
                : QuestionText.ForProblem("アルゴリズム", content.Title, Question.Prompt, Question.Choices.Select(c => c.Text), Question.Code == null ? null : string.Join("\n", Question.Code), answered ? ChosenText : null,
                    answered ? LastGrade.Summary + string.Concat(LastGrade.Details.Select(d => "\n- " + d)) : null));
        }

        /// <summary>再生ボタンの文字（スマホは幅が狭いので短く）。</summary>
        private string PlayLabel => Player.IsPlaying ? UiKit.Pick("一時停止", "停止") : "再生";

        /// <summary>欄の中の、今使っている（消す途中でない）文字を名前で探す。スマホでは欄が隠れていても探せるように、隠れた物も見る。</summary>
        private Text FindLive(Transform column, string name)
        {
            foreach (var x in column.GetComponentsInChildren<Text>(true))
            {
                if (x.name != name) continue;
                var alive = true;
                for (var p = x.transform; p != null && p != column; p = p.parent) if (!p.gameObject.activeSelf) { alive = false; break; }
                if (alive) return x;
            }
            return null;
        }

        /// <summary>欄の中の流せる列。スマホでは欄そのものが流せるので、流さない列にする（流せる列を重ねない）。</summary>
        private static RectTransform ColumnScroll(Transform parent, string name) =>
            UiKit.SmallScreen ? UiKit.PlainColumn(parent, name) : UiKit.ScrollColumn(parent, name);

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
            Device.VisiblePointer = name => Algorithm.PointerNames.Contains(name); // 数を表す count などは棒の上に出さない
            Chain = ChainDevice.Create(stage);
            Chain.PointerNames = Algorithm.PointerNames;
            Chain.gameObject.SetActive(false);
            Tree = TreeDevice.Create(stage);
            Tree.PointerNames = Algorithm.PointerNames;
            Tree.gameObject.SetActive(false);
            GraphBoard = GraphDevice.Create(stage);
            GraphBoard.PointerNames = Algorithm.PointerNames;
            GraphBoard.Weighted = GraphAlgorithm != null && GraphAlgorithm.Weighted;
            GraphBoard.ViewOf = s => GraphAlgorithm.View(s, Variant);
            GraphBoard.gameObject.SetActive(false);
            CreateAppliedBoards();
            OpMessage = "";
            ExampleIndex = 0;
            Seed = 1;
            ExperimentKind = Algorithm.NeedsSortedInput ? InputKind.Sorted : InputKind.Random;
            // データ構造の実験は、空から操作を足していく
            ExperimentInput = Structure != null ? new int[0] : MakeInput(ExperimentKind, content.DefaultSize, Seed);
            if (GraphAlgorithm != null)
            {
                // グラフの実験は、例 1 のグラフから始める
                Graph = GraphSpec.FromOps(GraphAlgorithm, ExampleInput(0));
                ExperimentInput = Graph.ToOps(GraphAlgorithm, Variant);
            }
            InitAppliedExperiment();
            Target = ExampleTarget(0);
            Player = new TracePlayer(Run(ExampleInput(0)));
            Player.Moved += OnMoved;
            quizNumbers.Clear();
            canvas.enabled = true;
            Small?.Show(SmallLessonLayout.Pane.Left);
            SelectTab(Tab.Theory);
        }

        /// <summary>理解度テストの下に出す「次の教材」の名前（null なら最後の教材。開く前に Game Core が入れる）。</summary>
        public string NextLessonTitle { get; set; }
        /// <summary>「次の教材へ」が押された。</summary>
        public event Action NextLessonRequested;
        /// <summary>この教材が済んだか（理解度テストの全種類で正解）の文（開く前・答えた後に Game Core が入れる）。</summary>
        public Func<string> DoneText { get; set; }

        /// <summary>続きの場所（監査 X1）：今の段階・書き方・例。実験で変えたデータや再生の位置は残さない（ユーザーの選択）。</summary>
        public (Tab tab, string variant, int example) ResumePoint => (CurrentTab, Variant, ExampleIndex);

        /// <summary>
        /// 開いた直後に、前回の段階・書き方・例へ戻す。教材データが変わって戻せないときは false（呼んだ側が理由を出す）。
        /// </summary>
        public bool Resume(Tab tab, string variant, int example, out string reason)
        {
            reason = null;
            if (!Enum.IsDefined(typeof(Tab), tab)) reason = "段階 " + tab + " が無い";
            else if (variant == null || !Algorithm.VariantIds.Contains(variant)) reason = "書き方 " + variant + " が今の教材に無い";
            else if (example < 0 || example >= ExampleCount) reason = "例 " + (example + 1) + " が今の教材に無い";
            if (reason != null) return false;
            Variant = variant;
            ExampleIndex = example;
            if (GraphAlgorithm != null) ExperimentInput = Graph.ToOps(GraphAlgorithm, Variant);
            InitAppliedExperiment(); // 実験の値は、戻した書き方のものにする（最適化研究室は書き方で値の形が違う）
            SelectTab(tab);
            return true;
        }

        /// <summary>見出しの説明の後ろに、短いお知らせを足す（続きに戻せなかった理由など）。</summary>
        public void Notice(string text)
        {
            summary.text = content.Summary.Replace(' ', ' ') + "\n<color=#FFB36B>" + text + "</color>";
            Small?.Show(SmallLessonLayout.Pane.Info); // スマホではお知らせのある概要を出す
        }

        public void Close()
        {
            if(pilot!=null){pilot.gameObject.SetActive(false);Destroy(pilot.gameObject);pilot=null;}
            AskDialog.Close();
            if (Player != null) Player.Moved -= OnMoved;
            Player = null;
            if (Device != null) Destroy(Device.gameObject);
            Device = null;
            if (Chain != null) Destroy(Chain.gameObject);
            Chain = null;
            if (Tree != null) Destroy(Tree.gameObject);
            Tree = null;
            if (GraphBoard != null) Destroy(GraphBoard.gameObject);
            GraphBoard = null;
            DestroyAppliedBoards();
            Clear(left);
            Clear(right);
            canvas.enabled = false;
            hidden = false;
        }

        private Trace Run(IReadOnlyList<int> input) => Algorithm.Run(input, Variant, Target);

        private int ExampleTarget(int index) => content.Theory.Targets != null ? content.Theory.Targets[index] : 0;

        /// <summary>例の数（データ構造は操作の並びの例）。</summary>
        public int ExampleCount => Structure != null ? content.Theory.OpExamples.Count : content.Theory.Examples.Count;

        /// <summary>例 index の入力（データ構造は操作の並びを数にしたもの）。</summary>
        public int[] ExampleInput(int index)
        {
            if (Structure == null) return content.Theory.Examples[index].ToArray();
            var ops = RawExample(index);
            if (RecursionAlgorithm != null) return RecursionExample(ops); // 再帰は今の書き方の関数で、例の n を呼ぶ
            if (GridAlgorithm != null) return GridExample(ops);           // 最適化研究室は、今の書き方の例
            // グラフは、今の書き方の実行の操作にする（最小全域木は prim s と kruskal で違う）
            return GraphAlgorithm != null ? GraphSpec.FromOps(GraphAlgorithm, ops).ToOps(GraphAlgorithm, Variant) : ops;
        }

        /// <summary>例 index を装置に出す（探す値も例のもの）。</summary>
        private void LoadExample(int index)
        {
            ExampleIndex = index;
            Target = ExampleTarget(index);
            Load(ExampleInput(index));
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
            // グラフは、作る操作（init・add_edge）を済ませた所から（調べる操作の始まり）。作る所は「1 歩戻る」で見られる
            var start = GraphAlgorithm != null || StringAlgorithm != null || GridAlgorithm != null ? RunStart(Player.Trace) : 0;
            if (start > 0) Player.JumpTo(start);
            ShowDevices(Player.Position, false);
            Refresh();
        }

        /// <summary>最後の操作（調べる操作）の始まりの位置（「k 回目の操作：bfs 0」を出す所）。</summary>
        public static int RunStart(Trace t)
        {
            var last = -1;
            for (var j = 0; j < t.Length; j++) if (t.Events[j].Kind == EventKind.Pass) last = j;
            return last + 1;
        }

        private void OnMoved(int from, int to)
        {
            Device.SwapSeconds = Mathf.Min(0.45f, Player.Interval * 0.8f);
            ShowDevices(to, to == from + 1);
            Refresh();
        }

        /// <summary>装置に位置 k の状態を出す。木は木の装置、ノードで作る書き方は連結装置、それ以外は整列装置。</summary>
        private void ShowDevices(int k, bool animate)
        {
            if (ShowAppliedDevices(k)) return;
            if (GraphAlgorithm != null)
            {
                Device.gameObject.SetActive(false);
                Chain.gameObject.SetActive(false);
                Tree.gameObject.SetActive(false);
                GraphBoard.gameObject.SetActive(true);
                GraphBoard.Show(Player.Trace, k);
                return;
            }
            GraphBoard.gameObject.SetActive(false);
            var tree = TreeAlgorithm;
            if (tree != null)
            {
                Device.gameObject.SetActive(false);
                Chain.gameObject.SetActive(false);
                Tree.gameObject.SetActive(true);
                Tree.RootPointer = tree.RootPointer(Variant);
                Tree.SizePointer = tree.SizePointer(Variant);
                Tree.ArrayName = tree.ArrayName(Variant);
                Tree.Globals = new HashSet<string>(tree.RootPointer(Variant) != null ? new[] { tree.RootPointer(Variant) } : new string[0]);
                Tree.Lists = tree.ShownLists(Variant);
                Tree.Show(Player.Trace, k);
                Device.Show(Player.Trace, k, false); // 表（2D）の色に使う
                return;
            }
            Tree.gameObject.SetActive(false);
            var linked = Structure != null && Structure.UsesLinks(Variant);
            Device.gameObject.SetActive(!linked);
            Chain.gameObject.SetActive(linked);
            if (linked)
            {
                var chains = Structure.Chains(Variant);
                Chain.Rows = s => chains.Select(c => (c.label, s.Pointers.TryGetValue(c.pointer, out var v) ? v : -1)).ToList();
                Chain.Globals = new HashSet<string>(chains.Select(c => c.pointer)); // 先頭を持つポインタは関数の外の変数
                Chain.Show(Player.Trace, k);
            }
            Device.Show(Player.Trace, k, animate && !linked);
        }

        private void Update()
        {
            if (Player == null || !IsOpen) return;
            Player.Tick(Time.deltaTime); // メニューの間（時間が止まっている間）は進まない
            UiKit.SetButtonText(playToggle, PlayLabel);
        }

        private void TogglePlay()
        {
            if (Player.IsPlaying) Player.Pause();
            else Player.Play();
            UiKit.SetButtonText(playToggle, PlayLabel);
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
            narration = counters = variables = dataLine = resultLine = lineNote = quizResult = quizScore = opsText = null;
            Player.Pause();
            controls.gameObject.SetActive(tab == Tab.Animation || tab == Tab.Experiment || tab == Tab.Code);
            switch (tab)
            {
                case Tab.Theory: BuildTheory(); LoadExample(ExampleIndex); break;
                case Tab.Animation: BuildAnimation(); LoadExample(ExampleIndex); break;
                case Tab.Experiment: BuildExperiment(); LoadOps(); break;
                case Tab.Code: BuildCode(); LoadCodeInput(); break;
                case Tab.Quiz: Variant = Algorithm.VariantIds[0]; BuildQuiz(); LoadExample(0); NewQuestion(); break; // 問題は最初の書き方で作るので、装置も同じ書き方にする
            }
            if (Small != null)
            {
                // 再生の操作が無い段階では、窓を下まで広げる
                Small.SetBounds(SmallTop, controls.gameObject.activeSelf ? SmallBottom : SmallLessonLayout.Margin);
                Small.Refresh();
            }
        }

        // ---------------------------------------------------------------- STEP 1 理論

        private Transform pilotEntry;
        private void OpenPilot(bool newRun)
        {
            if(pilot!=null||content?.GuidedLearning==null)return;
            try
            {
                pilot=GuidedPilotHost.Open(content.GuidedLearning,content.Texts,new GuidedBubbleAdapter(content,loadCode),progress,newRun);
                pilot.CloseRequested+=()=>{pilot=null;if(stage!=null)stage.gameObject.SetActive(true);SetHidden(false);};
                Player?.Pause();AskDialog.Close();SetHidden(true);
                if(stage!=null)stage.gameObject.SetActive(false);
            }
            catch(GuidedUnresolvedException)
            {
                GuidedPilotHost.OfferResume(pilotEntry,content.GuidedLearning.Id,progress,()=>OpenPilot(newRun),Notice);
            }
            catch(Exception e){Notice("ガイド授業を開始できません："+e.Message);}
        }

        private void BuildTheory()
        {
            var th = content.Theory;
            var l = ColumnScroll(left, "TheoryScroll");
            if(content.Id=="info.sort.bubble" && content.GuidedLearning!=null)
            {
                var guideRow=UiKit.Row(l,"PilotGuideEntry",44);
                pilotEntry=guideRow;
                UiKit.Button(guideRow,"PilotResume","ガイド授業（試験）",()=>OpenPilot(false),18);
                UiKit.Button(guideRow,"PilotNewRun","最初から（進捗を更新）",()=>OpenPilot(true),17);
            }
            Section(l, "定義", th.Definition);
            Section(l, "使用目的", th.Purpose);
            Section(l, "基本原理", th.Principle);
            Section(l, "処理の流れ", string.Join("\n", th.Flow.Select((s, i) => (i + 1) + ". " + s)));
            Section(l, "前提条件", string.Join("\n", th.Preconditions.Select(s => "・" + s)));
            Section(l, "適用範囲", th.Scope);

            var r = ColumnScroll(right, "TheoryScroll2");
            Section(r, "メリット", string.Join("\n", th.Pros.Select(s => "・" + s)));
            Section(r, "デメリット", string.Join("\n", th.Cons.Select(s => "・" + s)));
            foreach (var v in content.Variants)
            {
                var c = v.Complexity;
                Section(r, "計算量：" + v.Label,
                    "最良 " + c.Best + "　平均 " + c.Average + "　最悪 " + c.Worst + "\n" +
                    "追加の記憶領域 " + c.Space + (c.Stable.HasValue ? "　安定 " + (c.Stable.Value ? "はい" : "いいえ") : "") +
                    (c.InPlace.HasValue ? "　その場で並べ替える " + (c.InPlace.Value ? "はい" : "いいえ") : "") + "\n" +
                    "比較の回数：" + c.Comparisons + (Structure != null ? "\n書き込みの回数：" : "\n交換の回数：") + c.Swaps + (string.IsNullOrEmpty(c.Notes) ? "" : "\n" + c.Notes));
            }
            // 具体例：パスごとの結果と回数は、その場でエンジンを動かして出す（手書きの数値を使わない）
            // 再帰の例は関数ごと（例のとおりの関数で出し、装置に出すときは書き方もその関数にする）
            for (var e = 0; e < ExampleCount; e++)
                Section(r, "具体例 " + (e + 1), ExampleText(Algorithm, content, RecursionAlgorithm != null || GridAlgorithm != null ? RawExample(e) : ExampleInput(e), ExampleTarget(e)));
            var row = UiKit.Row(r, "ExampleButtons", 48);
            for (var e = 0; e < ExampleCount; e++)
            {
                var index = e;
                UiKit.Button(row, "Ex_" + e, "例 " + (e + 1) + " を装置に出す", () =>
                {
                    if (RecursionAlgorithm != null) Variant = RecursionVariantOf(RawExample(index)[0]);
                    if (GridAlgorithm != null) Variant = GridVariantOf(RawExample(index));
                    LoadExample(index);
                }, 20);
            }
        }

        /// <summary>具体例の説明（最初の変種のパスごとの結果、すべての変種の回数）。数値はすべてエンジンの結果。</summary>
        public static string ExampleText(IArrayAlgorithm algorithm, AlgorithmContent content, IReadOnlyList<int> input, int target = 0)
        {
            if (algorithm is IGraphAlgorithm g) return GraphExampleText(g, content, input);
            if (algorithm is IRecursionAlgorithm rec) return RecursionExampleText(rec, content, input);
            if (algorithm is IStringSearchAlgorithm str) return StringExampleText(str, content, input);
            if (algorithm is IGridAlgorithm grid) return GridExampleText(grid, content, input);
            if (algorithm is IStructureAlgorithm st) return StructureExampleText(st, content, input);
            var t = algorithm.Run(input, algorithm.VariantIds[0], target);
            var word = content.Text("pass_word", new Dictionary<string, string>());
            var lines = new List<string> { "入力：" + string.Join(", ", input) + (algorithm.UsesTarget ? "　探す値 x = " + target : "") };
            if (algorithm.ReturnsValue)
            {
                // 値を返すプログラム：返す値と、そのときの説明（数値はエンジンの結果）
                lines.Add("返す値：" + t.ReturnValue() + "（" + Narration.Describe(content, t, t.Length) + "）");
                lines.Add(CountText(content, algorithm.VariantIds[0], t.Totals));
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
                lines.Add((algorithm.VariantIds.Count > 1 ? content.Variant(v).Label + "：" : "") + CountText(content, v, r.Totals) +
                          "（" + word + " " + r.Events.Count(x => x.Kind == EventKind.Pass) + " 回）");
            }
            return string.Join("\n", lines);
        }

        /// <summary>グラフの具体例：グラフと、書き方ごとの調べる操作の結果・回数（数値はすべてエンジンの結果）。</summary>
        public static string GraphExampleText(IGraphAlgorithm g, AlgorithmContent content, IReadOnlyList<int> ops)
        {
            var spec = GraphSpec.FromOps(g, ops);
            var lines = new List<string>();
            foreach (var v in g.VariantIds)
            {
                var o = spec.ToOps(g, v);
                var t = g.Run(o, v);
                var graph = g.GraphText(t.Final, v);
                if (lines.Count == 0) lines.Add("グラフ：" + graph);
                var shown = g.Show(t.Final, v);
                var rest = shown.StartsWith(graph + "。", StringComparison.Ordinal) ? shown.Substring(graph.Length + 1) : shown;
                lines.Add("【" + content.Variant(v).Label + "】" + StructureOps.Format(g, o[o.Length - 1]) + " → " + t.Events.Last(x => x.Kind == EventKind.Return).Result +
                          "　" + rest + "　" + CountText(content, v, t.Totals));
            }
            return string.Join("\n", lines);
        }

        /// <summary>データ構造の具体例：操作ごとに、返す値とその後の中身（書き方ごと。数値はすべてエンジンの結果）。</summary>
        public static string StructureExampleText(IStructureAlgorithm st, AlgorithmContent content, IReadOnlyList<int> ops)
        {
            var lines = new List<string> { "操作：" + StructureOps.FormatAll(st, ops) };
            foreach (var v in st.VariantIds)
            {
                var t = st.Run(ops, v);
                if (st.VariantIds.Count > 1) lines.Add("【" + content.Variant(v).Label + "】");
                var m = 0;
                for (var k = 0; k < t.Length; k++)
                {
                    if (t.Events[k].Kind != EventKind.Return) continue;
                    lines.Add((m + 1) + ". " + StructureOps.Format(st, ops[m]) + " → " + t.Events[k].Result + "　中身 " + st.Show(t.StateAt(k + 1), v));
                    m++;
                }
                lines.Add(CountText(content, v, t.Totals));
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
            for (var e = 0; e < ExampleCount; e++)
            {
                var index = e;
                // データ構造の例は操作が長いので、数だけを出す（中身は「理論」の具体例と、下の操作の並び）
                var text = IsApplied ? AppliedExampleButton(e) : GraphAlgorithm != null ? "例 " + (e + 1) + "（頂点 " + GraphSpec.FromOps(GraphAlgorithm, ExampleInput(e)).N + " 個）"
                    : Structure != null ? "例 " + (e + 1) + "（操作 " + content.Theory.OpExamples[e].Count + " 個）" : "例 " + (e + 1) + "：" + string.Join(", ", content.Theory.Examples[e]);
                UiKit.Button(ex, "Ex_" + e, text, () =>
                {
                    if (GridAlgorithm != null) Variant = GridVariantOf(RawExample(index)); // 例の書き方に切り替える
                    LoadExample(index);
                }, 18);
            }
            VariantRow(left, () => LoadExample(ExampleIndex));
            Legend(left);
            if (UsesTable) Table(left);
            if (Structure != null) OpsList(left);
            InfoColumn(right, false);
        }

        private void VariantRow(Transform parent, Action reload)
        {
            if (Algorithm.VariantIds.Any(v => v.Contains('.')))
            {
                AxisRows(parent, reload);
                return;
            }
            if (Algorithm.VariantIds.Count == 1)
            {
                UiKit.Label(parent, "VariantName", "書き方：" + content.Variant(Variant).Label, 18, UiKit.SubTextColor);
                return;
            }
            var row = UiKit.ChoiceRow(parent, "Variants", 46, 1);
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

        /// <summary>
        /// 書き方を 2 列で選ぶ（グラフの持ち方 × 方法。ID は「持ち方.方法」、名前は「持ち方・方法」）。
        /// 無い組（クラスカル法は辺の一覧だけ）を押したときは、押した方を優先して、ある組に切り替える。
        /// </summary>
        private void AxisRows(Transform parent, Action reload)
        {
            var ids = Algorithm.VariantIds;
            string Part(string v, int i) => v.Split('.')[i];
            string LabelPart(string v, int i) => content.Variant(v).Label.Split('・')[i];
            var buttons = new List<(Button b, int axis, string part)>();
            Text current = null;
            void Mark()
            {
                foreach (var (b, axis, part) in buttons) UiKit.SetSelected(b, Part(Variant, axis) == part);
                current.text = "書き方：" + content.Variant(Variant).Label;
            }
            for (var axis = 0; axis < 2; axis++)
            {
                var row = UiKit.Row(parent, axis == 0 ? "VariantReps" : "VariantWays", 42);
                foreach (var part in ids.Select(v => Part(v, axis)).Distinct().ToList())
                {
                    var ax = axis;
                    var p = part;
                    var label = LabelPart(ids.First(v => Part(v, ax) == p), ax);
                    var b = UiKit.Button(row, (axis == 0 ? "VarRep_" : "VarWay_") + part, label, () =>
                    {
                        var other = Part(Variant, 1 - ax);
                        Variant = ids.FirstOrDefault(v => Part(v, ax) == p && Part(v, 1 - ax) == other) ?? ids.First(v => Part(v, ax) == p);
                        Mark();
                        reload();
                    }, 17);
                    buttons.Add((b, axis, part));
                }
            }
            current = UiKit.Label(parent, "VariantName", "", 17, UiKit.SubTextColor);
            Mark();
        }

        private void Legend(Transform parent)
        {
            if (AppliedLegend(parent)) return;
            if (GraphAlgorithm != null)
            {
                UiKit.Heading(parent, "装置の見方");
                var g = GraphAlgorithm;
                var gl = UiKit.Label(parent, "Legend", "", 17, UiKit.TextColor);
                UiKit.SetWrapped(gl,
                    "玉が頂点（中の数が番号）、線が辺" + (g.AllowsDirected ? "（有向なら矢じりの向きにだけ進める）" : "") + (g.Weighted ? "、線の横の数が重み" : "") + "。\n" +
                    "<color=#FAD14D>■ 黄色</color>：今調べている頂点と辺　<color=#FA8C40>■ 橙色</color>：今書き込んだ頂点・辺\n" +
                    "<color=#59CC80>■ 緑</color>：印の付いた頂点（意味は装置の上に書く）" + (g.Weighted ? "・太い緑の線は今の最短経路の木／最小全域木の辺" : "") + "\n" +
                    string.Concat(Algorithm.PointerNames.Select(p => "<color=#B885F2>■ 紫の「" + p + "」</color>：" + content.Texts["pointer_" + p] + "\n")) +
                    "頂点の横の値は、頂点ごとの配列の値（∞ は INF、まだ道が無い）。下の行はキュー・スタック・訪れた順など。" +
                    (Algorithm.Id == "info.graph.dfs" ? "再帰の書き方では、右の列が今どの visit の中にいるか（上が今）。" : ""));
                return;
            }
            UiKit.Heading(parent, "装置の見方");
            if (TreeAlgorithm != null)
            {
                var ta = TreeAlgorithm;
                var heap = ta.SizePointer(Variant) != null;
                var recursive = Algorithm.Id == "info.tree.binary" || Algorithm.Id == "info.tree.traverse"; // 再帰の関数がある教材
                var treeLegend = UiKit.Label(parent, "Legend", "", 18, UiKit.TextColor);
                UiKit.SetWrapped(treeLegend,
                    "<color=#FA8C40>■ 橙色</color>：" + (heap ? "今書き込んだ・入れ替えた位置" : "今作った／つないだノード・書き換えた値") + "\n" +
                    "<color=#FAD14D>■ 黄色・少し浮く</color>：今比べている値\n" +
                    string.Concat(Algorithm.PointerNames.Select(p => "<color=#B885F2>■ 紫の「" + p + "」</color>：" + content.Texts["pointer_" + p] + "\n")) +
                    (Algorithm.PointerNames.Contains("t") ? "" : recursive ? "<color=#B885F2>■ 紫の「t」</color>：今実行している関数の引数のノード（右の列の一番上）\n" : "") +
                    (Algorithm.Id == "info.tree.traverse" ? "<color=#59CC80>■ 緑</color>：訪れたノード\n" : "") +
                    (heap ? "玉が値、[ ] の数が配列の位置。下の行は同じ値を配列 heap の順に並べたもの（位置 i の子は 2i+1・2i+2）。"
                          : "玉がノード、線が親から子への枝（左下が left、右下が right）。横の並びは通りがけ順（左の部分木は必ず左に出る）。作ったばかりでまだつないでいないノードは下の行に出す。関数の中の変数は、その操作の間だけ出す。") +
                    (recursive ? "右の列は、今どの関数の中にいるか（呼び出しの積み重ね。上が今の関数）。" : ""));
                return;
            }
            if (Structure != null)
            {
                // この教材の書き方に当てはまる説明だけを出す（ハッシュは配列とノードの両方）
                var st = Structure;
                var arrays = st.VariantIds.Any(v => !st.UsesLinks(v));
                var links = st.VariantIds.Any(st.UsesLinks);
                var legend = UiKit.Label(parent, "Legend", "", 18, UiKit.TextColor);
                UiKit.SetWrapped(legend,
                    "<color=#FA8C40>■ 橙色</color>：" + (arrays ? "今書き込んだマス" : "") + (arrays && links ? "・" : "") + (links ? "今作った／つなぎ替えたノード" : "") + "\n" +
                    "<color=#FAD14D>■ 黄色・少し浮く</color>：今比べている値\n" +
                    string.Concat(Algorithm.PointerNames.Select(p => "<color=#B885F2>■ 紫の「" + p + "」</color>：" + content.Texts["pointer_" + p] + "\n")) +
                    (arrays ? "棒の高さと上の数字が値、下の数字が位置。台座だけのマスは空（中身に数えない）。\n" : "") +
                    (links ? "箱がノード、矢印が next。行の左が先頭を指すポインタ、右端の NULL が終わり。free したノードは消え、そこを指したままのポインタは下に「free した所を指す」と出す。関数の中の変数（p など）は、その操作の間だけ出す。" : ""));
                return;
            }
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
            if (GraphAlgorithm != null) { BuildGraphExperiment(); return; }
            if (RecursionAlgorithm != null) { BuildRecursionExperiment(); return; }
            if (StringAlgorithm != null) { BuildStringExperiment(); return; }
            if (GridAlgorithm != null) { BuildGridExperiment(); return; }
            if (Structure != null) { BuildStructureExperiment(); return; }
            UiKit.Heading(left, "データの数");
            var size = UiKit.Row(left, "SizeRow", 46);
            UiKit.Button(size, "Size_Minus", "－", () => Resize(ExperimentInput.Length - 1), 24);
            UiKit.CreateText("SizeText", size, "", 22, UiKit.TextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.Button(size, "Size_Plus", "＋", () => Resize(ExperimentInput.Length + 1), 24);
            UiKit.Heading(left, "初期状態");
            var kinds = UiKit.ChoiceRow(left, "Kinds", 44, 2);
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

        private Text opsText;
        private Transform graphTable;

        /// <summary>
        /// グラフの操作実験：頂点の数・向き・出発点を決め、重みの表のマスを押して辺を作る（0→1→…→9→0。重みの無いグラフは 0 と 1）。
        /// 変えるたびに、そのグラフを作る操作の並びで実行し直し、調べる操作の始まりから見せる。
        /// </summary>
        private void BuildGraphExperiment()
        {
            var g = GraphAlgorithm;
            UiKit.Heading(left, "グラフを作る");
            var r1 = UiKit.Row(left, "GraphRow", 42);
            UiKit.Button(r1, "Graph_NMinus", "頂点 −1", () => SetGraphN(Graph.N - 1), 18);
            UiKit.CreateText("GraphNText", r1, "", 20, UiKit.TextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.Button(r1, "Graph_NPlus", "頂点 +1", () => SetGraphN(Graph.N + 1), 18);
            if (g.AllowsDirected) UiKit.Button(r1, "Graph_Dir", "有向／無向", ToggleDirected, 18);
            var r2 = UiKit.Row(left, "GraphRow2", 42);
            if (g.VariantIds.Any(g.UsesSource))
            {
                UiKit.Button(r2, "Graph_SMinus", "出発点 −1", () => SetSource(Graph.Source - 1), 18);
                UiKit.CreateText("GraphSText", r2, "", 20, UiKit.TextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                UiKit.Button(r2, "Graph_SPlus", "出発点 +1", () => SetSource(Graph.Source + 1), 18);
            }
            var r3 = UiKit.Row(left, "GraphRow3", 42);
            for (var e = 0; e < ExampleCount; e++)
            {
                var index = e;
                UiKit.Button(r3, "Graph_Ex" + e, "例 " + (e + 1), () => SetGraph(GraphSpec.FromOps(g, ExampleInput(index))), 18);
            }
            UiKit.Button(r3, "Graph_Random", "乱数で作る", () => SetGraph(GraphSpec.FromOps(g, g.RandomOps(new SplitMix64(Seed++), 0, Variant))), 18);
            UiKit.Button(r3, "Graph_Clear", "辺を全部消す", () => { var x = Graph.Copy(); x.W = new int[GraphSpec.MaxV, GraphSpec.MaxV]; SetGraph(x); }, 18);
            VariantRow(left, LoadOps);
            UiKit.Heading(left, g.Weighted ? "重みの表（行 u → 列 v。押すと 0→1→…→9→0。0 は辺なし）" : "辺の表（行 u → 列 v。押すと 0 と 1。1 は辺あり）");
            graphTable = UiKit.CreateRect("GraphTable", left, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.Height(graphTable, 9 * 34f);
            BuildGraphTable();
            InfoColumn(right, true);
        }

        /// <summary>重みの表のマス（Cell_u_v）を作り直す。対角（自分への辺）は押せない。</summary>
        private void BuildGraphTable()
        {
            if (graphTable == null) return;
            Clear(graphTable);
            var n = Graph.N;
            var grid = UiKit.Grid(graphTable, "Grid", new Vector2(50, 30), n + 1, 4);
            for (var r = -1; r < n; r++)
            for (var c = -1; c < n; c++)
            {
                if (r < 0 || c < 0)
                {
                    var head = r < 0 && c < 0 ? "u＼v" : r < 0 ? c.ToString() : r.ToString();
                    UiKit.CreateText("Head", grid.transform, head, 16, UiKit.SubTextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                    continue;
                }
                var u = r;
                var v = c;
                var b = UiKit.Button(grid.transform, "Cell_" + u + "_" + v, u == v ? "—" : Graph.W[u, v].ToString(), () => CycleEdge(u, v), 17);
                if (u == v) b.interactable = false;
                else if (Graph.W[u, v] != 0) UiKit.SetButtonColor(b, new Color(0.25f, 0.45f, 0.62f));
            }
        }

        public void SetGraphN(int n)
        {
            if (n < 1 || n > GraphSpec.MaxV) { OpMessage = "頂点は 1〜" + GraphSpec.MaxV + " 個。"; Refresh(); return; }
            var x = Graph.Copy();
            x.N = n;
            for (var u = 0; u < GraphSpec.MaxV; u++)
            for (var v = 0; v < GraphSpec.MaxV; v++)
                if (u >= n || v >= n) x.W[u, v] = 0;
            x.Source = Mathf.Min(x.Source, n - 1);
            SetGraph(x);
        }

        public void ToggleDirected()
        {
            var x = Graph.Copy();
            x.Directed = !x.Directed;
            var changed = false;
            if (!x.Directed)
                for (var u = 0; u < x.N; u++)
                for (var v = u + 1; v < x.N; v++)
                {
                    // 無向にするときは、片方の向きだけの辺も両向きにする（重みが違えば u < v の向きの重みにする）。黙って変えず、知らせる
                    var w = x.W[u, v] != 0 ? x.W[u, v] : x.W[v, u];
                    if (x.W[u, v] != w || x.W[v, u] != w) changed = true;
                    x.W[u, v] = x.W[v, u] = w;
                }
            SetGraph(x);
            if (changed) { OpMessage = "無向にしたので、片方の向きだけの辺（または向きで重みが違う辺）を、両向きで同じ重みの辺にした。"; Refresh(); }
        }

        public void SetSource(int s)
        {
            var x = Graph.Copy();
            x.Source = Mathf.Clamp(s, 0, x.N - 1);
            SetGraph(x);
        }

        /// <summary>マス (u, v) の辺の重みを 1 つ進める（無向なら (v, u) も同じにする）。</summary>
        public void CycleEdge(int u, int v)
        {
            if (u == v || u >= Graph.N || v >= Graph.N) return;
            var x = Graph.Copy();
            var w = GraphAlgorithm.Weighted ? (x.W[u, v] + 1) % 10 : (x.W[u, v] == 0 ? 1 : 0);
            x.W[u, v] = w;
            if (!x.Directed) x.W[v, u] = w;
            SetGraph(x);
        }

        public void SetGraph(GraphSpec g)
        {
            Graph = g;
            OpMessage = "";
            LoadOps();
            BuildGraphTable();
        }

        /// <summary>2D の表を出すか（ノードだけで作る教材は、ノードの番号が C のコードに無いので表を出さない）。</summary>
        private bool UsesTable => GraphAlgorithm == null && !IsApplied && (Structure == null || Structure.VariantIds.Any(v => !Structure.UsesLinks(v)));

        /// <summary>データ構造の操作実験：値と位置を決めて操作のボタンを押すと、その操作を足して実行する（前の操作の後から再生）。</summary>
        private void BuildStructureExperiment()
        {
            var st = Structure;
            UiKit.Heading(left, "操作を足す（押すと実行）");
            var vr = UiKit.Row(left, "OpValueRow", 44);
            UiKit.Button(vr, "OpVal_Minus10", "x −10", () => SetOpValue(OpValue - 10), 18);
            UiKit.Button(vr, "OpVal_Minus", "x −1", () => SetOpValue(OpValue - 1), 18);
            UiKit.CreateText("OpValueText", vr, "", 22, UiKit.TextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.Button(vr, "OpVal_Plus", "x +1", () => SetOpValue(OpValue + 1), 18);
            UiKit.Button(vr, "OpVal_Plus10", "x +10", () => SetOpValue(OpValue + 10), 18);
            if (st.Operations.Any(o => o.ArgNames.Contains("i")))
            {
                var ir = UiKit.Row(left, "OpIndexRow", 44);
                UiKit.Button(ir, "OpIdx_Minus", "i −1", () => SetOpIndex(OpIndex - 1), 18);
                UiKit.CreateText("OpIndexText", ir, "", 22, UiKit.TextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                UiKit.Button(ir, "OpIdx_Plus", "i +1", () => SetOpIndex(OpIndex + 1), 18);
            }
            if (st.Operations.Any(o => o.ArgNames.Contains("p")))
            {
                var pr = UiKit.Row(left, "OpParentRow", 44);
                UiKit.Button(pr, "OpPar_Minus10", "p −10", () => SetOpParent(OpParent - 10), 18);
                UiKit.Button(pr, "OpPar_Minus", "p −1", () => SetOpParent(OpParent - 1), 18);
                UiKit.CreateText("OpParentText", pr, "", 22, UiKit.TextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                UiKit.Button(pr, "OpPar_Plus", "p +1", () => SetOpParent(OpParent + 1), 18);
                UiKit.Button(pr, "OpPar_Plus10", "p +10", () => SetOpParent(OpParent + 10), 18);
            }
            Transform ops = null;
            for (var c = 0; c < st.Operations.Count; c++)
            {
                var o = st.Operations[c];
                if (c % 3 == 0) ops = UiKit.Row(left, "OpButtons" + (c == 0 ? "" : (c / 3 + 1).ToString()), 48); // 1 行に 3 つまで
                var name = o.Name;
                UiKit.Button(ops, "Op_" + name, o.Name + (o.ArgNames.Count > 0 ? " " + string.Join(", ", o.ArgNames) : "") + "\n<size=13>" + o.Label + "</size>", () => AddOp(name), 17);
            }
            var edit = UiKit.Row(left, "OpEdit", 42);
            UiKit.Button(edit, "Ops_Undo", "最後の操作を取り消す", UndoOp, 17);
            UiKit.Button(edit, "Ops_Clear", "空に戻す", ClearOps, 17);
            UiKit.Button(edit, "Ops_Random", "乱数で 8 個", RandomOps, 17);
            VariantRow(left, LoadOps);
            if (UsesTable) Table(left);
            OpsList(left);
            InfoColumn(right, true);
        }

        private void OpsList(Transform parent)
        {
            UiKit.Heading(parent, "操作の並び（返す値）");
            opsText = UiKit.Label(parent, "OpsList", "", 18, UiKit.TextColor);
        }

        /// <summary>操作の並びと返す値（再生した所まで）。今の操作に印を付ける。</summary>
        private string OpsText(Trace t, int k)
        {
            var st = Structure;
            if (st == null) return "";
            if (GraphAlgorithm != null) return GraphOpsText(t, k);
            if (StringAlgorithm != null) return StringOpsText(t, k);
            if (MapAlgorithm != null) return MapOpsText(t, k);
            var lines = new List<string>();
            var m = -1;
            for (var j = 0; j < t.Length; j++)
            {
                var e = t.Events[j];
                if (e.Kind == EventKind.Pass) m++;
                if (e.Kind != EventKind.Return) continue;
                var done = j < k;
                var now = k > 0 && t.Events.Take(k).Count(x => x.Kind == EventKind.Pass) - 1 == m;
                lines.Add((now ? "▶ " : "　") + (m + 1) + ". " + e.TextArgs["op"] + (done ? " → " + e.Result : ""));
            }
            return lines.Count == 0 ? "（まだ操作が無い。上のボタンで足す）" : string.Join("\n", lines);
        }

        /// <summary>グラフの操作の並び：init、add_edge（まとめて本数）、調べる操作。今の操作に印。</summary>
        private string GraphOpsText(Trace t, int k)
        {
            var rets = t.Events.Select((e, j) => (e, j)).Where(x => x.e.Kind == EventKind.Return).ToList();
            var passes = t.Events.Take(k).Count(x => x.Kind == EventKind.Pass) - 1; // 今の操作の番号（0 から。始める前は −1）
            var lines = new List<string>();
            var edges = rets.Where(x => x.e.TextArgs["op"].StartsWith("add_edge", StringComparison.Ordinal)).ToList();
            for (var m = 0; m < rets.Count; m++)
            {
                var (e, j) = rets[m];
                var op = e.TextArgs["op"];
                if (op.StartsWith("add_edge", StringComparison.Ordinal))
                {
                    if (m > 0 && rets[m - 1].e.TextArgs["op"].StartsWith("add_edge", StringComparison.Ordinal)) continue;
                    var last = m + edges.Count - 1;
                    var now = passes >= m && passes <= last;
                    lines.Add((now ? "▶ " : "　") + (m + 1) + "〜" + (last + 1) + ". add_edge（辺 " + edges.Count + " 本）" + (now ? "　今：" + rets[passes].e.TextArgs["op"] : ""));
                    continue;
                }
                lines.Add((passes == m ? "▶ " : "　") + (m + 1) + ". " + op + (j < k ? " → " + e.Result : ""));
            }
            return string.Join("\n", lines);
        }

        public void SetOpValue(int x)
        {
            OpValue = Mathf.Clamp(x, 0, 99);
            Refresh();
        }

        public void SetOpParent(int p)
        {
            OpParent = Mathf.Clamp(p, 0, 99);
            Refresh();
        }

        public void SetOpIndex(int i)
        {
            OpIndex = Mathf.Clamp(i, 0, Structure.Capacity);
            Refresh();
        }

        /// <summary>操作を足して実行し直し、足した操作の始まりから再生する。できない操作（ノードを置ける数を超える）は足さずに理由を出す。</summary>
        public void AddOp(string name)
        {
            var st = Structure;
            var o = st.Operations.First(x => x.Name == name);
            if (ExperimentInput.Length >= content.MaxSize)
            {
                OpMessage = "操作は " + content.MaxSize + " 個まで（「最後の操作を取り消す」か「空に戻す」で減らす）。";
                Refresh();
                return;
            }
            var a = o.ArgNames.Count == 0 ? 0 : o.ArgNames[0] == "i" ? OpIndex : o.ArgNames[0] == "p" ? OpParent : OpValue;
            var b = o.ArgNames.Count > 1 ? OpValue : 0;
            var next = ExperimentInput.Append(StructureOps.Encode(o.Code, a, b)).ToArray();
            Trace t;
            try { t = Run(next); }
            catch (InvalidOperationException ex)
            {
                OpMessage = "この操作は足せない：" + ex.Message;
                Refresh();
                return;
            }
            var from = Run(ExperimentInput).Length; // 前の操作までの処理の数（同じ操作なら記録の前半は同じ）
            OpMessage = "";
            ExperimentInput = next;
            Player.Load(t);
            Player.JumpTo(from);
            ShowDevices(from, false);
            Refresh();
            Player.Play();
        }

        public void UndoOp()
        {
            if (ExperimentInput.Length == 0) return;
            ExperimentInput = ExperimentInput.Take(ExperimentInput.Length - 1).ToArray();
            OpMessage = "";
            LoadOps();
        }

        public void ClearOps()
        {
            ExperimentInput = new int[0];
            OpMessage = "";
            LoadOps();
        }

        public void RandomOps()
        {
            ExperimentInput = Structure.RandomOps(new SplitMix64(Seed++), 8, Variant);
            OpMessage = "";
            LoadOps();
        }

        /// <summary>
        /// 実験の入力で実行し直し、最後の状態を出す（データ構造）。書き方を変えてノードを置ける数を超えるときは、
        /// 超えない所まで後ろの操作を外し、外したことを知らせる（黙って変えない）。それ以外の教材は最初から出す。
        /// </summary>
        private void LoadOps()
        {
            if (GraphAlgorithm != null)
            {
                ExperimentInput = Graph.ToOps(GraphAlgorithm, Variant);
                Load(ExperimentInput);
                return;
            }
            if (IsApplied)
            {
                ExperimentInput = AppliedOps();
                Load(ExperimentInput);
                return;
            }
            if (Structure == null) { Load(ExperimentInput); return; }
            var removed = 0;
            while (true)
            {
                try { Run(ExperimentInput); break; }
                catch (InvalidOperationException)
                {
                    ExperimentInput = ExperimentInput.Take(ExperimentInput.Length - 1).ToArray();
                    removed++;
                }
            }
            if (removed > 0) OpMessage = "この書き方ではノードを置ける数を超えるので、最後の操作を " + removed + " 個外した。";
            Load(ExperimentInput);
            Player.JumpTo(Player.Trace.Length);
        }

        /// <summary>コードの画面の入力：データ構造で操作がまだ無ければ例 1 を使う（コードの行を追えるように）。</summary>
        private void LoadCodeInput()
        {
            if (Structure != null && ExperimentInput.Length == 0) Load(ExampleInput(0));
            else LoadOps();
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
            VariantRow(left, () => { BuildCodeLines(); LoadCodeInput(); });
            UiKit.Heading(left, "C言語のコード（今の処理の行が光る。行を押すと説明）");
            BuildCodeLines();
            var tryCode = UiKit.Button(right, "TryCode", "このコードを書き換えて試す（コード実験室）", () => TryCodeRequested?.Invoke(content.Id, Variant), 19);
            UiKit.Height(tryCode, 42f);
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
        private ScrollRect codeScroll;
        private int codeScrolledTo = -1;

        /// <summary>STEP 4 のコードの欄で、行 line（0 から）が見えるように流す。</summary>
        private void ScrollCodeTo(int line)
        {
            if (codeScroll == null || line < 0 || line == codeScrolledTo || line >= codeBacks.Count) return;
            codeScrolledTo = line;
            Canvas.ForceUpdateCanvases();
            var content = codeScroll.content;
            var view = ((RectTransform)codeScroll.transform).rect.height;
            var row = (RectTransform)codeBacks[line].transform;
            var top = -row.anchoredPosition.y - row.rect.height * row.pivot.y;
            var pos = content.anchoredPosition;
            if (top < pos.y) pos.y = Mathf.Max(0f, top - 30f);
            else if (top + row.rect.height > pos.y + view) pos.y = top + row.rect.height - view + 30f;
            content.anchoredPosition = pos;
        }

        /// <summary>STEP 4 のコードの欄が見せている範囲（テスト用。上の端・見える高さ・中身の高さ）。</summary>
        public (float top, float view, float content) CodeScrollState =>
            codeScroll == null ? (0f, 0f, 0f) : (codeScroll.content.anchoredPosition.y, ((RectTransform)codeScroll.transform).rect.height, codeScroll.content.rect.height);

        private void BuildCodeLines()
        {
            // 欄を作り直すと、前の欄は隠してから消す（スマホでは欄ごと隠れていることがあるので、自分の箱が隠れたかで見る）
            if (codeBox == null || !codeBox.parent.parent.gameObject.activeSelf)
            {
                // 長いコード（グラフ・木など 60 行を超えるもの）も読めるよう、流せる欄に並べる（光っている行へ自動で流す）
                var box = UiKit.CreatePanel("Code", left, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.05f, 0.07f, 0.10f, 1f));
                var le = box.gameObject.AddComponent<LayoutElement>();
                le.flexibleHeight = UiKit.Pick(1f, 0f);
                le.minHeight = UiKit.Pick(200f, 300f); // スマホは欄が流れるので、コードの箱は決まった高さ（中は流せる）
                UiKit.MakeColumn(box.rectTransform, 0f, 6);
                codeBox = UiKit.ScrollColumn(box.transform, "CodeScroll", 0f);
                codeScroll = codeBox.parent.GetComponent<ScrollRect>();
                codeScrolledTo = -1;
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
            var scroll = ColumnScroll(left, "QuestionScroll");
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
            // 次の教材へ（監査 X2。順は研究室の端末の一覧、研究室の最後なら案内板の次の研究室）
            if (NextLessonTitle != null)
                UiKit.Height(UiKit.Button(right, "Quiz_NextLesson", "次の教材へ：" + NextLessonTitle, () => NextLessonRequested?.Invoke(), 20), 46);
            else UiKit.Label(right, "Quiz_Last", "これが LAB の最後の教材。", 18, UiKit.SubTextColor);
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
            // データ構造は「処理結果の予測」だけ操作の並びを出す（「次の処理」の問題の Array は操作ではなく中身）
            if (Question.Array != null && !Algorithm.UsesTarget && (Structure == null || QuizKind == QuizKinds.Predict))
            {
                // 再帰の予測は、問題の関数の書き方で出す
                if (RecursionAlgorithm != null && QuizKind == QuizKinds.Predict) Variant = RecursionVariantOf(Question.Array[0]);
                if (GridAlgorithm != null && QuizKind == QuizKinds.Predict) Variant = GridQuestionVariant(Question);
                Load(Question.Array);
            }
            RefreshScore();
        }

        /// <summary>答える（1 問につき最初の 1 回だけ成績に記録する）。</summary>
        public void Answer(string choiceId)
        {
            LastGrade = Question.Grade(choiceId);
            ChosenText = Question.Choices.First(c => c.Id == choiceId).Text;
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
                return QuizKinds.Title(k) + "\u00A0" + s.Correct + "/" + s.Attempts; // 種類と数を別の行に分けない
            })) + (DoneText != null ? "\n" + DoneText() : "");
        }

        // ---------------------------------------------------------------- 表示の更新

        private void Refresh()
        {
            if (Player == null) return;
            var t = Player.Trace;
            var k = Player.Position;
            var state = Player.State;
            var e = Player.LastEvent;
            if (speedText != null) speedText.text = (Small != null ? "×" : "速さ ") + Player.Speed.ToString("0.##", CultureInfo.InvariantCulture) + (Small != null ? "" : " 倍");
            var sizeText = FindLive(left, "SizeText");
            if (sizeText != null) sizeText.text = ExperimentInput.Length + " 個";

            if (narration != null) narration.text = Narration.Describe(content, t, k);
            if (counters != null)
                counters.text = CountText(Player.Counters) + "　（処理 " + k + " / " + t.Length + "）";
            if (variables != null) variables.text = StringAlgorithm != null ? StringVariableText(e) : VariableText(e, state, CellName());
            if (dataLine != null && Structure != null)
                dataLine.text = Structure.Show(state, Variant);
            else if (dataLine != null)
                dataLine.text = "[" + string.Join(", ", state.Values) + "]" + (Algorithm.UsesTarget ? "　x = " + Target : "") +
                                (Device.ShowUnfixed ? "　確定：" + state.FixedFlags.Count(f => f) + " / " + state.Count : "");
            var targetText = FindLive(left, "TargetText");
            if (targetText != null) targetText.text = "x = " + Target;
            if (resultLine != null) resultLine.text = ResultText(t, k);
            if (opsText != null) opsText.text = OpsText(t, k);
            var opValueText = FindLive(left, "OpValueText");
            if (opValueText != null) opValueText.text = "x = " + OpValue;
            var opIndexText = FindLive(left, "OpIndexText");
            if (opIndexText != null) opIndexText.text = "i = " + OpIndex;
            var graphN = FindLive(left, "GraphNText");
            if (graphN != null && Graph != null) graphN.text = "頂点 " + Graph.N + " 個・" + (Graph.Directed ? "有向" : "無向");
            var graphS = FindLive(left, "GraphSText");
            if (graphS != null && Graph != null) graphS.text = GraphAlgorithm.UsesSource(Variant) ? "出発点 s = " + Graph.Source : "（クラスカル法は出発点を使わない）";
            var opParentText = FindLive(left, "OpParentText");
            if (opParentText != null) opParentText.text = "p = " + OpParent;
            RefreshApplied();

            // 2D の表：役割の色と、選んだ位置の枠（同じ記録から作る）
            for (var i = 0; i < cells.Count; i++)
            {
                // ノードで作る書き方では表を使わない（ノードの番号は C のコードに無いので、表は出さない。中身は「データ」の行と 3D の矢印）
                var inRange = i < state.Count && !(Structure != null && Structure.UsesLinks(Variant));
                cellBacks[i].gameObject.SetActive(inRange);
                if (!inRange) continue;
                var arrayName = Structure != null ? Structure.ArrayName(Variant) : "a";
                cells[i].text = "<size=13>" + arrayName + "[" + i + "]</size>\n" + (state.IsEmpty(i) ? "—" : state[i].ToString());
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
                ScrollCodeTo(HighlightedLine);
                for (var i = 0; i < codeBacks.Count; i++)
                    codeBacks[i].color = i == HighlightedLine ? new Color(0.55f, 0.45f, 0.10f, 0.9f) : i == selectedLine ? new Color(0.20f, 0.30f, 0.45f, 0.9f) : Color.clear;
                var noteLine = selectedLine >= 0 ? selectedLine : HighlightedLine;
                if (lineNote != null)
                {
                    var note = noteLine >= 0 ? content.NoteFor(CurrentCode.Lines[noteLine].Trim()) : null;
                    lineNote.text = noteLine < 0 ? NoLineNote(e, content.Text("pass_word", new Dictionary<string, string>()))
                        : note == null ? "（かっこ・空行）" : "<b>" + (noteLine + 1) + " 行目【" + note.Kind + "】</b>\n" + note.Text;
                }
            }
        }

        /// <summary>変数の値（エンジンの記録した値と、その時点の配列）。比べた・入れ替えた 2 つの値も出す。</summary>
        /// <summary>比べた所の呼び方：配列なら配列の名前（a・heap など）、ノードで作る書き方なら null（位置ではなくノードの値を出す）。</summary>
        private string CellName()
        {
            if (Structure == null) return "a";
            if (GraphAlgorithm != null || IsApplied) return ""; // グラフ・第 6 段階：変数の値だけ（頂点ごとの値は装置と「データ」の行）
            if (Structure.UsesLinks(Variant)) return null;
            return Structure.ArrayName(Variant);
        }

        public static string VariableText(AlgoEvent e, ArrayState state, string cell)
        {
            if (e == null || e.Vars.Count == 0) return "—（この処理では、表示する変数の値の変化は無い）";
            var parts = e.Vars.Select(kv => kv.Key + " = " + kv.Value).ToList();
            if (cell == "") return string.Join("　", parts);
            string Cell(int i) => cell == null ? "（" + state[i] + " のノード）" : cell + "[" + i + "] = " + state[i];
            if ((e.Kind == EventKind.Compare || e.Kind == EventKind.Swap) && e.A >= 0 && e.B >= 0 && e.A < state.Count && e.B < state.Count && cell != null)
                parts.Add(Cell(e.A) + "、" + Cell(e.B) + (e.Kind == EventKind.Swap ? "（入れ替えた後）" : ""));
            else if (e.Kind == EventKind.Compare && e.A >= 0 && e.A < state.Count && !state.IsEmpty(e.A))
                parts.Add(cell == null ? "比べたノードの値 = " + state[e.A] : Cell(e.A));
            return string.Join("　", parts);
        }

        /// <summary>
        /// 光る行が無い処理の「行の説明」（監査 T2）。処理の種類ごとに書く（前はどの教材でもソートの「確定・終わり」の文だった）。
        /// passWord は教材の区切りの呼び方（パス・操作・繰り返しなど）。
        /// </summary>
        public static string NoLineNote(AlgoEvent e, string passWord)
        {
            if (e == null) return "まだ始めていない。「1 歩進む」か「再生」で、コードの今の行が光る。";
            switch (e.Kind)
            {
                case EventKind.Pass: return "この処理は、" + (e.A + 1) + " 回目の" + passWord + "の始まりの区切り。コードの特定の行ではない（次の 1 歩から、その" + passWord + "の行が光る）。";
                case EventKind.Fix: return "この処理（確定）は、コードの特定の行ではなく、繰り返しが進んだ結果、この位置の値がもう動かないことを表す。";
                case EventKind.Done: return "この処理（終わり）は、コードの特定の行ではなく、全体が終わって、すべての位置が確定したことを表す。";
                default: return "この処理は、コードの特定の行には当たらない（画面に経過を見せるための区切り）。";
            }
        }

        /// <summary>回数。名前は教材ごと（教材データの counts。数はエンジンの記録のまま）。書き込みは 1 回以上のときだけ。</summary>
        public string CountText(Counters c, string variant = null) => CountText(content, variant ?? Variant, c);

        public static string CountText(AlgorithmContent content, string variant, Counters c) =>
            content.CountText(variant, c.Comparisons, c.Swaps, c.Writes);

        /// <summary>結果と、教材データの計算量の説明（回数はエンジンの記録）。</summary>
        private string ResultText(Trace t, int k)
        {
            var n = t.Initial.Count;
            var cx = content.Variant(Variant).Complexity;
            var word = content.Text("pass_word", new Dictionary<string, string>());
            if (Structure != null)
            {
                var rets = t.Events.Where(x => x.Kind == EventKind.Return).Select(x => x.Result).ToList();
                var s = (OpMessage.Length > 0 ? "<color=#FF8A7A>" + OpMessage + "</color>\n" : "") +
                        "操作 " + rets.Count + " 個\n比較：" + cx.Comparisons + "\n書き込み：" + cx.Swaps + "\n" + cx.Notes;
                // グラフは作る操作（init・add_edge は 0 を返す）を除き、調べる操作の返す値と、そのときの結果を出す
                if (k >= t.Length && rets.Count > 0)
                    s += GraphAlgorithm != null || StringAlgorithm != null || GridAlgorithm != null
                        ? "\n<b>結果：" + StructureOps.Format(Structure, ExperimentInput[ExperimentInput.Length - 1]) + " は " + rets[rets.Count - 1] + " を返す・" + CountText(t.Totals) + "</b>"
                        : "\n<b>結果：返す値 " + string.Join(", ", rets) + "・" + CountText(t.Totals) + "</b>";
                return s;
            }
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
