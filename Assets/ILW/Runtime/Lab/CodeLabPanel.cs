using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using ILW.CLang;
using ILW.LearningUI;
using ILW.Save;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.Lab.Runtime
{
    /// <summary>
    /// コード実験室（Phase 6c、設計書 docs/CODE_LAB_DESIGN.md §6・§7）。プログラミング研究室の端末から開く。
    /// C のコードを書いて（打てるのは ASCII だけ：Q7）、ゲームの中の C（ILW.CLang）で実行し、出力・誤り・お知らせを出す。
    /// Web 版はスレッドが使えないので、実行は 1 フレームに少しずつ（<see cref="FrameBudgetMs"/> ミリ秒まで）進める。
    /// 1 歩ずつ進める・戻る・記憶の図は 6d（CodeLabPanel.Debug.cs）。
    /// </summary>
    public sealed partial class CodeLabPanel : MonoBehaviour
    {
        /// <summary>Debugging：1 歩ずつ見ている（実行の結果は Machine.State を見る）。</summary>
        public enum RunStatus { Idle, Running, Finished, Stopped, CompileFailed, Cancelled, Debugging }

        /// <summary>左（コード）・中央（記憶の図）・右（結果）の境目（画面の幅に対する割合）。</summary>
        public const float EditorRight = 0.36f, MemoryRight = 0.66f;

        /// <summary>1 フレームに実行に使う時間の目安（ミリ秒）。これを超えたら次のフレームへ回す。</summary>
        public const int FrameBudgetMs = 8;
        /// <summary>時間を見る間隔（命令の数）。</summary>
        public const int SliceSize = 2000;
        /// <summary>1 フレームの区切りの数の上限（時計が粗い環境でも、1 フレームは 8 万命令まで）。</summary>
        public const int MaxSlicesPerFrame = 40;
        /// <summary>出力の表示に出す最後の文字数（uGUI の Text の頂点の上限のため。省いたことは画面に書く）。</summary>
        public const int OutputShown = 6000;
        public const int CodeFontSize = 20;
        /// <summary>行番号の欄の幅（左に実行した回数、右に行番号）。</summary>
        public const float GutterWidth = 128f;

        private Canvas canvas;
        private InputField editor;
        private Text gutter, lineCounts, statusText, outputText, problemsText, countsText, messageText, slotText;
        private RectTransform viewport, content, highlight, problemColumn;
        private ScrollRect scroll;
        private Button runButton, stopButton, clearButton;
        /// <summary>スマホの欄の切り替え（コード・記憶の図・ひな形と保存・結果。PC では null）。</summary>
        public SmallPanes Small { get; private set; }
        private Text pickerMessage;
        public enum SmallPane { Code, Memory, Tools, Results }
        /// <summary>スマホの上の帯の高さ・下の操作の帯の高さ。</summary>
        public const float SmallTop = 52f, SmallControls = 56f, SmallOutputHeight = 220f;
        public const string Summary = "C のコードを書いて実行する。打てるのは半角の英数字と記号（日本語は貼り付けとひな形のコメントだけ）。入力欄の Esc は入力欄を離れるだけ（書いたものは消えない）。";
        public const string SmallSummary = "Cのコードを書いて実行する。コードの欄を指で触ると、画面の下に打ち込む欄が出る（打ち終わったら「OK」）。日本語はコメントの中だけに書ける。";
        private Text narrationHeading, narrationText;
        private readonly List<Button> problemButtons = new List<Button>();

        private ProgressRecord progress;
        private Func<bool> persist;
        private Machine machine;
        private CompileResult compiled;
        private string runSource;
        private string lastText = "";
        private int lastCaret = -1;
        private int lastEditFrame = -10;
        private int validatedThisFrame, validatedFrame = -1;
        private bool tabTyped, settingCode;
        private string pendingConfirm;
        private bool dirty;

        public event Action CloseRequested;

        public bool IsOpen => canvas != null && canvas.enabled;
        public RunStatus Status { get; private set; }
        public string Code => editor.text;
        public InputField Editor => editor;
        public Machine Machine => machine;
        public CompileResult Compiled => compiled;
        /// <summary>赤く示している行（止まった行・誤りの行。無ければ 0）。</summary>
        public int ErrorLine { get; private set; }
        /// <summary>実行中に光らせている行（無ければ 0）。</summary>
        public int RunningLine { get; private set; }
        /// <summary>これまでの実行で、いちばん長く 1 フレームに実行した時間（ミリ秒。Web 版で固まらないことの確認用）。</summary>
        public long LongestSliceMs { get; private set; }
        public int RunFrames { get; private set; }
        /// <summary>1 フレームに実行した命令の数のいちばん多いもの（上限 SliceSize × MaxSlicesPerFrame）。</summary>
        public long LongestSliceSteps { get; private set; }
        /// <summary>出力の欄に出している文字（見た目のための色の指定を除いたもの）。</summary>
        public string OutputShownText { get; private set; } = "";
        public string ProblemsShownText => problemsText.text;
        public string StatusShownText => statusText.text;
        public string MessageShownText => messageText.text;

        /// <summary>
        /// Esc をこの画面が使った（入力欄を離れるため）。ゲームはこのフレームでは止める画面を出さない。
        /// 入力欄の Esc は「書いたものを戻す」ではなく「入力欄から離れる」だけにしてある（書いたものは消さない）。
        /// </summary>
        public bool ConsumesBack => IsOpen && (editor.isFocused || Time.frameCount - lastEditFrame <= 1);

        public static CodeLabPanel Create()
        {
            var canvas = UiKit.CreateCanvas("CodeLabPanel", 21, compact: true);
            var p = canvas.gameObject.AddComponent<CodeLabPanel>();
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
            UiKit.CreatePanel("Shade", t, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.04f, 0.06f, 0.96f));
            var small = UiKit.SmallScreen;
            var top = UiKit.CreatePanel("TopBar", t, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, small ? -SmallTop : -92), Vector2.zero, UiKit.PanelColor).transform;
            UiKit.CreatePanel("Accent", top, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 4), UiKit.AccentColor);
            if (small)
                UiKit.CreateText("Title", top, "コード実験室", 26, UiKit.TextColor, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(16, 4), new Vector2(-124, -4));
            else
            {
                UiKit.CreateText("Title", top, "コード実験室", 38, UiKit.TextColor, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(0.25f, 1), new Vector2(28, 8), new Vector2(-12, -8));
                UiKit.CreateText("Summary", top, Summary,
                    20, UiKit.SubTextColor, TextAnchor.MiddleLeft, new Vector2(0.25f, 0), new Vector2(1, 1), new Vector2(0, 8), new Vector2(-200, -8));
            }
            var close = UiKit.Button(top, "CloseButton", small ? "閉じる" : "閉じる [Esc]", () => CloseRequested?.Invoke());
            var crt = (RectTransform)close.transform;
            crt.anchorMin = new Vector2(1, 0); crt.anchorMax = new Vector2(1, 1);
            crt.offsetMin = small ? new Vector2(-116, 8) : new Vector2(-180, 20); crt.offsetMax = small ? new Vector2(-8, -8) : new Vector2(-24, -20);

            BuildEditor(t);
            BuildMemory(t);
            BuildRight(t);
            BuildControls(t);
            BuildPicker(t);
            if (small) BuildSmall(t);
        }

        /// <summary>
        /// スマホの並べ方（docs/MOBILE_DESIGN.md M4 案 A）：コード・記憶の図・ひな形と保存・結果を、同じ場所に 1 つずつ出す。
        /// 上にその切り替えのボタン、下に実行と 1 歩ずつの操作。
        /// </summary>
        private void BuildSmall(Transform t)
        {
            var paneTop = SmallTop + 4f;
            var areaTop = paneTop + SmallPanes.ButtonHeight + 6f;
            RectTransform Area(string name)
            {
                var rt = (RectTransform)t.Find(name);
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(8, SmallControls + 4f); rt.offsetMax = new Vector2(-8, -areaTop);
                return rt;
            }
            var panes = new[] { Area("EditorBox"), Area("MemoryColumn"), Area("RightColumn"), Area("ResultsColumn") };
            Area("LessonPickerPanel");
            var controls = (RectTransform)t.Find("Controls");
            controls.anchorMin = Vector2.zero; controls.anchorMax = new Vector2(1, 0);
            controls.offsetMin = new Vector2(8, 6); controls.offsetMax = new Vector2(-8, SmallControls - 2f);
            Small = new SmallPanes(t, paneTop, new[] { "Code", "Memory", "Tools", "Results" }, new[] { "コード", "記憶の図", "ひな形・保存", "結果" }, panes);
        }

        /// <summary>スマホなら欄を出す（PC では何もしない）。</summary>
        private void ShowPane(SmallPane pane)
        {
            if (Small == null) return;
            Small.Show((int)pane);
            if (pane == SmallPane.Memory) arrowsDirty = true; // 隠れている間は並びが決まらないので、出たら描き直す
        }

        /// <summary>今出している欄（PC では null）。</summary>
        public SmallPane? ShownPane => Small == null ? (SmallPane?)null : (SmallPane)Small.Shown;

        private void BuildEditor(Transform t)
        {
            var box = UiKit.CreatePanel("EditorBox", t, new Vector2(0, 0), new Vector2(EditorRight, 1), new Vector2(16, 110), new Vector2(-8, -104), new Color(0.05f, 0.07f, 0.10f, 1f)).rectTransform;
            viewport = UiKit.CreateRect("Viewport", box, Vector2.zero, Vector2.one, new Vector2(4, 4), new Vector2(-4, -4));
            viewport.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);
            viewport.gameObject.AddComponent<RectMask2D>();
            content = UiKit.CreateRect("Content", viewport, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);
            content.pivot = new Vector2(0, 1);
            var row = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childControlWidth = true; row.childControlHeight = true; row.childForceExpandWidth = false; row.childForceExpandHeight = true;
            var fit = content.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 行番号
            var g = UiKit.CreateRect("Gutter", content, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            g.gameObject.AddComponent<LayoutElement>().preferredWidth = GutterWidth;
            gutter = UiKit.CreateText("Numbers", g, "1", CodeFontSize, new Color(0.50f, 0.56f, 0.65f), TextAnchor.UpperRight, Vector2.zero, Vector2.one, new Vector2(0, 8), new Vector2(-10, -8));
            // 行番号の左：その行を実行した回数（1 歩の区切りを通った回数。6e。実行した後と 1 歩ずつ見ている間）
            lineCounts = UiKit.CreateText("LineCounts", g, "", CodeFontSize, new Color(0.95f, 0.75f, 0.35f), TextAnchor.UpperRight, Vector2.zero, Vector2.one, new Vector2(2, 8), new Vector2(-54, -8));
            lineCounts.supportRichText = false;
            lineCounts.horizontalOverflow = HorizontalWrapMode.Overflow;
            lineCounts.verticalOverflow = VerticalWrapMode.Overflow;
            gutter.supportRichText = false;
            gutter.horizontalOverflow = HorizontalWrapMode.Overflow;
            gutter.verticalOverflow = VerticalWrapMode.Overflow;

            // 入力欄（中身の高さに合わせて伸び、外側の ScrollRect で流す）
            var f = UiKit.CreateRect("Editor", content, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            f.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);
            highlight = UiKit.CreateRect("LineHighlight", f, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            highlight.gameObject.AddComponent<Image>().raycastTarget = false;
            highlight.gameObject.SetActive(false);
            var text = UiKit.CreateText("Text", f, "", CodeFontSize, new Color(0.88f, 0.92f, 1f), TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(8, 8), new Vector2(-8, -8));
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            editor = f.gameObject.AddComponent<InputField>();
            editor.textComponent = text;
            editor.lineType = InputField.LineType.MultiLineNewline;
            editor.characterLimit = CLimits.Default.MaxChars;
            editor.caretColor = new Color(1f, 1f, 1f, 0.9f);
            editor.customCaretColor = true;
            editor.selectionColor = new Color(0.30f, 0.50f, 0.90f, 0.45f);
            editor.caretWidth = 2;
            editor.onValidateInput = Validate;
            editor.onValueChanged.AddListener(OnEdited);
            editor.onEndEdit.AddListener(OnEndEdit);
            var le = f.gameObject.AddComponent<LayoutElement>();
            le.minWidth = 600; le.minHeight = 400;

            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.horizontal = true;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;
        }

        private void BuildRight(Transform t)
        {
            var small = UiKit.SmallScreen;
            var column = UiKit.CreatePanel("RightColumn", t, new Vector2(MemoryRight, 0), new Vector2(1, 1), new Vector2(8, 40), new Vector2(-16, -104), UiKit.PanelColor).rectTransform;
            UiKit.MakeColumn(column, 6f, 14);
            // スマホ：ひな形・保存は流せる列に（使い方の文も、上の帯の代わりにここへ）
            var right = column;
            if (small)
            {
                right = UiKit.ScrollColumn(column, "ToolsScroll", 6f);
                UiKit.Label(right, "Summary", SmallSummary, 18, UiKit.SubTextColor);
            }
            UiKit.Heading(right, "ひな形（読み込んで書き換える）");
            // スマホ：欄の幅いっぱいを使い、ボタンを大きく（文字が縮みすぎないように）
            var cell = small ? new Vector2(340, 46) : new Vector2(196, 38);
            var grid = UiKit.Grid(right, "Samples", cell, 3, 5);
            UiKit.Height(grid, Mathf.CeilToInt(CodeSamples.All.Count / 3f) * (cell.y + 5f));
            foreach (var s in CodeSamples.All)
            {
                var sample = s;
                UiKit.Button(grid.transform, "Sample_" + s.Id, s.Title, () => { LoadSample(sample.Id); ShowPane(SmallPane.Code); }, small ? 20 : 16);
            }
            var saveRow = UiKit.Row(right, "SaveRow", UiKit.Pick(40f, 46f));
            for (var i = 0; i < ProgressRecord.CodeSlots.Count; i++)
            {
                var slot = i;
                UiKit.Button(saveRow, "Save_" + (i + 1), "保存 " + (i + 1), () => SaveSlot(slot), UiKit.Pick(16, 20));
            }
            for (var i = 0; i < ProgressRecord.CodeSlots.Count; i++)
            {
                var slot = i;
                UiKit.Button(saveRow, "Load_" + (i + 1), "読込 " + (i + 1), () => { LoadSlot(slot); ShowPane(SmallPane.Code); }, UiKit.Pick(16, 20));
            }
            slotText = UiKit.Label(right, "Slots", "", 16, UiKit.SubTextColor);
            BuildLessonControls(right);
            messageText = UiKit.Label(right, "Message", "", 18, UiKit.WarningColor);

            if (small)
            {
                // スマホ：結果は別の欄に
                // 説明・誤りの一覧で出力の箱が押しつぶされないよう、上下に流せる列にして、出力の箱には高さを持たせる
                var results = UiKit.CreatePanel("ResultsColumn", t, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UiKit.PanelColor).rectTransform;
                UiKit.MakeColumn(results, 6f, 14);
                right = UiKit.ScrollColumn(results, "ResultsScroll", 6f);
            }
            UiKit.Heading(right, "実行の結果");
            statusText = UiKit.Label(right, "Status", "", 19, UiKit.TextColor);
            narrationHeading = UiKit.Heading(right, "今の処理（最後の 1 歩でしたこと）");
            narrationText = UiKit.Label(right, "Narration", "", 17, new Color(0.85f, 0.92f, 1f));
            narrationText.supportRichText = false;
            if (small) clearButton = UiKit.Height(UiKit.Button(right, "Clear", "出力を消す", ClearResults, 18), 40f); // 下の操作の帯に入りきらないので、結果の欄に置く
            var outBox = UiKit.CreatePanel("OutputBox", right, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.05f, 1f));
            var outLayout = outBox.gameObject.AddComponent<LayoutElement>();
            outLayout.flexibleHeight = small ? 0f : 1f;
            if (small) { outLayout.minHeight = SmallOutputHeight; outLayout.preferredHeight = SmallOutputHeight; }
            var outScroll = UiKit.ScrollColumn(outBox.transform, "OutputScroll", 0f);
            outputText = UiKit.Label(outScroll, "Output", "", 18, new Color(0.85f, 1f, 0.85f));
            outputText.supportRichText = true; // 空白を数字と同じ幅にするため（Monospaced を見る）
            outputText.horizontalOverflow = HorizontalWrapMode.Wrap;

            UiKit.Heading(right, "誤り・お知らせ（押すとその行へ）");
            problemColumn = UiKit.CreateRect("ProblemButtons", right, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.MakeColumn(problemColumn, 4f);
            problemsText = UiKit.Label(right, "Problems", "", 18, UiKit.TextColor);
            countsText = UiKit.Label(right, "Counts", "", 17, UiKit.SubTextColor);
        }

        private void BuildControls(Transform t)
        {
            var controls = UiKit.CreatePanel("Controls", t, new Vector2(0, 0), new Vector2(MemoryRight, 0), new Vector2(16, 40), new Vector2(-8, 102), UiKit.PanelColor).rectTransform;
            var c = controls.gameObject.AddComponent<HorizontalLayoutGroup>();
            c.spacing = 5; c.padding = new RectOffset(8, 8, 6, 6); c.childControlWidth = true; c.childControlHeight = true; c.childForceExpandWidth = true; c.childForceExpandHeight = true;
            if (UiKit.SmallScreen) { c.spacing = 4; c.padding = new RectOffset(4, 4, 4, 4); }
            runButton = UiKit.Button(controls, "Run", "▶ 実行", () => { Run(); ShowPane(SmallPane.Results); }, 20);
            stopButton = UiKit.Button(controls, "Stop", "■ 止める", Cancel, 20);
            BuildStepControls(controls);
            if (!UiKit.SmallScreen) clearButton = UiKit.Button(controls, "Clear", "出力を消す", ClearResults, 17);
        }

        // ---------------------------------------------------------------- 開く・閉じる

        /// <summary>開く。record にコードを保存し、persist で保存データを書き出す。書きかけのコードは閉じても（ゲームを終えるまで）残る。</summary>
        public void Open(ProgressRecord record, Func<bool> persistRecord)
        {
            progress = record ?? throw new ArgumentNullException(nameof(record));
            persist = persistRecord;
            canvas.enabled = true;
            pendingConfirm = null;
            if (editor.text.Length == 0) LoadSampleNow(CodeSamples.All[0]);
            messageText.text = "";
            RefreshSlots();
            RefreshAll();
        }

        public void Close()
        {
            if (Status == RunStatus.Running || Status == RunStatus.Debugging) Cancel();
            StoreLesson();
            ShowPicker(false);
            editor.DeactivateInputField();
            canvas.enabled = false;
        }

        // ---------------------------------------------------------------- 入力

        /// <summary>打てる文字は ASCII だけ（Q7）。貼り付け（Ctrl+V）のときだけ日本語なども受け付ける。Tab は空白 4 つにする。</summary>
        private char Validate(string text, int index, char c)
        {
            // ゲームが入れるコード（ひな形・保存・教材のコード）は、日本語のコメントもそのまま入れる（uGUI は代入にも検査を通すため）
            if (settingCode) return c == '\r' ? '\0' : c;
            if (validatedFrame != Time.frameCount) { validatedFrame = Time.frameCount; validatedThisFrame = 0; tabTyped = false; }
            validatedThisFrame++;
            c = CodeInput.Straighten(c); // スマホのキーボードの “ ” ‘ ’ は半角の " ' にする
            if (c == CodeInput.LongDash) return c; // 「--」が変わったもの。OnEdited で「--」に戻す
            if (c == '\t') { tabTyped = validatedThisFrame == 1; return ' '; }
            if (c == '\n' || (c >= 0x20 && c < 0x7F)) return c;
            if (c == '\r') return '\n';
            // スマホ：画面の下の入力欄から、全部の文字がまとめて入り直す（日本語のコメントも）。貼り付けと同じに受け付ける
            if (Pasting() || TouchTyping) return c < 0x20 ? '\0' : c;
            messageText.text = "打てるのは半角の英数字と記号だけ（日本語はひな形のコメントか、貼り付けで入れる）。";
            return '\0';
        }

        /// <summary>今、貼り付け（Ctrl+V）をしている（入力装置を読むのはゲームの中心だけなので、外から渡す）。null なら貼り付けを見分けない。</summary>
        public Func<bool> PasteHeld { get; set; }

        private bool Pasting() => PasteHeld != null && PasteHeld();

        /// <summary>スマホのキーボードで打っている（タッチの画面、または画面のキーボードを使っている）。</summary>
        private bool TouchTyping => UiKit.SmallScreen || editor.touchScreenKeyboard != null;

        private void OnEdited(string text)
        {
            if (editor.wasCanceled) return; // Esc で戻された値は使わない（OnEndEdit で戻す）
            if (!settingCode && text.IndexOf(CodeInput.LongDash) >= 0)
            {
                // スマホのキーボードが「--」を「—」に変えたもの：「--」に戻す（文字の位置はその分だけ後ろへ）
                var caret = editor.caretPosition + CodeInput.DashesBefore(text, editor.caretPosition);
                settingCode = true;
                try { editor.text = CodeInput.ExpandDashes(text); }
                finally { settingCode = false; }
                editor.caretPosition = Mathf.Min(caret, editor.text.Length);
                OnEdited(editor.text);
                return;
            }
            lastText = text;
            lastEditFrame = Time.frameCount;
            dirty = true;
            pendingConfirm = null;
            messageText.text = ""; // 前のひな形・保存の知らせは、書き換えたら消す
            if (Status != RunStatus.Running && (ErrorLine != 0 || RunningLine != 0))
            {
                // 書き換えると行がずれるので、前の実行の印は消す（結果の文は残す）
                ErrorLine = 0; RunningLine = 0;
            }
            RefreshGutter();
            RefreshSource();
        }

        private void OnEndEdit(string text)
        {
            lastEditFrame = Time.frameCount;
            if (editor.wasCanceled && text != lastText)
            {
                settingCode = true;
                try { editor.SetTextWithoutNotify(lastText); }
                finally { settingCode = false; }
            }
            RefreshGutter();
        }

        // ---------------------------------------------------------------- 実行

        public void Run()
        {
            if (Status == RunStatus.Running) return;
            if (Status == RunStatus.Debugging) { ContinueToEnd(); return; }
            StoreLesson();
            ClearResults();
            runSource = editor.text;
            compiled = CRunner.Compile(runSource, CLimits.Default);
            if (!compiled.Ok)
            {
                Status = RunStatus.CompileFailed;
                ErrorLine = compiled.Errors.Select(e => e.Line).FirstOrDefault(l => l > 0);
                RefreshAll();
                return;
            }
            machine = new Machine(compiled.Program, null, CLimits.Default);
            Status = RunStatus.Running;
            editor.DeactivateInputField();
            editor.readOnly = true;
            LongestSliceMs = 0;
            LongestSliceSteps = 0;
            RunFrames = 0;
            RefreshAll();
        }

        /// <summary>実行を途中でやめる（止めた行を光らせたまま残す）。</summary>
        public void Cancel()
        {
            if (Status == RunStatus.Debugging) { EndSession(); return; }
            if (Status != RunStatus.Running) return;
            Status = RunStatus.Cancelled;
            editor.readOnly = false;
            RunningLine = machine.CurrentLine;
            RefreshAll();
        }

        public void ClearResults()
        {
            if (Status == RunStatus.Running || Status == RunStatus.Debugging) return;
            Status = RunStatus.Idle;
            machine = null;
            compiled = null;
            ErrorLine = 0;
            RunningLine = 0;
            RefreshAll();
        }

        private void Update()
        {
            if (!IsOpen) return;
            if (Status == RunStatus.Running) Step();
            else if (Status == RunStatus.Debugging) DebugUpdate();
        }

        private void Step()
        {
            var sw = Stopwatch.StartNew();
            var slices = 0;
            do { machine.Run(SliceSize); slices++; }
            while (machine.State == RunState.Running && sw.ElapsedMilliseconds < FrameBudgetMs && slices < MaxSlicesPerFrame);
            LongestSliceSteps = Math.Max(LongestSliceSteps, slices * (long)SliceSize);
            LongestSliceMs = Math.Max(LongestSliceMs, sw.ElapsedMilliseconds);
            RunFrames++;
            if (machine.State == RunState.Running) RunningLine = machine.CurrentLine;
            else
            {
                editor.readOnly = false;
                Status = machine.State == RunState.Finished ? RunStatus.Finished : RunStatus.Stopped;
                RunningLine = 0;
                ErrorLine = Status == RunStatus.Stopped ? machine.Error.Line : 0;
            }
            RefreshAll();
        }

        // ---------------------------------------------------------------- ひな形・保存

        /// <summary>ひな形を読み込む。書き換えたコードがあるときは、もう一度押したときだけ読み込む（書いたものを黙って消さない）。</summary>
        public void LoadSample(string id)
        {
            var s = CodeSamples.All.First(x => x.Id == id);
            if (!Confirm("sample:" + id, "今のコードは消えます。読み込むなら、もう一度「" + s.Title + "」を押す（残すなら先に保存）。")) return;
            LoadSampleNow(s);
            messageText.text = "ひな形「" + s.Title + "」：" + s.Note;
        }

        private void LoadSampleNow(CodeSample s) => SetCode(s.Source);

        public void SaveSlot(int slot)
        {
            var name = ProgressRecord.CodeSlots[slot];
            var old = progress.Code(name);
            if (old != null && old != editor.text && pendingConfirm != "save:" + slot)
            {
                pendingConfirm = "save:" + slot;
                messageText.text = "保存 " + (slot + 1) + " には別のコードがあります。上書きするなら、もう一度「保存 " + (slot + 1) + "」を押す。";
                return;
            }
            pendingConfirm = null;
            progress.SetCode(name, editor.text);
            var written = persist == null || persist();
            dirty = false;
            messageText.text = written
                ? "保存 " + (slot + 1) + " に保存しました（" + LineCount(editor.text) + " 行）。"
                : "保存 " + (slot + 1) + " に入れましたが、保存データのファイルに書けませんでした（画面左上の知らせを見る）。ゲームを終えると消えます。";
            RefreshSlots();
        }

        public void LoadSlot(int slot)
        {
            var code = progress.Code(ProgressRecord.CodeSlots[slot]);
            if (code == null) { pendingConfirm = null; messageText.text = "保存 " + (slot + 1) + " はまだ空です。"; return; }
            if (!Confirm("load:" + slot, "今のコードは消えます。読み込むなら、もう一度「読込 " + (slot + 1) + "」を押す。")) return;
            SetCode(code);
            messageText.text = "保存 " + (slot + 1) + " を読み込みました。";
        }

        /// <summary>今のコードを消す操作の確かめ。書き換えていなければすぐ true。</summary>
        private bool Confirm(string key, string message)
        {
            if (Status == RunStatus.Running || Status == RunStatus.Debugging) { messageText.text = "実行中は読み込めません（先に「止める」）。"; return false; }
            if (CurrentLesson != null)
            {
                // 教材のコードは、書き換えたものを教材の変種ごとに自動で保存するので、確かめずに離れてよい
                StoreLesson();
                pendingConfirm = null;
                return true;
            }
            if (!dirty || pendingConfirm == key) { pendingConfirm = null; return true; }
            pendingConfirm = key;
            messageText.text = message;
            return false;
        }

        private void SetCode(string code)
        {
            ClearResults();
            CurrentLesson = null;
            settingCode = true;
            try { editor.text = code.Replace("\r\n", "\n"); }
            finally { settingCode = false; }
            lastText = editor.text;
            dirty = false;
            content.anchoredPosition = Vector2.zero;
            RefreshGutter();
        }

        /// <summary>行へ移る（誤りの一覧から）。入力欄のその行の頭に文字の位置を置く。</summary>
        public void GoToLine(int line)
        {
            if (line <= 0) return;
            var text = editor.text;
            var pos = 0;
            for (var l = 1; l < line && pos < text.Length; pos++) if (text[pos] == '\n') l++;
            ShowPane(SmallPane.Code);
            ScrollTo(line);
            if (editor.readOnly) return;
            pendingCaret = pos; // 入力欄が使えるようになってから置く（LateUpdate）
            editor.ActivateInputField();
        }

        private int pendingCaret = -1;
        private int scrolledLine;
        private string measuredText;
        private float measuredWidth;

        /// <summary>入力欄の、いちばん長い行の幅（折り返さないときの幅）。</summary>
        public float LongestLineWidth()
        {
            if (measuredText == editor.text) return measuredWidth;
            var text = editor.textComponent;
            var settings = text.GetGenerationSettings(new Vector2(100000f, 100000f));
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            settings.scaleFactor = 1f;
            measuredText = editor.text;
            measuredWidth = text.cachedTextGeneratorForLayout.GetPreferredWidth(measuredText, settings);
            return measuredWidth;
        }

        /// <summary>入力欄の文字が今、何行に並んでいるか（折り返していなければコードの行の数と同じ）。</summary>
        public int DisplayedRows() => editor.textComponent.cachedTextGenerator.lineCount;

        // ---------------------------------------------------------------- 表示

        private void RefreshSlots()
        {
            slotText.text = string.Join("　", ProgressRecord.CodeSlots.Select((s, i) =>
            {
                var c = progress?.Code(s);
                return "保存 " + (i + 1) + "：" + (c == null ? "空" : LineCount(c) + " 行");
            })) + "\n（保存しないと、ゲームを終えると消えます）"; // 1 行に収まらないので、初めから 2 行にする（下のボタンに重ならない）
        }

        private static int LineCount(string s) => s.Length == 0 ? 0 : s.Split('\n').Length;

        private void RefreshAll()
        {
            if (Status == RunStatus.Debugging) SyncDebugLines();
            runButton.interactable = Status != RunStatus.Running && !(Status == RunStatus.Debugging && (machine.State != RunState.Running || toEnd));
            UiKit.SetButtonText(runButton, Status == RunStatus.Debugging ? UiKit.Pick("▶ 最後まで", "▶最後へ") : "▶ 実行");
            stopButton.interactable = Status == RunStatus.Running || Status == RunStatus.Debugging;
            UiKit.SetButtonText(stopButton, Status == RunStatus.Debugging ? "■ 終える" : "■ 止める");
            clearButton.interactable = Status != RunStatus.Running && Status != RunStatus.Debugging;
            RefreshStepControls();
            RefreshSource();
            statusText.text = StatusText();
            narrationText.text = NarrationText();
            RefreshMemory();
            OutputShownText = OutputText();
            outputText.text = Monospaced(OutputShownText);
            RefreshProblems();
            countsText.text = CountsText();
            RefreshGutter();
        }

        private string StatusText()
        {
            switch (Status)
            {
                case RunStatus.Idle: return "まだ実行していません。「▶ 実行」で翻訳して実行します。";
                case RunStatus.Running: return "実行中… " + machine.Steps.ToString("N0", CultureInfo.InvariantCulture) + " 命令（" + machine.CurrentLine + " 行目）";
                case RunStatus.Finished: return "最後まで実行しました。main の戻り値は " + machine.ExitCode + "。";
                case RunStatus.Stopped: return "実行の途中で止まりました（" + machine.Error.Line + " 行目）。";
                case RunStatus.CompileFailed: return "翻訳できませんでした（実行していません）。誤り " + compiled.Errors.Count + " 件。";
                case RunStatus.Cancelled: return "「止める」で実行をやめました（" + RunningLine + " 行目）。";
                case RunStatus.Debugging: return DebugStatusText();
                default: return "";
            }
        }

        private string OutputText()
        {
            if (machine == null) return "";
            var o = machine.Output;
            if (o.Length == 0) return Status == RunStatus.Running ? "" : "（出力はありません）";
            if (o.Length <= OutputShown) return o;
            return "（前の " + (o.Length - OutputShown) + " 文字は表示を省いています。出力の上限は " + CLimits.Default.MaxOutput + " バイト）\n" + o.Substring(o.Length - OutputShown);
        }

        /// <summary>
        /// 出力を表示用にする。同梱のフォントは数字の幅がそろっている（どれも 0.555 文字分）が空白は狭い（0.224）ので、
        /// 空白を見えない「0」にして、printf("%3d") などの表の列をそろえる。タブは見えない「0」4 つ。
        /// 出力の「&lt;」は色などの指定と読まれないよう、直後に空の指定を挟む。
        /// </summary>
        public static string Monospaced(string s)
        {
            var sb = new StringBuilder(s.Length + 32);
            var i = 0;
            while (i < s.Length)
            {
                var c = s[i];
                if (c == ' ' || c == '\t')
                {
                    var n = 0;
                    while (i < s.Length && (s[i] == ' ' || s[i] == '\t')) { n += s[i] == '\t' ? 4 : 1; i++; }
                    sb.Append("<color=#00000000>").Append('0', n).Append("</color>");
                    continue;
                }
                sb.Append(c);
                if (c == '<') sb.Append("<b></b>");
                i++;
            }
            return sb.ToString();
        }

        private void RefreshProblems()
        {
            foreach (var b in problemButtons) Destroy(b.gameObject);
            problemButtons.Clear();
            var lines = new List<CDiagnostic>();
            if (Status == RunStatus.CompileFailed) lines.AddRange(compiled.Errors);
            if (Status == RunStatus.Stopped || (Status == RunStatus.Debugging && machine.State == RunState.Stopped)) lines.Add(machine.Error);
            foreach (var d in lines.Take(8))
            {
                var line = d.Line;
                var b = UiKit.Button(problemColumn, "Problem_" + problemButtons.Count, d.ToString(), () => GoToLine(line), 17);
                var label = b.GetComponentInChildren<Text>();
                label.alignment = TextAnchor.MiddleLeft;
                label.resizeTextForBestFit = false;
                label.fontSize = 17;
                label.supportRichText = false;
                UiKit.SetButtonColor(b, new Color(0.40f, 0.12f, 0.14f, 1f));
                UiKit.Height(b, Mathf.Clamp(26f * Mathf.Ceil(d.ToString().Length / 44f), 34f, 110f));
                problemButtons.Add(b);
            }
            var sb = new StringBuilder();
            if (lines.Count > 8) sb.Append("ほかに " + (lines.Count - 8) + " 件\n");
            if (machine != null && Status != RunStatus.Running)
                foreach (var n in machine.Notes) sb.Append("お知らせ：").Append(n).Append('\n');
            var finished = Status == RunStatus.Finished || (Status == RunStatus.Debugging && machine.State == RunState.Finished);
            if (finished && machine.Notes.Count == 0) sb.Append("誤り・お知らせはありません。");
            problemsText.text = sb.ToString().TrimEnd('\n');
        }

        private string CountsText()
        {
            if (machine == null) return "";
            var top = machine.LineCounts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).Take(3)
                .Select(kv => kv.Key + " 行目 " + kv.Value.ToString("N0", CultureInfo.InvariantCulture) + " 回");
            return "実行した命令 " + machine.Steps.ToString("N0", CultureInfo.InvariantCulture) + "（上限 " + CLimits.Default.MaxSteps.ToString("N0", CultureInfo.InvariantCulture) + "）\n"
                + "よく実行した行：" + string.Join("、", top) + "\n"
                + "行番号の左の数：その行を実行した回数（1 歩の区切りを通った回数。if・while の行は条件を調べた回数、for の行は初め・条件・更新をそれぞれ数え、宣言は変数ごとに数える）";
        }

        private void RefreshGutter()
        {
            var n = Math.Max(1, editor.text.Split('\n').Length);
            if (gutter.text.Length == 0 || gutter.text.Split('\n').Length != n)
                gutter.text = string.Join("\n", Enumerable.Range(1, n).Select(i => i.ToString(CultureInfo.InvariantCulture)));
            lineCounts.text = LineCountsText(n);
            var line = ErrorLine != 0 ? ErrorLine : RunningLine;
            highlight.gameObject.SetActive(line > 0);
            if (line > 0)
            {
                highlight.GetComponent<Image>().color = ErrorLine != 0 ? new Color(0.85f, 0.20f, 0.22f, 0.35f) : new Color(0.40f, 0.68f, 1f, 0.30f);
                var h = LineHeight();
                highlight.offsetMin = new Vector2(0, -8 - h * line);
                highlight.offsetMax = new Vector2(0, -8 - h * (line - 1));
            }
        }

        /// <summary>1 行の高さ（入力欄の文字の並べ方から求める。まだ並べていなければフォントの大きさから）。</summary>
        private float LineHeight()
        {
            var text = editor.textComponent;
            var gen = text.cachedTextGenerator;
            if (gen != null && gen.lineCount >= 2)
            {
                var ppu = text.pixelsPerUnit;
                return (gen.lines[0].topY - gen.lines[1].topY) / ppu;
            }
            return text.font != null ? text.font.lineHeight * CodeFontSize / text.font.fontSize : CodeFontSize * 1.2f;
        }

        private void ScrollTo(int line)
        {
            var h = LineHeight();
            var y = 8 + h * (line - 1);
            var view = viewport.rect.height;
            var pos = content.anchoredPosition;
            if (y < pos.y) pos.y = y;
            else if (y + h > pos.y + view) pos.y = y + h - view;
            content.anchoredPosition = pos;
        }

        private void LateUpdate()
        {
            if (!IsOpen) return;
            // 入力欄の幅・高さを見える範囲より小さくしない（どこを押しても入力できるように）
            var le = editor.GetComponent<LayoutElement>();
            // uGUI の複数行の入力欄はいつも折り返すので、いちばん長い行より広くして折り返さないようにする
            // （折り返すと行番号・回数・光らせる行がずれる。横は流して見る）
            var w = Mathf.Max(200f, viewport.rect.width - GutterWidth, LongestLineWidth() + 24f);
            if (!Mathf.Approximately(le.minWidth, w)) le.minWidth = w;
            if (!Mathf.Approximately(le.minHeight, viewport.rect.height)) le.minHeight = viewport.rect.height;
            if (tabTyped && validatedFrame == Time.frameCount && editor.isFocused)
            {
                tabTyped = false;
                var p = editor.caretPosition;
                settingCode = true;
                try { editor.text = editor.text.Insert(p, "   "); }
                finally { settingCode = false; }
                editor.caretPosition = p + 3;
                editor.selectionAnchorPosition = editor.selectionFocusPosition = p + 3;
            }
            if (editor.isFocused)
            {
                lastEditFrame = Time.frameCount;
                if (pendingCaret >= 0)
                {
                    editor.caretPosition = Mathf.Min(pendingCaret, editor.text.Length);
                    editor.selectionAnchorPosition = editor.selectionFocusPosition = editor.caretPosition;
                    pendingCaret = -1;
                }
                if (editor.caretPosition != lastCaret)
                {
                    lastCaret = editor.caretPosition;
                    var text = editor.text;
                    var line = 1;
                    for (var i = 0; i < lastCaret && i < text.Length; i++) if (text[i] == '\n') line++;
                    ScrollTo(line);
                }
            }
            else if (RunningLine > 0 && (Status == RunStatus.Running || Status == RunStatus.Debugging) && RunningLine != scrolledLine) { scrolledLine = RunningLine; ScrollTo(RunningLine); }
            if (arrowsDirty && arrowLayer.gameObject.activeInHierarchy) DrawArrows();
            if (pickerMessage != null && pickerMessage.text != messageText.text) pickerMessage.text = messageText.text; // スマホで記憶の図が隠れている間は、出てから描く
        }
    }
}
