using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Math.Languages;
using ILW.Plots;

namespace ILW.Lessons.Math.Discrete
{
    public enum AutomatonCase { Machine, Subset, Regex, Grammar }

    /// <summary>「オートマトンと形式言語」。状態遷移図を編集して 1 文字ずつ追い、DFA への変換・正規表現・文脈自由文法とつなげる。設計：docs/S6_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class AutomatonLesson : LabLesson
    {
        public const string IdText = "math.language.automata";
        public const int MaxStates = 4, MaxWord = 8;
        private const string Alphabet = "01", Symbols = "01ε";

        /// <summary>選べる正規表現。</summary>
        public static readonly IReadOnlyList<string> Expressions = new[] { "(0|1)*01", "0*1*", "(01)*", "(0|1)*1(0|1)", "0*(10*10*)*", "1(0|1)*0" };

        /// <summary>選べる文法。E → E+E は、あいまいな式の文法。</summary>
        public static readonly IReadOnlyList<Grammar> Grammars = new[]
        {
            new Grammar('S', new[] { ('S', "aSb"), ('S', "ab") }), new Grammar('E', new[] { ('E', "E+E"), ('E', "E*E"), ('E', "a") }),
            new Grammar('E', new[] { ('E', "E+T"), ('E', "T"), ('T', "T*F"), ('T', "F"), ('F', "a") }), new Grammar('S', new[] { ('S', "(S)S"), ('S', "") }),
        };

        // t(状態)(記号)：その状態でその記号を読んだときの行き先
        public AutomatonLesson() : base(IdText, new[] { LabField.Option("mode", "setup", 4), new LabField("n", "setup", 1, MaxStates, v => v + " 個"), LabField.Bits("accept", "setup", MaxStates, MaxStates, v => v["n"], (i, lit, v) => Q(i)) }
            .Concat(new[] { new LabField("regex", "setup", 0, Expressions.Count - 1, i => i < 0 || i >= Expressions.Count ? i.ToString() : Expressions[i]) { BigStep = 2 } })
            .Concat(new[] { LabField.Option("grammar", "setup", 4), new LabField("size", "setup", 1, 4, v => v.ToString()) { BigStep = 2 }, new LabField("tree", "setup", 1, 14, v => v + " 本目") })
            .Concat(new[] { new LabField("length", "word", 0, MaxWord, v => v + " 文字"), LabField.Bits("word", "word", MaxWord, MaxWord, v => v["length"], (i, one, v) => one ? "1" : "0"), new LabField("read", "word", 0, MaxWord, v => v + " 文字") })
            .Concat(from c in Enumerable.Range(0, 3) from q in Enumerable.Range(0, MaxStates) select LabField.Bits("t" + q + (c == 2 ? "e" : c.ToString()), c == 2 ? "epsilon" : "table", MaxStates, MaxStates, v => v["n"], (i, lit, v) => Q(i))).ToList()) { }

        public static string Q(int state) => "q" + state;
        /// <summary>状態の集まりの書き方（空は ∅）。</summary>
        public static string SetText(int set) => set == 0 ? "∅" : "{" + string.Join(", ", Nfa.States(set).Select(Q)) + "}";
        // 画面の文章では { } が「入れる値」の記号と紛らわしいので、角かっこを使う
        private static string Group(int set) => set == 0 ? "∅" : "｛" + string.Join(", ", Nfa.States(set).Select(Q)) + "｝";

        private static string Field(int state, int symbol) => "t" + state + (symbol == 2 ? "e" : symbol.ToString());

        public static Nfa MachineOf(IReadOnlyDictionary<string, int> v)
        {
            var n = v["n"];
            return new Nfa(n, Alphabet, 0, Nfa.States(v["accept"] & (1 << n) - 1), from q in Enumerable.Range(0, n) from c in Enumerable.Range(0, 3) from to in Nfa.States(v[Field(q, c)] & (1 << n) - 1) select (q, Symbols[c], to));
        }

        private static IReadOnlyDictionary<string, int> Base(string word)
        {
            var v = new Dictionary<string, int> { { "mode", 0 }, { "n", 2 }, { "accept", 1 }, { "regex", 0 }, { "grammar", 0 }, { "size", 3 }, { "tree", 1 }, { "length", word.Length }, { "read", word.Length } };
            v["word"] = Enumerable.Range(0, word.Length).Sum(i => word[i] == '1' ? 1 << i : 0);
            foreach (var q in Enumerable.Range(0, MaxStates)) foreach (var c in Enumerable.Range(0, 3)) v[Field(q, c)] = 0;
            return v;
        }

        /// <summary>機械。moves は「0 0 1」（q0 で 0 を読むと q1）を「,」でつないだもの。</summary>
        public static IReadOnlyDictionary<string, int> Machine(AutomatonCase mode, int states, int accept, string moves, string word)
        {
            var v = Base(word).ToDictionary(x => x.Key, x => x.Value);
            v["mode"] = (int)mode; v["n"] = states; v["accept"] = accept;
            foreach (var m in moves.Split(',')) { var x = m.Split(' '); v[Field(int.Parse(x[0]), Symbols.IndexOf(x[1][0]))] |= 1 << int.Parse(x[2]); }
            return v;
        }

        public static IReadOnlyDictionary<string, int> Regex(int expression, string word) => With(Base(word), "mode", 2, "regex", expression);
        public static IReadOnlyDictionary<string, int> Parse(int grammar, int size, int tree = 1) => With(Base("0110"), "mode", 3, "grammar", grammar, "size", size, "tree", tree);

        /// <summary>「最後から k 番目が 1」を受理する NFA。</summary>
        public static IReadOnlyDictionary<string, int> FromLast(AutomatonCase mode, int k, string word) =>
            Machine(mode, k + 1, 1 << k, "0 0 0,0 1 0,0 1 1" + string.Concat(Enumerable.Range(1, k - 1).Select(q => "," + q + " 0 " + (q + 1) + "," + q + " 1 " + (q + 1))), word);

        /// <summary>文法と大きさから決まる文字列。</summary>
        public static string WordOf(int grammar, int size)
        {
            if (grammar == 0) return new string('a', size) + new string('b', size);
            if (grammar == 3) return string.Concat(Enumerable.Range(0, size).Select(i => i % 2 == 0 && i + 1 < size ? "(()" : i % 2 == 0 ? "()" : ")"));
            return string.Concat(Enumerable.Range(0, size).Select(i => (i == 0 ? "" : i % 2 == 1 ? "+" : "*") + "a"));
        }

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("dfa", Machine(AutomatonCase.Machine, 2, 1, "0 0 0,0 1 1,1 0 1,1 1 0", "1011")), new LabPreset("nfa", FromLast(AutomatonCase.Machine, 2, "0110")), new LabPreset("subset", FromLast(AutomatonCase.Subset, 2, "0110")),
            new LabPreset("regex", Regex(0, "1101")), new LabPreset("matched", Parse(0, 3)), new LabPreset("ambiguous", Parse(1, 3)),
        };

