using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Math.Logic;
using ILW.Plots;

namespace ILW.Lessons.Math.Discrete
{
    /// <summary>
    /// 「命題論理と真理値表」。記号を並べて 2 つの式を作り真理値表で比べるか、表の T/F を決めて標準形を作る。
    /// 内容の元：docs/CURRICULUM.md §2-2。
    /// </summary>
    [Lesson(IdText)]
    public sealed class PropositionLesson : LabLesson
    {
        public const string IdText = "math.logic.propositional";
        /// <summary>「記号なし」の印。</summary>
        public const string Empty = "□";

        private static readonly string[] Neg = { Empty, "¬" }, Op = { Empty, "∧", "∨", "⊕", "⇒", "⇔" }, Main = Op,
            Literal = { "P", "¬P", "Q", "¬Q", "R", "¬R", "S", "¬S" };

        // 式は 9 個の記号：¬ 文字 結合 文字 ／ 結合 ／ ¬ 文字 結合 文字
        private static IEnumerable<LabField> Blocks(string f) => new[] { Neg, Literal, Op, Literal, Main, Neg, Literal, Op, Literal }.Select((s, i) => LabField.Cycle(f + i, f, s));

        public PropositionLesson() : base(IdText, new[] { LabField.Option("mode", "setup", 2) }.Concat(Blocks("f")).Concat(Blocks("g")).Concat(new[]
        {
            new LabField("n", "table", 1, 4, v => v + " 個"),
            LabField.Bits("t", "table", 16, 4, v => 1 << v["n"], (i, on, v) => RowText(TruthTable.OfFirst(v["n"]), i) + " → " + Tf(on)),
        }).ToList()) { }

        public static string Tf(bool b) => b ? "T" : "F";
        public static string RowText(TruthTable t, int row) => string.Concat(Enumerable.Range(0, t.Variables.Count).Select(c => Tf(t.Value(row, c))));
        /// <summary>「P = T、Q = F」。</summary>
        public static string AssignmentText(TruthTable t, int row) => string.Join("、", t.Variables.Select((x, c) => Proposition.VariableNames[x] + " = " + Tf(t.Value(row, c))));

        /// <summary>設定から式を作る。</summary>
        public static Proposition Build(IReadOnlyDictionary<string, int> v, string f)
        {
            Proposition Lit(int i)
            {
                var x = Proposition.Variable(v[f + i] / 2);
                return v[f + i] % 2 == 1 ? Proposition.Not(x) : x;
            }
            Proposition Side(int i)
            {
                var x = v[f + (i + 2)] == 0 ? Lit(i + 1) : Proposition.Combine((Connective)(v[f + (i + 2)] - 1), Lit(i + 1), Lit(i + 3));
                return v[f + i] == 1 ? Proposition.Not(x) : x;
            }
            return v[f + 4] == 0 ? Side(0) : Proposition.Combine((Connective)(v[f + 4] - 1), Side(0), Side(5));
        }

        private static readonly IReadOnlyDictionary<string, int> Zero =
            new[] { "mode", "n", "t" }.Concat(Enumerable.Range(0, 9).SelectMany(i => new[] { "f" + i, "g" + i })).ToDictionary(k => k, k => k == "n" ? 2 : 0);

        private static IReadOnlyDictionary<string, int> Put(IReadOnlyDictionary<string, int> v, string f, params int[] blocks) =>
            With(v, Enumerable.Range(0, 9).SelectMany(i => new object[] { f + i, i < blocks.Length ? blocks[i] : 0 }).ToArray());

