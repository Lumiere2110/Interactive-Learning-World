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
    /// <summary>「Web アプリケーションの防御原理」。命令とデータの分離・エスケープ・要求の確認。設計：docs/S8_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class WebLesson : SketchLesson
    {
        public const string IdText = "info.security.web";
        /// <summary>架空の問い合わせに入れる文字（ふつう・名前に引用符・区切りの語を含む）。</summary>
        public static readonly string[] Inputs = { "タナカ", "オ'ハラ", "タナカ' または 名前 = 'サトウ" };
        public static readonly string[] Texts = { "3 < 5 & 7 > 2", "\"はい\" と言った", "<em>重要</em>" };

        public WebLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3), LabField.Option("input", "input", 3), LabField.Option("way", "input", 2), LabField.Option("text", "input", 3), LabField.Option("place", "input", 2), LabField.Option("escape", "input", 2),
            LabField.Option("from", "input", 2), LabField.Option("cookie", "input", 3), LabField.Option("token", "input", 2), LabField.Option("role", "input", 2),
        }) { }

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            switch (v["mode"]) { case 0: return f == "input" || f == "way"; case 1: return f == "text" || f == "place" || f == "escape"; default: return f == "from" || f == "cookie" || f == "token" || f == "role"; }
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "input", 0, "way", 0, "text", 2, "place", 0, "escape", 0, "from", 0, "cookie", 1, "token", 1, "role", 0);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("plain", Base), new LabPreset("quote", With(Base, "input", 1)), new LabPreset("extra", With(Base, "input", 2)), new LabPreset("holder", With(Base, "input", 2, "way", 1)),
            new LabPreset("raw", With(Base, "mode", 1)), new LabPreset("escaped", With(Base, "mode", 1, "escape", 1)), new LabPreset("own", With(Base, "mode", 2)), new LabPreset("other", With(Base, "mode", 2, "from", 1, "cookie", 2, "token", 0)),
        };

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new WebResult(v);
            var steps = new List<CalculationStep>();
            switch (r.Mode)
            {
                case 0:
                    if (r.Placeholder) steps.Add(Step("shape")); else steps.Add(Step("join", "x", "名前 = '" + r.Input + "'"));
                    steps.Add(r.Query.Broken ? Step("broken") : Step("conditions", "n", r.Query.Names.Count.ToString(), "x", string.Join("、", r.Query.Names.Select(x => "「" + x + "」"))));
                    if (!r.Query.Broken) steps.Add(Step("found", "x", r.Query.Found.Count == 0 ? "−" : string.Join("、", r.Query.Found)));
                    steps.Add(Step(r.Placeholder ? "kept" : r.Query.Broken || r.Query.Names.Count > 1 ? "mixed" : "lucky"));
                    break;
                case 1:
                    steps.Add(Step("place" + v["place"])); steps.Add(r.Escaped ? Step("escape", "x", r.Output, "a", r.Source.Length.ToString(), "b", r.Output.Length.ToString()) : Step("raw", "x", r.Output)); steps.Add(Step(r.Breaks ? "breaks" : r.Escaped ? "safe" : "notyet"));
                    break;
                default:
                    steps.Add(Step(r.Request.CookieSent ? "cookie" : "nocookie", "s", r.Request.Cookie.ToString())); steps.Add(Step(!r.Request.ChecksToken ? "unchecked" : r.Request.TokenPasses ? "token" : "badtoken")); steps.Add(Step(r.Request.Permitted ? "permitted" : "forbidden"));
                    steps.Add(Step(r.Request.Accepted ? r.Request.OtherSite ? "harm" : "accept" : "refuse"));
                    break;
            }
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (WebResult)result;
            switch (r.Mode)
            {
                case 0: return r.Query.Broken ? Text("result.broken") : Fill(r.Query.Names.Count > 1 ? "result.extra" : "result.one", "n", r.Query.Names.Count.ToString(), "m", r.Query.Found.Count.ToString());
                case 1: return Text(r.Breaks ? "result.breaks" : "result.asis");
                default: return Text(r.Request.Accepted ? r.Request.OtherSite ? "result.harm" : "result.accept" : "result.refuse");
            }
        }

        public override IReadOnlyList<PlotData> Plots(object result) => new PlotData[0];

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (WebResult)result;
            switch (r.Mode)
            {
                case 0: Tree(s, r, answers); break;
                case 1: Output(s, r, answers); break;
                default: Gate(s, r, answers); break;
            }
        }

        private void Tree(Sketch s, WebResult r, bool answers)
        {
            s.Text(Text("board.input") + "：" + r.Input, -2.6, 1.8, 0.19, Tone.Orange, -1, 5.2);
            s.Text(r.Placeholder ? "名簿 から 名前 = □ を探す　　□ ← " + Text("board.input") : "名簿 から 名前 = '" + r.Input + "' を探す", 0, 1.45, 0.18, Tone.Sky, 0, 5.2);
            s.Line(-2.6, 1.22, 2.6, 1.22, Tone.Faint);
            if (!answers) s.Text("?", 0, 0.2, 0.6, Tone.Ink);
            else if (r.Query.Broken) { s.Text(Text("board.unreadable"), 0, 0.5, 0.26, Tone.Red, 0, 5); s.Text(Text("board.leftover"), 0, 0.05, 0.18, Tone.Faint, 0, 5); }
            else
            {
                s.Cell(Text("board.search"), 0, 0.95, 1.0, 0.36, Tone.Blue, 0.19);
                s.Line(-0.1, 0.77, -1.7, 0.5, Tone.Ink); s.Cell(Text("board.roster"), -1.7, 0.32, 1.1, 0.36, Tone.Cell, 0.19);
                var n = r.Query.Names.Count;
                s.Line(0.1, 0.77, 0.9, 0.5, Tone.Ink);
                if (n > 1) s.Cell("または", 0.9, 0.32, 1.0, 0.36, Tone.Red, 0.19, Tone.Cell); else s.Cell("名前 =", 0.9, 0.32, 1.0, 0.36, Tone.Blue, 0.19);
                for (var i = 0; i < n; i++)
                {
                    double x = n == 1 ? 0.9 : i == 0 ? 0.05 : 1.75, w = n == 1 ? 3.4 : 1.6;
                    s.Line(0.9, 0.14, x, -0.12, Tone.Ink); s.Cell(n == 1 ? r.Query.Names[i] : "名前 = " + r.Query.Names[i], x, -0.3, w, 0.36, Tone.Cell, 0.18, Tone.Orange);
                }
            }
            for (var i = 0; i < 4; i++) { var hit = r.Query.Found.Contains(RosterQuery.Roster[i]); s.Cell(RosterQuery.Roster[i], -1.8 + 1.2 * i, -1.0, 1.15, 0.36, answers && hit ? Tone.Green : Tone.Cell, 0.18, answers && hit ? Tone.Cell : Tone.Faint); }
            s.Text(Text("board.rows"), 0, -0.68, 0.15, Tone.Faint, 0, 5);
            var bad = r.Query.Broken || r.Query.Names.Count > 1;
            s.Text(answers ? ResultText(r).Split('\n')[0] : "?", 0, -1.6, 0.21, answers && bad ? Tone.Red : Tone.Green, 0, 5.2);
        }

        private void Output(Sketch s, WebResult r, bool answers)
        {
            s.Text(Text("board.typed") + "：" + r.Source, 0, 1.7, 0.21, Tone.Orange, 0, 5.2);
            s.Text(Text("board.page"), -2.55, 1.2, 0.16, Tone.Faint, -1, 5);
            s.Frame(0, 0.75, 5.1, 0.6, Tone.Sky);
            var body = answers ? r.Output : "?";
            s.Text(r.Attribute ? "<p title=\"" + body + "\">" : "<p>" + body + "</p>", 0, 0.75, 0.2, Tone.Ink, 0, 4.9);
            var marks = new[] { ("&", "&amp;"), ("<", "&lt;"), (">", "&gt;"), ("\"", "&quot;"), ("'", "&#39;") };
            for (var i = 0; i < 5; i++)
            {
                double x = -2.0 + i; var used = r.Source.Contains(marks[i].Item1);
                s.Cell(marks[i].Item1, x, 0.05, 0.95, 0.36, used ? Tone.Orange : Tone.Cell, 0.2, used ? Tone.Cell : Tone.Faint); s.Cell(answers && r.Escaped ? marks[i].Item2 : answers ? marks[i].Item1 : "?", x, -0.33, 0.95, 0.36, Tone.Cell, 0.18, used ? Tone.Ink : Tone.Faint);
            }
            s.Text(Text("board.marks"), 0, -0.72, 0.15, Tone.Faint, 0, 5);
            s.Text(!answers ? "?" : Text(r.Breaks ? r.Attribute ? "board.cut" : "board.tag" : r.Escaped ? "board.shown" : "board.luck"), 0, -1.2, 0.2, answers && r.Breaks ? Tone.Red : answers && !r.Escaped ? Tone.Mark : Tone.Green, 0, 5.2);
            s.Text(Text("board.context"), 0, -1.7, 0.16, Tone.Faint, 0, 5.2);
        }

        private void Gate(Sketch s, WebResult r, bool answers)
        {
            var q = r.Request;
            s.Frame(-1.9, 1.25, 1.5, 0.75, q.OtherSite ? Tone.Red : Tone.Sky); s.Text(Text(q.OtherSite ? "board.other" : "board.own"), -1.9, 1.25, 0.18, q.OtherSite ? Tone.Red : Tone.Sky, 0, 1.4);
            s.Arrow(-1.1, 1.25, 0.9, 1.25, Tone.Ink); s.Text(Text("board.request"), -0.1, 1.45, 0.16, Tone.Faint, 0, 1.9); s.Frame(1.8, 1.25, 1.7, 0.75, Tone.Mark); s.Text(Text("board.server"), 1.8, 1.25, 0.18, Tone.Mark, 0, 1.7);
            var gates = new[] { ("board.gate.cookie", q.CookieSent, false), ("board.gate.token", q.TokenPasses, !q.ChecksToken), ("board.gate.role", q.Permitted, false) };
            for (var i = 0; i < 3; i++)
            {
                var y = 0.45 - 0.5 * i; var (key, ok, skipped) = gates[i];
                s.Cell(Text(key), -0.5, y, 3.9, 0.44, Tone.Cell, 0.18); s.Text(!answers ? "?" : skipped ? "−" : ok ? "○" : "×", 1.9, y, 0.24, !answers ? Tone.Ink : skipped ? Tone.Mark : ok ? Tone.Green : Tone.Red);
            }
            s.Text(!answers ? "?" : ResultText(r).Split('\n')[0], 0, -1.3, 0.22, answers && q.Accepted && q.OtherSite ? Tone.Red : Tone.Green, 0, 5.2, "Verdict"); s.Text(Text("board.skip"), 0, -1.75, 0.15, Tone.Faint, 0, 5);
        }

        protected override string Keys => @"step.shape step.join:x step.broken step.conditions:n,x step.found:x step.kept step.mixed step.lucky step.place0 step.place1 step.escape:x,a,b step.raw:x step.breaks step.safe step.notyet
            step.cookie:s step.nocookie:s step.unchecked step.token step.badtoken step.permitted step.forbidden step.harm step.accept step.refuse result.broken result.extra:n,m result.one:n,m result.breaks result.asis result.harm result.accept result.refuse
            board.input board.unreadable board.leftover board.search board.roster board.rows board.typed board.page board.marks board.cut board.tag board.shown board.luck board.context board.other board.own board.request board.server board.gate.cookie board.gate.token board.gate.role board.skip
            choice.one choice.more choice.error choice.asis choice.structure choice.accepted choice.refused choice.holder choice.encode choice.token choice.server choice.nocookie choice.badtoken choice.norole fact.conditions:n
            way.0 way.1 site.0 site.1 check.0 check.1 permit.0 permit.1 request:site,cookie,check,permit " + string.Join(" ", Enumerable.Range(0, 8).Select(i => "case." + i));

        private static WebResult R(object r) => (WebResult)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string Q(object r) => R(r).Query.Broken ? "error" : R(r).Query.Names.Count > 1 ? "more" : "one";
                string O(object r) => R(r).Breaks ? "structure" : "asis";
                string A(object r) => R(r).Request.Accepted ? "accepted" : "refused";
                var shapes = new[] { "one", "more", "error" };
                return new[]
                {
                    new Change("type", v => With(v, "input", (v["input"] + 1) % 3), r => 0, _ => Text("board.search"), Mode(0), shapes, (a, b) => Q(b)),
                    new Change("way", v => With(v, "way", 1 - v["way"]), r => 0, _ => Text("board.search"), v => v["mode"] == 0 && v["input"] > 0, shapes, (a, b) => Q(b)),
                    new Change("escape", v => With(v, "escape", 1 - v["escape"]), r => 0, _ => Text("board.page"), Mode(1), new[] { "asis", "structure" }, (a, b) => O(b)),
                    new Change("place", v => With(v, "escape", 0, "place", 1 - v["place"]), r => 0, _ => Text("board.page"), v => v["mode"] == 1 && v["text"] > 0, new[] { "asis", "structure" }, (a, b) => O(b)),
                    new Change("check", v => With(v, "from", 1, "token", 1 - v["token"]), r => 0, _ => Text("board.server"), Mode(2), new[] { "accepted", "refused" }, (a, b) => A(b)),
                    new Change("lax", v => With(v, "from", 1, "token", 0, "cookie", v["cookie"] == 2 ? 1 : 2), r => 0, _ => Text("board.server"), Mode(2), new[] { "accepted", "refused" }, (a, b) => A(b)),
                    new Change("role", v => With(v, "from", 0, "role", 1 - v["role"]), r => 0, _ => Text("board.server"), Mode(2), new[] { "accepted", "refused" }, (a, b) => A(b)),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("tree", "way,x", "wrong"), ("output", "x", "again,half,none"), ("length", "a,n,m", "marks,only,less"), ("request", "case", "early,missed"), ("measure", "case", "wrong"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "tree":
                {
                    var surname = new[] { "タナカ", "サトウ", "スズキ" }; rng.Shuffle(surname);
                    int k = rng.Next(0, 3), way = rng.Next(0, 3) == 0 ? 1 : 0;
                    var x = k == 0 ? surname[0] : k == 1 ? "オ'ハラ" : surname[0] + "' または 名前 = '" + surname[1];
                    var q = way == 1 ? RosterQuery.Placeholder(x) : RosterQuery.Concatenate(x);
                    var ids = new[] { "one", "more", "error" }; var right = q.Broken ? "error" : q.Names.Count > 1 ? "more" : "one";
                    return ChoiceQuestion(kind, seed, Fill("exercise.tree.prompt", "way", Text("way." + way), "x", x), null, ids, right, new[] { Text(way == 1 ? "step.kept.text" : q.Broken || q.Names.Count > 1 ? "step.mixed.text" : "step.lucky.text") }, ids.Where(i => i != right).ToDictionary(i => i, i => "wrong"));
                }
                case "output":
                {
                    var x = new[] { "A < B", "x > 1", "1 < 2", "P > Q" }[rng.Next(0, 4)] + new[] { " & ", "&" }[rng.Next(0, 2)] + new[] { "C", "\"C\"", "D", "\"D\"" }[rng.Next(0, 4)];
                    return TextQuestion(kind, seed, rng, Fill("exercise.output.prompt", "x", x), null, HtmlText.Escape(x), new[] { ("again", HtmlText.WrongOrder(x)), ("half", HtmlText.Escape(x).Replace("&amp;", "&")), ("none", x) }, new[] { x + " → " + HtmlText.Escape(x) });
                }
                case "length":
                {
                    int n = rng.Next(1, 6), m = rng.Next(1, 6), a = rng.Next(4, 12) * 5;
                    while (4 * n + 3 * m == n + m || n == m) m = rng.Next(1, 6);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.length.prompt", "a", a.ToString(), "n", n.ToString(), "m", m.ToString()), null, a + 4 * n + 3 * m, x => Num.Plain(x) + " 文字", new[] { ("marks", a + (double)n + m), ("only", 4.0 * n + 3 * m), ("less", a + 5.0 * n + 4 * m) }, new[] { a + " + 4 × " + n + " + 3 × " + m + " = " + (a + 4 * n + 3 * m) });
                }
                case "request":
                {
                    var q = new ChangeRequest(rng.Next(0, 3) > 0, (SameSite)rng.Next(0, 3), rng.Next(0, 2) == 0, rng.Next(0, 4) > 0);
                    if (!q.OtherSite && seed % 2 == 0) q = new ChangeRequest(false, q.Cookie, q.ChecksToken, false);
                    // 上から順に確かめ、はじめに止まる所を答える
                    var ids = new[] { "accepted", "nocookie", "badtoken", "norole" };
                    var right = !q.CookieSent ? "nocookie" : !q.TokenPasses ? "badtoken" : !q.Permitted ? "norole" : "accepted";
                    var text = Fill("request", "site", Text("site." + (q.OtherSite ? 1 : 0)), "cookie", q.Cookie.ToString(), "check", Text("check." + (q.ChecksToken ? 1 : 0)), "permit", Text("permit." + (q.Permitted ? 0 : 1)));
                    return ChoiceQuestion(kind, seed, Fill("exercise.request.prompt", "case", text), null, ids, right, new[] { Text("exercise.request.hint1"), Text("exercise.request.hint2") }, ids.Where(x => x != right).ToDictionary(x => x, x => x == "accepted" ? "missed" : "early"));
                }
                default:
                {
                    var ids = new[] { "holder", "encode", "token", "server" };
                    var k = rng.Next(0, 8);
                    return ChoiceQuestion(kind, seed, Fill("exercise.measure.prompt", "case", Text("case." + k)), null, ids, ids[k / 2], new[] { Text("exercise.measure.hint1") }, ids.Where(x => x != ids[k / 2]).ToDictionary(x => x, x => "wrong"));
                }
            }
        }
    }

    /// <summary>「Web アプリケーションの防御原理」の計算結果。</summary>
    public sealed class WebResult
    {
        public WebResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"]; Input = WebLesson.Inputs[v["input"]]; Placeholder = v["way"] == 1; Query = Placeholder ? RosterQuery.Placeholder(Input) : RosterQuery.Concatenate(Input);
            Source = WebLesson.Texts[v["text"]]; Attribute = v["place"] == 1; Escaped = v["escape"] == 1; Output = Escaped ? HtmlText.Escape(Source) : Source; Breaks = HtmlText.BreaksOut(Output, Attribute);
            Request = new ChangeRequest(v["from"] == 1, (SameSite)v["cookie"], v["token"] == 1, v["role"] == 0);
        }

        public int Mode { get; }
        public string Input { get; }
        public bool Placeholder { get; }
        public RosterQuery Query { get; }
        public string Source { get; }
        public bool Attribute { get; }
        public bool Escaped { get; }
        public string Output { get; }
        /// <summary>入力した文字が、ページの構造として読まれてしまうか。</summary>
        public bool Breaks { get; }
        public ChangeRequest Request { get; }
    }
}
