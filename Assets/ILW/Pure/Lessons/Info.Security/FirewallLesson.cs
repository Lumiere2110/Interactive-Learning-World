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
    /// <summary>「ネットワーク防御と通信の保護」。規則の順番・返りの通信・区分け・TLS。設計：docs/S8_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class FirewallLesson : SketchLesson
    {
        public const string IdText = "info.security.firewall";

        /// <summary>選べる規則（0 は空の行）。</summary>
        public static readonly IReadOnlyList<FirewallRule> Rules = new[]
        {
            null, new FirewallRule(Zone.Outside, Zone.Dmz, 443, true), new FirewallRule(Zone.Inside, Zone.Dmz, 22, true), new FirewallRule(Zone.Outside, null, null, false),
            new FirewallRule(Zone.Outside, Zone.Dmz, null, true), new FirewallRule(null, null, null, true), new FirewallRule(Zone.Inside, null, null, true),
        };
        /// <summary>試す 4 つの通信と、通すべきか。</summary>
        public static readonly IReadOnlyList<(Traffic traffic, bool wanted)> Tests = new[] { (new Traffic(Zone.Outside, Zone.Dmz, 443), true), (new Traffic(Zone.Outside, Zone.Dmz, 22), false), (new Traffic(Zone.Outside, Zone.Inside, 443), false), (new Traffic(Zone.Inside, Zone.Dmz, 22), true) };
        public const int Ports = 9;

        public FirewallLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 4), Row("r1"), Row("r2"), Row("r3"), Row("r4"), Row("r5"), LabField.Option("state", "input", 2), LabField.Option("asked", "input", 2),
            LabField.Option("place", "input", 2), new LabField("open", "input", 0, Ports, x => x + " 個") { BigStep = 3 }, LabField.Option("tls", "input", 3), LabField.Option("middle", "input", 2),
        }) { }

        private static string Name(Zone? z) => z == null ? "どこでも" : z == Zone.Outside ? "外" : z == Zone.Dmz ? "DMZ" : "内部";
        public static string RuleText(FirewallRule r) => r == null ? "（空）" : Name(r.From) + " → " + Name(r.To) + "：" + (r.Port?.ToString() ?? "全部") + " " + (r.Allow ? "許可" : "拒否");
        private static LabField Row(string id) => new LabField(id, "rules", 0, Rules.Count - 1, x => RuleText(Rules[x])) { BigStep = 3 };

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            switch (v["mode"]) { case 0: return f.Length == 2 && f[0] == 'r'; case 1: return f == "state" || f == "asked"; case 2: return f == "place" || f == "open" && v["place"] == 0; default: return f == "tls" || f == "middle"; }
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "r1", 1, "r2", 2, "r3", 3, "r4", 0, "r5", 0, "state", 0, "asked", 1, "place", 0, "open", 1, "tls", 1, "middle", 0);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("good", Base), new LabPreset("order", With(Base, "r1", 3, "r2", 1, "r3", 2)), new LabPreset("wide", With(Base, "r1", 5)), new LabPreset("stateless", With(Base, "mode", 1)), new LabPreset("stateful", With(Base, "mode", 1, "state", 1)),
            new LabPreset("dmz", With(Base, "mode", 2)), new LabPreset("flat", With(Base, "mode", 2, "place", 1)), new LabPreset("tls", With(Base, "mode", 3)), new LabPreset("unchecked", With(Base, "mode", 3, "tls", 2, "middle", 1)),
        };

        private string TrafficText(Traffic t) => Name(t.From) + " → " + Name(t.To) + "：" + t.Port;
        private string Verdict(bool ok) => Text(ok ? "word.allow" : "word.deny");

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new FirewallResult(v);
            var steps = new List<CalculationStep>();
            switch (r.Mode)
            {
                case 0:
                    foreach (var (t, wanted) in Tests)
                    {
                        var i = FirewallRule.First(r.Table, t); var ok = FirewallRule.Allowed(r.Table, t);
                        steps.Add(new CalculationStep(TrafficText(t), (i < 0 ? Text("row.none") : Fill("row.hit", "n", (i + 1).ToString(), "x", Verdict(ok))) + "\n" + Text(ok == wanted ? "row.right" : ok ? "row.toowide" : "row.blocked")));
                    }
                    var hidden = Enumerable.Range(0, 5).Where(i => FirewallRule.Hidden(r.Table, i)).Select(i => (i + 1).ToString()).ToArray();
                    if (hidden.Length > 0) steps.Add(Step("hidden", "n", string.Join("、", hidden)));
                    break;
                case 1:
                    steps.Add(Step(r.Asked ? "out" : "noout")); steps.Add(Step(!r.Stateful ? "forget" : r.Asked ? "remember" : "nothing")); steps.Add(Step(r.ReplyPasses ? "reply" : "noreply")); steps.Add(Step("other"));
                    break;
                case 2:
                    steps.Add(Step(r.InDmz ? "zone" : "nozone", "n", r.Open.ToString())); steps.Add(Step("reach", "n", r.Reach.ToString(), "m", Ports.ToString()));
                    break;
                default:
                    steps.Add(Step("tls" + r.Tls)); if (r.Middle) steps.Add(Step("middle" + r.Tls)); steps.Add(Step("meta"));
                    break;
            }
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (FirewallResult)result;
            switch (r.Mode)
            {
                case 0: return Fill("result.rules", "n", r.RightCount.ToString(), "x", r.AllowedCount.ToString());
                case 1: return Text(!r.Asked ? "result.unasked" : r.ReplyPasses ? "result.reply" : "result.noreply");
                case 2: return Fill("result.reach", "n", r.Reach.ToString());
                default: return Text(r.Stopped ? "result.stopped" : r.ContentSeen ? "result.seen" : "result.safe");
            }
        }

        public override IReadOnlyList<PlotData> Plots(object result) => new PlotData[0];

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (FirewallResult)result;
            switch (r.Mode)
            {
                case 0: Table(s, r, answers); break;
                case 1: State(s, r, answers); break;
                case 2: Zones(s, r, answers); break;
                default: Tls(s, r, answers); break;
            }
        }

        private void Table(Sketch s, FirewallResult r, bool answers)
        {
            s.Text(Text("board.rules"), -2.6, 1.8, 0.17, Tone.Faint, -1, 5.2);
            for (var i = 0; i < 6; i++)
            {
                var y = 1.45 - 0.31 * i;
                var rule = i < 5 ? r.Table[i] : null;
                var hidden = i < 5 && answers && FirewallRule.Hidden(r.Table, i);
                s.Cell(i < 5 ? (i + 1).ToString() : "", -2.4, y, 0.4, 0.3, Tone.Cell, 0.16, Tone.Faint);
                s.Cell(i == 5 ? Text("board.last") : RuleText(rule), -0.75, y, 2.9, 0.3, Tone.Cell, 0.16, i == 5 || rule != null && !rule.Allow ? Tone.Red : rule == null || hidden ? Tone.Faint : Tone.Green);
                if (hidden) s.Text(Text("board.hidden"), 0.8, y, 0.15, Tone.Mark, -1, 1.9);
            }
            s.Text(Text("board.wanted"), 0.85, -0.5, 0.15, Tone.Faint, 0, 1.0); s.Text(Text("board.result"), 2.05, -0.5, 0.15, Tone.Faint, 0, 1.2);
            for (var i = 0; i < 4; i++)
            {
                var y = -0.8 - 0.33 * i;
                var (t, wanted) = Tests[i];
                var row = FirewallRule.First(r.Table, t); var ok = FirewallRule.Allowed(r.Table, t);
                s.Cell(TrafficText(t), -1.2, y, 2.8, 0.32, Tone.Cell, 0.17); s.Text(Verdict(wanted), 0.85, y, 0.17, Tone.Faint);
                s.Text(!answers ? "?" : Verdict(ok) + (row < 0 ? "" : "（" + (row + 1) + "）"), 2.05, y, 0.18, !answers ? Tone.Ink : ok == wanted ? Tone.Green : Tone.Red, 0, 1.3);
            }
        }

        private void State(Sketch s, FirewallResult r, bool answers)
        {
            s.Text(Text("board.inside"), -2.0, 1.7, 0.2, Tone.Sky, 0, 1.4); s.Text(Text("board.outside"), 2.0, 1.7, 0.2, Tone.Orange, 0, 1.4); s.Text(Text("board.wall"), 0, 1.7, 0.18, Tone.Mark, 0, 2);
            s.Line(-2, 1.5, -2, -0.65, Tone.Faint); s.Line(2, 1.5, 2, -0.65, Tone.Faint); s.Box(0, 0.42, 0.12, 2.1, Tone.Mark);
            if (r.Asked) { s.Arrow(-2, 1.15, 2, 1.15, Tone.Sky); s.Text("52000 → 443", -1.05, 1.32, 0.17, Tone.Sky, 0, 1.8); }
            else s.Text(Text("board.nosend"), -1.05, 1.15, 0.17, Tone.Faint, 0, 1.8);
            void Back(double y, string text, bool pass, bool known, Tone tone)
            {
                s.Text(text, 1.05, y + 0.17, 0.17, tone, 0, 1.8);
                if (known && pass) s.Arrow(2, y, -2, y, tone); else { s.Arrow(2, y, 0.15, y, tone); s.Text(known ? "×" : "?", -0.3, y, 0.28, known ? Tone.Red : Tone.Ink); }
            }
            Back(0.45, "443 → 52000", r.ReplyPasses, answers, Tone.Orange); Back(-0.3, "443 → 52001", false, answers, Tone.Red);
            s.Frame(0, -1.1, 4.6, 0.55, Tone.Mark); s.Text(Text("board.memory") + "：" + (!r.Stateful ? Text("board.nomemory") : r.Asked ? "内部 52000 ⇔ 外 443" : Text("board.empty")), 0, -1.1, 0.19, Tone.Ink, 0, 4.4);
            s.Text(answers ? ResultText(r).Split('\n')[0] : "?", 0, -1.7, 0.21, Tone.Mark, 0, 5.2);
        }

        private void Zones(Sketch s, FirewallResult r, bool answers)
        {
            s.Frame(-2.05, 0.5, 1.1, 2.3, Tone.Orange); s.Text(Text("board.outside"), -2.05, 1.45, 0.18, Tone.Orange, 0, 1.0);
            s.Frame(-0.5, 0.5, 1.5, 2.3, Tone.Mark); s.Text("DMZ", -0.5, 1.45, 0.18, Tone.Mark); s.Frame(1.6, 0.5, 2.1, 2.3, Tone.Sky); s.Text(Text("board.inside"), 1.6, 1.45, 0.18, Tone.Sky, 0, 1.9);
            double wx = r.InDmz ? -0.5 : 1.15, wy = r.InDmz ? 0.5 : 0.95;
            s.Cell("Web", wx, wy, 0.8, 0.45, Tone.Red, 0.2, Tone.Cell); s.Arrow(-2.2, wy, wx - 0.45, wy, Tone.Orange); s.Text("443", -1.85, wy + 0.17, 0.15, Tone.Orange, 0, 0.5);
            for (var i = 0; i < Ports; i++)
            {
                double x = 1.0 + 0.6 * (i % 3), y = 0.4 - 0.41 * (i / 3);
                s.Cell(new[] { "業務", "記録", "端末" }[i / 3], x, y, 0.56, 0.38, answers && i < r.Reach ? Tone.Red : Tone.Cell, 0.14, answers && i < r.Reach ? Tone.Cell : Tone.Ink);
            }
            if (r.InDmz && r.Open > 0) s.Arrow(-0.08, 0.4, 0.68, 0.4, Tone.Red);
            s.Text(Text("board.breach"), 0, -1.0, 0.18, Tone.Faint, 0, 5.2);
            s.Text((answers ? r.Reach.ToString() : "?") + " / " + Ports + " 個", 0, -1.4, 0.3, answers && r.Reach > 3 ? Tone.Red : Tone.Green, 0, 3, "Reach");
            s.Text(Text("board.least"), 0, -1.8, 0.16, Tone.Faint, 0, 5.2);
        }

        private void Tls(Sketch s, FirewallResult r, bool answers)
        {
            s.Text(Text("board.browser"), -2.1, 1.65, 0.18, Tone.Sky, 0, 1.1); s.Text("Web", 2.1, 1.65, 0.18, Tone.Green); s.Text(Text(r.Middle ? "board.intruder" : "board.relay"), 0, 1.65, 0.18, r.Middle ? Tone.Red : Tone.Mark, 0, 2.2);
            s.Frame(-2.1, 1.2, 0.8, 0.5, Tone.Sky); s.Frame(0, 1.2, 0.8, 0.5, r.Middle ? Tone.Red : Tone.Mark); s.Frame(2.1, 1.2, 0.8, 0.5, Tone.Green);
            var tone = r.Tls == 0 ? Tone.Orange : Tone.Blue;
            if (r.Stopped && answers) { s.Line(-1.68, 1.2, -0.9, 1.2, tone, 0.04); s.Text("×", -0.75, 1.2, 0.3, Tone.Red); }
            else { s.Arrow(-1.68, 1.2, -0.44, 1.2, tone, 0.04); s.Arrow(0.42, 1.2, 1.66, 1.2, tone, 0.04); }
            s.Text(Text("board.seen"), 0, 0.65, 0.17, Tone.Faint, 0, 5.2);
            for (var i = 0; i < 6; i++)
            {
                double x = i % 2 == 0 ? -1.3 : 1.3, y = 0.25 - 0.45 * (i / 2);
                var seen = r.Seen(i);
                s.Cell(Text("item." + i) + "：" + (!answers ? "?" : Text(r.Stopped && i > 3 ? "word.notsent" : seen ? "word.visible" : "word.hidden")), x, y, 2.55, 0.42, answers && seen && i > 3 ? Tone.Red : Tone.Cell, 0.17, answers && seen && i > 3 ? Tone.Cell : answers && !seen ? Tone.Green : Tone.Ink);
            }
            s.Text(!answers ? "?" : ResultText(r).Split('\n')[0], 0, -1.4, 0.21, answers && r.ContentSeen ? Tone.Red : Tone.Green, 0, 5.2); s.Text(Text("board.name"), 0, -1.8, 0.14, Tone.Faint, 0, 5.2);
        }

        protected override string Keys => @"word.allow word.deny word.visible word.hidden word.notsent row.none row.hit:n,x row.right row.toowide row.blocked step.hidden:n step.out step.noout step.forget step.remember step.nothing step.reply step.noreply step.other step.zone:n step.nozone step.reach:n,m
            step.tls0 step.tls1 step.tls2 step.middle0 step.middle1 step.middle2 step.meta result.rules:n,x result.unasked result.reply result.noreply result.reach:n result.stopped result.seen result.safe
            board.rules board.last board.hidden board.wanted board.result board.inside board.outside board.wall board.nosend board.memory board.nomemory board.empty board.breach board.least board.browser board.intruder board.relay board.seen board.name item.0 item.1 item.2 item.3 item.4 item.5
            choice.up choice.same choice.down choice.pass choice.stop choice.seen choice.unseen fact.allowed:n fact.reach:n answer.row:n,x answer.none packet:a,b show.0 show.1 show.2 hide.0 hide.1 hide.2 hide.3 hide.4";

        private static FirewallResult R(object r) => (FirewallResult)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string Allowed(double x) => Fill("fact.allowed", "n", Num.Plain(x));
                string Reach(double x) => Fill("fact.reach", "n", Num.Plain(x));
                string Pass(object r) => R(r).ReplyPasses ? "pass" : "stop";
                string Seen(object r) => R(r).ContentSeen ? "seen" : "unseen";
                return new[]
                {
                    new Change("swap", v => With(v, "r1", v["r3"], "r3", v["r1"]), r => R(r).AllowedCount, Allowed, v => v["mode"] == 0 && v["r1"] != v["r3"], Moves, (a, b) => Move(R(a).AllowedCount, R(b).AllowedCount)),
                    new Change("bottom", v => With(v, "r5", v["r5"] == 5 ? 0 : 5), r => R(r).AllowedCount, Allowed, Mode(0), Moves, (a, b) => Move(R(a).AllowedCount, R(b).AllowedCount)),
                    new Change("remember", v => With(v, "asked", 1, "state", 1 - v["state"]), r => 0, _ => Text("board.wall"), Mode(1), new[] { "pass", "stop" }, (a, b) => Pass(b)),
                    new Change("unasked", v => With(v, "asked", 0, "state", 1), r => 0, _ => Text("board.wall"), v => v["mode"] == 1 && v["asked"] == 1, new[] { "pass", "stop" }, (a, b) => Pass(b)),
                    new Change("move", v => With(v, "place", 1 - v["place"]), r => R(r).Reach, Reach, v => v["mode"] == 2 && v["open"] < Ports, Moves, (a, b) => Move(R(a).Reach, R(b).Reach)),
                    new Change("cert", v => With(v, "middle", 1, "tls", v["tls"] == 1 ? 2 : 1), r => 0, _ => Text("board.intruder"), Mode(3), new[] { "seen", "unseen" }, (a, b) => Seen(b)),
                    new Change("plain", v => With(v, "middle", 0, "tls", v["tls"] == 0 ? 1 : 0), r => 0, _ => Text("board.relay"), Mode(3), new[] { "seen", "unseen" }, (a, b) => Seen(b)),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("first", "rules,p", "last,other,default"), ("back", "a,b", "port,service,fresh"), ("reach", "m,k,a", "all,left,plus"), ("visible", "", "hidden"), ("handshake", "d", "one,three,half"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "first":
                {
                    // 4 行の表と 1 つの通信。上から見て最初に合う行を答える
                    FirewallRule[] t; Traffic p; int hit, last;
                    do
                    {
                        t = Enumerable.Range(0, 4).Select(_ => new FirewallRule(rng.Next(0, 4) == 0 ? (Zone?)null : (Zone)rng.Next(0, 3), rng.Next(0, 4) == 0 ? (Zone?)null : (Zone)rng.Next(0, 3), rng.Next(0, 3) == 0 ? (int?)null : Pick(rng, 22, 53, 443), rng.Next(0, 2) == 0)).ToArray();
                        p = new Traffic((Zone)rng.Next(0, 3), (Zone)rng.Next(0, 3), Pick(rng, 22, 53, 443));
                        hit = FirewallRule.First(t, p); last = System.Array.FindLastIndex(t, x => x.Matches(p));
                    } while (p.From == p.To || t.Any(x => x.From != null && x.From == x.To) || t.Select(RuleText).Distinct().Count() < 4 || (seed % 4 != 0 && hit == last) || (seed % 4 == 0 && hit >= 0));
                    string Row(int i) => Fill("answer.row", "n", (i + 1).ToString(), "x", Verdict(t[i].Allow));
                    var wrong = new List<(string, string)>();
                    if (hit >= 0) { wrong.Add(("last", Row(last))); wrong.Add(("default", Text("answer.none"))); }
                    var miss = Enumerable.Range(0, 4).Where(i => !t[i].Matches(p)).Take(hit >= 0 ? 1 : 3).ToArray();
                    for (var i = 0; i < miss.Length; i++) wrong.Add(("other~" + i, Row(miss[i])));
                    return TextQuestion(kind, seed, rng, Fill("exercise.first.prompt", "rules", string.Join("\n", t.Select((x, i) => (i + 1) + "：" + RuleText(x))), "p", TrafficText(p)), null, hit < 0 ? Text("answer.none") : Row(hit), wrong,
                        t.Select((x, i) => (i + 1) + "：" + (x.Matches(p) ? "○" : "×")));
                }
                case "back":
                {
                    int a = rng.Next(49152, 65000), b = Pick(rng, 443, 80, 53);
                    string P(int x, int y) => Fill("packet", "a", x.ToString(), "b", y.ToString());
                    return TextQuestion(kind, seed, rng, Fill("exercise.back.prompt", "a", a.ToString(), "b", b.ToString()), null, P(b, a), new[] { ("port", P(b, a + rng.Next(1, 9))), ("service", P(b + 1, a)), ("fresh", P(a, b)) }, new[] { a + " → " + b + " ⇔ " + b + " → " + a });
                }
                case "reach":
                {
                    int m = rng.Next(2, 7), k = rng.Next(2, 7), a = rng.Next(1, 4);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.reach.prompt", "m", m.ToString(), "k", k.ToString(), "a", a.ToString()), null, m * k - a, x => Num.Plain(x) + " 個", new[] { ("all", (double)m * k), ("left", a), ("plus", (double)m * k + a) }, new[] { m + " × " + k + " = " + m * k, m * k + " − " + a + " = " + (m * k - a) });
                }
                case "visible":
                {
                    var see = rng.Next(0, 3);
                    var hide = new[] { "hide.0", "hide.1", "hide.2", "hide.3", "hide.4" }; rng.Shuffle(hide);
                    return TextQuestion(kind, seed, rng, Text("exercise.visible.prompt"), null, Text("show." + see), hide.Take(3).Select((x, i) => ("hidden~" + i, Text(x))), new[] { Text("exercise.visible.hint3") });
                }
                default:
                {
                    var d = rng.Next(1, 31) * 4;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.handshake.prompt", "d", d.ToString()), null, 2 * d, x => Num.Plain(x) + " ミリ秒", new[] { ("one", (double)d), ("three", 3.0 * d), ("half", d / 2.0) }, new[] { d + " × 2 = " + 2 * d });
                }
            }
        }
    }

    /// <summary>「ネットワーク防御と通信の保護」の計算結果。</summary>
    public sealed class FirewallResult
    {
        public FirewallResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"]; Table = Enumerable.Range(1, 5).Select(i => FirewallLesson.Rules[v["r" + i]]).ToArray();
            AllowedCount = FirewallLesson.Tests.Count(t => FirewallRule.Allowed(Table, t.traffic)); RightCount = FirewallLesson.Tests.Count(t => FirewallRule.Allowed(Table, t.traffic) == t.wanted);
            Stateful = v["state"] == 1; Asked = v["asked"] == 1; InDmz = v["place"] == 0; Open = v["open"]; Tls = v["tls"]; Middle = v["middle"] == 1;
        }

        public int Mode { get; }
        public IReadOnlyList<FirewallRule> Table { get; }
        public int AllowedCount { get; }
        public int RightCount { get; }
        public bool Stateful { get; }
        public bool Asked { get; }
        /// <summary>内から始めた通信の返事が、中へ入れるか。</summary>
        public bool ReplyPasses => Stateful && Asked;
        public bool InDmz { get; }
        public int Open { get; }
        /// <summary>Web サーバが乗っ取られたときに届く、内部の接続口の数。</summary>
        public int Reach => InDmz ? Open : FirewallLesson.Ports;
        /// <summary>0 なし、1 TLS（証明書を確かめる）、2 TLS（確かめない）。</summary>
        public int Tls { get; }
        public bool Middle { get; }
        /// <summary>途中の人の証明書が確かめられず、つながない。</summary>
        public bool Stopped => Middle && Tls == 1;
        /// <summary>途中から本文が見えるか。</summary>
        public bool ContentSeen => Tls == 0 || Tls == 2 && Middle;
        /// <summary>途中から見えるか（0 宛先の番地、1 ポート、2 大きさと時刻、3 サーバの名前、4 ページの場所、5 本文）。</summary>
        public bool Seen(int item) => item <= 3 || ContentSeen;
    }
}
