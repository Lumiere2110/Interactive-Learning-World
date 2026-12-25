using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Math.Graphs;
using ILW.Plots;

namespace ILW.Lessons.Math.Discrete
{
    public enum GraphLook { Degree, Euler, Hamilton, Color, Planar }

    /// <summary>
    /// 「グラフ理論の基礎」。頂点と辺を自由に変え、次数・オイラー路・ハミルトン路・彩色・平面性を調べる。
    /// 重みつきの最短経路は別の教材（info.graph.shortest-path）。設計：docs/S6_LESSONS_DESIGN.md。
    /// </summary>
    [Lesson(IdText)]
    public sealed class GraphLesson : LabLesson
    {
        public const string IdText = "math.graph.basics";
        public const int MaxSize = SimpleGraph.MaxVertices;

        // e0〜e6：頂点 i と、それより後ろの頂点 i+1, i+2, … をつなぐ辺
        public GraphLesson() : base(IdText, new[] { LabField.Option("look", "setup", 5), new LabField("n", "setup", 2, MaxSize, v => v + " 個") }
            .Concat(Enumerable.Range(0, MaxSize - 1).Select(i => LabField.Bits("e" + i, "edges", MaxSize - 1 - i, MaxSize - 1, v => System.Math.Max(0, v["n"] - 1 - i), (b, on, v) => Name(i + 1 + b)))).ToList()) { }

        public static string Name(int v) => ((char)('A' + v)).ToString();
        private static string Edge((int a, int b) e) => Name(e.a) + "–" + Name(e.b);
        private static string Path(IEnumerable<int> path) => string.Join(" → ", path.Select(Name));

        public static SimpleGraph GraphOf(IReadOnlyDictionary<string, int> v)
        {
            var n = v["n"];
            return new SimpleGraph(n, from a in Enumerable.Range(0, n - 1) from b in Enumerable.Range(a + 1, n - 1 - a) where (v["e" + a] >> (b - a - 1) & 1) != 0 select (a, b));
        }

        public static IReadOnlyDictionary<string, int> ValuesOf(GraphLook look, SimpleGraph g)
        {
            var v = new Dictionary<string, int> { { "look", (int)look }, { "n", g.VertexCount } };
            for (var a = 0; a < MaxSize - 1; a++) v["e" + a] = g.Edges.Where(e => e.a == a).Sum(e => 1 << (e.b - a - 1));
            return v;
        }

        /// <summary>「AB AC」のように書いた辺から作る。</summary>
        private static SimpleGraph Of(int n, string edges) => new SimpleGraph(n, edges.Split(' ').Select(e => (e[0] - 'A', e[1] - 'A')));

        public static readonly SimpleGraph Cube = new SimpleGraph(8, Enumerable.Range(0, 8).Select(i => (i, (i + 1) % 8)).Concat(Enumerable.Range(0, 4).Select(i => (2 * i, (2 * i + 3) % 8))));

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("degree", ValuesOf(GraphLook.Degree, Of(6, "AB AC BC CD EF"))), new LabPreset("envelope", ValuesOf(GraphLook.Euler, Of(5, "AB AE BC BD BE CD CE DE"))),
            new LabPreset("cube", ValuesOf(GraphLook.Hamilton, Cube)), new LabPreset("wheel", ValuesOf(GraphLook.Color, Of(6, "AB BC CD DE AE AF BF CF DF EF"))),
            new LabPreset("k5", ValuesOf(GraphLook.Planar, SimpleGraph.Complete(5))), new LabPreset("k33", ValuesOf(GraphLook.Planar, Of(6, "AB AD AF BC BE CD CF DE EF"))),
        };