        public static IReadOnlyDictionary<string, int> Compare(int[] f, int[] g) => Put(Put(Zero, "f", f), "g", g);
        public static IReadOnlyDictionary<string, int> Table(int n, int bits) => With(Zero, "mode", 1, "n", n, "t", bits, "f2", 1, "f3", 2);

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("contra", Compare(new[] { 0, 0, 4, 2 }, new[] { 0, 3, 4, 1 })),
            new LabPreset("converse", Compare(new[] { 0, 0, 4, 2 }, new[] { 0, 2, 4, 0 })),
            new LabPreset("demorgan", Compare(new[] { 1, 0, 1, 2 }, new[] { 0, 1, 2, 3 })),
            new LabPreset("xor", Compare(new[] { 1, 0, 4, 2, 2, 0, 1, 1, 2 }, new[] { 0, 0, 3, 2 })),
            new LabPreset("chain", Compare(new[] { 0, 0, 4, 2, 1, 0, 2, 4, 4 }, new[] { 0, 0, 4, 4 })),
            new LabPreset("table", Table(3, 0b00010111)),
        };

        public override bool Uses(string id, IReadOnlyDictionary<string, int> v)
        {
            if (id == "mode") return true;
            if (id == "n" || id == "t") return v["mode"] == 1;
            if (v["mode"] == 1) return false;
            var f = id.Substring(0, 1);
            switch (id[1] - '0')
            {
                case 3: return v[f + 2] > 0;
                case 5: case 6: case 7: return v[f + 4] > 0;
                case 8: return v[f + 4] > 0 && v[f + 7] > 0;
                default: return true;
            }
        }

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new PropositionResult(v);
            CalculationStep Step(string key, params string[] a) => new CalculationStep(Text("step." + key + ".title"), Fill("step." + key + ".text", a));
            var t = r.Table;
            var steps = new List<CalculationStep>
            {
                Step("rows", "v", string.Join("、", t.Variables.Select(x => Proposition.VariableNames[x])), "n", t.Variables.Count.ToString(), "rows", t.RowCount.ToString()),
            };
            if (r.G != null)
            {
                var diff = r.Differences;
                steps.Add(diff.Count == 0 ? new CalculationStep(Text("step.compare.title"), Text("step.compare.same"))
                    : new CalculationStep(Text("step.compare.title"), Fill("step.compare.diff", "count", diff.Count.ToString(), "row", AssignmentText(t, diff[0]), "f", Tf(r.FColumn[diff[0]]), "g", Tf(r.GColumn[diff[0]]))));
                steps.Add(Step("class", "f", Text("choice." + r.ClassId(r.FColumn)), "g", Text("choice." + r.ClassId(r.GColumn))));
            }
            var name = r.G != null ? "F" : Text("word.table");
            steps.Add(Step("dnf", "x", name, "form", t.Dnf(r.FColumn) ?? Text("none.dnf")));
            steps.Add(Step("cnf", "x", name, "form", t.Cnf(r.FColumn) ?? Text("none.cnf")));
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (PropositionResult)result;
            if (r.G == null) return Fill("result.table", "count", r.FColumn.Count(x => x).ToString(), "rows", r.Table.RowCount.ToString(), "class", Text("choice." + r.ClassId(r.FColumn)));
            return Fill("result.compare", "f", r.F.ToString(), "g", r.G.ToString(), "eq", Text(r.Equivalent ? "choice.same" : "choice.diff"));
        }

        public override IReadOnlyList<PlotData> Plots(object result) => new PlotData[0];

        protected override IEnumerable<string> TextKeys => new[]
        {
            "result.compare:f,g,eq", "result.table:count,rows,class", "step.rows.title", "step.rows.text:v,n,rows", "step.compare.title", "step.compare.same", "step.compare.diff:count,row,f,g",
            "step.class.title", "step.class.text:f,g", "step.dnf.title", "step.dnf.text:x,form", "step.cnf.title", "step.cnf.text:x,form", "none.dnf", "none.cnf", "word.table", "word.row:row",
            "choice.same", "choice.diff", "choice.taut", "choice.cont", "choice.contra", "board.answer", "board.tree", "board.minterm", "board.maxterm", "fact.trues:n",
        };

        private static PropositionResult R(object r) => (PropositionResult)r;
        private static readonly string[] Same = { "same", "diff" }, Classes = { "taut", "cont", "contra" };

        protected override string ChangeText(string id, IReadOnlyDictionary<string, int> before, IReadOnlyDictionary<string, int> after)
        {
            if (id != "t") return base.ChangeText(id, before, after);
            var t = TruthTable.OfFirst(before["n"]);
            bool On(IReadOnlyDictionary<string, int> v, int i) => (v["t"] >> i & 1) == 1;
            return string.Join("、", Enumerable.Range(0, t.RowCount).Where(i => On(before, i) != On(after, i)).Select(i => Fill("word.row", "row", RowText(t, i)) + "：" + Tf(On(before, i)) + " → " + Tf(On(after, i))));
        }

        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                double Eq(object r) => R(r).Equivalent ? 1 : 0;
                string EqText(double x) => Text(x > 0 ? "choice.same" : "choice.diff");
                double Trues(object r) => R(r).FColumn.Count(x => x);
                string TrueText(double x) => Fill("fact.trues", "n", ((int)x).ToString());
                Change Compare(string key, System.Func<IReadOnlyDictionary<string, int>, IReadOnlyDictionary<string, int>> apply) =>
                    new Change(key, apply, Eq, EqText, v => v["mode"] == 0, Same, (a, b) => R(b).Equivalent ? "same" : "diff");
                Change Cell(string key, bool on) => new Change(key, v =>
                {
                    var i = Enumerable.Range(0, 1 << v["n"]).Where(k => (v["t"] >> k & 1) == (on ? 0 : 1)).DefaultIfEmpty(-1).First();
                    return i < 0 ? null : With(v, "t", v["t"] ^ (1 << i));
                }, Trues, TrueText, v => v["mode"] == 1, Classes, (a, b) => R(b).ClassId(R(b).FColumn));
                return new[]
                {
                    Compare("swap", v => v["g2"] == 0 || v["g1"] == v["g3"] ? null : With(v, "g1", v["g3"], "g3", v["g1"])),
                    Compare("andor", v => v["g2"] == 1 ? With(v, "g2", 2) : v["g2"] == 2 ? With(v, "g2", 1) : null),
                    Compare("negate", v => v["g4"] != 0 ? null : With(v, "g0", 1 - v["g0"])),
                    Cell("fill", true), Cell("clear", false),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("count", "f", "false,imply,all"), ("equiv", "f", "converse,inverse,negation,keep,one"), ("counter", "f,g", "same"), ("class", "f", "taut,cont,contra"), ("dnf", "n,rows", "cnf,false,sign"),
        };

        /// <summary>乱数で式を作る（変数は vars 種類まで。結合は 1〜3 個）。</summary>
        private static int[] RandomBlocks(SeededRandom rng, int vars, bool two)
        {
            int Lit() => rng.Next(0, vars * 2);
            return new[] { rng.Next(0, 3) == 0 ? 1 : 0, Lit(), rng.Next(1, 6), Lit(), two ? rng.Next(1, 6) : 0, two && rng.Next(0, 3) == 0 ? 1 : 0, two ? Lit() : 0, two ? rng.Next(0, 6) : 0, two ? Lit() : 0 };
        }

        private PropositionResult OnlyF(int[] blocks) => new PropositionResult(Compare(blocks, blocks), false);

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "count":
                {
                    int ImplyAsAnd(PropositionResult x, int[] b)
                    {
                        // 「前件が偽なら含意も偽」と思い込んだときの行の数（⇒ を ∧ として数える）
                        var c = b.ToArray();
                        foreach (var i in new[] { 2, 4, 7 }) if (c[i] == 4) c[i] = 1;
                        var g = Build(Compare(c, c), "f");
                        return Enumerable.Range(0, x.Table.RowCount).Count(i => g.Evaluate(x.Table.Assignment(i)));
                    }
                    var blocks = Draw(() => RandomBlocks(rng, 3, true), b =>
                    {
                        var x = OnlyF(b);
                        int k = x.FColumn.Count(y => y), rows = x.Table.RowCount;
                        return rows >= 4 && k > 0 && new[] { k, rows - k, ImplyAsAnd(x, b), rows }.Distinct().Count() >= 3;
                    });
                    var r = OnlyF(blocks);
                    int trues = r.FColumn.Count(x => x), all = r.Table.RowCount;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.count.prompt", "f", r.F.ToString()), new LabExerciseData(null, r), trues, x => (int)x + " 行",
                        new[] { ("false", (double)(all - trues)), ("imply", ImplyAsAnd(r, blocks)), ("all", all) },
                        new[] { string.Join("、", Enumerable.Range(0, all).Where(i => r.FColumn[i]).Select(i => RowText(r.Table, i))) });
                }
                case "equiv":
                {
                    int p = rng.Next(0, 4), q = Draw(() => rng.Next(0, 4), x => x != p);
                    Proposition a = Proposition.Variable(System.Math.Min(p, q)), b = Proposition.Variable(System.Math.Max(p, q));
                    if (rng.Next(0, 2) == 0) b = Proposition.Not(b);
                    Proposition not(Proposition x) => x.Symbol == "¬" ? x.Children[0] : Proposition.Not(x);
                    string T(Connective c, Proposition x, Proposition y) => Proposition.Combine(c, x, y).ToString();
                    var type = rng.Next(0, 3);
                    if (type == 0)
                        return TextQuestion(kind, seed, rng, Fill("exercise.equiv.prompt", "f", T(Connective.Implies, a, b)), null, T(Connective.Implies, not(b), not(a)), new[]
                        {
                            ("converse", T(Connective.Implies, b, a)), ("inverse", T(Connective.Implies, not(a), not(b))), ("negation", T(Connective.And, a, not(b))),
                        }, new[] { Text("why.swap") });
                    Connective c0 = type == 1 ? Connective.And : Connective.Or, c1 = type == 1 ? Connective.Or : Connective.And;
                    return TextQuestion(kind, seed, rng, Fill("exercise.equiv.prompt", "f", Proposition.Not(Proposition.Combine(c0, a, b)).ToString()), null, T(c1, not(a), not(b)), new[]
                    {
                        ("keep", T(c0, not(a), not(b))), ("one", T(c1, not(a), b)), ("negation", T(c0, a, b)),
                    }, new[] { Text("why.andor") });
                }
                case "counter":
                {
                    PropositionResult Two(int[] f, int[] g) => new PropositionResult(Compare(f, g));
                    var (x, y) = Draw(() => (RandomBlocks(rng, 2, false), RandomBlocks(rng, 2, false)), t =>
                    {
                        var z = Two(t.Item1, t.Item2);
                        return z.Table.RowCount == 4 && z.Differences.Count >= 1 && z.Differences.Count <= 2 && z.F.VariableMask == z.G.VariableMask;
                    });
                    var r = Two(x, y);
                    var row = r.Differences[rng.Next(0, r.Differences.Count)];
                    var same = Enumerable.Range(0, 4).Where(i => !r.Differences.Contains(i)).Select((i, k) => ("same~" + k, AssignmentText(r.Table, i)));
                    return TextQuestion(kind, seed, rng, Fill("exercise.counter.prompt", "f", r.F.ToString(), "g", r.G.ToString()), new LabExerciseData(null, r), AssignmentText(r.Table, row), same,
                        new[] { Fill("step.compare.diff", "count", r.Differences.Count.ToString(), "row", AssignmentText(r.Table, row), "f", Tf(r.FColumn[row]), "g", Tf(r.GColumn[row])) });
                }
                case "class":
                {
                    var want = (PropositionClass)rng.Next(0, 3);
                    var r = OnlyF(Draw(() => RandomBlocks(rng, 2, true), b => { var x = OnlyF(b); return x.Table.RowCount == 4 && TruthTable.Classify(x.FColumn) == want; }));
                    var correct = r.ClassId(r.FColumn);
                    return ChoiceQuestion(kind, seed, Fill("exercise.class.prompt", "f", r.F.ToString()), new LabExerciseData(null, r), Classes, correct,
                        new[] { string.Join("、", Enumerable.Range(0, 4).Select(i => RowText(r.Table, i) + " → " + Tf(r.FColumn[i]))) }, Classes.Where(c => c != correct).ToDictionary(c => c, c => c));
                }
                default:
                {
                    const int n = 3; // 2 個の変数では、間違いの式のどれかが必ず正解と同じ意味になる
                    var t = TruthTable.OfFirst(n);
                    // 選択肢の式どうしが、同じ意味にならない表だけを出す
                    bool[] Column(System.Func<int, bool> of) => Enumerable.Range(0, t.RowCount).Select(i => of(t.Assignment(i))).ToArray();
                    bool[] Swapped(bool[] c) => Column(a => Enumerable.Range(0, t.RowCount).Where(i => c[i]).All(i => t.Minterm(i).Any(x => x.Evaluate(a))));
                    bool[] Sign(bool[] c) => c.Reverse().ToArray();
                    var k = rng.Next(2, 4);
                    var column = Draw(() => Enumerable.Range(0, t.RowCount).Select(_ => rng.Next(0, 2) == 0).ToArray(), c =>
                        c.Count(x => x) == k && !Swapped(c).SequenceEqual(c) && !Sign(c).SequenceEqual(c));
                    var rows = Enumerable.Range(0, t.RowCount).Where(i => column[i]).ToList();
                    return TextQuestion(kind, seed, rng, Fill("exercise.dnf.prompt", "n", string.Join("、", t.Variables.Select(x => Proposition.VariableNames[x])), "rows", string.Join("・", rows.Select(i => RowText(t, i)))), null, t.Dnf(column), new[]
                    {
                        ("cnf", string.Join(" ∧ ", rows.Select(i => "(" + string.Join(" ∨ ", t.Minterm(i)) + ")"))), ("sign", t.Dnf(Sign(column))), ("false", t.Cnf(column.Select(x => !x).ToArray())),
                    }, rows.Select(i => RowText(t, i) + " → " + t.MintermText(i)));
                }
            }
        }
    }

    /// <summary>「命題論理と真理値表」の計算結果。</summary>
    public sealed class PropositionResult
    {
        public PropositionResult(IReadOnlyDictionary<string, int> v, bool compare = true)
        {
            if (v["mode"] == 1)
            {
                Table = TruthTable.OfFirst(v["n"]);
                FColumn = Enumerable.Range(0, Table.RowCount).Select(i => (v["t"] >> i & 1) == 1).ToArray();
                return;
            }
            F = PropositionLesson.Build(v, "f");
            if (compare) G = PropositionLesson.Build(v, "g");
            Table = new TruthTable(F.VariableMask | (G?.VariableMask ?? 0));
            FColumn = Table.Column(F);
            GColumn = G == null ? null : Table.Column(G);
        }

        /// <summary>式 F（表から作るときは null）。</summary>
        public Proposition F { get; }
        public Proposition G { get; }
        public TruthTable Table { get; }
        public bool[] FColumn { get; }
        public bool[] GColumn { get; }
        public IReadOnlyList<int> Differences => Enumerable.Range(0, Table.RowCount).Where(i => GColumn != null && FColumn[i] != GColumn[i]).ToList();
        public bool Equivalent => Differences.Count == 0;
        public string ClassId(bool[] column)
        {
            var c = TruthTable.Classify(column);
            return c == PropositionClass.Tautology ? "taut" : c == PropositionClass.Contingent ? "cont" : "contra";
        }
    }
}
