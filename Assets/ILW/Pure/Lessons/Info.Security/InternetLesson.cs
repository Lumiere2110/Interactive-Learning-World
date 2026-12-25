using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Info.Networks;
using ILW.Plots;
using ILW.Sketches;

namespace ILW.Lessons.Info.Security
{
    /// <summary>「ネットワークの基礎」。IPv4 のサブネット・カプセル化・経路選択・TCP の確認応答。設計：docs/S8_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class InternetLesson : SketchLesson
    {
        public const string IdText = "info.network.basics";
        public const long ClientStart = 1000, ServerStart = 5000;

        public InternetLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 4), new LabField("prefix", "input", 8, 30, x => "/" + x), Octet("me3"), Octet("me4"), Octet("to3"), Octet("to4"),
            new LabField("data", "input", 1, 4000, x => x + " バイト") { BigStep = 500 }, LabField.Option("range", "input", 2), Octet("dst"), LabField.Bits("rows", "input", 4, 4, _ => 4, (i, on, _) => (i + 1) + " 行目\n" + (on ? "○" : "×")),
            new LabField("length", "input", 1, 14, x => x * 100 + " バイト") { BigStep = 5 }, LabField.Option("lost", "input", 4),
        }) { }

        private static LabField Octet(string id) => new LabField(id, "input", 0, 255, x => x.ToString()) { BigStep = 16 };

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            switch (v["mode"])
            {
                case 0: return f == "prefix" || f.StartsWith("me") || f.StartsWith("to");
                case 1: return f == "data";
                case 2: return f == "range" || f == "dst" || f == "rows";
                default: return f == "length" || f == "lost";
            }
        }

        /// <summary>経路表（番地は説明用に予約されたもの）。</summary>
        public static readonly IReadOnlyList<Route> Table = new[]
        {
            new Route(0, 0, "A"), new Route(Ipv4.Address(198, 51, 100, 0), 24, "B"), new Route(Ipv4.Address(198, 51, 100, 128), 25, "C"), new Route(Ipv4.Address(198, 51, 100, 192), 26, "D"),
        };

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "prefix", 26, "me3", 2, "me4", 70, "to3", 2, "to4", 100, "data", 3000, "range", 0, "dst", 180, "rows", 15, "length", 10, "lost", 0);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("same", Base), new LabPreset("split", With(Base, "prefix", 27)), new LabPreset("frames", With(Base, "mode", 1)), new LabPreset("tiny", With(Base, "mode", 1, "data", 10)),
            new LabPreset("route", With(Base, "mode", 2)), new LabPreset("outside", With(Base, "mode", 2, "range", 1)), new LabPreset("tcp", With(Base, "mode", 3)), new LabPreset("lost", With(Base, "mode", 3, "lost", 2)),
        };

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new InternetResult(v);
            var steps = new List<CalculationStep>();
            switch (r.Mode)
            {
                case 0:
                    steps.Add(Step("mask", "p", v["prefix"].ToString(), "m", Ipv4.Text(Ipv4.Mask(r.Prefix))));
                    steps.Add(Step("network", "a", Ipv4.Text(Ipv4.Network(r.Me, r.Prefix)), "b", Ipv4.Text(Ipv4.Network(r.To, r.Prefix))));
                    steps.Add(Step(r.Same ? "same" : "different"));
                    steps.Add(Step("hosts", "h", (32 - r.Prefix).ToString(), "n", Num.Whole(Ipv4.Hosts(r.Prefix)), "last", Ipv4.Text(Ipv4.Broadcast(r.Me, r.Prefix))));
                    break;
                case 1:
                    steps.Add(Step("mss"));
                    steps.Add(Step("cut", "d", r.Pack.Data.ToString(), "n", r.Pack.Frames.ToString(), "x", string.Join(" + ", r.Pack.Payloads)));
                    steps.Add(Step("total", "d", r.Pack.Data.ToString(), "n", r.Pack.Frames.ToString(), "x", r.Pack.Total.ToString()));
                    steps.Add(Step("rate", "d", r.Pack.Data.ToString(), "t", r.Pack.Total.ToString(), "x", Num.Percent(r.Pack.Efficiency)));
                    break;
                case 2:
                    foreach (var x in r.Rows) steps.Add(new CalculationStep(x.Text, Fill(x.Matches(r.Destination) ? "route.match" : "route.miss", "p", x.Prefix.ToString(), "n", Ipv4.Text(Ipv4.Network(r.Destination, x.Prefix)))));
                    steps.Add(r.Chosen == null ? Step("noroute") : Step("longest", "x", r.Chosen.Text, "to", r.Chosen.To));
                    break;
                default:
                    steps.Add(Step("open", "x", (ClientStart + 1).ToString(), "y", (ServerStart + 1).ToString()));
                    steps.Add(Step("ack", "l", r.Length.ToString(), "x", (ClientStart + 1).ToString(), "n", (ClientStart + 1 + r.Length).ToString()));
                    if (r.Lost > 0) steps.Add(Step("resend", "k", r.Lost.ToString(), "n", (ClientStart + 1 + (r.Lost - 1L) * r.Length).ToString()));
                    steps.Add(Step("done", "n", r.Exchange[r.Exchange.Count - 1].Ack.ToString()));
                    break;
            }
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (InternetResult)result;
            switch (r.Mode)
            {
                case 0: return Fill(r.Same ? "result.same" : "result.different", "n", Num.Whole(Ipv4.Hosts(r.Prefix)));
                case 1: return Fill("result.frames", "n", r.Pack.Frames.ToString(), "t", r.Pack.Total.ToString(), "x", Num.Percent(r.Pack.Efficiency));
                case 2: return r.Chosen == null ? Text("result.noroute") : Fill("result.route", "x", r.Chosen.Text, "to", r.Chosen.To);
                default: return Fill("result.tcp", "n", r.Exchange.Count.ToString(), "a", r.Exchange[r.Exchange.Count - 1].Ack.ToString());
            }
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (InternetResult)result;
            if (r.Mode != 1) return new PlotData[0];
            return new[] { Plot("rate", 0, 4000, new[] { 0.0, 100 }, new[] { new PlotSeries(Text("plot.rate.line"), Enumerable.Range(0, 801).Select(i => System.Math.Max(1, i * 5)).Select(d => ((double)d, 100 * new Encapsulation(d).Efficiency))) }, new PlotMarker(r.Pack.Data, 100 * r.Pack.Efficiency, Now)) };
        }

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (InternetResult)result;
            switch (r.Mode)
            {
                case 0: Subnet(s, r, answers); break;
                case 1: Frames(s, r, answers); break;
                case 2: Routes(s, r, answers); break;
                default: Tcp(s, r, answers); break;
            }
        }

        private void Subnet(Sketch s, InternetResult r, bool answers)
        {
            const double w = 0.16, left = -2.56;
            void Row(uint a, double y, string name, Tone tone)
            {
                s.Text(name + "  " + Ipv4.Text(a), left, y + 0.33, 0.2, tone, -1, 4);
                for (var i = 0; i < 32; i++)
                {
                    int bit = (int)(a >> (31 - i) & 1), other = (int)((r.Me ^ r.To) >> (31 - i) & 1);
                    var inside = i < r.Prefix;
                    s.Cell(bit.ToString(), left + w * (i + 0.5), y, w, 0.3, !inside ? Tone.Cell : answers && other == 1 ? Tone.Red : Tone.Blue, 0.14, inside ? Tone.Ink : Tone.Faint);
                }
            }
            Row(r.Me, 1.1, Text("board.me"), Tone.Sky);
            Row(r.To, 0.1, Text("board.to"), Tone.Orange);
            var x = left + w * r.Prefix;
            s.Line(x, 1.35, x, -0.15, Tone.Mark, 0.03);
            s.Text("/" + r.Prefix, x, -0.32, 0.2, Tone.Mark);
            s.Text(Text("board.netpart"), left + w * r.Prefix / 2, -0.62, 0.15, Tone.Faint, 0, System.Math.Max(1.1, w * r.Prefix - 0.1));
            s.Text(Text("board.hostpart"), 2.56, -0.92, 0.15, Tone.Faint, 1, 2.4);
            s.Text(!answers ? "?" : Text(r.Same ? "board.direct" : "board.router"), 0, -1.55, 0.24, answers && !r.Same ? Tone.Red : Tone.Green, 0, 5, "Verdict");
        }

        private void Frames(Sketch s, InternetResult r, bool answers)
        {
            s.Text(Text("board.oneframe"), -2.55, 1.75, 0.16, Tone.Faint, -1, 5);
            var parts = new (string, double, Tone)[] { ("Ethernet 14", 0.95, Tone.Cell), ("IP 20", 0.7, Tone.Cell), ("TCP 20", 0.7, Tone.Cell), (Text("board.data") + " " + r.Pack.Payloads[0], 1.95, Tone.Blue), ("FCS 4", 0.6, Tone.Cell) };
            var x = -2.45;
            foreach (var (t, w, tone) in parts) { s.Cell(t, x + w / 2, 1.3, w, 0.5, tone, 0.17); x += w; }
            s.Frame(-2.45 + 0.95 + (0.7 + 0.7 + 1.95) / 2, 1.3, 3.35, 0.62, Tone.Mark);
            s.Text(Text("board.mtu"), 0.15, 0.82, 0.15, Tone.Mark, 0, 3.4);
            s.Text(Text("board.all"), -2.55, 0.42, 0.16, Tone.Faint, -1, 5);
            if (!answers) { s.Text("?", 0, -0.3, 0.4, Tone.Orange); return; }
            const double width = 3.4;
            for (var i = 0; i < r.Pack.Frames; i++)
            {
                var y = 0.1 - 0.36 * i;
                double d = r.Pack.Payloads[i], head = 58, k = width / 1518;
                s.Text((i + 1).ToString(), -2.45, y, 0.17, Tone.Faint);
                s.Box(-2.25 + head * k / 2, y, head * k, 0.24, Tone.Orange); s.Box(-2.25 + (head + d / 2) * k, y, d * k, 0.24, Tone.Blue);
                s.Text(d + " + 58", 1.25, y, 0.16, Tone.Ink, -1, 1.4);
            }
            s.Text(Text("board.colors"), -2.55, -1.3, 0.15, Tone.Faint, -1, 5);
            s.Text(r.Pack.Data + " ÷ " + r.Pack.Total + " = " + Num.Percent(r.Pack.Efficiency), 0, -1.7, 0.22, Tone.Ink, 0, 5);
        }

        private void Routes(Sketch s, InternetResult r, bool answers)
        {
            s.Text(Text("board.destination") + "  " + Ipv4.Text(r.Destination), 0, 1.7, 0.24, Tone.Orange, 0, 5);
            double y = 1.2;
            s.Text(Text("board.range"), -1.35, y, 0.16, Tone.Faint, 0, 2.2); s.Text(Text("board.match"), 0.55, y, 0.16, Tone.Faint, 0, 1); s.Text(Text("board.next"), 1.75, y, 0.16, Tone.Faint, 0, 1.3);
            if (r.Rows.Count == 0) s.Text(Text("board.empty"), 0, 0.4, 0.2, Tone.Faint);
            foreach (var x in r.Rows)
            {
                y -= 0.5;
                var hit = x.Matches(r.Destination);
                var chosen = answers && x == r.Chosen;
                s.Cell(x.Text, -1.35, y, 2.5, 0.48, Tone.Cell, 0.19); s.Cell(answers ? hit ? "○" : "×" : "?", 0.55, y, 1.2, 0.48, Tone.Cell, 0.2, answers && hit ? Tone.Green : Tone.Faint); s.Cell(x.To, 1.75, y, 1.1, 0.48, Tone.Cell, 0.2);
                if (chosen) s.Frame(-0.15, y, 5.0, 0.48, Tone.Mark, "Chosen");
            }
            s.Text(!answers ? "?" : r.Chosen == null ? Text("board.drop") : Text("board.sendto").Replace("{x}", r.Chosen.To), 0, -1.5, 0.22, r.Chosen == null && answers ? Tone.Red : Tone.Mark, 0, 5);
        }

        private void Tcp(Sketch s, InternetResult r, bool answers)
        {
            const double a = -2.0, b = 2.0;
            s.Text(Text("board.client"), a, 1.85, 0.18, Tone.Sky, 0, 1.4); s.Text(Text("board.server"), b, 1.85, 0.18, Tone.Orange, 0, 1.4);
            var h = 3.5 / r.Exchange.Count;
            s.Line(a, 1.68, a, -1.95, Tone.Faint); s.Line(b, 1.68, b, -1.95, Tone.Faint);
            for (var i = 0; i < r.Exchange.Count; i++)
            {
                var m = r.Exchange[i];
                double y = 1.45 - h * i, from = m.FromClient ? a : b, to = m.FromClient ? b : a;
                var tone = m.Again ? Tone.Mark : m.Lost ? Tone.Red : m.FromClient ? Tone.Sky : Tone.Orange;
                if (m.Lost) { s.Line(from, y, 0.7, y - 0.05, tone); s.Text("×", 0.8, y - 0.05, 0.26, Tone.Red); }
                else s.Arrow(from, y, to, y - 0.1, tone, 0.022);
                // 伏せるのは、確認応答の番号だけ
                var ack = m.FromClient && m.Flags == "DATA" ? "" : m.Flags == "SYN" ? "" : " ACK " + (answers || i < 3 ? m.Ack.ToString() : "?");
                var text = m.Flags == "DATA" ? (m.Again ? Text("board.again") + " " : "") + "SEQ " + m.Seq + " (" + m.Length + ")" : m.Flags == "ACK" ? ack.Trim() : m.Flags + " SEQ " + m.Seq + ack;
                s.Text(text, m.Lost ? -0.6 : 0, y + 0.08, 0.145, tone, 0, 3.6);
            }
        }

        protected override string Keys => @"result.same:n result.different:n result.frames:n,t,x result.route:x,to result.noroute result.tcp:n,a step.mask:p,m step.network:a,b step.same step.different step.hosts:h,n,last step.mss step.cut:d,n,x step.total:d,n,x
            step.rate:d,t,x route.match:p,n route.miss:p,n step.noroute step.longest:x,to step.open:x,y step.ack:l,x,n step.resend:k,n step.done:n plot.now.mark plot.rate plot.rate.line
            board.me board.to board.netpart board.hostpart board.direct board.router board.oneframe board.data board.mtu board.all board.colors board.destination board.range board.match board.next board.drop board.sendto:x board.client board.server board.again
            choice.up choice.same choice.down choice.samenet choice.othernet choice.A choice.B choice.C choice.D choice.stop choice.direct choice.router choice.mixed board.empty change.row:n,a,b fact.hosts:x fact.rate:x fact.to:x fact.count:x";

        protected override string ChangeText(string f, IReadOnlyDictionary<string, int> before, IReadOnlyDictionary<string, int> after)
        {
            if (f != "rows") return base.ChangeText(f, before, after);
            var i = Enumerable.Range(0, 4).First(k => (before[f] >> k & 1) != (after[f] >> k & 1));
            return Fill("change.row", "n", (i + 1).ToString(), "a", (before[f] >> i & 1) == 1 ? "○" : "×", "b", (after[f] >> i & 1) == 1 ? "○" : "×");
        }

        private static InternetResult R(object r) => (InternetResult)r;
        private static readonly string[] Ways = { "A", "B", "C", "D", "stop" };
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string To(object r) => R(r).Chosen?.To ?? "stop";
                return new[]
                {
                    new Change("hosts", v => With(v, "prefix", v["prefix"] + 1), r => Ipv4.Hosts(R(r).Prefix), x => Fill("fact.hosts", "x", Num.Whole(x)), Mode(0), Moves, (a, b) => Move(Ipv4.Hosts(R(a).Prefix), Ipv4.Hosts(R(b).Prefix))),
                    new Change("shorter", v => With(v, "prefix", System.Math.Max(8, v["prefix"] - 3)), r => Ipv4.Hosts(R(r).Prefix), x => Fill("fact.hosts", "x", Num.Whole(x)), Mode(0), new[] { "samenet", "othernet" }, (a, b) => R(b).Same ? "samenet" : "othernet"),
                    new Change("rate", v => With(v, "data", v["data"] < 1000 ? 1000 : 100), r => R(r).Pack.Efficiency, x => Fill("fact.rate", "x", Num.Percent(x)), Mode(1), Moves, (a, b) => Move(R(a).Pack.Efficiency, R(b).Pack.Efficiency)),
                    new Change("remove", v => With(v, "rows", v["rows"] & ~(1 << System.Array.IndexOf(Table.ToArray(), R(ResultOf(v)).Chosen))), r => 0, _ => Text("board.next"), v => v["mode"] == 2 && R(ResultOf(v)).Chosen != null, Ways, (a, b) => To(b)),
                    new Change("move", v => With(v, "dst", v["dst"] < 192 ? 200 : 10), r => 0, _ => Text("board.next"), Mode(2), Ways, (a, b) => To(b)),
                    new Change("loss", v => With(v, "lost", v["lost"] == 0 ? 1 : 0), r => R(r).Exchange.Count, x => Fill("fact.count", "x", Num.Plain(x)), Mode(3), Moves, (a, b) => Move(R(a).Exchange.Count, R(b).Exchange.Count)),
                    new Change("final", v => With(v, "lost", v["lost"] == 3 ? 1 : v["lost"] + 1), r => R(r).Exchange.Last().Ack, x => "ACK " + Num.Plain(x), Mode(3), Moves, (a, b) => Move(R(a).Exchange.Last().Ack, R(b).Exchange.Last().Ack)),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("subnet", "a,b,p", "looks,wrong,mixed"), ("hosts", "p", "ends,swap,one"), ("total", "d", "once,noeth,mtu"), ("route", "dst,b,c,d", "first,unmatched,none"), ("ack", "x,l", "skip,last,plain"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "subnet":
                {
                    int p = rng.Next(25, 31), third = rng.Next(0, 256), x = rng.Next(1, 255), size = 1 << (32 - p);
                    // 半分は同じネットワーク、半分はすぐ隣のネットワークから選ぶ
                    var start = x / size * size;
                    var y = rng.Next(0, 2) == 0 ? start + rng.Next(1, size - 1) : (start + size) % 256 + rng.Next(1, size - 1);
                    if (x == start || x == start + size - 1) x = start + 1;
                    if (y == x) y = x == start + 1 ? start + 2 : start + 1;
                    uint a = Ipv4.Address(192, 168, third, x), b = Ipv4.Address(192, 168, third, y);
                    var same = Ipv4.SameNetwork(a, b, p);
                    return ChoiceQuestion(kind, seed, Fill("exercise.subnet.prompt", "a", Ipv4.Text(a), "b", Ipv4.Text(b), "p", p.ToString()), null, new[] { "direct", "router", "mixed" }, same ? "direct" : "router",
                        new[] { Ipv4.Text(a) + " → " + Ipv4.Text(Ipv4.Network(a, p)), Ipv4.Text(b) + " → " + Ipv4.Text(Ipv4.Network(b, p)) }, new Dictionary<string, string> { [same ? "router" : "direct"] = same ? "wrong" : "looks", ["mixed"] = "mixed" });
                }
                case "hosts":
                {
                    int p = rng.Next(20, 31), h = 32 - p;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.hosts.prompt", "p", p.ToString()), null, Ipv4.Hosts(p), Num.Whole, new[] { ("ends", (double)(1L << h)), ("swap", System.Math.Pow(2, p) - 2), ("one", (1L << h) - 1.0) }, new[] { "2^" + h + " − 2 = " + Num.Whole(Ipv4.Hosts(p)) });
                }
                case "total":
                {
                    var e = new Encapsulation(rng.Next(15, 40) * 100);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.total.prompt", "d", e.Data.ToString()), null, e.Total, Num.Whole, new[] { ("once", e.Data + 58.0), ("noeth", e.Data + 40.0 * e.Frames), ("mtu", e.Data + 18.0 * e.Frames) },
                        new[] { e.Data + " ÷ 1460 → " + e.Frames, e.Data + " + 58 × " + e.Frames + " = " + e.Total });
                }
                case "route":
                {
                    int half = rng.Next(0, 2) * 128, quarter = rng.Next(0, 4) * 64, last = rng.Next(1, 255);
                    var inside = rng.Next(0, 5) > 0;
                    var dst = inside ? Ipv4.Address(198, 51, 100, last) : Ipv4.Address(203, 0, 113, last);
                    var t = new[] { new Route(0, 0, "A"), Table[1], new Route(Ipv4.Address(198, 51, 100, half), 25, "C"), new Route(Ipv4.Address(198, 51, 100, quarter), 26, "D") };
                    var right = Route.Choose(t, dst).To;
                    return ChoiceQuestion(kind, seed, Fill("exercise.route.prompt", "dst", Ipv4.Text(dst), "b", t[1].Text, "c", t[2].Text, "d", t[3].Text), null, Ways, right, t.Where(x => x.Matches(dst)).Select(x => x.Text + " ○"),
                        Ways.Where(w => w != right).ToDictionary(w => w, w => w == "stop" ? "none" : t.First(x => x.To == w).Matches(dst) ? "first" : "unmatched"));
                }
                default:
                {
                    int x = rng.Next(1, 90) * 100, l = rng.Next(1, 15) * 100;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.ack.prompt", "x", x.ToString(), "l", l.ToString()), null, x + 1 + l, v => Num.Plain(v), new[] { ("skip", x + 1.0 + 3 * l), ("last", x + 1.0 + 2 * l), ("plain", (double)x + l) }, new[] { x + " + 1 + " + l + " = " + (x + 1 + l) });
                }
            }
        }
    }

    /// <summary>「ネットワークの基礎」の計算結果。</summary>
    public sealed class InternetResult
    {
        public InternetResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"]; Prefix = v["prefix"];
            Me = Ipv4.Address(192, 168, v["me3"], v["me4"]); To = Ipv4.Address(192, 168, v["to3"], v["to4"]);
            Pack = new Encapsulation(v["data"]);
            Rows = InternetLesson.Table.Where((_, i) => (v["rows"] >> i & 1) == 1).ToList();
            Destination = v["range"] == 0 ? Ipv4.Address(198, 51, 100, v["dst"]) : Ipv4.Address(203, 0, 113, v["dst"]);
            Chosen = Route.Choose(Rows, Destination);
            Length = v["length"] * 100; Lost = v["lost"];
            Exchange = TcpExchange.Run(InternetLesson.ClientStart, InternetLesson.ServerStart, Length, Lost);
        }

        public int Mode { get; }
        public int Prefix { get; }
        public uint Me { get; }
        public uint To { get; }
        public bool Same => Ipv4.SameNetwork(Me, To, Prefix);
        public Encapsulation Pack { get; }
        public IReadOnlyList<Route> Rows { get; }
        public uint Destination { get; }
        public Route Chosen { get; }
        public int Length { get; }
        public int Lost { get; }
        public IReadOnlyList<Segment> Exchange { get; }
    }
}
