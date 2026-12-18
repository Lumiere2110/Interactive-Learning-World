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
    /// <summary>第 5 段階：グラフ理論研究室の端末から開き、グラフの装置（頂点・辺・値・印・並び・呼び出し）が記録どおりに動き、グラフを作って実験できること。</summary>
    [Timeout(600000)]
    public class StageFiveLessonTests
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
            game.UseTerminal(game.Lab.TerminalOf("graphs"));
            Press("Pick_" + id);
            Assert.AreEqual(GameState.InLesson, game.States.State);
            Assert.AreEqual(id, P.Algorithm.Id);
        }

        /// <summary>書き方を選ぶ（2 列の書き方は、持ち方と方法のボタンを押す）。</summary>
        private void Choose(string variant)
        {
            if (variant.Contains('.'))
            {
                var parts = variant.Split('.');
                Press("VarRep_" + parts[0]);
                Press("VarWay_" + parts[1]);
            }
            else if (P.Algorithm.VariantIds.Count > 1) Press("Var_" + variant);
            Assert.AreEqual(variant, P.Variant);
        }

        /// <summary>グラフの装置の表示が、エンジンの読み方（View）と記録の状態どおりか。</summary>
        private void CheckGraph(Trace t, int k, string where)
        {
            var g = P.GraphAlgorithm;
            var s = t.StateAt(k);
            var view = g.View(s, P.Variant);
            var d = P.GraphBoard;
            Assert.IsTrue(P.GraphShown, where + "：グラフの装置を出す");
            Assert.IsFalse(P.TreeShown || P.ChainShown || P.Device.gameObject.activeSelf, where + "：ほかの装置は隠す");
            Assert.AreEqual(view.N, d.ShownVertices.Count, where + "：頂点の数");
            Assert.AreEqual(view.Edges.Count, d.EdgeCount, where + "：辺の数");
            Assert.AreEqual(view.Directed ? view.Edges.Count : 0, d.ArrowCount, where + "：有向だけ矢じり");
            Assert.AreEqual(view.TreeEdges.Count, d.TreeEdgeCount, where + "：木の辺（どれもグラフの辺）");
            // 頂点は重ならない
            for (var a = 0; a < view.N; a++)
            for (var b = a + 1; b < view.N; b++)
                Assert.Greater(Vector3.Distance(d.PositionOf(a), d.PositionOf(b)), 0.3f, where + " 頂点 " + a + " と " + b);
            // 頂点の横の値
            var values = view.ValueName == null ? new List<string>() : Enumerable.Range(0, view.N).Where(v => view.Values[v].Length > 0).Select(v => view.ValueName + " = " + view.Values[v]).ToList();
            CollectionAssert.AreEqual(values, d.ValueTexts, where + "：頂点の横の値");
            // 印（緑）と今の頂点（紫）：比べた・書いた頂点は黄・橙が優先
            var e = t.EventAt(k);
            for (var v = 0; v < view.N; v++)
            {
                var role = d.RoleOf(v);
                if (role == BarRole.Compared) Assert.IsTrue(e != null && e.Kind == EventKind.Compare && (e.A == v || e.B == v), where + " 頂点 " + v + "：比べた頂点だけ黄");
                else if (role == BarRole.Swapped) Assert.IsTrue(e != null && (e.A == v), where + " 頂点 " + v + "：書いた頂点だけ橙");
                else if (role == BarRole.Pointed) Assert.AreEqual(view.Current, v, where + " 頂点 " + v);
                else Assert.AreEqual(view.Marked.Count > v && view.Marked[v] ? BarRole.Fixed : BarRole.Normal, role, where + " 頂点 " + v);
            }
            // 下の行
            var lists = view.Lists.Select(l => l.label + "：" + (l.items.Count == 0 ? "（空）" : string.Join(", ", l.items))).Concat(view.Rows).ToList();
            CollectionAssert.AreEqual(lists, d.ListTexts, where + "：並び");
            // 再帰の呼び出し
            if (t.Events.Any(x => x.Kind == EventKind.Call))
            {
                if (s.Frames.Count == 0) Assert.AreEqual("（関数の中ではない）", d.FrameTexts[0], where);
                else
                {
                    var top = s.Frames[s.Frames.Count - 1];
                    Assert.AreEqual("▶ " + top.Function + "(" + top.Node + ")", d.FrameTexts[0], where);
                    Assert.AreEqual(s.Frames.Count, d.FrameTexts.Count, where);
                }
            }
            else Assert.AreEqual(0, d.FrameTexts.Count, where);
        }

        [UnityTest]
        public IEnumerator 端末から開いて例を最後まで進めると_グラフの装置と説明が記録どおりで_問題に正解できる(
            [Values("info.graph.bfs", "info.graph.dfs", "info.graph.dijkstra", "info.graph.mst")] string id)
        {
            Open(id);
            yield return null;
            Press("Tab_Animation");
            foreach (var variant in P.Algorithm.VariantIds)
            {
                Choose(variant);
                for (var ex = 0; ex < P.ExampleCount; ex++)
                {
                    Press("Ex_" + ex);
                    var t = P.Player.Trace;
                    // グラフを作り終えた所（調べる操作の始まり）から出す
                    Assert.AreEqual(AlgoLessonPanel.RunStart(t), P.Player.Position, id + " " + variant);
                    StringAssert.Contains(P.Algorithm.Id == "info.graph.mst" && variant == "edges.kruskal" ? "kruskal" : P.Structure.Operations.Last(o => o.Code == P.GraphAlgorithm.RunCode(variant)).Name, P.NarrationText);
                    for (var k = P.Player.Position; k <= t.Length; k++)
                    {
                        if (k > P.Player.Position) Press("Play_Step");
                        CheckGraph(t, k, id + " " + variant + " 例 " + ex + " 処理 " + k);
                        StringAssert.Contains(Narration.Describe(P.Content, t, k), P.NarrationText);
                    }
                    // 作る所も 1 歩ずつ戻って見られる
                    P.Player.JumpTo(1);
                    CheckGraph(t, 1, id + " " + variant + " 例 " + ex + " init");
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
        public IEnumerator 操作実験_重みの表を押してグラフを作り_向きと出発点を変えて調べる()
        {
            Open("info.graph.bfs");
            yield return null;
            Press("Tab_Experiment");
            Press("Graph_Clear");
            while (P.Graph.N > 4) Press("Graph_NMinus");
            Assert.AreEqual(4, P.Graph.N);
            // 0–1、1–2、2–3 の道（無向なので押すと両向き）
            Press("Cell_0_1");
            Press("Cell_1_2");
            Press("Cell_2_3");
            Assert.AreEqual(1, P.Graph.W[1, 0], "無向は両向き");
            Assert.AreEqual(1, P.Graph.W[0, 1]);
            Assert.IsFalse(P.FindButton("Cell_0_0").interactable, "自分への辺は作れない");
            P.Player.JumpTo(P.Player.Trace.Length);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, P.Player.State.List("order"));
            CheckGraph(P.Player.Trace, P.Player.Position, "道");
            // 出発点を 2 にすると、2 → 1・3 → 0
            Press("Graph_SPlus");
            Press("Graph_SPlus");
            P.Player.JumpTo(P.Player.Trace.Length);
            CollectionAssert.AreEqual(new[] { 2, 1, 3, 0 }, P.Player.State.List("order"));
            // 有向にして 3 → 2 の辺を消すと、2 からは 1・0 へ戻れず 3 へだけ（行は u → v）
            Press("Graph_Dir");
            Assert.IsTrue(P.Graph.Directed);
            Press("Cell_1_0"); // 1 → 0 を消す
            Press("Cell_2_1"); // 2 → 1 を消す
            P.Player.JumpTo(P.Player.Trace.Length);
            CollectionAssert.AreEqual(new[] { 2, 3 }, P.Player.State.List("order"));
            CheckGraph(P.Player.Trace, P.Player.Position, "有向");
            Assert.AreEqual(4, P.GraphBoard.ArrowCount, "有向の辺 0→1、1→2、2→3、3→2 は矢じり付き");
            // 無向に戻すと、片方の向きだけの辺を両向きにしたことを知らせる
            Press("Graph_Dir");
            Assert.IsFalse(P.Graph.Directed);
            StringAssert.Contains("両向き", P.OpMessage);
            // 頂点は 8 個まで
            for (var i = 0; i < 6; i++) Press("Graph_NPlus");
            Assert.AreEqual(8, P.Graph.N);
            StringAssert.Contains("1〜8", P.OpMessage);
        }

        [UnityTest]
        public IEnumerator 最小全域木はプリム法とクラスカル法を切り替えても同じ合計で_クラスカル法は辺の一覧で出発点を使わない()
        {
            Open("info.graph.mst");
            yield return null;
            Press("Tab_Experiment");
            Press("Graph_Ex0");
            var totals = new List<int>();
            foreach (var v in new[] { "matrix.prim", "list.prim", "edges.kruskal" })
            {
                Choose(v);
                P.Player.JumpTo(P.Player.Trace.Length);
                totals.Add(P.Player.Trace.Events.Last(e => e.Kind == EventKind.Return).Result);
                CheckGraph(P.Player.Trace, P.Player.Position, v);
                Assert.AreEqual(4, P.GraphBoard.TreeEdgeCount, v + "：木の辺は頂点の数 − 1");
            }
            CollectionAssert.AreEqual(new[] { 16, 16, 16 }, totals);
            // クラスカル法は辺の一覧だけ：持ち方の「隣接行列」を押すとプリム法に戻る
            Press("VarRep_matrix");
            Assert.AreEqual("matrix.prim", P.Variant);
            Press("VarWay_kruskal");
            Assert.AreEqual("edges.kruskal", P.Variant);
            var text = string.Join("\n", P.GetComponentsInChildren<UnityEngine.UI.Text>().Select(x => x.text));
            StringAssert.Contains("クラスカル法は出発点を使わない", text);
            StringAssert.Contains("辺の一覧 e", string.Join("\n", P.GraphBoard.ListTexts));
        }

        [UnityTest]
        public IEnumerator コードの画面_深さ優先の再帰で呼び出しの列と_光る行が記録どおり()
        {
            Open("info.graph.dfs");
            yield return null;
            Press("Tab_Code");
            Choose("list.rec");
            var t = P.Player.Trace;
            var deepest = Enumerable.Range(0, t.Length + 1).OrderByDescending(k => t.StateAt(k).Frames.Count).First();
            P.Player.JumpTo(deepest);
            CheckGraph(t, deepest, "一番深い所");
            Assert.GreaterOrEqual(P.GraphBoard.FrameTexts.Count, 3);
            for (var k = AlgoLessonPanel.RunStart(t); k <= t.Length; k++)
            {
                P.Player.JumpTo(k);
                var e = t.EventAt(k);
                var mark = e?.LineId != null ? P.CurrentCode.Mark(e.LineId) : null;
                Assert.AreEqual(mark?.Line ?? -1, P.HighlightedLine, "処理 " + k);
            }
        }
    }

    /// <summary>情報棟の最短経路の教材は LAB へ移した：端末の一覧に出さず、移った先を案内する（保存データの成績は残す）。</summary>
    [Timeout(120000)]
    public class MovedLessonTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.StartGame();
            game.ReadDeviceInput = false;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 情報棟のグラフ室の端末は_教材を出さずにLABのグラフ理論研究室へ案内する()
        {
            yield return null;
            var id = LessonId.Parse("info.graph.shortest-path");
            var room = game.Plan.RoomOf(id);
            game.UseTerminal(game.Campus.TerminalOf(room));
            Assert.AreEqual(GameState.ChoosingLesson, game.States.State);
            Assert.IsNull(game.Menus.FindButton("Pick_" + id.Value), "一覧に出さない");
            StringAssert.Contains("グラフ理論研究室", game.Menus.RoomEmptyText);
            StringAssert.Contains("ダイクストラ法", game.Menus.RoomEmptyText);
            Assert.IsNotNull(game.Plan.LabGate, "情報棟（LAB への連絡通路）は残る");
        }
    }
}
