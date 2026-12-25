using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Math.Functions;
using ILW.Plots;

namespace ILW.Lessons.Math.Discrete
{
    public enum FunctionCase { Quantifier, Map, Compose }

    /// <summary>
    /// 「述語論理と写像」。同じ「対応の表」を、2 変数の述語・写像・合成写像として読む。
    /// 内容の元：docs/CURRICULUM.md §2-3。
    /// </summary>
    [Lesson(IdText)]
    public sealed class FunctionLesson : LabLesson
    {
        public const string IdText = "math.logic.quantifiers-functions";
        public const int MaxSize = 6;

        public FunctionLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3), new LabField("na", "setup", 1, MaxSize, v => v + " 個"), new LabField("nb", "setup", 1, MaxSize, v => v + " 個"), new LabField("nc", "setup", 1, MaxSize, v => v + " 個"),
        }.Concat(Enumerable.Range(0, MaxSize).Select(i => LabField.Bits("r" + i, "r", MaxSize, MaxSize, v => v["nb"], (y, on, v) => B(v["mode"], y))))
         .Concat(Enumerable.Range(0, MaxSize).Select(i => LabField.Bits("s" + i, "s", MaxSize, MaxSize, v => v["nc"], (y, on, v) => C(y)))).ToList()) { }

        /// <summary>A の要素の名前。</summary>
        public static string A(int x) => (x + 1).ToString();
        /// <summary>B の要素の名前（述語では y の値なので数字、写像では a, b, …）。</summary>
        public static string B(int mode, int y) => mode == 0 ? (y + 1).ToString() : "abcdef"[y].ToString();
        public static string C(int z) => "XYZUVW"[z].ToString();

        private static IReadOnlyDictionary<string, int> Cells(int mode, int nb, int nc, int[] r, int[] s)
        {
            var v = new Dictionary<string, int> { { "mode", mode }, { "na", r.Length }, { "nb", nb }, { "nc", nc } };
            for (var i = 0; i < MaxSize; i++)
            {
                v["r" + i] = i < r.Length ? r[i] : 1;
                v["s" + i] = i < s.Length ? s[i] : 1;
            }
            return v;
        }

        private static readonly int[] DefaultG = { 1, 2, 4, 1 };
        public static IReadOnlyDictionary<string, int> Predicate(int nb, params int[] rows) => Cells(0, nb, 3, rows, DefaultG);
        public static IReadOnlyDictionary<string, int> Map(int nb, params int[] rows) => Cells(1, nb, 3, rows, DefaultG);
        public static IReadOnlyDictionary<string, int> Composite(int nc, int[] f, int[] g) => Cells(2, g.Length, nc, f.Select(y => 1 << y).ToArray(), g.Select(z => 1 << z).ToArray());

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("equal", Predicate(3, 1, 2, 4)), new LabPreset("common", Predicate(3, 3, 2, 6)), new LabPreset("injective", Map(4, 1, 4, 2)),
            new LabPreset("notmap", Map(3, 3, 0, 4)), new LabPreset("compose", Composite(3, new[] { 0, 2, 1 }, new[] { 0, 1, 2, 0 })),
        };

        public override bool Uses(string id, IReadOnlyDictionary<string, int> v)
        {
            if (id == "nc") return v["mode"] == 2;
            if (id.Length == 2 && id[0] == 'r') return id[1] - '0' < v["na"];
            if (id.Length == 2 && id[0] == 's') return v["mode"] == 2 && id[1] - '0' < v["nb"];
            return true;
        }

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new FunctionResult(v);
            var steps = new List<CalculationStep>();
            void Add(string key, string text) => steps.Add(new CalculationStep(Text("step." + key + ".title"), text));
            string Bn(int y) => B(v["mode"], y);
            if (r.Case == FunctionCase.Quantifier)
            {
                var x = r.R;
                Add("ae", x.RowWithoutAny is int bad ? Fill("step.ae.no", "x", A(bad)) : Fill("step.ae.yes", "list", string.Join("、", Enumerable.Range(0, x.Count).Select(i => "x = " + A(i) + " → y = " + Bn(x.Targets(i)[0])))));
                Add("ea", x.CommonTarget is int y ? Fill("step.ea.yes", "y", Bn(y))
                    : Fill("step.ea.no", "list", string.Join("、", Enumerable.Range(0, x.Width).Select(j => "y = " + Bn(j) + " は x = " + A(Enumerable.Range(0, x.Count).First(i => !x[i, j]))))));
                Add("rest", Fill("step.rest.text", "aa", Truth(Enumerable.Range(0, x.Count).All(i => x.Targets(i).Count == x.Width)), "ee", Truth(Enumerable.Range(0, x.Count).Any(i => x.Targets(i).Count > 0)),
                    "ya", Truth(x.TargetWithoutAny == null), "xa", Truth(x.RowWithAll != null)));
                Add("negate", x.ForAllExists ? Text("step.negate.true") : Text("step.negate.false"));
                return (r, steps);
            }
            void Check(string name, FiniteRelation f, System.Func<int, string> from, System.Func<int, string> to)
            {
                if (!f.IsMap)
                {
                    steps.Add(new CalculationStep(Fill("step.map.title", "f", name), f.RowWithoutAny is int none ? Fill("step.map.none", "x", from(none)) : Fill("step.map.many", "x", from(f.RowWithMany.Value), "list", string.Join("、", f.Targets(f.RowWithMany.Value).Select(to)))));
                    return;
                }
                steps.Add(new CalculationStep(Fill("step.map.title", "f", name), Fill("step.map.yes", "list", string.Join("、", Enumerable.Range(0, f.Count).Select(i => name + "(" + from(i) + ") = " + to(f.Apply(i)))))));
                steps.Add(new CalculationStep(Fill("step.inj.title", "f", name), f.Collision is (int, int, int) c ? Fill("step.inj.no", "a", name + "(" + from(c.a) + ")", "b", name + "(" + from(c.b) + ")", "y", to(c.target)) : Text("step.inj.yes")));
                steps.Add(new CalculationStep(Fill("step.sur.title", "f", name), f.TargetWithoutAny is int miss ? Fill("step.sur.no", "y", to(miss)) : Text("step.sur.yes")));
            }
            Check("f", r.R, A, Bn);
            if (r.Case == FunctionCase.Compose)
            {
                Check("g", r.G, Bn, C);
                if (r.Composite == null) Add("comp", Text("step.comp.none"));
                else
                {
                    Check("(g○f)", r.Composite, A, C);
                    Add("inverse", r.Composite.IsBijective ? Fill("step.inverse.yes", "list", string.Join("、", Enumerable.Range(0, r.Composite.Width).Select(z => C(z) + " → " + A(r.Composite.Inverse().Apply(z))))) : Text("step.inverse.no"));
                }
            }
            return (r, steps);
        }

        private string Truth(bool b) => Text(b ? "choice.true" : "choice.false");
        private string KindText(FiniteRelation f) => Text("choice." + FunctionResult.KindId(f));

        public override string ResultText(object result)
        {
            var r = (FunctionResult)result;
            if (r.Case == FunctionCase.Quantifier) return Fill("result.quantifier", "ae", Truth(r.R.ForAllExists), "ea", Truth(r.R.ExistsForAll));
            if (r.Case == FunctionCase.Map) return Fill("result.map", "f", KindText(r.R));
            return Fill("result.compose", "f", KindText(r.R), "g", KindText(r.G), "h", r.Composite == null ? Text("choice.undefined") : KindText(r.Composite));
        }

        public override IReadOnlyList<PlotData> Plots(object result) => new PlotData[0];

        protected override IEnumerable<string> TextKeys => new[]
        {
            "result.quantifier:ae,ea", "result.map:f", "result.compose:f,g,h", "step.ae.title", "step.ae.yes:list", "step.ae.no:x", "step.ea.title", "step.ea.yes:y", "step.ea.no:list",
            "step.rest.title", "step.rest.text:aa,ee,ya,xa", "step.negate.title", "step.negate.true", "step.negate.false",
            "step.map.title:f", "step.map.yes:list", "step.map.none:x", "step.map.many:x,list", "step.inj.title:f", "step.inj.yes", "step.inj.no:a,b,y", "step.sur.title:f", "step.sur.yes", "step.sur.no:y",
            "step.comp.title", "step.comp.none", "step.inverse.title", "step.inverse.yes:list", "step.inverse.no",
            "choice.true", "choice.false", "choice.notmap", "choice.bij", "choice.inj", "choice.sur", "choice.neither", "choice.undefined", "choice.q.both", "choice.q.ae", "choice.q.ea", "choice.q.none", "board.composite", "step.negate.rule", "word.none", "word.target:x",
        };

        private static FunctionResult R(object r) => (FunctionResult)r;
        private static readonly string[] TrueFalse = { "true", "false" }, KindIds = { "bij", "inj", "sur", "neither", "notmap" };

        protected override string ChangeText(string id, IReadOnlyDictionary<string, int> before, IReadOnlyDictionary<string, int> after)
        {
            if (Fields.First(f => f.Id == id).Kind != LabFieldKind.Bits) return base.ChangeText(id, before, after);
            var first = id[0] == 'r';
            string Targets(int bits) => bits == 0 ? Text("word.none") : string.Join("・", Enumerable.Range(0, MaxSize).Where(y => (bits >> y & 1) == 1).Select(y => first ? B(before["mode"], y) : C(y)));
            return Fill("word.target", "x", first ? A(id[1] - '0') : B(before["mode"], id[1] - '0')) + "：" + Targets(before[id]) + " → " + Targets(after[id]);
        }

        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                // いま見ている写像（合成なら g○f。作れなければ「写像ではない」）
                string Kind(object r) => R(r).Case == FunctionCase.Compose ? (R(r).Composite == null ? "notmap" : FunctionResult.KindId(R(r).Composite)) : FunctionResult.KindId(R(r).R);
                double KindNumber(object r) => System.Array.IndexOf(KindIds, Kind(r));
                string KindName(double i) => Text("choice." + KindIds[(int)i]);
                bool IsMapCase(IReadOnlyDictionary<string, int> v) => v["mode"] > 0 && new FunctionResult(v).R.IsMap;
                IReadOnlyDictionary<string, int> Column(IReadOnlyDictionary<string, int> v) => With(v, Enumerable.Range(0, v["na"]).SelectMany(i => new object[] { "r" + i, v["r" + i] | 1 }).ToArray());
                return new[]
                {
                    new Change("column", v => Enumerable.Range(0, v["na"]).All(i => (v["r" + i] & 1) == 1) ? null : Column(v), r => R(r).R.ExistsForAll ? 1 : 0, x => Truth(x > 0), v => v["mode"] == 0, TrueFalse, (a, b) => R(b).R.ExistsForAll ? "true" : "false"),
                    new Change("empty", v => v["r0"] == 0 ? null : With(v, "r0", 0), r => R(r).R.ForAllExists ? 1 : 0, x => Truth(x > 0), v => v["mode"] == 0, TrueFalse, (a, b) => R(b).R.ForAllExists ? "true" : "false"),
                    new Change("merge", v => v["na"] < 2 || v["r0"] == v["r1"] ? null : With(v, "r1", v["r0"]), KindNumber, KindName, IsMapCase, KindIds, (a, b) => Kind(b)),
                    new Change("cut", v => v["r0"] == 0 ? null : With(v, "r0", 0), KindNumber, KindName, v => v["mode"] > 0, KindIds, (a, b) => Kind(b)),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("quantifier", "pairs", "order,any,row,never"), ("kind", "na,nb,pairs", "notmap,inj,sur,bij,neither"), ("compose", "f,g,x", "other"), ("negate", "p", "inside,quantifier,order"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "quantifier":
                {
                    // both：∃y∀x も ∀x∃y も真、ae：∀x∃y だけ真、none：どちらも偽
                    var want = Pick(rng, 0, 1, 1, 2);
                    var v = Draw(() => Predicate(3, rng.Next(0, 8), rng.Next(0, 8), rng.Next(0, 8)), x =>
                    {
                        var q = new FunctionResult(x).R;
                        return (want == 0 ? q.ExistsForAll : want == 1 ? q.ForAllExists && !q.ExistsForAll : !q.ForAllExists) && Enumerable.Range(0, 3).Sum(i => q.Targets(i).Count) > 2;
                    });
                    var r = new FunctionResult(v);
                    var correct = want == 0 ? "q.both" : want == 1 ? "q.ae" : "q.none";
                    var mistakes = new Dictionary<string, string> { { "q.ea", "never" } };
                    if (want == 0) { mistakes["q.ae"] = "any"; mistakes["q.none"] = "any"; }
                    if (want == 1) { mistakes["q.both"] = "order"; mistakes["q.none"] = "row"; }
                    if (want == 2) { mistakes["q.both"] = "row"; mistakes["q.ae"] = "row"; }
                    return ChoiceQuestion(kind, seed, Fill("exercise.quantifier.prompt", "pairs", PairText(r.R, 0)), new LabExerciseData(v, r), new[] { "q.both", "q.ae", "q.ea", "q.none" }, correct,
                        new[] { "∀x∃y R(x, y)：" + Truth(r.R.ForAllExists), "∃y∀x R(x, y)：" + Truth(r.R.ExistsForAll) }, mistakes);
                }
                case "kind":
                {
                    var want = Pick(rng, 0, 1, 2, 3, 4);
                    var v = Draw(() =>
                    {
                        int na = rng.Next(2, 5), nb = rng.Next(2, 5);
                        return Map(nb, Enumerable.Range(0, na).Select(_ => want == 4 && rng.Next(0, 3) == 0 ? rng.Next(0, 1 << nb) : 1 << rng.Next(0, nb)).ToArray());
                    }, x => FunctionResult.KindId(new FunctionResult(x).R) == KindIds[want]);
                    var r = new FunctionResult(v);
                    return ChoiceQuestion(kind, seed, Fill("exercise.kind.prompt", "na", string.Join("、", Enumerable.Range(0, r.R.Count).Select(A)), "nb", string.Join("、", Enumerable.Range(0, r.R.Width).Select(y => B(1, y))), "pairs", ArrowText(r.R)),
                        new LabExerciseData(v, r), KindIds, KindIds[want], ExplainKind(r.R), KindIds.Where(k => k != KindIds[want]).ToDictionary(k => k, k => KindIds[want]));
                }
                case "compose":
                {
                    int nb = rng.Next(3, 5), nc = rng.Next(3, 5);
                    var f = Enumerable.Range(0, 3).Select(_ => rng.Next(0, nb)).ToArray();
                    var g = Enumerable.Range(0, nb).Select(_ => rng.Next(0, nc)).ToArray();
                    var x = rng.Next(0, 3);
                    var v = Composite(nc, f, g);
                    var r = new FunctionResult(v);
                    return TextQuestion(kind, seed, rng, Fill("exercise.compose.prompt", "f", ArrowText(r.R), "g", string.Join("、", g.Select((z, y) => B(2, y) + " → " + C(z))), "x", A(x)), new LabExerciseData(v, r), C(r.Composite.Apply(x)),
                        Enumerable.Range(0, nc).Where(z => z != r.Composite.Apply(x)).Select(z => ("other~" + z, C(z))), new[] { "f(" + A(x) + ") = " + B(2, f[x]), "g(" + B(2, f[x]) + ") = " + C(g[f[x]]) });
                }
                default:
                {
                    string n = Pick(rng, 0, 1, 2) switch { 0 => "P", 1 => "Q", _ => "R" };
                    var type = rng.Next(0, 4);
                    var (p, correct, wrong) = type switch
                    {
                        0 => ("∀x " + n + "(x)", "∃x ¬" + n + "(x)", new[] { ("inside", "∀x ¬" + n + "(x)"), ("quantifier", "∃x " + n + "(x)") }),
                        1 => ("∃x " + n + "(x)", "∀x ¬" + n + "(x)", new[] { ("inside", "∃x ¬" + n + "(x)"), ("quantifier", "∀x " + n + "(x)") }),
                        2 => ("∀x∃y " + n + "(x, y)", "∃x∀y ¬" + n + "(x, y)", new[] { ("inside", "∀x∃y ¬" + n + "(x, y)"), ("quantifier", "∃x∀y " + n + "(x, y)"), ("order", "∀y∃x ¬" + n + "(x, y)") }),
                        _ => ("∃y∀x " + n + "(x, y)", "∀y∃x ¬" + n + "(x, y)", new[] { ("inside", "∃y∀x ¬" + n + "(x, y)"), ("quantifier", "∀y∃x " + n + "(x, y)"), ("order", "∃x∀y ¬" + n + "(x, y)") }),
                    };
                    return TextQuestion(kind, seed, rng, Fill("exercise.negate.prompt", "p", p), null, correct, wrong, new[] { Text("step.negate.rule") });
                }
            }
        }

        private static string PairText(FiniteRelation r, int mode) =>
            string.Join("、", Enumerable.Range(0, r.Count).SelectMany(x => r.Targets(x).Select(y => "(" + A(x) + ", " + B(mode, y) + ")")));
        private string ArrowText(FiniteRelation r) =>
            string.Join("、", Enumerable.Range(0, r.Count).Select(x => A(x) + " → " + (r.Targets(x).Count == 0 ? Text("word.none") : string.Join("・", r.Targets(x).Select(y => B(1, y))))));

        private IEnumerable<string> ExplainKind(FiniteRelation f)
        {
            if (f.RowWithoutAny is int none) return new[] { Fill("step.map.none", "x", A(none)) };
            if (f.RowWithMany is int many) return new[] { Fill("step.map.many", "x", A(many), "list", string.Join("、", f.Targets(many).Select(y => B(1, y)))) };
            return new[]
            {
                f.Collision is (int, int, int) c ? Fill("step.inj.no", "a", "f(" + A(c.a) + ")", "b", "f(" + A(c.b) + ")", "y", B(1, c.target)) : Text("step.inj.yes"),
                f.TargetWithoutAny is int miss ? Fill("step.sur.no", "y", B(1, miss)) : Text("step.sur.yes"),
            };
        }
    }

    /// <summary>「述語論理と写像」の計算結果。</summary>
    public sealed class FunctionResult
    {
        public FunctionResult(IReadOnlyDictionary<string, int> v)
        {
            Case = (FunctionCase)v["mode"];
            R = new FiniteRelation(Enumerable.Range(0, v["na"]).Select(i => v["r" + i]), v["nb"]);
            if (Case != FunctionCase.Compose) return;
            G = new FiniteRelation(Enumerable.Range(0, v["nb"]).Select(i => v["s" + i]), v["nc"]);
            if (R.IsMap && G.IsMap) Composite = R.Then(G);
        }

        public FunctionCase Case { get; }
        /// <summary>述語 R(x, y)、または写像 f の表。</summary>
        public FiniteRelation R { get; }
        public FiniteRelation G { get; }
        /// <summary>g○f（f か g が写像でなければ null）。</summary>
        public FiniteRelation Composite { get; }

        public static string KindId(FiniteRelation f) => !f.IsMap ? "notmap" : f.IsBijective ? "bij" : f.IsInjective ? "inj" : f.IsSurjective ? "sur" : "neither";
    }
}
