using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Eng.Signals;
using ILW.Plots;

namespace ILW.Lessons.Eng.Electric
{
    /// <summary>「周波数応答とフィルタ」。1 次の RC ローパス・ハイパスのゲイン・位相・ボード線図。設計：docs/S7_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class ResponseLesson : LabLesson
    {
        public const string IdText = "eng.ac.response";
        /// <summary>周波数の段：1 桁を 20 等分（10^(段/20) Hz）。</summary>
        public const int PerDecade = 20, MaxStep = 6 * PerDecade;

        public ResponseLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 2), new LabField("r", "setup", 1, 1000, v => v / 10 + "." + v % 10 + " kΩ") { BigStep = 10 }, new LabField("c", "setup", 1, 1000, v => v + " nF") { BigStep = 10 },
            new LabField("f", "setup", 0, MaxStep, v => Hz(Frequency(v))) { BigStep = PerDecade },
        }) { }

        public static double Frequency(int step) => System.Math.Pow(10, step / (double)PerDecade);
        private static string Hz(double x) => Quantity.Si(x, "Hz");
        private static string Db(double x) => Quantity.Plain(System.Math.Abs(x) < 0.005 ? 0 : x, "0.00") + " dB";

        /// <param name="tenths">抵抗（0.1 kΩ 単位）。</param>
        public static IReadOnlyDictionary<string, int> Filter(bool high, int tenths, int nanoFarad, int step) => Set("mode", high ? 1 : 0, "r", tenths, "c", nanoFarad, "f", step);

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("pass", Filter(false, 16, 100, 40)), new LabPreset("cutoff", Filter(false, 16, 100, 60)), new LabPreset("stop", Filter(false, 16, 100, 80)),
            new LabPreset("highstop", Filter(true, 16, 100, 40)), new LabPreset("highcutoff", Filter(true, 16, 100, 60)), new LabPreset("highpass", Filter(true, 16, 100, 80)),
        };

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new ResponseResult(v);
            var m = r.Model;
            CalculationStep Step(string key, params string[] a) => new CalculationStep(Text("step." + key + ".title"), Fill("step." + key + ".text", a));
            var steps = new List<CalculationStep>
            {
                Step("cutoff", "r", Fields[1].Format(v["r"]), "c", v["c"] + " nF", "fc", Hz(m.Cutoff)),
                Step(m.HighPass ? "gainhigh" : "gainlow", "f", Hz(r.Hertz), "x", Ratio(r.Hertz / m.Cutoff), "g", Ratio(m.Gain(r.Hertz))),
                Step("decibel", "g", Ratio(m.Gain(r.Hertz)), "db", Db(m.Decibels(r.Hertz)), "line", Db(m.Asymptote(r.Hertz))),
                Step(m.HighPass ? "phasehigh" : "phaselow", "p", Quantity.Degrees(System.Math.Abs(m.Phase(r.Hertz)))),
            };
            if (m.Cutoff > Frequency(MaxStep)) steps.Add(new CalculationStep(Text("step.outside.title"), Text("step.outside.text")));
            return (r, steps);
        }

        /// <summary>比（単位なし）。有効数字 3 桁、とても小さい・大きい値は 10 の累乗で書く。</summary>
        public static string Ratio(double x) => x >= 0.001 && x < 10000 ? Quantity.Plain(ILW.Models.Physics.Display.SiFormat.RoundSig(x, 3), "0.######") : ILW.Models.Physics.Display.SiFormat.Scientific(x).Replace('-', '−');

        public override string ResultText(object result)
        {
            var r = (ResponseResult)result;
            var m = r.Model;
            return Fill(m.HighPass ? "result.high" : "result.low", "fc", Hz(m.Cutoff), "f", Hz(r.Hertz), "g", Ratio(m.Gain(r.Hertz)), "db", Db(m.Decibels(r.Hertz)), "p", Quantity.Degrees(System.Math.Abs(m.Phase(r.Hertz))));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (ResponseResult)result;
            var m = r.Model;
            double low = Frequency(0), high = Frequency(MaxStep), floor = System.Math.Min(m.Decibels(low), m.Decibels(high));
            var x = new PlotAxis(Text("plot.x"), low, high, true);
            return new[]
            {
                new PlotData(Text("plot.gain.title"), x, new PlotAxis(Text("plot.gain.y"), System.Math.Min(-40, System.Math.Floor(floor / 20) * 20), 0),
                    new[] { PlotSeries.Of(Text("plot.gain.exact"), m.Decibels, low, high, true, 200), PlotSeries.Of(Text("plot.gain.line"), m.Asymptote, low, high, true, 400, true) },
                    new[] { new PlotMarker(r.Hertz, m.Decibels(r.Hertz), Text("plot.now")) }),
                new PlotData(Text("plot.phase.title"), x, m.HighPass ? new PlotAxis(Text("plot.phase.y"), 0, 90) : new PlotAxis(Text("plot.phase.y"), -90, 0),
                    new[] { PlotSeries.Of(Text("plot.phase.line"), f => m.Phase(f) * 180 / System.Math.PI, low, high, true, 200) }, new[] { new PlotMarker(r.Hertz, m.Phase(r.Hertz) * 180 / System.Math.PI, Text("plot.now")) }),
            };
        }

        protected override IEnumerable<string> TextKeys => new[]
        {
            "result.low:fc,f,g,db,p", "result.high:fc,f,g,db,p", "step.cutoff.title", "step.cutoff.text:r,c,fc", "step.gainlow.title", "step.gainlow.text:f,x,g", "step.gainhigh.title", "step.gainhigh.text:f,x,g",
            "step.decibel.title", "step.decibel.text:g,db,line", "step.phaselow.title", "step.phaselow.text:p", "step.phasehigh.title", "step.phasehigh.text:p", "step.outside.title", "step.outside.text",
            "plot.x", "plot.gain.title", "plot.gain.y", "plot.gain.exact", "plot.gain.line", "plot.phase.title", "plot.phase.y", "plot.phase.line", "plot.now",
            "choice.up", "choice.same", "choice.down", "choice.minus20", "choice.flat", "choice.plus20", "choice.lowpass", "choice.highpass", "choice.allpass",
            "fact.cutoff:x", "fact.gain:x", "fact.phase:x", "board.in", "board.out", "board.wave", "board.lag:a", "board.lead:a", "ask.acrossc", "ask.acrossr", "ask.low", "ask.high",
        };

        private static ResponseResult R(object r) => (ResponseResult)r;
        private static readonly string[] Moves = { "up", "same", "down" }, Slopes = { "plus20", "flat", "minus20" };

        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                double Decibel(object r) => R(r).Model.Decibels(R(r).Hertz);
                double Phase(object r) => R(r).Model.Phase(R(r).Hertz);
                string Move(double a, double b) => System.Math.Abs(a - b) < 1e-9 ? "same" : b > a ? "up" : "down";
                Change Cutoff(string key, string field) => new Change(key, field, 2, r => R(r).Model.Cutoff, x => Fill("fact.cutoff", "x", Hz(x)));
                // カットオフから十分に離れた所だけで聞く（近くでは 20 dB にも 0 dB にもならない）
                string Slope(object a, object b)
                {
                    var d = Decibel(b) - Decibel(a);
                    return System.Math.Abs(d) < 0.5 ? "flat" : System.Math.Abs(d - 20) < 0.5 ? "plus20" : System.Math.Abs(d + 20) < 0.5 ? "minus20" : null;
                }
                return new[]
                {
                    Cutoff("r", "r"), Cutoff("c", "c"),
                    new Change("decade", v => With(v, "f", v["f"] + PerDecade), Decibel, x => Fill("fact.gain", "x", Db(x)), null, Slopes, Slope),
                    new Change("swap", v => With(v, "mode", 1 - v["mode"]), Decibel, x => Fill("fact.gain", "x", Db(x)), v => System.Math.Abs(System.Math.Log10(Frequency(v["f"]) / R(ResultOf(v)).Model.Cutoff)) > 0.1, Moves, (a, b) => Move(Decibel(a), Decibel(b))),
                    new Change("bigr", v => With(v, "r", v["r"] * 2), Decibel, x => Fill("fact.gain", "x", Db(x)), null, Moves, (a, b) => Move(Decibel(a), Decibel(b))),
                    new Change("shift", v => With(v, "f", v["f"] + PerDecade / 2), r => System.Math.Abs(Phase(r)), x => Fill("fact.phase", "x", Quantity.Degrees(x)), null, Moves, (a, b) => Move(System.Math.Abs(Phase(a)), System.Math.Abs(Phase(b)))),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("cutoff", "r,c", "omega,double,unit"), ("decibel", "g", "ten,sign,plain"), ("which", "across", "reverse,all"), ("gain", "kind,k", "other,linear,square"), ("slope", "k", "ten,octave,flat,plain"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            var high = rng.Next(0, 2) == 0;
            switch (kind)
            {
                case "cutoff":
                {
                    int r = rng.Next(1, 48), c = rng.Next(1, 41) * 5;
                    double w = 1 / (r * 1e3 * c * 1e-9), f = w / (2 * System.Math.PI);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.cutoff.prompt", "r", r + " kΩ", "c", c + " nF"), null, f, Hz, new[] { ("omega", w), ("double", 2 * f), ("unit", f / 1000) },
                        new[] { "R C = " + Quantity.Si(1 / w, "s"), "f_c = 1 ÷ (2π R C) = " + Hz(f) });
                }
                case "decibel":
                {
                    var (text, g) = new[] { ("100", 100), ("10", 10), ("2", 2), ("1/2", 0.5), ("1/10", 0.1), ("1/100", 0.01) }[rng.Next(0, 6)];
                    var db = 20 * System.Math.Log10(g);
                    string F(double x) => Quantity.Plain(x, "0.0") + " dB";
                    return ValueQuestion(kind, seed, rng, Fill("exercise.decibel.prompt", "g", text), null, db, F, new[] { ("ten", db / 2), ("sign", -db), ("plain", g >= 1 ? g : -1 / g) }, new[] { "20 log(" + text + ") = " + F(db) });
                }
                case "which":
                {
                    var correct = high ? "highpass" : "lowpass";
                    return ChoiceQuestion(kind, seed, Fill("exercise.which.prompt", "across", Text(high ? "ask.acrossr" : "ask.acrossc")), null, new[] { "lowpass", "highpass", "allpass" }, correct, new[] { Text("exercise.which.hint3") },
                        new Dictionary<string, string> { [high ? "lowpass" : "highpass"] = "reverse", ["allpass"] = "all" });
                }
                case "gain":
                {
                    // f/fc を 3/4・4/3 などにすると、比がちょうど割り切れる
                    var (text, x, h) = new[] { ("3/4", 3 / 4.0, 5 / 4.0), ("4/3", 4 / 3.0, 5 / 3.0), ("5/12", 5 / 12.0, 13 / 12.0), ("12/5", 2.4, 2.6) }[rng.Next(0, 4)];
                    double low = 1 / h, top = x / h;
                    string F(double g) => Quantity.Plain(g, "0.000");
                    return ValueQuestion(kind, seed, rng, Fill("exercise.gain.prompt", "kind", Text(high ? "ask.high" : "ask.low"), "k", text), null, high ? top : low, F,
                        new[] { ("other", high ? low : top), ("linear", (high ? x : 1) / (1 + x)), ("square", high ? top * top : low * low) },
                        new[] { "√(1 + (" + text + ")^2) = " + F(h), (high ? "(" + text + ")" : "1") + " ÷ " + F(h) + " = " + F(high ? top : low) });
                }
                default:
                {
                    var k = Pick(rng, 2, 4, 10, 100);
                    var db = -20 * System.Math.Log10(k);
                    string F(double x) => Quantity.Plain(x, "0.0") + " dB";
                    return ValueQuestion(kind, seed, rng, Fill("exercise.slope.prompt", "k", k + " 倍"), null, db, F, new[] { ("ten", db / 2), ("octave", k == 10 ? 20 * System.Math.Log10(0.5) : -20.0), ("flat", 0), ("plain", -k) }, new[] { "−20 log(" + k + ") = " + F(db) });
                }
            }
        }
    }

    /// <summary>「周波数応答とフィルタ」の計算結果。</summary>
    public sealed class ResponseResult
    {
        public ResponseResult(IReadOnlyDictionary<string, int> v)
        {
            Model = new RcFilter(v["mode"] == 1, v["r"] * 100.0, v["c"] * 1e-9);
            Hertz = ResponseLesson.Frequency(v["f"]);
        }

        public RcFilter Model { get; }
        public double Hertz { get; }
    }
}
