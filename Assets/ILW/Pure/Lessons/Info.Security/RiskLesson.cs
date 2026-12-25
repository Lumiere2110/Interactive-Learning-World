using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Info.Security;
using ILW.Plots;
using ILW.Sketches;

namespace ILW.Lessons.Info.Security
{
    /// <summary>「情報セキュリティの 3 要素とリスク管理」。架空の学校の資産で、リスクの表・対策と予算・年間の予想損失を比べる。設計：docs/S8_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class RiskLesson : SketchLesson
    {
        public const string IdText = "info.security.risk";

        public RiskLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3), Score("l1", "likelihood"), Score("l2", "likelihood"), Score("l3", "likelihood"), Score("l4", "likelihood"), Score("i1", "impact"), Score("i2", "impact"), Score("i3", "impact"), Score("i4", "impact"),
            LabField.Bits("pick", "setup", 4, 2, _ => 4, (i, on, _) => (i + 1) + "：" + Measures[i].Cost + " 万円\n" + (on ? "○" : "×")), new LabField("budget", "setup", 0, 10, x => x * 10 + " 万円"),
            new LabField("value", "before", 1, 100, x => Num.Whole(x * 10) + " 万円") { BigStep = 10 }, new LabField("ef", "before", 1, 20, x => x * 5 + "%"), new LabField("years", "before", 1, 20, x => x + " 年に 1 回"),
            new LabField("cost", "after", 0, 50, x => x + " 万円") { BigStep = 5 }, new LabField("ef2", "after", 0, 20, x => x * 5 + "%"), new LabField("years2", "after", 1, 20, x => x + " 年に 1 回"),
        }) { }

        private static LabField Score(string id, string group) => new LabField(id, group, 1, 5, x => x.ToString());

        /// <summary>4 つの対策（資産の番号、費用、下げた後の発生確率・影響度）。</summary>
        public static readonly IReadOnlyList<Countermeasure> Measures = new[] { new Countermeasure(0, 20, 1, 0), new Countermeasure(1, 15, 0, 1), new Countermeasure(2, 25, 0, 2), new Countermeasure(3, 15, 2, 0) };

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            var g = Fields.First(x => x.Id == f).Group;
            return v["mode"] == 2 ? g == "before" || g == "after" : g == "likelihood" || g == "impact" || v["mode"] == 1 && g == "setup";
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "l1", 3, "i1", 5, "l2", 4, "i2", 3, "l3", 4, "i3", 4, "l4", 5, "i4", 2, "pick", 0, "budget", 5, "value", 25, "ef", 8, "years", 2, "cost", 35, "ef2", 3, "years2", 6);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("matrix", Base), new LabPreset("calm", With(Base, "l1", 1, "i2", 1, "l3", 2, "i4", 1)), new LabPreset("sum", With(Base, "mode", 1, "pick", 11)), new LabPreset("high", With(Base, "mode", 1, "pick", 5)),
            new LabPreset("over", With(Base, "mode", 1, "pick", 15)), new LabPreset("loss", With(Base, "mode", 2)), new LabPreset("dear", With(Base, "mode", 2, "cost", 50, "ef2", 7, "years2", 2)),
        };

        private static string Yen(double man) => Num.Plain(System.Math.Round(man, 2), "#,0.##") + " 万円";

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new RiskResult(v);
            var steps = new List<CalculationStep>();
            if (r.Mode < 2)
                for (var i = 0; i < 4; i++)
                {
                    RiskScore a = r.Before[i], b = r.After[i];
                    steps.Add(new CalculationStep(Text("asset." + i), Fill("score." + b.Level, "l", b.Likelihood.ToString(), "i", b.Impact.ToString(), "r", b.Value.ToString()) + (r.Mode == 1 && a.Value != b.Value ? "\n" + Fill("score.was", "r", a.Value.ToString()) : "")));
                }
            if (r.Mode == 0) steps.Add(Step("sum", "x", string.Join(" + ", r.Before.Select(x => x.Value)) + " = " + r.Before.Sum(x => x.Value)));
            if (r.Mode == 1)
            {
                steps.Add(Step(r.Cost <= r.Budget ? "within" : "over", "c", r.Cost.ToString(), "b", r.Budget.ToString()));
                steps.Add(Step("left", "a", r.Before.Sum(x => x.Value).ToString(), "x", r.After.Sum(x => x.Value).ToString(), "h", r.After.Count(x => x.Level == 2).ToString()));
            }
            if (r.Mode == 2)
            {
                steps.Add(Step("ale1", "v", Yen(r.Loss.Value), "e", Num.Percent(r.Loss.Exposure, "0"), "s", Yen(r.Loss.Single), "y", v["years"].ToString(), "x", Yen(r.Loss.Annual)));
                steps.Add(Step("ale2", "v", Yen(r.Loss.Value), "e", Num.Percent(r.Reduced.Exposure, "0"), "s", Yen(r.Reduced.Single), "y", v["years2"].ToString(), "x", Yen(r.Reduced.Annual)));
                steps.Add(Step(r.Benefit > 0 ? "worth" : "notworth", "d", Yen(r.Loss.Annual - r.Reduced.Annual), "c", Yen(r.Yearly), "x", Yen(r.Benefit)));
            }
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (RiskResult)result;
            if (r.Mode == 0) return Fill("result.matrix", "x", r.Before.Sum(x => x.Value).ToString(), "h", r.Before.Count(x => x.Level == 2).ToString());
            if (r.Mode == 1) return Fill(r.Cost <= r.Budget ? "result.pick" : "result.over", "c", r.Cost.ToString(), "x", r.After.Sum(x => x.Value).ToString(), "h", r.After.Count(x => x.Level == 2).ToString());
            return Fill("result.loss", "a", Yen(r.Loss.Annual), "b", Yen(r.Reduced.Annual), "x", Yen(r.Benefit));
        }

        public override IReadOnlyList<PlotData> Plots(object result) => new PlotData[0];

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (RiskResult)result;
            if (r.Mode == 2) { Loss(s, r, answers); return; }
            const double w = 0.5, x0 = -2.0, y0 = -1.25;
            for (var l = 1; l <= 5; l++)
            {
                s.Text(l.ToString(), x0 - 0.38, y0 + w * (l - 1), 0.16, Tone.Faint); s.Text(l.ToString(), x0 + w * (l - 1), y0 - 0.38, 0.16, Tone.Faint);
                for (var i = 1; i <= 5; i++)
                {
                    var level = new RiskScore(l, i).Level;
                    // 色だけに頼らず、マスに積の数も書く
                    s.Cell((l * i).ToString(), x0 + w * (i - 1), y0 + w * (l - 1), w, w, Tone.Cell, 0.13, level == 2 ? Tone.Red : level == 1 ? Tone.Mark : Tone.Green);
                }
            }
            s.Text(Text("board.likelihood"), x0 - 0.55, y0 + 5 * w - 0.05, 0.15, Tone.Faint, -1, 2); s.Text(Text("board.impact"), x0 + 2 * w, y0 - 0.65, 0.15, Tone.Faint, 0, 2.4);
            var now = r.Mode == 1 && answers ? r.After : r.Before;
            var tones = new[] { Tone.Sky, Tone.Orange, Tone.Green, Tone.Mark };
            for (var k = 0; k < 4; k++)
            {
                var same = Enumerable.Range(0, k).Count(j => now[j].Likelihood == now[k].Likelihood && now[j].Impact == now[k].Impact);
                double x = x0 + w * (now[k].Impact - 1) - 0.13 + 0.26 * (same % 2), y = y0 + w * (now[k].Likelihood - 1) + 0.13 - 0.26 * (same / 2);
                s.Disc(x, y, 0.11, tones[k], "Asset" + k); s.Text((k + 1).ToString(), x, y, 0.15, Tone.Cell);
                var line = 1.35 - 0.62 * k;
                s.Disc(0.85, line, 0.11, tones[k]); s.Text((k + 1).ToString(), 0.85, line, 0.15, Tone.Cell);
                s.Text(Text("asset." + k), 1.05, line + 0.1, 0.17, Tone.Ink, -1, 1.65);
                var sum = answers ? now[k].Value.ToString() : "?";
                s.Text(r.Mode == 0 ? "= " + sum : r.Before[k].Value + " → " + sum, 1.05, line - 0.15, 0.17, answers && now[k].Level == 2 ? Tone.Red : Tone.Faint, -1, 1.6);
            }
            if (r.Mode == 1) s.Text(r.Cost + " / " + r.Budget + " 万円", 1.55, -1.25, 0.2, r.Cost > r.Budget ? Tone.Red : Tone.Green, 0, 2.2, "Cost");
            s.Text(Text("board.total") + " " + (answers ? now.Sum(x => x.Value).ToString() : "?"), 1.55, -1.65, 0.22, Tone.Ink, 0, 2.2, "Total");
        }

        private void Loss(Sketch s, RiskResult r, bool answers)
        {
            double top = System.Math.Max(r.Loss.Annual, r.Reduced.Annual + r.Yearly), h = 2.3 / System.Math.Max(top, 1e-9);
            const double floor = -1.2, a = -1.3, b = 0.9;
            s.Line(-2.4, floor, 2.4, floor, Tone.Faint);
            s.Text(Text("board.before"), a, floor - 0.2, 0.17, Tone.Ink, 0, 2); s.Text(Text("board.after"), b, floor - 0.2, 0.17, Tone.Ink, 0, 2);
            if (!answers) { s.Text("?", a, 0, 0.4, Tone.Red); s.Text("?", b, 0, 0.4, Tone.Red); }
            else
            {
                double x = r.Loss.Annual * h, y = r.Reduced.Annual * h, c = r.Yearly * h;
                s.Box(a, floor + x / 2, 0.8, x, Tone.Red, "Before"); s.Text(Yen(r.Loss.Annual), a, floor + x + 0.14, 0.18, Tone.Red, 0, 2.2);
                s.Box(b, floor + y / 2, 0.8, y, Tone.Red, "After"); s.Box(b, floor + y + c / 2, 0.8, c, Tone.Orange, "Yearly");
                s.Text(Yen(r.Reduced.Annual) + " + " + Yen(r.Yearly), b, floor + y + c + 0.14, 0.18, Tone.Ink, 0, 2.9);
            }
            s.Text(Text("board.lossnote"), 0, 1.65, 0.16, Tone.Faint, 0, 5);
            s.Text(Text("board.benefit") + " " + (answers ? Yen(r.Benefit) : "?"), 0, -1.75, 0.22, answers && r.Benefit <= 0 ? Tone.Red : Tone.Green, 0, 5);
        }

        protected override string Keys => @"asset.0 asset.1 asset.2 asset.3 score.0:l,i,r score.1:l,i,r score.2:l,i,r score.was:r step.sum:x step.within:c,b step.over:c,b step.left:a,x,h step.ale1:v,e,s,y,x step.ale2:v,e,s,y,x step.worth:d,c,x step.notworth:d,c,x
            result.matrix:x,h result.pick:c,x,h result.over:c,x,h result.loss:a,b,x board.likelihood board.impact board.total board.before board.after board.lossnote board.benefit change.pick:n,a,b
            choice.up choice.same choice.down choice.confidentiality choice.integrity choice.availability choice.asset choice.threat choice.vulnerability choice.reduce choice.avoid choice.transfer choice.accept "
            + string.Join(" ", Enumerable.Range(0, 9).SelectMany(i => new[] { "case.cia." + i, "case.role." + i })) + " " + string.Join(" ", Enumerable.Range(0, 8).Select(i => "case.response." + i));

        protected override string ChangeText(string f, IReadOnlyDictionary<string, int> before, IReadOnlyDictionary<string, int> after)
        {
            if (f != "pick") return base.ChangeText(f, before, after);
            var i = Enumerable.Range(0, 4).First(k => (before[f] >> k & 1) != (after[f] >> k & 1));
            return Fill("change.pick", "n", (i + 1).ToString(), "a", (before[f] >> i & 1) == 1 ? "○" : "×", "b", (after[f] >> i & 1) == 1 ? "○" : "×");
        }

        private static RiskResult R(object r) => (RiskResult)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                double Sum(object r) => R(r).After.Sum(x => x.Value);
                string Total(double x) => Text("board.total") + " " + Num.Plain(x);
                string Man(double x) => Yen(x);
                return new[]
                {
                    new Change("likelihood", v => With(v, "l3", System.Math.Max(1, v["l3"] / 2)), r => R(r).Before[2].Value, x => Num.Plain(x), v => v["mode"] == 0 && v["l3"] > 1, Moves, (a, b) => Move(R(a).Before[2].Value, R(b).Before[2].Value)),
                    new Change("impact", v => With(v, "i1", v["i1"] == 5 ? 4 : 5), r => Sum(r), Total, Mode(0), Moves, (a, b) => Move(Sum(a), Sum(b))),
                    new Change("measure", v => With(v, "pick", v["pick"] ^ 2), r => Sum(r), Total, Mode(1), Moves, (a, b) => Move(Sum(a), Sum(b))),
                    new Change("half", v => With(v, "years", v["years"] * 2), r => R(r).Loss.Annual, Man, v => v["mode"] == 2 && v["years"] <= 10, Moves, (a, b) => Move(R(a).Loss.Annual, R(b).Loss.Annual)),
                    new Change("twice", "value", 2, r => R(r).Loss.Annual, Man, Mode(2)),
                    new Change("cost", v => With(v, "cost", v["cost"] >= 40 ? 10 : v["cost"] + 10), r => R(r).Benefit, Man, Mode(2), Moves, (a, b) => Move(R(a).Benefit, R(b).Benefit)),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("cia", "case", "wrong"), ("role", "case", "wrong"), ("ale", "v,e,y", "invert,single,whole"), ("benefit", "a,b,c", "nocost,left,plus"), ("response", "case", "wrong"),
        };

        private static readonly string[] Cia = { "confidentiality", "integrity", "availability" }, Roles = { "asset", "threat", "vulnerability" }, Responses = { "reduce", "avoid", "transfer", "accept" };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            IExercise Case(string[] ids, int count)
            {
                var k = rng.Next(0, count);
                // 例文は、選択肢の順に同じ数ずつ並べてある
                var correct = ids[k * ids.Length / count];
                return ChoiceQuestion(kind, seed, Fill("exercise." + kind + ".prompt", "case", Text("case." + kind + "." + k)), null, ids, correct, new[] { Text("exercise." + kind + ".hint3") }, ids.Where(x => x != correct).ToDictionary(x => x, x => "wrong"));
            }
            switch (kind)
            {
                case "cia": return Case(Cia, 9);
                case "role": return Case(Roles, 9);
                case "response": return Case(Responses, 8);
                case "ale":
                {
                    int v = rng.Next(1, 21) * 100, e = rng.Next(1, 10) * 10, y = Pick(rng, 2, 4, 5, 10);
                    var single = v * e / 100.0;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.ale.prompt", "v", Yen(v), "e", e + "%", "y", y.ToString()), null, single / y, Yen, new[] { ("invert", single * y), ("single", single), ("whole", v / (double)y) }, new[] { Yen(v) + " × " + e + "% = " + Yen(single), Yen(single) + " ÷ " + y + " = " + Yen(single / y) });
                }
                default:
                {
                    int b = rng.Next(1, 20) * 5, a = b + rng.Next(2, 30) * 5, c = rng.Next(1, 30) * 2;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.benefit.prompt", "a", Yen(a), "b", Yen(b), "c", Yen(c)), null, a - b - c, Yen, new[] { ("nocost", (double)a - b), ("left", (double)a - c), ("plus", (double)a - b + c) }, new[] { a + " − " + b + " − " + c + " = " + Yen(a - b - c) });
                }
            }
        }
    }

    /// <summary>「情報セキュリティの 3 要素とリスク管理」の計算結果。</summary>
    public sealed class RiskResult
    {
        public RiskResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"];
            Before = Enumerable.Range(1, 4).Select(i => new RiskScore(v["l" + i], v["i" + i])).ToArray();
            var pick = Mode == 1 ? v["pick"] : 0;
            After = Countermeasure.After(Before, RiskLesson.Measures, pick); Cost = Countermeasure.CostOf(RiskLesson.Measures, pick); Budget = v["budget"] * 10;
            Loss = new ExpectedLoss(v["value"] * 10, v["ef"] * 0.05, 1.0 / v["years"]); Reduced = new ExpectedLoss(v["value"] * 10, v["ef2"] * 0.05, 1.0 / v["years2"]); Yearly = v["cost"];
        }

        public int Mode { get; }
        public IReadOnlyList<RiskScore> Before { get; }
        public IReadOnlyList<RiskScore> After { get; }
        public int Cost { get; }
        public int Budget { get; }
        /// <summary>対策の前と後の損失（万円）、対策の年間の費用。</summary>
        public ExpectedLoss Loss { get; }
        public ExpectedLoss Reduced { get; }
        public double Yearly { get; }
        public double Benefit => Loss.Annual - Reduced.Annual - Yearly;
    }
}
