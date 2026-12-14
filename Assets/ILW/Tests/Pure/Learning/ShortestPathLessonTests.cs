using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.Lessons.Info.Graph;
using ILW.Models.Info.Graph;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>教材「最短経路（ダイクストラ法）」：操作・解説・復元。</summary>
    public class ShortestPathLessonTests
    {
        private const string Size = ShortestPathLesson.SizeParameter;
        private const string Preset = ShortestPathLesson.PresetParameter;
        private const string Dir = ShortestPathLesson.DirectedParameter;
        private const string W = ShortestPathLesson.WeightsParameter;
        private const string Src = ShortestPathLesson.SourceParameter;
        private const string Dst = ShortestPathLesson.TargetParameter;

        internal static ShortestPathLesson NewLesson()
        {
            var l = new ShortestPathLesson();
            l.Initialize(new LessonContext());
            l.Load(LessonTestData.Load(ShortestPathLesson.IdText));
            return l;
        }

        private static ShortestPathResult R(ShortestPathLesson l) => l.CurrentSnapshot.ResultAs<ShortestPathResult>();
        private static string Body(ShortestPathLesson l, string key) => l.Explain().Single(e => e.Key == key).Body;

        // ---------------- 例のグラフ（手計算） ----------------

        [Test]
        public void 初期状態は6駅の路線図で_AからFは13()
        {
            var l = NewLesson();
            var r = R(l);
            Assert.AreEqual(GraphPresets.Basic, r.Preset);
            // A0, C2, B=min(4, 2+1)=3, D=min(3+5, 2+8)=8, E=min(2+9, 8+2)=10, F=min(8+6, 10+3)=13
            CollectionAssert.AreEqual(new int?[] { 0, 3, 2, 8, 10, 13 }, r.Dijkstra.Distances);
            CollectionAssert.AreEqual(new[] { 0, 2, 1, 3, 4, 5 }, r.Path);
            StringAssert.Contains("A から F への最短経路は A → C → B → D → E → F。長さは 2 + 1 + 5 + 2 + 3 = 13。", Body(l, "result"));
        }

        [Test]
        public void ほかの例のグラフ_手計算()
        {
            var l = NewLesson();
            l.TrySetParameter(Preset, ParameterValue.Choice(GraphPresets.Detour));
            Assert.AreEqual(7, R(l).Distance, "直接の 9 より A-B-C-D の 7");
            l.TrySetParameter(Preset, ParameterValue.Choice(GraphPresets.OneWay));
            Assert.IsTrue(R(l).Graph.Directed);
            Assert.AreEqual(8, R(l).Distance);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, R(l).Path);
            l.TrySetParameter(Preset, ParameterValue.Choice(GraphPresets.Unreachable));
            Assert.IsNull(R(l).Distance);
            StringAssert.Contains("E へは A から辺をたどって行けないので、距離は ∞", Body(l, "result"));
        }

        [Test]
        public void 計算過程の文は最初の状態とステップごとの確定と更新の理由()
        {
            var l = NewLesson();
            var steps = l.CurrentSnapshot.Steps;
            Assert.AreEqual(R(l).Dijkstra.Steps.Count + 1, steps.Count, "最初の状態＋各ステップ");
            StringAssert.Contains("出発点 A だけ距離 0", steps[0].Detail);
            Assert.AreEqual("ステップ 2：C を確定（距離 2）", steps[2].Title);
            StringAssert.Contains("C 経由で B へ：d(C) + w(C,B) = 2 + 1 = 3 < 4 なので、d(B) を 4 → 3 に更新（前の頂点は C）", steps[2].Detail);
            StringAssert.Contains("C 経由で D へ：d(C) + w(C,D) = 2 + 8 = 10 < ∞ なので、d(D) を ∞ → 10 に更新", steps[2].Detail);
            // ステップ 4（D を確定、距離 8）：E は 11 → 10 に更新
            StringAssert.Contains("8 + 2 = 10 < 11", steps[4].Detail);
            // 最後の F は出る辺の行き先がすべて確定済み
            StringAssert.Contains("更新は無い", steps[steps.Count - 1].Detail);
        }

        [Test]
        public void 全ての例_全ての出発点と目的地で_文は計算の記録と一致しテンプレートの名前が残らない()
        {
            var l = NewLesson();
            var count = 0;
            foreach (var preset in GraphPresets.AllChoices.Where(p => p != GraphPresets.Custom))
            {
                l.TrySetParameter(Preset, ParameterValue.Choice(preset));
                var n = R(l).Graph.VertexCount;
                for (var s = 0; s < n; s++)
                    for (var t = 0; t < n; t++)
                    {
                        Assert.IsTrue(l.TrySetParameter(Src, ParameterValue.Integer(s)).Accepted);
                        Assert.IsTrue(l.TrySetParameter(Dst, ParameterValue.Integer(t)).Accepted);
                        var r = R(l);
                        var g = r.Graph;
                        var result = Body(l, "result");
                        if (r.Path != null && s != t)
                        {
                            StringAssert.Contains(string.Join(" → ", r.Path.Select(g.LabelOf)), result);
                            StringAssert.Contains("= " + r.Distance + "。", result);
                        }
                        var snap = l.CurrentSnapshot;
                        foreach (var st in snap.Steps) StringAssert.DoesNotContain("{", st.Title + st.Detail);
                        for (var k = 0; k < r.Dijkstra.Steps.Count; k++)
                            foreach (var x in r.Dijkstra.Steps[k].Relaxations)
                                StringAssert.Contains(" = " + x.Candidate + (x.Updated ? " < " : " ≥ "), snap.Steps[k + 1].Detail);
                        count++;
                    }
            }
            Assert.Greater(count, 80);
        }

        // ---------------- 操作と拒否 ----------------

        private static int[,] Weights(ShortestPathLesson l) => l.CurrentSnapshot.Parameters[W].ToIntMatrix();

        [Test]
        public void 重みを変えると手で編集したグラフになり距離が変わる()
        {
            var l = NewLesson();
            var m = Weights(l);
            m[0, 5] = m[5, 0] = 1; // A–F を重み 1 で直結
            Assert.IsTrue(l.TrySetParameter(W, ParameterValue.IntMatrix(m)).Accepted);
            Assert.AreEqual(GraphPresets.Custom, R(l).Preset);
            Assert.AreEqual(1, R(l).Distance);
        }

        [Test]
        public void おかしな値は理由付きで拒否し状態を変えない()
        {
            var cases = new List<(string, string, Func<ShortestPathLesson, ParameterValue>, string)>
            {
                ("頂点が多すぎる", Size, _ => ParameterValue.Integer(9), "範囲"),
                ("頂点が少なすぎる", Size, _ => ParameterValue.Integer(1), "範囲"),
                ("重み 10", W, l => { var m = Weights(l); m[0, 1] = m[1, 0] = 10; return ParameterValue.IntMatrix(m); }, "0〜9"),
                ("負の重み", W, l => { var m = Weights(l); m[0, 1] = m[1, 0] = -1; return ParameterValue.IntMatrix(m); }, "負の重み"),
                ("ループ", W, l => { var m = Weights(l); m[2, 2] = 3; return ParameterValue.IntMatrix(m); }, "自分自身"),
                ("無向なのに片方向", W, l => { var m = Weights(l); m[0, 1] = 7; return ParameterValue.IntMatrix(m); }, "行きと帰り"),
                ("表の大きさ違い", W, _ => ParameterValue.IntMatrix(new int[3, 3]), "大きさ"),
                ("出発点が範囲外", Src, _ => ParameterValue.Integer(6), "出発点"),
                ("目的地が範囲外", Dst, _ => ParameterValue.Integer(-1), "目的地"),
                ("知らない例", Preset, _ => ParameterValue.Choice("x"), "無い"),
                ("知らない向き", Dir, _ => ParameterValue.Choice("x"), "無向"),
            };
            foreach (var (name, id, value, reason) in cases)
            {
                var l = NewLesson();
                var before = l.CurrentSnapshot;
                var r = l.TrySetParameter(id, value(l));
                Assert.IsFalse(r.Accepted, name);
                StringAssert.Contains(reason, r.Reason, name);
                Assert.AreSame(before, l.CurrentSnapshot, name + "：状態を変えない");
            }
        }

        [Test]
        public void 有向で片方向の辺があると無向にできない_理由に辺を書く()
        {
            var l = NewLesson();
            l.TrySetParameter(Preset, ParameterValue.Choice(GraphPresets.OneWay));
            var r = l.TrySetParameter(Dir, ParameterValue.Choice(ShortestPathLesson.Undirected));
            Assert.IsFalse(r.Accepted);
            StringAssert.Contains("A→B は 3、B→A は 0", r.Reason);
            // 無向 → 有向はいつでもできる（両向きの辺になる）
            l.TrySetParameter(Preset, ParameterValue.Choice(GraphPresets.Basic));
            Assert.IsTrue(l.TrySetParameter(Dir, ParameterValue.Choice(ShortestPathLesson.DirectedChoice)).Accepted);
            Assert.AreEqual(13, R(l).Distance, "両向きの辺なので距離は同じ");
            Assert.AreEqual(GraphPresets.Custom, R(l).Preset);
        }

        [Test]
        public void 頂点を減らすと範囲の辺だけ残り_出発点と目的地は範囲に寄せる()
        {
            var l = NewLesson(); // 出発点 A、目的地 F（5）
            Assert.IsTrue(l.TrySetParameter(Size, ParameterValue.Integer(4)).Accepted);
            Assert.AreEqual(3, l.CurrentSnapshot.Parameters[Dst].AsInteger);
            Assert.AreEqual(GraphPresets.Custom, R(l).Preset);
            Assert.AreEqual(5, R(l).Graph.Weight(1, 3), "B–D（重み 5）は残る");
        }

        // ---------------- 復元 ----------------

        [Test]
        public void 保存したパラメータから同じ状態に戻る()
        {
            var src = NewLesson();
            foreach (var preset in GraphPresets.AllChoices.Where(p => p != GraphPresets.Custom))
            {
                src.TrySetParameter(Preset, ParameterValue.Choice(preset));
                src.TrySetParameter(Dst, ParameterValue.Integer(1));
                var t = NewLesson();
                Assert.IsTrue(t.Restore(src.CurrentSnapshot.Parameters).Accepted, preset);
                foreach (var kv in src.CurrentSnapshot.Parameters) Assert.AreEqual(kv.Value, t.CurrentSnapshot.Parameters[kv.Key], preset + " " + kv.Key);
            }
            var bad = src.CurrentSnapshot.Parameters.ToDictionary(kv => kv.Key, kv => kv.Value);
            bad[W] = ParameterValue.IntMatrix(new int[2, 2]);
            var l = NewLesson();
            var before = l.CurrentSnapshot;
            Assert.IsFalse(l.Restore(bad).Accepted);
            Assert.AreSame(before, l.CurrentSnapshot);
        }

        [Test]
        public void 文章が欠けた教材データは読み込みで全部報告する()
        {
            var good = LessonTestData.Load(ShortestPathLesson.IdText);
            var texts = good.Texts.ToDictionary(kv => kv.Key, kv => kv.Value);
            texts.Remove("step.settle");
            texts["result.path"] = "{source} {typo}";
            var broken = new LessonDefinition(good.Id, good.Unit, good.Title, good.Summary, good.Goals, good.Terms,
                good.Formulas, good.Sections, good.Parameters.Values, texts);
            var l = new ShortestPathLesson();
            l.Initialize(new LessonContext());
            var e = Assert.Throws<LessonDataException>(() => l.Load(broken));
            Assert.AreEqual(2, e.Problems.Count, string.Join("\n", e.Problems));
        }
    }

    /// <summary>
    /// 「最短経路」の練習問題。正解は教材とは別に、このテストの中の素朴な計算
    /// （ベルマン–フォード法、出発点からのすべての単純な経路の列挙）で確かめる。
    /// </summary>
    public class ShortestPathExerciseTests
    {
        private const int Seeds = 300;

        private static ShortestPathExerciseData Data(IExercise e) => (ShortestPathExerciseData)e.Data;

        private static int?[] BellmanFord(WeightedGraph g, int s)
        {
            var n = g.VertexCount;
            var d = new int?[n];
            d[s] = 0;
            for (var round = 0; round < n; round++)
                for (var a = 0; a < n; a++)
                    for (var b = 0; b < n; b++)
                    {
                        var w = g.Weight(a, b);
                        if (w.HasValue && d[a].HasValue && (!d[b].HasValue || d[a] + w < d[b])) d[b] = d[a] + w;
                    }
            return d;
        }

        /// <summary>s から t へのすべての単純な経路。</summary>
        private static List<List<int>> AllPaths(WeightedGraph g, int s, int t)
        {
            var result = new List<List<int>>();
            var path = new List<int> { s };
            void Go(int v)
            {
                if (v == t) { result.Add(new List<int>(path)); return; }
                for (var u = 0; u < g.VertexCount; u++)
                    if (g.HasEdge(v, u) && !path.Contains(u)) { path.Add(u); Go(u); path.RemoveAt(path.Count - 1); }
            }
            Go(s);
            return result;
        }

        private static bool[,] Marks(WeightedGraph g, IReadOnlyList<int> path, bool reversed = false)
        {
            var m = new bool[g.VertexCount, g.VertexCount];
            for (var i = 0; i + 1 < path.Count; i++)
                if (reversed) m[path[i + 1], path[i]] = true; else m[path[i], path[i + 1]] = true;
            return m;
        }

        private static IExercise Make(string kind, int seed) => ShortestPathLessonTests.NewLesson().CreateExercise(kind, seed);

        [Test]
        public void 種類は3つ_同じ種なら同じ問題_問題はばらつく()
        {
            var l = ShortestPathLessonTests.NewLesson();
            CollectionAssert.AreEqual(ShortestPathExercises.Kinds, l.ExerciseKinds.Select(k => k.Id));
            foreach (var kind in ShortestPathExercises.Kinds)
            {
                var seen = new HashSet<string>();
                for (var seed = 0; seed < 200; seed++)
                {
                    var a = l.CreateExercise(kind, seed);
                    var b = l.CreateExercise(kind, seed);
                    Assert.AreEqual(a.Prompt, b.Prompt);
                    var d = Data(a);
                    var key = string.Join(",", d.Graph.Edges().Select(e => e.From + "-" + e.To + ":" + e.Weight)) + "|" + d.Source + ">" + d.Target + "#" + d.ShownSteps;
                    Assert.AreEqual(key, string.Join(",", Data(b).Graph.Edges().Select(e => e.From + "-" + e.To + ":" + e.Weight)) + "|" + Data(b).Source + ">" + Data(b).Target + "#" + Data(b).ShownSteps);
                    seen.Add(key);
                    StringAssert.DoesNotContain("{", a.Prompt);
                }
                Assert.Greater(seen.Count, 180, kind + "：問題がほとんど重複しない");
            }
        }

        [Test]
        public void 最短距離_正解はベルマンフォード法と一致し_違う数や到達できないは理由付きで不正解()
        {
            var unreachableSeen = 0;
            for (var seed = 0; seed < Seeds; seed++)
            {
                var e = Make(ShortestPathExercises.Distance, seed);
                Assert.AreEqual(AnswerFormat.Integer, e.Format);
                var d = Data(e);
                var truth = BellmanFord(d.Graph, d.Source)[d.Target];
                Assert.AreNotEqual(d.Source, d.Target);
                var g = e.Grade(Answer.Integer(truth));
                Assert.IsTrue(g.Correct, "seed=" + seed + " " + g.Summary);
                if (truth.HasValue)
                {
                    var tooLong = e.Grade(Answer.Integer(truth + 1));
                    Assert.IsFalse(tooLong.Correct);
                    StringAssert.Contains("より短い経路がある", tooLong.Details[0]);
                    var tooShort = e.Grade(Answer.Integer(truth - 1));
                    Assert.IsFalse(tooShort.Correct);
                    StringAssert.Contains("行ける経路は無い", tooShort.Details[0]);
                    StringAssert.Contains("行ける", e.Grade(Answer.Integer(null)).Details[0]);
                }
                else
                {
                    unreachableSeen++;
                    StringAssert.Contains("行けない", e.Grade(Answer.Integer(5)).Details[0]);
                }
            }
            Assert.That(unreachableSeen, Is.InRange(15, 90), "ときどき到達できない問題がある");
        }

        [Test]
        public void 次に確定する頂点_見せた状態はダイクストラ法の性質を満たし_最小の頂点ならどれでも正解()
        {
            var ties = 0;
            for (var seed = 0; seed < Seeds; seed++)
            {
                var e = Make(ShortestPathExercises.Next, seed);
                Assert.AreEqual(AnswerFormat.SingleChoice, e.Format);
                var d = Data(e);
                var g = d.Graph;
                var bf = BellmanFord(g, d.Source);
                var dist = d.ShownDistances;
                var settled = d.ShownSettled;
                Assert.AreEqual(d.ShownSteps, settled.Count(x => x));
                for (var v = 0; v < g.VertexCount; v++)
                {
                    if (settled[v]) { Assert.AreEqual(bf[v], dist[v], "確定した頂点の距離は本当の最短距離"); continue; }
                    // 未確定の頂点の距離 = 確定した頂点から1本の辺で来る長さの最小（無ければ ∞）
                    int? best = null;
                    for (var u = 0; u < g.VertexCount; u++)
                        if (settled[u] && g.HasEdge(u, v)) { var c = bf[u] + g.Weight(u, v); if (!best.HasValue || c < best) best = c; }
                    Assert.AreEqual(best, dist[v], "seed=" + seed + " 頂点 " + g.LabelOf(v));
                }
                var open = Enumerable.Range(0, g.VertexCount).Where(v => !settled[v] && dist[v].HasValue).ToList();
                var min = open.Min(v => dist[v].Value);
                var answers = open.Where(v => dist[v] == min).ToList();
                if (answers.Count > 1) ties++;
                foreach (var v in answers) Assert.AreEqual(bf[v], min, "最小の頂点の距離はもう最短距離（だから確定できる）");
                for (var v = 0; v < g.VertexCount; v++)
                {
                    var r = e.Grade(Answer.Single(g.LabelOf(v)));
                    Assert.AreEqual(answers.Contains(v), r.Correct, "seed=" + seed + " 選んだ " + g.LabelOf(v));
                    if (!r.Correct) Assert.IsNotEmpty(r.Details);
                }
                Assert.IsFalse(e.Grade(Answer.Choices(new string[0])).Correct, "何も選ばないのは不正解");
            }
            Assert.Greater(ties, 0, "同点の問題も出る");
        }

        [Test]
        public void 最短経路の辺_最短の経路ならどれでも正解_長い経路や途切れた印は理由付きで不正解()
        {
            var longerSeen = 0;
            for (var seed = 0; seed < Seeds; seed++)
            {
                var e = Make(ShortestPathExercises.PathEdges, seed);
                var d = Data(e);
                var g = d.Graph;
                var paths = AllPaths(g, d.Source, d.Target);
                var min = paths.Min(p => g.PathLength(p).Value);
                Assert.AreEqual(BellmanFord(g, d.Source)[d.Target], min);
                foreach (var p in paths)
                {
                    var r = e.Grade(Answer.Matrix(Marks(g, p)));
                    var shortest = g.PathLength(p).Value == min;
                    Assert.AreEqual(shortest, r.Correct, "seed=" + seed + " " + string.Join("", p.Select(g.LabelOf)));
                    if (!shortest) { longerSeen++; StringAssert.Contains("より長い", r.Details[0]); }
                    if (shortest && !g.Directed) Assert.IsTrue(e.Grade(Answer.Matrix(Marks(g, p, reversed: true))).Correct, "無向なら逆向きの印でもよい");
                }
                Assert.IsFalse(e.Grade(Answer.Matrix(new bool[g.VertexCount, g.VertexCount])).Correct);
                // 最短経路から最後の辺を抜く → 途切れている
                var best = paths.First(p => g.PathLength(p).Value == min);
                var cut = Marks(g, best.Take(best.Count - 1).ToList());
                var rc = e.Grade(Answer.Matrix(cut));
                Assert.IsFalse(rc.Correct);
                StringAssert.Contains("1本の道になっていない", rc.Details[0]);
            }
            Assert.Greater(longerSeen, 50, "最短でない経路も調べた");
        }
    }
}
