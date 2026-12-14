using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.Models.Info.Graph;

namespace ILW.Lessons.Info.Graph
{
    /// <summary>練習問題の表示用データ。</summary>
    public sealed class ShortestPathExerciseData
    {
        internal ShortestPathExerciseData(WeightedGraph graph, int source, int target, int shownSteps)
        {
            Graph = graph;
            Source = source;
            Target = target;
            ShownSteps = shownSteps;
            Dijkstra = ILW.Models.Info.Graph.Dijkstra.Run(graph, source);
        }

        public WeightedGraph Graph { get; }
        public int Source { get; }
        /// <summary>目的地（「次に確定する頂点」の問題では使わない：-1）。</summary>
        public int Target { get; }
        /// <summary>「次に確定する頂点」の問題で、もう進めたステップの数（それ以外は 0）。</summary>
        public int ShownSteps { get; }
        public DijkstraResult Dijkstra { get; }

        /// <summary>ShownSteps 回進めたときの距離（0 回なら最初の状態）。</summary>
        public IReadOnlyList<int?> ShownDistances => ShownSteps == 0 ? Dijkstra.InitialDistances : Dijkstra.Steps[ShownSteps - 1].DistancesAfter;
        public IReadOnlyList<bool> ShownSettled => ShownSteps == 0 ? new bool[Graph.VertexCount] : Dijkstra.Steps[ShownSteps - 1].SettledAfter;
    }

    /// <summary>
    /// 「最短経路」の練習問題（3種類）。問題は種から作り、正解はダイクストラ法（Model Engine）で求める。
    /// </summary>
    public static class ShortestPathExercises
    {
        public const string Distance = "distance";
        public const string Next = "next";
        public const string PathEdges = "path";
        public static readonly IReadOnlyList<string> Kinds = Array.AsReadOnly(new[] { Distance, Next, PathEdges });
        private const int MaxTries = 64;

        public static IEnumerable<TextRequirement> Requirements()
        {
            foreach (var k in Kinds)
            {
                yield return new TextRequirement("exercise." + k + ".title");
                yield return new TextRequirement("exercise." + k + ".description");
            }
            yield return new TextRequirement("exercise.size-mismatch", "expected", "actual");
            yield return new TextRequirement("exercise.route", "path", "sum", "length");
            yield return new TextRequirement("exercise.unreachable-word");
            yield return new TextRequirement("exercise.distance.prompt", "source", "target");
            yield return new TextRequirement("exercise.distance.correct", "answer");
            yield return new TextRequirement("exercise.distance.wrong", "answer");
            yield return new TextRequirement("exercise.distance.too-long", "value", "route");
            yield return new TextRequirement("exercise.distance.too-short", "value", "answer");
            yield return new TextRequirement("exercise.distance.reachable", "target", "route");
            yield return new TextRequirement("exercise.distance.unreachable", "source", "target");
            yield return new TextRequirement("exercise.distance.no-answer");
            yield return new TextRequirement("exercise.next.prompt", "done", "source");
            yield return new TextRequirement("exercise.next.correct", "vertices", "distance");
            yield return new TextRequirement("exercise.next.wrong", "vertices", "distance");
            yield return new TextRequirement("exercise.next.settled", "vertex");
            yield return new TextRequirement("exercise.next.larger", "vertex", "value", "best", "distance");
            yield return new TextRequirement("exercise.next.infinite", "vertex");
            yield return new TextRequirement("exercise.next.tie-note");
            yield return new TextRequirement("exercise.next.no-answer");
            yield return new TextRequirement("exercise.path.prompt", "source", "target");
            yield return new TextRequirement("exercise.path.correct", "route");
            yield return new TextRequirement("exercise.path.wrong", "route");
            yield return new TextRequirement("exercise.path.empty");
            yield return new TextRequirement("exercise.path.no-edge", "pairs");
            yield return new TextRequirement("exercise.path.not-path", "source", "target");
            yield return new TextRequirement("exercise.path.longer", "mine", "length");
        }

