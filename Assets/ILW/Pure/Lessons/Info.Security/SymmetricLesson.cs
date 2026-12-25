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
    /// <summary>「共通鍵暗号とハッシュ関数」。暗号モード・SHA-256・改ざんの検知・誕生日の問題。設計：docs/S8_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class SymmetricLesson : SketchLesson
    {
        public const string IdText = "info.security.symmetric";

        public SymmetricLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 4), LabField.Option("pattern", "input", 4), new LabField("key", "input", 0, 255, x => x.ToString("X2")) { BigStep = 16 }, new LabField("iv", "input", 0, 255, x => x.ToString("X2")) { BigStep = 16 },
            LabField.Option("word", "input", 4), LabField.Option("edit", "input", 4), LabField.Option("check", "input", 2), LabField.Option("tamper", "input", 4),
            new LabField("bits", "input", 8, 32, x => x + " ビット") { BigStep = 4 }, new LabField("count", "input", 0, Counts.Length - 1, x => Num.Whole(Counts[x]) + " 件") { BigStep = 3 },
        }) { }

        public static readonly long[] Counts = { 2, 5, 10, 20, 50, 100, 200, 500, 1000, 2000, 5000, 10000, 20000, 50000, 100000, 200000 };
        /// <summary>4 × 4 のブロックの模様（全部同じ・横じま・市松・まるの形）。</summary>
        private static readonly string[] Patterns = { "AAAAAAAAAAAAAAAA", "AAAABBBBAAAABBBB", "ABABBABAABABBABA", "ABBAB..BB..BABBA" };
        public static readonly string[] Words = { "apple", "lesson", "2026", "hash" };
        public const string Key = "game-key", Message = "score=5", Changed = "score=9";

        public static int[] Plain(int pattern) => Patterns[pattern].Select(c => c == 'A' ? 0x41 : c == 'B' ? 0x42 : 0x20).ToArray();
        public static string Edited(string w, int edit) => edit == 0 ? w : edit == 1 ? w.Substring(0, w.Length - 1) + (char)(w[w.Length - 1] + 1) : edit == 2 ? w + "." : w + w;

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            switch (v["mode"]) { case 0: return f == "pattern" || f == "key" || f == "iv"; case 1: return f == "word" || f == "edit"; case 2: return f == "check" || f == "tamper"; default: return f == "bits" || f == "count"; }
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "pattern", 3, "key", 0x5A, "iv", 0x3C, "word", 0, "edit", 1, "check", 0, "tamper", 1, "bits", 16, "count", 7);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("shape", Base), new LabPreset("flat", With(Base, "pattern", 0)), new LabPreset("hash", With(Base, "mode", 1)), new LabPreset("plain", With(Base, "mode", 2)), new LabPreset("again", With(Base, "mode", 2, "tamper", 2)),
            new LabPreset("mac", With(Base, "mode", 2, "tamper", 2, "check", 1)), new LabPreset("leak", With(Base, "mode", 2, "tamper", 3, "check", 1)), new LabPreset("birthday", With(Base, "mode", 3)),
        };

        private static string X(int b) => b.ToString("X2");

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new SymmetricResult(v);
            var steps = new List<CalculationStep>();
            switch (r.Mode)
            {
                case 0:
                    steps.Add(Step("ecb", "p", X(r.Plain[0]), "c", X(r.Ecb[0]), "n", r.Plain.Distinct().Count().ToString(), "m", r.Ecb.Distinct().Count().ToString()));
                    steps.Add(Step("cbc", "p", X(r.Plain[0]), "iv", X(r.Iv), "x", X(r.Plain[0] ^ r.Iv), "c", X(r.Cbc[0])));
                    steps.Add(Step("chain", "p", X(r.Plain[1]), "b", X(r.Cbc[0]), "x", X(r.Plain[1] ^ r.Cbc[0]), "c", X(r.Cbc[1]), "m", r.Cbc.Distinct().Count().ToString()));
                    break;
                case 1:
                    steps.Add(Step("first", "t", r.Word, "h", Lines(r.Hash)));
                    steps.Add(Step("second", "t", r.Other, "h", Lines(r.OtherHash)));
                    steps.Add(Step("differ", "d", r.Distance.ToString(), "x", Num.Percent(r.Distance / 256.0)));
                    break;
                case 2:
                    steps.Add(Step(r.Mac ? "tagmac" : "taghash", "m", Message, "t", Short(r.Tag)));
                    steps.Add(Step("way" + r.Tamper, "m", r.Received, "t", Short(r.ReceivedTag)));
                    steps.Add(Step(r.Found ? "found" : "missed", "m", r.Received, "a", Short(r.Computed), "b", Short(r.ReceivedTag)));
                    break;
                default:
                    steps.Add(Step("space", "n", r.Bits.ToString(), "x", Num.Whole(System.Math.Pow(2, r.Bits))));
                    steps.Add(Step("pairs", "k", Num.Whole(r.Count), "x", Num.Whole(r.Count * (r.Count - 1.0) / 2)));
                    steps.Add(Step("chance", "p", Chance(r.Probability)));
                    steps.Add(Step("half", "x", Num.Whole(Birthday.Half(r.Bits))));
                    break;
            }
            return (r, steps);
        }

        private static string Lines(byte[] h) { var s = Sha256.Hex(h); return string.Join("\n", Enumerable.Range(0, 4).Select(i => s.Substring(16 * i, 16))); }
        private static string Short(byte[] h) => Sha256.Hex(h).Substring(0, 8) + "…";
        /// <summary>確率。0% や 100% に丸めない。</summary>
        internal static string Chance(double p) => p >= 1 ? "100%" : p > 0.9999 ? "99.99% より大きい" : p < 1e-4 ? Num.Sig(p * 100, 3) + "%" : Num.Plain(p * 100, "0.##") + "%";

        public override string ResultText(object result)
        {
            var r = (SymmetricResult)result;
            switch (r.Mode)
            {
                case 0: return Fill("result.modes", "p", r.Plain.Distinct().Count().ToString(), "e", r.Ecb.Distinct().Count().ToString(), "c", r.Cbc.Distinct().Count().ToString());
                case 1: return Fill("result.hash", "d", r.Distance.ToString());
                case 2: return Text(r.Tamper == 0 ? "result.fine" : r.Found ? "result.found" : "result.missed");
                default: return Fill("result.birthday", "p", Chance(r.Probability));
            }
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (SymmetricResult)result;
            if (r.Mode != 3) return new PlotData[0];
            var end = System.Math.Max(r.Count, 3 * Birthday.Half(r.Bits));
            var xs = Enumerable.Range(0, 201).Select(i => (long)System.Math.Round(end * i / 200)).Distinct();
            return new[] { Plot("birthday", 0, end, new[] { 0.0, 100 }, new[] { new PlotSeries(Text("plot.birthday.line"), xs.Select(k => ((double)k, 100 * Birthday.Collision(r.Bits, k)))) }, new PlotMarker(r.Count, 100 * r.Probability, Now)) };
        }

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (SymmetricResult)result;
            switch (r.Mode)
            {
                case 0:
                    Grid(s, Text("board.plain"), r.Plain, -1.85, true); Grid(s, "ECB", r.Ecb, 0, answers); Grid(s, "CBC", r.Cbc, 1.85, answers);
                    s.Text(Text("board.samecolor"), 0, -1.35, 0.17, Tone.Faint, 0, 5.2); s.Text(answers ? ResultText(result).Split('\n')[1] : "?", 0, -1.7, 0.19, Tone.Mark, 0, 5.2);
                    break;
                case 1: Bits(s, r, answers); break;
                case 2: Flow(s, r, answers); break;
                default:
                    var end = System.Math.Max(r.Count, 3 * Birthday.Half(r.Bits));
                    var c = s.Chart(-2.0, -1.2, 4.3, 2.6, 0, end, 0, 1.02);
                    c.Axes(); c.Curve(x => Birthday.Collision(r.Bits, (long)x), Tone.Orange, count: 200);
                    c.Line(0, 0.5, end, 0.5, Tone.Faint); c.Dot(r.Count, answers ? r.Probability : 0, Tone.Sky);
                    s.Text("100%", -2.08, 1.35, 0.15, Tone.Faint, 1); s.Text("50%", -2.08, -1.2 + 2.6 * 0.5 / 1.02, 0.15, Tone.Faint, 1); s.Text("0", -2.08, -1.2, 0.15, Tone.Faint, 1);
                    s.Text(Text("board.counts"), 2.3, -1.4, 0.15, Tone.Faint, 1, 2.6); s.Text(Num.Whole(r.Count) + " 件 → " + (answers ? Chance(r.Probability) : "?"), 0, -1.75, 0.22, Tone.Sky, 0, 5);
                    s.Text(Text("board.collision"), 0, 1.7, 0.18, Tone.Ink, 0, 5);
                    break;
            }
        }

        /// <summary>4 × 4 のブロック。2 回以上出る値に、同じ色を付ける（値も書く）。</summary>
        private static void Grid(Sketch s, string title, IReadOnlyList<int> x, double cx, bool show)
        {
            s.Text(title, cx, 1.35, 0.22, Tone.Ink, 0, 1.7);
            var tones = new[] { Tone.Blue, Tone.Orange, Tone.Green, Tone.Red, Tone.Mark, Tone.Sky };
            var repeated = x.GroupBy(b => b).Where(g => g.Count() > 1).OrderByDescending(g => g.Count()).Select(g => g.Key).ToList();
            for (var i = 0; i < 16; i++)
            {
                var k = repeated.IndexOf(x[i]);
                s.Cell(show ? X(x[i]) : "?", cx - 0.63 + 0.42 * (i % 4), 0.85 - 0.42 * (i / 4), 0.42, 0.42, show && k >= 0 && k < tones.Length ? tones[k] : Tone.Cell, 0.17, show && k >= 1 && k < tones.Length ? Tone.Cell : Tone.Ink);
            }
        }

        private void Bits(Sketch s, SymmetricResult r, bool answers)
        {
            s.Text("「" + r.Word + "」 → 「" + r.Other + "」", 0, 1.75, 0.22, Tone.Orange, 0, 5);
            s.Text(Text("board.bits"), 0, 1.42, 0.15, Tone.Faint, 0, 5.2);
            const double w = 0.156;
            for (var i = 0; i < 256; i++)
            {
                var d = ((r.Hash[i / 8] ^ r.OtherHash[i / 8]) >> (7 - i % 8) & 1) == 1;
                s.Box((i % 32 - 15.5) * w, 1.12 - w * 1.6 * (i / 32), w - 0.03, w * 1.6 - 0.04, answers && d ? Tone.Orange : Tone.Cell);
            }
            s.Text(answers ? Fill("board.changed", "d", r.Distance.ToString()) : "?", 0, -1.05, 0.24, Tone.Mark, 0, 5, "Distance");
            s.Text(Sha256.Hex(r.Hash).Substring(0, 32) + "…", 0, -1.45, 0.14, Tone.Faint, 0, 5.2); s.Text(answers ? Sha256.Hex(r.OtherHash).Substring(0, 32) + "…" : "?", 0, -1.7, 0.14, Tone.Faint, 0, 5.2);
        }

        private void Flow(Sketch s, SymmetricResult r, bool answers)
        {
            void Card(double x, string title, string m, string t, Tone tone)
            {
                s.Text(title, x, 1.45, 0.18, Tone.Ink, 0, 1.6); s.Frame(x, 0.65, 1.5, 1.2, tone);
                s.Text(m, x, 0.95, 0.2, Tone.Ink, 0, 1.4); s.Text((r.Mac ? "MAC " : Text("board.hash") + " ") + t, x, 0.4, 0.16, Tone.Faint, 0, 1.4);
            }
            var bad = r.Tamper > 0;
            Card(-1.85, Text("board.sender"), Message, Short(r.Tag), Tone.Sky);
            Card(0, Text("board.way"), r.Received, Short(r.ReceivedTag), bad ? Tone.Red : Tone.Sky);
            Card(1.85, Text("board.receiver"), r.Received, Short(r.ReceivedTag), Tone.Sky);
            s.Arrow(-1.08, 0.65, -0.77, 0.65, Tone.Ink); s.Arrow(0.77, 0.65, 1.08, 0.65, Tone.Ink);
            if (r.Mac) { s.Text(Text("board.key"), -1.85, -0.15, 0.17, Tone.Mark, 0, 1.6); s.Text(Text("board.key"), 1.85, -0.15, 0.17, Tone.Mark, 0, 1.6); }
            if (r.Tamper == 3) s.Text(Text("board.key"), 0, -0.15, 0.17, Tone.Red, 0, 1.6);
            s.Text(Text("board.again"), 0, -0.6, 0.17, Tone.Faint, 0, 5);
            s.Text((answers ? Short(r.Computed) : "?") + (answers ? r.Found ? " ≠ " : " = " : "   ") + Short(r.ReceivedTag), 0, -1.0, 0.24, Tone.Ink, 0, 5);
            s.Text(!answers ? "?" : Text(r.Found ? "board.found" : bad ? "board.missed" : "board.fine"), 0, -1.5, 0.24, answers && bad && !r.Found ? Tone.Red : Tone.Green, 0, 5.2, "Verdict");
        }

        protected override string Keys => @"step.ecb:p,c,n,m step.cbc:p,iv,x,c step.chain:p,b,x,c,m step.first:t,h step.second:t,h step.differ:d,x step.tagmac:m,t step.taghash:m,t step.way0:m,t step.way1:m,t step.way2:m,t step.way3:m,t step.found:m,a,b step.missed:m,a,b
            step.space:n,x step.pairs:k,x step.chance:p step.half:x result.modes:p,e,c result.hash:d result.fine result.found result.missed result.birthday:p plot.now.mark plot.birthday plot.birthday.line
            board.plain board.samecolor board.counts board.collision board.bits board.changed:d board.hash board.sender board.way board.receiver board.key board.again board.found board.missed board.fine
            choice.up choice.same choice.down choice.notice choice.nonotice choice.cannot choice.hash choice.mac choice.aead choice.tiny choice.half choice.all fact.kinds:x fact.bits:x fact.chance:x " + string.Join(" ", Enumerable.Range(0, 9).Select(i => "case." + i)) + " " + string.Join(" ", Enumerable.Range(0, 5).Select(i => "tampering." + i));

        private static SymmetricResult R(object r) => (SymmetricResult)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string Kinds(double x) => Fill("fact.kinds", "x", Num.Plain(x));
                string Notice(object r) => R(r).Found ? "notice" : "nonotice";
                var both = new[] { "notice", "nonotice" };
                string Part(object r) => R(r).Distance == 0 ? "same" : R(r).Distance < 40 ? "tiny" : R(r).Distance > 216 ? "all" : "half";
                return new[]
                {
                    new Change("flat", v => With(v, "pattern", v["pattern"] == 0 ? 3 : 0), r => R(r).Ecb.Distinct().Count(), Kinds, Mode(0), Moves, (a, b) => Move(R(a).Ecb.Distinct().Count(), R(b).Ecb.Distinct().Count())),
                    new Change("newiv", v => With(v, "iv", v["iv"] ^ 0x81), r => R(r).Ecb.Distinct().Count(), Kinds, Mode(0), Moves, (a, b) => Move(R(a).Ecb.Distinct().Count(), R(b).Ecb.Distinct().Count())),
                    new Change("edit", v => With(v, "edit", v["edit"] == 0 ? 1 : v["edit"] % 3 + 1), r => R(r).Distance, x => Fill("fact.bits", "x", Num.Plain(x)), Mode(1), new[] { "tiny", "half", "all" }, (a, b) => Part(b)),
                    new Change("rehash", v => With(v, "check", 0, "tamper", v["tamper"] == 2 ? 1 : 2), r => R(r).Found ? 1 : 0, _ => Text("board.receiver"), Mode(2), both, (a, b) => Notice(b)),
                    new Change("usemac", v => With(v, "check", 1, "tamper", v["tamper"] == 2 ? 3 : 2), r => R(r).Found ? 1 : 0, _ => Text("board.receiver"), Mode(2), both, (a, b) => Notice(b)),
                    new Change("bit", v => With(v, "bits", v["bits"] + 1), r => R(r).Probability, x => Fill("fact.chance", "x", Chance(x)), v => v["mode"] == 3 && v["bits"] < 32 && R(ResultOf(v)).Probability < 0.999, Moves, (a, b) => Move(R(a).Probability, R(b).Probability)),
                    new Change("more", v => With(v, "count", v["count"] + 1), r => R(r).Probability, x => Fill("fact.chance", "x", Chance(x)), v => v["mode"] == 3 && v["count"] < Counts.Length - 1 && R(ResultOf(v)).Probability < 0.999, Moves, (a, b) => Move(R(a).Probability, R(b).Probability)),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("cbc", "p,c", "and,or,none"), ("hamming", "a,b", "digits,equal,ones"), ("purpose", "case", "wrong"), ("tamper", "case", "wrong,cannot"), ("birthday", "n", "half,all,quarter"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            string B(int x) => System.Convert.ToString(x, 2).PadLeft(4, '0');
            int Ones(int x) => System.Convert.ToString(x, 2).Count(c => c == '1');
            switch (kind)
            {
                case "cbc":
                {
                    int p, c;
                    // 論理積・論理和・平文そのものと、答えが重ならない組にする
                    do { p = rng.Next(1, 16); c = rng.Next(1, 16); } while (new[] { p ^ c, p & c, p | c, p }.Distinct().Count() < 4);
                    return TextQuestion(kind, seed, rng, Fill("exercise.cbc.prompt", "p", B(p), "c", B(c)), null, B(p ^ c), new[] { ("and", B(p & c)), ("or", B(p | c)), ("none", B(p)) }, new[] { B(p) + " XOR " + B(c) + " = " + B(p ^ c) });
                }
                case "hamming":
                {
                    int a, b, d, n, one;
                    do { a = rng.Next(4096, 65536); b = rng.Next(4096, 65536); d = Ones(a ^ b); n = Enumerable.Range(0, 4).Count(i => (a >> 4 * i & 15) != (b >> 4 * i & 15)); one = System.Math.Abs(Ones(a) - Ones(b)); } while (new[] { d, n, 16 - d, one }.Distinct().Count() < 4);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.hamming.prompt", "a", a.ToString("X4"), "b", b.ToString("X4")), null, d, x => Num.Plain(x) + " ビット", new[] { ("digits", (double)n), ("equal", 16.0 - d), ("ones", (double)one) },
                        Enumerable.Range(0, 4).Select(i => 12 - 4 * i).Select(i => (a >> i & 15).ToString("X") + " と " + (b >> i & 15).ToString("X") + "：" + B(a >> i & 15) + " と " + B(b >> i & 15) + " → " + Ones((a ^ b) >> i & 15)));
                }
                case "purpose":
                {
                    var ids = new[] { "hash", "mac", "aead" };
                    var k = rng.Next(0, 9);
                    return ChoiceQuestion(kind, seed, Fill("exercise.purpose.prompt", "case", Text("case." + k)), null, ids, ids[k / 3], new[] { Text("exercise.purpose.hint1") }, ids.Where(x => x != ids[k / 3]).ToDictionary(x => x, x => "wrong"));
                }
                case "tamper":
                {
                    var k = rng.Next(0, 5);
                    var correct = k == 0 || k == 2 || k == 4 ? "notice" : "nonotice";
                    return ChoiceQuestion(kind, seed, Fill("exercise.tamper.prompt", "case", Text("tampering." + k)), null, new[] { "notice", "nonotice", "cannot" }, correct, new[] { Text("exercise.tamper.hint2") },
                        new Dictionary<string, string> { [correct == "notice" ? "nonotice" : "notice"] = "wrong", ["cannot"] = "cannot" });
                }
                default:
                {
                    var n = 2 * rng.Next(5, 21);
                    double P(int e) => System.Math.Round(1.2 * System.Math.Pow(2, e));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.birthday.prompt", "n", n.ToString()), null, P(n / 2), x => "約 " + Num.Whole(x) + " 件", new[] { ("half", P(n - 1)), ("all", P(n)), ("quarter", P(n / 4)) }, new[] { "1.2 × 2^" + n / 2 + " = " + Num.Whole(P(n / 2)) });
                }
            }
        }
    }

    /// <summary>「共通鍵暗号とハッシュ関数」の計算結果。</summary>
    public sealed class SymmetricResult
    {
        public SymmetricResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"]; Iv = v["iv"]; Plain = SymmetricLesson.Plain(v["pattern"]); Ecb = ToyCipher.Ecb(v["key"], Plain); Cbc = ToyCipher.Cbc(v["key"], Iv, Plain);
            Word = SymmetricLesson.Words[v["word"]]; Other = SymmetricLesson.Edited(Word, v["edit"]); Hash = Sha256.Hash(Word); OtherHash = Sha256.Hash(Other); Distance = Sha256.Distance(Hash, OtherHash);
            Mac = v["check"] == 1; Tamper = v["tamper"];
            byte[] TagOf(string m) => Mac ? Sha256.Hmac(SymmetricLesson.Key, m) : Sha256.Hash(m);
            Tag = TagOf(SymmetricLesson.Message); Received = Tamper == 0 ? SymmetricLesson.Message : SymmetricLesson.Changed; Computed = TagOf(Received);
            // 書き換えた人は、鍵を知らなければハッシュしか計算できない
            ReceivedTag = Tamper < 2 ? Tag : Tamper == 2 ? Sha256.Hash(Received) : Computed;
            Found = !Computed.SequenceEqual(ReceivedTag);
            Bits = v["bits"]; Count = SymmetricLesson.Counts[v["count"]]; Probability = Birthday.Collision(Bits, Count);
        }

        public int Mode { get; }
        public int Iv { get; }
        public IReadOnlyList<int> Plain { get; }
        public IReadOnlyList<int> Ecb { get; }
        public IReadOnlyList<int> Cbc { get; }
        public string Word { get; }
        public string Other { get; }
        public byte[] Hash { get; }
        public byte[] OtherHash { get; }
        public int Distance { get; }
        public bool Mac { get; }
        public int Tamper { get; }
        public string Received { get; }
        public byte[] Tag { get; }
        public byte[] ReceivedTag { get; }
        /// <summary>受け取った側が、届いた文から計算し直した値。</summary>
        public byte[] Computed { get; }
        public bool Found { get; }
        public int Bits { get; }
        public long Count { get; }
        public double Probability { get; }
    }
}
