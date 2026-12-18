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
    /// <summary>第 3 段階：データ構造研究室の端末から開き、整列装置・連結装置と、操作を 1 つずつ足す実験で最後まで動くこと。</summary>
    [Timeout(180000)]
    public class StageThreeLessonTests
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
            game.UseTerminal(game.Lab.TerminalOf("data-structures"));
            Press("Pick_" + id);
            Assert.AreEqual(GameState.InLesson, game.States.State);
            Assert.AreEqual(id, P.Algorithm.Id);
        }

        /// <summary>装置の表示が記録の状態どおりか（配列で作る書き方は棒、ノードで作る書き方は行）。</summary>
        private void CheckDevice(Trace t, int k, string where)
        {
            var st = P.Structure;
            var s = t.StateAt(k);
            if (st.UsesLinks(P.Variant))
            {
                Assert.IsTrue(P.ChainShown, where + "：連結装置を出す");
                Assert.IsFalse(P.Device.gameObject.activeSelf, where + "：整列装置は隠す");
                // 各行は、その行の先頭からつながりをたどった値の並び
                var chains = st.Chains(P.Variant);
                for (var r = 0; r < chains.Count; r++)
                {
                    var values = new List<int>();
                    for (var p = s.Pointers[chains[r].pointer]; p >= 0; p = s.Next[p]) values.Add(s[p]);
                    Assert.AreEqual(chains[r].label + "：" + string.Concat(values.Select(v => v + " → ")) + "NULL", P.Chain.RowTexts[r], where);
                }
                foreach (var name in P.Algorithm.PointerNames)
                {
                    if (!s.Pointers.TryGetValue(name, out var at)) continue;
                    if (!P.Chain.InScope(t, k, name))
                    {
                        // 関数から戻った後の p・q・prev は出さない
                        Assert.AreEqual(-1, P.Chain.PointerShown(name), where + " の " + name + "（関数の外）");
                        continue;
                    }
                    if (at < 0) { StringAssert.Contains(name, P.Chain.NullText, where); continue; }
                    if (ChainDevice.Dangling(t, k, name, at))
                    {
                        // free したノードは出さないので、指したままのポインタは文字で知らせる
                        Assert.AreEqual(-1, P.Chain.PointerShown(name), where + " の " + name);
                        StringAssert.Contains("free した所を指す：", P.Chain.NullText, where);
                        StringAssert.Contains(name, P.Chain.NullText, where);
                    }
                    else Assert.AreEqual(at, P.Chain.PointerShown(name), where + " の " + name);
                }
                return;
            }
            Assert.IsTrue(P.Device.gameObject.activeSelf, where);
            Assert.IsFalse(P.ChainShown, where);
            for (var i = 0; i < s.Count; i++)
            {
                Assert.AreEqual(s.IsEmpty(i), P.Device.EmptyShown(i), where + " マス " + i + " が空か");
                if (!s.IsEmpty(i)) Assert.AreEqual(s[i].ToString(), P.Device.LabelAt(i), where + " マス " + i);
            }
            foreach (var name in P.Algorithm.PointerNames)
                if (s.Pointers.TryGetValue(name, out var at) && at >= 0 && at < s.Count)
                    Assert.AreEqual(at, P.Device.PointerShown(name).slot, where + " の " + name);
        }

        [UnityTest]
        public IEnumerator 端末から開いて例を最後まで進めると_装置と説明が記録どおりで_問題に正解できる(
            [Values("info.ds.array", "info.ds.stack", "info.ds.queue", "info.ds.list", "info.ds.hash")] string id)
        {
            Open(id);
            yield return null;
            Press("Tab_Animation");
            foreach (var variant in P.Algorithm.VariantIds)
            {
                if (P.Algorithm.VariantIds.Count > 1) Press("Var_" + variant);
                var t = P.Player.Trace;
                CheckDevice(t, 0, id + " " + variant + " 始め");
                for (var k = 1; k <= t.Length; k++)
                {
                    Press("Play_Step");
                    CheckDevice(t, k, id + " " + variant + " 処理 " + k);
                    StringAssert.Contains(Narration.Describe(P.Content, t, k), P.NarrationText);
                }
                StringAssert.Contains(P.Structure.Show(t.Final, variant), string.Join("\n", P.GetComponentsInChildren<UnityEngine.UI.Text>().Select(x => x.text)));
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
        public IEnumerator スタックの操作実験_ボタンで1つずつ足すと_足した操作から再生し_取り消しで戻る()
        {
            Open("info.ds.stack");
            yield return null;
            Press("Tab_Experiment");
            Assert.AreEqual(0, P.Ops.Count, "空から始める");
            P.SetOpValue(3);
            Press("Op_push");
            P.SetOpValue(8);
            Press("Op_push");
            Assert.IsTrue(P.Player.IsPlaying, "足した操作を再生する");
            var startOfSecond = P.Player.Trace.Events.Select((e, k) => (e, k)).Where(x => x.e.Kind == EventKind.Pass).ElementAt(1).k;
            Assert.AreEqual(startOfSecond, P.Player.Position, "2 つ目の操作の始まりから");
            Press("Op_pop");
            P.Player.JumpTo(P.Player.Trace.Length);
            var rets = P.Player.Trace.Events.Where(e => e.Kind == EventKind.Return).Select(e => e.Result).ToList();
            CollectionAssert.AreEqual(new[] { 1, 1, 8 }, rets, "後に入れた 8 が出る");
            CheckDevice(P.Player.Trace, P.Player.Position, "pop の後");
            Assert.IsTrue(P.Device.EmptyShown(1), "取り出した stack[1] は空");
            StringAssert.Contains("[3]", P.GetComponentsInChildren<UnityEngine.UI.Text>().First(x => x.name == "Data").text);

            Press("Ops_Undo");
            Assert.AreEqual(2, P.Ops.Count);
            Assert.AreEqual(P.Player.Trace.Length, P.Player.Position, "取り消したら、残りの操作の後の状態を出す");
            Assert.IsFalse(P.Device.EmptyShown(1), "pop を取り消したので 8 が残る");
            Press("Ops_Clear");
            Assert.AreEqual(0, P.Ops.Count);
            Assert.IsTrue(P.Device.EmptyShown(0));
        }

        [UnityTest]
        public IEnumerator 連結リストの操作実験_ノードを置ける数を超える操作は理由を出して足さない()
        {
            Open("info.ds.list");
            yield return null;
            Press("Tab_Experiment");
            for (var i = 0; i < ILW.Algo.Structures.LinkedList.Pool; i++) { P.SetOpValue(i + 1); Press("Op_add_first"); }
            Assert.AreEqual(ILW.Algo.Structures.LinkedList.Pool, P.Ops.Count);
            Press("Op_add_last");
            Assert.AreEqual(ILW.Algo.Structures.LinkedList.Pool, P.Ops.Count, "超える操作は足さない");
            StringAssert.Contains("この操作は足せない", P.OpMessage);
            P.SetOpValue(5);
            Press("Op_remove_value");
            P.Player.JumpTo(P.Player.Trace.Length);
            Assert.AreEqual(1, P.Player.Trace.Events.Last(e => e.Kind == EventKind.Return).Result, "5 を消せた");
            CheckDevice(P.Player.Trace, P.Player.Position, "remove_value 5 の後");
            Assert.IsFalse(P.Chain.RowTexts[0].Contains(" 5 "), "5 のノードはつながりから外れた");
            // 操作が終わった後は、関数の中の変数 p・q・prev は無いので出さない。head は出す
            foreach (var local in new[] { "p", "q", "prev" }) Assert.AreEqual(-1, P.Chain.PointerShown(local), local);
            Assert.AreEqual(P.Player.State.Pointers["head"], P.Chain.PointerShown("head"));
            Assert.AreEqual("", P.Chain.NullText);
            // remove_value の free の直後は、p は free した所を指している
            var t = P.Player.Trace;
            var freeAt = t.Events.Select((e, k) => (e, k)).Last(x => x.e.LineId == "free").k + 1;
            P.Player.JumpTo(freeAt);
            Assert.AreEqual(-1, P.Chain.PointerShown("p"));
            StringAssert.Contains("free した所を指す：p", P.Chain.NullText);
        }

        [UnityTest]
        public IEnumerator ハッシュの書き方を切り替えると_同じ操作を線形探査は配列で_チェイン法はつながりで出す()
        {
            Open("info.ds.hash");
            yield return null;
            Press("Tab_Experiment");
            foreach (var x in new[] { 3, 10, 17 }) { P.SetOpValue(x); Press("Op_insert"); }
            Press("Var_probe");
            P.Player.JumpTo(P.Player.Trace.Length);
            CheckDevice(P.Player.Trace, P.Player.Position, "線形探査");
            Assert.AreEqual("3", P.Device.LabelAt(3));
            Assert.AreEqual("10", P.Device.LabelAt(4), "ぶつかった 10 は次の場所");
            Press("Var_chain");
            Assert.AreEqual(3, P.Ops.Count, "操作はそのまま");
            CheckDevice(P.Player.Trace, P.Player.Position, "チェイン法");
            Assert.AreEqual("bucket[3]：17 → 10 → 3 → NULL", P.Chain.RowTexts[3], "後から入れた値が先頭");
        }
    }
}