        public static IReadOnlyList<ExerciseKind> KindsOf(ShortestPathTexts t) =>
            Kinds.Select(k => new ExerciseKind(k, t.T("exercise." + k + ".title"), t.T("exercise." + k + ".description"))).ToList().AsReadOnly();

        public static IExercise Create(ShortestPathTexts texts, string kindId, int seed)
        {
            if (texts == null) throw new ArgumentNullException(nameof(texts));
            var rng = new SeededRandom(seed);
            switch (kindId)
            {
                case Distance: return new DistanceExercise(texts, seed, GenerateDistance(rng));
                case Next: return new NextVertexExercise(texts, seed, GenerateNext(rng));
                case PathEdges: return new PathEdgesExercise(texts, seed, GeneratePath(rng));
                default: throw new ArgumentException("練習問題の種類 \"" + kindId + "\" は無い。", nameof(kindId));
            }
        }

        // ---------------- 問題の生成 ----------------

        internal static WeightedGraph RandomGraph(SeededRandom rng)
        {
            var n = rng.Next(4, 7);
            var directed = rng.Chance(0.4);
            var density = directed ? 0.35 : 0.45;
            var m = new int?[n, n];
            for (var a = 0; a < n; a++)
                for (var b = directed ? 0 : a + 1; b < n; b++)
                {
                    if (a == b || !rng.Chance(density)) continue;
                    var w = rng.Next(1, 10);
                    m[a, b] = w;
                    if (!directed) m[b, a] = w;
                }
            return new WeightedGraph(m, directed);
        }

        private static ShortestPathExerciseData Fallback(int shown)
        {
            var p = GraphPresets.Get(GraphPresets.Basic);
            return new ShortestPathExerciseData(GraphPresets.ToGraph(p.Weights(), p.Directed), p.Source, p.Target, shown);
        }

        /// <summary>最短距離の問題。たいていは2本以上の辺を通る目的地。ときどき（約 15%）到達できない目的地。</summary>
        internal static ShortestPathExerciseData GenerateDistance(SeededRandom rng)
        {
            var wantUnreachable = rng.Chance(0.15);
            for (var i = 0; i < MaxTries; i++)
            {
                var g = RandomGraph(rng);
                var s = rng.Next(0, g.VertexCount);
                if (wantUnreachable) g = CutOff(g, s, rng);
                if (g.Edges().Count() < g.VertexCount - 1) continue; // 辺がほとんど無い問題は出さない
                var r = Dijkstra.Run(g, s);
                var targets = Enumerable.Range(0, g.VertexCount).Where(t => t != s && (wantUnreachable
                    ? !r.Distances[t].HasValue
                    : r.Distances[t].HasValue && r.PathTo(t).Count >= 3)).ToList();
                if (targets.Count == 0) continue;
                return new ShortestPathExerciseData(g, s, targets[rng.Next(0, targets.Count)], 0);
            }
            return Fallback(0);
        }

        /// <summary>
        /// 出発点を含まない頂点の組（1〜2個）へ入る辺を消して、出発点から行けない頂点を作る。
        /// 有向グラフでは入る向きだけ消す（出ていく辺は残る：一方通行で戻れない形）。
        /// </summary>
        internal static WeightedGraph CutOff(WeightedGraph g, int source, SeededRandom rng)
        {
            var n = g.VertexCount;
            var others = Enumerable.Range(0, n).Where(v => v != source).ToArray();
            rng.Shuffle(others);
            var island = new HashSet<int>(others.Take(rng.Next(1, 3)));
            var m = new int?[n, n];
            for (var a = 0; a < n; a++)
                for (var b = 0; b < n; b++)
                {
                    var w = g.Weight(a, b);
                    var into = !island.Contains(a) && island.Contains(b);
                    var outOf = island.Contains(a) && !island.Contains(b);
                    if (into || (!g.Directed && outOf)) continue;
                    m[a, b] = w;
                }
            return new WeightedGraph(m, g.Directed);
        }

