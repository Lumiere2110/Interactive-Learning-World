using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Math.Languages
{
    /// <summary>
    /// 非決定性有限オートマトン（NFA）。状態は 0 から（30 個まで）。記号を読まずに進む ε 遷移も持てる。
    /// 状態の集まりは、桁 q が状態 q を表す整数で扱う。
    /// </summary>
    public sealed class Nfa
    {
        public const int MaxStates = 30;
        public const char Epsilon = 'ε';
        private readonly Dictionary<(int from, char symbol), int> next = new Dictionary<(int, char), int>();

        public Nfa(int states, string alphabet, int start, IEnumerable<int> accepting, IEnumerable<(int from, char symbol, int to)> transitions)
        {
            if (states < 1 || states > MaxStates) throw new ArgumentOutOfRangeException(nameof(states));
            if (alphabet.Distinct().Count() != alphabet.Length || alphabet.Contains(Epsilon)) throw new ArgumentException("記号は重ならないようにし、ε は入れない。");
            void Check(int q) { if (q < 0 || q >= states) throw new ArgumentOutOfRangeException(nameof(states), "無い状態 " + q); }
            Check(start);
            StateCount = states; Alphabet = alphabet; Start = start;
            foreach (var q in accepting) { Check(q); AcceptMask |= 1 << q; }
            foreach (var (from, symbol, to) in transitions)
            {
                Check(from); Check(to);
                if (symbol != Epsilon && !alphabet.Contains(symbol)) throw new ArgumentException("無い記号 " + symbol);
                next[(from, symbol)] = Targets(from, symbol) | 1 << to;
            }
        }

        public int StateCount { get; }
        public string Alphabet { get; }
        public int Start { get; }
        public int AcceptMask { get; }

        /// <summary>状態 from で symbol を読んだ行き先（ε で進む分は含めない）。</summary>
        public int Targets(int from, char symbol) => next.TryGetValue((from, symbol), out var to) ? to : 0;

        /// <summary>決定性か：ε 遷移が無く、どの状態でもどの記号でも行き先がちょうど 1 つ。</summary>
        public bool IsDeterministic => Enumerable.Range(0, StateCount).All(q => Targets(q, Epsilon) == 0
            && Alphabet.All(c => { var t = Targets(q, c); return t != 0 && (t & (t - 1)) == 0; }));

        /// <summary>ε だけで行ける状態を足した集まり。</summary>
        public int Closure(int set)
        {
            int before;
            do
            {
                before = set;
                foreach (var q in States(before)) set |= Targets(q, Epsilon);
            } while (set != before);
            return set;
        }

        public int Step(int set, char symbol)
        {
            if (!Alphabet.Contains(symbol)) throw new ArgumentException("無い記号 " + symbol);
            return Closure(States(set).Aggregate(0, (t, q) => t | Targets(q, symbol)));
        }

        /// <summary>1 文字ずつ読んだときに居られる状態の集まり（先頭は読む前。長さは文字数 ＋ 1）。</summary>
        public IReadOnlyList<int> Trace(string word)
        {
            var list = new List<int> { Closure(1 << Start) };
            foreach (var c in word) list.Add(Step(list[list.Count - 1], c));
            return list;
        }

        public bool Accepts(string word) => (Trace(word).Last() & AcceptMask) != 0;

        public static IEnumerable<int> States(int set)
        {
            for (var q = 0; q < MaxStates; q++) if ((set >> q & 1) != 0) yield return q;
        }

        /// <summary>部分集合構成法：居られる状態の集まりを 1 つの状態とみなした DFA。どこにも居られない空の集まりも状態に入れる。</summary>
        public Dfa ToDfa()
        {
            var sets = new List<int> { Closure(1 << Start) };
            var table = new List<int[]>();
            for (var i = 0; i < sets.Count; i++)
            {
                var row = new int[Alphabet.Length];
                for (var c = 0; c < row.Length; c++)
                {
                    var to = Step(sets[i], Alphabet[c]);
                    row[c] = sets.IndexOf(to);
                    if (row[c] < 0) { row[c] = sets.Count; sets.Add(to); }
                }
                table.Add(row);
            }
            return new Dfa(Alphabet, 0, sets.Select(s => (s & AcceptMask) != 0).ToArray(), table, sets);
        }
    }

    /// <summary>決定性有限オートマトン（DFA）。どの状態でも、どの記号でも行き先がちょうど 1 つ。</summary>
    public sealed class Dfa
    {
        private readonly bool[] accepting;
        private readonly int[][] table;

        /// <summary>table[状態][記号の番号] が行き先。sources は、もとになった状態の集まり（無ければ null）。</summary>
        public Dfa(string alphabet, int start, IReadOnlyList<bool> accepting, IReadOnlyList<int[]> table, IReadOnlyList<int> sources = null)
        {
            if (table.Count == 0 || accepting.Count != table.Count || start < 0 || start >= table.Count) throw new ArgumentException("状態の数が合わない。");
            if (table.Any(r => r.Length != alphabet.Length || r.Any(t => t < 0 || t >= table.Count))) throw new ArgumentException("遷移の表が合わない。");
            Alphabet = alphabet; Start = start; Sources = sources;
            this.accepting = accepting.ToArray();
            this.table = table.Select(r => (int[])r.Clone()).ToArray();
        }

        public string Alphabet { get; }
        public int Start { get; }
        public int StateCount => table.Length;
        public IReadOnlyList<int> Sources { get; }
        public bool IsAccepting(int state) => accepting[state];

        public int Next(int state, char symbol)
        {
            var c = Alphabet.IndexOf(symbol);
            if (c < 0) throw new ArgumentException("無い記号 " + symbol);
            return table[state][c];
        }

        /// <summary>通る状態（先頭は読む前）。</summary>
        public IReadOnlyList<int> Trace(string word)
        {
            var list = new List<int> { Start };
            foreach (var c in word) list.Add(Next(list[list.Count - 1], c));
            return list;
        }

        public bool Accepts(string word) => accepting[Trace(word).Last()];

        /// <summary>同じ言語を受理する、状態がいちばん少ない DFA（行けない状態を除き、区別できない状態をまとめる）。状態は開始から出会う順。</summary>
        public Dfa Minimize()
        {
            var reach = new List<int> { Start };
            for (var i = 0; i < reach.Count; i++) foreach (var t in table[reach[i]]) if (!reach.Contains(t)) reach.Add(t);
            var group = reach.ToDictionary(q => q, q => accepting[q] ? 1 : 0);
            for (var count = group.Values.Distinct().Count(); ;)
            {
                var ids = new Dictionary<string, int>();
                var finer = new Dictionary<int, int>();
                foreach (var q in reach)
                {
                    var key = group[q] + ":" + string.Join(",", table[q].Select(t => group[t]));
                    if (!ids.TryGetValue(key, out var id)) ids[key] = id = ids.Count;
                    finer[q] = id;
                }
                group = finer; // 出会った順に番号が付くので、開始状態は 0
                if (ids.Count == count) break;
                count = ids.Count;
            }
            var heads = reach.GroupBy(q => group[q]).OrderBy(g => g.Key).Select(g => g.First()).ToList();
            return new Dfa(Alphabet, 0, heads.Select(q => accepting[q]).ToArray(), heads.Select(q => table[q].Select(t => group[t]).ToArray()).ToList());
        }

        /// <summary>同じ言語か。違うときは、片方だけが受理するいちばん短い文字列を witness に返す。</summary>
        public bool SameLanguage(Dfa other, out string witness)
        {
            if (Alphabet != other.Alphabet) throw new ArgumentException("記号が違う。");
            var seen = new HashSet<(int, int)> { (Start, other.Start) };
            var queue = new Queue<(int a, int b, string word)>();
            queue.Enqueue((Start, other.Start, ""));
            while (queue.Count > 0)
            {
                var (a, b, word) = queue.Dequeue();
                if (accepting[a] != other.accepting[b]) { witness = word; return false; }
                foreach (var c in Alphabet)
                {
                    var to = (Next(a, c), other.Next(b, c));
                    if (seen.Add(to)) queue.Enqueue((to.Item1, to.Item2, word + c));
                }
            }
            witness = null;
            return true;
        }
    }

    /// <summary>
    /// 正規表現（文字・ε・並べる・| ・* ・+ ・? ・かっこ）を NFA に直す（トンプソンの構成法）。
    /// 強さは * + ? ＞ 並べる ＞ |。NFA の状態の上限を超える長い式は受け付けない。
    /// </summary>
    public sealed class RegularExpression
    {
        private readonly string text, alphabet;
        private readonly List<(int, char, int)> edges = new List<(int, char, int)>();
        private int at, states;

        private RegularExpression(string text, string alphabet) { this.text = text; this.alphabet = alphabet; }

        /// <summary>書き方が正しくなければ FormatException。</summary>
        public static Nfa ToNfa(string expression, string alphabet)
        {
            var r = new RegularExpression(expression, alphabet);
            var (start, end) = r.Union();
            if (r.at != expression.Length) throw r.Error();
            if (r.states > Nfa.MaxStates) throw new FormatException("式が長すぎる（状態が " + Nfa.MaxStates + " 個を超える）。");
            return new Nfa(r.states, alphabet, start, new[] { end }, r.edges);
        }

        private FormatException Error() => new FormatException("正規表現の " + (at + 1) + " 文字目が読めない：" + text);
        private char Peek => at < text.Length ? text[at] : '\0';
        private void Free(int from, int to) => edges.Add((from, Nfa.Epsilon, to));

        private (int start, int end) Union()
        {
            var a = Sequence();
            while (Peek == '|')
            {
                at++;
                var b = Sequence();
                int s = states++, e = states++;
                Free(s, a.start); Free(s, b.start); Free(a.end, e); Free(b.end, e);
                a = (s, e);
            }
            return a;
        }

        private (int start, int end) Sequence()
        {
            var a = Repeat();
            while (Peek == '(' || Peek == Nfa.Epsilon || Peek != '\0' && alphabet.IndexOf(Peek) >= 0)
            {
                var b = Repeat();
                Free(a.end, b.start);
                a = (a.start, b.end);
            }
            return a;
        }

        private (int start, int end) Repeat()
        {
            var a = Atom();
            while (Peek == '*' || Peek == '+' || Peek == '?')
            {
                var c = text[at++];
                int s = states++, e = states++;
                Free(s, a.start); Free(a.end, e);
                if (c != '+') Free(s, e);
                if (c != '?') Free(a.end, a.start);
                a = (s, e);
            }
            return a;
        }

        private (int start, int end) Atom()
        {
            if (Peek == '(')
            {
                at++;
                var a = Union();
                if (Peek != ')') throw Error();
                at++;
                return a;
            }
            if (Peek == '\0' || Peek != Nfa.Epsilon && alphabet.IndexOf(Peek) < 0) throw Error();
            int s = states++, e = states++;
            edges.Add((s, text[at++], e));
            return (s, e);
        }
    }
}
