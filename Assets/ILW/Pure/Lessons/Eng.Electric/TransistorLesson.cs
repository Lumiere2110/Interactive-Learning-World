using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Eng.Electronics;
using ILW.Plots;
using ILW.Sketches;

namespace ILW.Lessons.Eng.Electric
{
    /// <summary>「トランジスタと基本増幅回路」。NPN の動作点・エミッタ接地の小信号増幅・N チャネル MOSFET の動作点。設計：docs/S7_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class TransistorLesson : SketchLesson
    {
        public const string IdText = "eng.semiconductor.transistor";

        public TransistorLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3), new LabField("vcc", "setup", 5, 20, x => x + " V"), LabField.Option("base", "setup", 2), new LabField("rb", "setup", 10, 1000, x => x + " kΩ") { BigStep = 50 },
            new LabField("rc", "setup", 1, 100, x => Quantity.Si(x * 100, "Ω")) { BigStep = 10 }, new LabField("beta", "setup", 50, 300, x => x.ToString()) { BigStep = 50 }, new LabField("vin", "setup", 0, 50, x => x + " mV") { BigStep = 10 },
            new LabField("vgs", "setup", 0, 100, x => V(x / 10.0)) { BigStep = 10 }, new LabField("vth", "setup", 10, 30, x => V(x / 10.0)), new LabField("k", "setup", 1, 10, x => x + " mA/V^2"),
        }) { }

        private static string V(double x) => Quantity.Si(x, "V");
        private static string A(double x) => Quantity.Si(x, "A");
        private static string Ohm(double x) => Quantity.Si(x, "Ω");

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode" || f == "vcc" || f == "rc") return true;
            if (v["mode"] == 2) return f == "vgs" || f == "vth" || f == "k";
            return f == "beta" || f == "rb" || f == (v["mode"] == 0 ? "base" : "vin");
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "vcc", 12, "base", 0, "rb", 200, "rc", 10, "beta", 100, "vin", 5, "vgs", 40, "vth", 20, "k", 2);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("active", Base), new LabPreset("saturated", With(Base, "rb", 20)), new LabPreset("cutoff", With(Base, "base", 1)),
            new LabPreset("amplify", With(Base, "mode", 1, "rb", 1000, "rc", 50)), new LabPreset("clip", With(Base, "mode", 1, "rb", 1000, "rc", 50, "vin", 45)),
            new LabPreset("mos", With(Base, "mode", 2, "rc", 5)), new LabPreset("moson", With(Base, "mode", 2, "rc", 20, "vgs", 80)), new LabPreset("mosoff", With(Base, "mode", 2, "rc", 5, "vgs", 10)),
        };

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new TransistorResult(v);
            if (r.Mode == 2)
            {
                var m = r.Mos;
                var list = new List<CalculationStep> { Step("overdrive", "x", V(m.Overdrive)) };
                if (m.Region == Region.Cutoff) list.Add(Step("moscut", "v", V(m.Vds)));
                else
                {
                    var i = m.K * m.Overdrive * m.Overdrive;
                    list.Add(Step("square", "k", v["k"] + " mA/V^2", "x", V(m.Overdrive), "i", A(i)));
                    list.Add(Step(m.Region == Region.Saturation ? "mossat" : "moslinear", "try", V(m.Vdd - i * m.Rd), "x", V(m.Overdrive), "v", V(m.Vds), "i", A(m.Id)));
                }
                return (r, list);
            }
            var b = r.Bjt;
            var steps = new List<CalculationStep> { b.Region == Region.Cutoff ? Step("open") : Step("ib", "v", V(b.Vcc), "r", Ohm(b.Rb), "i", A(b.Ib)) };
            if (b.Region != Region.Cutoff) steps.Add(Step("ic", "beta", v["beta"].ToString(), "i", A(b.Beta * b.Ib), "max", A(b.IcSat)));
            steps.Add(Step(b.Region == Region.Active ? "isactive" : b.Region == Region.Saturation ? "issat" : "iscut", "i", A(b.Ic), "v", V(b.Vce)));
            if (r.Mode == 1)
            {
                if (b.Region != Region.Active) steps.Add(Step("noamp"));
                else
                {
                    steps.Add(Step("gm", "i", A(b.Ic), "g", Quantity.Si(b.Gm, "S"), "rin", Ohm(b.InputResistance)));
                    steps.Add(Step("gain", "g", Quantity.Plain(b.Gain, "0.0"), "vin", v["vin"] + " mV", "vout", V(-b.Gain * r.Vin)));
                    steps.Add(Step(r.Clipped ? "clipped" : "clean", "max", V(b.MaxInput)));
                }
            }
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (TransistorResult)result;
            if (r.Mode == 2) return Fill("result.mos", "region", Text("region.m" + (int)r.Mos.Region), "i", A(r.Mos.Id), "v", V(r.Mos.Vds));
            var b = r.Bjt;
            if (r.Mode == 1) return b.Region != Region.Active ? Text("result.noamp") : Fill(r.Clipped ? "result.clip" : "result.amp", "g", Quantity.Plain(b.Gain, "0.0"), "v", V(b.Vce), "x", V((r.High - r.Low) / 2));
            return Fill("result.bias", "region", Text("region.b" + (int)b.Region), "i", A(b.Ic), "v", V(b.Vce));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (TransistorResult)result;
            if (r.Mode == 2)
            {
                double max = 10;
                return new[] { Plot("transfer", 0, max, new[] { 0, r.Mos.Vdd }, new[] { PlotSeries.Of(Text("plot.transfer.line"), x => new MosfetBias(r.Mos.Vdd, r.Mos.Rd, x, r.Vth, r.Mos.K).Vds, 0, max, count: 300) }, new PlotMarker(r.Vgs, r.Mos.Vds, Now)) };
            }
            var b = r.Bjt;
            if (r.Mode == 1 && b.Region == Region.Active)
                return new[] { Plot("inout", -50, 50, new[] { 0, b.Vcc }, new[] { PlotSeries.Of(Text("plot.inout.line"), x => b.Output(x / 1000), -50, 50, count: 400) }, new PlotMarker(r.Vin * 1000, b.Output(r.Vin), Now)) };
            return new[] { Plot("beta", 50, 300, new[] { 0, b.Vcc }, new[] { PlotSeries.Of(Text("plot.beta.line"), x => new BipolarBias(b.Vcc, b.Rb, b.Rc, x, b.Ib > 0).Vce, 50, 300, count: 250) }, new PlotMarker(b.Beta, b.Vce, Now)) };
        }

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (TransistorResult)result;
            Circuit(s, r, answers);
            if (r.Mode == 1) Waves(s, r, answers); else Curves(s, r, answers);
        }

        private void Circuit(Sketch s, TransistorResult r, bool answers)
        {
            const double top = 1.55, tx = -1.35, ty = -0.35, cx = tx + 0.3, bx = -2.15;
            var mos = r.Mode == 2;
            double supply = mos ? r.Mos.Vdd : r.Bjt.Vcc, load = mos ? r.Mos.Rd : r.Bjt.Rc, i = mos ? r.Mos.Id : r.Bjt.Ic, v = mos ? r.Mos.Vds : r.Bjt.Vce;
            s.Text((mos ? "V_DD " : "V_CC ") + V(supply), cx - 0.1, top + 0.24, 0.17, Tone.Mark, 0, 1.6);
            s.Resistor(cx, top, cx, ty + 0.55, Tone.Ink);
            s.Text(Ohm(load), cx + 0.17, 0.85, 0.16, Tone.Ink, -1, 0.75);
            s.Wire(Tone.Ink, (cx, ty + 0.55), (cx, ty + 0.35));
            if (mos)
            {
                s.Nmos(tx, ty, Tone.Orange);
                s.Wire(Tone.Sky, (bx, ty), (tx, ty));
                s.Ring(bx - 0.05, ty, 0.05, Tone.Sky);
                s.Text("V_GS", bx, ty + 0.42, 0.15, Tone.Sky, 0, 0.8); s.Text(V(r.Vgs), bx, ty + 0.2, 0.16, Tone.Sky, 0, 0.8);
            }
            else
            {
                s.Npn(tx, ty, Tone.Orange);
                s.Wire(Tone.Ink, (cx, top), (bx, top));
                if (r.Bjt.Region == Region.Cutoff) { s.Resistor(bx, top, bx, ty + 0.55, Tone.Faint); s.Switch(bx, ty + 0.55, bx, ty, false, Tone.Red); }
                else { s.Resistor(bx, top, bx, ty + 0.25, Tone.Ink); s.Wire(Tone.Ink, (bx, ty + 0.25), (bx, ty)); }
                s.Wire(Tone.Ink, (bx, ty), (tx, ty));
                s.Text(Ohm(r.Bjt.Rb), bx + 0.16, 0.85, 0.15, Tone.Ink, -1, 0.75);
                if (r.Mode == 1)
                {
                    s.Capacitor(bx, ty - 0.55, bx, ty, Tone.Green); s.AcSource(bx, ty - 1.15, bx, ty - 0.55, Tone.Sky); s.Ground(bx, ty - 1.15);
                    s.Text(Quantity.Plain(r.Vin * 1000) + " mV", bx + 0.27, ty - 0.86, 0.15, Tone.Sky, -1, 0.75);
                }
                else s.Text("I_B " + (answers ? A(r.Bjt.Ib) : "?"), bx - 0.4, ty - 0.24, 0.16, Tone.Sky, -1, 1.1);
            }
            s.Wire(Tone.Ink, (cx, ty - 0.35), (cx, ty - 0.6)); s.Ground(cx, ty - 0.6);
            s.Text((mos ? "I_D " : "I_C ") + (answers ? A(i) : "?"), cx + 0.17, 0.5, 0.16, Tone.Sky, -1, 1.15);
            s.Text((mos ? "V_DS " : "V_CE ") + (answers ? V(v) : "?"), cx + 0.3, ty, 0.16, Tone.Orange, -1, 1.15);
            s.Text(answers ? Text((mos ? "region.m" : "region.b") + (int)(mos ? r.Mos.Region : r.Bjt.Region)) : "?", r.Mode == 1 ? -0.1 : -1.3, -1.75, 0.2, Tone.Mark, r.Mode == 1 ? -1 : 0, 2.4, "Region");
        }

        /// <summary>特性の曲線と負荷線。</summary>
        private void Curves(Sketch s, TransistorResult r, bool answers)
        {
            var mos = r.Mode == 2;
            double supply = mos ? r.Mos.Vdd : r.Bjt.Vcc, load = mos ? r.Mos.Rd : r.Bjt.Rc, top = supply / load * 1.15;
            var (scale, unit) = Quantity.Axis(top, "A");
            var c = s.Chart(0.55, -1.2, 1.95, 2.6, 0, supply * 1.05, 0, top);
            c.Axes(mos ? "V_DS (V)" : "V_CE (V)", (mos ? "I_D (" : "I_C (") + unit + ")");
            c.Ticks(new[] { 0, supply / 2, supply }, new double[0], x => Quantity.Plain(x, "0.#"));
            foreach (var y in new[] { 0, top / 2, top }) s.Text(Quantity.Plain(y * scale, "0.##"), 0.48, c.Y(y), 0.13, Tone.Faint, 1, 0.4);
            // BJT の曲線は、飽和の所を VCEsat で折れる直線で近似して描く
            if (mos) foreach (var step in new[] { -2, -1, 1, 2, 0 }) { var m = new MosfetBias(supply, load, r.Vgs + step, r.Vth, r.Mos.K); if (m.Overdrive > 0) c.Curve(m.Current, step == 0 ? Tone.Orange : Tone.Faint, step == 0 ? 0.04 : 0.018, 200); }
            else foreach (var part in new[] { 0.5, 1.5, 1 }) c.Points(new[] { (0.0, 0.0), (BipolarBias.VceSat, r.Bjt.Beta * r.Bjt.Ib * part), (supply * 1.05, r.Bjt.Beta * r.Bjt.Ib * part) }, part == 1 ? Tone.Orange : Tone.Faint, part == 1 ? 0.04 : 0.018);
            c.Line(0, supply / load, supply, 0, Tone.Mark, 0.028, "Load");
            if (answers) c.Dot(mos ? r.Mos.Vds : r.Bjt.Vce, mos ? r.Mos.Id : r.Bjt.Ic, Tone.Sky, name: "Point");
            s.Text(Text("board.load"), 1.5, -1.75, 0.15, Tone.Mark, 0, 2.3);
        }

        private void Waves(Sketch s, TransistorResult r, bool answers)
        {
            var b = r.Bjt;
            const double left = 0.4, width = 2.1, turns = 4 * System.Math.PI;
            var a = s.Chart(left, 0.75, width, 0.85, 0, turns, -0.055, 0.055);
            a.Axes(); a.Curve(x => r.Vin * System.Math.Sin(x), Tone.Sky, 0.03, 160);
            s.Text(Text("board.in"), left, 1.73, 0.15, Tone.Sky, -1, 2.1);
            var c = s.Chart(left, -1.3, width, 1.65, 0, turns, 0, b.Vcc * 1.02);
            c.Axes();
            if (answers)
            {
                c.Line(0, b.Vce, turns, b.Vce, Tone.Faint, 0.015);
                c.Curve(x => b.Output(r.Vin * System.Math.Sin(x)), Tone.Orange, 0.035, 240, name: "Output");
            }
            foreach (var y in new[] { 0, b.Vcc }) s.Text(Quantity.Plain(y), left - 0.07, c.Y(y), 0.14, Tone.Faint, 1);
            s.Text(Text("board.out"), left, 0.48, 0.15, Tone.Orange, -1, 2.1);
        }

        protected override string Keys => @"result.mos:region,i,v result.bias:region,i,v result.amp:g,v,x result.clip:g,v,x result.noamp region.b0 region.b1 region.b2 region.m0 region.m2 region.m3
            step.overdrive:x step.moscut:v step.square:k,x,i step.mossat:try,x,v,i step.moslinear:try,x,v,i step.open step.ib:v,r,i step.ic:beta,i,max step.isactive:i,v step.issat:i,v step.iscut:i,v step.noamp step.gm:i,g,rin
            step.gain:g,vin,vout step.clipped:max step.clean:max plot.now.mark plot.transfer plot.transfer.line plot.inout plot.inout.line plot.beta plot.beta.line choice.up choice.same choice.down
            choice.active choice.saturation choice.cutoff choice.linear board.load board.in board.out ask.bjt:ib,beta,max ask.mos:vgs,vth,vds";

        private static TransistorResult R(object r) => (TransistorResult)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string Ic(double x) => "I_C = " + A(x);
                string Vce(double x) => "V_CE = " + V(x);
                string Id(double x) => "I_D = " + A(x);
                return new[]
                {
                    new Change("beta", v => With(v, "beta", v["beta"] * 3 / 2), r => R(r).Bjt.Ic, Ic, v => v["mode"] == 0 && v["base"] == 0, Moves, (a, b) => Move(R(a).Bjt.Ic, R(b).Bjt.Ic)),
                    new Change("rcvce", v => With(v, "rc", v["rc"] * 3 / 2), r => R(r).Bjt.Vce, Vce, v => v["mode"] == 0 && v["base"] == 0 && R(ResultOf(v)).Bjt.Region == Region.Active, Moves, (a, b) => Move(R(a).Bjt.Vce, R(b).Bjt.Vce)),
                    new Change("rcic", v => With(v, "rc", v["rc"] * 6 / 5), r => R(r).Bjt.Ic, Ic, v => v["mode"] == 0 && R(ResultOf(v)).Bjt.Region == Region.Active, Moves, (a, b) => R(b).Bjt.Region == Region.Active ? "same" : null),
                    new Change("connect", v => With(v, "base", 1 - v["base"]), r => R(r).Bjt.Vce, Vce, Mode(0), Moves, (a, b) => Move(R(a).Bjt.Vce, R(b).Bjt.Vce)),
                    new Change("gain", v => With(v, "rc", v["rc"] * 4 / 5), r => -R(r).Bjt.Gain, x => Text("plot.inout.line") + " " + Quantity.Plain(x, "0.0"), v => v["mode"] == 1 && R(ResultOf(v)).Bjt.Region == Region.Active, Moves, (a, b) => Move(-R(a).Bjt.Gain, -R(b).Bjt.Gain)),
                    new Change("vgs", v => With(v, "vgs", System.Math.Min(100, v["vgs"] + 5)), r => R(r).Mos.Id, Id, Mode(2), Moves, (a, b) => Move(R(a).Mos.Id, R(b).Mos.Id)),
                    new Change("mosrd", v => With(v, "rc", v["rc"] * 6 / 5), r => R(r).Mos.Id, Id, v => v["mode"] == 2 && R(ResultOf(v)).Mos.Region == Region.Saturation, Moves, (a, b) => Move(R(a).Mos.Id, R(b).Mos.Id)),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("collector", "v,rb,beta", "nodrop,base,divide"), ("region", "ask", "wrong"), ("vce", "v,rc,i", "drop,none,add"), ("gain", "i,rc", "sign,scale,noload"), ("mosfet", "k,vgs,vth", "linear,noth,half"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "collector":
                {
                    int v = rng.Next(5, 16), rb = Pick(rng, 100, 220, 330, 470, 1000), beta = rng.Next(5, 25) * 10;
                    double ib = (v - 0.7) / (rb * 1e3);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.collector.prompt", "v", v + " V", "rb", rb + " kΩ", "beta", beta.ToString()), null, beta * ib, A, new[] { ("nodrop", beta * v / (rb * 1e3)), ("base", ib), ("divide", ib / beta) },
                        new[] { "I_B = " + A(ib), "I_C = " + beta + " × " + A(ib) + " = " + A(beta * ib) });
                }
                case "region":
                {
                    var mos = rng.Next(0, 2) == 0;
                    string ask, correct;
                    if (mos)
                    {
                        int vth = rng.Next(1, 4), over = rng.Next(-1, 5), vds = rng.Next(1, 13);
                        if (over == 0) over = -1;
                        if (vds == over) vds++;
                        ask = Fill("ask.mos", "vgs", V(vth + over), "vth", V(vth), "vds", V(vds));
                        correct = over < 0 ? "cutoff" : vds > over ? "saturation" : "linear";
                    }
                    else
                    {
                        int ib = rng.Next(0, 9) * 10, beta = rng.Next(1, 5) * 50, max = rng.Next(2, 13);
                        if (ib * beta == max * 1000) max++;
                        ask = Fill("ask.bjt", "ib", ib + " μA", "beta", beta.ToString(), "max", max + " mA");
                        correct = ib == 0 ? "cutoff" : ib * beta < max * 1000 ? "active" : "saturation";
                    }
                    var ids = mos ? new[] { "cutoff", "linear", "saturation" } : new[] { "cutoff", "active", "saturation" };
                    return ChoiceQuestion(kind, seed, Fill("exercise.region.prompt", "ask", ask), null, ids, correct, new[] { Text(mos ? "exercise.region.hint3" : "exercise.region.hint2") }, ids.Where(x => x != correct).ToDictionary(x => x, x => "wrong"));
                }
                case "vce":
                {
                    int v = rng.Next(6, 19), rc = rng.Next(5, 21) * 100;
                    var ma = rng.Next(1, System.Math.Max(2, (int)((v - 1) * 1000.0 / rc)));
                    var drop = ma * rc / 1000.0;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.vce.prompt", "v", v + " V", "rc", Ohm(rc), "i", ma + " mA"), null, v - drop, V, new[] { ("drop", drop), ("none", (double)v), ("add", v + drop) }, new[] { v + " − " + V(drop) + " = " + V(v - drop) });
                }
                case "gain":
                {
                    int tenth = rng.Next(2, 21), rc = rng.Next(1, 6);
                    double gm = tenth * 1e-4 / Diode.Vt, g = -gm * rc * 1000;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.gain.prompt", "i", Quantity.Plain(tenth / 10.0) + " mA", "rc", rc + " kΩ"), null, g, x => Quantity.Plain(x, "0.0"), new[] { ("sign", -g), ("scale", g / 1000), ("noload", -tenth * 0.1 * rc) },
                        new[] { "g_m = " + Quantity.Si(gm, "S"), "−g_m R_C = " + Quantity.Plain(g, "0.0") });
                }
                default:
                {
                    int k = rng.Next(1, 6), vth = rng.Next(1, 4), over = rng.Next(1, 5);
                    double x = k * over * over * 1e-3;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.mosfet.prompt", "k", k + " mA/V^2", "vgs", vth + over + " V", "vth", vth + " V"), null, x, A, new[] { ("linear", k * over * 1e-3), ("noth", k * (vth + over) * (vth + over) * 1e-3), ("half", x / 2) },
                        new[] { k + " × (" + (vth + over) + " − " + vth + ")^2 = " + A(x) });
                }
            }
        }
    }

    /// <summary>「トランジスタと基本増幅回路」の計算結果。</summary>
    public sealed class TransistorResult
    {
        public TransistorResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"]; Vin = v["vin"] / 1000.0; Vgs = v["vgs"] / 10.0; Vth = v["vth"] / 10.0;
            Bjt = new BipolarBias(v["vcc"], v["rb"] * 1e3, v["rc"] * 100, v["beta"], Mode == 1 || v["base"] == 0);
            Mos = new MosfetBias(v["vcc"], v["rc"] * 100, Vgs, Vth, v["k"] / 1000.0);
        }

        public int Mode { get; }
        public BipolarBias Bjt { get; }
        public MosfetBias Mos { get; }
        public double Vin { get; }
        public double Vgs { get; }
        public double Vth { get; }
        public bool Clipped => Bjt.Region == Region.Active && Vin > Bjt.MaxInput + 1e-12;
        public double High => Bjt.Output(-Vin);
        public double Low => Bjt.Output(Vin);
    }
}