        /// <summary>次に確定する頂点の問題。1回以上進めた途中で、未確定で距離が有限の頂点が2つ以上ある状態。</summary>
        internal static ShortestPathExerciseData GenerateNext(SeededRandom rng)
        {
            for (var i = 0; i < MaxTries; i++)
            {
                var g = RandomGraph(rng);
                var s = rng.Next(0, g.VertexCount);
                var r = Dijkstra.Run(g, s);
                var options = Enumerable.Range(1, System.Math.Max(0, r.Steps.Count - 1)).Where(k =>
                {
                    var st = r.Steps[k - 1];
                    return Enumerable.Range(0, g.VertexCount).Count(v => !st.SettledAfter[v] && st.DistancesAfter[v].HasValue) >= 2;
                }).ToList();
                if (options.Count == 0) continue;
                return new ShortestPathExerciseData(g, s, -1, options[rng.Next(0, options.Count)]);
            }
            return Fallback(2);
        }

        /// <summary>最短経路の辺の問題。2本以上の辺を通る目的地。</summary>
        internal static ShortestPathExerciseData GeneratePath(SeededRandom rng)
        {
            for (var i = 0; i < MaxTries; i++)
            {
                var g = RandomGraph(rng);
                var s = rng.Next(0, g.VertexCount);
                var r = Dijkstra.Run(g, s);
                var targets = Enumerable.Range(0, g.VertexCount).Where(t => t != s && r.Distances[t].HasValue && r.PathTo(t).Count >= 3).ToList();
                if (targets.Count == 0) continue;
                return new ShortestPathExerciseData(g, s, targets[rng.Next(0, targets.Count)], 0);
            }
            return Fallback(0);
        }

        internal static string Route(ShortestPathTexts t, WeightedGraph g, IReadOnlyList<int> path) =>
            t.Fill("exercise.route", "path", ShortestPathTexts.PathText(g, path), "sum", ShortestPathTexts.SumText(g, path),
                "length", g.PathLength(path).Value.ToString());

        /// <summary>
        /// 印を付けた辺が source から target への1本の道になっていれば、その頂点の列を返す（なっていなければ null）。
        /// 無向グラフでは (a,b) と (b,a) のどちらに印を付けても同じ辺とみなす。辺が無い所の印は呼ぶ前に調べておくこと。
        /// </summary>
        internal static IReadOnlyList<int> AsPath(WeightedGraph g, bool[,] marks, int source, int target)
        {
            var n = g.VertexCount;
            var edges = new HashSet<(int, int)>();
            for (var a = 0; a < n; a++)
                for (var b = 0; b < n; b++)
                    if (marks[a, b]) edges.Add(g.Directed ? (a, b) : (System.Math.Min(a, b), System.Math.Max(a, b)));
            if (edges.Count == 0) return null;
            var path = new List<int> { source };
            var used = new HashSet<(int, int)>();
            var v = source;
            while (v != target)
            {
                var next = edges.Where(e => !used.Contains(e) && (e.Item1 == v || (!g.Directed && e.Item2 == v))).ToList();
                if (next.Count != 1) return null; // 行き止まり・分かれ道
                var e0 = next[0];
                used.Add(e0);
                v = e0.Item1 == v ? e0.Item2 : e0.Item1;
                if (path.Contains(v)) return null; // 同じ頂点に戻った
                path.Add(v);
            }
            return used.Count == edges.Count ? path : null; // 道に使わない印があれば道ではない
        }
    }

    internal abstract class ShortestPathExerciseBase : IExercise
    {
        protected readonly ShortestPathTexts T;

        protected ShortestPathExerciseBase(ShortestPathTexts texts, string kind, int seed, ShortestPathExerciseData data)
        {
            T = texts;
            KindId = kind;
            Seed = seed;
            Info = data;
        }

        public string KindId { get; }
        public int Seed { get; }
        public abstract string Prompt { get; }
        public abstract AnswerFormat Format { get; }
        public virtual IReadOnlyList<ExerciseChoice> Choices => new ExerciseChoice[0];
        public int MatrixSize => Info.Graph.VertexCount;
        public virtual bool[,] InitialMatrix => new bool[MatrixSize, MatrixSize];
        public object Data => Info;
        protected ShortestPathExerciseData Info { get; }
        protected WeightedGraph G => Info.Graph;
        protected string L(int v) => G.LabelOf(v);
        public abstract GradeResult Grade(Answer answer);
    }

