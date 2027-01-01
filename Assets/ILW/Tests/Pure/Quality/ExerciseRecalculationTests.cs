using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using ILW.Assessment;
using ILW.Learning.Core;
using NUnit.Framework;

namespace ILW.Tests.Pure.Quality
{
    using Math = System.Math;
    /// <summary>
    /// 練習問題の独立検算。教材の計算クラスは使わず、画面に出る問題文の数値だけを読み取り、
    /// ここに書いた公式で解き直して、正解の選択肢の表示（単位・丸めを含む）と比べる。
    /// </summary>
    public class ExerciseRecalculationTests
    {
        private const int Seeds = 60;
        private const double Eps0 = 8.8541878188e-12, Mu0 = 1.25663706127e-6, Light = 299792458, Coulomb = 1 / (4 * Math.PI * Eps0);
        /// <summary>300 K の kT/q。問題文の 25.85 mV はこれを丸めた値（監査 QA-07：最後の桁は問題文の値だけでは合わないことがある）。</summary>
        private const double ThermalVoltage = 1.380649e-23 * 300 / 1.602176634e-19;

        /// <summary>読み取った値。N は単位を基本単位に直した数、S は文字のまま。</summary>
        public sealed class Read
        {
            private readonly Match match;
            public Read(Match match) { this.match = match; }
            public string S(int i) => match.Groups[i].Value;
            public double N(int i) => S(i) == "" ? 0 : Quantity(S(i)).value;
            public int I(int i) => (int)Math.Round(N(i));
        }

        public sealed class Rule
        {
            public Rule(string lesson, string kind, string pattern, Func<Read, double> solve)
            {
                Lesson = lesson; Kind = kind; Solve = solve;
                // {q} は「数＋単位」。日本語の文は空白か読点で単位と分かれている。
                Pattern = new Regex(pattern.Replace("{q}", @"([−+\-]?\d[\d,]*(?:\.\d+)?(?:×10\^[−\-]?\d+)?(?: ?(?:[a-zA-ZΩμ°%][a-zA-ZΩμ/·^²\d]*))?)"));
            }
            public string Lesson { get; }
            public string Kind { get; }
            public Regex Pattern { get; }
            public Func<Read, double> Solve { get; }
        }

        private static readonly string[] Units =
            { "V", "A", "Ω", "F", "H", "Hz", "W", "J", "s", "m", "C", "T", "N", "m/s", "V/m", "N/C", "N/m", "N·m²/C", "var", "A/V^2" };
        private static readonly Dictionary<char, double> Prefixes = new Dictionary<char, double>
        { ['p'] = 1e-12, ['n'] = 1e-9, ['μ'] = 1e-6, ['m'] = 1e-3, ['c'] = 1e-2, ['k'] = 1e3, ['M'] = 1e6, ['G'] = 1e9 };

        /// <summary>「−1.10×10^-7 T」「330 kΩ」などを、基本単位での値と、表示の最後の桁の半分に直す。</summary>
        internal static (double value, double half) Quantity(string text)
        {
            var m = Regex.Match(text.Replace("−", "-"), @"([+\-]?\d[\d,]*)(\.\d+)?(?:×10\^(-?\d+))? ?(.*)$");
            if (!m.Success) throw new FormatException("数として読めない：" + text);
            var number = double.Parse(m.Groups[1].Value.Replace(",", "") + m.Groups[2].Value, CultureInfo.InvariantCulture);
            var scale = m.Groups[3].Success ? Math.Pow(10, int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture)) : 1;
            var unit = m.Groups[4].Value.Trim();
            if (unit == "cm²") scale *= 1e-4;
            else if (unit == "%") scale *= 1e-2;
            else if (!Units.Contains(unit) && unit.Length > 1 && Units.Contains(unit.Substring(1)) && Prefixes.TryGetValue(unit[0], out var p)) scale *= p;
            var decimals = Math.Max(0, m.Groups[2].Length - 1);
            return (number * scale, 0.5 * Math.Pow(10, -decimals) * scale);
        }

        private static double Power(double b, int e, double mod)
        {
            double r = 1;
            for (var i = 0; i < e; i++) r = r * b % mod;
            return r;
        }
        private static double Mod(double a, double m) => a - m * Math.Floor(a / m);
        private static double[] List(string s) => s.Split('、').Select(x => Quantity(x).value).ToArray();
        private static double Hyp(double a, double b) => Math.Sqrt(a * a + b * b);
        private static int Bits(int x) => Convert.ToString(x, 2).Count(c => c == '1');

