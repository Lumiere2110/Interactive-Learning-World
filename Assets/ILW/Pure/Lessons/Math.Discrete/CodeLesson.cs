using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Math.Information;
using ILW.Models.Math.Numbers;
using ILW.Plots;

namespace ILW.Lessons.Math.Discrete
{
    public enum CodeCase { Huffman, Parity, Hamming }

    /// <summary>「情報量と符号理論」。出現回数からエントロピーとハフマン符号を求め、パリティとハミング符号で誤りを見つける・直す。設計：docs/S6_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class CodeLesson : LabLesson
    {
        public const string IdText = "math.information.codes";
        public const int Symbols = 6;

        public CodeLesson() : base(IdText, new[] { LabField.Option("mode", "setup", 3) }
            .Concat(Enumerable.Range(0, Symbols).Select(i => new LabField("w" + i, "setup", 0, 20, v => v + " 回")))
            .Concat(new[]
            {
                LabField.Bits("data", "setup", 4, 7, v => 4, (i, on, v) => on ? "1" : "0"),
                LabField.Bits("flip", "setup", 7, 7, v => v["mode"] == 1 ? 5 : 7, (i, on, v) => (i + 1).ToString()),
            }).ToList()) { }

        public static string Letter(int i) => ((char)('A' + i)).ToString();
        public static IReadOnlyDictionary<string, int> Weights(params int[] w) =>
            Set(new object[] { "mode", 0 }.Concat(Enumerable.Range(0, Symbols).SelectMany(i => new object[] { "w" + i, i < w.Length ? w[i] : 0 })).Concat(new object[] { "data", BitsOf("1011"), "flip", 0 }).ToArray());
        /// <summary>送るデータ（左から）と、伝わる途中で反転する位置（1 から）。</summary>
        public static IReadOnlyDictionary<string, int> Send(CodeCase mode, string data, params int[] flips) => With(Weights(4, 2, 1, 1), "mode", (int)mode, "data", BitsOf(data), "flip", flips.Sum(p => 1 << (p - 1)));
        private static int BitsOf(string s) => Enumerable.Range(0, s.Length).Sum(i => s[i] == '1' ? 1 << i : 0);
        internal static string TextOf(int bits, int count) => string.Concat(Enumerable.Range(0, count).Select(i => (bits >> i & 1) != 0 ? '1' : '0'));

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("halves", Weights(4, 2, 1, 1)), new LabPreset("equal", Weights(3, 3, 3, 3)), new LabPreset("skewed", Weights(12, 3, 2, 1, 1, 1)),
            new LabPreset("parity", Send(CodeCase.Parity, "1011")), new LabPreset("hamming", Send(CodeCase.Hamming, "1011")), new LabPreset("double", Send(CodeCase.Hamming, "1011", 3, 5)),
        };

        public override bool Uses(string id, IReadOnlyDictionary<string, int> v) => id == "mode" || (id[0] == 'w') == (v["mode"] == 0);

        protected override string CombinationProblem(IReadOnlyDictionary<string, int> v) =>
            v["mode"] == 0 && Enumerable.Range(0, Symbols).All(i => v["w" + i] == 0) ? Text("problem.empty") : null;