    /// <summary>① 最短距離を数で答える（到達できなければ「到達できない」）。</summary>
    internal sealed class DistanceExercise : ShortestPathExerciseBase
    {
        public DistanceExercise(ShortestPathTexts t, int seed, ShortestPathExerciseData d) : base(t, ShortestPathExercises.Distance, seed, d) { }

        public override string Prompt => T.Fill("exercise.distance.prompt", "source", L(Info.Source), "target", L(Info.Target));
        public override AnswerFormat Format => AnswerFormat.Integer;

        public override GradeResult Grade(Answer answer)
        {
            if (answer == null) throw new ArgumentNullException(nameof(answer));
            var expected = Info.Dijkstra.Distances[Info.Target];
            var path = Info.Dijkstra.PathTo(Info.Target);
            var answerText = expected.HasValue ? expected.Value.ToString() : T.T("exercise.unreachable-word");
            var route = path != null ? ShortestPathExercises.Route(T, G, path) : null;
            if (answer.Format != AnswerFormat.Integer)
                return new GradeResult(false, T.Fill("exercise.distance.wrong", "answer", answerText), new[] { T.T("exercise.distance.no-answer") });
            var given = answer.Number;
            if (given == expected)
                return new GradeResult(true, T.Fill("exercise.distance.correct", "answer", answerText), route != null ? new[] { route } : null);

            var details = new List<string>();
            if (!expected.HasValue) details.Add(T.Fill("exercise.distance.unreachable", "source", L(Info.Source), "target", L(Info.Target)));
            else if (!given.HasValue) details.Add(T.Fill("exercise.distance.reachable", "target", L(Info.Target), "route", route));
            else if (given.Value > expected.Value) details.Add(T.Fill("exercise.distance.too-long", "value", given.Value.ToString(), "route", route));
            else details.Add(T.Fill("exercise.distance.too-short", "value", given.Value.ToString(), "answer", answerText));
            return new GradeResult(false, T.Fill("exercise.distance.wrong", "answer", answerText), details);
        }
    }

    /// <summary>② 途中の状態から、次に確定する頂点を1つ選ぶ。未確定で距離が最小の頂点ならどれでも正解。</summary>
    internal sealed class NextVertexExercise : ShortestPathExerciseBase
    {
        public NextVertexExercise(ShortestPathTexts t, int seed, ShortestPathExerciseData d) : base(t, ShortestPathExercises.Next, seed, d) { }

        public override string Prompt => T.Fill("exercise.next.prompt", "done", Info.ShownSteps.ToString(), "source", L(Info.Source));
        public override AnswerFormat Format => AnswerFormat.SingleChoice;
        public override IReadOnlyList<ExerciseChoice> Choices =>
            Enumerable.Range(0, G.VertexCount).Select(v => new ExerciseChoice(L(v), L(v))).ToList().AsReadOnly();

        /// <summary>正解（未確定で距離が最小の頂点すべて）。</summary>
        internal IReadOnlyList<int> Best()
        {
            var dist = Info.ShownDistances;
            var settled = Info.ShownSettled;
            var open = Enumerable.Range(0, G.VertexCount).Where(v => !settled[v] && dist[v].HasValue).ToList();
            var min = open.Min(v => dist[v].Value);
            return open.Where(v => dist[v].Value == min).ToList();
        }