        private static IEnumerable<Rule> Rules()
        {
            const string diode = "eng.semiconductor.diode", opamp = "eng.semiconductor.opamp", tr = "eng.semiconductor.transistor",
                ac = "eng.ac.impedance", rc = "eng.ac.response", net = "eng.circuit.theorems", tran = "eng.circuit.transient";
            yield return new Rule(diode, "current", "^{q} の電源、{q} の抵抗", r => (r.N(1) - 0.7) / r.N(2));
            yield return new Rule(diode, "peak", "^最大値 {q} の交流を(ブリッジ全波|半波)", r => r.N(1) - (r.S(2) == "半波" ? 0.7 : 1.4));
            yield return new Rule(diode, "ripple", "^{q} の交流を(ブリッジ全波|半波)整流し、{q} のコンデンサで平滑する。負荷の電流が {q} の", r => r.N(4) / ((r.S(2) == "半波" ? 1 : 2) * r.N(1) * r.N(3)));
            yield return new Rule(diode, "frequency", "^{q} の交流を(ブリッジ全波|半波)", r => r.N(1) * (r.S(2) == "半波" ? 1 : 2));
            yield return new Rule(ac, "reactance", "^周波数 {q} の交流に対する、{q} の(コイル|コンデンサ)", r => r.S(3) == "コイル" ? 2 * Math.PI * r.N(1) * r.N(2) : 1 / (2 * Math.PI * r.N(1) * r.N(2)));
            yield return new Rule(ac, "impedance", "^R = {q}、X_L = {q}、X_C = {q} の", r => Hyp(r.N(1), r.N(2) - r.N(3)));
            yield return new Rule(ac, "power", "^電圧 {q}、電流 {q}（どちらも実効値）、力率 {q} の回路の(有効|無効)", r => r.N(1) * r.N(2) * (r.S(4) == "有効" ? r.N(3) : Math.Sqrt(1 - r.N(3) * r.N(3))));
            yield return new Rule(ac, "resonance", "^L = {q}、C = {q} の", r => 1 / (2 * Math.PI * Math.Sqrt(r.N(1) * r.N(2))));
            yield return new Rule(rc, "cutoff", "^R = {q}、C = {q} の", r => 1 / (2 * Math.PI * r.N(1) * r.N(2)));
            yield return new Rule(net, "superpose", "^{q} の負荷の電圧は、電源 1 だけを働かせると {q}、電源 2 だけを働かせると {q} だった", r => Math.Pow(r.N(2) + r.N(3), 2) / r.N(1));
            yield return new Rule(net, "thevenin", "^{q} の電源と {q} の抵抗の直列と、{q} の電源と {q} の抵抗の直列", r => (r.N(1) * r.N(4) + r.N(3) * r.N(2)) / (r.N(2) + r.N(4)));
            yield return new Rule(net, "resistance", "^{q} の電源と {q} の抵抗の直列と、{q} の電源と {q} の抵抗の直列", r => r.N(2) * r.N(4) / (r.N(2) + r.N(4)));
            yield return new Rule(net, "maxpower", "^等価電圧 {q}、等価抵抗 {q} の", r => r.N(1) * r.N(1) / (4 * r.N(2)));
            yield return new Rule(tran, "tau", "^R = {q}、(L|C) = {q} の", r => r.S(2) == "C" ? r.N(1) * r.N(3) : r.N(3) / r.N(1));
            yield return new Rule(tran, "energy", "^{q} の(?:コンデンサを|コイルに) {q} ", r => r.N(1) * r.N(2) * r.N(2) / 2);
            yield return new Rule(opamp, "inverting", "^理想オペアンプの反転.*R_1 = {q}、R_f = {q}、入力 {q} の", r => -r.N(2) / r.N(1) * r.N(3));
            yield return new Rule(opamp, "noninverting", "^理想オペアンプの非反転.*R_1 = {q}、R_f = {q}、入力 {q} の", r => (1 + r.N(2) / r.N(1)) * r.N(3));
            yield return new Rule(opamp, "summing", "R_1 = {q}、R_2 = {q}、R_f = {q}、V_1 = {q}、V_2 = {q} の", r => -r.N(3) * (r.N(4) / r.N(1) + r.N(5) / r.N(2)));
            yield return new Rule(opamp, "clip", "^利得 {q} の.*回路に {q} を入れる。出力の限界が ±{q} の", r => Math.Max(-r.N(3), Math.Min(r.N(3), r.N(1) * r.N(2))));
            yield return new Rule(tr, "collector", "^V_CC = {q}、R_B = {q}、β = {q} の", r => r.N(3) * (r.N(1) - 0.7) / r.N(2));
            yield return new Rule(tr, "vce", "^V_CC = {q}、R_C = {q}、I_C = {q} の", r => r.N(1) - r.N(2) * r.N(3));
            yield return new Rule(tr, "gain", "I_C = {q}、R_C = {q}。V_T = 25.85 mV と", r => -r.N(1) / ThermalVoltage * r.N(2));
            yield return new Rule(tr, "mosfet", "^K = {q}、V_GS = {q}、V_th = {q} の", r => r.N(1) * Math.Pow(r.N(2) - r.N(3), 2));

            yield return new Rule("info.network.basics", "hosts", "^/{q} の", r => Math.Pow(2, 32 - r.N(1)) - 2);
            yield return new Rule("info.network.basics", "total", "^{q} バイトのデータを.*データは {q} バイトまで、1 フレームごとに {q} バイト", r => r.N(1) + Math.Ceiling(r.N(1) / r.N(2)) * r.N(3));
            yield return new Rule("info.network.basics", "ack", "^SYN の番号は {q}。続けて {q} バイトずつ 3 つ", r => r.N(1) + 1 + r.N(2));
            yield return new Rule("info.security.access", "average", "^{q} 種類の文字から無作為に選んだ {q} 文字のパスワードを、1 秒に {q} 回", r => Math.Pow(r.N(1), r.N(2)) / 2 / r.N(3));
            yield return new Rule("info.security.access", "longer", "^{q} 種類の文字を使うパスワードを、{q} 文字から {q} 文字", r => Math.Pow(r.N(1), r.N(3) - r.N(2)));
            yield return new Rule("info.security.memory", "over", "^{q} マスの場所（番号 0 から）の、番号 {q} から {q} マス", r => r.N(2) + r.N(3) - r.N(1));
            yield return new Rule("info.security.memory", "unsigned", "整数で {q} \\+ {q} を", r => Mod(r.N(1) + r.N(2), 256));
            yield return new Rule("info.security.memory", "signed", "整数で {q} \\+ {q} を", r => Mod(r.N(1) + r.N(2) + 128, 256) - 128);
            yield return new Rule("info.security.memory", "limit", "^{q} バイトの入れ物に、1 個 {q} バイト", r => Math.Floor(r.N(1) / r.N(2)));
            yield return new Rule("info.security.publickey", "public", "^p = {q}、g = {q} の.*a = {q} の", r => Power(r.N(2), r.I(3), r.N(1)));
            yield return new Rule("info.security.publickey", "shared", "^p = {q} の.*B = {q} が.*a = {q}。", r => Power(r.N(2), r.I(3), r.N(1)));
            yield return new Rule("info.security.publickey", "private", "^p = {q}、q = {q}、e = {q} の", r =>
            {
                var phi = (r.I(1) - 1) * (r.I(2) - 1);
                return Enumerable.Range(1, phi - 1).Single(d => (long)d * r.I(3) % phi == 1);
            });
            yield return new Rule("info.security.risk", "ale", "^価値 {q} 万円 の資産が、1 回の事故で {q} 失われる。事故は {q} 年に {q} 回", r => r.N(1) * r.N(2) * r.N(4) / r.N(3));
            yield return new Rule("info.security.risk", "benefit", "対策で {q} 万円 から {q} 万円 に下がる。対策の費用は年に {q} 万円", r => r.N(1) - r.N(2) - r.N(3));
            yield return new Rule("info.security.symmetric", "hamming", "16 進数 ([0-9A-F]{4}) と ([0-9A-F]{4})", r => Bits(Convert.ToInt32(r.S(1), 16) ^ Convert.ToInt32(r.S(2), 16)));

            yield return new Rule("math.calculus.derivative", "central", "x\\^3 − {q}x について、a = {q}、h = {q} の", r => { double F(double x) => x * x * x - r.N(1) * x; return (F(r.N(2) + r.N(3)) - F(r.N(2) - r.N(3))) / (2 * r.N(3)); });
            yield return new Rule("math.calculus.numerical", "trapezoid", "間かく {q} で測った値が、順に (.+) だった", r => { var y = List(r.S(2)); return r.N(1) * (y.Sum() - (y[0] + y[y.Length - 1]) / 2); });
            yield return new Rule("math.calculus.numerical", "simpson", "間かく {q} で測った値が、順に (.+) だった", r => { var y = List(r.S(2)); return r.N(1) / 3 * y.Select((v, i) => v * (i == 0 || i == y.Length - 1 ? 1 : i % 2 == 1 ? 4 : 2)).Sum(); });
            yield return new Rule("math.calculus.ode", "relax", "^y' = {q}\\({q} − y\\)、y\\(0\\) = {q} のとき、y\\({q}\\)", r => r.N(2) + (r.N(3) - r.N(2)) * Math.Exp(-r.N(1) * r.N(4)));
            yield return new Rule("math.calculus.extrema", "newton", "^x\\^2 − {q} = 0 を、x = {q} から", r => (r.N(2) + r.N(1) / r.N(2)) / 2);
            yield return new Rule("math.calculus.partial", "plane", "f = {q}、∂f/∂x = {q}、∂f/∂y = {q} だった。x が {q}、y が {q} だけ", r => r.N(1) + r.N(2) * r.N(4) + r.N(3) * r.N(5));
            yield return new Rule("math.number.modular", "negative", "^{q} を {q} で割った余り", r => Mod(r.N(1), r.N(2)));
            yield return new Rule("math.number.modular", "inverse", "^{q}x ≡ 1 \\(mod {q}\\)", r => Enumerable.Range(1, r.I(2) - 1).Single(x => x * r.I(1) % r.I(2) == 1));
            yield return new Rule("math.number.modular", "power", "^{q}\\^{q} を {q} で割った余り", r => Power(r.N(1), r.I(2), r.N(3)));

            yield return new Rule("physics.electrostatics.capacitor", "capacitance", "^面積 {q}、間隔 {q}、比誘電率 {q} の", r => Eps0 * r.N(3) * r.N(1) / r.N(2));
            yield return new Rule("physics.electrostatics.capacitor", "energy", "^静電容量 {q} のコンデンサを {q} で", r => r.N(1) * r.N(2) * r.N(2) / 2);
            yield return new Rule("physics.electrostatics.capacitor", "combine", "^{q} と {q} のコンデンサを(直列|並列)", r => r.S(3) == "並列" ? r.N(1) + r.N(2) : r.N(1) * r.N(2) / (r.N(1) + r.N(2)));
            yield return new Rule("physics.electrostatics.coulomb", "value", "^q1 = {q}、q2 = {q}、r = {q} の", r => Coulomb * Math.Abs(r.N(1) * r.N(2)) / (r.N(3) * r.N(3)));
            yield return new Rule("physics.electrostatics.field", "value", "^Q = {q}、.*Q からの距離 {q}）", r => Coulomb * Math.Abs(r.N(1)) / (r.N(2) * r.N(2)));
            yield return new Rule("physics.electrostatics.gauss", "flux", "中に {q}(?: と {q})?、外に", r => (r.N(1) + r.N(2)) / Eps0);
            yield return new Rule("physics.electrostatics.potential", "work", "^VA = {q}、VB = {q}。q = {q} を A から B へ運ぶとき、(静電気力|外力)", r => (r.S(4) == "外力" ? -1 : 1) * r.N(3) * (r.N(1) - r.N(2)));
            yield return new Rule("physics.electrostatics.potential", "value", "^QA = {q}（([−+\\-]?\\d+), ([−+\\-]?\\d+)）(?:、QB = {q}（([−+\\-]?\\d+), ([−+\\-]?\\d+)）)?", r => Coulomb * 100 * (r.N(1) / Hyp(r.N(2), r.N(3)) + (r.S(4) == "" ? 0 : r.N(4) / Hyp(r.N(5), r.N(6)))));
            yield return new Rule("physics.magnetism.induction", "coil", "^{q} 巻き、面積 {q} のコイルを.*、{q} の間に {q} から {q} へ", r => r.N(1) * r.N(2) * Math.Abs(r.N(5) - r.N(4)) / r.N(3));
            yield return new Rule("physics.magnetism.induction", "rod", "^{q} の一様な磁場.*長さ {q} の棒が速さ {q} で動いている。回路の抵抗が {q} の", r => r.N(1) * r.N(2) * r.N(3) / r.N(4));
            yield return new Rule("physics.magnetism.field", "wire", "^長い直線の導線に {q} の電流が流れている。{q} 離れた", r => Mu0 * r.N(1) / (2 * Math.PI * r.N(2)));
            yield return new Rule("physics.magnetism.field", "solenoid", "^長さ {q} に {q} 巻き のソレノイドに {q} の", r => Mu0 * r.N(2) / r.N(1) * r.N(3));
            yield return new Rule("physics.magnetism.force", "selector", "交わる {q} の電場と {q} の磁場", r => r.N(1) / r.N(2));
            yield return new Rule("physics.magnetism.force", "pair", "^{q} 離れた.*に {q} と {q} の電流", r => Mu0 / (2 * Math.PI) * r.N(2) * r.N(3) / r.N(1));
            yield return new Rule("physics.emwave.maxwell", "length", "^周波数 {q} の電磁波が、(?:真空|比誘電率 {q} の媒質)", r => Light / Math.Sqrt(r.S(2) == "" ? 1 : r.N(2)) / r.N(1));
            yield return new Rule("physics.emwave.maxwell", "amplitude", "振れ幅が {q} の", r => r.N(1) / Light);
            yield return new Rule("physics.emwave.maxwell", "displacement", "^半径 {q} の円い極板のコンデンサを {q} で.*中心から半径 {q} の円", r => r.N(2) * Math.Pow(Math.Min(1, r.N(3) / r.N(1)), 2));
        }

