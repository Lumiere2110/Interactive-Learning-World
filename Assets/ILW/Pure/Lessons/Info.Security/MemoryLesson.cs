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
    /// <summary>「ソフトウェアとメモリの安全設計」。境界の確認・整数のあふれ・大きさの確認・部品の更新。設計：docs/S8_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class MemoryLesson : SketchLesson
    {
        public const string IdText = "info.security.memory";
        public const int Length = 8, Capacity = 1024;
        public static readonly int[] Sizes = { 1, 2, 4, 8 };
        /// <summary>0 アプリ、1 画面、2 ログイン、3 読み取り、4 道具（矢印は「使う」）。</summary>
        public static readonly IReadOnlyList<int[]> Parts = new[] { new[] { 1, 2 }, new[] { 3, 4 }, new[] { 4 }, new[] { 4 }, new int[0] };

        public MemoryLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 4), new LabField("write", "input", 0, 12, x => x + " マス") { BigStep = 4 }, LabField.Option("check", "input", 2), LabField.Option("type", "input", 4), LabField.Option("op", "input", 2),
            new LabField("a", "input", -128, 255, x => Num.Plain(x)) { BigStep = 10 }, new LabField("b", "input", -128, 255, x => Num.Plain(x)) { BigStep = 10 }, new LabField("wa", "input", -32768, 65535, x => Num.Whole(x)) { BigStep = 1000 }, new LabField("wb", "input", -32768, 65535, x => Num.Whole(x)) { BigStep = 1000 },
            new LabField("count", "input", 1, 40000, x => Num.Whole(x) + " 個") { BigStep = 1000 }, LabField.Option("each", "input", 4), LabField.Option("way", "input", 2), LabField.Option("broken", "input", 5), LabField.Option("fixed", "input", 2),
        }) { }

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            switch (v["mode"])
            {
                case 0: return f == "write" || f == "check";
                case 1: return f == "type" || f == "op" || (v["type"] < 2 ? f == "a" || f == "b" : f == "wa" || f == "wb");
                case 2: return f == "count" || f == "each" || f == "way";
                default: return f == "broken" || f == "fixed";
            }
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "write", 10, "check", 0, "type", 0, "op", 0, "a", 200, "b", 100, "wa", 20000, "wb", 15000, "count", 16385, "each", 2, "way", 0, "broken", 3, "fixed", 0);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("over", Base), new LabPreset("checked", With(Base, "check", 1)), new LabPreset("wrap", With(Base, "mode", 1)), new LabPreset("signed", With(Base, "mode", 1, "type", 1, "a", 100, "b", 50)), new LabPreset("wide", With(Base, "mode", 1, "type", 3)),
            new LabPreset("fooled", With(Base, "mode", 2)), new LabPreset("divide", With(Base, "mode", 2, "way", 1)), new LabPreset("part", With(Base, "mode", 3)),
        };

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new MemoryResult(v);
            var steps = new List<CalculationStep>();
            string W(double x) => Num.Whole(x);
            switch (r.Mode)
            {
                case 0:
                    steps.Add(Step("need", "k", r.Write.Count.ToString(), "n", Length.ToString()));
                    steps.Add(r.Write.Stopped ? Step("stopped") : r.Write.Over > 0 ? Step("spill", "x", r.Write.Over.ToString()) : Step("fits"));
                    steps.Add(Step(r.Write.Check ? "before" : "nocheck"));
                    break;
                case 1:
                    steps.Add(Step("range", "lo", W(r.Type.Min), "hi", W(r.Type.Max)));
                    if (!r.Type.Fits(r.A) || !r.Type.Fits(r.B)) { steps.Add(Step("outside")); break; }
                    steps.Add(Step("exact", "a", W(r.A), "o", r.Times ? "×" : "+", "b", r.B < 0 ? "(" + W(r.B) + ")" : W(r.B), "x", W(r.Exact)));
                    steps.Add(r.Type.Fits(r.Exact) ? Step("inside") : Step("wrapped", "x", W(r.Exact), "s", W(r.Type.Size), "y", W(r.Type.Wrap(r.Exact))));
                    steps.Add(Step("early"));
                    break;
                case 2:
                    steps.Add(Step("real", "c", W(r.Size.Count), "e", r.Size.Each.ToString(), "x", W(r.Size.Real)));
                    steps.Add(r.Size.DivideFirst ? Step("divide", "e", r.Size.Each.ToString(), "l", W(r.Size.Limit)) : Step("computed", "x", W(r.Size.Real), "y", W(r.Size.Computed)));
                    steps.Add(Step(r.Size.Fooled ? "fooled" : r.Size.Passes ? "passes" : "denied"));
                    break;
                default:
                    steps.Add(Step(r.Fixed ? "fixed" : "broken", "x", Text("option.broken." + r.Broken)));
                    steps.Add(Step("affected", "n", r.Affected.Count.ToString(), "x", r.Affected.Count == 0 ? "−" : string.Join("、", r.Affected.Select(i => Text("option.broken." + i)))));
                    break;
            }
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (MemoryResult)result;
            switch (r.Mode)
            {
                case 0: return r.Write.Stopped ? Text("result.stopped") : r.Write.Over > 0 ? Fill("result.spill", "x", r.Write.Over.ToString()) : Fill("result.fits", "x", r.Write.Written.ToString());
                case 1: return !r.Ready ? Text("result.outside") : Fill(r.Type.Fits(r.Exact) ? "result.exact" : "result.wrapped", "x", Num.Whole(r.Exact), "y", Num.Whole(r.Type.Wrap(r.Exact)));
                case 2: return Fill(r.Size.Fooled ? "result.fooled" : r.Size.Passes ? "result.passes" : "result.denied", "x", Num.Whole(r.Size.Real));
                default: return Fill(r.Fixed ? "result.fixed" : "result.affected", "n", r.Affected.Count.ToString());
            }
        }

        public override IReadOnlyList<PlotData> Plots(object result) => new PlotData[0];

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (MemoryResult)result;
            switch (r.Mode)
            {
                case 0: Cells(s, r, answers); break;
                case 1: Wheel(s, r, answers); break;
                case 2: Sizes2(s, r, answers); break;
                default: Graph(s, r, answers); break;
            }
        }

        private void Cells(Sketch s, MemoryResult r, bool answers)
        {
            const double w = 0.42; const int total = 12;
            s.Text(Fill("board.data", "k", r.Write.Count.ToString()), 0, 1.75, 0.18, Tone.Sky, 0, 5);
            for (var i = 0; i < total; i++)
            {
                var x = (i - (total - 1) / 2.0) * w;
                if (i < r.Write.Count) s.Cell("★", x, 1.3, w, 0.42, Tone.Blue, 0.17);
                var written = i < r.Write.Written;
                s.Cell(answers && written ? "★" : i < Length ? "" : i == Length ? "50" : "…", x, 0.3, w, 0.5, answers && written ? i < Length ? Tone.Blue : Tone.Red : Tone.Cell, 0.18, i >= Length && !(answers && written) ? Tone.Mark : Tone.Ink); s.Text(i.ToString(), x, -0.1, 0.13, Tone.Faint);
            }
            s.Frame((Length / 2.0 - total / 2.0) * w, 0.3, w * Length + 0.02, 0.56, Tone.Green); s.Text(Text("board.buffer"), (Length / 2.0 - total / 2.0) * w, 0.75, 0.17, Tone.Green, 0, 3.2);
            s.Text(Text("board.neighbour"), 1.7, 0.75, 0.17, Tone.Mark, 0, 1.7);
            s.Text(Text(r.Write.Check ? "board.check" : "board.nocheck"), 0, -0.6, 0.18, r.Write.Check ? Tone.Green : Tone.Faint, 0, 5);
            s.Text(answers ? ResultText(r).Split('\n')[0] : "?", 0, -1.25, 0.23, answers && r.Write.Over > 0 ? Tone.Red : Tone.Green, 0, 5.2);
        }

        private void Wheel(Sketch s, MemoryResult r, bool answers)
        {
            // 数を輪に並べる：最大の次は最小に戻る
            const double cx = -1.03, cy = 0.05, radius = 1.25;
            (double x, double y) At(double v, double k = 1) { var t = System.Math.PI / 2 - 2 * System.Math.PI * v / r.Type.Size; return (cx + radius * k * System.Math.Cos(t), cy + radius * k * System.Math.Sin(t)); }
            s.Path(Enumerable.Range(0, 121).Select(i => At(r.Type.Size * i / 120.0)), Tone.Faint, 0.025);
            for (var i = 0; i < 8; i++) { var v = r.Type.Wrap(r.Type.Size / 8 * i); var (x, y) = At(v, 1.22); s.Text(Num.Plain(v), x, y, 0.14, Tone.Faint, 0, 0.75); var (x0, y0) = At(v, 0.96); var (x1, y1) = At(v, 1.04); s.Line(x0, y0, x1, y1, Tone.Faint); }
            var edge = r.Type.Signed ? r.Type.Size / 2.0 : 0; var (ex, ey) = At(edge, 0.8); var (fx, fy) = At(edge, 1.08); s.Line(ex, ey, fx, fy, Tone.Red, 0.035); s.Text(Text("board.edge"), cx, cy + (r.Type.Signed ? -0.75 : 0.75), 0.15, Tone.Red, 0, 1.6);
            s.Text(Text("option.type." + r.TypeIndex), 1.65, 1.65, 0.2, Tone.Sky, 0, 2); s.Text(Num.Whole(r.Type.Min) + " 〜 " + Num.Whole(r.Type.Max), 1.65, 1.3, 0.17, Tone.Faint, 0, 2);
            s.Text(Num.Whole(r.A) + (r.Times ? " × " : " + ") + (r.B < 0 ? "(" + Num.Whole(r.B) + ")" : Num.Whole(r.B)), 1.65, 0.7, 0.22, Tone.Ink, 0, 2);
            if (r.Ready)
            {
                s.Text(Text("board.exact") + " " + (answers ? Num.Whole(r.Exact) : "?"), 1.65, 0.2, 0.19, Tone.Faint, 0, 2); s.Text(Text("board.kept") + " " + (answers ? Num.Whole(r.Type.Wrap(r.Exact)) : "?"), 1.65, -0.25, 0.24, answers && !r.Type.Fits(r.Exact) ? Tone.Red : Tone.Green, 0, 2);
                var (ax, ay) = At(r.A); s.Disc(ax, ay, 0.07, Tone.Sky, "A"); if (answers) { var (bx, by) = At(r.Type.Wrap(r.Exact)); s.Disc(bx, by, 0.09, r.Type.Fits(r.Exact) ? Tone.Green : Tone.Red, "Kept"); }
            }
            s.Text(answers ? ResultText(r).Split('\n')[0] : "?", 0, -1.8, 0.19, answers && r.Ready && r.Type.Fits(r.Exact) ? Tone.Green : Tone.Red, 0, 5.2);
        }

        private void Sizes2(Sketch s, MemoryResult r, bool answers)
        {
            var z = r.Size;
            s.Text(Num.Whole(z.Count) + " 個 × " + z.Each + " バイト", 0, 1.75, 0.22, Tone.Orange, 0, 5);
            // 横の長さは、対数の目もり
            double Wide(double x) => 4.6 * System.Math.Log(1 + x) / System.Math.Log(1 + 320000);
            void Bar(double y, string label, double x, Tone tone, bool show) { s.Text(label + "　" + (show ? Num.Whole(x) + " バイト" : "?"), -2.4, y + 0.3, 0.17, Tone.Ink, -1, 4.8); if (show) s.Box(-2.4 + Wide(x) / 2, y, Wide(x), 0.24, tone); else s.Frame(0, y, 4.8, 0.24, Tone.Faint); }
            Bar(1.05, Text("board.capacity"), z.Capacity, Tone.Green, true); Bar(0.35, Text("board.real"), z.Real, Tone.Orange, answers);
            if (z.DivideFirst) { s.Text(Text("board.limit") + "　" + z.Capacity + " ÷ " + z.Each + " = " + z.Limit + " 個", -2.4, -0.1, 0.17, Tone.Ink, -1, 4.8); s.Text(answers ? Num.Whole(z.Count) + (z.Count <= z.Limit ? " ≤ " : " ＞ ") + z.Limit : "?", 0, -0.55, 0.26, Tone.Sky, 0, 4); }
            else Bar(-0.35, Text("board.computed"), z.Computed, Tone.Red, answers);
            s.Text(!answers ? "?" : ResultText(r).Split('\n')[0], 0, -1.2, 0.21, answers && z.Fooled ? Tone.Red : Tone.Green, 0, 5.2, "Verdict"); s.Text(Text("board.scale"), 0, -1.7, 0.15, Tone.Faint, 0, 5);
        }

        private void Graph(Sketch s, MemoryResult r, bool answers)
        {
            var at = new[] { (0.0, 1.35), (-1.3, 0.45), (1.3, 0.45), (-1.3, -0.45), (1.3, -1.05) };
            for (var i = 0; i < 5; i++) foreach (var j in Parts[i])
            {
                double dx = at[j].Item1 - at[i].Item1, dy = at[j].Item2 - at[i].Item2, k = System.Math.Min(0.8 / System.Math.Max(System.Math.Abs(dx), 1e-9), 0.27 / System.Math.Abs(dy));
                s.Arrow(at[i].Item1 + dx * k, at[i].Item2 + dy * k, at[j].Item1 - dx * k, at[j].Item2 - dy * k, Tone.Faint);
            }
            for (var i = 0; i < 5; i++)
            {
                var root = i == r.Broken && !r.Fixed; var hit = answers && r.Affected.Contains(i);
                s.Cell(Text("option.broken." + i), at[i].Item1, at[i].Item2, 1.5, 0.44, root ? Tone.Red : hit ? Tone.Orange : Tone.Cell, 0.19, root || hit ? Tone.Cell : Tone.Ink);
            }
            s.Text(Text("board.arrow"), 0, 1.85, 0.16, Tone.Faint, 0, 5); s.Text(answers ? ResultText(r).Split('\n')[0] : "?", 0, -1.65, 0.21, r.Fixed ? Tone.Green : Tone.Mark, 0, 5.2);
        }

        protected override string Keys => @"step.need:k,n step.stopped step.spill:x step.fits step.before step.nocheck step.range:lo,hi step.outside step.exact:a,o,b,x step.inside step.wrapped:x,s,y step.early step.real:c,e,x step.divide:e,l step.computed:x,y step.fooled step.passes step.denied step.fixed:x step.broken:x step.affected:n,x
            result.stopped result.spill:x result.fits:x result.outside result.exact:x,y result.wrapped:x,y result.fooled:x result.passes:x result.denied:x result.fixed:n result.affected:n
            board.data:k board.buffer board.neighbour board.check board.nocheck board.edge board.exact board.kept board.capacity board.real board.computed board.limit board.scale board.arrow
            option.broken.0 option.broken.1 option.broken.2 option.broken.3 option.broken.4 option.type.0 option.type.1 option.type.2 option.type.3
            choice.up choice.same choice.down choice.keep choice.damage choice.right choice.wrongvalue choice.pass choice.stop fact.over:n fact.affected:n uses:a,b";

        private static MemoryResult R(object r) => (MemoryResult)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string D(object r) => R(r).Write.Over > 0 ? "damage" : "keep";
                string V(object r) => R(r).Type.Fits(R(r).Exact) ? "right" : "wrongvalue";
                string P(object r) => R(r).Size.Passes ? "pass" : "stop";
                bool Ready(IReadOnlyDictionary<string, int> v, params object[] change) => v["mode"] == 1 && R(ResultOf(With(v, change))).Ready;
                return new[]
                {
                    new Change("more", v => With(v, "write", v["write"] < 8 ? 9 : 8), r => R(r).Write.Over, x => Fill("fact.over", "n", Num.Plain(x)), Mode(0), new[] { "keep", "damage" }, (a, b) => D(b)),
                    new Change("check", v => With(v, "check", 1 - v["check"], "write", 10), r => R(r).Write.Over, x => Fill("fact.over", "n", Num.Plain(x)), Mode(0), new[] { "keep", "damage" }, (a, b) => D(b)),
                    new Change("smaller", v => v["type"] < 2 ? With(v, "b", 20) : With(v, "wb", 1000), r => R(r).Exact, x => Num.Whole(x), v => v["mode"] == 1 && (v["type"] < 2 ? Ready(v, "b", 20) : Ready(v, "wb", 1000)), new[] { "right", "wrongvalue" }, (a, b) => V(b)),
                    new Change("times", v => With(v, "op", 1 - v["op"]), r => R(r).Exact, x => Num.Whole(x), v => Ready(v, "op", 1 - v["op"]), new[] { "right", "wrongvalue" }, (a, b) => V(b)),
                    new Change("divide", v => With(v, "way", 1 - v["way"]), r => R(r).Size.Real, x => Num.Whole(x) + " バイト", Mode(2), new[] { "pass", "stop" }, (a, b) => P(b)),
                    new Change("count", v => With(v, "count", v["count"] > 1000 ? 200 : 16400), r => R(r).Size.Real, x => Num.Whole(x) + " バイト", Mode(2), new[] { "pass", "stop" }, (a, b) => P(b)),
                    new Change("deeper", v => With(v, "fixed", 0, "broken", v["broken"] == 4 ? 2 : 4), r => R(r).Affected.Count, x => Fill("fact.affected", "n", Num.Plain(x)), Mode(3), Moves, (a, b) => Move(R(a).Affected.Count, R(b).Affected.Count)),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("over", "n,s,k", "start,last,all"), ("unsigned", "a,b", "exact,edge,cut"), ("signed", "a,b", "exact,unsigned,edge"), ("limit", "c,e", "times,up,byte"), ("impact", "list,x", "direct,reverse,self"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            string P(double x) => Num.Plain(x);
            switch (kind)
            {
                case "over":
                {
                    int n = rng.Next(8, 33), s = rng.Next(2, n - 2), k = n - s + rng.Next(1, 9);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.over.prompt", "n", P(n), "s", P(s), "k", P(k)), null, s + k - n, x => P(x) + " マス", new[] { ("start", (double)System.Math.Max(0, k - n)), ("last", s + k - n + 1.0), ("all", (double)k) }, new[] { s + " + " + k + " − " + n + " = " + (s + k - n) });
                }
                case "unsigned":
                {
                    int a = rng.Next(130, 256), b = rng.Next(256 - a + 3, 256);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.unsigned.prompt", "a", P(a), "b", P(b)), null, a + b - 256, P, new[] { ("exact", (double)a + b), ("edge", a + b - 255.0), ("cut", 255.0) }, new[] { a + " + " + b + " = " + (a + b), (a + b) + " − 256 = " + (a + b - 256) });
                }
                case "signed":
                {
                    int a = rng.Next(40, 128), b = rng.Next(128 - a + 2, 128);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.signed.prompt", "a", P(a), "b", P(b)), null, a + b - 256, P, new[] { ("exact", (double)a + b), ("unsigned", a + b - 128.0), ("edge", a + b - 255.0) }, new[] { a + " + " + b + " = " + (a + b) + " ＞ 127", (a + b) + " − 256 = " + P(a + b - 256) });
                }
                case "limit":
                {
                    int e = Pick(rng, 3, 6, 12, 24), c = rng.Next(5, 40) * 50;
                    while (c % e == 0) c += 10;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.limit.prompt", "c", P(c), "e", P(e)), null, c / e, x => Num.Whole(x) + " 個", new[] { ("times", (double)c * e), ("up", c / e + 1.0), ("byte", (double)c) }, new[] { c + " ÷ " + e + " = " + c / e + " あまり " + c % e });
                }
                default:
                {
                    // A は一番上。番号の大きい部品だけを使うので、輪にはならない
                    int[][] uses; int x, n, direct, down;
                    do
                    {
                        uses = Enumerable.Range(0, 5).Select(i => Enumerable.Range(i + 1, 4 - i).Where(_ => rng.Next(0, 100) < 45).ToArray()).ToArray();
                        x = rng.Next(2, 5); n = Dependencies.Affected(uses, x).Count - 1; direct = uses.Count(u => u.Contains(x)); down = 0;
                        var seen = new HashSet<int>(); var stack = new Stack<int>(uses[x]); while (stack.Count > 0) { var y = stack.Pop(); if (seen.Add(y)) foreach (var z in uses[y]) stack.Push(z); } down = seen.Count;
                    } while (n < 2 || new[] { n, direct, down, n + 1 }.Distinct().Count() < 4 || uses.Sum(u => u.Length) > 7);
                    string Name(int i) => ((char)('A' + i)).ToString();
                    var list = string.Join("\n", Enumerable.Range(0, 5).Where(i => uses[i].Length > 0).Select(i => Fill("uses", "a", Name(i), "b", string.Join("と ", uses[i].Select(Name)))));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.impact.prompt", "list", list, "x", Name(x)), null, n, k => P(k) + " 個", new[] { ("direct", (double)direct), ("reverse", down), ("self", n + 1) }, new[] { string.Join("、", Dependencies.Affected(uses, x).Where(i => i != x).Select(Name)) });
                }
            }
        }
    }

    /// <summary>「ソフトウェアとメモリの安全設計」の計算結果。</summary>
    public sealed class MemoryResult
    {
        public MemoryResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"]; Write = new BufferWrite(MemoryLesson.Length, v["write"], v["check"] == 1);
            TypeIndex = v["type"]; Type = new FixedInteger(TypeIndex < 2 ? 8 : 16, TypeIndex % 2 == 1); A = v[TypeIndex < 2 ? "a" : "wa"]; B = v[TypeIndex < 2 ? "b" : "wb"]; Times = v["op"] == 1; Exact = Times ? A * B : A + B;
            Size = new SizeCheck(v["count"], MemoryLesson.Sizes[v["each"]], MemoryLesson.Capacity, v["way"] == 1);
            Broken = v["broken"]; Fixed = v["fixed"] == 1; Affected = Fixed ? new int[0] : Dependencies.Affected(MemoryLesson.Parts, Broken);
        }

        public int Mode { get; }
        public BufferWrite Write { get; }
        public int TypeIndex { get; }
        public FixedInteger Type { get; }
        public long A { get; }
        public long B { get; }
        public bool Times { get; }
        public long Exact { get; }
        /// <summary>2 つの数が、はじめからその型に入るか。</summary>
        public bool Ready => Type.Fits(A) && Type.Fits(B);
        public SizeCheck Size { get; }
        public int Broken { get; }
        public bool Fixed { get; }
        public IReadOnlyList<int> Affected { get; }
    }
}
