using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Lessons.Eng.Electric;
using ILW.Models.Eng.Circuits;
using ILW.Models.Eng.Networks;
using ILW.Models.Eng.Signals;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>
    /// 電気・電子（回路網の定理・過渡現象・交流・フィルタ）の確認問題を、画面に出る文だけを読んで、教材とは別の方法で解き直す。
    /// 手計算の例（docs/S7_LESSONS_DESIGN.md、docs/content/ee-s7）とも比べる。
    /// </summary>
    public class ElectricLessonTests
    {
        private const int Seeds = 200;

        private static IEnumerable<SingleChoice> Questions<T>(string kind) where T : LabLesson, new()
        {
            var l = LabLessonTests.Load<T>();
            for (var s = 0; s < Seeds; s++) yield return (SingleChoice)l.CreateExercise(kind, s);
        }

        private static string Correct(SingleChoice e) => e.Choices.Single(c => c.Id == e.Correct).Label;

        /// <summary>「2.55 kΩ」「−6 V」「1/10」のような文字を、SI の単位の数にする。</summary>
        private static double Value(string s)
        {
            var m = Regex.Match(s.Replace('−', '-'), @"(-?\d+(?:\.\d+)?)(?:/(\d+))? ?(k|M|m|μ|n|p)?(?=Ω|V|A|W|F|H|s|J|Hz|d|v|倍|$|の| |、)");
            Assert.IsTrue(m.Success, "数を読めない：" + s);
            var x = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            if (m.Groups[2].Success) x /= double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            var scale = new Dictionary<string, double> { [""] = 1, ["k"] = 1e3, ["M"] = 1e6, ["m"] = 1e-3, ["μ"] = 1e-6, ["n"] = 1e-9, ["p"] = 1e-12 };
            return x * scale[m.Groups[3].Value];
        }

        private static double After(string text, string name) => Value(Regex.Match(text, Regex.Escape(name) + @" ?(=|が|は)? ?(-|−)?[\d./]+ ?[a-zμΩA-Z]*").Value.Substring(name.Length).TrimStart(' ', '=', 'が', 'は'));

        /// <summary>正解の表示が答えと合い（有効数字 3 桁）、ほかの選択肢は合わない。</summary>
        private static void Check(SingleChoice e, double answer, double tolerance = 0.0051)
        {
            var size = System.Math.Max(System.Math.Abs(answer), 1e-12);
            Assert.AreEqual(answer, Value(Correct(e)), size * tolerance, e.Prompt + " → " + Correct(e));
            foreach (var c in e.Choices.Where(c => c.Id != e.Correct)) Assert.Greater(System.Math.Abs(Value(c.Label) - answer), size * tolerance, e.Prompt + " の間違いの選択肢 " + c.Label);
        }

        // ---- 回路網の定理 ----

        [Test]
        public void 重ね合わせと最大電力の答えは_回路の式と総当たりで求めた値と同じ()
        {
            foreach (var e in Questions<NetworkLesson>("superpose"))
            {
                var volts = Regex.Matches(e.Prompt, @"−?\d+ V").Cast<Match>().Select(m => Value(m.Value)).ToArray();
                Assert.AreEqual(2, volts.Length, e.Prompt);
                Check(e, System.Math.Pow(volts.Sum(), 2) / Value(Regex.Match(e.Prompt, @"\d+ Ω").Value));
            }
            foreach (var e in Questions<NetworkLesson>("maxpower"))
            {
                double v = Value(Regex.Match(e.Prompt, @"\d+ V").Value), r = Value(Regex.Match(e.Prompt, @"\d+ Ω").Value);
                Check(e, Enumerable.Range(1, 8000).Max(k => { var x = k * 0.01; return v * v * x / ((r + x) * (r + x)); }), 0.0001);
            }
        }

        [Test]
        public void 等価電圧と等価抵抗の答えは_負荷を変えた2回の計算から求めた値と同じ()
        {
            // 負荷 RL をつないだ電圧（節点の電流の式を直接解く）を 2 通りで求め、V = Vth − Rth × I から逆算する
            (double v, double r) Solve(string p)
            {
                var v = Regex.Matches(p, @"\d+ V").Cast<Match>().Select(m => Value(m.Value)).ToArray();
                var r = Regex.Matches(p, @"\d+ Ω").Cast<Match>().Select(m => Value(m.Value)).ToArray();
                Assert.AreEqual((2, 2), (v.Length, r.Length), p);
                double At(double load) => (v[0] / r[0] + v[1] / r[1]) / (1 / r[0] + 1 / r[1] + 1 / load);
                double a = At(1), b = At(3), ia = a / 1, ib = b / 3, rth = (b - a) / (ia - ib);
                return (a + rth * ia, rth);
            }
            foreach (var e in Questions<NetworkLesson>("thevenin")) Check(e, Solve(e.Prompt).v, 0.0011);
            foreach (var e in Questions<NetworkLesson>("resistance")) Check(e, Solve(e.Prompt).r, 0.0011);
            foreach (var e in Questions<NetworkLesson>("dead"))
            {
                Assert.IsTrue(e.Prompt.Contains("電圧源") ^ e.Prompt.Contains("電流源"), e.Prompt);
                StringAssert.StartsWith(e.Prompt.Contains("電圧源") ? "短絡" : "開放", Correct(e));
            }
        }

        [Test]
        public void 回路網の教材の値は_設計の手計算の例と合う()
        {
            var l = LabLessonTests.Load<NetworkLesson>();
            l.TrySetAll(NetworkLesson.Circuit(NetworkCase.Superposition, 12, 6, 6, 3, 2));
            var text = l.ResultText(l.CurrentSnapshot.Result);
            StringAssert.Contains("4 V", text); StringAssert.Contains("2 A", text);
            l.TrySetAll(NetworkLesson.Circuit(NetworkCase.Power, 12, 6, 6, 3, 14));
            // 8 V ÷ 16 Ω = 0.5 A → 3.5 W。最大 8 W の 43.8%、等価回路の効率 14/16
            text = l.ResultText(l.CurrentSnapshot.Result);
            foreach (var part in new[] { "3.5 W", "8 W", "43.8%", "87.5%", "2 Ω" }) StringAssert.Contains(part, text);
            l.TrySetAll(NetworkLesson.Circuit(NetworkCase.Power, 12, 6, -6, 3, 14));
            Assert.AreEqual(l.Text("result.nopower"), l.ResultText(l.CurrentSnapshot.Result));
        }

        [Test]
        public void 回路網の計算は_Geminiの手計算の例と分数のまま合う()
        {
            void Check(TwoSourceNetwork n, Rational vth, Rational rth, Rational i, Rational first, Rational second)
            {
                Assert.AreEqual(vth, n.Thevenin); Assert.AreEqual(rth, n.Resistance); Assert.AreEqual(i, n.Current);
                Assert.AreEqual(first, n.OnlyFirst); Assert.AreEqual(second, n.OnlySecond);
            }
            var a = new TwoSourceNetwork(12, 6, 6, 12, 8);
            Check(a, 10, 4, new Rational(5, 6), new Rational(16, 3), new Rational(4, 3));
            Assert.AreEqual(new Rational(50, 9), a.Power); Assert.AreEqual(new Rational(34, 9), a.PowerSum); Assert.AreEqual(new Rational(-1, 18), a.CurrentSecond);
            var b = new TwoSourceNetwork(9, 3, -12, 6, 4);
            Check(b, 2, 2, new Rational(1, 3), 4, new Rational(-8, 3));
            Assert.AreEqual(new Rational(4, 9), b.Power); Assert.AreEqual(new Rational(52, 9), b.PowerSum);
            var c = new TwoSourceNetwork(12, 10, 2, 15, 18);
            Assert.AreEqual(new Rational(8, 3), c.MaxPower); Assert.AreEqual(new Rational(2, 1), c.Power); Assert.AreEqual(new Rational(3, 4), c.Efficiency);
            var d = new TwoSourceNetwork(10, 4, 5, 6, 5);
            Assert.AreEqual(new Rational(8000, 1369), d.Power); Assert.AreEqual(new Rational(20, 3), d.MaxPower); Assert.AreEqual(new Rational(10, 3), d.Norton);
        }

        // ---- 過渡現象 ----

        [Test]
        public void 過渡現象の計算は_Geminiの手計算の例と合う()
        {
            void Near(double expected, double actual) => Assert.AreEqual(expected, actual, System.Math.Abs(expected) * 5e-6);
            var a = new TransientResult(TransientLesson.Rc(true, 12, 10, 50, 10));
            Near(0.5, a.Model.Tau); Near(7.58545, a.Model.StorageVoltage(a.Time)); Near(4.41455e-4, a.Model.Current(a.Time));
            Near(4.55127e-3, a.Model.Supplied(a.Time)); Near(1.43848e-3, a.Model.Stored(a.Time)); Near(3.11279e-3, a.Model.Heat(a.Time));
            var b = new TransientResult(TransientLesson.Rc(false, 20, 4, 25, 20));
            Near(2.70671, b.Model.StorageVoltage(b.Time)); Near(-6.76676e-4, b.Model.Current(b.Time)); Near(9.15782e-5, b.Model.Stored(b.Time)); Near(4.90842e-3, b.Model.Heat(b.Time));
            var c = new TransientResult(TransientLesson.Rl(true, 10, 20, 40, 5));
            Near(0.196735, c.Model.Current(c.Time)); Near(3.93469, c.Model.ResistorVoltage(c.Time)); Near(6.06531, c.Model.StorageVoltage(c.Time)); Near(7.74091e-4, c.Model.Stored(c.Time));
            var d = new TransientResult(TransientLesson.Rl(false, 24, 12, 60, 30));
            Near(0.0995741, d.Model.Current(d.Time)); Near(-1.19489, d.Model.StorageVoltage(d.Time)); Near(2.97450e-4, d.Model.Stored(d.Time)); Near(0.119702550, d.Model.Heat(d.Time));
        }

        [Test]
        public void 初めの傾きの線は_曲線に接していて_時定数で最終の値に着く()
        {
            var l = LabLessonTests.Load<TransientLesson>();
            foreach (var p in l.Presets)
            {
                l.TrySetAll(p.Values);
                var m = ((TransientResult)l.CurrentSnapshot.Result).Model;
                var plot = l.Plots(l.CurrentSnapshot.Result)[m.IsCapacitor ? 0 : 1];
                var line = plot.Series.Last().Points; var curve = plot.Series[0].Points;
                double Slope(System.Collections.Generic.IReadOnlyList<(double x, double y)> s) => (s[1].y - s[0].y) / (s[1].x - s[0].x);
                Assert.AreEqual(curve[0].y, line[0].y, 1e-9, p.Id);
                Assert.AreEqual(1, Slope(curve) / Slope(line), 0.05, p.Id);
                Assert.AreEqual(plot.X.Max / TransientLesson.Span, line.Last().x, 1e-9, p.Id);
                Assert.AreEqual(m.Driven ? 1 : 0, line.Last().y / System.Math.Max(line[0].y, line.Last().y), 1e-9, p.Id);
            }
        }

        /// <summary>問題文の部品の値から、微分方程式を細かい時間で進めて、満ちる割合が share になる時刻を求める。</summary>
        private static double TimeTo(string prompt, double share)
        {
            var capacitor = prompt.Contains("C =");
            double r = After(prompt, "R"), x = After(prompt, capacitor ? "C" : "L"), rate = capacitor ? 1 / (r * x) : r / x;
            double q = 0, t = 0, h = 1e-4 / rate;
            while (q < share) { q += h * rate * (1 - (q + h * rate * (1 - q) / 2)); t += h; }
            return t;
        }

        [Test]
        public void 時定数と到達時間の答えは_時間を細かく進めた計算と同じ()
        {
            foreach (var e in Questions<TransientLesson>("tau").Take(60)) Check(e, TimeTo(e.Prompt, 1 - System.Math.Exp(-1)));
            foreach (var e in Questions<TransientLesson>("time").Take(60)) Check(e, TimeTo(e.Prompt, double.Parse(Regex.Match(e.Prompt, @"([\d.]+)%").Groups[1].Value, CultureInfo.InvariantCulture) / 100), 0.0075);
        }

        [Test]
        public void 充電と放電の値_直後と十分あとの電流_エネルギーの答えは正しい()
        {
            foreach (var e in Questions<TransientLesson>("value"))
            {
                double v = Value(Regex.Match(e.Prompt, @"は (\d+ V)。").Groups[1].Value), n = double.Parse(Regex.Match(e.Prompt, @"(\d+) 倍").Groups[1].Value);
                Assert.IsTrue(e.Prompt.Contains("充電") ^ e.Prompt.Contains("放電"), e.Prompt);
                double left = v, steps = 20000 * n;
                for (var i = 0; i < steps; i++) left *= 1 - 1 / 20000.0 + 0.5 / (20000.0 * 20000.0);
                Check(e, e.Prompt.Contains("充電") ? v - left : left);
            }
            var seen = new HashSet<(bool, bool)>();
            foreach (var e in Questions<TransientLesson>("moment"))
            {
                bool capacitor = e.Prompt.Contains("コンデンサ"), start = e.Prompt.Contains("直後");
                Assert.IsTrue(capacitor ^ e.Prompt.Contains("コイル"), e.Prompt);
                Assert.IsTrue(start ^ e.Prompt.Contains("十分"), e.Prompt);
                double full = Value(Regex.Match(e.Prompt, @"\d+ V").Value) / Value(Regex.Match(e.Prompt, @"\d+ Ω").Value);
                // 直後のコンデンサは導線、コイルは開放。十分あとはその逆
                Check(e, capacitor == start ? full : 0, capacitor == start ? 0.001 : 1);
                seen.Add((capacitor, start));
            }
            Assert.AreEqual(4, seen.Count);
            foreach (var e in Questions<TransientLesson>("energy"))
            {
                var capacitor = e.Prompt.Contains("μF");
                double x = Value(Regex.Match(e.Prompt, capacitor ? @"\d+ μF" : @"\d+ mH").Value), y = Value(Regex.Match(e.Prompt, capacitor ? @"\d+ V" : @"\d+ A").Value);
                // 0 から少しずつ増やすときの仕事を足す（台形）
                Check(e, Enumerable.Range(0, 1000).Sum(k => x * (k + 0.5) / 1000 * y * y / 1000));
            }
        }

        // ---- 交流 ----

        [Test]
        public void リアクタンスとインピーダンスと共振の答えは_複素数の計算と同じ()
        {
            foreach (var e in Questions<ImpedanceLesson>("reactance"))
            {
                double w = 2 * System.Math.PI * Value(Regex.Match(e.Prompt, @"\d+ Hz").Value);
                var coil = Regex.Match(e.Prompt, @"\d+ mH");
                Check(e, coil.Success ? (new Complex(0, w) * Value(coil.Value)).Magnitude : (1 / (new Complex(0, w) * Value(Regex.Match(e.Prompt, @"\d+ μF").Value))).Magnitude);
            }
            foreach (var e in Questions<ImpedanceLesson>("impedance")) Check(e, new Complex(After(e.Prompt, "R"), After(e.Prompt, "X_L") - After(e.Prompt, "X_C")).Magnitude);
            foreach (var e in Questions<ImpedanceLesson>("resonance"))
            {
                // 二分法で X_L = X_C になる周波数を探す
                double l = After(e.Prompt, "L"), c = After(e.Prompt, "C"), lo = 1, hi = 1e5;
                for (var i = 0; i < 80; i++) { var f = (lo + hi) / 2; if (2 * System.Math.PI * f * l > 1 / (2 * System.Math.PI * f * c)) hi = f; else lo = f; }
                Check(e, lo);
            }
        }

        [Test]
        public void 位相の遅れ進みは_複素数で求めた電流の角度と同じ()
        {
            var seen = new HashSet<string>();
            foreach (var e in Questions<ImpedanceLesson>("phase"))
            {
                var current = 1 / new Complex(After(e.Prompt, "R"), After(e.Prompt, "X_L") - After(e.Prompt, "X_C"));
                var expected = System.Math.Abs(current.Phase) < 1e-9 ? "位相は同じ" : current.Phase < 0 ? "電流が遅れる" : "電流が進む";
                Assert.AreEqual(expected, Correct(e), e.Prompt);
                seen.Add(expected);
            }
            Assert.AreEqual(3, seen.Count);
        }

        [Test]
        public void 交流の電力の答えは_波形を平均した値と同じ()
        {
            foreach (var e in Questions<ImpedanceLesson>("power"))
            {
                double v = After(e.Prompt, "電圧"), i = After(e.Prompt, "電流"), phi = System.Math.Acos(After(e.Prompt, "力率"));
                // 有効電力は同時刻の積の平均、無効電力は電圧を 1/4 周期ずらした積の平均
                var shift = e.Prompt.Contains("無効") ? -System.Math.PI / 2 : 0;
                Assert.IsTrue(e.Prompt.Contains("無効") ^ e.Prompt.Contains("有効電力は"));
                Check(e, Enumerable.Range(0, 360).Average(k => 2 * v * i * System.Math.Sin(k * System.Math.PI / 180 + shift) * System.Math.Sin(k * System.Math.PI / 180 - phi)));
            }
        }

        // ---- フィルタ ----

        [Test]
        public void カットオフと振幅の比の答えは_複素数の分圧と同じ()
        {
            foreach (var e in Questions<ResponseLesson>("cutoff"))
            {
                double r = After(e.Prompt, "R"), c = After(e.Prompt, "C"), f = Value(Correct(e));
                Assert.AreEqual(1 / System.Math.Sqrt(2), (1 / (1 + new Complex(0, 2 * System.Math.PI * f * r * c))).Magnitude, 0.003, e.Prompt);
                foreach (var w in e.Choices.Where(x => x.Id != e.Correct)) Assert.Greater(System.Math.Abs(Value(w.Label) / f - 1), 0.1);
            }
            foreach (var e in Questions<ResponseLesson>("gain"))
            {
                var j = new Complex(0, Value(Regex.Match(e.Prompt, @"周波数の (\S+ 倍)").Groups[1].Value));
                Assert.IsTrue(e.Prompt.Contains("ローパス") ^ e.Prompt.Contains("ハイパス"));
                Check(e, ((e.Prompt.Contains("ハイパス") ? j : 1) / (1 + j)).Magnitude, 0.0011);
            }
        }

        [Test]
        public void デシベルと傾きとフィルタの種類の答えは_正しい()
        {
            foreach (var e in Questions<ResponseLesson>("decibel")) Assert.AreEqual(Value(Regex.Match(e.Prompt, @"入力の (\S+ 倍)").Groups[1].Value), System.Math.Pow(10, Value(Correct(e)) / 20), 0.02 * System.Math.Pow(10, Value(Correct(e)) / 20), e.Prompt);
            foreach (var e in Questions<ResponseLesson>("slope"))
            {
                // カットオフの 1000 倍から k 倍にしたときの差を、実際のフィルタで計算する
                var filter = new RcFilter(false, 1000, 1e-6);
                double f = 1000 * filter.Cutoff, k = Value(Regex.Match(e.Prompt, @"周波数を (\d+ 倍)").Groups[1].Value);
                Assert.AreEqual(filter.Decibels(k * f) - filter.Decibels(f), Value(Correct(e)), 0.051, e.Prompt);
            }
            foreach (var e in Questions<ResponseLesson>("which"))
            {
                var acrossC = e.Prompt.Contains("、コンデンサの両端");
                Assert.IsTrue(acrossC ^ e.Prompt.Contains("、抵抗の両端"), e.Prompt);
                Complex Out(double x) => acrossC ? 1 / (1 + new Complex(0, x)) : new Complex(0, x) / (1 + new Complex(0, x));
                Assert.AreEqual(Out(0.01).Magnitude > Out(100).Magnitude ? "ローパスフィルタ" : "ハイパスフィルタ", Correct(e));
            }
        }

        [Test]
        public void 交流とフィルタは_Geminiの手計算の例と合う()
        {
            void Near(double expected, double actual) => Assert.AreEqual(expected, actual, System.Math.Abs(expected) * 5e-6);
            var a = new SeriesImpedance(100, 50, 30, 0.1);
            Near(43.4392, a.Impedance); Near(2.30207, a.Current); Near(69.0621, a.ResistorVoltage); Near(72.3217, a.InductorVoltage); Near(46.3207, a.Phase * 180 / System.Math.PI); Near(158.986, a.Active); Near(166.490, a.Reactive);
            var b = new SeriesImpedance(50, 100, 40, 0, 50e-6);
            Near(51.1196, b.Impedance); Near(0.978099, b.Current); Near(-38.5119, b.Phase * 180 / System.Math.PI); Near(38.2671, b.Active); Near(-30.4520, b.Reactive);
            var d = new SeriesImpedance(20, 200, 10, 0.1, 10e-6);
            Near(47.1587, d.Impedance); Near(53.2940, d.InductorVoltage); Near(33.7488, d.CapacitorVoltage); Near(77.7575, d.Phase * 180 / System.Math.PI); Near(159.155, d.Resonance.Value);
            var low = new RcFilter(false, 1000, 100e-9);
            Near(1591.55, low.Cutoff); Near(0.157177, low.Gain(10000)); Near(-16.0722, low.Decibels(10000)); Near(-15.9636, low.Asymptote(10000)); Near(-80.9569, low.Phase(10000) * 180 / System.Math.PI);
            var high = new RcFilter(true, 10000, 10e-9);
            Near(0.0627082, high.Gain(100)); Near(-24.0535, high.Decibels(100)); Near(86.4047, high.Phase(100) * 180 / System.Math.PI); Near(-44.0366, high.Decibels(10));
        }

        [Test]
        public void 量の書き方()
        {
            Assert.AreEqual("−0.5 A", Quantity.Of(new ILW.Models.Eng.Circuits.Rational(-1, 2), "A"));
            Assert.AreEqual("約 3.333 V", Quantity.Of(new ILW.Models.Eng.Circuits.Rational(10, 3), "V"));
            Assert.AreEqual("約 3.33 mA", Quantity.Of(new ILW.Models.Eng.Circuits.Rational(1, 300), "A"));
            Assert.AreEqual("0 V", Quantity.Si(1e-15, "V"));
            Assert.AreEqual("0.0°", Quantity.Degrees(-1e-5));
        }
    }
}