        private static IEnumerable<TestCaseData> Cases() => Rules().Select(r => new TestCaseData(r).SetName("問題文から解き直すと正解と合う_" + r.Lesson + "_" + r.Kind));

        [TestCaseSource(nameof(Cases))]
        public void 問題文だけから解き直す(Rule rule)
        {
            var lesson = (IAssessable)LessonSet.Create(rule.Lesson);
            for (var seed = 0; seed < Seeds; seed++)
            {
                var e = lesson.CreateExercise(rule.Kind, seed);
                var where = "seed " + seed + "：" + e.Prompt;
                var m = rule.Pattern.Match(e.Prompt);
                Assert.IsTrue(m.Success, "問題文から値を読み取れない（文の形が変わった）。" + where);
                var expected = rule.Solve(new Read(m));
                var correct = e.Choices.Single(c => e.Grade(Answer.Single(c.Id)).Correct);
                double Off(ExerciseChoice c) => Math.Abs(Quantity(c.Label.Replace("約 ", "")).value - expected);
                var half = Quantity(correct.Label.Replace("約 ", "")).half;
                Assert.LessOrEqual(Off(correct), half * 1.0001 + Math.Abs(expected) * 1e-9,
                    "解き直した値 " + expected.ToString("R", CultureInfo.InvariantCulture) + " と正解「" + correct.Label + "」が違う。" + where);
                foreach (var c in e.Choices.Where(c => c.Id != correct.Id && Regex.IsMatch(c.Label, @"^[約 ]*[−+\-]?\d")))
                    Assert.Greater(Off(c), Off(correct), "正解より近い選択肢「" + c.Label + "」。" + where);
            }
        }

        [Test]
        public void 数と単位の読み取りそのものの確認()
        {
            Assert.AreEqual(-1.1e-7, Quantity("−1.10×10^-7 T").value, 1e-20);
            Assert.AreEqual(330000, Quantity("330 kΩ").value, 1e-6);
            Assert.AreEqual(0.017, Quantity("170 cm²").value, 1e-12);
            Assert.AreEqual(5, Quantity("500 cm/s").value, 1e-12);
            Assert.AreEqual(3, Quantity("3 m").value, 1e-12, "m だけならメートル");
            Assert.AreEqual(1088391, Quantity("1,088,391 秒").value, 1e-6);
            Assert.AreEqual(0.005e-3, Quantity("1.55 mA").half, 1e-12);
        }
    }
}