        public override bool Uses(string id, IReadOnlyDictionary<string, int> v)
        {
            switch (id)
            {
                case "mode": return true;
                case "regex": return v["mode"] == 2;
                case "grammar": case "size": case "tree": return v["mode"] == 3;
                case "length": case "word": case "read": return v["mode"] != 3 && (id != "word" || v["length"] > 0);
                case "n": case "accept": return v["mode"] < 2;
                default: return v["mode"] < 2 && id[1] - '0' < v["n"];
            }
        }

        protected override string CombinationProblem(IReadOnlyDictionary<string, int> v)
        {
            if (v["mode"] != 3) return v["read"] > v["length"] ? Text("problem.read") : null;
            var n = (int)Grammars[v["grammar"]].CountTrees(WordOf(v["grammar"], v["size"]));
            return v["tree"] > n ? Fill("problem.tree", "n", n.ToString()) : null;
        }

        private static string Rules(Grammar g) => g.Start == 'S' || g.Rules.All(r => r.left == g.Start)
            ? g.Start + " → " + string.Join(" | ", g.Rules.Select(r => r.right == "" ? "ε" : r.right))
            : string.Join("\n", g.Rules.GroupBy(r => r.left).Select(x => x.Key + " → " + string.Join(" | ", x.Select(r => r.right))));
        public static string RulesText(int grammar) => Rules(Grammars[grammar]);
        private static string Quote(string w) => w == "" ? "ε" : w;

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new AutomatonResult(v);
            var steps = new List<CalculationStep>();
            void Add(string title, string text) => steps.Add(new CalculationStep(Text("step." + title + ".title"), text));
            if (r.Case == AutomatonCase.Grammar)
            {
                Add("rules", Rules(r.Grammar));
                Add("derive", string.Join("\n⇒ ", Grammar.LeftmostDerivation(r.Tree)));
                Add("count", Fill(r.TreeCount > 1 ? "step.count.many" : "step.count.one", "word", r.Text, "n", r.TreeCount.ToString()));
                return (r, steps);
            }
            string Trace() => string.Join("\n", Enumerable.Range(0, r.Read + 1).Select(i => i == 0 ? Fill("step.trace.start", "set", Group(r.Trace[0])) : Fill("step.trace.row", "c", r.Word[i - 1].ToString(), "set", Group(r.Trace[i]))));
            if (r.Case == AutomatonCase.Regex)
            {
                Add("compile", Fill("step.compile.text", "regex", r.Expression, "nfa", r.Nfa.StateCount.ToString(), "dfa", r.Dfa.StateCount.ToString(), "least", r.Least.StateCount.ToString()));
                Add("trace", Trace());
                Add("end", EndText(r));
                return (r, steps);
            }
            Add("kind", r.Nfa.IsDeterministic ? Text("step.kind.dfa") : Fill("step.kind.nfa", "why", Reason(r.Nfa)));
            if (r.Case == AutomatonCase.Subset)
            {
                Add("subset", string.Join("\n", Enumerable.Range(0, r.Dfa.StateCount).Select(i => Group(r.Dfa.Sources[i]) + "：" + string.Join("、", Alphabet.Select(c => c + " → " + Group(r.Dfa.Sources[r.Dfa.Next(i, c)]))))));
                Add("size", Fill("step.size.text", "nfa", r.Nfa.StateCount.ToString(), "max", (1 << r.Nfa.StateCount).ToString(), "dfa", r.Dfa.StateCount.ToString(), "least", r.Least.StateCount.ToString()));
                return (r, steps);
            }
            Add("trace", Trace());
            Add("end", EndText(r));
            return (r, steps);
        }

        private string EndText(AutomatonResult r)
        {
            if (r.Read < r.Word.Length) return Fill("step.end.middle", "n", (r.Word.Length - r.Read).ToString());
            return Fill(r.Accepted ? "step.end.accept" : "step.end.reject", "set", Group(r.Trace[r.Read]), "accept", Group(r.Shown.AcceptMask));
        }

        private string Reason(Nfa m)
        {
            foreach (var q in Enumerable.Range(0, m.StateCount))
            {
                if (m.Targets(q, Nfa.Epsilon) != 0) return Fill("step.kind.epsilon", "q", Q(q));
                foreach (var c in Alphabet)
                {
                    var t = Nfa.States(m.Targets(q, c)).Count();
                    if (t != 1) return Fill(t == 0 ? "step.kind.none" : "step.kind.many", "q", Q(q), "c", c.ToString());
                }
            }
            return "";
        }

        public override string ResultText(object result)
        {
            var r = (AutomatonResult)result;
            if (r.Case == AutomatonCase.Grammar) return Fill("result.grammar", "word", r.Text, "n", r.TreeCount.ToString(), "i", r.TreeIndex.ToString());
            if (r.Case == AutomatonCase.Subset) return Fill("result.subset", "nfa", r.Nfa.StateCount.ToString(), "dfa", r.Dfa.StateCount.ToString());
            var word = r.Word == "" ? "ε（" + Text("word.empty") + "）" : r.Word;
            return (r.Case == AutomatonCase.Regex ? r.Expression + "\n" : "") + (r.Read < r.Word.Length ? Fill("result.middle", "word", word, "n", r.Read.ToString(), "set", Group(r.Trace[r.Read])) : Fill("result.end", "word", word, "end", Text(r.Accepted ? "choice.accept" : "choice.reject")));
        }

        public override IReadOnlyList<PlotData> Plots(object result) => new PlotData[0];

        protected override IEnumerable<string> TextKeys => new[]
        {
            "problem.read", "problem.tree:n", "word.empty", "word.target:q,c", "word.stay", "result.grammar:word,n,i", "result.subset:nfa,dfa", "result.middle:word,n,set", "result.end:word,end",
            "step.rules.title", "step.derive.title", "step.count.title", "step.count.one:word,n", "step.count.many:word,n", "step.compile.title", "step.compile.text:regex,nfa,dfa,least",
            "step.trace.title", "step.trace.start:set", "step.trace.row:c,set", "step.end.title", "step.end.middle:n", "step.end.accept:set,accept", "step.end.reject:set,accept",
            "step.kind.title", "step.kind.dfa", "step.kind.nfa:why", "step.kind.epsilon:q", "step.kind.none:q,c", "step.kind.many:q,c", "step.subset.title", "step.size.title", "step.size.text:nfa,max,dfa,least",
            "choice.accept", "choice.reject", "choice.up", "choice.same", "choice.down", "choice.one", "choice.two", "choice.many", "fact.states:n", "fact.trees:n",
            "about.0", "about.1", "about.2", "about.3", "about.4", "about.5", "about.regex.0", "about.regex.1", "about.regex.2", "about.regex.3", "about.regex.4", "about.regex.5", "word.row:q,a,b",
            "board.word", "board.now", "board.accept", "board.reject", "board.from", "board.derivation", "board.least", "board.rules", "board.tree:n",
        };

        private static AutomatonResult R(object r) => (AutomatonResult)r;
        private static readonly string[] Ends = { "accept", "reject" }, Moves = { "up", "same", "down" }, Counts = { "one", "two", "many" };

        protected override string ChangeText(string id, IReadOnlyDictionary<string, int> before, IReadOnlyDictionary<string, int> after)
        {
            if (id == "word") return Label(id) + "：" + Quote(WordFrom(before)) + " → " + Quote(WordFrom(after));
            string Names(int set) => set == 0 ? Text("word.stay") : string.Join("・", Nfa.States(set).Select(Q));
            if (id == "accept") return Label(id) + "：" + Names(before[id]) + " → " + Names(after[id]);
            if (id[0] != 't' || id == "tree") return base.ChangeText(id, before, after);
            return Fill("word.target", "q", Q(id[1] - '0'), "c", id[2] == 'e' ? "ε" : id[2].ToString()) + "：" + Names(before[id]) + " → " + Names(after[id]);
        }

        internal static string WordFrom(IReadOnlyDictionary<string, int> v) => string.Concat(Enumerable.Range(0, v["length"]).Select(i => (v["word"] >> i & 1) != 0 ? '1' : '0'));

        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string End(object r) => R(r).Accepted ? "accept" : "reject";
                Change Word(string key, char add) => new Change(key, v =>
                {
                    var w = WordFrom(v) + add;
                    if (w.Length > MaxWord) return null;
                    return With(v, "length", w.Length, "read", w.Length, "word", Enumerable.Range(0, w.Length).Sum(i => w[i] == '1' ? 1 << i : 0));
                }, r => R(r).Accepted ? 0 : 1, x => Text("choice." + Ends[(int)x]), v => v["mode"] == 0 || v["mode"] == 2, Ends, (a, b) => End(b));
                double States(object r) => R(r).Case == AutomatonCase.Subset ? R(r).Dfa.StateCount : 0;
                Change Size(string key, Func<IReadOnlyDictionary<string, int>, IReadOnlyDictionary<string, int>> apply) =>
                    new Change(key, apply, States, x => Fill("fact.states", "n", ((int)x).ToString()), v => v["mode"] == 1, Moves, (a, b) => States(b) > States(a) ? "up" : States(b) < States(a) ? "down" : "same");
                double Trees(object r) => R(r).Case == AutomatonCase.Grammar ? R(r).TreeCount : 0;
                Change Tree(string key, Func<IReadOnlyDictionary<string, int>, IReadOnlyDictionary<string, int>> apply) =>
                    new Change(key, apply, Trees, x => Fill("fact.trees", "n", ((int)x).ToString()), v => v["mode"] == 3, Counts, (a, b) => Trees(b) == 1 ? "one" : Trees(b) == 2 ? "two" : "many");
                bool Same(IReadOnlyDictionary<string, int> a, IReadOnlyDictionary<string, int> b) => a["n"] == b["n"] && a["accept"] == b["accept"] && a.Keys.Where(k => k[0] == 't' && k != "tree").All(k => a[k] == b[k]);
                return new[]
                {
                    Word("zero", '0'), Word("one", '1'),
                    new Change("swap", v => With(v, "accept", ~v["accept"] & (1 << v["n"]) - 1, "read", v["length"]), r => R(r).Accepted ? 0 : 1, x => Text("choice." + Ends[(int)x]), v => v["mode"] == 0, Ends, (a, b) => End(b)),
                    Size("longer", v => Same(v, FromLast(AutomatonCase.Subset, 2, "")) ? With(FromLast(AutomatonCase.Subset, 3, WordFrom(v)), "read", v["read"]) : null),
                    Size("single", v => Nfa.States(v["t01"] & (1 << v["n"]) - 1).Count() < 2 ? null : With(v, "t01", v["t01"] & ~1)),
                    Tree("bigger", v => With(v, "size", v["size"] + 1, "tree", 1)), Tree("layered", v => v["grammar"] == 1 ? With(v, "grammar", 2, "tree", 1) : null),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("trace", "table,word", "early,skip,other"), ("step", "table,set,c", "first,other,union,drop"), ("match", "regex", "other"), ("describe", "about", "other"), ("generate", "rules", "other"),
        };

        /// <summary>言葉での説明（texts「about.番号」）と同じ言語を表す式（先頭）と、違う式。</summary>
        public static readonly IReadOnlyList<string[]> Descriptions = new[]
        {
            new[] { "(0|1)*0", "0*", "0(0|1)*", "(0|1)0*" }, new[] { "(0|1)*01(0|1)*", "(0|1)*01", "(01)*", "0*1*" }, new[] { "((0|1)(0|1))*", "(00|11)*", "(01)*", "(0|1)*" },
            new[] { "0*(10*10*)*", "(11)*", "0*10*10*", "(0*11)*0*" }, new[] { "0(0|1)*1", "(01)*", "0*1", "0(0|1)*|(0|1)*1" }, new[] { "0*1*", "(01)*", "(0|1)*", "0*|1*" },
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "trace":
                {
                    var (next, word) = Draw(() => (Enumerable.Range(0, 6).Select(_ => rng.Next(0, 3)).ToArray(), Random(rng, rng.Next(4, 7))), t =>
                    {
                        var p = Run(t.Item1, t.Item2);
                        return t.Item1.Distinct().Count() == 3 && p.Distinct().Count() == 3 && p[p.Count - 1] != p[p.Count - 2];
                    });
                    var path = Run(next, word);
                    var end = path[path.Count - 1];
                    var rest = Enumerable.Range(0, 3).Single(q => q != end && q != path[path.Count - 2]);
                    var table = string.Join("\n", Enumerable.Range(0, 3).Select(q => Fill("word.row", "q", Q(q), "a", Q(next[q * 2]), "b", Q(next[q * 2 + 1]))));
                    return TextQuestion(kind, seed, rng, Fill("exercise.trace.prompt", "table", table, "word", word), null, Q(end), new[] { ("early", Q(path[path.Count - 2])), (rest == Run(next, word.Substring(1)).Last() ? "skip" : "other", Q(rest)) }, new[] { string.Join(" → ", path.Select(Q)) });
                }
                case "step":
                {
                    var (moves, set, c) = Draw(() => (Enumerable.Range(0, 6).Select(_ => rng.Next(0, 8)).ToArray(), Pick(rng, 3, 5, 6), rng.Next(0, 2)), t =>
                    {
                        int A(int s, int x) => Nfa.States(s).Aggregate(0, (a, q) => a | t.Item1[q * 2 + x]);
                        var first = Nfa.States(t.Item2).First();
                        var last = Nfa.States(t.Item2).Last();
                        var right = A(t.Item2, t.Item3);
                        return t.Item1.Count(x => x == 0) <= 1 && right != 0 && new[] { right, t.Item1[first * 2 + t.Item3], t.Item1[last * 2 + t.Item3], A(t.Item2, 1 - t.Item3), right | t.Item2 }.Distinct().Count() >= 4;
                    });
                    int All(int s, int x) => Nfa.States(s).Aggregate(0, (a, q) => a | moves[q * 2 + x]);
                    int head = Nfa.States(set).First(), tail = Nfa.States(set).Last(), answer = All(set, c);
                    string Show(int s) => s == 0 ? "∅" : string.Join("・", Nfa.States(s).Select(Q));
                    var rows = string.Join("\n", Enumerable.Range(0, 3).Select(q => Fill("word.row", "q", Q(q), "a", Show(moves[q * 2]), "b", Show(moves[q * 2 + 1]))));
                    return TextQuestion(kind, seed, rng, Fill("exercise.step.prompt", "table", rows, "set", Show(set), "c", c.ToString()), null, Show(answer),
                        new[] { ("first", Show(moves[head * 2 + c])), ("drop", Show(moves[tail * 2 + c])), ("other", Show(All(set, 1 - c))), ("union", Show(answer | set)) },
                        Nfa.States(set).Select(q => Q(q) + "：" + c + " → " + Show(moves[q * 2 + c])));
                }
                case "match":
                {
                    var i = rng.Next(0, Expressions.Count);
                    var m = RegularExpression.ToNfa(Expressions[i], Alphabet);
                    var good = Draw(() => Random(rng, rng.Next(3, 7)), m.Accepts);
                    var bad = new List<string>();
                    while (bad.Count < 3) bad.Add(Draw(() => Random(rng, rng.Next(3, 7)), w => !m.Accepts(w) && !bad.Contains(w)));
                    return TextQuestion(kind, seed, rng, Fill("exercise.match.prompt", "regex", Expressions[i]), null, good, bad.Select((w, k) => ("other~" + k, w)), new[] { Expressions[i] + "：" + Text("about.regex." + i) });
                }
                case "describe":
                {
                    var i = rng.Next(0, Descriptions.Count);
                    return TextQuestion(kind, seed, rng, Fill("exercise.describe.prompt", "about", Text("about." + i)), null, Descriptions[i][0], Descriptions[i].Skip(1).Select((w, k) => ("other~" + k, w)), Witnesses(i));
                }
                default:
                {
                    var i = Pick(rng, 0, 1, 3);
                    var g = Grammars[i];
                    var letters = i == 0 ? "ab" : i == 1 ? "a+*" : "()";
                    string Make0() => string.Concat(Enumerable.Range(0, i == 1 ? Pick(rng, 3, 5) : Pick(rng, 4, 6)).Select(_ => letters[rng.Next(0, letters.Length)]));
                    var good = i == 0 ? WordOf(0, rng.Next(2, 5)) : Draw(Make0, g.Generates);
                    var bad = new List<string>();
                    while (bad.Count < 3) bad.Add(Draw(Make0, w => !g.Generates(w) && !bad.Contains(w)));
                    return TextQuestion(kind, seed, rng, Fill("exercise.generate.prompt", "rules", Rules(g)), null, good, bad.Select((w, k) => ("other~" + k, w)), new[] { string.Join(" ⇒ ", Grammar.LeftmostDerivation(g.Trees(good, 1)[0])) });
                }
            }
        }

        /// <summary>違う式ごとに、正しい式と食い違ういちばん短い文字列。</summary>
        private static IEnumerable<string> Witnesses(int description)
        {
            var right = RegularExpression.ToNfa(Descriptions[description][0], Alphabet).ToDfa();
            foreach (var wrong in Descriptions[description].Skip(1))
            {
                right.SameLanguage(RegularExpression.ToNfa(wrong, Alphabet).ToDfa(), out var w);
                yield return wrong + "：" + Quote(w) + (right.Accepts(w) ? " を作れない" : " まで作ってしまう");
            }
        }

        private static string Random(SeededRandom rng, int length) => string.Concat(Enumerable.Range(0, length).Select(_ => rng.Next(0, 2).ToString()));
        private static List<int> Run(int[] next, string word) { var p = new List<int> { 0 }; foreach (var c in word) p.Add(next[p[p.Count - 1] * 2 + (c - '0')]); return p; }
    }

    /// <summary>「オートマトンと形式言語」の計算結果。</summary>
    public sealed class AutomatonResult
    {
        public AutomatonResult(IReadOnlyDictionary<string, int> v)
        {
            Case = (AutomatonCase)v["mode"];
            if (Case == AutomatonCase.Grammar)
            {
                GrammarIndex = v["grammar"];
                Grammar = AutomatonLesson.Grammars[GrammarIndex];
                Text = AutomatonLesson.WordOf(GrammarIndex, v["size"]);
                TreeCount = (int)Grammar.CountTrees(Text);
                TreeIndex = v["tree"];
                Tree = Grammar.Trees(Text, TreeIndex)[TreeIndex - 1];
                return;
            }
            Word = AutomatonLesson.WordFrom(v);
            Read = v["read"];
            Expression = Case == AutomatonCase.Regex ? AutomatonLesson.Expressions[v["regex"]] : null;
            Nfa = Expression == null ? AutomatonLesson.MachineOf(v) : RegularExpression.ToNfa(Expression, "01");
            Dfa = Nfa.ToDfa();
            Least = Dfa.Minimize();
            Shown = Expression == null ? Nfa : new Nfa(Least.StateCount, "01", Least.Start, Enumerable.Range(0, Least.StateCount).Where(Least.IsAccepting), from q in Enumerable.Range(0, Least.StateCount) from c in "01" select (q, c, Least.Next(q, c)));
            Trace = Shown.Trace(Word);
            Accepted = Nfa.Accepts(Word);
        }

        public AutomatonCase Case { get; }
        /// <summary>編集した機械、または正規表現から作った NFA。</summary>
        public Nfa Nfa { get; }
        /// <summary>部分集合構成法で作った DFA。</summary>
        public Dfa Dfa { get; }
        /// <summary>同じ言語の、状態がいちばん少ない DFA。</summary>
        public Dfa Least { get; }
        /// <summary>図に描く機械（正規表現のときは、最小の DFA）。</summary>
        public Nfa Shown { get; }
        public string Expression { get; }
        public string Word { get; }
        /// <summary>何文字目まで読んだか。</summary>
        public int Read { get; }
        /// <summary>図の機械で、1 文字ごとに居られる状態の集まり。</summary>
        public IReadOnlyList<int> Trace { get; }
        /// <summary>最後まで読んだときに受理するか。</summary>
        public bool Accepted { get; }
        public Grammar Grammar { get; }
        public int GrammarIndex { get; }
        public string Text { get; }
        public int TreeCount { get; }
        public int TreeIndex { get; }
        public ParseNode Tree { get; }
    }
}
