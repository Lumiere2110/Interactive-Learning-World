using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Math.Counting;
using ILW.Plots;

namespace ILW.Lessons.Math.Discrete
{
    public enum CountingCase { Select, Inclusion, Pigeonhole }

    /// <summary>「場合の数と数え上げ」。順列・組合せ・包除原理・鳩の巣原理を、公式と書き出しの両方で数える。内容の元：docs/CURRICULUM.md §2-5。</summary>
    [Lesson(IdText)]
    public sealed class CountingLesson : LabLesson
    {
        public const string IdText = "math.counting.basics";
        /// <summary>全部を書き出す上限。</summary>
        public const int ListLimit = 120;
        /// <summary>重複ありのときの r の上限（n^r が大きくなりすぎないように）。</summary>
        public const int RepeatLimit = 8;

        public CountingLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3), new LabField("n", "setup", 1, 12, v => v + " 種類"), new LabField("r", "setup", 0, 12, v => v + " 個"),
            LabField.Option("order", "setup", 2), LabField.Option("repeat", "setup", 2), LabField.Option("figure", "setup", 2),
            new LabField("max", "setup", 10, 100, v => "1 〜 " + v), new LabField("a", "setup", 2, 10, v => v + " の倍数"), new LabField("b", "setup", 2, 10, v => v + " の倍数"), new LabField("c", "setup", 2, 10, v => v + " の倍数"),
            new LabField("items", "setup", 1, 30, v => v + " 個"), new LabField("boxes", "setup", 1, 10, v => v + " 箱"),
        }) { }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "n", 5, "r", 3, "order", 0, "repeat", 0, "figure", 0, "max", 60, "a", 2, "b", 3, "c", 5, "items", 10, "boxes", 3);
        /// <summary>選び方の設定（ordered＝順番を区別する、repeat＝同じものを何度選んでもよい）。</summary>
        public static IReadOnlyDictionary<string, int> Select(int n, int r, bool ordered, bool repeat, bool pascal = false) =>
            With(Base, "n", n, "r", r, "order", ordered ? 0 : 1, "repeat", repeat ? 1 : 0, "figure", pascal ? 1 : 0);
        public static IReadOnlyDictionary<string, int> Inclusion(int max, int a, int b, int c) => With(Base, "mode", 1, "max", max, "a", a, "b", b, "c", c);
        public static IReadOnlyDictionary<string, int> Pigeonhole(int items, int boxes) => With(Base, "mode", 2, "items", items, "boxes", boxes);

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("permutation", Select(4, 2, true, false)), new LabPreset("combination", Select(5, 3, false, false)), new LabPreset("multiset", Select(3, 5, false, true)),
            new LabPreset("pascal", Select(6, 3, false, false, true)), new LabPreset("inclusion", Inclusion(60, 2, 3, 5)), new LabPreset("pigeonhole", Pigeonhole(10, 3)),
        };

        public override bool Uses(string id, IReadOnlyDictionary<string, int> v)
        {
            switch (id)
            {
                case "mode": return true;
                case "max": case "a": case "b": case "c": return v["mode"] == 1;
                case "items": case "boxes": return v["mode"] == 2;
                case "figure": return v["mode"] == 0 && v["order"] == 1 && v["repeat"] == 0;
                default: return v["mode"] == 0;
            }
        }

        protected override string CombinationProblem(IReadOnlyDictionary<string, int> v) =>
            v["mode"] == 0 && v["repeat"] == 1 && v["r"] > RepeatLimit ? Text("problem.repeat") : null;

        /// <summary>公式に数を入れた形。</summary>
        public static string FormulaText(int n, int r, bool ordered, bool repeat)
        {
            if (ordered && !repeat) return "P(" + n + ", " + r + ")" + (r >= 1 && r <= n ? " = " + string.Join(" × ", Enumerable.Range(0, r).Select(i => n - i)) : "");
            if (ordered) return n + "^" + r;
            return repeat ? "C(" + n + " + " + r + " − 1, " + r + ") = C(" + (n + r - 1) + ", " + r + ")" : "C(" + n + ", " + r + ")";
        }

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new CountingResult(v);
            CalculationStep Step(string key, params string[] a) => new CalculationStep(Text("step." + key + ".title"), Fill("step." + key + ".text", a));
            if (r.Case == CountingCase.Select)
            {
                var steps = new List<CalculationStep>
                {
                    Step("kind", "kind", Text("choice." + r.KindId)), Step("formula", "formula", FormulaText(r.N, r.R, r.Ordered, r.Repeat), "count", r.Count.ToString()),
                    new CalculationStep(Text("step.list.title"), r.List == null ? Fill("step.list.many", "limit", ListLimit.ToString()) : Fill("step.list.text", "count", r.List.Count.ToString())),
                };
                if (r.KindId == "comb" && r.R >= 1 && r.R <= r.N)
                    steps.Add(Step("pascal", "n", r.N.ToString(), "r", r.R.ToString(), "n1", (r.N - 1).ToString(), "r1", (r.R - 1).ToString(),
                        "x", Combinatorics.Combinations(r.N - 1, r.R - 1).ToString(), "y", Combinatorics.Combinations(r.N - 1, r.R).ToString(), "count", r.Count.ToString()));
                return (r, steps);
            }
            if (r.Case == CountingCase.Inclusion)
            {
                var u = r.Union;
                string a = u.Of[0].ToString(), b = u.Of[1].ToString(), c = u.Of[2].ToString();
                return (r, new[]
                {
                    Step("single", "max", u.Max.ToString(), "a", a, "b", b, "c", c, "na", u.A.ToString(), "nb", u.B.ToString(), "nc", u.C.ToString()),
                    Step("pair", "ab", MultiplesUnion.Lcm(u.Of[0], u.Of[1]).ToString(), "bc", MultiplesUnion.Lcm(u.Of[1], u.Of[2]).ToString(), "ca", MultiplesUnion.Lcm(u.Of[2], u.Of[0]).ToString(),
                        "nab", u.Ab.ToString(), "nbc", u.Bc.ToString(), "nca", u.Ca.ToString()),
                    Step("triple", "abc", MultiplesUnion.Lcm(MultiplesUnion.Lcm(u.Of[0], u.Of[1]), u.Of[2]).ToString(), "nabc", u.Abc.ToString()),
                    Step("sum", "s1", (u.A + u.B + u.C).ToString(), "s2", (u.Ab + u.Bc + u.Ca).ToString(), "s3", u.Abc.ToString(), "count", u.Union.ToString()),
                    Step("check", "max", u.Max.ToString(), "none", u.Regions()[0].ToString(), "count", (u.Max - u.Regions()[0]).ToString()),
                });
            }
            return (r, new[]
            {
                Step("spread", "items", r.Items.ToString(), "boxes", r.Boxes.ToString(), "q", (r.Items / r.Boxes).ToString(), "rest", (r.Items % r.Boxes).ToString(), "least", r.Least.ToString()),
                Step("next", "want", (r.Least + 1).ToString(), "boxes", r.Boxes.ToString(), "less", r.Least.ToString(), "need", Combinatorics.PigeonholeItems(r.Least + 1, r.Boxes).ToString()),
            });
        }

        public override string ResultText(object result)
        {
            var r = (CountingResult)result;
            if (r.Case == CountingCase.Select) return Fill("result.select", "kind", Text("choice." + r.KindId), "count", r.Count.ToString());
            if (r.Case == CountingCase.Inclusion) return Fill("result.inclusion", "max", r.Union.Max.ToString(), "a", r.Union.Of[0].ToString(), "b", r.Union.Of[1].ToString(), "c", r.Union.Of[2].ToString(), "count", r.Union.Union.ToString());
            return Fill("result.pigeonhole", "items", r.Items.ToString(), "boxes", r.Boxes.ToString(), "least", r.Least.ToString());
        }

        public override IReadOnlyList<PlotData> Plots(object result) => new PlotData[0];

        protected override IEnumerable<string> TextKeys => new[]
        {
            "problem.repeat", "result.select:kind,count", "result.inclusion:max,a,b,c,count", "result.pigeonhole:items,boxes,least",
            "step.kind.title", "step.kind.text:kind", "step.formula.title", "step.formula.text:formula,count", "step.list.title", "step.list.text:count", "step.list.many:limit", "step.pascal.title", "step.pascal.text:n,r,n1,r1,x,y,count",
            "step.single.title", "step.single.text:max,a,b,c,na,nb,nc", "step.pair.title", "step.pair.text:ab,bc,ca,nab,nbc,nca", "step.triple.title", "step.triple.text:abc,nabc", "step.sum.title", "step.sum.text:s1,s2,s3,count",
            "step.check.title", "step.check.text:max,none,count", "step.spread.title", "step.spread.text:items,boxes,q,rest,least", "step.next.title", "step.next.text:want,boxes,less,need",
            "choice.perm", "choice.seq", "choice.comb", "choice.multi", "choice.up", "choice.same", "choice.down", "fact.ways:n", "fact.numbers:n", "fact.items:n",
            "scene.perm.0:n,r", "scene.perm.1:n,r", "scene.seq.0:n,r", "scene.seq.1:n,r", "scene.comb.0:n,r", "scene.comb.1:n,r", "scene.multi.0:n,r", "scene.multi.1:n,r",
            "board.tree", "board.list", "board.many", "board.pascal", "board.outside:n", "board.zero", "board.boxes",
        };

        private static CountingResult R(object r) => (CountingResult)r;
        private static readonly string[] Moves = { "up", "same", "down" }, Kinds4 = { "perm", "seq", "comb", "multi" };

        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                double Main(object r) => R(r).Case == CountingCase.Select ? R(r).Count : R(r).Case == CountingCase.Inclusion ? R(r).Union.Union : R(r).Least;
                string Move(object a, object b) => Main(b) > Main(a) ? "up" : Main(b) < Main(a) ? "down" : "same";
                Change Of(string key, string fact, int mode, System.Func<IReadOnlyDictionary<string, int>, IReadOnlyDictionary<string, int>> apply) =>
                    new Change(key, apply, Main, x => Fill("fact." + fact, "n", ((long)x).ToString()), v => v["mode"] == mode, Moves, Move);
                return new[]
                {
                    Of("order", "ways", 0, v => v["order"] == 1 ? null : With(v, "order", 1)), Of("repeat", "ways", 0, v => v["repeat"] == 1 ? null : With(v, "repeat", 1)),
                    Of("more", "ways", 0, v => With(v, "r", v["r"] + 1)),
                    Of("rest", "ways", 0, v => v["order"] == 0 || v["repeat"] == 1 || v["r"] > v["n"] || v["r"] * 2 == v["n"] ? null : With(v, "r", v["n"] - v["r"])),
                    Of("duplicate", "numbers", 1, v => v["c"] == v["a"] ? null : With(v, "c", v["a"])),
                    Of("item", "items", 2, v => With(v, "items", v["items"] + 1)), Of("box", "items", 2, v => With(v, "boxes", v["boxes"] + 1)),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("which", "scene", "order,repeat,both"), ("count", "scene", "order,repeat,both"), ("inclusion", "max,a,b,c", "triple,add,sign"), ("pigeonhole", "boxes,want", "full,less,sum"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "which":
                case "count":
                {
                    var i = rng.Next(0, 4);
                    bool ordered = i < 2, repeat = i % 2 == 1;
                    var (n, r) = Draw(() => (rng.Next(3, 8), rng.Next(2, 5)), t => t.Item2 < t.Item1 && Enumerable.Range(0, 4).Select(k => Combinatorics.Count(t.Item1, t.Item2, k < 2, k % 2 == 1)).Distinct().Count() == 4);
                    var scene = Fill("scene." + Kinds4[i] + "." + rng.Next(0, 2), "n", n.ToString(), "r", r.ToString());
                    var others = Enumerable.Range(0, 4).Where(k => k != i).Select(k => (k, why: (k < 2) != ordered ? (k % 2 == 1) != repeat ? "both" : "order" : "repeat")).ToList();
                    var count = Combinatorics.Count(n, r, ordered, repeat);
                    var details = new[] { Text("choice." + Kinds4[i]), FormulaText(n, r, ordered, repeat) + " = " + count };
                    if (kind == "which") return ChoiceQuestion(kind, seed, Fill("exercise.which.prompt", "scene", scene), null, Kinds4, Kinds4[i], details, others.ToDictionary(o => Kinds4[o.k], o => o.why));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.count.prompt", "scene", scene), null, count, x => (long)x + " 通り", others.Select(o => (o.why, (double)Combinatorics.Count(n, r, o.k < 2, o.k % 2 == 1))), details);
                }
                case "inclusion":
                {
                    var v = Draw(() => Inclusion(rng.Next(3, 11) * 10, rng.Next(2, 7), rng.Next(2, 8), rng.Next(3, 11)), x =>
                    {
                        var t = new CountingResult(x).Union;
                        return t.Abc >= 1 && t.Of.Distinct().Count() == 3 && t.Of.All(p => t.Of.All(q => p == q || q % p != 0));
                    });
                    var u = new CountingResult(v).Union;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.inclusion.prompt", "max", u.Max.ToString(), "a", u.Of[0].ToString(), "b", u.Of[1].ToString(), "c", u.Of[2].ToString()), new LabExerciseData(v, new CountingResult(v)), u.Union, x => (int)x + " 個",
                        new[] { ("triple", (double)(u.Union - u.Abc)), ("add", u.A + u.B + u.C), ("sign", u.Union - 2 * u.Abc) },
                        new[] { "(" + u.A + " + " + u.B + " + " + u.C + ") − (" + u.Ab + " + " + u.Bc + " + " + u.Ca + ") + " + u.Abc + " = " + u.Union });
                }
                default:
                {
                    var (boxes, want) = Draw(() => (rng.Next(3, 13), rng.Next(2, 6)), t => new[] { t.Item1 * (t.Item2 - 1) + 1, t.Item1 * t.Item2, t.Item1 * (t.Item2 - 1), t.Item1 + t.Item2 }.Distinct().Count() == 4);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.pigeonhole.prompt", "boxes", boxes.ToString(), "want", want.ToString()), null, Combinatorics.PigeonholeItems(want, boxes), x => (int)x + " 人",
                        new[] { ("full", (double)(boxes * want)), ("less", boxes * (want - 1)), ("sum", boxes + want) }, new[] { boxes + " × (" + want + " − 1) + 1 = " + Combinatorics.PigeonholeItems(want, boxes) });
                }
            }
        }
    }

    /// <summary>「場合の数と数え上げ」の計算結果。</summary>
    public sealed class CountingResult
    {
        public CountingResult(IReadOnlyDictionary<string, int> v)
        {
            Case = (CountingCase)v["mode"];
            N = v["n"]; R = v["r"]; Ordered = v["order"] == 0; Repeat = v["repeat"] == 1; Pascal = v["figure"] == 1 && !Ordered && !Repeat;
            Items = v["items"]; Boxes = v["boxes"];
            if (Case == CountingCase.Select)
            {
                Count = Combinatorics.Count(N, R, Ordered, Repeat);
                if (Count <= CountingLesson.ListLimit) List = Combinatorics.Enumerate(N, R, Ordered, Repeat).ToList();
            }
            if (Case == CountingCase.Inclusion) Union = new MultiplesUnion(v["max"], v["a"], v["b"], v["c"]);
            Least = Combinatorics.Pigeonhole(Items, Boxes);
        }

        public CountingCase Case { get; }
        public int N { get; }
        public int R { get; }
        public bool Ordered { get; }
        public bool Repeat { get; }
        /// <summary>パスカルの三角形を見せるか。</summary>
        public bool Pascal { get; }
        public string KindId => Ordered ? Repeat ? "seq" : "perm" : Repeat ? "multi" : "comb";
        /// <summary>公式で求めた数。</summary>
        public long Count { get; }
        /// <summary>公式を使わずに書き出したもの（多すぎるときは null）。</summary>
        public IReadOnlyList<int[]> List { get; }
        public MultiplesUnion Union { get; }
        public int Items { get; }
        public int Boxes { get; }
        /// <summary>どれかの箱に必ず入る個数。</summary>
        public int Least { get; }
    }
}
