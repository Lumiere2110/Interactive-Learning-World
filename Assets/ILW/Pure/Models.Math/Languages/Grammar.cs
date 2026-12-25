using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace ILW.Models.Math.Languages
{
    /// <summary>導出木の節。終端記号なら Children は空で、Rule は −1。空の規則で消えた非終端記号も Children は空（Rule は 0 以上）。</summary>
    public sealed class ParseNode
    {
        internal ParseNode(char symbol, int rule, IReadOnlyList<ParseNode> children) { Symbol = symbol; Rule = rule; Children = children; }
        public char Symbol { get; }
        public int Rule { get; }
        public IReadOnlyList<ParseNode> Children { get; }

        /// <summary>葉を左から読んだ文字列。</summary>
        public string Yield => Rule < 0 ? Symbol.ToString() : string.Concat(Children.Select(c => c.Yield));
    }

    /// <summary>
    /// 文脈自由文法。英大文字が非終端記号、ほかの文字が終端記号、空の右辺が ε。
    /// 自分自身だけに戻れる文法（S → S や、S → SS | ε など）は、1 つの文字列の導出木が無限にできるので受け付けない。
    /// </summary>
    public sealed class Grammar
    {
        private readonly List<(char left, string right)> rules;
        private readonly HashSet<char> nullable = new HashSet<char>();

        public Grammar(char start, IEnumerable<(char left, string right)> rules)
        {
            Start = start;
            this.rules = rules.ToList();
            if (this.rules.Any(r => !IsNonterminal(r.left) || r.right == null)) throw new ArgumentException("左辺は英大文字 1 つ。");
            if (this.rules.Distinct().Count() != this.rules.Count) throw new ArgumentException("同じ規則が 2 つある。");
            foreach (var c in this.rules.SelectMany(r => r.right).Where(IsNonterminal).Concat(new[] { start }))
                if (this.rules.All(r => r.left != c)) throw new ArgumentException(c + " の規則が無い。");
            while (this.rules.Any(r => r.right.All(nullable.Contains) && nullable.Add(r.left))) { }
            RejectCycles();
        }

        public char Start { get; }
        public IReadOnlyList<(char left, string right)> Rules => rules;
        public static bool IsNonterminal(char c) => c >= 'A' && c <= 'Z';

        // A →（消える記号）B（消える記号）で A から B へ、長さを増やさずに進める。これで一周できると導出木が無限になる
        private void RejectCycles()
        {
            var step = new HashSet<(char, char)>(from r in rules
                                                 from i in Enumerable.Range(0, r.right.Length)
                                                 where IsNonterminal(r.right[i]) && r.right.Where((c, j) => j != i).All(nullable.Contains)
                                                 select (r.left, r.right[i]));
            var names = rules.Select(r => r.left).Distinct().ToList();
            foreach (var k in names) foreach (var i in names) foreach (var j in names)
                        if (step.Contains((i, k)) && step.Contains((k, j))) step.Add((i, j));
            var bad = names.Where(n => step.Contains((n, n))).ToList();
            if (bad.Count > 0) throw new ArgumentException(bad[0] + " が長さを変えずに自分に戻れるので、導出木が無限にできる。");
        }

        public bool Generates(string word) => !CountTrees(word).IsZero;

        /// <summary>word の導出木の数。2 以上なら、この文法はあいまい。</summary>
        public BigInteger CountTrees(string word) => new Table(this, word).Count(Start, 0, word.Length);

        /// <summary>導出木を limit 個まで（規則は番号の小さい順、区切りは左を短くする順）。</summary>
        public IReadOnlyList<ParseNode> Trees(string word, int limit) => new Table(this, word).Trees(Start, 0, word.Length).Take(limit).ToList();

        /// <summary>最左導出：いちばん左の非終端記号から順に置きかえた途中の列（先頭は開始記号、最後は文字列）。</summary>
        public static IReadOnlyList<string> LeftmostDerivation(ParseNode tree)
        {
            var row = new List<ParseNode> { tree };
            var list = new List<string>();
            while (true)
            {
                list.Add(string.Concat(row.Select(n => n.Symbol)));
                var i = row.FindIndex(n => n.Rule >= 0);
                if (i < 0) return list;
                var node = row[i];
                row.RemoveAt(i);
                row.InsertRange(i, node.Children);
            }
        }

        /// <summary>1 つの文字列について、「記号 x が i 文字目から j 文字目の前までを作る方法の数」を覚えながら数える。</summary>
        private sealed class Table
        {
            private readonly Grammar g;
            private readonly string word;
            private readonly Dictionary<(char, int, int), BigInteger> whole = new Dictionary<(char, int, int), BigInteger>();
            private readonly Dictionary<(int, int, int, int), BigInteger> part = new Dictionary<(int, int, int, int), BigInteger>();

            public Table(Grammar g, string word)
            {
                if (word.Any(IsNonterminal)) throw new ArgumentException("文字列に非終端記号が入っている。");
                this.g = g; this.word = word;
            }

            public BigInteger Count(char x, int i, int j)
            {
                if (!IsNonterminal(x)) return j == i + 1 && word[i] == x ? 1 : 0;
                if (i == j && !g.nullable.Contains(x)) return 0;
                if (whole.TryGetValue((x, i, j), out var n)) return n;
                n = 0;
                for (var r = 0; r < g.rules.Count; r++) if (g.rules[r].left == x) n += Rest(r, 0, i, j);
                return whole[(x, i, j)] = n;
            }

            // 規則 r の右辺の k 番目から後ろが、i から j までを作る方法の数
            private BigInteger Rest(int r, int k, int i, int j)
            {
                var right = g.rules[r].right;
                if (k == right.Length) return i == j ? 1 : 0;
                if (part.TryGetValue((r, k, i, j), out var n)) return n;
                n = 0;
                foreach (var m in Splits(right, k, i, j)) n += Count(right[k], i, m) * Rest(r, k + 1, m, j);
                return part[(r, k, i, j)] = n;
            }

            // k 番目の記号の終わりの位置の候補。後ろの消えない記号が 1 文字ずつ使う分は残す（残さないと、同じ範囲をまた調べて終わらない）
            private IEnumerable<int> Splits(string right, int k, int i, int j)
            {
                var need = right.Skip(k + 1).Count(c => !g.nullable.Contains(c));
                var from = g.nullable.Contains(right[k]) ? i : i + 1;
                return Enumerable.Range(from, System.Math.Max(0, j - need - from + 1));
            }

            public IEnumerable<ParseNode> Trees(char x, int i, int j)
            {
                if (Count(x, i, j).IsZero) yield break;
                if (!IsNonterminal(x)) { yield return new ParseNode(x, -1, new ParseNode[0]); yield break; }
                for (var r = 0; r < g.rules.Count; r++)
                    if (g.rules[r].left == x)
                        foreach (var children in Rows(r, 0, i, j)) yield return new ParseNode(x, r, children);
            }

            private IEnumerable<ParseNode[]> Rows(int r, int k, int i, int j)
            {
                var right = g.rules[r].right;
                if (k == right.Length) { if (i == j) yield return new ParseNode[0]; yield break; }
                foreach (var m in Splits(right, k, i, j))
                {
                    if (Rest(r, k + 1, m, j).IsZero) continue;
                    foreach (var head in Trees(right[k], i, m))
                        foreach (var tail in Rows(r, k + 1, m, j)) yield return new[] { head }.Concat(tail).ToArray();
                }
            }
        }
    }
}
