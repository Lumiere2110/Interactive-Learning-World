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

        [Test]
        public void 一行ずつと戻るは準備中として押せない()
        {
            Open();
            Assert.IsFalse(P.FindButton("StepPending").interactable);
            Assert.IsFalse(P.FindButton("BackPending").interactable);
        }
    }
}
