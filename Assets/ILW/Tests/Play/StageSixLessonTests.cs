using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Game;
using ILW.Learning.Core;
using ILW.Lab.Quiz;
using ILW.Lab.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>
    /// 第 6 段階①：基礎研究室の「再帰」と探索研究室の「KMP法」を端末から開き、呼び出しの木の装置・文字列の装置が記録どおりに動き、
    /// 操作実験で n や文字列を変えられ、問題に正解できること。
    /// </summary>
    [Timeout(600000)]
    public class StageSixLessonTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;
        private AlgoLessonPanel P => game.AlgoPanel;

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
            Time.timeScale = 1f;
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
            b.onClick.Invoke();
        }

        private void Open(string room, string id)
        {
            game.UseTerminal(game.Lab.TerminalOf(room));
            Press("Pick_" + id);
            Assert.AreEqual(GameState.InLesson, game.States.State);
            Assert.AreEqual(id, P.Algorithm.Id);
        }

        /// <summary>呼び出しの木の装置が、記録の Call・Leave（エンジンの CallTree）どおりか。</summary>
        private void CheckCalls(Trace t, int k, string where)
        {
            var d = P.CallBoard;
            Assert.IsTrue(P.CallBoardShown, where);
            Assert.IsFalse(P.Device.gameObject.activeSelf || P.GraphShown || P.StringBoardShown, where + "：ほかの装置は隠す");
            var nodes = CallTree.Build(t, k);
            var active = CallTree.Active(nodes);
            CollectionAssert.AreEquivalent(nodes.Select(n => n.Id), d.ShownCalls, where);
            foreach (var n in nodes)
            {
                Assert.AreEqual(n.Id == active ? BarRole.Compared : n.Result == null ? BarRole.Pointed : BarRole.Fixed, d.RoleOf(n.Id), where + " 呼び出し " + n.Id);
                Assert.AreEqual(n.Function + "(" + n.Arg + ")" + (n.Result != null ? " = " + n.Result : ""), d.Labels[nodes.IndexOf(n)], where);
                if (n.Parent >= 0) Assert.Less(d.PositionOf(n.Id).y, d.PositionOf(n.Parent).y, where + "：呼ばれた側は下");
            }
            // 左右の順：同じ親の子は、先に呼んだ方が左
            foreach (var n in nodes.Where(n => n.Children.Count == 2 && nodes.Count > n.Children[1]))
                Assert.Less(d.PositionOf(n.Children[0]).x, d.PositionOf(n.Children[1]).x, where);
            var open = nodes.Where(n => n.Result == null).ToList();
            Assert.AreEqual(open.Count == 0 ? 1 : open.Count, d.FrameTexts.Count, where);
            Assert.AreEqual(t.StateAt(k).Frames.Count, open.Count, where);
            StringAssert.StartsWith("calls = " + t.StateAt(k).Pointers["calls"], d.CountsText, where);
        }

        /// <summary>文字列の装置が、エンジンの View と今の処理どおりか。</summary>
        private void CheckStrings(Trace t, int k, string where)
        {
            var d = P.StringBoard;
            Assert.IsTrue(P.StringBoardShown, where);
            Assert.IsFalse(P.Device.gameObject.activeSelf || P.GraphShown || P.CallBoardShown, where + "：ほかの装置は隠す");
            var view = P.StringAlgorithm.View(t.StateAt(k), P.Variant);
            for (var i = 0; i < view.Text.Length; i++) Assert.IsTrue(d.HasTile("T" + i), where);
            Assert.IsFalse(d.HasTile("T" + view.Text.Length), where);
            for (var j = 0; j < view.Pattern.Length; j++) Assert.IsTrue(d.HasTile("P" + j), where);
            var e = t.EventAt(k);
            if (e != null && e.Kind == EventKind.Compare && (e.LineId == "cmp" || e.LineId == "back"))
            {
                Assert.AreEqual(BarRole.Compared, d.RoleOf("T" + e.A), where);
                Assert.AreEqual(BarRole.Compared, d.RoleOf("P" + e.B), where);
                // 比べている 2 文字は上下にそろう（P のずれ + j = T の位置）
                Assert.AreEqual(d.PositionOf("T" + e.A).x, d.PositionOf("P" + e.B).x, 1e-4, where);
            }
            if (e != null && e.Kind == EventKind.Compare && (e.LineId == "fback" || e.LineId == "fsame"))
            {
                Assert.AreEqual(BarRole.Compared, d.RoleOf("P" + e.A), where);
                Assert.AreEqual(BarRole.Compared, d.RoleOf("Q" + e.B), where);
                Assert.AreEqual(d.PositionOf("P" + e.A).x, d.PositionOf("Q" + e.B).x, 1e-4, where + "：P[j] の下に P[k]");
            }
            if (view.Fail != null)
                for (var j = 0; j < view.Fail.Count; j++) Assert.IsTrue(d.HasTile("F" + j), where);
            StringAssert.Contains(view.Found.Count == 0 ? "まだ無い" : string.Join(", ", view.Found), d.InfoText, where);
        }

        [UnityTest]
        public IEnumerator 再帰_例を最後まで進めると_呼び出しの木と説明が記録どおりで_問題に正解できる()
        {
            Open("basics", "info.basics.recursion");
            yield return null;
            Press("Tab_Animation");
            foreach (var variant in P.Algorithm.VariantIds)
            {
                Press("Var_" + variant);
                Assert.AreEqual(variant, P.Variant);
                for (var ex = 0; ex < P.ExampleCount; ex++)
                {
                    Press("Ex_" + ex);
                    var t = P.Player.Trace;
                    Assert.AreEqual(0, P.Player.Position);
                    StringAssert.StartsWith(P.RecursionAlgorithm.Function(variant) + " ", t.Events.First(x => x.Kind == EventKind.Return).TextArgs["op"]);
                    for (var k = 0; k <= t.Length; k++)
                    {
                        if (k > 0) Press("Play_Step");
                        CheckCalls(t, k, variant + " 例 " + ex + " 処理 " + k);
                        StringAssert.Contains(Narration.Describe(P.Content, t, k), P.NarrationText);
                    }
                }
            }
            // 理論の「例 2 を装置に出す」は、例のとおりの関数（fib）にする
            Press("Tab_Theory");
            Press("Ex_1");
            Assert.AreEqual("fib", P.Variant);
            Press("Tab_Quiz");
            for (var round = 0; round < 2; round++)
                foreach (var kind in QuizKinds.All)
                {
                    Press("QuizKind_" + kind);
                    Press("Choice_" + P.Question.CorrectChoice.Id);
                    Assert.IsTrue(P.LastGrade.Correct, kind);
                    if (kind == QuizKinds.Predict) Assert.IsTrue(P.CallBoardShown);
                    Press("Quiz_Next");
                }
        }

        [UnityTest]
        public IEnumerator 再帰_操作実験_nを変え_書き方を変えると上限に収める()
        {
            Open("basics", "info.basics.recursion");
            yield return null;
            Press("Tab_Experiment");
            Press("Var_fact");
            while (P.RecursionArg < 10) Press("Rec_Plus");
            Press("Rec_Plus");
            StringAssert.Contains("0〜10", P.OpMessage);
            Assert.AreEqual(10, P.RecursionArg);
            P.Player.JumpTo(P.Player.Trace.Length);
            CheckCalls(P.Player.Trace, P.Player.Position, "fact 10");
            StringAssert.Contains("3628800", P.Player.Trace.Events.Last(x => x.Kind == EventKind.Return).Result.ToString());
            Press("Var_fib");
            Assert.AreEqual(7, P.RecursionArg, "fib の上限 7 にする");
            P.Player.JumpTo(P.Player.Trace.Length);
            CheckCalls(P.Player.Trace, P.Player.Position, "fib 7");
            Assert.AreEqual(41, P.CallBoard.ShownCalls.Count, "fib(7) は 41 回呼ぶ");
            while (P.RecursionArg > 0) Press("Rec_Minus");
            Press("Rec_Minus");
            Assert.AreEqual(0, P.RecursionArg);
            Assert.AreEqual(1, P.Player.Trace.Events.Count(x => x.Kind == EventKind.Call));
        }

        [UnityTest]
        public IEnumerator KMP法_例を最後まで進めると_文字列の装置と説明が記録どおりで_問題に正解できる()
        {
            Open("searching", "info.search.kmp");
            yield return null;
            Press("Tab_Animation");
            foreach (var variant in P.Algorithm.VariantIds)
            {
                Press("Var_" + variant);
                for (var ex = 0; ex < P.ExampleCount; ex++)
                {
                    Press("Ex_" + ex);
                    var t = P.Player.Trace;
                    Assert.AreEqual(AlgoLessonPanel.RunStart(t), P.Player.Position, "T と P を作り終えた所（search の始まり）から");
                    for (var k = P.Player.Position; k <= t.Length; k++)
                    {
                        if (k > P.Player.Position) Press("Play_Step");
                        CheckStrings(t, k, variant + " 例 " + ex + " 処理 " + k);
                        StringAssert.Contains(Narration.Describe(P.Content, t, k), P.NarrationText);
                    }
                    P.Player.JumpTo(1);
                    CheckStrings(t, 1, variant + " 例 " + ex + " text");
                }
            }
            Press("Tab_Quiz");
            for (var round = 0; round < 2; round++)
                foreach (var kind in QuizKinds.All)
                {
                    Press("QuizKind_" + kind);
                    Press("Choice_" + P.Question.CorrectChoice.Id);
                    Assert.IsTrue(P.LastGrade.Correct, kind);
                    Press("Quiz_Next");
                }
        }

        [UnityTest]
        public IEnumerator KMP法_操作実験_文字を押して変え_長さを変えて探し直す()
        {
            Open("searching", "info.search.kmp");
            yield return null;
            Press("Tab_Experiment");
            Press("Var_kmp");
            Press("Str_Ex0");
            Assert.AreEqual("abababcab", P.Strings.Text);
            Assert.AreEqual("ababc", P.Strings.Pattern);
            Press("StrP_4"); // c → a：P = "ababa"
            Assert.AreEqual("ababa", P.Strings.Pattern);
            P.Player.JumpTo(P.Player.Trace.Length);
            CheckStrings(P.Player.Trace, P.Player.Position, "P = ababa");
            CollectionAssert.AreEqual(new[] { 0 }, P.StringBoard.LastView.Found, "abababcab の中の ababa は位置 0 だけ（位置 2 は ababc）");
            StringAssert.Contains("search は 1 を返す", GetResult());
            while (P.Strings.Pattern.Length > 1) Press("Str_PMinus");
            Press("Str_PMinus");
            StringAssert.Contains("1〜6", P.OpMessage);
            Assert.AreEqual("a", P.Strings.Pattern);
            while (P.Strings.Text.Length > 0) Press("Str_TMinus");
            P.Player.JumpTo(P.Player.Trace.Length);
            CheckStrings(P.Player.Trace, P.Player.Position, "T が空");
            Assert.AreEqual(0, P.StringBoard.LastView.Found.Count);
            for (var i = 0; i < 16; i++) Press("Str_TPlus");
            Press("Str_TPlus");
            StringAssert.Contains("0〜16", P.OpMessage);
            Assert.AreEqual(new string('a', 16), P.Strings.Text);
            P.Player.JumpTo(P.Player.Trace.Length);
            Assert.AreEqual(16, P.StringBoard.LastView.Found.Count);
            Press("Var_naive");
            P.Player.JumpTo(P.Player.Trace.Length);
            Assert.AreEqual(16, P.StringBoard.LastView.Found.Count);
            Assert.IsNull(P.StringBoard.LastView.Fail, "素朴な方法は fail を使わない");
            Press("Str_Random");
            Assert.LessOrEqual(P.Strings.Text.Length, 16);
        }

        private string GetResult() => typeof(AlgoLessonPanel).GetField("resultLine", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .GetValue(P) is UnityEngine.UI.Text r ? r.text : "";

        [UnityTest]
        public IEnumerator KMP法_コードの画面_光る行と変数の文字が記録どおり()
        {
            Open("searching", "info.search.kmp");
            yield return null;
            Press("Tab_Code");
            Press("Var_kmp");
            var t = P.Player.Trace;
            for (var k = 1; k <= t.Length; k++)
            {
                P.Player.JumpTo(k);
                var e = t.EventAt(k);
                if (e.LineId != null) Assert.AreEqual(P.CurrentCode.Mark(e.LineId).Line, P.HighlightedLine, "処理 " + k);
                if (e.Vars.ContainsKey("c")) StringAssert.Contains("c = '" + (char)e.Vars["c"] + "'", P.VariablesText);
            }
        }
    }
}
