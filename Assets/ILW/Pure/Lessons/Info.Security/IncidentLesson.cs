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
    /// <summary>「インシデント対応とログ分析」。架空のログ・封じ込めの早さ・控えの計画。設計：docs/S8_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class IncidentLesson : SketchLesson
    {
        public const string IdText = "info.security.incident";
        public const int Machines = 60;
        private const string Teacher = "PC-T01", Strange = "EXT-99";

        /// <summary>架空の学校の 12 行のログ。</summary>
        public static readonly IReadOnlyList<LogLine> Log = new[]
        {
            new LogLine("09:00:12", "sato", Teacher, "ログイン", true), new LogLine("09:05:40", "sato", Teacher, "教材を見る", true), new LogLine("09:10:05", "tanaka", "PC-L02", "ログイン", true), new LogLine("09:18:10", "suzuki", "PC-L05", "ログイン", false),
            new LogLine("09:18:45", "suzuki", "PC-L05", "ログイン", false), new LogLine("09:20:00", "kato", "PC-A03", "ログイン", true), new LogLine("09:22:01", "sato", Strange, "ログイン", false), new LogLine("09:22:04", "sato", Strange, "ログイン", false),
            new LogLine("09:22:07", "sato", Strange, "ログイン", false), new LogLine("09:22:10", "sato", Strange, "ログイン", true), new LogLine("09:22:20", "tanaka", "PC-L02", "課題を出す", true), new LogLine("09:22:35", "sato", Strange, "名簿を取り出す", true),
        };
        public static readonly string[] Users = { null, "sato", "tanaka", "suzuki", "kato" };

        public IncidentLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 4), LabField.Option("user", "filter", 5), LabField.Option("device", "filter", 3), LabField.Option("result", "filter", 3),
            Hours("detect", 0, 12), Hours("contain", 0, 12), new LabField("speed", "input", 1, 10, x => "1 時間に " + x + " 台"), Hours("interval", 1, 48), Hours("restore", 1, 24), Hours("rpo", 1, 48), Hours("rto", 1, 48),
            new LabField("copies", "input", 1, 4, x => x + " つ"), new LabField("media", "input", 1, 3, x => x + " 種類"), LabField.Option("away", "input", 2), LabField.Option("offline", "input", 2), LabField.Option("event", "input", 3),
        }) { }

        private static LabField Hours(string id, int min, int max) => new LabField(id, "input", min, max, x => x + " 時間") { BigStep = 6 };

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            switch (v["mode"])
            {
                case 0: return f == "user" || f == "device" || f == "result";
                case 1: return f == "detect" || f == "contain" || f == "speed";
                case 2: return f == "interval" || f == "restore" || f == "rpo" || f == "rto";
                default: return f == "copies" || f == "media" || f == "event" || (f == "away" || f == "offline") && v["copies"] > 1;
            }
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "user", 0, "device", 0, "result", 0, "detect", 2, "contain", 1, "speed", 4, "interval", 24, "restore", 4, "rpo", 12, "rto", 6, "copies", 3, "media", 2, "away", 1, "offline", 1, "event", 2);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("all", Base), new LabPreset("failures", With(Base, "result", 1)), new LabPreset("stranger", With(Base, "user", 1, "device", 2)), new LabPreset("early", With(Base, "mode", 1)), new LabPreset("late", With(Base, "mode", 1, "contain", 5)),
            new LabPreset("sparse", With(Base, "mode", 2)), new LabPreset("copies", With(Base, "mode", 3)), new LabPreset("connected", With(Base, "mode", 3, "offline", 0)),
        };

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new IncidentResult(v);
            var steps = new List<CalculationStep>();
            string S(int x) => x.ToString();
            switch (r.Mode)
            {
                case 0:
                    steps.Add(Step("left", "n", S(r.Lines.Count), "m", S(Log.Count)));
                    foreach (var g in r.Lines.GroupBy(l => l.Device)) steps.Add(new CalculationStep(g.Key, Fill("device.count", "a", S(g.Count(l => l.Success)), "b", S(g.Count(l => !l.Success)))));
                    var found = LogLine.Suspicious(r.Lines, 3); steps.Add(found.Count > 0 ? Step("suspicious", "x", string.Join("、", found)) : Step("nothing"));
                    break;
                case 1:
                    steps.Add(Step("hours", "d", S(v["detect"]), "c", S(v["contain"]), "t", S(r.Hours))); steps.Add(Step("spread", "r", S(r.Speed), "t", S(r.Hours), "x", S(r.Affected), "p", Num.Percent(r.Affected / (double)Machines))); steps.Add(Step("evidence"));
                    break;
                case 2:
                    steps.Add(Step(r.Plan.MeetsPoint ? "pointok" : "pointbad", "b", S(r.Plan.Interval), "r", S(r.Plan.Rpo))); steps.Add(Step(r.Plan.MeetsTime ? "timeok" : "timebad", "b", S(r.Plan.Restore), "r", S(r.Plan.Rto)));
                    break;
                default:
                    steps.Add(Step("rule", "a", Mark(r.Copies.Copies >= 3), "b", Mark(r.Copies.Media >= 2), "c", Mark(r.Copies.Away >= 1))); steps.Add(Step("event" + v["event"])); steps.Add(Step(r.Left > 0 ? "survive" : "lost", "n", S(r.Left)));
                    break;
            }
            return (r, steps);
        }

        private static string Mark(bool ok) => ok ? "○" : "×";

        public override string ResultText(object result)
        {
            var r = (IncidentResult)result;
            switch (r.Mode)
            {
                case 0: return Fill("result.log", "n", r.Lines.Count.ToString(), "d", r.Lines.Select(l => l.Device).Distinct().Count().ToString());
                case 1: return Fill("result.spread", "x", r.Affected.ToString(), "p", Num.Percent(r.Affected / (double)Machines));
                case 2: return Text(r.Plan.MeetsPoint && r.Plan.MeetsTime ? "result.both" : r.Plan.MeetsPoint ? "result.slow" : r.Plan.MeetsTime ? "result.old" : "result.neither");
                default: return Fill(r.Left > 0 ? "result.survive" : "result.lost", "n", r.Left.ToString());
            }
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (IncidentResult)result;
            if (r.Mode != 1) return new PlotData[0];
            return new[] { Plot("spread", 0, 24, new[] { 0.0, Machines }, new[] { new PlotSeries(Text("plot.spread.line"), Enumerable.Range(0, 25).Select(t => ((double)t, (double)Spread.Affected(Machines, r.Speed, t)))) }, new PlotMarker(r.Hours, r.Affected, Now)) };
        }

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (IncidentResult)result;
            switch (r.Mode)
            {
                case 0: Table(s, r, answers); break;
                case 1: Machines60(s, r, answers); break;
                case 2: Timeline(s, r, answers); break;
                default: Copies(s, r, answers); break;
            }
        }

        private void Table(Sketch s, IncidentResult r, bool answers)
        {
            var widths = new[] { 1.05, 0.95, 1.05, 1.5, 0.75 };
            var x = -2.65;
            foreach (var (key, w) in new[] { "board.time", "board.user", "board.device", "board.what", "board.result" }.Zip(widths, (k, w) => (k, w))) { s.Text(Text(key), x + w / 2, 1.8, 0.16, Tone.Faint, 0, w); x += w; }
            for (var i = 0; i < r.Lines.Count; i++)
            {
                var l = r.Lines[i]; var y = 1.52 - 0.27 * i; x = -2.65;
                var cells = new[] { l.Time, l.User, l.Device, l.What, l.Success ? "○" : "×" };
                for (var c = 0; c < 5; c++) { s.Cell(cells[c], x + widths[c] / 2, y, widths[c], 0.26, Tone.Cell, 0.15, c == 4 ? l.Success ? Tone.Green : Tone.Red : answers && c == 2 && l.Device == Strange ? Tone.Mark : Tone.Ink); x += widths[c]; }
            }
            if (r.Lines.Count == 0) s.Text(Text("board.norow"), 0, 0.3, 0.2, Tone.Faint, 0, 5);
            var found = LogLine.Suspicious(r.Lines, 3);
            s.Text(!answers ? "?" : found.Count > 0 ? Fill("board.found", "x", string.Join("、", found)) : Text("board.notfound"), 0, -1.88, 0.18, answers && found.Count > 0 ? Tone.Red : Tone.Faint, 0, 5.2);
        }

        private void Machines60(Sketch s, IncidentResult r, bool answers)
        {
            for (var i = 0; i < 6; i++) { s.Cell(Text("phase." + i), -2.2 + 0.88 * i, 1.7, 0.86, 0.34, i == 1 ? Tone.Orange : i == 2 ? Tone.Blue : Tone.Cell, 0.14, i == 1 ? Tone.Cell : Tone.Ink); }
            for (var i = 0; i < Machines; i++) s.Box(-2.2 + 0.4 * (i % 12), 1.1 - 0.36 * (i / 12), 0.33, 0.27, answers && i < r.Affected ? Tone.Red : i == 0 ? Tone.Red : Tone.Cell);
            double k = 4.8 / 24;
            s.Line(-2.4, -1.0, 2.4, -1.0, Tone.Faint); s.Box(-2.4 + k * r.Detect / 2, -1.0, k * r.Detect, 0.2, Tone.Orange); s.Box(-2.4 + k * (r.Detect + r.Contain / 2.0), -1.0, k * r.Contain, 0.2, Tone.Blue);
            s.Text(Text("board.detect") + " " + r.Detect + " 時間", -2.4, -0.72, 0.16, Tone.Orange, -1, 2.3); s.Text(Text("board.contain") + " " + r.Contain + " 時間", 2.4, -0.72, 0.16, Tone.Sky, 1, 2.3);
            s.Text("0", -2.4, -1.25, 0.14, Tone.Faint); s.Text("24 時間", 2.4, -1.25, 0.14, Tone.Faint, 1, 0.9);
            s.Text((answers ? r.Affected.ToString() : "?") + " / " + Machines + " 台", 0, -1.65, 0.28, Tone.Red, 0, 4, "Affected");
        }

        private void Timeline(Sketch s, IncidentResult r, bool answers)
        {
            var p = r.Plan; double k = 4.6 / 96, now = 0;
            s.Line(-2.4, 0.9, 2.4, 0.9, Tone.Ink, 0.025); s.Line(now, 1.35, now, 0.55, Tone.Red, 0.04); s.Text(Text("board.trouble"), now, 1.5, 0.18, Tone.Red, 0, 1.6);
            // 一番悪い場合：次の控えを取る直前に起きる
            for (var t = p.Interval; t <= 48; t += p.Interval) s.Disc(now - k * t, 0.9, 0.07, Tone.Green);
            s.Box(now - k * p.Interval / 2, 0.68, k * p.Interval, 0.14, Tone.Orange); s.Text(Text("board.lost") + " " + p.Interval + " 時間", -1.3, 0.4, 0.17, Tone.Orange, 0, 2.4);
            s.Box(now + k * p.Restore / 2, 0.68, k * p.Restore, 0.14, Tone.Blue); s.Text(Text("board.stopped") + " " + p.Restore + " 時間", 1.3, 0.4, 0.17, Tone.Sky, 0, 2.4);
            s.Text(Text("board.dots"), -2.4, 1.2, 0.15, Tone.Green, -1, 1.7);
            void Goal(double y, string text, bool ok, int value, int goal) { s.Cell(text, -0.9, y, 3.3, 0.5, Tone.Cell, 0.17); s.Text(answers ? value + (ok ? " ≤ " : " ＞ ") + goal + "  " + Mark(ok) : "?", 1.7, y, 0.22, !answers ? Tone.Ink : ok ? Tone.Green : Tone.Red, 0, 1.7); }
            Goal(-0.2, Text("board.rpo"), p.MeetsPoint, p.Interval, p.Rpo); Goal(-0.8, Text("board.rto"), p.MeetsTime, p.Restore, p.Rto);
            s.Text(answers ? ResultText(r).Split('\n')[0] : "?", 0, -1.55, 0.21, answers && p.MeetsPoint && p.MeetsTime ? Tone.Green : Tone.Red, 0, 5.2);
        }

        private void Copies(Sketch s, IncidentResult r, bool answers)
        {
            var c = r.Copies;
            s.Text(Text("board.here"), -1.0, 1.75, 0.17, Tone.Faint, 0, 3); s.Frame(-1.0, 0.95, 3.1, 1.3, Tone.Faint); s.Text(Text("board.there"), 1.7, 1.75, 0.17, Tone.Faint, 0, 1.8); s.Frame(1.7, 0.95, 1.7, 1.3, Tone.Faint);
            var here = 0;
            for (var i = 0; i < c.Copies; i++)
            {
                // 最後の 1 つを、離れた場所・切り離した控えにする
                bool away = c.Away > 0 && i == c.Copies - 1, off = c.Offline > 0 && i == c.Copies - 1;
                var dead = r.Event == Disaster.DiskFailure ? i == 0 : r.Event == Disaster.Fire ? !away : !off;
                var x = away ? 1.7 : c.Copies - c.Away == 4 ? -2.15 + 0.77 * here++ : -2.0 + 1.0 * here++;
                s.Cell(Text(i == 0 ? "board.main" : "board.copy") + "\n" + Text("medium." + i % c.Media), x, 1.0, away ? 1.2 : c.Copies - c.Away == 4 ? 0.75 : 0.95, 0.8, answers && dead ? Tone.Red : i == 0 ? Tone.Blue : Tone.Green, 0.15, Tone.Cell);
                if (off) s.Text(Text("board.offline"), x, 0.45, 0.14, Tone.Mark, 0, 1.5);
            }
            s.Text(Text("option.event." + (int)r.Event), 0, 0.02, 0.21, Tone.Red, 0, 5);
            var checks = new[] { ("board.three", c.Copies >= 3), ("board.two", c.Media >= 2), ("board.one", c.Away >= 1) };
            for (var i = 0; i < 3; i++) { s.Cell(Text(checks[i].Item1), -1.75 + 1.75 * i, -0.45, 1.7, 0.4, Tone.Cell, 0.16); s.Text(Mark(checks[i].Item2), -1.75 + 1.75 * i, -0.82, 0.2, checks[i].Item2 ? Tone.Green : Tone.Red); }
            s.Text(answers ? ResultText(r).Split('\n')[0] : "?", 0, -1.4, 0.23, answers && r.Left == 0 ? Tone.Red : Tone.Green, 0, 5.2); s.Text(Text("board.also"), 0, -1.8, 0.15, Tone.Faint, 0, 5.2);
        }

        protected override string Keys => @"step.left:n,m step.suspicious:x step.nothing device.count:a,b step.hours:d,c,t step.spread:r,t,x,p step.evidence step.pointok:b,r step.pointbad:b,r step.timeok:b,r step.timebad:b,r step.rule:a,b,c step.event0 step.event1 step.event2 step.survive:n step.lost:n
            result.log:n,d result.spread:x,p result.both result.slow result.old result.neither result.survive:n result.lost:n plot.now.mark plot.spread plot.spread.line
            board.time board.user board.device board.what board.result board.norow board.found:x board.notfound phase.0 phase.1 phase.2 phase.3 phase.4 phase.5 board.detect board.contain board.trouble board.lost board.stopped board.dots board.rpo board.rto board.here board.there board.main board.copy board.offline board.three board.two board.one board.also
            medium.0 medium.1 medium.2 option.event.0 option.event.1 option.event.2 choice.up choice.same choice.down choice.meet choice.miss choice.remain choice.none choice.contain choice.eradicate choice.recover choice.lesson fact.rows:n fact.machines:n fact.copies:n line:t,d,r word.ok word.ng "
            + string.Join(" ", Enumerable.Range(0, 8).Select(i => "case." + i));

        private static IncidentResult R(object r) => (IncidentResult)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string Machine(double x) => Fill("fact.machines", "n", Num.Plain(x));
                string Point(object r) => R(r).Plan.MeetsPoint ? "meet" : "miss";
                string Time(object r) => R(r).Plan.MeetsTime ? "meet" : "miss";
                string Remain(object r) => R(r).Left > 0 ? "remain" : "none";
                return new[]
                {
                    new Change("fail", v => With(v, "result", v["result"] == 1 ? 0 : 1), r => R(r).Lines.Count, x => Fill("fact.rows", "n", Num.Plain(x)), Mode(0), Moves, (a, b) => Move(R(a).Lines.Count, R(b).Lines.Count)),
                    new Change("sooner", v => With(v, "contain", v["contain"] > 1 ? 1 : 6), r => R(r).Affected, Machine, Mode(1), Moves, (a, b) => Move(R(a).Affected, R(b).Affected)),
                    new Change("notice", v => With(v, "detect", v["detect"] + 2), r => R(r).Affected, Machine, v => v["mode"] == 1 && v["detect"] <= 10, Moves, (a, b) => Move(R(a).Affected, R(b).Affected)),
                    new Change("often", v => With(v, "interval", v["interval"] > 6 ? 6 : 24), r => R(r).Plan.Interval, x => Num.Plain(x) + " 時間", Mode(2), new[] { "meet", "miss" }, (a, b) => Point(b)),
                    new Change("restore", v => With(v, "restore", v["restore"] > 8 ? 4 : 10), r => R(r).Plan.Restore, x => Num.Plain(x) + " 時間", Mode(2), new[] { "meet", "miss" }, (a, b) => Time(b)),
                    new Change("connect", v => With(v, "event", 2, "offline", 1 - v["offline"]), r => R(r).Left, x => Fill("fact.copies", "n", Num.Plain(x)), v => v["mode"] == 3 && v["copies"] > 1, new[] { "remain", "none" }, (a, b) => Remain(b)),
                    new Change("fire", v => With(v, "event", 1, "away", 1 - v["away"]), r => R(r).Left, x => Fill("fact.copies", "n", Num.Plain(x)), v => v["mode"] == 3 && v["copies"] > 1, new[] { "remain", "none" }, (a, b) => Remain(b)),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("log", "log", "few,success,nosuccess"), ("clock", "a,k,b", "plus,ignore,twice"), ("spread", "r,d,c,all", "contain,noone,late"), ("loss", "b,t,s", "next,all,restore"), ("phase", "case", "wrong"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "log":
                {
                    // 3 台のうち 1 台だけが、3 回続けて失敗した後に成功する
                    var names = new[] { "PC-A", "PC-B", "PC-C", "PC-D" }; rng.Shuffle(names);
                    var runs = new List<List<bool>> { new List<bool> { false, false, false, true }, new List<bool> { false, false, true }, new List<bool> { true, true }, new List<bool> { false, false, false, false } };
                    var lines = new List<(int device, bool ok)>();
                    while (runs.Any(q => q.Count > 0)) { var d = rng.Next(0, 4); if (runs[d].Count == 0) continue; lines.Add((d, runs[d][0])); runs[d].RemoveAt(0); }
                    var minute = 0;
                    var text = string.Join("\n", lines.Select(l => Fill("line", "t", "10:" + (minute += rng.Next(1, 5)).ToString("00"), "d", names[l.device], "r", Text(l.ok ? "word.ok" : "word.ng"))));
                    return TextQuestion(kind, seed, rng, Fill("exercise.log.prompt", "log", text), null, names[0], new[] { ("few", names[1]), ("success", names[2]), ("nosuccess", names[3]) }, new[] { names[0] + "：× × × ○" });
                }
                case "clock":
                {
                    int a = 9 * 60 + rng.Next(20, 40), k = rng.Next(2, 9), b = a - k + rng.Next(1, 9);
                    while (b == a || b - (a - k) == k) b++;
                    string T(int m) => m / 60 + ":" + (m % 60).ToString("00");
                    var right = b - (a - k);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.clock.prompt", "a", T(a), "k", k.ToString(), "b", T(b)), null, right, x => Num.Plain(x) + " 分後", new[] { ("plus", (double)System.Math.Abs(b - a - k)), ("ignore", System.Math.Abs(b - a)), ("twice", right + k) }, new[] { T(a) + " − " + k + " 分 = " + T(a - k), T(a - k) + " → " + T(b) + "：" + right + " 分" });
                }
                case "spread":
                {
                    int r = rng.Next(2, 8), d = rng.Next(1, 7), c = rng.Next(1, 7), all = 100;
                    while (c == d) c = rng.Next(1, 7);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.spread.prompt", "r", r.ToString(), "d", d.ToString(), "c", c.ToString(), "all", all.ToString()), null, Spread.Affected(all, r, d + c), x => Num.Plain(x) + " 台", new[] { ("contain", 1.0 + r * c), ("noone", (double)r * (d + c)), ("late", 1.0 + r * d) }, new[] { "1 + " + r + " × (" + d + " + " + c + ") = " + (1 + r * (d + c)) });
                }
                case "loss":
                {
                    int b = Pick(rng, 4, 6, 8, 12), n = rng.Next(1, 24 / b), x = rng.Next(1, b), t = n * b + x, s = rng.Next(1, 7);
                    while (s == x || s == b - x) s++;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.loss.prompt", "b", b.ToString(), "t", t.ToString(), "s", s.ToString()), null, x, y => Num.Plain(y) + " 時間ぶん", new[] { ("next", (double)b - x), ("all", b), ("restore", x + s) }, new[] { n * b + " 時 → " + t + " 時：" + x + " 時間" });
                }
                default:
                {
                    var ids = new[] { "contain", "eradicate", "recover", "lesson" };
                    var k = rng.Next(0, 8);
                    return ChoiceQuestion(kind, seed, Fill("exercise.phase.prompt", "case", Text("case." + k)), null, ids, ids[k / 2], new[] { Text("exercise.phase.hint2") }, ids.Where(x => x != ids[k / 2]).ToDictionary(x => x, x => "wrong"));
                }
            }
        }
    }

    /// <summary>「インシデント対応とログ分析」の計算結果。</summary>
    public sealed class IncidentResult
    {
        public IncidentResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"];
            Lines = IncidentLesson.Log.Where(l => (v["user"] == 0 || l.User == IncidentLesson.Users[v["user"]]) && (v["device"] == 0 || l.Device.StartsWith("PC-", System.StringComparison.Ordinal) == (v["device"] == 1)) && (v["result"] == 0 || l.Success == (v["result"] == 2))).ToArray();
            Detect = v["detect"]; Contain = v["contain"]; Speed = v["speed"]; Affected = Spread.Affected(IncidentLesson.Machines, Speed, Hours);
            Plan = new RecoveryPlan(v["interval"], v["restore"], v["rpo"], v["rto"]); Copies = new CopyPlan(v["copies"], v["media"], v["away"], v["offline"]); Event = (Disaster)v["event"]; Left = Copies.Left(Event);
        }

        public int Mode { get; }
        public IReadOnlyList<LogLine> Lines { get; }
        public int Detect { get; }
        public int Contain { get; }
        public int Hours => Detect + Contain;
        public int Speed { get; }
        public int Affected { get; }
        public RecoveryPlan Plan { get; }
        public CopyPlan Copies { get; }
        public Disaster Event { get; }
        public int Left { get; }
    }
}
