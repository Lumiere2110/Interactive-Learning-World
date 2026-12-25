using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Eng.Digital;
using ILW.Plots;
using ILW.Sketches;

namespace ILW.Lessons.Eng.Electric
{
    /// <summary>「論理回路」。カルノー図と積和形・4 ビットの加算器・SR ラッチと D フリップフロップ・2 進カウンタ。設計：docs/S7_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class LogicLesson : SketchLesson
    {
        public const string IdText = "eng.digital.logic";
        public const int Bits = 4, Slots = 8, HalfCycles = 12;
        /// <summary>カルノー図の列の順（B C を 1 桁ずつ変える）。</summary>
        public static readonly int[] Gray = { 0, 1, 3, 2 };

        public LogicLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 4),
            LabField.Bits("table", "input", 8, 4, _ => 8, (i, on, _) => Row(Cell(i)) + "\n" + (on ? "1" : "0")),
            new LabField("a", "input", 0, 15, x => x + "（" + Binary(x, Bits) + "）"), new LabField("b", "input", 0, 15, x => x + "（" + Binary(x, Bits) + "）"), LabField.Option("cin", "input", 2),
            LabField.Option("ff", "setup", 2),
            LabField.Bits("s", "input", Slots, 4, _ => Slots, (i, on, _) => "t" + (i + 1) + "\n" + (on ? "1" : "0")), LabField.Bits("r", "input", Slots, 4, _ => Slots, (i, on, _) => "t" + (i + 1) + "\n" + (on ? "1" : "0")),
            LabField.Bits("d", "input", HalfCycles, 4, _ => HalfCycles, (i, on, _) => i / 2 + 1 + (i % 2 == 0 ? " 前" : " 後") + "\n" + (on ? "1" : "0")),
            new LabField("n", "input", 1, Bits, x => x + " ビット"), new LabField("clocks", "input", 0, 40, x => x + " 回") { BigStep = 4 },
        }) { }

        public static string Binary(int x, int bits) => new string(Enumerable.Range(0, bits).Select(i => (x >> (bits - 1 - i) & 1) == 1 ? '1' : '0').ToArray());
        private static string Row(int row) => Binary(row, 3);
        /// <summary>カルノー図の i 番目のマス（左上から）の、真理値表での行の番号。</summary>
        public static int Cell(int i) => (i / 4) * 4 + Gray[i % 4];
        /// <summary>マスの並びの値から、真理値表（行 i が i 桁目）にする。</summary>
        public static int Table(int cells) => Enumerable.Range(0, 8).Sum(i => (cells >> i & 1) << Cell(i));
        private static int Cells(params int[] rows) => Enumerable.Range(0, 8).Where(i => rows.Contains(Cell(i))).Sum(i => 1 << i);
        /// <summary>時刻の順に書いた 0/1 の文字列を、マスの値にする。</summary>
        public static int Wave(string s) => Enumerable.Range(0, s.Length).Where(i => s[i] == '1').Sum(i => 1 << i);
        private static int[] List(int x, int count) => Enumerable.Range(0, count).Select(i => x >> i & 1).ToArray();

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            switch (v["mode"])
            {
                case 0: return f == "table";
                case 1: return f == "a" || f == "b" || f == "cin";
                case 2: return f == "ff" || (v["ff"] == 0 ? f == "s" || f == "r" : f == "d");
                default: return f == "n" || f == "clocks";
            }
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "table", Cells(3, 5, 6, 7), "a", 6, "b", 7, "cin", 0, "ff", 0, "s", Wave("01000100"), "r", Wave("00010000"), "d", Wave("011100101100"), "n", 4, "clocks", 7);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("majority", Base), new LabPreset("wrap", With(Base, "table", Cells(0, 2, 4, 6))), new LabPreset("parity", With(Base, "table", Cells(1, 2, 4, 7))), new LabPreset("add", With(Base, "mode", 1)),
            new LabPreset("carry", With(Base, "mode", 1, "a", 15, "b", 1)), new LabPreset("latch", With(Base, "mode", 2)), new LabPreset("forbidden", With(Base, "mode", 2, "s", Wave("01100100"), "r", Wave("00100001"))),
            new LabPreset("dff", With(Base, "mode", 2, "ff", 1)), new LabPreset("counter", With(Base, "mode", 3)),
        };

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new LogicResult(v);
            switch (r.Mode)
            {
                case 0:
                    return (r, new[] { Step("canonical", "x", SumOfProducts.Text(SumOfProducts.Canonical(r.TruthTable)), "n", SumOfProducts.Ones(r.TruthTable).ToString()), Step("groups", "x", r.Terms.Count == 0 ? Text("word.none") : string.Join("\n", r.Terms.Select(t => SumOfProducts.Text(new[] { t }) + "：" + Fill("word.cells", "n", (1 << 3 - t.Literals).ToString())))),
                        Step("minimal", "x", SumOfProducts.Text(r.Terms)), Step("nand", "x", Nand(r.Terms)) });
                case 1:
                {
                    var a = r.Adder;
                    var list = Enumerable.Range(0, Bits).Select(i => new CalculationStep(Fill("stage.title", "i", i.ToString()), Fill("stage.text", "a", (a.A >> i & 1).ToString(), "b", (a.B >> i & 1).ToString(), "c", a.Carries[i].ToString(), "s", (a.Sum >> i & 1).ToString(), "o", a.Carries[i + 1].ToString()))).ToList();
                    list.Add(Step("unsigned", "x", a.A + " + " + a.B + " + " + a.Carries[0] + " = " + (a.A + a.B + a.Carries[0]), "c", a.CarryOut.ToString(), "s", a.Sum.ToString()));
                    list.Add(Step(a.Overflow ? "overflow" : "signed", "a", Num.Plain(RippleAdder.Signed(a.A, Bits)), "b", Num.Plain(RippleAdder.Signed(a.B, Bits)), "s", Num.Plain(RippleAdder.Signed(a.Sum, Bits))));
                    list.Add(Step("delay", "n", a.LongestCarry.ToString()));
                    return (r, list);
                }
                case 2:
                    if (r.Latch) return (r, new[] { Step("srrule"), Step("srlist", "x", string.Join("\n", r.LatchOut.Select((q, i) => "t" + (i + 1) + "：S=" + r.S[i] + " R=" + r.R[i] + " → Q=" + (q.q < 0 ? Text("word.unknown") : q.q.ToString())))), Step(r.Forbidden ? "srbad" : "srgood") });
                    return (r, new[] { Step("drule"), Step("dlist", "x", string.Join("\n", Enumerable.Range(0, HalfCycles / 2).Select(i => Fill("word.edge", "n", (i + 1).ToString(), "d", r.D[2 * i].ToString())))), Step("dcompare", "n", Enumerable.Range(0, HalfCycles).Count(i => r.Flip[i] != r.Transparent[i]).ToString()) });
                default:
                    return (r, new[] { Step("modulus", "n", r.N.ToString(), "m", (1 << r.N).ToString()), Step("count", "k", r.Clocks.ToString(), "m", (1 << r.N).ToString(), "x", r.Count.ToString(), "b", Binary(r.Count, r.N)), Step("divide", "m", (1 << r.N).ToString()) });
            }
        }

        /// <summary>積和形を NAND だけの形に直した式（ド・モルガンの法則）。</summary>
        private string Nand(IReadOnlyList<ProductTerm> terms) => terms.Count == 0 || terms.Any(t => t.Care == 0) ? Text("word.constant") : "¬(" + string.Join(" · ", terms.Select(t => "¬(" + SumOfProducts.Text(new[] { t }) + ")")) + ")";

        public override string ResultText(object result)
        {
            var r = (LogicResult)result;
            switch (r.Mode)
            {
                case 0: return Fill("result.map", "x", SumOfProducts.Text(r.Terms), "n", r.Terms.Count.ToString());
                case 1: return Fill("result.add", "s", Binary(r.Adder.Sum, Bits), "x", r.Adder.Sum.ToString(), "c", r.Adder.CarryOut.ToString(), "o", Text(r.Adder.Overflow ? "word.yes" : "word.no"));
                case 2: { var q = r.Latch ? r.LatchOut[Slots - 1].q : r.Flip[HalfCycles - 1]; return Fill(r.Latch && r.Forbidden ? "result.badlatch" : "result.store", "q", q < 0 ? Text("word.unknown") : q.ToString()); }
                default: return Fill("result.count", "b", Binary(r.Count, r.N), "x", r.Count.ToString());
            }
        }

        public override IReadOnlyList<PlotData> Plots(object result) => new PlotData[0];

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (LogicResult)result;
            switch (r.Mode)
            {
                case 0: Map(s, r, answers); break;
                case 1: Adder(s, r, answers); break;
                case 2: if (r.Latch) SrLatch(s, r, answers); else DFlip(s, r, answers); break;
                default: Counter(s, r, answers); break;
            }
        }

        private void Map(Sketch s, LogicResult r, bool answers)
        {
            // 左：真理値表、右：カルノー図
            for (var i = 0; i < 8; i++)
            {
                var y = 1.35 - 0.36 * i;
                s.Cell(Row(i), -2.2, y, 0.75, 0.36, Tone.Cell, 0.18, Tone.Faint);
                s.Cell((r.TruthTable >> i & 1).ToString(), -1.6, y, 0.45, 0.36, (r.TruthTable >> i & 1) == 1 ? Tone.Blue : Tone.Cell, 0.2);
            }
            s.Text("A B C", -2.2, 1.7, 0.17, Tone.Faint); s.Text("Y", -1.6, 1.7, 0.17);
            const double w = 0.78, x0 = -0.15, y0 = 0.95;
            s.Text("B C", x0 - 0.55, y0 + 0.56, 0.17, Tone.Faint); s.Text("A", x0 - 0.78, y0 + 0.02, 0.17, Tone.Faint);
            for (var c = 0; c < 4; c++) s.Text(Binary(Gray[c], 2), x0 + w * c, y0 + 0.56, 0.18, Tone.Faint);
            for (var a = 0; a < 2; a++)
            {
                s.Text(a.ToString(), x0 - 0.56, y0 - w * a, 0.18, Tone.Faint);
                for (var c = 0; c < 4; c++) { var on = (r.TruthTable >> (a * 4 + Gray[c]) & 1) == 1; s.Cell(on ? "1" : "0", x0 + w * c, y0 - w * a, w, w, on ? Tone.Blue : Tone.Cell, 0.26); }
            }
            s.Text(Text("board.edge"), x0 + 1.5 * w, -0.45, 0.14, Tone.Faint, 0, 3.2);
            var tones = new[] { Tone.Orange, Tone.Green, Tone.Mark, Tone.Red };
            if (answers)
                for (var k = 0; k < r.Terms.Count; k++)
                {
                    var t = r.Terms[k];
                    var pad = 0.05 + 0.055 * k;
                    foreach (var (c0, c1) in Runs(t))
                    {
                        var rows = Enumerable.Range(0, 2).Where(a => t.Covers(a * 4 + Gray[c0])).ToArray();
                        s.Frame(x0 + w * (c0 + c1) / 2.0, y0 - w * rows.Average(), w * (c1 - c0 + 1) - 2 * pad, w * rows.Length - 2 * pad, tones[k % 4], "Group_" + k + "_" + c0);
                    }
                    s.Text(SumOfProducts.Text(new[] { t }), -0.75 + 0.95 * k, -0.82, 0.19, tones[k % 4], 0, 0.88);
                }
            s.Text("Y = " + (answers ? SumOfProducts.Text(r.Terms) : "?"), 0, -1.75, 0.24, Tone.Ink, 0, 5.1, "Formula");
        }

        /// <summary>項が覆う列の、図の上で続いている所（端どうしでつながる組は 2 つに分かれる）。</summary>
        private static IEnumerable<(int, int)> Runs(ProductTerm t)
        {
            var on = Enumerable.Range(0, 4).Select(c => t.Covers(Gray[c]) || t.Covers(4 + Gray[c])).ToArray();
            for (var c = 0; c < 4; c++) if (on[c] && (c == 0 || !on[c - 1])) { var e = c; while (e < 3 && on[e + 1]) e++; yield return (c, e); }
        }

        private void Adder(Sketch s, LogicResult r, bool answers)
        {
            var a = r.Adder;
            string B(int x) => answers ? x.ToString() : "?";
            for (var i = 0; i < Bits; i++)
            {
                var x = 1.5 - 1.15 * i;
                s.Box(x, 0.2, 0.72, 0.8, Tone.Cell); s.Frame(x, 0.2, 0.72, 0.8, Tone.Faint);
                s.Text("FA", x, 0.2, 0.2, Tone.Faint);
                s.Arrow(x - 0.18, 1.05, x - 0.18, 0.62, Tone.Sky); s.Arrow(x + 0.18, 1.05, x + 0.18, 0.62, Tone.Sky);
                s.Text((a.A >> i & 1).ToString(), x - 0.18, 1.2, 0.22, Tone.Sky); s.Text((a.B >> i & 1).ToString(), x + 0.18, 1.2, 0.22, Tone.Sky);
                s.Arrow(x, -0.22, x, -0.6, Tone.Orange); s.Text(B(a.Sum >> i & 1), x, -0.8, 0.26, Tone.Orange, name: "Sum" + i);
                s.Text("2^" + i, x, 1.5, 0.14, Tone.Faint);
                var on = answers && a.Carries[i + 1] == 1;
                s.Arrow(x - 0.38, 0.2, x - 0.77, 0.2, on ? Tone.Red : Tone.Faint, on ? 0.05 : 0.025);
                s.Text(B(a.Carries[i + 1]), x - 0.57, 0.42, 0.18, on ? Tone.Red : Tone.Faint, name: "Carry" + (i + 1));
            }
            s.Arrow(2.28, 0.2, 1.9, 0.2, a.Carries[0] == 1 ? Tone.Red : Tone.Faint); s.Text(a.Carries[0].ToString(), 2.4, 0.2, 0.2);
            s.Text(Text("board.adder"), 0, 1.82, 0.16, Tone.Faint, 0, 5);
            s.Text(a.A + " + " + a.B + " + " + a.Carries[0] + " → " + (answers ? a.Sum + "（" + Text("board.carry") + " " + a.CarryOut + "）" : "?"), 0, -1.3, 0.22, Tone.Ink, 0, 5);
            s.Text(!answers ? "?" : Num.Plain(RippleAdder.Signed(a.A, Bits)) + " + " + Num.Plain(RippleAdder.Signed(a.B, Bits)) + " + " + a.Carries[0] + " → " + Num.Plain(RippleAdder.Signed(a.Sum, Bits)) + "（" + Text(a.Overflow ? "board.overflow" : "board.fits") + "）", 0, -1.7, 0.18, answers && a.Overflow ? Tone.Red : Tone.Faint, 0, 5);
        }

        private void Rows(Sketch s, int count, double top, params (string name, IReadOnlyList<int> v, Tone tone, bool show)[] rows)
        {
            const double left = -1.75, width = 4.2;
            for (var i = 0; i <= count; i++) s.Line(left + width * i / count, top + 0.15, left + width * i / count, top - 0.52 * rows.Length + 0.1, Tone.Cell, 0.012);
            for (var k = 0; k < rows.Length; k++)
            {
                var low = top - 0.52 * (k + 1) + 0.14;
                s.Text(rows[k].name, left - 0.12, low + 0.15, 0.16, rows[k].tone, 1, 0.85);
                if (rows[k].show) s.Digital(rows[k].v, left, low, width / count, 0.3, rows[k].tone);
                else s.Text("?", left + width / 2, low + 0.15, 0.22, rows[k].tone);
            }
        }

        private void SrLatch(Sketch s, LogicResult r, bool answers)
        {
            const double x = -0.4, up = 1.45, dn = 0.55;
            s.Nor(x, up, Tone.Ink); s.Nor(x, dn, Tone.Ink);
            s.Wire(Tone.Sky, (-1.5, up + 0.15), (x + 0.06, up + 0.15)); s.Wire(Tone.Sky, (-1.5, dn - 0.15), (x + 0.06, dn - 0.15));
            s.Text("R", -1.65, up + 0.15, 0.2, Tone.Sky); s.Text("S", -1.65, dn - 0.15, 0.2, Tone.Sky);
            s.Wire(Tone.Orange, (x + 0.74, up), (1.3, up)); s.Wire(Tone.Green, (x + 0.74, dn), (1.3, dn));
            s.Text("Q", 1.48, up, 0.2, Tone.Orange); s.Text("¬Q", 1.52, dn, 0.2, Tone.Green);
            // たすきがけの帰還
            s.Joint(0.6, up, Tone.Orange); s.Joint(0.8, dn, Tone.Green);
            s.Wire(Tone.Orange, (0.6, up), (0.6, 1.1), (x - 0.25, 0.88), (x - 0.25, dn + 0.15), (x + 0.06, dn + 0.15));
            s.Wire(Tone.Green, (0.8, dn), (0.8, 0.9), (x - 0.25, 1.12), (x - 0.25, up - 0.15), (x + 0.06, up - 0.15));
            Rows(s, Slots, 0.12, ("S", r.S, Tone.Sky, true), ("R", r.R, Tone.Sky, true), ("Q", r.LatchOut.Select(q => q.q).ToList(), Tone.Orange, answers), ("¬Q", r.LatchOut.Select(q => q.notQ).ToList(), Tone.Green, answers));
        }

        private void DFlip(Sketch s, LogicResult r, bool answers)
        {
            s.Frame(0, 1.35, 1.0, 0.95, Tone.Ink);
            s.Text("D", -0.35, 1.6, 0.19); s.Text("Q", 0.35, 1.6, 0.19); s.Path(new[] { (-0.5, 1.2), (-0.35, 1.1), (-0.5, 1.0) }, Tone.Ink, 0.025);
            s.Wire(Tone.Sky, (-1.2, 1.6), (-0.5, 1.6)); s.Wire(Tone.Mark, (-1.2, 1.1), (-0.5, 1.1)); s.Wire(Tone.Orange, (0.5, 1.6), (1.2, 1.6));
            s.Text(Text("board.clock"), -1.3, 1.1, 0.16, Tone.Mark, 1, 1.2); s.Text(Text("board.edges"), 0.65, 1.1, 0.14, Tone.Faint, -1, 1.95);
            Rows(s, HalfCycles, 0.55, (Text("board.clk"), Enumerable.Range(0, HalfCycles).Select(i => i % 2).ToList(), Tone.Mark, true), ("D", r.D, Tone.Sky, true), ("Q", r.Flip, Tone.Orange, answers), (Text("board.latch"), r.Transparent, Tone.Faint, answers));
            for (var i = 0; i < HalfCycles / 2; i++) { var x = -1.75 + 4.2 * (2 * i + 1) / HalfCycles; s.Line(x, 0.2, x, -0.9, Tone.Red, 0.012); }
        }

        private void Counter(Sketch s, LogicResult r, bool answers)
        {
            for (var i = 0; i < r.N; i++)
            {
                var x = (r.N - 1) * 0.55 - 1.1 * i;
                var bit = r.Count >> i & 1;
                s.Cell(answers ? bit.ToString() : "?", x, 1.3, 0.8, 0.75, answers && bit == 1 ? Tone.Blue : Tone.Cell, 0.36, name: "Bit" + i);
                s.Frame(x, 1.3, 0.8, 0.75, Tone.Faint); s.Text("Q_" + i, x, 1.8, 0.16, Tone.Faint);
            }
            s.Text(answers ? r.Clocks + " mod " + (1 << r.N) + " = " + r.Count : r.Clocks + " mod " + (1 << r.N) + " = ?", 0, 0.65, 0.22, Tone.Ink, 0, 4.5);
            // 今までの 16 回ぶんのタイミング図
            var from = System.Math.Max(0, r.Clocks - 15);
            var rows = new List<(string, IReadOnlyList<int>, Tone, bool)>();
            for (var i = 0; i < r.N; i++) { var k = i; rows.Add(("Q_" + i, Enumerable.Range(from, 16).Select(t => t > r.Clocks ? 0 : FlipFlops.Count(r.N, t) >> k & 1).Take(System.Math.Min(16, r.Clocks - from + 1)).ToList(), i % 2 == 0 ? Tone.Orange : Tone.Green, answers)); }
            const double left = -1.75, width = 4.2;
            for (var k = 0; k < rows.Count; k++)
            {
                var low = 0.32 - 0.5 * (k + 1) + 0.1;
                s.Text(rows[k].Item1, left - 0.12, low + 0.14, 0.16, rows[k].Item3, 1, 0.8);
                s.Line(left, low, left + width, low, Tone.Cell, 0.012);
                if (answers) s.Digital(rows[k].Item2, left, low, width / 16, 0.28, rows[k].Item3); else s.Text("?", left + width / 2, low + 0.14, 0.2, rows[k].Item3);
            }
            s.Text(Text("board.counts").Replace("{a}", from.ToString()).Replace("{b}", r.Clocks.ToString()), 0.35, -1.88, 0.14, Tone.Faint, 0, 4.4);
        }

        protected override string Keys => @"result.map:x,n result.add:s,x,c,o result.store:q result.badlatch:q result.count:b,x step.canonical:x,n step.groups:x step.minimal:x step.nand:x stage.title:i stage.text:a,b,c,s,o
            step.unsigned:x,c,s step.signed:a,b,s step.overflow:a,b,s step.delay:n step.srrule step.srlist:x step.srbad step.srgood step.drule step.dlist:x step.dcompare:n step.modulus:n,m step.count:k,m,x,b step.divide:m
            word.none word.cells:n word.unknown word.constant word.yes word.no word.edge:n,d fact.literals:n board.edge board.adder board.carry board.overflow board.fits board.clock board.edges board.clk board.latch board.counts:a,b
            choice.up choice.same choice.down choice.zero choice.one choice.neither choice.carry choice.overflow choice.both change.cell:row,a,b change.time:name,t,a,b";

        protected override string ChangeText(string f, IReadOnlyDictionary<string, int> before, IReadOnlyDictionary<string, int> after)
        {
            if (Fields.First(x => x.Id == f).Kind != LabFieldKind.Bits) return base.ChangeText(f, before, after);
            var i = Enumerable.Range(0, HalfCycles).First(k => (before[f] >> k & 1) != (after[f] >> k & 1));
            string a = (before[f] >> i & 1).ToString(), b = (after[f] >> i & 1).ToString();
            return f == "table" ? Fill("change.cell", "row", Row(Cell(i)), "a", a, "b", b) : Fill("change.time", "name", f.ToUpperInvariant(), "t", f == "d" ? i / 2 + 1 + (i % 2 == 0 ? " 前" : " 後") : "t" + (i + 1), "a", a, "b", b);
        }

        private static LogicResult R(object r) => (LogicResult)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string Q(double x) => "Q = " + Num.Plain(x);
                string Bit(double x) => x == 1 ? "one" : "zero";
                var bits = new[] { "zero", "one" };
                double Last(object r) => R(r).Latch ? R(r).LatchOut[Slots - 1].q : R(r).Flip[HalfCycles - 1];
                return new[]
                {
                    // 1 のマスを 1 つ増やす
                    new Change("terms", v => { var i = Enumerable.Range(0, 8).FirstOrDefault(k => (v["table"] >> k & 1) == 0); return With(v, "table", v["table"] | 1 << i); }, r => R(r).Terms.Sum(t => t.Literals), x => Fill("fact.literals", "n", Num.Plain(x)), v => v["mode"] == 0 && v["table"] != 255, Moves, (a, b) => Move(R(a).Terms.Sum(t => t.Literals), R(b).Terms.Sum(t => t.Literals))),
                    new Change("carryin", v => With(v, "cin", 1 - v["cin"]), r => R(r).Adder.CarryOut, x => Text("board.carry") + " " + Num.Plain(x), Mode(1), bits, (a, b) => Bit(R(b).Adder.CarryOut)),
                    new Change("operand", v => With(v, "b", v["b"] ^ 8), r => R(r).Adder.Sum, x => Num.Plain(x), Mode(1), new[] { "neither", "carry", "overflow", "both" }, (a, b) => Kind(R(b).Adder)),
                    new Change("reset", v => With(v, "r", v["r"] | 1 << Slots - 1, "s", v["s"] & ~(1 << Slots - 1)), Last, x => x < 0 ? "Q = " + Text("word.unknown") : Q(x), v => v["mode"] == 2 && v["ff"] == 0 && (v["r"] >> Slots - 1 & 1) == 0 && (v["s"] >> Slots - 1 & 1) == 0, bits, (a, b) => Bit(Last(b))),
                    new Change("latchset", v => With(v, "s", v["s"] | 1 << 6), Last, x => x < 0 ? "Q = " + Text("word.unknown") : Q(x), v => v["mode"] == 2 && v["ff"] == 0 && (v["s"] >> 6 & 1) == 0 && (v["r"] >> 6 & 3) == 2, bits, (a, b) => Bit(Last(b))),
                    new Change("late", v => With(v, "d", v["d"] ^ 1 << HalfCycles - 1), Last, Q, v => v["mode"] == 2 && v["ff"] == 1, bits, (a, b) => Bit(Last(b))),
                    new Change("early", v => With(v, "d", v["d"] ^ 1 << HalfCycles - 2), Last, Q, v => v["mode"] == 2 && v["ff"] == 1, bits, (a, b) => Bit(Last(b))),
                    new Change("clock", v => With(v, "clocks", v["clocks"] + 1), r => R(r).Count, x => Num.Plain(x), Mode(3), new[] { "up", "zero" }, (a, b) => R(b).Count == 0 ? "zero" : "up"),
                    new Change("around", v => With(v, "clocks", v["clocks"] + 16), r => R(r).Count, x => Num.Plain(x), Mode(3), Moves, (a, b) => Move(R(a).Count, R(b).Count)),
                };
            }
        }

        private static string Kind(RippleAdder a) => a.CarryOut == 1 ? a.Overflow ? "both" : "carry" : a.Overflow ? "overflow" : "neither";

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("simplify", "rows", "canonical,partial,flip"), ("add", "a,b", "wide,digit,carry"), ("overflow", "a,b", "wrong"), ("flipflop", "d", "copy,late,flip"), ("counter", "n,k", "real,off,limit"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "simplify":
                {
                    // まとめると短くなる表だけを出す
                    var table = Draw(() => rng.Next(1, 255), t => { var m = SumOfProducts.Minimal(t); return SumOfProducts.Ones(t) >= 2 && m.Count <= 2 && m.Count < SumOfProducts.Ones(t); });
                    var best = SumOfProducts.Minimal(table);
                    // 1 の行を 1 つ落とした式・変数を 1 つ反転した式は、別の関数になる
                    var drop = Enumerable.Range(0, 8).Where(r => (table >> r & 1) == 1).Select(r => table & ~(1 << r)).First();
                    var turned = best.Select((t, i) => i == 0 ? new ProductTerm(t.Care, t.Value ^ (t.Care & -t.Care)) : t).ToList();
                    string F(IReadOnlyList<ProductTerm> t) => "Y = " + SumOfProducts.Text(t);
                    return TextQuestion(kind, seed, rng, Fill("exercise.simplify.prompt", "rows", string.Join("、", Enumerable.Range(0, 8).Where(r => (table >> r & 1) == 1).Select(Row))), null, F(best),
                        new[] { ("canonical", F(SumOfProducts.Canonical(table))), ("partial", F(SumOfProducts.Minimal(drop))), ("flip", F(turned)) }, best.Select(t => SumOfProducts.Text(new[] { t }) + "：" + string.Join("、", Enumerable.Range(0, 8).Where(t.Covers).Select(Row))));
                }
                case "add":
                {
                    int a = rng.Next(6, 16), b = rng.Next(6, 16);
                    if (a + b < 16) b = 16 - a + rng.Next(0, a);
                    var s = new RippleAdder(Bits, a, b, 0);
                    return TextQuestion(kind, seed, rng, Fill("exercise.add.prompt", "a", Binary(a, Bits), "b", Binary(b, Bits)), null, Binary(s.Sum, Bits), new[] { ("wide", Binary(s.Sum + 16, 5)), ("digit", Binary(a ^ b, Bits)), ("carry", Binary(a | b, Bits)) },
                        new[] { a + " + " + b + " = " + (a + b) + " = " + Binary(a + b, 5), Text("exercise.add.hint3") });
                }
                case "overflow":
                {
                    int a = rng.Next(0, 16), b = rng.Next(0, 16);
                    var s = new RippleAdder(Bits, a, b, 0);
                    var ids = new[] { "neither", "carry", "overflow", "both" };
                    var correct = Kind(s);
                    return ChoiceQuestion(kind, seed, Fill("exercise.overflow.prompt", "a", Binary(a, Bits), "b", Binary(b, Bits)), null, ids, correct,
                        new[] { a + " + " + b + " = " + (a + b), Num.Plain(RippleAdder.Signed(a, Bits)) + " + " + Num.Plain(RippleAdder.Signed(b, Bits)) + " = " + Num.Plain(RippleAdder.Signed(a, Bits) + RippleAdder.Signed(b, Bits)) }, ids.Where(x => x != correct).ToDictionary(x => x, x => "wrong"));
                }
                case "flipflop":
                {
                    var d = Draw(() => rng.Next(1, 63), x => { var v = List(x, 6); return v.Distinct().Count() > 1 && v[0] == 1; });
                    var bits = List(d, 6);
                    string S(IEnumerable<int> x) => string.Join(" ", x);
                    return TextQuestion(kind, seed, rng, Fill("exercise.flipflop.prompt", "d", S(bits)), null, S(bits), new[] { ("late", S(new[] { 0 }.Concat(bits.Take(5)))), ("flip", S(bits.Select(x => 1 - x))), ("copy", S(bits.Select((x, i) => bits.Take(i + 1).Sum() % 2))) }, new[] { Text("exercise.flipflop.hint3") });
                }
                default:
                {
                    int n = rng.Next(2, 5), m = 1 << n, k = rng.Next(m + 1, 5 * m);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.counter.prompt", "n", n.ToString(), "k", k.ToString()), null, k % m, x => Num.Plain(x), new[] { ("real", (double)k), ("off", (k + m - 1) % m), ("limit", k % (m - 1)) }, new[] { k + " = " + m + " × " + k / m + " + " + k % m });
                }
            }
        }
    }

    /// <summary>「論理回路」の計算結果。</summary>
    public sealed class LogicResult
    {
        public LogicResult(IReadOnlyDictionary<string, int> v)
        {
            int[] L(string f, int n) => Enumerable.Range(0, n).Select(i => v[f] >> i & 1).ToArray();
            Mode = v["mode"];
            TruthTable = LogicLesson.Table(v["table"]); Terms = SumOfProducts.Minimal(TruthTable);
            Adder = new RippleAdder(LogicLesson.Bits, v["a"], v["b"], v["cin"]);
            Latch = v["ff"] == 0; S = L("s", LogicLesson.Slots); R = L("r", LogicLesson.Slots); D = L("d", LogicLesson.HalfCycles);
            LatchOut = FlipFlops.SrLatch(S, R); Flip = FlipFlops.D(D); Transparent = FlipFlops.DLatch(D);
            N = v["n"]; Clocks = v["clocks"]; Count = FlipFlops.Count(N, Clocks);
        }

        public int Mode { get; }
        public int TruthTable { get; }
        public IReadOnlyList<ProductTerm> Terms { get; }
        public RippleAdder Adder { get; }
        public bool Latch { get; }
        public IReadOnlyList<int> S { get; }
        public IReadOnlyList<int> R { get; }
        public IReadOnlyList<int> D { get; }
        public IReadOnlyList<(int q, int notQ)> LatchOut { get; }
        public bool Forbidden => S.Zip(R, (a, b) => a + b).Any(x => x == 2);
        public IReadOnlyList<int> Flip { get; }
        public IReadOnlyList<int> Transparent { get; }
        public int N { get; }
        public int Clocks { get; }
        public int Count { get; }
    }
}
