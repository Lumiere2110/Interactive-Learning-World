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
    /// <summary>「認証とアクセス制御」。パスワードの組合せ・ソルト・役割と権限・多要素認証。設計：docs/S8_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class AccessLesson : SketchLesson
    {
        public const string IdText = "info.security.access";
        public static readonly int[] Characters = { 10, 26, 36, 62, 94 };
        /// <summary>要素の種類（0 知識、1 所持、2 生体）。</summary>
        public static readonly int[] KindOf = { 0, 0, 1, 1, 2, 2 };
        /// <summary>生徒・先生・管理者（資源は 0 教材、1 提出物、2 成績、3 設定）。</summary>
        public static readonly int[] Roles = { Permissions.Read(0, 1, 2) | Permissions.Write(1), Permissions.Read(0, 1, 2) | Permissions.Write(0, 1, 2), Permissions.Read(0, 1, 2, 3) | Permissions.Write(0, 1, 2, 3) };
        /// <summary>課題を出す・成績を付ける・設定を直す。</summary>
        public static readonly int[] Duties = { Permissions.Read(0, 1, 2) | Permissions.Write(1), Permissions.Read(0, 1, 2) | Permissions.Write(2), Permissions.Read(3) | Permissions.Write(3) };

        public AccessLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 4), LabField.Option("chars", "input", 5), new LabField("length", "input", 4, 16, x => x + " 文字") { BigStep = 4 }, new LabField("speed", "input", 3, 12, x => "10^" + x + " 回/秒") { BigStep = 3 },
            LabField.Option("same", "input", 3), LabField.Option("salt", "input", 2), LabField.Option("role", "input", 4), LabField.Option("duty", "input", 3),
            LabField.Bits("grant", "grant", 8, 2, _ => 8, (i, on, _) => new[] { "教材", "提出物", "成績", "設定" }[i / 2] + (i % 2 == 0 ? "を読む" : "を書く") + "\n" + (on ? "○" : "×")),
            LabField.Bits("factors", "input", 6, 2, _ => 6, (i, on, _) => new[] { "パスワード", "暗証番号", "認証アプリ", "IC カード", "指紋", "顔" }[i] + "\n" + (on ? "○" : "×")),
        }) { }

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            switch (v["mode"]) { case 0: return f == "chars" || f == "length" || f == "speed"; case 1: return f == "same" || f == "salt"; case 2: return f == "role" || f == "duty" || f == "grant" && v["role"] == 3; default: return f == "factors"; }
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "chars", 3, "length", 8, "speed", 6, "same", 1, "salt", 0, "role", 1, "duty", 0, "grant", 0b00001101, "factors", 0b000011);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("mixed", Base), new LabPreset("long", With(Base, "chars", 1, "length", 12)), new LabPreset("fast", With(Base, "speed", 11)), new LabPreset("nosalt", With(Base, "mode", 1)), new LabPreset("salted", With(Base, "mode", 1, "salt", 1)),
            new LabPreset("role", With(Base, "mode", 2)), new LabPreset("least", With(Base, "mode", 2, "role", 0)), new LabPreset("factor", With(Base, "mode", 3)),
        };

        /// <summary>時間。大きさに合わせて単位を選ぶ。</summary>
        public static string Time(double s)
        {
            if (s < 60) return Num.Sig(s, 3) + " 秒";
            if (s < 3600) return Num.Sig(s / 60, 3) + " 分";
            if (s < 86400) return Num.Sig(s / 3600, 3) + " 時間";
            return s < 86400 * 365.0 ? Num.Sig(s / 86400, 3) + " 日" : s < 86400 * 365e4 ? Num.Sig(s / 86400 / 365, 3) + " 年" : s < 86400 * 365e8 ? Num.Sig(s / 86400 / 365e4, 3) + " 万年" : Num.Sig(s / 86400 / 365, 3) + " 年";
        }

        private static string Count(double n) => n < 1e7 ? Num.Whole(n) : Num.Sig(n, 4);

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new AccessResult(v);
            var steps = new List<CalculationStep>();
            switch (r.Mode)
            {
                case 0:
                    steps.Add(Step("count", "c", r.Characters.ToString(), "l", r.Length.ToString(), "n", Count(r.Combinations)));
                    steps.Add(Step("average", "n", Count(r.Combinations), "r", "10^" + v["speed"], "t", Time(r.Seconds)));
                    steps.Add(Step("onemore", "c", r.Characters.ToString(), "t", Time(r.Seconds * r.Characters)));
                    break;
                case 1:
                    steps.Add(Step(r.Salted ? "salted" : "unsalted")); steps.Add(Step("stored", "n", r.Stored.Distinct().Count().ToString())); steps.Add(Step(r.Salted ? "separate" : "together"));
                    break;
                case 2:
                    steps.Add(Step("have", "n", Permissions.Count(r.Role).ToString())); steps.Add(Step("need", "n", Permissions.Count(r.Duty).ToString()));
                    steps.Add(Step("extra", "x", Permissions.Extra(r.Role, r.Duty).ToString(), "y", Permissions.Missing(r.Role, r.Duty).ToString()));
                    break;
                default:
                    steps.Add(Step("kinds", "a", Used(r, 0), "b", Used(r, 1), "c", Used(r, 2))); steps.Add(Step(r.FactorKinds >= 2 ? "multi" : "single", "n", r.FactorKinds.ToString()));
                    break;
            }
            return (r, steps);
        }

        private string Used(AccessResult r, int kind) { var x = Enumerable.Range(0, 6).Where(i => KindOf[i] == kind && (r.Factors >> i & 1) == 1).Select(i => Text("factor." + i)).ToArray(); return x.Length == 0 ? "−" : string.Join("、", x); }

        public override string ResultText(object result)
        {
            var r = (AccessResult)result;
            int extra = Permissions.Extra(r.Role, r.Duty), missing = Permissions.Missing(r.Role, r.Duty);
            switch (r.Mode)
            {
                case 0: return Fill("result.time", "n", Count(r.Combinations), "t", Time(r.Seconds));
                case 1: return Fill(r.Salted ? "result.salted" : "result.unsalted", "n", r.Stored.Distinct().Count().ToString());
                case 2: return Fill(missing > 0 ? "result.lacking" : extra > 0 ? "result.extra" : "result.least", "x", extra.ToString(), "y", missing.ToString());
                default: return Fill(r.FactorKinds >= 2 ? "result.multi" : "result.single", "n", r.FactorKinds.ToString());
            }
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (AccessResult)result;
            if (r.Mode != 0) return new PlotData[0];
            double Y(int c, int l) => System.Math.Log10(PasswordSearch.AverageSeconds(c, l, r.Speed));
            PlotSeries S(int c, string key) => new PlotSeries(Text("plot.length." + key), Enumerable.Range(4, 13).Select(l => ((double)l, Y(c, l))));
            return new[] { Plot("length", 4, 16, new[] { Y(10, 4), Y(94, 16) }, new[] { S(r.Characters, "now"), S(10, "digits"), S(94, "all") }, new PlotMarker(r.Length, Y(r.Characters, r.Length), Now)) };
        }

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (AccessResult)result;
            switch (r.Mode)
            {
                case 0: Password(s, r, answers); break;
                case 1: Salt(s, r, answers); break;
                case 2: Role(s, r, answers); break;
                default: Factors(s, r, answers); break;
            }
        }

        private void Password(Sketch s, AccessResult r, bool answers)
        {
            for (var i = 0; i < r.Length; i++) s.Cell("●", -0.31 * (r.Length - 1) / 2 + 0.31 * i, 1.35, 0.31, 0.4, Tone.Blue, 0.16);
            s.Text(Fill("board.chars", "c", r.Characters.ToString(), "l", r.Length.ToString()), 0, 1.8, 0.18, Tone.Faint, 0, 5);
            s.Text(r.Characters + "^" + r.Length + " = " + (answers ? Count(r.Combinations) : "?") + " 通り", 0, 0.85, 0.24, Tone.Ink, 0, 5);
            // 時間のものさし：1 秒の 1000 分の 1 から 1 兆年くらいまで
            const double left = -2.4, width = 4.8;
            double X(double sec) => left + width * System.Math.Max(0, System.Math.Min(1, (System.Math.Log10(sec) + 3) / 24));
            s.Line(left, -0.3, left + width, -0.3, Tone.Ink, 0.03);
            foreach (var (sec, key) in new[] { (1.0, "second"), (86400.0, "day"), (86400 * 365.0, "year"), (86400 * 365e4, "tenk"), (86400 * 365e8, "hundredm") }) { s.Line(X(sec), -0.22, X(sec), -0.38, Tone.Ink); s.Text(Text("board.time." + key), X(sec), -0.55, 0.15, Tone.Faint, 0, 0.75); }
            if (answers) { s.Disc(X(r.Seconds), -0.3, 0.1, Tone.Orange, "Now"); s.Line(X(r.Seconds), -0.2, X(r.Seconds), 0.2, Tone.Orange); }
            s.Text(Text("board.average") + " " + (answers ? Time(r.Seconds) : "?"), 0, 0.4, 0.24, Tone.Orange, 0, 5, "Time");
            s.Text(Text("board.random"), 0, -1.15, 0.17, Tone.Faint, 0, 5.2); s.Text(Text("board.reuse"), 0, -1.55, 0.17, Tone.Red, 0, 5.2);
        }

        private void Salt(Sketch s, AccessResult r, bool answers)
        {
            s.Text(Text("board.table"), 0, 1.75, 0.18, Tone.Faint, 0, 5.2);
            var tones = new[] { Tone.Blue, Tone.Orange, Tone.Green, Tone.Red };
            var widths = new[] { 1.0, 1.35, 2.4 };
            var x = -2.375;
            foreach (var (key, w) in new[] { "board.user", "board.salt", "board.stored" }.Zip(widths, (k, w) => (k, w))) { s.Text(Text(key), x + w / 2, 1.35, 0.17, Tone.Ink, 0, w); x += w; }
            for (var i = 0; i < 4; i++)
            {
                var y = 0.95 - 0.5 * i;
                var tone = tones[System.Array.IndexOf(r.Stored.Distinct().ToArray(), r.Stored[i])];
                s.Cell(Text("board.person") + " " + (i + 1), -1.875, y, 1.0, 0.5, Tone.Cell, 0.18); s.Cell(r.Salted ? r.Salts[i] : "−", -0.7, y, 1.35, 0.5, Tone.Cell, 0.18, Tone.Mark);
                s.Cell(answers ? r.Stored[i] : "?", 1.175, y, 2.4, 0.5, answers ? tone : Tone.Cell, 0.18, answers && (tone == Tone.Orange || tone == Tone.Green) ? Tone.Cell : Tone.Ink);
            }
            s.Text(Text("board.samepass." + r.Same), 0, -1.1, 0.17, Tone.Faint, 0, 5.2);
            s.Text(!answers ? "?" : Text(r.Stored.Distinct().Count() < 4 ? "board.leaks" : "board.hides"), 0, -1.55, 0.2, answers && r.Stored.Distinct().Count() < 4 ? Tone.Red : Tone.Green, 0, 5.2);
        }

        private void Role(Sketch s, AccessResult r, bool answers)
        {
            s.Text(Text("option.role." + r.RoleIndex) + " → " + Text("option.duty." + r.DutyIndex), 0, 1.75, 0.22, Tone.Orange, 0, 5.2);
            s.Text(Text("board.read"), 0.1, 1.35, 0.18, Tone.Faint); s.Text(Text("board.write"), 1.5, 1.35, 0.18, Tone.Faint);
            for (var i = 0; i < 8; i++)
            {
                double x = 0.1 + 1.4 * (i % 2), y = 0.95 - 0.5 * (i / 2);
                bool has = (r.Role >> i & 1) == 1, need = (r.Duty >> i & 1) == 1;
                if (i % 2 == 0) s.Text(Text("resource." + i / 2), -0.75, y, 0.2, Tone.Ink, 1, 1.8);
                s.Cell(has ? "○" : "×", x, y, 1.35, 0.46, answers && has && !need ? Tone.Orange : answers && !has && need ? Tone.Red : has ? Tone.Blue : Tone.Cell, 0.2, answers && has && !need ? Tone.Cell : Tone.Ink);
                if (need) s.Frame(x, y, 1.33, 0.44, Tone.Mark);
            }
            s.Text(Text("board.legend"), 0, -1.12, 0.16, Tone.Faint, 0, 5.2);
            s.Text(answers ? ResultText(r).Split('\n')[0] : "?", 0, -1.6, 0.21, Tone.Mark, 0, 5.2);
        }

        private void Factors(Sketch s, AccessResult r, bool answers)
        {
            for (var k = 0; k < 3; k++)
            {
                var x = -1.8 + 1.8 * k;
                var used = Enumerable.Range(0, 6).Any(i => KindOf[i] == k && (r.Factors >> i & 1) == 1);
                s.Text(Text("kind." + k), x, 1.65, 0.19, used ? Tone.Mark : Tone.Faint, 0, 1.75); s.Frame(x, 0.55, 1.65, 1.75, used ? Tone.Mark : Tone.Cell);
                for (var j = 0; j < 2; j++) { var on = (r.Factors >> (2 * k + j) & 1) == 1; s.Cell(Text("factor." + (2 * k + j)), x, 0.95 - 0.75 * j, 1.45, 0.58, on ? Tone.Blue : Tone.Cell, 0.19, on ? Tone.Ink : Tone.Faint); }
            }
            s.Text(Text("board.kindcount") + " " + (answers ? r.FactorKinds.ToString() : "?"), 0, -0.85, 0.24, Tone.Ink, 0, 5);
            s.Text(!answers ? "?" : ResultText(r).Split('\n')[0], 0, -1.4, 0.21, r.FactorKinds >= 2 ? Tone.Green : Tone.Red, 0, 5.2);
        }

        protected override string Keys => @"step.count:c,l,n step.average:n,r,t step.onemore:c,t step.salted step.unsalted step.stored:n step.separate step.together step.have:n step.need:n step.extra:x,y step.kinds:a,b,c step.multi:n step.single:n
            result.time:n,t result.salted:n result.unsalted:n result.lacking:x,y result.extra:x result.least result.multi:n result.single:n plot.now.mark plot.length plot.length.now plot.length.digits plot.length.all
            board.chars:c,l board.average board.random board.reuse board.time.second board.time.day board.time.year board.time.tenk board.time.hundredm board.table board.user board.salt board.stored board.person board.samepass.0 board.samepass.1 board.samepass.2 board.leaks board.hides board.read board.write board.legend board.kindcount
            option.role.0 option.role.1 option.role.2 option.role.3 option.duty.0 option.duty.1 option.duty.2 resource.0 resource.1 resource.2 resource.3 kind.0 kind.1 kind.2 factor.0 factor.1 factor.2 factor.3 factor.4 factor.5 permission.0 permission.1
            choice.up choice.same choice.down choice.one choice.two choice.three choice.authn choice.authz choice.salt choice.slow choice.kinds1 choice.kinds2 choice.kinds3 fact.time:t fact.stored:n fact.extra:x fact.kinds:n change.grant:p,a,b change.factors:p,a,b "
            + string.Join(" ", Enumerable.Range(0, 8).Select(i => "case." + i));

        protected override string ChangeText(string f, IReadOnlyDictionary<string, int> before, IReadOnlyDictionary<string, int> after)
        {
            if (f != "grant" && f != "factors") return base.ChangeText(f, before, after);
            var i = Enumerable.Range(0, 8).First(k => (before[f] >> k & 1) != (after[f] >> k & 1));
            return Fill("change." + f, "p", f == "grant" ? Permission(i) : Text("factor." + i), "a", (before[f] >> i & 1) == 1 ? "○" : "×", "b", (after[f] >> i & 1) == 1 ? "○" : "×");
        }

        private string Permission(int i) => Text("resource." + i / 2) + Text("permission." + i % 2);

        private static AccessResult R(object r) => (AccessResult)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string T(double x) => Fill("fact.time", "t", Time(x));
                double Extra(object r) => Permissions.Extra(R(r).Role, R(r).Duty);
                string K(object r) => R(r).FactorKinds == 1 ? "kinds1" : R(r).FactorKinds == 2 ? "kinds2" : "kinds3";
                return new[]
                {
                    new Change("longer", v => With(v, "length", v["length"] + 1), r => R(r).Seconds, T, v => v["mode"] == 0 && v["length"] < 16, Moves, (a, b) => Move(R(a).Seconds, R(b).Seconds)),
                    new Change("slower", v => With(v, "speed", v["speed"] - 3), r => R(r).Seconds, T, v => v["mode"] == 0 && v["speed"] >= 6, Moves, (a, b) => Move(R(a).Seconds, R(b).Seconds)),
                    new Change("trade", v => With(v, "chars", 1, "length", v["length"] + 4), r => R(r).Seconds, T, v => v["mode"] == 0 && v["chars"] >= 3 && v["length"] <= 8, Moves, (a, b) => Move(R(a).Seconds, R(b).Seconds)),
                    new Change("salt", v => With(v, "salt", 1 - v["salt"]), r => R(r).Stored.Distinct().Count(), x => Fill("fact.stored", "n", Num.Plain(x)), v => v["mode"] == 1 && v["same"] > 0, Moves, (a, b) => Move(R(a).Stored.Distinct().Count(), R(b).Stored.Distinct().Count())),
                    new Change("admin", v => With(v, "role", 2), Extra, x => Fill("fact.extra", "x", Num.Plain(x)), v => v["mode"] == 2 && v["role"] < 2, Moves, (a, b) => Move(Extra(a), Extra(b))),
                    new Change("duty", v => With(v, "duty", (v["duty"] + 1) % 3), Extra, x => Fill("fact.extra", "x", Num.Plain(x)), Mode(2), Moves, (a, b) => Move(Extra(a), Extra(b))),
                    new Change("add", v => With(v, "factors", v["factors"] ^ 4), r => R(r).FactorKinds, x => Fill("fact.kinds", "n", Num.Plain(x)), v => v["mode"] == 3 && R(ResultOf(With(v, "factors", v["factors"] ^ 4))).FactorKinds > 0, new[] { "kinds1", "kinds2", "kinds3" }, (a, b) => K(b)),
                    new Change("samekind", v => With(v, "factors", v["factors"] ^ 2), r => R(r).FactorKinds, x => Fill("fact.kinds", "n", Num.Plain(x)), v => v["mode"] == 3 && (v["factors"] & 1) == 1, new[] { "kinds1", "kinds2", "kinds3" }, (a, b) => K(b)),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("average", "c,l,r", "worst,times,product"), ("longer", "c,l,m", "linear,sum,one"), ("excess", "role,duty", "all,need,both"), ("factors", "list", "count,few,many"), ("concept", "case", "wrong"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "average":
                {
                    int c = Pick(rng, 10, 26, 36), l = rng.Next(4, 7), r = rng.Next(3, 5);
                    double n = PasswordSearch.Count(c, l), p = System.Math.Pow(10, r);
                    string S(double x) => Num.Sig(x, 4) + " 秒";
                    return ValueQuestion(kind, seed, rng, Fill("exercise.average.prompt", "c", c.ToString(), "l", l.ToString(), "r", Num.Whole(p)), null, n / 2 / p, S, new[] { ("worst", n / p), ("times", n / 2 * p), ("product", c * l / 2.0 / p) }, new[] { c + "^" + l + " = " + Num.Whole(n), Num.Whole(n) + " ÷ 2 ÷ " + Num.Whole(p) + " = " + S(n / 2 / p) });
                }
                case "longer":
                {
                    int c = Characters[rng.Next(0, 5)], l = rng.Next(4, 9), d = rng.Next(2, 4);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.longer.prompt", "c", c.ToString(), "l", l.ToString(), "m", (l + d).ToString()), null, System.Math.Pow(c, d), x => Num.Whole(System.Math.Round(x * 100) / 100) + " 倍", new[] { ("linear", (double)(c * d)), ("sum", c + (double)d), ("one", (double)c) }, new[] { c + "^" + (l + d) + " ÷ " + c + "^" + l + " = " + c + "^" + d + " = " + Num.Whole(System.Math.Pow(c, d)) });
                }
                case "excess":
                {
                    int role, duty, x, y;
                    do { role = rng.Next(1, 256); duty = rng.Next(1, 256); x = Permissions.Extra(role, duty); y = Permissions.Missing(role, duty); } while (x == 0 || Permissions.Count(role) > 5 || Permissions.Count(duty) > 4 || new[] { x, Permissions.Count(role), Permissions.Count(duty), x + y }.Distinct().Count() < 4);
                    string List(int set) => string.Join("、", Enumerable.Range(0, 8).Where(i => (set >> i & 1) == 1).Select(Permission));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.excess.prompt", "role", List(role), "duty", List(duty)), null, x, n => Num.Plain(n) + " 個", new[] { ("all", (double)Permissions.Count(role)), ("need", Permissions.Count(duty)), ("both", x + y) }, new[] { List(role & ~duty) });
                }
                case "factors":
                {
                    var set = 0;
                    while (Permissions.Count(set) < 2 || Permissions.Count(set) > 4) set = rng.Next(1, 64);
                    var n = Enumerable.Range(0, 6).Where(i => (set >> i & 1) == 1).Select(i => KindOf[i]).Distinct().Count();
                    var ids = new[] { "kinds1", "kinds2", "kinds3" };
                    return ChoiceQuestion(kind, seed, Fill("exercise.factors.prompt", "list", string.Join("と", Enumerable.Range(0, 6).Where(i => (set >> i & 1) == 1).Select(i => "「" + Text("factor." + i) + "」"))), null, ids, ids[n - 1], Enumerable.Range(0, 6).Where(i => (set >> i & 1) == 1).Select(i => Text("factor." + i) + "：" + Text("kind." + KindOf[i])),
                        Enumerable.Range(1, 3).Where(k => k != n).ToDictionary(k => ids[k - 1], k => k == Permissions.Count(set) ? "count" : k < n ? "few" : "many"));
                }
                default:
                {
                    var ids = new[] { "authn", "authz", "salt", "slow" };
                    var k = rng.Next(0, 8);
                    return ChoiceQuestion(kind, seed, Fill("exercise.concept.prompt", "case", Text("case." + k)), null, ids, ids[k / 2], new[] { Text("exercise.concept.hint3") }, ids.Where(x => x != ids[k / 2]).ToDictionary(x => x, x => "wrong"));
                }
            }
        }
    }

    /// <summary>「認証とアクセス制御」の計算結果。</summary>
    public sealed class AccessResult
    {
        public AccessResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"]; Characters = AccessLesson.Characters[v["chars"]]; Length = v["length"]; Speed = System.Math.Pow(10, v["speed"]);
            Combinations = PasswordSearch.Count(Characters, Length); Seconds = PasswordSearch.AverageSeconds(Characters, Length, Speed);
            Same = v["same"]; Salted = v["salt"] == 1;
            var words = Same == 0 ? new[] { "a", "b", "c", "d" } : Same == 1 ? new[] { "a", "b", "a", "c" } : new[] { "a", "a", "a", "a" };
            Salts = Enumerable.Range(0, 4).Select(i => Sha256.Hex(Sha256.Hash("salt-" + i)).Substring(0, 8)).ToArray();
            Stored = Enumerable.Range(0, 4).Select(i => Sha256.Hex(Sha256.Hash((Salted ? Salts[i] : "") + "password-" + words[i])).Substring(0, 12) + "…").ToArray();
            RoleIndex = v["role"]; DutyIndex = v["duty"]; Role = RoleIndex < 3 ? AccessLesson.Roles[RoleIndex] : v["grant"]; Duty = AccessLesson.Duties[DutyIndex];
            Factors = v["factors"]; FactorKinds = Enumerable.Range(0, 6).Where(i => (Factors >> i & 1) == 1).Select(i => AccessLesson.KindOf[i]).Distinct().Count();
        }

        public int Mode { get; }
        public int Characters { get; }
        public int Length { get; }
        public double Speed { get; }
        public double Combinations { get; }
        public double Seconds { get; }
        public int Same { get; }
        public bool Salted { get; }
        public IReadOnlyList<string> Salts { get; }
        public IReadOnlyList<string> Stored { get; }
        public int RoleIndex { get; }
        public int DutyIndex { get; }
        public int Role { get; }
        public int Duty { get; }
        public int Factors { get; }
        public int FactorKinds { get; }
    }
}
