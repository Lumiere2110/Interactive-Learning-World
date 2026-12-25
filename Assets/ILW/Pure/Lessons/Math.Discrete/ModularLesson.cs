using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Math.Numbers;
using ILW.Plots;

namespace ILW.Lessons.Math.Discrete
{
    public enum ModularCase { Remainder, Euclid, Linear, Power }

    /// <summary>「剰余算と合同式」。余り・互除法・一次合同式・べき乗の余り。内容の元：docs/CURRICULUM.md §2-4。</summary>
    [Lesson(IdText)]
    public sealed class ModularLesson : LabLesson
    {
        public const string IdText = "math.number.modular";

        public ModularLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 4), new LabField("a", "setup", -1000, 1000, N) { BigStep = 20 }, new LabField("b", "setup", -1000, 1000, N) { BigStep = 20 },
            new LabField("m", "setup", 2, 60, N), new LabField("e", "setup", 0, 100, N),
        }) { }

        /// <summary>数の文字（負の数は長い横線）。</summary>
        public static string N(int x) => x < 0 ? "−" + -(long)x : x.ToString();
        /// <summary>式の途中に入れる数（負の数はかっこで囲む）。</summary>
        public static string P(int x) => x < 0 ? "(" + N(x) + ")" : N(x);

        public static IReadOnlyDictionary<string, int> Case(ModularCase mode, int a, int b, int m, int e) => Set("mode", (int)mode, "a", a, "b", b, "m", m, "e", e);

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("remainder", Case(ModularCase.Remainder, -7, 13, 5, 13)), new LabPreset("euclid", Case(ModularCase.Euclid, 26, 7, 26, 13)), new LabPreset("linear", Case(ModularCase.Linear, 7, 5, 26, 13)),
            new LabPreset("many", Case(ModularCase.Linear, 2, 4, 6, 13)), new LabPreset("power", Case(ModularCase.Power, 3, 5, 11, 13)),
        };

        public override bool Uses(string id, IReadOnlyDictionary<string, int> v)
        {
            var c = (ModularCase)v["mode"];
            return id == "b" ? c != ModularCase.Power : id == "m" ? c != ModularCase.Euclid : id != "e" || c == ModularCase.Power;
        }

        protected override string CombinationProblem(IReadOnlyDictionary<string, int> v) =>
            v["mode"] == (int)ModularCase.Euclid && v["a"] == 0 && v["b"] == 0 ? Definition == null ? "gcd(0, 0)" : Text("problem.zero") : null;

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new ModularResult(v);
            CalculationStep Step(string key, params string[] a) => new CalculationStep(Text("step." + key + ".title"), Fill("step." + key + ".text", a));
            string a0 = N(r.A), b0 = N(r.B), m0 = N(r.M);
            switch (r.Case)
            {
                case ModularCase.Remainder:
                    return (r, new[]
                    {
                        Step("divide", "a", a0, "qa", P(Integers.Quotient(r.A, r.M)), "ra", N(r.RemainderA), "b", b0, "qb", P(Integers.Quotient(r.B, r.M)), "rb", N(r.RemainderB), "m", m0),
                        Step("difference", "a", a0, "b", P(r.B), "d", N(r.A - r.B), "m", m0, "yes", Text(r.Congruent ? "word.multiple" : "word.notmultiple")),
                        Step("sumproduct", "ra", N(r.RemainderA), "rb", N(r.RemainderB), "m", m0, "sum", N(Integers.Mod((long)r.A + r.B, r.M)), "product", N(Integers.Mod((long)r.A * r.B, r.M))),
                        Step("clang", "a", a0, "m", m0, "c", N(r.A % r.M), "r", N(r.RemainderA)),
                    });
                case ModularCase.Euclid:
                {
                    var lines = r.Steps.Count == 0 ? Text("step.euclid.zero") : string.Join("\n", r.Steps.Select(s => s.A + " = " + s.Quotient + " × " + s.B + " + " + s.Remainder));
                    return (r, new[]
                    {
                        new CalculationStep(Text("step.euclid.title"), lines), Step("gcd", "g", N(r.Gcd)),
                        Step("extended", "a", P(r.A), "x", P(r.X), "b", P(r.B), "y", P(r.Y), "g", N(r.Gcd)),
                    });
                }
                case ModularCase.Linear:
                {
                    var g = N(r.Gcd);
                    var inverse = Integers.Inverse(r.A, r.M);
                    return (r, new[]
                    {
                        Step("lineargcd", "a", a0, "m", m0, "g", g),
                        r.Solutions.Count == 0 ? new CalculationStep(Text("step.solve.title"), Fill("step.solve.none", "b", b0, "g", g)) : new CalculationStep(Text("step.solve.title"), Fill("step.solve.some", "b", b0, "g", g, "x", N(r.Solutions[0]), "ax", N(Integers.Mod((long)r.A * r.Solutions[0], r.M)), "rb", N(r.RemainderB), "m", m0)),
                        new CalculationStep(Text("step.inverse.title"), inverse is int i ? Fill("step.inverse.yes", "a", P(r.A), "i", N(i), "m", m0) : Fill("step.inverse.no", "a", a0, "m", m0, "g", g)),
                    });
                }
                default:
                {
                    var phi = Integers.Totient(r.M);
                    return (r, new[]
                    {
                        Step("binary", "e", N(r.E), "list", r.E == 0 ? "0" : string.Join(" + ", r.Squares.Where(s => s.Used).Reverse().Select(s => (1 << s.Bit).ToString()))),
                        Step("square", "list", r.E == 0 ? Text("step.square.zero") : string.Join("\n", r.Squares.Select(s => P(r.A) + "^" + (1 << s.Bit) + " ≡ " + s.Square + (s.Used ? "　" + Text("word.used") : "")))),
                        Step("multiply", "list", r.E == 0 ? "1" : string.Join(" × ", r.Squares.Where(s => s.Used).Reverse().Select(s => s.Square.ToString())), "r", N(r.Power), "m", m0),
                        new CalculationStep(Text("step.euler.title"), Integers.Gcd(r.A, r.M) == 1
                            ? Fill("step.euler.yes", "a", P(r.A), "phi", phi.ToString(), "m", m0, "e", N(r.E), "small", N(r.E % phi))
                            : Fill("step.euler.no", "a", a0, "m", m0)),
                    });
                }
            }
        }

        public override string ResultText(object result)
        {
            var r = (ModularResult)result;
            switch (r.Case)
            {
                case ModularCase.Remainder:
                    return Fill("result.remainder", "a", N(r.A), "b", N(r.B), "m", N(r.M), "ra", N(r.RemainderA), "rb", N(r.RemainderB), "sign", r.Congruent ? "≡" : "≢");
                case ModularCase.Euclid: return Fill("result.euclid", "a", N(r.A), "b", N(r.B), "g", N(r.Gcd), "x", N(r.X), "y", N(r.Y));
                case ModularCase.Linear:
                    return Fill("result.linear", "a", N(r.A), "b", N(r.B), "m", N(r.M), "count", r.Solutions.Count.ToString(), "x", r.Solutions.Count == 0 ? Text("choice.none") : string.Join("、", r.Solutions));
                default: return Fill("result.power", "a", P(r.A), "e", N(r.E), "m", N(r.M), "r", N(r.Power));
            }
        }

        public override IReadOnlyList<PlotData> Plots(object result) => new PlotData[0];

        protected override IEnumerable<string> TextKeys => new[]
        {
            "problem.zero", "result.remainder:a,b,m,ra,rb,sign", "result.euclid:a,b,g,x,y", "result.linear:a,b,m,count,x", "result.power:a,e,m,r",
            "step.divide.title", "step.divide.text:a,qa,ra,b,qb,rb,m", "step.difference.title", "step.difference.text:a,b,d,m,yes", "step.sumproduct.title", "step.sumproduct.text:ra,rb,m,sum,product", "step.clang.title", "step.clang.text:a,m,c,r",
            "step.euclid.title", "step.euclid.zero", "step.gcd.title", "step.gcd.text:g", "step.extended.title", "step.extended.text:a,x,b,y,g",
            "step.lineargcd.title", "step.lineargcd.text:a,m,g", "step.solve.title", "step.solve.none:b,g", "step.solve.some:b,g,x,ax,rb,m", "step.inverse.title", "step.inverse.yes:a,i,m", "step.inverse.no:a,m,g",
            "step.binary.title", "step.binary.text:e,list", "step.square.title", "step.square.text:list", "step.square.zero", "step.multiply.title", "step.multiply.text:list,r,m", "step.euler.title", "step.euler.yes:a,phi,m,e,small", "step.euler.no:a,m",
            "word.multiple", "word.notmultiple", "word.used", "choice.same", "choice.up", "choice.down", "choice.none", "choice.one", "choice.many",
            "fact.remainder:n", "fact.gcd:n", "fact.solutions:n", "board.quotient", "board.square", "board.use", "board.table", "board.solutions",
        };

        private static ModularResult R(object r) => (ModularResult)r;
        private static readonly string[] Moves = { "up", "same", "down" }, Counts = { "none", "one", "many" };

        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                double Main(object r) => R(r).Case == ModularCase.Power ? R(r).Power : R(r).RemainderA;
                string Move(object a, object b) => Main(b) > Main(a) ? "up" : Main(b) < Main(a) ? "down" : "same";
                string Fact(string key, double x) => Fill("fact." + key, "n", ((int)x).ToString());
                bool Is(IReadOnlyDictionary<string, int> v, ModularCase c) => v["mode"] == (int)c;
                double Solutions(object r) => R(r).Solutions.Count;
                string Count(object a, object b) => Solutions(b) == 0 ? "none" : Solutions(b) == 1 ? "one" : "many";
                return new[]
                {
                    new Change("am", v => With(v, "a", v["a"] + v["m"]), Main, x => Fact("remainder", x), v => Is(v, ModularCase.Remainder), Moves, Move),
                    new Change("a1", v => With(v, "a", v["a"] + 1), Main, x => Fact("remainder", x), v => Is(v, ModularCase.Remainder), Moves, Move),
                    new Change("add", v => v["b"] == 0 ? null : With(v, "a", v["a"] + v["b"]), r => R(r).Gcd, x => Fact("gcd", x), v => Is(v, ModularCase.Euclid)),
                    new Change("double", v => With(v, "a", v["a"] * 2, "b", v["b"] * 2), r => R(r).Gcd, x => Fact("gcd", x), v => Is(v, ModularCase.Euclid)),
                    new Change("b1", v => With(v, "b", v["b"] + 1), Solutions, x => Fact("solutions", x), v => Is(v, ModularCase.Linear), Counts, Count),
                    new Change("phi", v => With(v, "e", v["e"] + Integers.Totient(v["m"])), Main, x => Fact("remainder", x), v => Is(v, ModularCase.Power) && Integers.Gcd(v["a"], v["m"]) == 1, Moves, Move),
                    new Change("em", v => With(v, "e", v["e"] + v["m"]), Main, x => Fact("remainder", x), v => Is(v, ModularCase.Power), Moves, Move),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("negative", "a,m", "sign,abs,quotient"), ("inverse", "a,m", "minus,self,next"), ("linear", "a,b,m", "one,none,gcd,all"), ("power", "a,e,m", "exponent,times,once"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            string Int(double x) => N((int)x);
            bool Three(params int[] x) => x.Distinct().Count() >= 3;
            switch (kind)
            {
                case "negative":
                {
                    var (a, m) = Draw(() => (-rng.Next(1, 61), rng.Next(3, 13)), t => t.Item1 % t.Item2 != 0 && Three(Integers.Mod(t.Item1, t.Item2), t.Item1 % t.Item2, Integers.Mod(-t.Item1, t.Item2)));
                    var v = Case(ModularCase.Remainder, a, a, m, 0);
                    int r = Integers.Mod(a, m), q = Integers.Quotient(a, m);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.negative.prompt", "a", N(a), "m", N(m)), new LabExerciseData(v, ResultOf(v)), r, Int,
                        new[] { ("sign", (double)(a % m)), ("abs", Integers.Mod(-a, m)), ("quotient", q) }, new[] { N(a) + " = " + P(q) + " × " + m + " + " + r });
                }
                case "inverse":
                {
                    var (a, m) = Draw(() => { var x = rng.Next(5, 31); return (rng.Next(2, x), x); }, t => Integers.Inverse(t.Item1, t.Item2) is int i && Three(i, t.Item2 - i, t.Item1));
                    var inv = Integers.Inverse(a, m).Value;
                    var v = Case(ModularCase.Linear, a, 1, m, 0);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.inverse.prompt", "a", N(a), "m", N(m)), new LabExerciseData(v, ResultOf(v)), inv, Int,
                        new[] { ("minus", (double)(m - inv)), ("self", a), ("next", inv + 1) }, new[] { a + " × " + inv + " = " + a * inv + " = " + a * inv / m + " × " + m + " + 1" });
                }
                case "linear":
                {
                    var g = Pick(rng, 1, 2, 3, 4, 6);
                    var (a, b, m) = Draw(() => { var x = rng.Next(4, 31); return (rng.Next(2, x), rng.Next(1, x), x); }, t => Integers.Gcd(t.Item1, t.Item3) == g);
                    var v = Case(ModularCase.Linear, a, b, m, 0);
                    var r = R(ResultOf(v));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.linear.prompt", "a", N(a), "b", N(b), "m", N(m)), new LabExerciseData(v, r), r.Solutions.Count, x => x == 0 ? Text("choice.none") : (int)x + " 個",
                        new[] { ("one", 1.0), ("none", 0.0), ("gcd", g), ("all", m) }, new[] { "gcd(" + a + ", " + m + ") = " + g, r.Solutions.Count == 0 ? Fill("step.solve.none", "b", N(b), "g", N(g)) : "x = " + string.Join("、", r.Solutions) });
                }
                default:
                {
                    var (a, e, m) = Draw(() => (rng.Next(2, 10), rng.Next(12, 61), Pick(rng, 7, 11, 13)), t =>
                        t.Item1 % t.Item3 > 1 && Three(Integers.Power(t.Item1, t.Item2, t.Item3), Integers.Power(t.Item1, t.Item2 % t.Item3, t.Item3), Integers.Mod(t.Item1 * t.Item2, t.Item3)));
                    var v = Case(ModularCase.Power, a, 0, m, e);
                    int r = Integers.Power(a, e, m), small = e % (m - 1);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.power.prompt", "a", N(a), "e", N(e), "m", N(m)), new LabExerciseData(v, ResultOf(v)), r, Int,
                        new[] { ("exponent", (double)Integers.Power(a, e % m, m)), ("times", Integers.Mod(a * e, m)), ("once", Integers.Power(a, e + 1, m)) },
                        new[] { a + "^" + (m - 1) + " ≡ 1", e + " = " + e / (m - 1) + " × " + (m - 1) + " + " + small, a + "^" + small + " ≡ " + r });
                }
            }
        }
    }

    /// <summary>「剰余算と合同式」の計算結果。</summary>
    public sealed class ModularResult
    {
        public ModularResult(IReadOnlyDictionary<string, int> v)
        {
            Case = (ModularCase)v["mode"]; A = v["a"]; B = v["b"]; M = v["m"]; E = v["e"];
            RemainderA = Integers.Mod(A, M); RemainderB = Integers.Mod(B, M);
            switch (Case)
            {
                case ModularCase.Euclid:
                    Steps = Integers.Euclid(A, B);
                    (Gcd, X, Y) = Integers.Extended(A, B);
                    break;
                case ModularCase.Linear:
                    Gcd = Integers.Gcd(A, M);
                    Solutions = Integers.SolveLinear(A, B, M);
                    break;
                case ModularCase.Power:
                    Squares = Integers.PowerSteps(A, E, M);
                    Power = Integers.Power(A, E, M);
                    break;
            }
        }

        public ModularCase Case { get; }
        public int A { get; }
        public int B { get; }
        public int M { get; }
        public int E { get; }
        public int RemainderA { get; }
        public int RemainderB { get; }
        public bool Congruent => RemainderA == RemainderB;
        public IReadOnlyList<DivisionStep> Steps { get; }
        public int Gcd { get; }
        public int X { get; }
        public int Y { get; }
        public IReadOnlyList<int> Solutions { get; }
        public IReadOnlyList<SquareStep> Squares { get; }
        public int Power { get; }
    }
}
