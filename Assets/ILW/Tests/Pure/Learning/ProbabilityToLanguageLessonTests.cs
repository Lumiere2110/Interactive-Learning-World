using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Lessons.Math.Discrete;
using ILW.Models.Math.Graphs;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>
    /// 確率・グラフ・情報と符号・オートマトンの確認問題を、画面に出る文だけを読んで、教材とは別の方法で解き直す。
    /// 手計算の例（docs/S6_LESSONS_DESIGN.md）とも比べる。
    /// </summary>
    public class ProbabilityToLanguageLessonTests
    {
        private const int Seeds = 200;

        private static IEnumerable<SingleChoice> Questions<T>(string kind, int seeds = Seeds) where T : LabLesson, new()
        {
            var l = LabLessonTests.Load<T>();
            for (var s = 0; s < seeds; s++) yield return (SingleChoice)l.CreateExercise(kind, s);
        }

        private static string Correct(SingleChoice e) => e.Choices.Single(c => c.Id == e.Correct).Label;
        private static IEnumerable<string> Wrong(SingleChoice e) => e.Choices.Where(c => c.Id != e.Correct).Select(c => c.Label);
        private static double[] Numbers(string s) => Regex.Matches(s, @"\d+(\.\d+)?").Cast<Match>().Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray();
        private static (long top, long bottom) Fraction(string s) { var x = s.Split('/'); return (long.Parse(x[0]), x.Length > 1 ? long.Parse(x[1]) : 1); }
        private static void SameFraction(long top, long bottom, string label, string where) { var (a, b) = Fraction(label); Assert.AreEqual(top * b, a * bottom, where + " → " + label); }
        private static IEnumerable<string> Words(int max, string letters = "01")
        {
            var row = new List<string> { "" };
            for (var n = 0; n <= max; n++) { foreach (var w in row) yield return w; row = row.SelectMany(w => letters.Select(c => w + c)).ToList(); }
        }

        // ---- 確率 ----

        [Test]
        public void ベイズの答えは_割合をそのまま掛けて割った値と同じ()
        {
            foreach (var e in Questions<ProbabilityLesson>("bayes"))
            {
                var n = Numbers(e.Prompt); // 割合、1（人）、感度、特異度
                double a = n[0] / 100, s = n[2] / 100, f = 1 - n[3] / 100, answer = 100 * a * s / (a * s + (1 - a) * f);
                Assert.AreEqual(answer, Numbers(Correct(e))[0], 0.0501, e.Prompt);
                foreach (var w in Wrong(e)) Assert.Greater(System.Math.Abs(Numbers(w)[0] - answer), 0.05, e.Prompt + w);
            }
        }

        [Test]
        public void 条件付き確率と二項分布の答えは_全部を並べて数えた割合と同じ()
        {
            foreach (var e in Questions<ProbabilityLesson>("conditional"))
            {
                var n = Numbers(e.Prompt).Select(x => (int)x).ToArray(); // 両方、A だけ、B だけ、どちらでもない、1 個
                var items = Enumerable.Repeat("AB", n[0]).Concat(Enumerable.Repeat("A", n[1])).Concat(Enumerable.Repeat("B", n[2])).Concat(Enumerable.Repeat("", n[3])).ToList();
                StringAssert.Contains("P(A | B)", e.Prompt);
                SameFraction(items.Count(x => x == "AB"), items.Count(x => x.Contains("B")), Correct(e), e.Prompt);
            }
            foreach (var e in Questions<ProbabilityLesson>("binomial"))
            {
                var m = Regex.Match(e.Prompt, @"確率が (\d+)/(\d+) の独立な試行を (\d+) 回する。ちょうど (\d+) 回");
                int a = int.Parse(m.Groups[1].Value), b = int.Parse(m.Groups[2].Value), n = int.Parse(m.Groups[3].Value), k = int.Parse(m.Groups[4].Value);
                // b 面のさいころを n 回振り、a 面以下を成功とみなして全部並べる
                var rows = (long)System.Math.Pow(b, n);
                var hits = 0L;
                for (var i = 0L; i < rows; i++) { long x = i; var success = 0; for (var j = 0; j < n; j++) { if (x % b < a) success++; x /= b; } if (success == k) hits++; }
                SameFraction(hits, rows, Correct(e), e.Prompt);
            }
        }

        [Test]
        public void 独立と排反の答えと_期待値と分散の答えは_定義どおり()
        {
            var kinds = new HashSet<string>();
            foreach (var e in Questions<ProbabilityLesson>("independent"))
            {
                var n = Numbers(e.Prompt);
                Assert.IsTrue(n[2] <= System.Math.Min(n[0], n[1]) && n[0] + n[1] - n[2] <= 1 + 1e-9, "ありえる確率：" + e.Prompt);
                var expected = System.Math.Abs(n[0] * n[1] - n[2]) < 1e-9 ? "独立" : n[2] == 0 ? "排反（独立ではない）" : "独立でも排反でもない";
                Assert.AreEqual(expected, Correct(e), e.Prompt);
                kinds.Add(expected);
            }
            Assert.AreEqual(3, kinds.Count);
            foreach (var e in Questions<ProbabilityLesson>("spread"))
            {
                var rows = Regex.Matches(e.Prompt, @"(\d+) 点が確率 (0\.\d)").Cast<Match>().SelectMany(m => Enumerable.Repeat(double.Parse(m.Groups[1].Value), (int)System.Math.Round(10 * double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)))).ToList();
                Assert.AreEqual(10, rows.Count, e.Prompt);
                var mean = rows.Average();
                var answer = e.Prompt.Contains("期待値は") ? mean : rows.Select(x => (x - mean) * (x - mean)).Average();
                Assert.AreEqual(answer, Numbers(Correct(e))[0], 1e-9, e.Prompt);
                foreach (var w in Wrong(e)) Assert.Greater(System.Math.Abs(Numbers(w)[0] - answer), 1e-3, e.Prompt + w);
            }
        }

        [Test]
        public void 確率の設計の例()
        {
            Assert.AreEqual("1/6（約 16.67%）", ProbabilityLesson.Both(new ProbabilityResult(ProbabilityLesson.Test(10, 99, 95)).After.Value));
            Assert.AreEqual("99/124（約 79.84%）", ProbabilityLesson.Both(new ProbabilityResult(ProbabilityLesson.Test(10, 99, 95, 2)).After.Value));
            var b = new ProbabilityResult(ProbabilityLesson.Binomial(4, 50, 2));
            Assert.AreEqual("3/8", b.Counts.Of(2).ToString());
            Assert.AreEqual("2", b.Counts.Mean.ToString());
            Assert.AreEqual("1", b.Counts.Variance.ToString());
            Assert.IsNull(new ProbabilityResult(ProbabilityLesson.Test(0, 99, 100)).After, "陽性が起きないなら決まらない");
            Assert.AreEqual("0%", ProbabilityLesson.Pct(0));
            Assert.AreEqual("100%", ProbabilityLesson.Pct(1));
        }

        // ---- グラフ ----

        private static (int n, List<(int a, int b)> edges) ReadGraph(string s) =>
            (int.Parse(Regex.Match(s, "頂点が (\\d+) 個").Groups[1].Value), Regex.Matches(s, "([A-H])–([A-H])").Cast<Match>().Select(m => (m.Groups[1].Value[0] - 'A', m.Groups[2].Value[0] - 'A')).ToList());

        [Test]
        public void 辺の数の答えは_その次数のグラフを実際に作った結果と同じ()
        {
            var impossible = 0;
            foreach (var e in Questions<GraphLesson>("degrees"))
            {
                var n = Numbers(e.Prompt).Select(x => (int)x).ToList();
                var d = n.Skip(1).ToList();
                Assert.AreEqual(n[0], d.Count, e.Prompt);
                // いちばん次数の大きい頂点から順に、次数の大きい頂点へつないでいく（ハベル・ハキミの方法）
                var edges = 0;
                var ok = true;
                var rest = d.ToList();
                while (ok && rest.Any(x => x > 0))
                {
                    rest = rest.OrderByDescending(x => x).ToList();
                    var k = rest[0];
                    rest.RemoveAt(0);
                    for (var i = 0; i < k; i++) if (i >= rest.Count || --rest[i] < 0) ok = false; else edges++;
                }
                if (ok) Assert.AreEqual(edges + " 本", Correct(e), e.Prompt); else { impossible++; StringAssert.Contains("作れない", Correct(e), e.Prompt); }
            }
            Assert.Greater(impossible, 20);
        }

        [Test]
        public void 一筆書きと色の数の答えは_全部試した結果と同じ()
        {
            foreach (var e in Questions<GraphLesson>("euler", 120))
            {
                var (n, edges) = ReadGraph(e.Prompt);
                bool open = false, closed = false;
                void Go(int start, int at, int used)
                {
                    if (closed) return;
                    if (used == (1 << edges.Count) - 1) { if (at == start) closed = true; else open = true; return; }
                    if (open && !closed && used == 0 && start > 0) return; // 開いた道があれば、閉じた道は無い
                    for (var i = 0; i < edges.Count; i++)
                        if ((used >> i & 1) == 0 && (edges[i].a == at || edges[i].b == at)) { Go(start, edges[i].a + edges[i].b - at, used | 1 << i); if (open || closed) return; }
                }
                for (var s = 0; s < n && !open && !closed; s++) Go(s, s, 0);
                StringAssert.StartsWith(closed ? "出発点に戻る" : open ? "始まりと終わりが違う" : "一筆書きはできない", Correct(e), e.Prompt);
            }
            foreach (var e in Questions<GraphLesson>("colors"))
            {
                var (n, edges) = ReadGraph(e.Prompt);
                var least = Enumerable.Range(1, 6).First(k => Enumerable.Range(0, (int)System.Math.Pow(k, n)).Any(x => { var c = new int[n]; for (var i = 0; i < n; i++) { c[i] = x % k; x /= k; } return edges.All(y => c[y.a] != c[y.b]); }));
                Assert.AreEqual(least + " 色", Correct(e), e.Prompt);
            }
        }

        [Test]
        public void 面の数と_問題の言いかえの答え()
        {
            foreach (var e in Questions<GraphLesson>("faces"))
            {
                var n = Numbers(e.Prompt);
                Assert.LessOrEqual(n[1], 3 * n[0] - 6, "実際に描ける数：" + e.Prompt);
                Assert.AreEqual(2, n[0] - n[1] + Numbers(Correct(e))[0], e.Prompt);
            }
            foreach (var e in Questions<GraphLesson>("model", 80))
            {
                var p = e.Prompt;
                var expected = p.Contains("交わら") ? "平面グラフ" : p.Contains("別の時間") || p.Contains("違うチャンネル") ? "彩色" : p.Contains("すべての道") || p.Contains("すべての線") ? "オイラー路" : "ハミルトン路";
                StringAssert.StartsWith(expected, Correct(e), p);
            }
        }

        [Test]
        public void グラフの設計の例()
        {
            GraphResult Of(string preset) => new GraphResult(LabLessonTests.Load<GraphLesson>().Presets.Single(p => p.Id == preset).Values);
            Assert.AreEqual((10, false), (Of("k5").Graph.EdgeCount, Of("k5").Graph.Planar));
            Assert.AreEqual((9, false, false), (Of("k33").Graph.EdgeCount, Of("k33").Graph.Planar, Of("k33").HasTriangle));
            Assert.AreEqual((12, 6), (GraphLesson.Cube.EdgeCount, GraphLesson.Cube.Faces.Value));
            Assert.IsTrue(Enumerable.Range(0, 8).All(v => GraphLesson.Cube.Degree(v) == 3) && GraphLesson.Cube.ChromaticNumber == 2);
            Assert.AreEqual("cycle", Of("cube").HamiltonId);
            Assert.AreEqual("trail", Of("envelope").EulerId);
            Assert.AreEqual(4, Of("wheel").Chromatic);
        }

        [Test]
        public void 平面グラフなら_辺が交わらない置き方が見つかる()
        {
            var rng = new Random(3);
            var graphs = new List<SimpleGraph> { GraphLesson.Cube, SimpleGraph.Complete(4), SimpleGraph.CompleteBipartite(2, 6), SimpleGraph.Cycle(8), new SimpleGraph(8, new (int, int)[0]) };
            for (var i = 0; i < 150; i++)
            {
                var n = rng.Next(2, 9);
                // 平面でなくなるまで辺を足す（辺が多い、いちばん描きにくい形まで試す）
                var g = new SimpleGraph(n, new (int, int)[0]);
                foreach (var e in (from a in Enumerable.Range(0, n) from b in Enumerable.Range(0, a) select (b, a)).OrderBy(_ => rng.Next()))
                {
                    var next = new SimpleGraph(n, g.Edges.Append(e));
                    if (next.Planar) g = next;
                    if (i % 2 == 0 && g.EdgeCount >= n + 2) break;
                }
                graphs.Add(g);
            }
            foreach (var g in graphs)
            {
                var where = g.VertexCount + "：" + string.Join(" ", g.Edges);
                var p = PlanarDrawing.Find(g);
                Assert.IsNotNull(p, where);
                Assert.AreEqual(g.VertexCount, p.Distinct().Count(), where);
                // 線分を細かい点に分け、別の辺との距離が 0 に近づかないことを確かめる
                foreach (var e in g.Edges)
                    foreach (var f in g.Edges)
                    {
                        if (new[] { e.a, e.b, f.a, f.b }.Distinct().Count() < 4) continue;
                        Assert.IsFalse(PlanarDrawing.Cross(p[e.a], p[e.b], p[f.a], p[f.b]), where);
                        double Side((int x, int y) a, (int x, int y) b, (int x, int y) q) => (double)(b.x - a.x) * (q.y - a.y) - (double)(b.y - a.y) * (q.x - a.x);
                        Assert.IsFalse(Side(p[e.a], p[e.b], p[f.a]) * Side(p[e.a], p[e.b], p[f.b]) < 0 && Side(p[f.a], p[f.b], p[e.a]) * Side(p[f.a], p[f.b], p[e.b]) < 0, where);
                    }
                foreach (var e in g.Edges) for (var v = 0; v < g.VertexCount; v++) if (v != e.a && v != e.b) Assert.IsFalse(PlanarDrawing.OnSegment(p[e.a], p[e.b], p[v]), where);
            }
            Assert.IsNull(PlanarDrawing.Find(SimpleGraph.Complete(5)));
        }

        // ---- 情報と符号 ----

        [Test]
        public void 情報量とエントロピーの答えは_定義どおり()
        {
            foreach (var e in Questions<CodeLesson>("self"))
            {
                var p = Regex.Matches(e.Prompt, @"1/(\d+)").Cast<Match>().Select(m => 1.0 / int.Parse(m.Groups[1].Value)).Aggregate(1.0, (a, b) => a * b);
                Assert.AreEqual(-System.Math.Log(p, 2), Numbers(Correct(e))[0], 1e-9, e.Prompt);
            }
            foreach (var e in Questions<CodeLesson>("entropy"))
            {
                var p = Regex.Matches(e.Prompt, @"：1/(\d+)").Cast<Match>().Select(m => 1.0 / int.Parse(m.Groups[1].Value)).ToList();
                Assert.AreEqual(1, p.Sum(), 1e-12, "確率の合計：" + e.Prompt);
                var h = p.Sum(x => -x * System.Math.Log(x, 2));
                Assert.AreEqual(h, Numbers(Correct(e))[0], 1e-9, e.Prompt);
                foreach (var w in Wrong(e)) Assert.Greater(System.Math.Abs(Numbers(w)[0] - h), 1e-3, e.Prompt + w);
            }
        }

        [Test]
        public void ハフマン符号の答えは_作れる長さの組を全部試した最小と同じ()
        {
            foreach (var e in Questions<CodeLesson>("huffman", 120))
            {
                var w = Regex.Matches(e.Prompt, @"：(\d+) 回").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)).ToArray();
                var best = int.MaxValue;
                void Go(int i, double kraft, int sum)
                {
                    if (kraft > 1 + 1e-12 || sum >= best) return;
                    if (i == w.Length) { best = sum; return; }
                    for (var l = 1; l < w.Length + 1; l++) Go(i + 1, kraft + System.Math.Pow(2, -l), sum + w[i] * l);
                }
                Go(0, 0, 0);
                Assert.AreEqual(best, Numbers(Correct(e))[0], e.Prompt);
            }
        }

        [Test]
        public void 距離と訂正の答えは_全部の組と列を調べた結果と同じ()
        {
            foreach (var e in Questions<CodeLesson>("distance"))
            {
                var w = Regex.Matches(e.Prompt, "[01]{6}").Cast<Match>().Select(m => m.Value).ToList();
                Assert.AreEqual(4, w.Count);
                var least = (from a in w from b in w where a != b select a.Where((c, i) => c != b[i]).Count()).Min();
                Assert.AreEqual(least, Numbers(Correct(e))[0], e.Prompt);
            }
            foreach (var e in Questions<CodeLesson>("ability"))
            {
                // 距離 d の 2 語 0…0 と 1…1 で、t 個の誤りがあっても必ずもとの語の方が近い最大の t
                var d = (int)Numbers(e.Prompt)[0];
                Assert.AreEqual(Enumerable.Range(0, d).Last(t => Enumerable.Range(0, t + 1).All(x => x < d - x)), Numbers(Correct(e))[0], e.Prompt);
            }
            // 3 つの検査が全部合う 7 ビットの列が符号語（16 個）
            var words = Words(7).Where(x => x.Length == 7 && new[] { new[] { 1, 3, 5, 7 }, new[] { 2, 3, 6, 7 }, new[] { 4, 5, 6, 7 } }.All(c => c.Count(p => x[p - 1] == '1') % 2 == 0)).ToList();
            Assert.AreEqual(16, words.Count);
            foreach (var e in Questions<CodeLesson>("hamming"))
            {
                var got = Regex.Match(e.Prompt, "[01]{7}").Value;
                var sent = words.Single(x => x.Where((c, i) => c != got[i]).Count() == 1);
                Assert.AreEqual(string.Concat(sent[2], sent[4], sent[5], sent[6]), Correct(e), e.Prompt);
            }
        }

        [Test]
        public void 符号の設計の例と_誤りの数ごとの結末()
        {
            var h = new CodeResult(CodeLesson.Weights(4, 2, 1, 1));
            Assert.AreEqual(1.75, h.H, 1e-12);
            Assert.AreEqual("7/4", h.Code.AverageLength.ToString());
            Assert.AreEqual("0110011", new CodeResult(CodeLesson.Send(CodeCase.Hamming, "1011")).Sent);
            var five = new CodeResult(CodeLesson.Send(CodeCase.Hamming, "1011", 5));
            Assert.AreEqual(("0110111", 5, "fixed"), (five.Received, five.Syndrome, five.Verdict));
            for (var data = 0; data < 16; data++)
                for (var flips = 0; flips < 128; flips++)
                {
                    var places = Enumerable.Range(1, 7).Where(p => (flips >> (p - 1) & 1) != 0).ToArray();
                    var d = Convert.ToString(data, 2).PadLeft(4, '0');
                    var v = new CodeResult(CodeLesson.Send(CodeCase.Hamming, d, places)).Verdict;
                    if (places.Length < 3) Assert.AreEqual(new[] { "clean", "fixed", "wrong" }[places.Length], v, d + " " + flips);
                    else Assert.IsTrue(v == "wrong" || v == "missed", d + " " + flips);
                    if (flips < 32) Assert.AreEqual(places.Length == 0 ? "clean" : places.Length % 2 == 0 ? "missed" : "found", new CodeResult(CodeLesson.Send(CodeCase.Parity, d, places)).Verdict);
                }
        }

        // ---- オートマトン ----

        [Test]
        public void 遷移表をたどる答えと_状態の集まりの答え()
        {
            foreach (var e in Questions<AutomatonLesson>("trace"))
            {
                var t = Regex.Matches(e.Prompt, @"q(\d)：0 → q(\d)、1 → q(\d)").Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => new[] { m.Groups[2].Value, m.Groups[3].Value });
                Assert.AreEqual(3, t.Count);
                var at = "0";
                foreach (var c in Regex.Match(e.Prompt, "[01]{4,}").Value) at = t[at][c - '0'];
                Assert.AreEqual("q" + at, Correct(e), e.Prompt);
            }
            foreach (var e in Questions<AutomatonLesson>("step"))
            {
                var t = Regex.Matches(e.Prompt, @"(q\d)：0 → (\S+?)、1 → (\S+)").Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => new[] { m.Groups[2].Value, m.Groups[3].Value });
                var ask = Regex.Match(e.Prompt, @"いま (\S+) に居られるとき、([01]) を");
                var to = new SortedSet<string>(ask.Groups[1].Value.Split('・').SelectMany(q => t[q][ask.Groups[2].Value[0] - '0'].Split('・')).Where(q => q != "∅"));
                Assert.AreEqual(string.Join("・", to), Correct(e), e.Prompt);
            }
        }

        [Test]
        public void 正規表現の答えは_NETの正規表現と同じ()
        {
            foreach (var e in Questions<AutomatonLesson>("match"))
            {
                var r = Regex.Match(e.Prompt, @"^(\S+) に合う").Groups[1].Value;
                Assert.IsTrue(Regex.IsMatch(Correct(e), "^(" + r + ")$"), e.Prompt + Correct(e));
                foreach (var w in Wrong(e)) Assert.IsFalse(Regex.IsMatch(w, "^(" + r + ")$"), e.Prompt + w);
            }
        }

        [Test]
        public void 言葉の説明に合う正規表現は_正解の1つだけ()
        {
            bool Even(int n) => n % 2 == 0;
            var rules = new (string key, Func<string, bool> ok)[]
            {
                ("0 で終わる", w => w.EndsWith("0")), ("「01」という並び", w => w.Contains("01")), ("長さが偶数", w => Even(w.Length)), ("1 の個数が偶数", w => Even(w.Count(c => c == '1'))),
                ("0 で始まり、1 で終わる", w => w.StartsWith("0") && w.EndsWith("1")), ("0 が何個か並び", w => !w.Contains("10")),
            };
            var all = Words(8).ToList();
            var seen = new HashSet<string>();
            foreach (var e in Questions<AutomatonLesson>("describe", 60))
            {
                var (key, ok) = rules.Single(r => e.Prompt.Contains(r.key));
                seen.Add(key);
                bool Fits(string r) => all.All(w => Regex.IsMatch(w, "^(" + r + ")$") == ok(w));
                Assert.IsTrue(Fits(Correct(e)), e.Prompt + Correct(e));
                foreach (var w in Wrong(e)) Assert.IsFalse(Fits(w), e.Prompt + w);
            }
            Assert.AreEqual(rules.Length, seen.Count);
        }

        [Test]
        public void 文法で作れる文字列は_規則を順に使って書き出したものと同じ()
        {
            foreach (var g in Questions<AutomatonLesson>("generate").GroupBy(e => Regex.Match(e.Prompt, "文法 (.*) で作れる").Groups[1].Value))
            {
                var start = g.Key[0].ToString();
                var rights = g.Key.Substring(4).Split(new[] { " | " }, StringSplitOptions.None).Select(r => r == "ε" ? "" : r).ToList();
                // 記号（変数でない文字）が 8 個までの途中の列を全部書き出す
                var seen = new HashSet<string> { start };
                var queue = new Queue<string>(seen);
                while (queue.Count > 0)
                {
                    var s = queue.Dequeue();
                    var i = s.IndexOf(start, StringComparison.Ordinal);
                    if (i < 0) continue;
                    foreach (var r in rights)
                    {
                        var next = s.Substring(0, i) + r + s.Substring(i + 1);
                        if (next.Count(c => c.ToString() != start) <= 8 && next.Length <= 14 && seen.Add(next)) queue.Enqueue(next);
                    }
                }
                foreach (var e in g)
                {
                    Assert.IsTrue(seen.Contains(Correct(e)), e.Prompt + Correct(e));
                    foreach (var w in Wrong(e)) Assert.IsFalse(seen.Contains(w), e.Prompt + w);
                }
            }
        }

        [Test]
        public void オートマトンの設計の例()
        {
            Assert.AreEqual(4, new AutomatonResult(AutomatonLesson.FromLast(AutomatonCase.Subset, 2, "")).Dfa.StateCount);
            Assert.AreEqual(8, new AutomatonResult(AutomatonLesson.FromLast(AutomatonCase.Subset, 3, "")).Dfa.StateCount);
            Assert.AreEqual(new[] { 1, 1, 2, 5 }, Enumerable.Range(1, 4).Select(n => new AutomatonResult(AutomatonLesson.Parse(1, n)).TreeCount).ToArray());
            for (var n = 1; n <= 4; n++) foreach (var g in new[] { 0, 2, 3 }) Assert.AreEqual(1, new AutomatonResult(AutomatonLesson.Parse(g, n)).TreeCount);
            foreach (var r in AutomatonLesson.Expressions) Assert.LessOrEqual(new AutomatonResult(AutomatonLesson.Regex(AutomatonLesson.Expressions.ToList().IndexOf(r), "")).Least.StateCount, 4, r);
            // 選べる式の言葉での説明も、式と合っている
            var about = new Func<string, bool>[] { w => w.EndsWith("01"), w => !w.Contains("10"), w => w.Replace("01", "") == "" , w => w.Length > 1 && w[w.Length - 2] == '1', w => w.Count(c => c == '1') % 2 == 0, w => w.StartsWith("1") && w.EndsWith("0") };
            for (var i = 0; i < about.Length; i++) foreach (var w in Words(8)) if (i != 2 || w.Length % 2 == 0) Assert.AreEqual(about[i](w), Regex.IsMatch(w, "^(" + AutomatonLesson.Expressions[i] + ")$"), AutomatonLesson.Expressions[i] + " " + w);
        }
    }
}
