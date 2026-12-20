using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using ILW.CLang;
using ILW.LearningUI;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.Lab.Runtime
{
    /// <summary>
    /// コード実験室の 1 歩ずつの実行と記憶の図（Phase 6d、設計書 §6）。
    /// 下の並び：実行（1 歩ずつ見ているときは「最後まで」）・止める（「終える」）・最初へ・戻る・1 歩・1 行・再生・遅く・速く。
    /// 1 歩・1 行も、呼んだ関数が長いときは 1 フレームに少しずつ進める（Web 版で固まらないように）。
    /// </summary>
    public sealed partial class CodeLabPanel
    {
        /// <summary>再生の速さ（歩/秒）。</summary>
        public static readonly float[] Speeds = { 1f, 2f, 4f, 8f, 16f };

        /// <summary>翻訳と実行の上限（テストで記録の上限を小さくするために差し替えられる）。</summary>
        public CLimits Limits { get; set; } = CLimits.Default;

        private Button toStartButton, backButton, stepButton, overButton, playButton, slowerButton, fasterButton;
        private Text speedText, memoryHint;
        private RectTransform memoryContent, arrowLayer;
        private StepMode? pending;
        private bool toEnd, playing, freeRun;
        private int speedIndex = 2;
        private float playTimer;
        private string shownKey;
        private bool arrowsDirty;
        private readonly Dictionary<(int obj, int off), RectTransform> cellRects = new Dictionary<(int, int), RectTransform>();
        private readonly Dictionary<int, RectTransform> boxRects = new Dictionary<int, RectTransform>();
        private readonly List<MemCellView> pointerCells = new List<MemCellView>();

        /// <summary>今の記憶の図（1 歩ずつ見ていないときは null）。</summary>
        public MemoryView ShownMemory { get; private set; }
        public bool Playing => playing;
        public bool GoingToEnd => toEnd;
        /// <summary>1 歩・1 行の途中（次のフレームで続ける）。</summary>
        public bool StepPending => pending != null;
        public float Speed => Speeds[speedIndex];
        /// <summary>今の処理の欄の文。</summary>
        public string NarrationShownText => narrationText.text;
        /// <summary>記憶の図に描いている矢印の数。</summary>
        public int ArrowCount { get; private set; }

        // ---------------------------------------------------------------- 枠

        private void BuildMemory(Transform t)
        {
            var box = UiKit.CreatePanel("MemoryColumn", t, new Vector2(EditorRight, 0), new Vector2(MemoryRight, 1), new Vector2(8, 110), new Vector2(-8, -104), UiKit.PanelColor).rectTransform;
            UiKit.MakeColumn(box, 6f, 12);
            UiKit.Heading(box, "記憶の図");
            memoryHint = UiKit.Label(box, "MemoryHint", "", 16, UiKit.SubTextColor);
            memoryContent = UiKit.ScrollColumn(box, "MemoryScroll", 8f);
            arrowLayer = UiKit.CreateRect("Arrows", memoryContent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            arrowLayer.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        }

        private void BuildStepControls(RectTransform controls)
        {
            var small = UiKit.SmallScreen;
            // スマホ：1 歩ずつ見始めるときは、コードの欄（光る行）を出す
            Action code = () => { if (ShownPane == SmallPane.Tools || ShownPane == SmallPane.Results) ShowPane(SmallPane.Code); };
            toStartButton = UiKit.Button(controls, "ToStart", small ? "|◀" : "|◀ 最初へ", ToStartOfRun, small ? 20 : 17);
            backButton = UiKit.Button(controls, "Back", small ? "◀" : "◀ 戻る", StepBack, small ? 20 : 18);
            stepButton = UiKit.Button(controls, "StepInto", small ? "1歩▶" : "1 歩 ▶", () => { code(); StepInto(); }, small ? 20 : 18);
            overButton = UiKit.Button(controls, "StepOver", small ? "1行▶▶" : "1 行 ▶▶", () => { code(); StepOver(); }, small ? 20 : 18);
            playButton = UiKit.Button(controls, "Play", "再生", () => { code(); TogglePlay(); }, small ? 20 : 18);
            slowerButton = UiKit.Button(controls, "Slower", small ? "遅" : "遅く", () => SetSpeed(speedIndex - 1), small ? 20 : 16);
            speedText = UiKit.CreateText("Speed", controls, "", small ? 20 : 16, UiKit.TextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fasterButton = UiKit.Button(controls, "Faster", small ? "速" : "速く", () => SetSpeed(speedIndex + 1), small ? 20 : 16);
        }

        private void RefreshStepControls()
        {
            var debugging = Status == RunStatus.Debugging;
            var idle = debugging && pending == null && !toEnd && !freeRun;
            var running = debugging && machine.State == RunState.Running;
            var canStart = Status != RunStatus.Running && !debugging;
            stepButton.interactable = canStart || (idle && running);
            overButton.interactable = canStart || (idle && running);
            playButton.interactable = canStart || (debugging && running && !toEnd && !freeRun);
            UiKit.SetButtonText(playButton, playing ? UiKit.Pick("一時停止", "停止") : "再生");
            backButton.interactable = idle && machine.BackCount > 0;
            toStartButton.interactable = idle && machine.BackCount > 0;
            slowerButton.interactable = speedIndex > 0;
            fasterButton.interactable = speedIndex < Speeds.Length - 1;
            speedText.text = Speeds[speedIndex].ToString("0", CultureInfo.InvariantCulture) + (Small != null ? "/秒" : " 歩/秒");
        }

        public void SetSpeed(int index)
        {
            speedIndex = Mathf.Clamp(index, 0, Speeds.Length - 1);
            RefreshStepControls();
        }

        // ---------------------------------------------------------------- 操作

        /// <summary>1 歩ずつ見る準備（翻訳して、main の最初の文の前で止める）。翻訳できなければ false。</summary>
        private bool StartSession()
        {
            if (Status == RunStatus.Running) return false;
            ClearResults();
            runSource = editor.text;
            compiled = CRunner.Compile(runSource, Limits);
            if (!compiled.Ok)
            {
                Status = RunStatus.CompileFailed;
                ErrorLine = compiled.Errors.Select(e => e.Line).FirstOrDefault(l => l > 0);
                RefreshAll();
                return false;
            }
            machine = new Machine(compiled.Program, null, Limits);
            machine.StartDebug();
            Status = RunStatus.Debugging;
            editor.DeactivateInputField();
            editor.readOnly = true;
            pending = null;
            toEnd = playing = freeRun = false;
            scrolledLine = 0;
            RefreshAll();
            return true;
        }

        /// <summary>1 歩（関数の中にも入る）。見ていなければ、見る準備だけをする（main の最初の文の前で止まる）。</summary>
        public void StepInto() => Request(StepMode.Into);

        /// <summary>1 行（呼んだ関数の中では止まらない）。</summary>
        public void StepOver() => Request(StepMode.Over);

        private void Request(StepMode mode)
        {
            if (Status != RunStatus.Debugging) { StartSession(); return; }
            if (pending != null || toEnd || freeRun || machine.State != RunState.Running) return;
            playing = false;
            pending = mode;
            var sw = Stopwatch.StartNew();
            var slices = 0;
            AdvancePending(sw, ref slices);
            AfterAdvance();
        }

        public void StepBack()
        {
            if (Status != RunStatus.Debugging || pending != null || toEnd || freeRun) return;
            playing = false;
            machine.Back();
            RefreshAll();
        }

        public void ToStartOfRun()
        {
            if (Status != RunStatus.Debugging || pending != null || toEnd || freeRun) return;
            playing = false;
            machine.ToStart();
            RefreshAll();
        }

        public void TogglePlay()
        {
            if (Status != RunStatus.Debugging)
            {
                if (!StartSession()) return;
                playing = true;
                playTimer = 0f;
                RefreshAll();
                return;
            }
            if (machine.State != RunState.Running) return;
            playing = !playing;
            playTimer = 0f;
            RefreshAll();
        }

        /// <summary>1 歩ずつ見ている途中から、最後まで（記録を続けるので、後から戻れる）。</summary>
        private void ContinueToEnd()
        {
            if (machine.State != RunState.Running || freeRun) return;
            playing = false;
            toEnd = true;
            RefreshAll();
        }

        /// <summary>1 歩ずつ見るのをやめて、書き換えに戻る。</summary>
        private void EndSession()
        {
            pending = null;
            toEnd = playing = freeRun = false;
            editor.readOnly = false;
            if (machine.State == RunState.Finished) { Status = RunStatus.Finished; RunningLine = 0; ErrorLine = 0; }
            else if (machine.State == RunState.Stopped) { Status = RunStatus.Stopped; RunningLine = 0; ErrorLine = machine.Error.Line; }
            else { RunningLine = machine.PausedLine; ErrorLine = 0; Status = RunStatus.Cancelled; }
            RefreshAll();
        }

        private void DebugUpdate()
        {
            var sw = Stopwatch.StartNew();
            var slices = 0;
            var before = machine.Steps;
            if (freeRun)
            {
                do { machine.RunFree(SliceSize); slices++; }
                while (machine.State == RunState.Running && sw.ElapsedMilliseconds < FrameBudgetMs && slices < MaxSlicesPerFrame);
            }
            else if (pending != null) AdvancePending(sw, ref slices);
            else if (toEnd)
            {
                do { machine.Advance(StepMode.Into, SliceSize); slices++; }
                while (machine.State == RunState.Running && !machine.HistoryFull && sw.ElapsedMilliseconds < FrameBudgetMs && slices < MaxSlicesPerFrame);
                if (machine.State != RunState.Running) toEnd = false;
            }
            else if (playing)
            {
                playTimer += Time.deltaTime; // 止める画面（時間 0）の間は進めない
                if (playTimer >= 1f / Speed)
                {
                    playTimer = 0f;
                    pending = StepMode.Into;
                    AdvancePending(sw, ref slices);
                }
            }
            LongestSliceMs = Math.Max(LongestSliceMs, sw.ElapsedMilliseconds);
            LongestSliceSteps = Math.Max(LongestSliceSteps, slices * (long)SliceSize);
            if (machine.Steps != before || slices > 0) AfterAdvance();
        }

        private void AdvancePending(Stopwatch sw, ref int slices)
        {
            var done = false;
            do { done = machine.Advance(pending.Value, SliceSize); slices++; }
            while (!done && sw.ElapsedMilliseconds < FrameBudgetMs && slices < MaxSlicesPerFrame);
            if (done) pending = null;
        }

        private void AfterAdvance()
        {
            // 記録が上限に達したら、記録をやめて最後まで実行し、結果だけ出す（設計書 5 章）
            if (machine.HistoryFull && machine.State == RunState.Running && !freeRun && pending == null)
            {
                freeRun = true;
                playing = toEnd = false;
            }
            if (machine.State != RunState.Running) { playing = false; toEnd = false; freeRun = false; pending = null; }
            RefreshAll();
        }

        // ---------------------------------------------------------------- 表示

        private void SyncDebugLines()
        {
            if (machine.State == RunState.Stopped) { ErrorLine = machine.Error.Line; RunningLine = 0; }
            else if (machine.State == RunState.Running) { ErrorLine = 0; RunningLine = machine.PausedLine; }
            else { ErrorLine = 0; RunningLine = 0; }
        }

        private string DebugStatusText()
        {
            var steps = "（" + machine.HistoryCount.ToString("N0", CultureInfo.InvariantCulture) + " 歩目）";
            if (freeRun || (machine.HistoryFull && machine.State != RunState.Running))
            {
                var head = "記録が上限（" + Limits.MaxHistory.ToString("N0", CultureInfo.InvariantCulture) + " 歩）に達したので、ここからは 1 歩ずつ見られない（長すぎる）。";
                if (machine.State == RunState.Running) return head + "最後まで実行して結果だけ出す… " + machine.Steps.ToString("N0", CultureInfo.InvariantCulture) + " 命令";
                return head + (machine.State == RunState.Finished ? "最後まで実行した。main の戻り値は " + machine.ExitCode + "。" : machine.Error.Line + " 行目で止まった。") + "「■ 終える」で書き換えに戻る。";
            }
            switch (machine.State)
            {
                case RunState.Finished:
                    return "最後まで実行した。main の戻り値は " + machine.ExitCode + "。" + steps + "「◀ 戻る」で前へ戻れる。「■ 終える」で書き換えに戻る。";
                case RunState.Stopped:
                    return machine.Error.Line + " 行目で止まった。" + steps + "「◀ 戻る」で止まる前へ戻れる。";
                default:
                    if (toEnd) return "最後まで実行中… " + steps;
                    if (pending != null) return "呼んだ関数の中を実行中… " + steps;
                    return machine.PausedLine + " 行目" + (machine.JustReturned ? "で止まっている（関数から戻ったところ。式の続きから）。" : "の前で止まっている。") + steps
                           + (machine.HistoryCount == 0 ? "「1 歩 ▶」で 1 つの文を実行する。" : "");
            }
        }

        private string NarrationText()
        {
            if (Status != RunStatus.Debugging)
                return "「1 歩 ▶」で 1 つの文ずつ実行し、何をしたか（読んだ値・入れた値・条件の値・呼び出し）をここに出す。「1 行 ▶▶」は呼んだ関数の中では止まらない。";
            if (machine.HistoryFull) return "記録をやめたので、1 歩ごとの説明は出せない。";
            var lines = machine.LastStepText();
            if (lines.Count == 0) return machine.State == RunState.Running ? "main の最初の文の前で止まっている。" : "";
            const int max = 8;
            if (lines.Count <= max) return string.Join("\n", lines);
            return string.Join("\n", lines.Take(max)) + "\n（ほか " + (lines.Count - max) + " 件）";
        }

        private void RefreshMemory()
        {
            if (Status != RunStatus.Debugging)
            {
                if (shownKey == "none") return;
                shownKey = "none";
                ShownMemory = null;
                ClearMemory();
                memoryHint.text = "「1 歩 ▶」を押すと、変数・配列・malloc した記憶と、関数の呼び出しの積み重ねをここに出す。";
                return;
            }
            var key = machine.GetHashCode() + ":" + machine.HistoryCount + ":" + machine.Steps + ":" + machine.State + ":" + machine.MidStep;
            if (key == shownKey) return;
            // 実行中（最後まで・関数の中）は、1 フレームに 1 回だけ描き直す（重くしない）
            shownKey = key;
            var v = machine.Snapshot();
            ShownMemory = v;
            IReadOnlyList<(int obj, int off, int size)> writes = machine.State == RunState.Running && machine.MidStep ? Array.Empty<(int, int, int)>() : machine.LastWrites();
            ClearMemory();
            memoryHint.text = "？は値を入れる前。黄色はこの 1 歩で書いた所。矢印はポインタが指す先。";

            Section("呼び出し（上が今の関数）");
            foreach (var f in v.Frames)
            {
                var frame = UiKit.CreatePanel("Frame_" + f.Function, memoryContent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.12f, 0.16f, 0.24f, 1f)).rectTransform;
                UiKit.MakeColumn(frame, 4f, 6);
                UiKit.Label(frame, "FrameTitle", f.Function + "（" + f.Line + " 行目）", 17, UiKit.AccentColor);
                if (f.Vars.Count == 0) UiKit.Label(frame, "NoVars", "（変数なし）", 14, UiKit.SubTextColor);
                foreach (var b in f.Vars) Box(frame, b, writes);
            }
            if (v.Frames.Count == 0) UiKit.Label(memoryContent, "NoFrames", machine.State == RunState.Finished ? "（main から戻って、プログラムは終わった）" : "（呼び出しは無い）", 14, UiKit.SubTextColor);
            if (v.HiddenFrames > 0) UiKit.Label(memoryContent, "Hidden", "ほかに下の呼び出しが " + v.HiddenFrames + " 段（表示を省略）", 15, UiKit.WarningColor);
            if (v.Globals.Count > 0)
            {
                Section("グローバル変数");
                foreach (var b in v.Globals) Box(memoryContent, b, writes);
            }
            Section("malloc した記憶");
            if (v.Heap.Count == 0) UiKit.Label(memoryContent, "NoHeap", "（まだ無い）", 14, UiKit.SubTextColor);
            foreach (var b in v.Heap) Box(memoryContent, b, writes);
            if (v.FreedCount > 0) UiKit.Label(memoryContent, "Freed", "free した記憶 " + v.FreedCount + " 個（表示しない）", 14, UiKit.SubTextColor);
            if (pointerCells.Count > MaxArrows) memoryHint.text += "（ポインタが多いので、矢印は上から " + MaxArrows + " 本だけ描く。ほかは「→ #番号」で見る）";
            arrowLayer.SetAsLastSibling();
            arrowsDirty = true;
        }

        private void ClearMemory()
        {
            for (var i = memoryContent.childCount - 1; i >= 0; i--)
            {
                var c = memoryContent.GetChild(i);
                if (c != arrowLayer) Destroy(c.gameObject);
            }
            for (var i = arrowLayer.childCount - 1; i >= 0; i--) Destroy(arrowLayer.GetChild(i).gameObject);
            cellRects.Clear();
            boxRects.Clear();
            pointerCells.Clear();
            ArrowCount = 0;
        }

        private void Section(string title) => UiKit.Label(memoryContent, "Section", title, 18, UiKit.SectionColor);

        private static readonly Color CellColor = new Color(0.07f, 0.09f, 0.13f, 1f);
        private static readonly Color UnsetColor = new Color(0.18f, 0.19f, 0.22f, 1f);
        private static readonly Color PointerColor = new Color(0.10f, 0.20f, 0.32f, 1f);
        private static readonly Color WrittenColor = new Color(0.55f, 0.45f, 0.10f, 1f);

        private void Box(Transform parent, MemBoxView b, IReadOnlyList<(int obj, int off, int size)> writes)
        {
            var color = b.Kind == MemKind.Heap ? new Color(0.16f, 0.13f, 0.22f, 1f) : b.Kind == MemKind.Global ? new Color(0.12f, 0.18f, 0.15f, 1f) : new Color(0.09f, 0.12f, 0.18f, 1f);
            var box = UiKit.CreatePanel("Box_" + b.Title, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, color).rectTransform;
            UiKit.MakeColumn(box, 3f, 5);
            var title = UiKit.Label(box, "BoxTitle", b.Title + "　<color=#9AA8BC>" + b.TypeText + "</color>", 15, UiKit.TextColor);
            boxRects[b.Obj] = title.rectTransform;
            for (var r = 0; r < b.Rows.Count; r++)
            {
                Transform holder = box;
                if (b.RowLabels[r].Length > 0)
                {
                    var row = UiKit.CreateRect("Row", box, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                    var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                    h.spacing = 4; h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
                    var label = UiKit.Label(row, "RowLabel", b.RowLabels[r], 13, UiKit.SubTextColor);
                    label.gameObject.AddComponent<LayoutElement>().preferredWidth = 40;
                    holder = row;
                }
                var grid = UiKit.CreateRect("Cells", holder, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var g = grid.gameObject.AddComponent<GridLayoutGroup>();
                g.cellSize = UiKit.SmallScreen ? new Vector2(120, 70) : new Vector2(70, 42); // スマホは欄が広いので、マスと文字を大きく
                g.spacing = new Vector2(3, 3);
                g.constraint = GridLayoutGroup.Constraint.Flexible;
                g.childAlignment = TextAnchor.UpperLeft;
                grid.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
                foreach (var c in b.Rows[r]) Cell(grid, c, writes);
            }
            if (b.Note != null) UiKit.Label(box, "BoxNote", b.Note, 13, UiKit.WarningColor);
        }

        private void Cell(Transform grid, MemCellView c, IReadOnlyList<(int obj, int off, int size)> writes)
        {
            var written = writes.Any(w => w.obj == c.Obj && w.off < c.Off + c.Size && c.Off < w.off + w.size);
            var bg = written ? WrittenColor : c.Unset ? UnsetColor : c.TargetObj > 0 ? PointerColor : CellColor;
            var cell = UiKit.CreatePanel("Cell_" + c.Obj + "_" + c.Off, grid, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, bg).rectTransform;
            if (c.Label.Length > 0)
            {
                var l = UiKit.CreateText("Label", cell, c.Label, UiKit.Pick(11, 18), UiKit.SubTextColor, TextAnchor.UpperCenter, Vector2.zero, Vector2.one, new Vector2(2, 0), new Vector2(-2, -1));
                l.supportRichText = false;
                l.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
            // スマホ：日本語の文は空白が無いと折り返されず縮むので、区切りで改行する
            var value = UiKit.SmallScreen && c.Value == MemoryView.UnsetBoxText ? "まだ読み書き\nしていない" : c.Value;
            var v = UiKit.CreateText("Value", cell, value, 16, c.Unset ? UiKit.SubTextColor : UiKit.TextColor, c.Label.Length > 0 ? TextAnchor.LowerCenter : TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));
            v.supportRichText = false;
            v.resizeTextForBestFit = true;
            v.resizeTextMinSize = UiKit.Pick(9, 14);
            v.resizeTextMaxSize = UiKit.Pick(16, 22);
            if (c.Label.Length > 0) ((RectTransform)v.transform).offsetMax = new Vector2(-2, UiKit.Pick(-13f, -22f));
            cellRects[(c.Obj, c.Off)] = cell;
            if (c.TargetObj > 0) pointerCells.Add(c);
        }

        /// <summary>ポインタのマスから、指している先のマス（無ければその箱の見出し）へ矢印を描く。並べ終わってから描く。</summary>
        private void DrawArrows()
        {
            arrowsDirty = false;
            Canvas.ForceUpdateCanvases();
            for (var i = arrowLayer.childCount - 1; i >= 0; i--) Destroy(arrowLayer.GetChild(i).gameObject);
            ArrowCount = 0;
            // 箱の上を横切らないよう、右の余白の縦の通り道（矢印ごとに少しずらす）を通して、指す先のマスの右へ入る
            var right = arrowLayer.rect.xMax - 6f;
            foreach (var c in pointerCells.Take(MaxArrows))
            {
                if (!cellRects.TryGetValue((c.Obj, c.Off), out var from)) continue;
                var to = TargetRect(c.TargetObj, c.TargetOff);
                if (to == null || to == from) continue;
                var a = Center(from, out var ha);
                var b = Center(to, out var hb);
                var start = new Vector2(a.x + ha.x, a.y);
                var end = new Vector2(b.x + hb.x, b.y);
                var lane = Mathf.Max(right - 7f * (ArrowCount % 6), Mathf.Max(start.x, end.x) + 10f);
                Line(start, new Vector2(lane, start.y), false);
                Line(new Vector2(lane, start.y), new Vector2(lane, end.y), false);
                Line(new Vector2(lane, end.y), end, true);
                ArrowCount++;
            }
        }

        private RectTransform TargetRect(int obj, int off)
        {
            foreach (var kv in cellRects)
                if (kv.Key.obj == obj && kv.Key.off == off) return kv.Value;
            // マスの途中・終わりを指すときは、その前のいちばん近いマスへ
            RectTransform best = null;
            var bestOff = int.MinValue;
            foreach (var kv in cellRects)
                if (kv.Key.obj == obj && kv.Key.off <= off && kv.Key.off > bestOff) { best = kv.Value; bestOff = kv.Key.off; }
            if (best != null) return best;
            return boxRects.TryGetValue(obj, out var t) ? t : null;
        }

        /// <summary>描く矢印の数の上限（多すぎると図が読めないので、それより後は描かない）。</summary>
        public const int MaxArrows = 24;

        private Vector2 Center(RectTransform r, out Vector2 half)
        {
            var corners = new Vector3[4];
            r.GetWorldCorners(corners);
            var lo = (Vector2)arrowLayer.InverseTransformPoint(corners[0]);
            var hi = (Vector2)arrowLayer.InverseTransformPoint(corners[2]);
            half = (hi - lo) / 2f;
            return (lo + hi) / 2f;
        }

        private static readonly Color ArrowColor = new Color(1f, 0.72f, 0.30f, 0.9f);

        private void Line(Vector2 a, Vector2 b, bool withHead)
        {
            if ((b - a).sqrMagnitude < 0.25f) return;
            Segment(a, b);
            if (!withHead) return;
            // 矢じり：先の点から、線と 30 度の向きに 2 本
            var back = (a - b).normalized * 11f;
            Segment(b, b + (Vector2)(Quaternion.Euler(0, 0, 30) * back));
            Segment(b, b + (Vector2)(Quaternion.Euler(0, 0, -30) * back));
        }

        private void Segment(Vector2 a, Vector2 b)
        {
            var d = b - a;
            var line = UiKit.CreateRect("Arrow", arrowLayer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            line.pivot = new Vector2(0f, 0.5f);
            line.sizeDelta = new Vector2(d.magnitude + 1.5f, 3f);
            line.anchoredPosition = a - arrowLayer.rect.center;
            line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            var img = line.gameObject.AddComponent<Image>();
            img.color = ArrowColor;
            img.raycastTarget = false;
        }
    }
}
