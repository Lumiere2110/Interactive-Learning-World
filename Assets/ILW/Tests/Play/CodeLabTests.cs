using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.CLang;
using ILW.Game;
using ILW.Lab.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>
    /// 第 6 段階 6c：プログラミング研究室の端末からコード実験室を開き、ひな形を実行して出力が出る・誤りの行が赤くなる・
    /// 終わらないコードが 1 フレームずつ（固まらずに）進んで上限で止まる・「止める」でやめられる・保存と読み込みができる・
    /// 入力欄の Esc で書いたものが消えないこと。
    /// </summary>
    [Timeout(600000)]
    public class CodeLabTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;
        private CodeLabPanel P => game.CodeLab;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            GameBootstrap.FacilityOverride = GameBootstrap.Facility.AlgorithmLab;
            GameBootstrap.SceneLoader = _ => { };
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.ReadDeviceInput = false;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;
            GameBootstrap.FacilityOverride = null;
            GameBootstrap.SceneLoader = name => SceneManager.LoadScene(name);
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        private void Press(string name)
        {
            var b = P.FindButton(name) ?? game.Menus.FindButton(name);
            Assert.IsNotNull(b, "ボタン " + name + " が画面にある");
            Assert.IsTrue(b.interactable, "ボタン " + name + " が押せる");
            b.onClick.Invoke();
        }

        private void Open()
        {
            game.UseTerminal(game.Lab.TerminalOf("programming"));
            Press("Pick_" + GameBootstrap.CodeLabChoice.Value);
            Assert.AreEqual(GameState.InLesson, game.States.State);
            Assert.IsTrue(P.IsOpen);
        }

        private IEnumerator RunToEnd(int maxFrames = 2000)
        {
            Press("Run");
            for (var i = 0; i < maxFrames && P.Status == CodeLabPanel.RunStatus.Running; i++) yield return null;
            Assert.AreNotEqual(CodeLabPanel.RunStatus.Running, P.Status, "実行が終わらない");
        }

        private static string Sample(string id) => CodeSamples.All.Single(s => s.Id == id).Source;

        [UnityTest]
        public IEnumerator 端末から開くと最初のひな形が入っていて_実行すると出力が出る()
        {
            Open();
            Assert.AreEqual(Sample("hello"), P.Code);
            Assert.AreEqual(CodeLabPanel.RunStatus.Idle, P.Status);
            yield return RunToEnd();
            Assert.AreEqual(CodeLabPanel.RunStatus.Finished, P.Status);
            StringAssert.Contains("Hello, C!\nyear = 2026\n1 + 2 = 3\n", P.OutputShownText);
            StringAssert.Contains("main の戻り値は 0", P.StatusShownText);
            StringAssert.Contains("誤り・お知らせはありません", P.ProblemsShownText);
            Assert.AreEqual(0, P.ErrorLine);
            Press("CloseButton");
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.IsFalse(P.IsOpen);
        }

        [UnityTest]
        public IEnumerator 配列の外を読むと止まり_その行が赤くなり_誤りを押すとその行へ行く()
        {
            Open();
            Press("Sample_bug-array");
            Assert.AreEqual(Sample("bug-array"), P.Code, "書き換えていないので 1 回で読み込む");
            yield return RunToEnd();
            Assert.AreEqual(CodeLabPanel.RunStatus.Stopped, P.Status);
            Assert.AreEqual(CErrorKind.Undefined, P.Machine.Error.Kind);
            Assert.AreEqual(11, P.ErrorLine);
            StringAssert.Contains("11 行目", P.StatusShownText);
            Press("Problem_0");
            yield return null;
            yield return null;
            var text = P.Code;
            var lineStart = text.IndexOf("        sum += a[i];");
            Assert.AreEqual(text.Substring(0, lineStart).Count(c => c == '\n') + 1, 11);
            Assert.AreEqual(text.LastIndexOf('\n', lineStart - 1) + 1, P.Editor.caretPosition, "11 行目の頭へ移る");
        }

        [UnityTest]
        public IEnumerator 終わらないコードは少しずつ進み_画面は固まらず_上限で止まる()
        {
            Open();
            Press("Sample_bug-loop");
            yield return RunToEnd(20000);
            Assert.AreEqual(CodeLabPanel.RunStatus.Stopped, P.Status);
            Assert.AreEqual(CErrorKind.Limit, P.Machine.Error.Kind);
            Assert.AreEqual(CLimits.Default.MaxSteps, P.Machine.Steps);
            Assert.Greater(P.RunFrames, 1, "1 フレームで全部を実行していない");
            Assert.Less(P.LongestSliceMs, 60, "1 フレームの実行は短い（Web 版で固まらない）");
            Assert.LessOrEqual(P.LongestSliceSteps, CodeLabPanel.SliceSize * CodeLabPanel.MaxSlicesPerFrame, "時計が粗くても 1 フレームの命令の数に上限がある");
            Assert.GreaterOrEqual(P.RunFrames, CLimits.Default.MaxSteps / (CodeLabPanel.SliceSize * CodeLabPanel.MaxSlicesPerFrame));
            Assert.AreEqual(7, P.ErrorLine, "while の行で止まる");
        }

        [UnityTest]
        public IEnumerator 止めるで実行をやめられ_また書き換えられる()
        {
            Open();
            Press("Sample_bug-loop");
            Press("Run");
            Assert.IsTrue(P.Editor.readOnly, "実行中は書き換えない（行がずれないように）");
            yield return null;
            yield return null;
            Assert.AreEqual(CodeLabPanel.RunStatus.Running, P.Status);
            Assert.Greater(P.RunningLine, 0, "実行中の行が光る");
            Press("Stop");
            Assert.AreEqual(CodeLabPanel.RunStatus.Cancelled, P.Status);
            Assert.IsFalse(P.Editor.readOnly);
            var steps = P.Machine.Steps;
            yield return null;
            Assert.AreEqual(steps, P.Machine.Steps, "止めたら進まない");
        }

        [UnityTest]
        public IEnumerator 翻訳できないコードは実行せず_誤りをすべて出す()
        {
            Open();
            P.Editor.text = "#include <stdio.h>\nint main(void)\n{\n    int x = 1\n    return y;\n}\n";
            yield return RunToEnd();
            Assert.AreEqual(CodeLabPanel.RunStatus.CompileFailed, P.Status);
            Assert.IsNull(P.Machine);
            Assert.Greater(P.ErrorLine, 0);
            Assert.IsNotNull(P.FindButton("Problem_0"));
            StringAssert.Contains("翻訳できませんでした", P.StatusShownText);
            // 書き換えると前の誤りの行の印は消える（行がずれるため）
            P.Editor.text = Sample("hello");
            Assert.AreEqual(0, P.ErrorLine);
        }

        [UnityTest]
        public IEnumerator 保存と読み込み_書き換えたあとは2回押したときだけ消す()
        {
            Open();
            Press("Save_1");
            Assert.AreEqual(Sample("hello"), game.Progress.Code("free1"));
            P.Editor.text = "// changed\n";
            Press("Sample_loop");
            Assert.AreEqual("// changed\n", P.Code, "書き換えたコードは 1 回目では消さない");
            StringAssert.Contains("もう一度", P.MessageShownText);
            Press("Sample_loop");
            Assert.AreEqual(Sample("loop"), P.Code);
            Press("Save_1");
            Assert.AreEqual(Sample("hello"), game.Progress.Code("free1"), "別のコードがある場所は 1 回目では上書きしない");
            Press("Save_1");
            Assert.AreEqual(Sample("loop"), game.Progress.Code("free1"));
            Press("Load_2");
            StringAssert.Contains("空", P.MessageShownText);
            P.Editor.text = "// other\n";
            Press("Load_1");
            Press("Load_1");
            Assert.AreEqual(Sample("loop"), P.Code);
            // 閉じて開き直しても書きかけは残る
            P.Editor.text = "// keep\n";
            Press("CloseButton");
            Open();
            Assert.AreEqual("// keep\n", P.Code);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 入力欄のEscは書いたものを消さない()
        {
            Open();
            P.Editor.ActivateInputField();
            yield return null;
            yield return null;
            Assert.IsTrue(P.Editor.isFocused);
            P.Editor.text = "// typed\n";
            P.Editor.ProcessEvent(Event.KeyboardEvent("escape"));
            P.Editor.DeactivateInputField();
            Assert.AreEqual("// typed\n", P.Code);
            Assert.IsTrue(P.ConsumesBack, "この Esc でゲームを止める画面は出さない");
        }

        [Test]
        public void 打てるのはASCIIだけ_日本語は貼り付けのときだけ()
        {
            Open();
            var v = P.Editor.onValidateInput;
            Assert.AreEqual('a', v("", 0, 'a'));
            Assert.AreEqual('\0', v("", 0, 'あ'));
            StringAssert.Contains("半角", P.MessageShownText);
            P.PasteHeld = () => true;
            Assert.AreEqual('あ', v("", 0, 'あ'));
            Assert.AreEqual(' ', v("", 0, '\t'));
        }

        [Test]
        public void 出力の空白は数字と同じ幅の見えない0にし_出力の不等号は指定と読まない()
        {
            Assert.AreEqual("<color=#00000000>00</color>1<color=#00000000>0</color>23", CodeLabPanel.Monospaced("  1 23"));
            Assert.AreEqual("a<<b></b>b>c", CodeLabPanel.Monospaced("a<b>c"));
            Assert.AreEqual("<color=#00000000>00000</color>x", CodeLabPanel.Monospaced("\t x"));
        }

        private IEnumerator WaitIdle(int maxFrames = 600)
        {
            for (var i = 0; i < maxFrames && (P.StepPending || P.GoingToEnd); i++) yield return null;
            Assert.IsFalse(P.StepPending || P.GoingToEnd, "1 歩が終わらない");
        }

        [UnityTest]
        public IEnumerator 一歩ずつ進めると記憶の図と説明が変わり_戻ると前の図に戻る()
        {
            Open();
            P.LoadSample("array");
            Press("StepInto");
            Assert.AreEqual(CodeLabPanel.RunStatus.Debugging, P.Status);
            Assert.IsTrue(P.Editor.readOnly, "1 歩ずつ見ている間は書き換えない");
            var first = P.Machine.PausedLine;
            Assert.AreEqual(first, P.RunningLine, "止まっている行を光らせる");
            var a = P.ShownMemory.Frames[0].Vars.Single(b => b.Title == "a");
            Assert.IsTrue(a.Rows[0].All(c => c.Value == "？"));
            Assert.IsNotNull(GameObject.Find("Cell_" + a.Obj + "_0"), "マスが画面にある");
            Assert.IsFalse(P.FindButton("Back").interactable, "最初は戻れない");

            Press("StepInto");
            yield return WaitIdle();
            a = P.ShownMemory.Frames[0].Vars.Single(b => b.Title == "a");
            Assert.AreEqual("31", a.Rows[0][0].Value);
            StringAssert.Contains("a[0] に 31 を入れた", P.NarrationShownText);
            StringAssert.Contains("バイトを 0 で埋めた", P.NarrationShownText);
            Assert.AreNotEqual(first, P.RunningLine);
            var after = P.Machine.DumpState();

            Press("Back");
            Assert.AreEqual(first, P.RunningLine);
            Assert.IsTrue(P.ShownMemory.Frames[0].Vars.Single(b => b.Title == "a").Rows[0].All(c => c.Value == "？"));
            Press("StepInto");
            yield return WaitIdle();
            Assert.AreEqual(after, P.Machine.DumpState(), "進む → 戻る → 進むで同じ状態");

            Press("Run"); // 「▶ 最後まで」
            for (var i = 0; i < 600 && P.Machine.State == RunState.Running; i++) yield return null;
            Assert.AreEqual(RunState.Finished, P.Machine.State);
            Assert.AreEqual(CRunner.Run(Sample("array"), null, CLimits.Default).Output, P.Machine.Output);
            Assert.IsTrue(P.FindButton("ToStart").interactable, "最後まで行っても最初へ戻れる");
            Press("ToStart");
            Assert.AreEqual(first, P.RunningLine);
            Press("Stop"); // 「■ 終える」
            Assert.AreEqual(CodeLabPanel.RunStatus.Cancelled, P.Status);
            Assert.IsFalse(P.Editor.readOnly);
        }

        [UnityTest]
        public IEnumerator リストは矢印で次の箱を指し_呼び出しの積み重ねが見える()
        {
            Open();
            P.LoadSample("list");
            Press("StepInto");
            for (var i = 0; i < 200 && P.ShownMemory.Heap.Count < 3; i++) { Press("StepInto"); yield return WaitIdle(); }
            Assert.GreaterOrEqual(P.ShownMemory.Heap.Count, 3);
            yield return null; // 並べ終わってから矢印を描く
            Assert.Greater(P.ArrowCount, 0, "ポインタは矢印で描く");

            P.LoadSample("recursion");
            Assert.AreEqual(CodeLabPanel.RunStatus.Debugging, P.Status, "1 歩ずつ見ている間は読み込めない");
            Press("Stop");
            P.LoadSample("recursion");
            Press("StepInto");
            for (var i = 0; i < 100 && P.Machine.Depth < 3; i++) { Press("StepInto"); yield return WaitIdle(); }
            CollectionAssert.AreEqual(new[] { "fact", "fact", "main" }, P.ShownMemory.Frames.Select(f => f.Function));
            Assert.IsNotNull(GameObject.Find("Frame_fact"), "呼び出しの箱が画面にある");

            // 1 行は fact の中で止まらない
            var depth = P.Machine.Depth;
            Press("StepOver");
            yield return WaitIdle();
            Assert.LessOrEqual(P.Machine.Depth, depth);
        }

        [UnityTest]
        public IEnumerator 再生で自動で進み_一時停止で止まる_速さを変えられる()
        {
            Open();
            P.LoadSample("loop");
            Press("Play");
            Assert.IsTrue(P.Playing);
            Press("Faster"); Press("Faster");
            Assert.AreEqual(16f, P.Speed);
            for (var i = 0; i < 60; i++) yield return null;
            var n = P.Machine.HistoryCount;
            Assert.GreaterOrEqual(n, 8, "1 秒で 16 歩ほど進む");
            Press("Play");
            Assert.IsFalse(P.Playing);
            for (var i = 0; i < 30; i++) yield return null;
            Assert.AreEqual(n, P.Machine.HistoryCount, "一時停止中は進まない");
        }

        [UnityTest]
        public IEnumerator 止まるコードは止まった行が赤くなり_戻ると止まる前に戻る()
        {
            Open();
            P.LoadSample("bug-array");
            Press("StepInto");
            Press("Run");
            for (var i = 0; i < 600 && P.Machine.State == RunState.Running; i++) yield return null;
            Assert.AreEqual(RunState.Stopped, P.Machine.State);
            Assert.AreEqual(11, P.ErrorLine);
            Assert.IsNotNull(P.FindButton("Problem_0"));
            StringAssert.Contains("止まった：", P.NarrationShownText);
            Press("Back");
            Assert.AreEqual(RunState.Running, P.Machine.State);
            Assert.AreEqual(0, P.ErrorLine);
            Assert.AreEqual(11, P.RunningLine);
        }

        [UnityTest]
        public IEnumerator 記録が上限に達したら長すぎると出し_結果だけ出す()
        {
            Open();
            P.Limits = new CLimits { MaxHistory = 30 };
            P.LoadSample("loop");
            Press("StepInto");
            Press("Run");
            for (var i = 0; i < 600 && P.Machine.State == RunState.Running; i++) yield return null;
            Assert.AreEqual(RunState.Finished, P.Machine.State);
            Assert.IsTrue(P.Machine.HistoryFull);
            StringAssert.Contains("1 歩ずつ見られない（長すぎる）", P.StatusShownText);
            Assert.AreEqual(CRunner.Run(Sample("loop"), null, CLimits.Default).Output, P.Machine.Output);
            Assert.IsFalse(P.FindButton("Back").interactable);
        }

        [UnityTest]
        public IEnumerator 長い関数の1行は少しずつ進み_固まらない()
        {
            Open();
            P.Editor.text = "int work(void)\n{\n    int s = 0;\n    for (int i = 0; i < 20000; i++) s += i % 7;\n    return s;\n}\nint main(void)\n{\n    int r = work();\n    return r % 100;\n}\n";
            Press("StepInto");
            Press("StepOver");
            Assert.IsTrue(P.StepPending, "1 フレームでは終わらない");
            yield return WaitIdle(2000);
            Assert.AreEqual(10, P.Machine.PausedLine);
            Assert.LessOrEqual(P.LongestSliceSteps, CodeLabPanel.SliceSize * (long)CodeLabPanel.MaxSlicesPerFrame);
        }

        // ---------------------------------------------------------------- 6e 教材のコード

        private static int LineOf(string code, string text) => code.Split('\n').ToList().FindIndex(l => l.Contains(text)) + 1;

        [UnityTest]
        public IEnumerator 端末から教材のコードの一覧を開き_書き換えると自動で保存され_教材のままに戻せる()
        {
            game.UseTerminal(game.Lab.TerminalOf("programming"));
            Press("Pick_" + GameBootstrap.LessonCodeChoice.Value);
            Assert.IsTrue(P.IsOpen);
            Assert.IsTrue(P.PickerOpen, "一覧を出して開く");
            Assert.AreEqual(45, game.LessonCodes.Count, "28 教材の 45 の書き方");
            foreach (var e in game.LessonCodes) Assert.IsNotNull(P.FindButton("LessonCode_" + e.Lesson + "_" + e.Variant), e.Lesson + "/" + e.Variant);

            Press("LessonCode_info.sort.bubble_early");
            Assert.IsFalse(P.PickerOpen);
            Assert.AreEqual("early", P.CurrentLesson.Variant);
            StringAssert.Contains("void bubble_sort(int a[], int n)", P.Code);
            StringAssert.DoesNotContain("/*@", P.Code, "記録の印は出さない");
            Assert.AreEqual(P.CurrentLesson.Original, P.Code, "開いたままのコード");
            StringAssert.Contains("教材のまま", P.SourceShownText);
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            // 折り返すと並ぶ行が増える（最後の改行の後の空の行は数えないことがある）
            Assert.That(P.DisplayedRows(), Is.InRange(P.Code.TrimEnd('\n').Split('\n').Length, P.Code.Split('\n').Length), "長い日本語のコメントの行も折り返さない（行番号・回数がずれない）");
            yield return RunToEnd();
            Assert.AreEqual(CodeLabPanel.RunStatus.Finished, P.Status);
            StringAssert.Contains("after:  1 2 3 4 5 8", P.OutputShownText);
            var swapLine = LineOf(P.Code, "tmp = a[j];");
            var cmpLine = LineOf(P.Code, "if (a[j] > a[j + 1])");
            Assert.AreEqual(7, P.ShownLineCount(swapLine), "5 1 4 2 8 3 の転倒数は 7");
            Assert.Greater(P.ShownLineCount(cmpLine), P.ShownLineCount(swapLine));

            // < にすると大きい順になる
            P.Editor.text = P.Code.Replace("if (a[j] > a[j + 1])", "if (a[j] < a[j + 1])");
            Assert.AreEqual(0, P.ShownLineCount(swapLine), "書き換えたら前の回数は出さない");
            StringAssert.Contains("書き換えあり", P.SourceShownText);
            yield return RunToEnd();
            StringAssert.Contains("after:  8 5 4 3 2 1", P.OutputShownText);
            var edited = P.Code;
            var slot = P.CurrentLesson.Slot;
            Assert.AreEqual(edited, game.Progress.Code(slot), "実行したときに保存する");

            P.LoadSample("hello"); // 確かめずに移れる（自動で保存してあるので）
            Assert.AreEqual(Sample("hello"), P.Code);
            Assert.IsNull(P.CurrentLesson);
            Assert.IsTrue(P.OpenLessonCode("info.sort.bubble", "early"));
            Assert.AreEqual(edited, P.Code, "書き換えたものを開く");

            Press("LessonReset");
            Assert.AreEqual(edited, P.Code, "1 回目は確かめるだけ");
            Press("LessonReset");
            Assert.AreEqual(P.CurrentLesson.Original, P.Code);
            Assert.IsNull(game.Progress.Code(slot), "教材のままなら保存の場所を消す");
        }

        [UnityTest]
        public IEnumerator 教材のSTEP4から開き_閉じると教材に戻る()
        {
            game.UseTerminal(game.Lab.TerminalOf("graphs"));
            Press("Pick_info.graph.dfs");
            var lesson = game.AlgoPanel;
            Assert.IsTrue(lesson.IsOpen);
            lesson.SelectTab(AlgoLessonPanel.Tab.Code);
            yield return null;
            var variant = lesson.Variant;
            var b = lesson.FindButton("TryCode");
            Assert.IsNotNull(b);
            b.onClick.Invoke();
            Assert.IsTrue(P.IsOpen);
            Assert.IsTrue(lesson.Hidden);
            Assert.IsTrue(game.CodeLabOverLesson);
            Assert.AreEqual("info.graph.dfs", P.CurrentLesson.Lesson);
            Assert.AreEqual(variant, P.CurrentLesson.Variant);
            yield return RunToEnd();
            StringAssert.Contains("visited 5 vertices from 0", P.OutputShownText);

            P.FindButton("CloseButton").onClick.Invoke();
            Assert.IsFalse(P.IsOpen);
            Assert.IsFalse(lesson.Hidden);
            Assert.IsTrue(lesson.IsOpen, "教材に戻る");
            Assert.AreEqual(AlgoLessonPanel.Tab.Code, lesson.CurrentTab);
            Assert.AreEqual(GameState.InLesson, game.States.State);
        }

        [UnityTest]
        public IEnumerator 長い教材のコードもSTEP4で全部の行があり_光る行へ流れる()
        {
            game.UseTerminal(game.Lab.TerminalOf("graphs"));
            Press("Pick_info.graph.dfs");
            var lesson = game.AlgoPanel;
            lesson.SelectTab(AlgoLessonPanel.Tab.Code);
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            var lines = lesson.CurrentCode.Lines.Count;
            Assert.Greater(lines, 40);
            Assert.IsNotNull(lesson.FindButton("Line_" + (lines - 1)), "最後の行もある");
            var st = lesson.CodeScrollState;
            Assert.Greater(st.content, st.view, "画面に収まらないので流せる");
            Assert.Greater(st.view, 300f, "欄がつぶれていない");
            // 進めて、光る行が見える範囲にあること
            var maxLine = 0;
            for (var k = 0; k < 400 && lesson.Player.StepForward(); k++)
            {
                lesson.Player.Pause();
                yield return null;
                if (lesson.HighlightedLine < 0) continue;
                maxLine = Mathf.Max(maxLine, lesson.HighlightedLine);
                Canvas.ForceUpdateCanvases();
                st = lesson.CodeScrollState;
                var row = (RectTransform)lesson.FindButton("Line_" + lesson.HighlightedLine).transform;
                var top = -row.anchoredPosition.y - row.rect.height * row.pivot.y;
                Assert.That(top, Is.InRange(st.top - 1f, st.top + st.view - row.rect.height + 1f), "光る行 " + lesson.HighlightedLine + " が見えている");
            }
            Assert.Greater(maxLine, 30, "下の方の行まで光った");
        }

        [Test]
        public void 保存したコードの日本語のコメントは読み込んでも消えない()
        {
            Open();
            const string code = "/* 日本語のコメント */\nint main(void)\n{\n    return 0; /* 終わり */\n}\n";
            game.Progress.SetCode("free2", code);
            Press("Load_2");
            Assert.AreEqual(code, P.Code);
        }

        [Test]
        public void 書き換えて保存していないコードは_教材のコードを2回押したときだけ消す()
        {
            Open();
            P.Editor.text = "int main(void)\n{\n    return 1;\n}\n";
            Assert.IsFalse(P.OpenLessonCode("info.sort.quick", "basic"));
            Assert.IsTrue(P.PickerOpen);
            StringAssert.Contains("return 1;", P.Code);
            Press("LessonCode_info.sort.quick_basic");
            Assert.AreEqual("basic", P.CurrentLesson.Variant);
            StringAssert.Contains("quick_sort(a, n);", P.Code);
        }
    }
}