        public override bool Uses(string id, IReadOnlyDictionary<string, int> v) => id[0] != 'e' || id[1] - '0' < v["n"] - 1;

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new GraphResult(v);
            var g = r.Graph;
            var steps = new List<CalculationStep>();
            void Add(string title, string key, params string[] a) => steps.Add(new CalculationStep(Text("step." + title + ".title"), Fill("step." + key, a)));
            string all = string.Join("、", Enumerable.Range(0, g.VertexCount).Select(x => Name(x) + "：" + g.Degree(x)));
            string odd = g.OddVertices.Count == 0 ? Text("word.none") : string.Join("・", g.OddVertices.Select(Name)) + "（" + g.OddVertices.Count + " 個）";
            string parts = string.Join("、", g.Components().Select(c => "｛" + string.Join(", ", c.Select(Name)) + "｝"));
            switch (r.Look)
            {
                case GraphLook.Degree:
                    Add("degrees", "degrees.text", "list", all);
                    Add("sum", "sum.text", "sum", g.DegreeSum.ToString(), "edges", g.EdgeCount.ToString());
                    Add("odd", "odd.text", "odd", odd);
                    Add("parts", "parts.text", "count", g.Components().Count.ToString(), "list", parts);
                    break;
                case GraphLook.Euler:
                    var pieces = g.Components().Count(c => c.Count > 1);
                    Add("joined", pieces <= 1 ? "joined.yes" : "joined.no");
                    Add("odd", "odd.text", "odd", odd);
                    Add("trail", "trail." + r.EulerId, "path", r.Trail == null ? "" : Path(r.Trail));
                    break;
                case GraphLook.Hamilton:
                    Add("search", "search.text");
                    Add("cycle", r.HamiltonCycle == null ? "cycle.no" : "cycle.yes", "path", r.HamiltonCycle == null ? "" : Path(r.HamiltonCycle.Concat(new[] { r.HamiltonCycle[0] })));
                    Add("path", r.HamiltonPath == null ? "path.no" : "path.yes", "path", r.HamiltonPath == null ? "" : Path(r.HamiltonPath));
                    break;
                case GraphLook.Color:
                    if (r.OddCycle == null) Add("two", "two.yes", "a", Group(r.TwoColors, 0), "b", Group(r.TwoColors, 1));
                    else Add("two", "two.no", "path", Path(r.OddCycle.Concat(new[] { r.OddCycle[0] })), "length", r.OddCycle.Count.ToString());
                    Add("least", "least.text", "k", r.Chromatic.ToString(), "list", string.Join("\n", Enumerable.Range(0, r.Chromatic).Select(c => c + 1 + "：" + Group(r.Coloring, c))));
                    break;
                default:
                    int n = g.VertexCount, m = g.EdgeCount;
                    if (n >= 3) Add("bound", m > 3 * n - 6 ? "bound.over" : "bound.within", "v", n.ToString(), "e", m.ToString(), "max", (3 * n - 6).ToString());
                    if (n >= 3 && !r.HasTriangle) Add("square", m > 2 * n - 4 ? "bound.over" : "bound.within", "v", n.ToString(), "e", m.ToString(), "max", (2 * n - 4).ToString());
                    if (g.Planar) Add("faces", "faces.text", "v", n.ToString(), "e", m.ToString(), "f", g.Faces.ToString(), "c", g.Components().Count.ToString(), "right", (1 + g.Components().Count).ToString());
                    else Add("minor", "minor.text");
                    break;
            }
            return (r, steps);
        }

        private string Group(IReadOnlyList<int> colors, int c)
        {
            var s = string.Join("・", Enumerable.Range(0, colors.Count).Where(v => colors[v] == c).Select(Name));
            return s == "" ? Text("word.none") : s;
        }

        public override string ResultText(object result)
        {
            var r = (GraphResult)result;
            var g = r.Graph;
            var size = Fill("result.size", "v", g.VertexCount.ToString(), "e", g.EdgeCount.ToString()) + "\n";
            switch (r.Look)
            {
                case GraphLook.Degree: return size + Fill("result.degree", "sum", g.DegreeSum.ToString(), "odd", g.OddVertices.Count.ToString(), "parts", g.Components().Count.ToString());
                case GraphLook.Euler: return size + Text("choice." + r.EulerId);
                case GraphLook.Hamilton: return size + Text("choice." + r.HamiltonId);
                case GraphLook.Color: return size + Fill("result.color", "k", r.Chromatic.ToString(), "two", Text(r.OddCycle == null ? "word.bipartite" : "word.notbipartite"));
                default: return size + (g.Planar ? Fill("result.planar", "f", g.Faces.ToString()) : Text("choice.nonplanar"));
            }
        }

        public override IReadOnlyList<PlotData> Plots(object result) => new PlotData[0];

        protected override IEnumerable<string> TextKeys => new[]
        {
            "word.none", "word.on", "word.off", "word.edge:e", "word.bipartite", "word.notbipartite", "result.size:v,e", "result.degree:sum,odd,parts", "result.color:k,two", "result.planar:f",
            "step.degrees.title", "step.degrees.text:list", "step.sum.title", "step.sum.text:sum,edges", "step.odd.title", "step.odd.text:odd", "step.parts.title", "step.parts.text:count,list",
            "step.joined.title", "step.joined.yes", "step.joined.no", "step.trail.title", "step.trail.circuit:path", "step.trail.trail:path", "step.trail.notrail",
            "step.search.title", "step.search.text", "step.cycle.title", "step.cycle.yes:path", "step.cycle.no", "step.path.title", "step.path.yes:path", "step.path.no",
            "step.two.title", "step.two.yes:a,b", "step.two.no:path,length", "step.least.title", "step.least.text:k,list",
            "step.bound.title", "step.bound.over:v,e,max", "step.bound.within:v,e,max", "step.square.title", "step.faces.title", "step.faces.text:v,e,f,c,right", "step.minor.title", "step.minor.text",
            "choice.circuit", "choice.trail", "choice.notrail", "choice.cycle", "choice.path", "choice.nopath", "choice.planar", "choice.nonplanar", "choice.up", "choice.same", "choice.down", "choice.d2", "choice.d1", "choice.d0",
            "choice.c2", "choice.c3", "choice.c4", "choice.c5", "choice.m.euler", "choice.m.hamilton", "choice.m.color", "choice.m.planar",
            "fact.odd:n", "fact.sum:n", "fact.colors:n", "word.impossible", "word.edges:n",
            "scene.euler.0", "scene.euler.1", "scene.hamilton.0", "scene.hamilton.1", "scene.color.0", "scene.color.1", "scene.planar.0", "scene.planar.1",
            "board.redrawn", "board.crossing", "board.degree",
        };

        private static GraphResult R(object r) => (GraphResult)r;
        private static readonly string[] Moves = { "up", "same", "down" }, Eulers = { "circuit", "trail", "notrail" }, Hamiltons = { "cycle", "path", "nopath" }, Planars = { "planar", "nonplanar" }, Steps = { "d2", "d1", "d0" };
        private static readonly string[] Topics = { "m.euler", "m.hamilton", "m.color", "m.planar" }, Colors = { "c2", "c3", "c4", "c5" };

        protected override string ChangeText(string id, IReadOnlyDictionary<string, int> before, IReadOnlyDictionary<string, int> after)
        {
            if (id[0] != 'e') return base.ChangeText(id, before, after);
            var a = id[1] - '0';
            return string.Join("、", Enumerable.Range(0, MaxSize - 1 - a).Where(b => ((before[id] ^ after[id]) >> b & 1) != 0)
                .Select(b => Fill("word.edge", "e", Edge((a, a + 1 + b))) + "：" + Text((before[id] >> b & 1) != 0 ? "word.on" : "word.off") + " → " + Text((after[id] >> b & 1) != 0 ? "word.on" : "word.off")));
        }

        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                Change Make(string key, GraphLook look, Func<SimpleGraph, SimpleGraph> next, Func<object, double> value, Func<double, string> format, string[] choices, Func<object, object, string> choice) =>
                    new Change(key, v => { var g = next(GraphOf(v)); return g == null ? null : ValuesOf(look, g); }, value, format, v => v["look"] == (int)look, choices, choice);
                SimpleGraph Edit(SimpleGraph g, int n, Func<(int a, int b), bool> keep, params (int, int)[] add) => new SimpleGraph(n, g.Edges.Where(keep).Concat(add));
                (int a, int b)? Missing(SimpleGraph g, Func<int, int, bool> ok) =>
                    (from a in Enumerable.Range(0, g.VertexCount) from b in Enumerable.Range(a + 1, g.VertexCount - a - 1) where !g.Has(a, b) && ok(a, b) select ((int, int)?)(a, b)).FirstOrDefault();
                SimpleGraph Plus(SimpleGraph g, Func<int, int, bool> ok) => Missing(g, ok) is (int, int) e ? Edit(g, g.VertexCount, _ => true, e) : null;
                SimpleGraph Minus(SimpleGraph g) => g.EdgeCount == 0 ? null : Edit(g, g.VertexCount, x => x != g.Edges[0]);
                SimpleGraph Pair(SimpleGraph g)
                {
                    if (g.OddVertices.Count == 0) return Minus(g);
                    var e = (g.OddVertices[0], g.OddVertices[1]);
                    return g.Has(e.Item1, e.Item2) ? Edit(g, g.VertexCount, x => x != e) : Edit(g, g.VertexCount, _ => true, e);
                }
                SimpleGraph Prune(SimpleGraph g)
                {
                    if (g.Degree(0) < 2) return null;
                    var stay = g.Neighbors(0).First();
                    return Edit(g, g.VertexCount, e => e.a != 0 || e.b == stay);
                }
                SimpleGraph Remove(SimpleGraph g)
                {
                    var hub = Enumerable.Range(0, g.VertexCount).OrderByDescending(g.Degree).First();
                    return g.Degree(hub) == 0 ? null : Edit(g, g.VertexCount, e => e.a != hub && e.b != hub);
                }
                SimpleGraph Divide(SimpleGraph g)
                {
                    if (g.VertexCount == MaxSize || g.EdgeCount == 0) return null;
                    var (a, b) = g.Edges[0];
                    return Edit(g, g.VertexCount + 1, e => e != (a, b), (a, g.VertexCount), (b, g.VertexCount));
                }
                string Move(double a, double b) => b > a ? "up" : b < a ? "down" : "same";
                double Odd(object r) => R(r).Graph.OddVertices.Count;
                double Sum(object r) => R(r).Graph.DegreeSum;
                double Color(object r) => R(r).Look == GraphLook.Color ? R(r).Chromatic : 0;
                string OddText(double x) => Fill("fact.odd", "n", ((int)x).ToString());
                string ColorText(double x) => Fill("fact.colors", "n", ((int)x).ToString());
                double Euler(object r) => Array.IndexOf(Eulers, R(r).EulerId);
                double Hamilton(object r) => R(r).Look == GraphLook.Hamilton ? Array.IndexOf(Hamiltons, R(r).HamiltonId) : 0;
                double Flat(object r) => R(r).Graph.Planar ? 0 : 1;
                return new[]
                {
                    Make("add", GraphLook.Degree, g => Plus(g, (a, b) => true), Odd, OddText, Moves, (a, b) => Move(Odd(a), Odd(b))),
                    Make("drop", GraphLook.Degree, Minus, Sum, x => Fill("fact.sum", "n", ((int)x).ToString()), Steps, (a, b) => "d" + (Sum(a) - Sum(b))),
                    Make("pair", GraphLook.Euler, Pair, Euler, x => Text("choice." + Eulers[(int)x]), Eulers, (a, b) => R(b).EulerId),
                    Make("lone", GraphLook.Euler, g => g.VertexCount == MaxSize ? null : Edit(g, g.VertexCount + 1, _ => true), Euler, x => Text("choice." + Eulers[(int)x]), Eulers, (a, b) => R(b).EulerId),
                    Make("prune", GraphLook.Hamilton, Prune, Hamilton, x => Text("choice." + Hamiltons[(int)x]), Hamiltons, (a, b) => R(b).HamiltonId),
                    Make("chord", GraphLook.Hamilton, g => Plus(g, (a, b) => true), Hamilton, x => Text("choice." + Hamiltons[(int)x]), Hamiltons, (a, b) => R(b).HamiltonId),
                    Make("hub", GraphLook.Color, Remove, Color, ColorText, Moves, (a, b) => Move(Color(a), Color(b))),
                    Make("clash", GraphLook.Color, g => { var c = g.MinimumColoring(); return Plus(g, (a, b) => c[a] == c[b]); }, Color, ColorText, Moves, (a, b) => Move(Color(a), Color(b))),
                    Make("minus", GraphLook.Planar, Minus, Flat, x => Text("choice." + Planars[(int)x]), Planars, (a, b) => R(b).Graph.Planar ? "planar" : "nonplanar"),
                    Make("divide", GraphLook.Planar, Divide, Flat, x => Text("choice." + Planars[(int)x]), Planars, (a, b) => R(b).Graph.Planar ? "planar" : "nonplanar"),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("degrees", "n,list", "sum,vertices,impossible,round,up"), ("euler", "v,edges", "circuit,trail,notrail"), ("colors", "v,edges", "more,less"), ("faces", "v,e", "outer,sum,edges"),
            ("model", "scene", "euler,hamilton,color,planar"),
        };

        private static SimpleGraph RandomGraph(SeededRandom rng, int n, int percent) =>
            new SimpleGraph(n, (from a in Enumerable.Range(0, n) from b in Enumerable.Range(a + 1, n - a - 1) select (a, b)).Where(_ => rng.Next(0, 100) < percent));
        private static string EdgeList(SimpleGraph g) => string.Join("、", g.Edges.Select(Edge));

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "degrees":
                {
                    var g = Draw(() => RandomGraph(rng, rng.Next(4, 8), 55), x => x.EdgeCount > 3 && x.EdgeCount != x.VertexCount && Enumerable.Range(0, x.VertexCount).All(v => x.Degree(v) > 0));
                    var d = Enumerable.Range(0, g.VertexCount).Select(g.Degree).ToArray();
                    var broken = rng.Next(0, 3) == 0;
                    if (broken) { var i = rng.Next(0, d.Length); d[i] += d[i] > 1 ? -1 : 1; }
                    var sum = d.Sum();
                    string N(int x) => Fill("word.edges", "n", x.ToString());
                    var none = Text("word.impossible");
                    return TextQuestion(kind, seed, rng, Fill("exercise.degrees.prompt", "n", d.Length.ToString(), "list", string.Join("、", d.OrderByDescending(x => x))), null, broken ? none : N(sum / 2),
                        broken ? new[] { ("round", N(sum / 2)), ("up", N(sum / 2 + 1)), ("sum", N(sum)) } : new[] { ("sum", N(sum)), ("vertices", N(d.Length)), ("impossible", none) },
                        new[] { string.Join(" + ", d.OrderByDescending(x => x)) + " = " + sum });
                }
                case "euler":
                {
                    var want = Pick(rng, 0, 1, 1, 2);
                    var v = Draw(() => ValuesOf(GraphLook.Euler, RandomGraph(rng, rng.Next(4, 7), 60)), x => { var r0 = new GraphResult(x); return r0.EulerId == Eulers[want] && r0.Graph.EdgeCount >= 4 && r0.Graph.Connected; });
                    var r = new GraphResult(v);
                    return ChoiceQuestion(kind, seed, Fill("exercise.euler.prompt", "v", r.Graph.VertexCount.ToString(), "edges", EdgeList(r.Graph)), new LabExerciseData(v, r), Eulers, Eulers[want],
                        new[] { Fill("step.odd.text", "odd", r.Graph.OddVertices.Count == 0 ? Text("word.none") : string.Join("・", r.Graph.OddVertices.Select(Name))) }.Concat(r.Trail == null ? new string[0] : new[] { Path(r.Trail) }),
                        Eulers.Where(x => x != Eulers[want]).ToDictionary(x => x, x => Eulers[want]));
                }
                case "colors":
                {
                    var want = Pick(rng, 2, 3, 3, 4);
                    var v = Draw(() => ValuesOf(GraphLook.Color, RandomGraph(rng, rng.Next(5, 7), want == 2 ? 45 : 65)), x => { var r0 = new GraphResult(x); return r0.Chromatic == want && r0.Graph.Connected; });
                    var r = new GraphResult(v);
                    return ChoiceQuestion(kind, seed, Fill("exercise.colors.prompt", "v", r.Graph.VertexCount.ToString(), "edges", EdgeList(r.Graph)), new LabExerciseData(v, r), Colors, "c" + want,
                        Enumerable.Range(0, want).Select(c => c + 1 + "：" + Group(r.Coloring, c)), Colors.Where(c => c != "c" + want).ToDictionary(c => c, c => c[1] - '0' > want ? "more" : "less"));
                }
                case "faces":
                {
                    var (n, m) = Draw(() => (rng.Next(4, 11), rng.Next(5, 25)), t => t.Item2 >= t.Item1 && t.Item2 <= 3 * t.Item1 - 6);
                    var f = m - n + 2;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.faces.prompt", "v", n.ToString(), "e", m.ToString()), null, f, x => (int)x + " 個",
                        new[] { ("outer", (double)(f - 1)), ("sum", n + m - 2), ("edges", m) }, new[] { n + " − " + m + " + F = 2 → F = " + f });
                }
                default:
                {
                    var i = rng.Next(0, 4);
                    var name = Topics[i].Substring(2);
                    return ChoiceQuestion(kind, seed, Fill("exercise.model.prompt", "scene", Text("scene." + name + "." + rng.Next(0, 2))), null, Topics, Topics[i], new string[0],
                        Topics.Where(t => t != Topics[i]).ToDictionary(t => t, t => name));
                }
            }
        }
    }

    /// <summary>「グラフ理論の基礎」の計算結果。時間のかかる物は、見方に合わせて必要なときだけ求める。</summary>
    public sealed class GraphResult
    {
        private readonly Lazy<IReadOnlyList<(int x, int y)>> drawing;

        public GraphResult(IReadOnlyDictionary<string, int> v)
        {
            Look = (GraphLook)v["look"];
            Graph = GraphLesson.GraphOf(v);
            Trail = Graph.EulerTrail();
            drawing = new Lazy<IReadOnlyList<(int x, int y)>>(() => PlanarDrawing.Find(Graph));
            if (Look == GraphLook.Hamilton) { HamiltonCycle = Graph.HamiltonPath(true); HamiltonPath = Graph.HamiltonPath(false); }
            if (Look == GraphLook.Color)
            {
                if (Graph.TryTwoColor(out var two, out var odd)) TwoColors = two;
                OddCycle = odd;
                Coloring = Graph.MinimumColoring();
            }
        }

        public GraphLook Look { get; }
        public SimpleGraph Graph { get; }
        public string EulerId => Graph.Euler == EulerKind.Circuit ? "circuit" : Graph.Euler == EulerKind.Trail ? "trail" : "notrail";
        public IReadOnlyList<int> Trail { get; }
        public string HamiltonId => HamiltonCycle != null ? "cycle" : HamiltonPath != null ? "path" : "nopath";
        public IReadOnlyList<int> HamiltonCycle { get; }
        public IReadOnlyList<int> HamiltonPath { get; }
        public IReadOnlyList<int> TwoColors { get; }
        public IReadOnlyList<int> OddCycle { get; }
        public IReadOnlyList<int> Coloring { get; }
        public int Chromatic => Coloring.Max() + 1;
        public bool HasTriangle => Graph.Edges.Any(e => Graph.Neighbors(e.a).Any(c => Graph.Has(e.b, c)));
        /// <summary>辺が交わらない描き方（7 × 7 の格子点）。平面グラフでなければ null。</summary>
        public IReadOnlyList<(int x, int y)> Drawing => drawing.Value;
    }
}