        public override GradeResult Grade(Answer answer)
        {
            if (answer == null) throw new ArgumentNullException(nameof(answer));
            var best = Best();
            var bestDistance = Info.ShownDistances[best[0]].Value.ToString();
            var vertices = string.Join("・", best.Select(L));
            var details = new List<string>();
            if (best.Count > 1) details.Add(T.T("exercise.next.tie-note"));
            if (answer.ChoiceIds.Count != 1)
                return new GradeResult(false, T.Fill("exercise.next.wrong", "vertices", vertices, "distance", bestDistance),
                    new[] { T.T("exercise.next.no-answer") }.Concat(details));
            var chosen = Enumerable.Range(0, G.VertexCount).FirstOrDefault(v => L(v) == answer.ChoiceIds[0]);
            var known = Enumerable.Range(0, G.VertexCount).Any(v => L(v) == answer.ChoiceIds[0]);
            if (known && best.Contains(chosen))
                return new GradeResult(true, T.Fill("exercise.next.correct", "vertices", vertices, "distance", bestDistance), details);

            if (!known) details.Insert(0, T.T("exercise.next.no-answer"));
            else if (Info.ShownSettled[chosen]) details.Insert(0, T.Fill("exercise.next.settled", "vertex", L(chosen)));
            else if (!Info.ShownDistances[chosen].HasValue) details.Insert(0, T.Fill("exercise.next.infinite", "vertex", L(chosen)));
            else details.Insert(0, T.Fill("exercise.next.larger", "vertex", L(chosen), "value", Info.ShownDistances[chosen].Value.ToString(),
                "best", vertices, "distance", bestDistance));
            return new GradeResult(false, T.Fill("exercise.next.wrong", "vertices", vertices, "distance", bestDistance), details);
        }
    }

    /// <summary>③ 最短経路の辺に印を付ける。出発点から目的地への1本の道で、長さが最短距離なら正解（最短経路が複数でもよい）。</summary>
    internal sealed class PathEdgesExercise : ShortestPathExerciseBase
    {
        public PathEdgesExercise(ShortestPathTexts t, int seed, ShortestPathExerciseData d) : base(t, ShortestPathExercises.PathEdges, seed, d) { }

        public override string Prompt => T.Fill("exercise.path.prompt", "source", L(Info.Source), "target", L(Info.Target));
        public override AnswerFormat Format => AnswerFormat.Matrix;

        public override GradeResult Grade(Answer answer)
        {
            if (answer == null) throw new ArgumentNullException(nameof(answer));
            var n = G.VertexCount;
            var expectedPath = Info.Dijkstra.PathTo(Info.Target);
            var length = Info.Dijkstra.Distances[Info.Target].Value;
            var route = ShortestPathExercises.Route(T, G, expectedPath);
            if (answer.Format != AnswerFormat.Matrix || answer.MatrixSize != n)
                return new GradeResult(false, T.Fill("exercise.size-mismatch", "expected", n + "×" + n,
                    "actual", answer.Format == AnswerFormat.Matrix ? answer.MatrixSize + "×" + answer.MatrixSize : "選択肢"), null);
            var marks = answer.ToMatrix();
            var noEdge = new List<string>();
            var any = false;
            for (var a = 0; a < n; a++)
                for (var b = 0; b < n; b++)
                    if (marks[a, b])
                    {
                        any = true;
                        if (!G.HasEdge(a, b)) noEdge.Add("(" + L(a) + "," + L(b) + ")");
                    }
            if (!any) return new GradeResult(false, T.Fill("exercise.path.wrong", "route", route), new[] { T.T("exercise.path.empty") });
            if (noEdge.Count > 0)
                return new GradeResult(false, T.Fill("exercise.path.wrong", "route", route), new[] { T.Fill("exercise.path.no-edge", "pairs", string.Join("、", noEdge)) });
            var mine = ShortestPathExercises.AsPath(G, marks, Info.Source, Info.Target);
            if (mine == null)
                return new GradeResult(false, T.Fill("exercise.path.wrong", "route", route),
                    new[] { T.Fill("exercise.path.not-path", "source", L(Info.Source), "target", L(Info.Target)) });
            var mineLength = G.PathLength(mine).Value;
            if (mineLength == length)
                return new GradeResult(true, T.Fill("exercise.path.correct", "route", ShortestPathExercises.Route(T, G, mine)), null);
            return new GradeResult(false, T.Fill("exercise.path.wrong", "route", route),
                new[] { T.Fill("exercise.path.longer", "mine", ShortestPathExercises.Route(T, G, mine), "length", length.ToString()) });
        }
    }
}