        private static string D(double x, int digits = 3) => x.ToString("0." + new string('#', digits), CultureInfo.InvariantCulture);
        /// <summary>情報量の値。有限小数にならないものは「約」を付ける。</summary>
        public static string Bits(double x) => (System.Math.Abs(x * 1000 - System.Math.Round(x * 1000)) < 1e-9 ? "" : "約 ") + D(x);

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new CodeResult(v);
            var steps = new List<CalculationStep>();
            void Add(string title, string text) => steps.Add(new CalculationStep(Text("step." + title + ".title"), text));
            if (r.Case == CodeCase.Huffman)
            {
                var used = r.Used;
                Add("self", string.Join("\n", used.Select(i => Fill("step.self.row", "s", Letter(i), "p", r.P(i).ToString(), "bits", Bits(Entropy.SelfInformation(r.P(i)))))));
                Add("entropy", Fill("step.entropy.text", "h", Bits(r.H)));
                string Set(HuffmanNode n) => string.Concat(Leaves(n).OrderBy(x => x).Select(Letter));
                Add("merge", r.Code.Merges.Count == 0 ? Text("step.merge.one") : string.Join("\n", r.Code.Merges.Select((m, i) => Fill("step.merge.row", "n", (i + 1).ToString(), "a", Set(m.Zero), "wa", m.Zero.Weight.ToString(), "b", Set(m.One), "wb", m.One.Weight.ToString(), "w", m.Weight.ToString()))));
                Add("average", Fill("step.average.text", "sum", string.Join(" + ", used.Select(i => r.Weights[i] + " × " + r.Code.Codes[i].Length)), "total", r.Total.ToString(), "l", Average(r)));
                Add("compare", Fill("step.compare.text", "fixed", r.FixedLength.ToString(), "kinds", used.Count.ToString(), "kraft", HuffmanCode.KraftSum(used.Select(i => r.Code.Codes[i].Length)).ToString()));
                return (r, steps);
            }
            Add("encode", Fill(r.Case == CodeCase.Parity ? "step.encode.parity" : "step.encode.hamming", "data", r.Data, "word", r.Sent, "ones", r.Data.Count(c => c == '1').ToString()));
            Add("receive", r.Flips.Count == 0 ? Fill("step.receive.none", "word", r.Received) : Fill("step.receive.text", "word", r.Received, "list", string.Join("・", r.Flips)));
            if (r.Case == CodeCase.Parity) Add("count", Fill("step.count.text", "ones", r.Received.Count(c => c == '1').ToString(), "ok", Text(ErrorCodes.ParityHolds(r.Received) ? "word.even" : "word.odd")));
            else
            {
                Add("checks", string.Join("\n", new[] { 1, 2, 4 }.Select(p => Fill("step.checks.row", "p", p.ToString(), "places", string.Join("・", Hamming74.Covered(p)), "ones", Hamming74.Covered(p).Count(q => r.Received[q - 1] == '1').ToString(), "ok", Text((r.Syndrome & p) == 0 ? "word.even" : "word.odd")))));
                Add("correct", r.Syndrome == 0 ? Text("step.correct.none") : Fill("step.correct.text", "s", r.Syndrome.ToString(), "word", r.Corrected, "data", Hamming74.Data(r.Corrected)));
            }
            Add("verdict", Text("verdict." + r.Verdict));
            return (r, steps);
        }

        private static IEnumerable<int> Leaves(HuffmanNode n) => n.IsLeaf ? new[] { n.Symbol } : Leaves(n.Zero).Concat(Leaves(n.One));
        /// <summary>平均の長さ（割り切れない分数は小数も書く）。</summary>
        public static string Average(CodeResult r)
        {
            var l = r.Code.AverageLength;
            return l.Denominator.IsOne ? l.ToString() : l + "（" + Bits(l.ToDouble()) + "）";
        }

        public override string ResultText(object result)
        {
            var r = (CodeResult)result;
            if (r.Case == CodeCase.Huffman) return Fill("result.huffman", "h", Bits(r.H), "l", Average(r), "fixed", r.FixedLength.ToString());
            return Fill("result.send", "sent", r.Sent, "received", r.Received, "verdict", Text("choice." + r.Verdict));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (CodeResult)result;
            // A の割合だけを変え、ほかの記号どうしの比は保つ
            if (r.Case != CodeCase.Huffman || r.Weights.Skip(1).Sum() == 0) return new PlotData[0];
            var rest = Entropy.Of(r.Weights.Skip(1).ToArray());
            double H(double percent) { var q = percent / 100; double Term(double p) => p <= 0 ? 0 : -p * System.Math.Log(p, 2); return Term(q) + Term(1 - q) + (1 - q) * rest; }
            var series = PlotSeries.Of("H", H, 0, 100);
            return new[] { new PlotData(Text("plot.title"), new PlotAxis(Text("plot.x"), 0, 100), PlotAxis.Covering(Text("plot.y"), series.Points.Select(p => p.y)), new[] { series }, new[] { new PlotMarker(100.0 * r.Weights[0] / r.Total, r.H, Text("plot.now")) }) };
        }

        protected override IEnumerable<string> TextKeys => new[]
        {
            "problem.empty", "word.even", "word.odd", "result.huffman:h,l,fixed", "result.send:sent,received,verdict",
            "step.self.title", "step.self.row:s,p,bits", "step.entropy.title", "step.entropy.text:h", "step.merge.title", "step.merge.one", "step.merge.row:n,a,wa,b,wb,w", "step.average.title", "step.average.text:sum,total,l", "step.compare.title", "step.compare.text:fixed,kinds,kraft",
            "step.encode.title", "step.encode.parity:data,word,ones", "step.encode.hamming:data,word,ones", "step.receive.title", "step.receive.none:word", "step.receive.text:word,list", "step.count.title", "step.count.text:ones,ok",
            "step.checks.title", "step.checks.row:p,places,ones,ok", "step.correct.title", "step.correct.none", "step.correct.text:s,word,data", "step.verdict.title",
            "verdict.clean", "verdict.found", "verdict.missed", "verdict.fixed", "verdict.wrong", "choice.clean", "choice.found", "choice.missed", "choice.fixed", "choice.wrong", "choice.up", "choice.same", "choice.down",
            "fact.entropy:x", "fact.average:x", "plot.title", "plot.x", "plot.y", "plot.now",
            "board.symbol", "board.count", "board.p", "board.self", "board.code", "board.tree", "board.sent", "board.received", "board.fixed", "board.check:p", "board.data", "board.parity", "board.ones:n",
        };

        private static CodeResult R(object r) => (CodeResult)r;
        private static readonly string[] Moves = { "up", "same", "down" }, ParityEnds = { "clean", "found", "missed" }, HammingEnds = { "clean", "fixed", "wrong", "missed" };

        protected override string ChangeText(string id, IReadOnlyDictionary<string, int> before, IReadOnlyDictionary<string, int> after)
        {
            if (id == "data") return Label(id) + "：" + TextOf(before[id], 4) + " → " + TextOf(after[id], 4);
            if (id != "flip") return base.ChangeText(id, before, after);
            string Places(int bits) => bits == 0 ? "なし" : string.Join("・", Enumerable.Range(1, 7).Where(p => (bits >> (p - 1) & 1) != 0)) + " 番目";
            return Label(id) + "：" + Places(before[id]) + " → " + Places(after[id]);
        }

        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string Move(double a, double b) => System.Math.Abs(a - b) < 1e-9 ? "same" : b > a ? "up" : "down";
                double H(object r) => R(r).H;
                double L(object r) => R(r).Code?.AverageLength.ToDouble() ?? 0;
                Change Weight(string key, string fact, Func<object, double> value, Func<int[], int[]> next) => new Change(key, v =>
                {
                    var w = next(Enumerable.Range(0, Symbols).Select(i => v["w" + i]).ToArray());
                    return w == null || w.Max() > 20 ? null : Weights(w);
                }, value, x => Fill("fact." + fact, "x", Bits(x)), v => v["mode"] == 0, Moves, (a, b) => Move(value(a), value(b)));
                Change Error(string key, CodeCase mode, string[] ends, params int[] places) => new Change(key, v =>
                {
                    var f = v["flip"];
                    foreach (var p in places) if ((f >> (p - 1) & 1) == 0) { f |= 1 << (p - 1); break; }
                    return f == v["flip"] ? null : With(v, "flip", f);
                }, r => Array.IndexOf(ends, R(r).Verdict), x => x < 0 ? "" : Text("choice." + ends[(int)x]), v => v["mode"] == (int)mode, ends, (a, b) => R(b).Verdict);
                return new[]
                {
                    Weight("even", "entropy", H, w => { var used = w.Where(x => x > 0).ToList(); return used.Distinct().Count() < 2 ? null : w.Select(x => x > 0 ? 3 : 0).ToArray(); }),
                    Weight("scale", "entropy", H, w => w.Select(x => x * 2).ToArray()),
                    Weight("heavy", "average", L, w => w[0] == 0 || w[0] * 4 > 20 || w.Count(x => x > 0) < 3 ? null : new[] { w[0] * 4 }.Concat(w.Skip(1)).ToArray()),
                    Weight("newer", "entropy", H, w => { var i = Array.IndexOf(w, 0); if (i < 0) return null; w[i] = 1; return w; }),
                    Error("onebit", CodeCase.Parity, ParityEnds, 2),
                    new Change("twobits", v => v["flip"] != 0 ? null : With(v, "flip", 0b00110), r => Array.IndexOf(ParityEnds, R(r).Verdict), x => x < 0 ? "" : Text("choice." + ParityEnds[(int)x]), v => v["mode"] == 1, ParityEnds, (a, b) => R(b).Verdict),
                    Error("damage", CodeCase.Hamming, HammingEnds, 5, 6, 7), 
                    new Change("checkbit", v => v["flip"] != 0 ? null : With(v, "flip", 1), r => Array.IndexOf(HammingEnds, R(r).Verdict), x => x < 0 ? "" : Text("choice." + HammingEnds[(int)x]), v => v["mode"] == 2, HammingEnds, (a, b) => R(b).Verdict),
                    new Change("undo", v => v["flip"] == 0 || (v["flip"] & v["flip"] - 1) == 0 ? null : With(v, "flip", v["flip"] & v["flip"] - 1), r => Array.IndexOf(HammingEnds, R(r).Verdict), x => x < 0 ? "" : Text("choice." + HammingEnds[(int)x]), v => v["mode"] == 2, HammingEnds, (a, b) => R(b).Verdict),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("self", "a,b", "product,one,count"), ("entropy", "list", "fixed,plain,longest"), ("huffman", "list", "fixed,unary,total"), ("distance", "words", "most,first,ones"), ("ability", "d", "find,exact,half"), ("hamming", "word", "raw,mirror,front"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            string Count(double x) => D(x) + " ビット";
            switch (kind)
            {
                case "self":
                {
                    var (a, b) = Draw(() => (rng.Next(1, 7), rng.Next(1, 7)), t => new[] { t.Item1 + t.Item2, t.Item1 * t.Item2, System.Math.Max(t.Item1, t.Item2), 1 << (t.Item1 + t.Item2) }.Distinct().Count() == 4);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.self.prompt", "a", "1/" + (1 << a), "b", "1/" + (1 << b)), null, a + b, Count,
                        new[] { ("product", (double)(a * b)), ("one", System.Math.Max(a, b)), ("count", 1 << (a + b)) }, new[] { "−log2(1/" + (1 << a) + ") = " + a + "、−log2(1/" + (1 << b) + ") = " + b, a + " + " + b + " = " + (a + b) });
                }
                case "entropy":
                {
                    // 確率が 1/2 の累乗だけの分布（計算がきれいになる）
                    var set = new[] { new[] { 1, 2, 2 }, new[] { 1, 2, 3, 3 }, new[] { 1, 3, 3, 3, 3 }, new[] { 2, 2, 2, 3, 3 }, new[] { 1, 2, 3, 4, 4 }, new[] { 1, 2, 4, 4, 4, 4 }, new[] { 1, 3, 3, 3, 4, 4 }, new[] { 2, 2, 3, 3, 3, 3 } };
                    var e = set[rng.Next(0, set.Length)].ToArray();
                    rng.Shuffle(e);
                    var h = e.Sum(x => x / (double)(1 << x));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.entropy.prompt", "list", string.Join("、", e.Select((x, i) => Letter(i) + "：1/" + (1 << x)))), null, h, x => Bits(x) + " ビット",
                        new[] { ("fixed", System.Math.Log(e.Length, 2)), ("plain", e.Average()), ("longest", e.Max()) }, new[] { string.Join(" + ", e.Select(x => "1/" + (1 << x) + " × " + x)) + " = " + D(h) });
                }
                case "huffman":
                {
                    var v = Draw(() => Weights(Enumerable.Range(0, rng.Next(4, 6)).Select(_ => rng.Next(1, 13)).ToArray()), x =>
                    {
                        var c = new CodeResult(x);
                        return new[] { Total(c), c.Total * c.FixedLength, Unary(c), c.Total }.Distinct().Count() == 4;
                    });
                    var r = new CodeResult(v);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.huffman.prompt", "list", string.Join("、", r.Used.Select(i => Letter(i) + "：" + r.Weights[i] + " 回"))), null, Total(r), Count,
                        new[] { ("fixed", (double)r.Total * r.FixedLength), ("unary", Unary(r)), ("total", r.Total) }, new[] { string.Join(" + ", r.Used.Select(i => r.Weights[i] + " × " + r.Code.Codes[i].Length)) + " = " + Total(r) });
                }
                case "distance":
                {
                    var words = Draw(() => Enumerable.Range(0, 4).Select(_ => TextOf(rng.Next(0, 64), 6)).ToArray(), w => w.Distinct().Count() == 4 && ErrorCodes.MinimumDistance(w) is int d && d >= 1 && new[] { d, Most(w), ErrorCodes.Distance(w[0], w[1]), Ones(w) }.Distinct().Count() >= 3);
                    var least = ErrorCodes.MinimumDistance(words);
                    var pair = (from i in Enumerable.Range(0, 4) from j in Enumerable.Range(i + 1, 3 - i) where ErrorCodes.Distance(words[i], words[j]) == least select words[i] + " と " + words[j]).First();
                    return ValueQuestion(kind, seed, rng, Fill("exercise.distance.prompt", "words", string.Join("、", words)), null, least, x => D(x),
                        new[] { ("most", (double)Most(words)), ("first", ErrorCodes.Distance(words[0], words[1])), ("ones", Ones(words)) }, new[] { pair + "：" + least });
                }
                case "ability":
                {
                    var d = rng.Next(3, 10);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.ability.prompt", "d", d.ToString()), null, (d - 1) / 2, x => D(x) + " 個", new[] { ("find", (double)(d - 1)), ("exact", d), ("half", (d + 2) / 2) }, new[] { "(" + d + " − 1) ÷ 2 → " + (d - 1) / 2 });
                }
                default:
                {
                    var v = Draw(() => Send(CodeCase.Hamming, TextOf(rng.Next(0, 16), 4), rng.Next(1, 8)), x =>
                    {
                        var c = new CodeResult(x);
                        return new[] { c.Data, Hamming74.Data(c.Received), Mirror(c), c.Corrected.Substring(0, 4) }.Distinct().Count() >= 3;
                    });
                    var r = new CodeResult(v);
                    return TextQuestion(kind, seed, rng, Fill("exercise.hamming.prompt", "word", r.Received), null, r.Data, new[] { ("raw", Hamming74.Data(r.Received)), ("mirror", Mirror(r)), ("front", r.Corrected.Substring(0, 4)) },
                        new[] { Fill("step.correct.text", "s", r.Syndrome.ToString(), "word", r.Corrected, "data", r.Data) });
                }
            }
        }

        private static int Total(CodeResult r) => r.Used.Sum(i => r.Weights[i] * r.Code.Codes[i].Length);
        /// <summary>多い順に 1, 2, 3, …, n − 1, n − 1 桁にしたときの合計。</summary>
        private static int Unary(CodeResult r) => r.Used.Select(i => r.Weights[i]).OrderByDescending(w => w).Select((w, i) => w * System.Math.Min(i + 1, r.Used.Count - 1)).Sum();
        private static int Most(string[] w) => (from a in w from b in w select ErrorCodes.Distance(a, b)).Max();
        private static int Ones(string[] w) => w.Min(x => x.Count(c => c == '1'));
        /// <summary>位置を右から数えてしまったときの答え。</summary>
        private static string Mirror(CodeResult r) => Hamming74.Data(ErrorCodes.Flip(r.Received, 8 - r.Syndrome));
    }

    /// <summary>「情報量と符号理論」の計算結果。</summary>
    public sealed class CodeResult
    {
        public CodeResult(IReadOnlyDictionary<string, int> v)
        {
            Case = (CodeCase)v["mode"];
            if (Case == CodeCase.Huffman)
            {
                Weights = Enumerable.Range(0, CodeLesson.Symbols).Select(i => v["w" + i]).ToArray();
                Used = Enumerable.Range(0, CodeLesson.Symbols).Where(i => Weights[i] > 0).ToList();
                Total = Weights.Sum();
                Code = new HuffmanCode(Weights);
                H = Entropy.Of(Weights);
                FixedLength = 1;
                while (1 << FixedLength < Used.Count) FixedLength++;
                return;
            }
            Data = CodeLesson.TextOf(v["data"], 4);
            Sent = Case == CodeCase.Parity ? Data + ErrorCodes.EvenParity(Data) : Hamming74.Encode(Data);
            Flips = Enumerable.Range(1, Sent.Length).Where(p => (v["flip"] >> (p - 1) & 1) != 0).ToList();
            Received = Flips.Aggregate(Sent, ErrorCodes.Flip);
            if (Case == CodeCase.Parity) { Verdict = Flips.Count == 0 ? "clean" : ErrorCodes.ParityHolds(Received) ? "missed" : "found"; return; }
            Syndrome = Hamming74.Syndrome(Received);
            Corrected = Hamming74.Correct(Received);
            Verdict = Flips.Count == 0 ? "clean" : Syndrome == 0 ? "missed" : Corrected == Sent ? "fixed" : "wrong";
        }

        public CodeCase Case { get; }
        public IReadOnlyList<int> Weights { get; }
        /// <summary>1 回以上現れる記号の番号。</summary>
        public IReadOnlyList<int> Used { get; }
        public int Total { get; }
        public Ratio P(int symbol) => new Ratio(Weights[symbol], Total);
        public HuffmanCode Code { get; }
        /// <summary>エントロピー（ビット）。</summary>
        public double H { get; }
        /// <summary>すべて同じ長さにするときの桁数。</summary>
        public int FixedLength { get; }
        public string Data { get; }
        public string Sent { get; }
        public string Received { get; }
        /// <summary>反転した位置（1 から）。</summary>
        public IReadOnlyList<int> Flips { get; }
        public int Syndrome { get; }
        public string Corrected { get; }
        /// <summary>clean＝誤りなし、found＝見つけた、missed＝見のがした、fixed＝正しく直した、wrong＝違う語に直した。</summary>
        public string Verdict { get; }
    }
}
