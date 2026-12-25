using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Math.Counting;
using ILW.Models.Math.Numbers;
using ILW.Models.Math.Probability;
using ILW.Plots;

namespace ILW.Lessons.Math.Discrete
{
    public enum ProbabilityCase { Test, Events, Binomial }

    /// <summary>「離散確率とベイズの定理」。検査の結果の読み方・2 つの事象の独立・二項分布を、分数のまま計算する。設計：docs/S6_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class ProbabilityLesson : LabLesson
    {
        public const string IdText = "math.probability.bayes";
        /// <summary>人数で見せるときの全体（事前確率 0.1% × 感度 1% でも整数になる）。</summary>
        public const int People = 100000;

        public ProbabilityLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3),
            new LabField("prior", "setup", 0, 1000, v => v / 10 + "." + v % 10 + "%") { BigStep = 10 }, new LabField("sens", "setup", 0, 100, Percent), new LabField("spec", "setup", 0, 100, Percent),
            new LabField("times", "setup", 1, 5, v => v + " 回"),
            new LabField("both", "setup", 0, 20, Count), new LabField("onlya", "setup", 0, 20, Count), new LabField("onlyb", "setup", 0, 20, Count), new LabField("neither", "setup", 0, 20, Count),
            new LabField("n", "setup", 1, 20, v => v + " 回"), new LabField("p", "setup", 0, 100, Percent), new LabField("k", "setup", 0, 20, v => v + " 回"),
        }) { }

        private static string Percent(int v) => v + "%";
        private static string Count(int v) => v + " 個";

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "prior", 10, "sens", 99, "spec", 95, "times", 1, "both", 4, "onlya", 2, "onlyb", 8, "neither", 6, "n", 4, "p", 50, "k", 2);
        /// <summary>検査。prior は 0.1% 単位、ほかは %。</summary>
        public static IReadOnlyDictionary<string, int> Test(int prior, int sens, int spec, int times = 1) => With(Base, "prior", prior, "sens", sens, "spec", spec, "times", times);
        public static IReadOnlyDictionary<string, int> Events(int both, int onlyA, int onlyB, int neither) => With(Base, "mode", 1, "both", both, "onlya", onlyA, "onlyb", onlyB, "neither", neither);
        public static IReadOnlyDictionary<string, int> Binomial(int n, int p, int k) => With(Base, "mode", 2, "n", n, "p", p, "k", k);

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("rare", Test(10, 99, 95)), new LabPreset("common", Test(300, 99, 95)), new LabPreset("repeat", Test(10, 99, 95, 2)),
            new LabPreset("dependent", Events(6, 2, 3, 9)), new LabPreset("independent", Events(2, 4, 4, 8)), new LabPreset("binomial", Binomial(5, 30, 2)),
        };

        public override bool Uses(string id, IReadOnlyDictionary<string, int> v)
        {
            switch (id)
            {
                case "mode": return true;
                case "prior": case "sens": case "spec": case "times": return v["mode"] == 0;
                case "n": case "p": case "k": return v["mode"] == 2;
                default: return v["mode"] == 1;
            }
        }

        protected override string CombinationProblem(IReadOnlyDictionary<string, int> v)
        {
            if (v["mode"] == 1 && v["both"] + v["onlya"] + v["onlyb"] + v["neither"] == 0) return Text("problem.empty");
            return v["mode"] == 2 && v["k"] > v["n"] ? Text("problem.k") : null;
        }

        // ---- 数の書き方 ----

        /// <summary>百分率（小数第 2 位まで）。割り切れないときは「約」を付け、0 でないのに 0.00% になる値は「0.01% 未満」と書く。</summary>
        public static string Pct(Ratio r)
        {
            var x = r * 100;
            if (!x.IsZero && x < new Ratio(1, 100)) return "0.01% 未満";
            if (r != Ratio.One && Ratio.One - r < new Ratio(1, 10000)) return "99.99% より大";
            var text = Trim(x.ToFixed(2));
            return (x * 100).Denominator.IsOne ? text + "%" : "約 " + text + "%";
        }

        private static string Trim(string s) => s.Contains(".") ? s.TrimEnd('0').TrimEnd('.') : s;

        /// <summary>分数と百分率。分母が大きい分数は書かない。</summary>
        public static string Both(Ratio r) => r.Denominator.IsOne || r.Denominator > 9999 ? Pct(r) : r + "（" + Pct(r) + "）";
        private string Maybe(Ratio? r) => r == null ? Text("word.undefined") : Both(r.Value);
        /// <summary>小数（割り切れなければ「約」）。</summary>
        public static string Decimal(Ratio r, int digits = 2)
        {
            var text = Trim(r.ToFixed(digits));
            return (r * new Ratio(10, 1).Pow(digits)).Denominator.IsOne ? text : "約 " + text;
        }

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new ProbabilityResult(v);
            CalculationStep Step(string key, params string[] a) => new CalculationStep(Text("step." + key + ".title"), Fill("step." + key + ".text", a));
            var steps = new List<CalculationStep>();
            if (r.Case == ProbabilityCase.Test)
            {
                int sick = People / 1000 * v["prior"], well = People - sick;
                int hit = sick / 100 * v["sens"], alarm = well / 100 * (100 - v["spec"]);
                steps.Add(Step("split", "people", N(People), "sick", N(sick), "well", N(well)));
                steps.Add(Step("positive", "hit", N(hit), "alarm", N(alarm), "miss", N(sick - hit), "all", N(hit + alarm)));
                steps.Add(new CalculationStep(Text("step.after.title"), hit + alarm == 0 ? Text("step.after.none") : Fill("step.after.text", "hit", N(hit), "all", N(hit + alarm), "p", Both(r.Test.AfterPositive.Value))));
                if (r.Chain.Count > 2) steps.Add(new CalculationStep(Text("step.chain.title"), string.Join("\n", r.Chain.Select((x, i) => Fill("step.chain.row", "n", i.ToString(), "p", Pct(x))))));
                return (r, steps);
            }
            if (r.Case == ProbabilityCase.Events)
            {
                var t = r.Table;
                steps.Add(Step("margin", "a", Both(t.A), "b", Both(t.B), "ab", Both(t.Both)));
                steps.Add(Step("conditional", "ab", Maybe(t.AGivenB), "ba", Maybe(t.BGivenA)));
                steps.Add(new CalculationStep(Text("step.product.title"), Fill(t.Independent ? "step.product.same" : "step.product.differ", "product", Both(t.A * t.B), "ab", Both(t.Both))));
                steps.Add(new CalculationStep(Text("step.exclusive.title"), Text(t.Exclusive ? "step.exclusive.yes" : "step.exclusive.no")));
                return (r, steps);
            }
            var c = Combinatorics.Combinations(r.N, r.K);
            steps.Add(Step("ways", "n", r.N.ToString(), "k", r.K.ToString(), "ways", c.ToString()));
            steps.Add(Step("each", "p", v["p"] + "%", "q", 100 - v["p"] + "%", "k", r.K.ToString(), "rest", (r.N - r.K).ToString(), "ways", c.ToString(), "x", Pct(r.Counts.Of(r.K))));
            steps.Add(Step("least", "k", r.K.ToString(), "x", Pct(r.Counts.Between(r.K, r.N))));
            steps.Add(Step("mean", "n", r.N.ToString(), "p", v["p"] + "%", "q", 100 - v["p"] + "%", "mean", Decimal(r.Counts.Mean), "var", Decimal(r.Counts.Variance, 4), "sd", r.Deviation.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)));
            return (r, steps);
        }

        private static string N(int x) => x.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);

        public override string ResultText(object result)
        {
            var r = (ProbabilityResult)result;
            if (r.Case == ProbabilityCase.Test) return Fill("result.test", "n", (r.Chain.Count - 1).ToString(), "prior", Pct(r.Test.Prior), "after", r.After == null ? Text("word.undefined") : Both(r.After.Value), "negative", Maybe(r.Test.AfterNegative));
            if (r.Case == ProbabilityCase.Events) return Fill("result.events", "a", Both(r.Table.A), "ab", Maybe(r.Table.AGivenB), "kind", Text(r.Table.Independent ? "choice.indep" : "choice.dep"));
            return Fill("result.binomial", "k", r.K.ToString(), "x", Pct(r.Counts.Of(r.K)), "mean", Decimal(r.Counts.Mean), "sd", r.Deviation.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (ProbabilityResult)result;
            if (r.Case != ProbabilityCase.Test || r.Test.Table.B.IsZero || r.Test.AfterPositive == null) return new PlotData[0];
            double s = r.Test.Sensitivity.ToDouble(), f = 1 - r.Test.Specificity.ToDouble();
            double After(double percent) { double a = percent / 100, b = a * s + (1 - a) * f; return b <= 0 ? double.NaN : 100 * a * s / b; }
            return new[]
            {
                new PlotData(Text("plot.title"), new PlotAxis(Text("plot.x"), 0, 100), new PlotAxis(Text("plot.y"), 0, 100),
                    new[] { PlotSeries.Of(Text("plot.after"), After, 0, 100), PlotSeries.Of(Text("plot.same"), x => x, 0, 100, dashed: true) },
                    new[] { new PlotMarker(r.Test.Prior.ToDouble() * 100, r.Test.AfterPositive.Value.ToDouble() * 100, Text("plot.now")) }),
            };
        }

        protected override IEnumerable<string> TextKeys => new[]
        {
            "problem.empty", "problem.k", "word.undefined", "word.mean", "word.variance", "result.test:n,prior,after,negative", "result.events:a,ab,kind", "result.binomial:k,x,mean,sd",
            "step.split.title", "step.split.text:people,sick,well", "step.positive.title", "step.positive.text:hit,alarm,miss,all", "step.after.title", "step.after.text:hit,all,p", "step.after.none", "step.chain.title", "step.chain.row:n,p",
            "step.margin.title", "step.margin.text:a,b,ab", "step.conditional.title", "step.conditional.text:ab,ba", "step.product.title", "step.product.same:product,ab", "step.product.differ:product,ab", "step.exclusive.title", "step.exclusive.yes", "step.exclusive.no",
            "step.ways.title", "step.ways.text:n,k,ways", "step.each.title", "step.each.text:p,q,k,rest,ways,x", "step.least.title", "step.least.text:k,x", "step.mean.title", "step.mean.text:n,p,q,mean,var,sd",
            "plot.title", "plot.x", "plot.y", "plot.after", "plot.same", "plot.now",
            "choice.low", "choice.mid", "choice.high", "choice.top", "choice.up", "choice.same", "choice.down", "choice.indep", "choice.dep", "choice.excl", "choice.neither",
            "fact.after:p", "fact.given:p", "fact.kind.0", "fact.kind.1", "fact.variance:x", "fact.chance:p",
            "board.sick", "board.well", "board.positive", "board.negative", "board.inside", "board.people:n", "board.nth:n", "board.mean:x", "board.a", "board.nota", "board.b", "board.notb", "board.width:p",
        };

        private static ProbabilityResult R(object r) => (ProbabilityResult)r;
        private static readonly string[] Bands = { "low", "mid", "high", "top" }, Moves = { "up", "same", "down" }, Whether = { "indep", "dep" };
        private static string Band(double p) => p < 0.1 ? "low" : p < 0.5 ? "mid" : p < 0.9 ? "high" : "top";

        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string Move(double a, double b) => System.Math.Abs(a - b) < 1e-12 ? "same" : b > a ? "up" : "down";
                double After(object r) => R(r).After?.ToDouble() ?? double.NaN;
                double Given(object r) => R(r).Table?.AGivenB?.ToDouble() ?? double.NaN;
                string AsPercent(string key, double x) => Fill("fact." + key, "p", double.IsNaN(x) ? Text("word.undefined") : (x * 100).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "%");
                Change Test(string key, System.Func<IReadOnlyDictionary<string, int>, IReadOnlyDictionary<string, int>> apply) =>
                    new Change(key, apply, After, x => AsPercent("after", x), v => v["mode"] == 0, Bands, (a, b) => double.IsNaN(After(b)) ? null : Band(After(b)));
                Change Event(string key, System.Func<IReadOnlyDictionary<string, int>, IReadOnlyDictionary<string, int>> apply) =>
                    new Change(key, apply, Given, x => AsPercent("given", x), v => v["mode"] == 1 && v["both"] + v["onlyb"] > 0, Moves, (a, b) => Move(Given(a), Given(b)));
                IReadOnlyDictionary<string, int> Balance(IReadOnlyDictionary<string, int> v)
                {
                    int want = v["neither"] == 0 ? -1 : v["onlya"] * v["onlyb"] % v["neither"] == 0 ? v["onlya"] * v["onlyb"] / v["neither"] : -1;
                    return want < 0 || want == v["both"] ? With(v, "both", v["both"] + 1) : With(v, "both", want);
                }
                return new[]
                {
                    Test("prior", v => v["prior"] == 300 ? null : With(v, "prior", 300)), Test("rarer", v => v["prior"] <= 1 ? null : With(v, "prior", 1)),
                    Test("spec", v => v["spec"] == 99 ? null : With(v, "spec", 99)), Test("again", v => With(v, "times", v["times"] + 1)),
                    Event("onlyb", v => With(v, "onlyb", v["onlyb"] + 5)), Event("neither", v => With(v, "neither", v["neither"] + 5)),
                    new Change("balance", Balance, r => R(r).Table?.Independent == true ? 1 : 0, x => Text("fact.kind." + (int)x), v => v["mode"] == 1, Whether, (a, b) => R(b).Table.Independent ? "indep" : "dep"),
                    new Change("trials", "n", 2, r => R(r).Counts?.Variance.ToDouble() ?? 0, x => Fill("fact.variance", "x", x.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)), v => v["mode"] == 2),
                    new Change("flip", v => v["p"] == 50 ? null : With(v, "p", 100 - v["p"]), r => R(r).Counts?.Variance.ToDouble() ?? 0, x => Fill("fact.variance", "x", x.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)), v => v["mode"] == 2, Moves,
                        (a, b) => Move(R(a).Counts.Variance.ToDouble(), R(b).Counts.Variance.ToDouble())),
                    new Change("all", v => v["k"] == v["n"] ? null : With(v, "k", v["n"]), r => R(r).Counts?.Of(R(r).K).ToDouble() ?? 0, x => Fill("fact.chance", "p", x == 0 || x >= 0.0001 ? (x * 100).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "%" : "0.01% 未満"),
                        v => v["mode"] == 2, Moves, (a, b) => Move(R(a).Counts.Of(R(a).K).ToDouble(), R(b).Counts.Of(R(b).K).ToDouble())),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("bayes", "prior,sens,spec", "reverse,prior,joint,spec"), ("conditional", "both,onlya,onlyb,neither", "reverse,joint,margin"), ("independent", "a,b,ab", "indep,excl,neither"),
            ("binomial", "n,k,p", "order,least,partial"), ("spread", "table,ask", "plain,square,mean,variance"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "bayes":
                {
                    var v = Draw(() => Test(Pick(rng, 10, 20, 50, 100, 200), Pick(rng, 80, 90, 95, 99), Pick(rng, 80, 90, 95, 99)), x =>
                    {
                        var t = new ProbabilityResult(x).Test;
                        return new[] { t.AfterPositive.Value, t.Sensitivity, t.Prior, t.Table.Both, t.Specificity }.Select(y => y.ToDouble()).OrderBy(y => y).Aggregate((ok: true, last: -1.0), (a, y) => (a.ok && y - a.last > 0.002, y)).ok || x["sens"] == x["spec"];
                    });
                    var r = new ProbabilityResult(v);
                    var b = r.Test;
                    int sick = v["prior"], hit = sick * v["sens"], alarm = (1000 - sick) * (100 - v["spec"]);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.bayes.prompt", "prior", v["prior"] / 10 + "%", "sens", v["sens"] + "%", "spec", v["spec"] + "%"), null, b.AfterPositive.Value.ToDouble() * 100, x => "約 " + x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%",
                        new[] { ("reverse", (double)v["sens"]), ("prior", v["prior"] / 10.0), ("joint", b.Table.Both.ToDouble() * 100), ("spec", v["spec"]) },
                        new[] { Fill("step.positive.text", "hit", N(hit), "alarm", N(alarm), "miss", N(sick * 100 - hit), "all", N(hit + alarm)), N(hit) + " ÷ " + N(hit + alarm) + " = " + b.AfterPositive.Value.ToFixed(4) });
                }
                case "conditional":
                {
                    var v = Draw(() => Events(rng.Next(1, 10), rng.Next(1, 10), rng.Next(1, 10), rng.Next(1, 10)), x =>
                    {
                        var t = new ProbabilityResult(x).Table;
                        return new[] { t.AGivenB.Value, t.BGivenA.Value, t.Both, t.A }.Distinct().Count() == 4;
                    });
                    var r = new ProbabilityResult(v);
                    var c = r.Table;
                    return TextQuestion(kind, seed, rng, Fill("exercise.conditional.prompt", "both", v["both"].ToString(), "onlya", v["onlya"].ToString(), "onlyb", v["onlyb"].ToString(), "neither", v["neither"].ToString()), null,
                        c.AGivenB.ToString(), new[] { ("reverse", c.BGivenA.ToString()), ("joint", c.Both.ToString()), ("margin", c.A.ToString()) },
                        new[] { v["both"] + " ÷ (" + v["both"] + " + " + v["onlyb"] + ") = " + c.AGivenB });
                }
                case "independent":
                {
                    var want = rng.Next(0, 3); // 独立・排反・どちらでもない
                    var (a, b, ab) = Draw(() => (rng.Next(1, 9) * 10, rng.Next(1, 9) * 10, rng.Next(0, 81)), t =>
                    {
                        var (x, y, z) = t;
                        if (z > System.Math.Min(x, y) || x + y - z > 100) return false;
                        var independent = z * 100 == x * y;
                        return want == 0 ? independent : want == 1 ? z == 0 : z > 0 && !independent && z % 5 == 0;
                    });
                    var ids = new[] { "indep", "excl", "neither" };
                    string Of(int x) => new Ratio(x, 100).ToFixed(2);
                    return ChoiceQuestion(kind, seed, Fill("exercise.independent.prompt", "a", Of(a), "b", Of(b), "ab", Of(ab)), null, ids, ids[want],
                        new[] { "P(A) × P(B) = " + new Ratio(a * b, 10000).ToFixed(4) + "、P(A ∩ B) = " + Of(ab) }, ids.Where(x => x != ids[want]).ToDictionary(x => x, x => ids[want]));
                }
                case "binomial":
                {
                    var (n, k, top, bottom) = Draw(() => (rng.Next(3, 6), rng.Next(1, 5), rng.Next(1, 3), rng.Next(2, 4)), t => t.Item2 < t.Item1 && t.Item3 < t.Item4);
                    var p = new Ratio(top, bottom);
                    var d = Distribution.Binomial(n, p);
                    var ways = Combinatorics.Combinations(n, k);
                    return TextQuestion(kind, seed, rng, Fill("exercise.binomial.prompt", "n", n.ToString(), "k", k.ToString(), "p", p.ToString()), null, d.Of(k).ToString(),
                        new[] { ("order", (d.Of(k) / new Ratio(ways, 1)).ToString()), ("least", d.Between(k, n).ToString()) }.Concat(!(new Ratio(ways, 1) * p.Pow(k) > Ratio.One) ? new[] { ("partial", (new Ratio(ways, 1) * p.Pow(k)).ToString()) } : new (string, string)[0]),
                        new[] { "C(" + n + ", " + k + ") × (" + p + ")^" + k + " × (" + (Ratio.One - p) + ")^" + (n - k) + " = " + d.Of(k) });
                }
                default:
                {
                    var askMean = rng.Next(0, 2) == 0;
                    var (values, weights) = Draw(() => (new[] { rng.Next(0, 4), rng.Next(4, 8), rng.Next(8, 13) }, new[] { rng.Next(1, 8), rng.Next(1, 8), rng.Next(1, 8) }), t =>
                    {
                        if (t.Item2.Sum() != 10) return false;
                        var x = Table(t.Item1, t.Item2);
                        var plain = new Ratio(t.Item1.Sum(), 3);
                        return x.Mean.Denominator.IsOne && x.Variance.Denominator <= 10 && plain != x.Mean && x.Variance != x.Mean;
                    });
                    var d = Table(values, weights);
                    var square = d.Variance + d.Mean * d.Mean;
                    var plainMean = new Ratio(values.Sum(), 3);
                    var plainVariance = values.Aggregate(Ratio.Zero, (a, x) => a + (new Ratio(x, 1) - d.Mean).Pow(2)) / 3;
                    var table = string.Join("、", values.Select((x, i) => x + " 点が確率 " + new Ratio(weights[i], 10).ToFixed(1)));
                    var wrong = askMean ? new[] { ("plain", plainMean), ("variance", d.Variance), ("square", square) } : new[] { ("square", square), ("mean", d.Mean), ("plain", plainVariance) };
                    return TextQuestion(kind, seed, rng, Fill("exercise.spread.prompt", "table", table, "ask", Text(askMean ? "word.mean" : "word.variance")), null, Decimal(askMean ? d.Mean : d.Variance), wrong.Select(w => (w.Item1, Decimal(w.Item2))),
                        new[]
                        {
                            "E = " + string.Join(" + ", values.Select((x, i) => x + " × " + new Ratio(weights[i], 10).ToFixed(1))) + " = " + d.Mean,
                            "V = " + string.Join(" + ", values.Select((x, i) => "(" + x + " − " + d.Mean + ")^2 × " + new Ratio(weights[i], 10).ToFixed(1))) + " = " + Decimal(d.Variance),
                        }.Take(askMean ? 1 : 2));
                }
            }
        }

        private static Distribution Table(int[] values, int[] weights) => new Distribution(values.Select((x, i) => new KeyValuePair<int, Ratio>(x, new Ratio(weights[i], 10))));
    }

    /// <summary>「離散確率とベイズの定理」の計算結果。</summary>
    public sealed class ProbabilityResult
    {
        public ProbabilityResult(IReadOnlyDictionary<string, int> v)
        {
            Case = (ProbabilityCase)v["mode"];
            if (Case == ProbabilityCase.Test)
            {
                Test = new BayesTest(new Ratio(v["prior"], 1000), Ratio.Percent(v["sens"]), Ratio.Percent(v["spec"]));
                Table = Test.Table;
                Chain = Test.Update(Enumerable.Repeat(true, v["times"]));
                if (Chain.Count > v["times"]) After = Chain[Chain.Count - 1];
            }
            else if (Case == ProbabilityCase.Events) Table = JointTable.OfCounts(v["both"], v["onlya"], v["onlyb"], v["neither"]);
            else
            {
                N = v["n"]; K = v["k"];
                Counts = Distribution.Binomial(N, Ratio.Percent(v["p"]));
                Deviation = System.Math.Sqrt(Counts.Variance.ToDouble());
            }
        }

        public ProbabilityCase Case { get; }
        public BayesTest Test { get; }
        /// <summary>面積図の 4 区画（検査では A＝当てはまる、B＝陽性）。</summary>
        public JointTable Table { get; }
        /// <summary>陽性が続いたときの確率（先頭は事前確率）。</summary>
        public IReadOnlyList<Ratio> Chain { get; }
        /// <summary>決めた回数だけ陽性が続いたあとの確率（陽性が起きない設定なら null）。</summary>
        public Ratio? After { get; }
        public int N { get; }
        public int K { get; }
        /// <summary>成功の回数の分布。</summary>
        public Distribution Counts { get; }
        /// <summary>標準偏差。</summary>
        public double Deviation { get; }
    }
}
