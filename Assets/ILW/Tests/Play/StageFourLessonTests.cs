using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Game;
using ILW.Lab.Quiz;
using ILW.Lab.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>第 4 段階：木構造研究室の端末から開き、木の装置（ノード・枝・ポインタ・呼び出しの積み重ね・並び）が記録どおりに動くこと。</summary>
    [Timeout(300000)]
    public class StageFourLessonTests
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

        private void Open(string id)
        {
            game.UseTerminal(game.Lab.TerminalOf("trees"));
            Press("Pick_" + id);
            Assert.AreEqual(GameState.InLesson, game.States.State);
            Assert.AreEqual(id, P.Algorithm.Id);
        }

        /// <summary>木の装置の表示が記録の状態どおりか。</summary>
        private void CheckTree(Trace t, int k, string where)
        {
            var ta = P.TreeAlgorithm;
            var s = t.StateAt(k);
            Assert.IsTrue(P.TreeShown, where + "：木の装置を出す");
            Assert.IsFalse(P.ChainShown, where);
            Assert.IsFalse(P.Device.gameObject.activeSelf, where + "：整列装置は隠す");
            var tree = P.Tree;
            var heap = ta.SizePointer(P.Variant) != null;
            if (heap)
            {
                // 配列の位置 0..n−1 がそのままノード。親 (i−1)/2 は必ず上の段
                var used = Enumerable.Range(0, s.Count).Where(i => !s.IsEmpty(i)).ToList();
                CollectionAssert.AreEquivalent(used, tree.ShownNodes, where);
                Assert.AreEqual(System.Math.Max(0, used.Count - 1), tree.EdgeCount, where);
                foreach (var i in used.Where(i => i > 0))
                    Assert.Greater(tree.PositionOf((i - 1) / 2).y, tree.PositionOf(i).y, where + " 位置 " + i);
                Assert.AreEqual("n = " + s.Pointers["n"], tree.SizeText, where);
            }
            else
            {
                // 根からたどれるノードだけを木に出し、残り（つないでいないノード）は別に出す
                var reach = new List<int>();
                var stack = new Stack<int>();
                if (s.Pointers[ta.RootPointer(P.Variant)] >= 0) stack.Push(s.Pointers[ta.RootPointer(P.Variant)]);
                while (stack.Count > 0)
                {
                    var p = stack.Pop();
                    reach.Add(p);
                    if (s.Left[p] >= 0) { stack.Push(s.Left[p]); Assert.Less(tree.PositionOf(s.Left[p]).x, tree.PositionOf(p).x, where + " 左の子は左"); }
                    if (s.Right[p] >= 0) { stack.Push(s.Right[p]); Assert.Greater(tree.PositionOf(s.Right[p]).x, tree.PositionOf(p).x, where + " 右の子は右"); }
                }
                CollectionAssert.AreEquivalent(reach, tree.ShownNodes, where);
                Assert.AreEqual(System.Math.Max(0, reach.Count - 1), tree.EdgeCount, where);
                var others = Enumerable.Range(0, s.Count).Where(i => !s.IsEmpty(i) && !reach.Contains(i)).ToList();
                CollectionAssert.AreEquivalent(others, tree.UnlinkedNodes, where);
                foreach (var name in P.Algorithm.PointerNames)
                {
                    if (name == "t" && s.Frames.Count > 0) continue; // 関数の中の t は今の関数の引数（下で確かめる）
                    if (!s.Pointers.TryGetValue(name, out var at)) continue;
                    if (!ChainDevice.InScopeOf(t, k, name, tree.Globals)) { Assert.AreEqual(-1, tree.PointerShown(name), where + " の " + name + "（関数の外）"); continue; }
                    if (at < 0) { StringAssert.Contains(name, tree.NullText, where); continue; }
                    if (ChainDevice.Dangling(t, k, name, at)) { StringAssert.Contains("free した所を指す：", tree.NullText, where); continue; }
                    Assert.AreEqual(at, tree.PointerShown(name), where + " の " + name);
                }
                // 並び（訪れた順・キュー）は値で出す
                var lists = ta.ShownLists(P.Variant);
                for (var l = 0; l < lists.Count; l++)
                {
                    var items = s.List(lists[l].list);
                    Assert.AreEqual(lists[l].label + "：" + (items.Count == 0 ? "（空）" : string.Join(", ", items.Select(i => s[i]))), tree.ListTexts[l], where);
                }
            }
            // 呼び出しの積み重ね：一番上が今の関数で、その引数のノードに t
            if (t.Events.Any(e => e.Kind == EventKind.Call))
            {
                if (s.Frames.Count == 0) Assert.AreEqual("（関数の中ではない）", tree.FrameTexts[0], where);
                else
                {
                    var top = s.Frames[s.Frames.Count - 1];
                    Assert.AreEqual("▶ " + top.Function + "(" + (top.Node < 0 ? "NULL" : s[top.Node].ToString()) + ")", tree.FrameTexts[0], where);
                    Assert.AreEqual(System.Math.Min(s.Frames.Count, TreeDevice.MaxFrameLines), tree.FrameTexts.Count, where);
                    if (top.Node >= 0) Assert.AreEqual(top.Node, tree.PointerShown("t"), where + " の t");
                    else StringAssert.Contains("t", tree.NullText, where);
                }
            }
            else Assert.AreEqual(0, tree.FrameTexts.Count, where + "：再帰の無い教材は積み重ねを出さない");
        }

        [UnityTest]
        public IEnumerator 端末から開いて例を最後まで進めると_木の装置と説明が記録どおりで_問題に正解できる(
            [Values("info.tree.binary", "info.tree.bst", "info.tree.heap", "info.tree.traverse")] string id)
        {
            Open(id);
            yield return null;
            Press("Tab_Animation");
            foreach (var variant in P.Algorithm.VariantIds)
            {
                if (P.Algorithm.VariantIds.Count > 1) Press("Var_" + variant);
                for (var ex = 0; ex < P.ExampleCount; ex++)
                {
                    Press("Ex_" + ex);
                    var t = P.Player.Trace;
                    CheckTree(t, 0, id + " " + variant + " 例 " + ex + " 始め");
                    for (var k = 1; k <= t.Length; k++)
                    {
                        Press("Play_Step");
                        CheckTree(t, k, id + " " + variant + " 例 " + ex + " 処理 " + k);
                        StringAssert.Contains(Narration.Describe(P.Content, t, k), P.NarrationText);
                    }
                    StringAssert.Contains(P.Structure.Show(t.Final, variant), string.Join("\n", P.GetComponentsInChildren<UnityEngine.UI.Text>().Select(x => x.text)));
                }
            }
            Press("Tab_Quiz");
            foreach (var kind in QuizKinds.All)
            {
                Press("QuizKind_" + kind);
                Press("Choice_" + P.Question.CorrectChoice.Id);
                Assert.IsTrue(P.LastGrade.Correct, id + " " + kind);
            }
        }

        [UnityTest]
        public IEnumerator 二分木の操作実験_pとxで子を足し_高さを数える()
        {
            Open("info.tree.binary");
            yield return null;
            Press("Tab_Experiment");
            Assert.AreEqual(0, P.Ops.Count, "空から始める");
            P.SetOpValue(5);
            Press("Op_set_root");
            foreach (var (p, x, op) in new[] { (5, 3, "Op_add_left"), (5, 8, "Op_add_right"), (3, 4, "Op_add_right"), (9, 1, "Op_add_left") })
            {
                P.SetOpParent(p);
                P.SetOpValue(x);
                Press(op);
            }
            Press("Op_count");
            Press("Op_height");
            P.Player.JumpTo(P.Player.Trace.Length);
            var rets = P.Player.Trace.Events.Where(e => e.Kind == EventKind.Return).Select(e => e.Result).ToList();
            CollectionAssert.AreEqual(new[] { 1, 1, 1, 1, 0, 4, 2 }, rets, "9 のノードは無いので足せない。4 個・高さ 2（枝の数）");
            Assert.AreEqual("5(3(・, 4), 8)", P.Structure.Show(P.Player.State, P.Variant));
            CheckTree(P.Player.Trace, P.Player.Position, "最後");
            // count の途中：呼び出しが積み重なり、t は今の関数の引数のノード
            var t = P.Player.Trace;
            var deepest = Enumerable.Range(0, t.Length + 1).OrderByDescending(k => t.StateAt(k).Frames.Count).First();
            P.Player.JumpTo(deepest);
            CheckTree(t, deepest, "一番深い所");
            Assert.GreaterOrEqual(P.Tree.FrameTexts.Count, 3);
        }

        [UnityTest]
        public IEnumerator 二分探索木で子が2つのノードを消すと_右の部分木の最小で置き換わる()
        {
            Open("info.tree.bst");
            yield return null;
            Press("Tab_Experiment");
            foreach (var x in new[] { 50, 30, 70, 60, 80, 65 }) { P.SetOpValue(x); Press("Op_insert"); }
            P.SetOpValue(50);
            Press("Op_remove_value");
            P.Player.JumpTo(P.Player.Trace.Length);
            Assert.AreEqual("60(30, 70(65, 80))", P.Structure.Show(P.Player.State, P.Variant));
            CheckTree(P.Player.Trace, P.Player.Position, "remove_value 50 の後");
            Assert.AreEqual(P.Player.State.Pointers["root"], P.Tree.PointerShown("root"));
            Assert.AreEqual(5, P.Tree.ShownNodes.Count);
        }

        [UnityTest]
        public IEnumerator ヒープの操作実験_取り出すと小さい順に出て_表と木が同じ値()
        {
            Open("info.tree.heap");
            yield return null;
            Press("Tab_Experiment");
            foreach (var x in new[] { 7, 3, 9, 1, 5 }) { P.SetOpValue(x); Press("Op_insert"); }
            for (var i = 0; i < 6; i++) Press("Op_pop_min");
            P.Player.JumpTo(P.Player.Trace.Length);
            var rets = P.Player.Trace.Events.Where(e => e.Kind == EventKind.Return).Select(e => e.Result).Skip(5).ToList();
            CollectionAssert.AreEqual(new[] { 1, 3, 5, 7, 9, -1 }, rets, "空なら −1");
            CheckTree(P.Player.Trace, P.Player.Position, "空にした後");
            Assert.AreEqual(0, P.Tree.ShownNodes.Count);
            // 比べた所は配列の名前 heap で出す（a ではない）
            var swapAt = P.Player.Trace.Events.Select((e, k) => (e, k)).First(x => x.e.Kind == EventKind.Swap).k + 1;
            P.Player.JumpTo(swapAt);
            StringAssert.Contains("heap[", P.VariablesText);
            StringAssert.DoesNotContain("a[", P.VariablesText);
        }
    }
}
