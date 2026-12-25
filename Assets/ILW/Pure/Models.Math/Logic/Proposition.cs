using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Math.Logic
{
    public enum Connective { And, Or, Xor, Implies, Iff }

    /// <summary>命題論理の式（変数は P・Q・R・S）。値の割り当ては「i 番目の変数が真なら i 桁目が 1」の整数で渡す。</summary>
    public abstract class Proposition
    {
        public const string VariableNames = "PQRS";

        public abstract bool Evaluate(int assignment);
        /// <summary>出てくる変数（i 桁目が 1 なら i 番目の変数が出てくる）。</summary>
        public abstract int VariableMask { get; }
        /// <summary>すぐ下の式（木の枝）。</summary>
        public abstract IReadOnlyList<Proposition> Children { get; }
        /// <summary>木の節に出す記号。</summary>
        public abstract string Symbol { get; }
        /// <summary>式の文字（いちばん外側のかっこは付けない）。</summary>
        public override string ToString() => Symbol;
        internal virtual string Inner => ToString();

        public int Depth => Children.Count == 0 ? 0 : 1 + Children.Max(c => c.Depth);

        public static Proposition Variable(int index) => new VariableNode(index);
        public static Proposition Not(Proposition x) => new NotNode(x);
        public static Proposition Combine(Connective c, Proposition a, Proposition b) => new BinaryNode(c, a, b);

        public static string SymbolOf(Connective c)
        {
            switch (c)
            {
                case Connective.And: return "∧";
                case Connective.Or: return "∨";
                case Connective.Xor: return "⊕";
                case Connective.Implies: return "⇒";
                default: return "⇔";
            }
        }

        public static bool Apply(Connective c, bool a, bool b)
        {
            switch (c)
            {
                case Connective.And: return a && b;
                case Connective.Or: return a || b;
                case Connective.Xor: return a != b;
                case Connective.Implies: return !a || b;
                default: return a == b;
            }
        }

        private sealed class VariableNode : Proposition
        {
            private readonly int index;
            public VariableNode(int index)
            {
                if (index < 0 || index >= VariableNames.Length) throw new ArgumentOutOfRangeException(nameof(index));
                this.index = index;
            }
            public override bool Evaluate(int assignment) => (assignment >> index & 1) == 1;
            public override int VariableMask => 1 << index;
            public override IReadOnlyList<Proposition> Children => new Proposition[0];
            public override string Symbol => VariableNames[index].ToString();
        }

        private sealed class NotNode : Proposition
        {
            private readonly Proposition x;
            public NotNode(Proposition x) { this.x = x ?? throw new ArgumentNullException(nameof(x)); }
            public override bool Evaluate(int assignment) => !x.Evaluate(assignment);
            public override int VariableMask => x.VariableMask;
            public override IReadOnlyList<Proposition> Children => new[] { x };
            public override string Symbol => "¬";
            public override string ToString() => "¬" + x.Inner;
        }

        private sealed class BinaryNode : Proposition
        {
            private readonly Connective c;
            private readonly Proposition a, b;
            public BinaryNode(Connective c, Proposition a, Proposition b)
            {
                this.c = c;
                this.a = a ?? throw new ArgumentNullException(nameof(a));
                this.b = b ?? throw new ArgumentNullException(nameof(b));
            }
            public override bool Evaluate(int assignment) => Apply(c, a.Evaluate(assignment), b.Evaluate(assignment));
            public override int VariableMask => a.VariableMask | b.VariableMask;
            public override IReadOnlyList<Proposition> Children => new[] { a, b };
            public override string Symbol => SymbolOf(c);
            public override string ToString() => a.Inner + " " + Symbol + " " + b.Inner;
            internal override string Inner => "(" + this + ")";
        }
    }

    /// <summary>式の種類：いつも真（恒真）・真にも偽にもなる・いつも偽（矛盾）。</summary>
    public enum PropositionClass { Tautology, Contingent, Contradiction }

    /// <summary>
    /// 真理値表。行は 2^n 個で、上の行ほど真が先（T T → T F → F T → F F）。使う変数だけを列にする。
    /// </summary>
    public sealed class TruthTable
    {
        public TruthTable(int variableMask)
        {
            if (variableMask <= 0 || variableMask >= 1 << Proposition.VariableNames.Length) throw new ArgumentOutOfRangeException(nameof(variableMask));
            Variables = Enumerable.Range(0, Proposition.VariableNames.Length).Where(i => (variableMask >> i & 1) == 1).ToList().AsReadOnly();
        }

        /// <summary>はじめの n 個の変数（P, Q, …）の表。</summary>
        public static TruthTable OfFirst(int n) => new TruthTable((1 << n) - 1);

        public IReadOnlyList<int> Variables { get; }
        public int RowCount => 1 << Variables.Count;

        /// <summary>row 行目の、column 列目の変数の値。</summary>
        public bool Value(int row, int column) => (row >> (Variables.Count - 1 - column) & 1) == 0;

        /// <summary>row 行目の値の割り当て（<see cref="Proposition.Evaluate"/> に渡す形）。</summary>
        public int Assignment(int row)
        {
            if (row < 0 || row >= RowCount) throw new ArgumentOutOfRangeException(nameof(row));
            var a = 0;
            for (var c = 0; c < Variables.Count; c++) if (Value(row, c)) a |= 1 << Variables[c];
            return a;
        }

        public bool[] Column(Proposition f) => Enumerable.Range(0, RowCount).Select(r => f.Evaluate(Assignment(r))).ToArray();

        public static PropositionClass Classify(IEnumerable<bool> column)
        {
            var list = column.ToList();
            return list.All(x => x) ? PropositionClass.Tautology : list.Any(x => x) ? PropositionClass.Contingent : PropositionClass.Contradiction;
        }

        private Proposition Literal(int row, int column, bool negateTrue)
        {
            var v = Proposition.Variable(Variables[column]);
            return Value(row, column) == negateTrue ? Proposition.Not(v) : v;
        }

        /// <summary>その行だけで真になる積（最小項）。例：T F の行 → P ∧ ¬Q。</summary>
        public IReadOnlyList<Proposition> Minterm(int row) => Enumerable.Range(0, Variables.Count).Select(c => Literal(row, c, false)).ToList();
        /// <summary>その行だけで偽になる和（最大項）。例：T F の行 → ¬P ∨ Q。</summary>
        public IReadOnlyList<Proposition> Maxterm(int row) => Enumerable.Range(0, Variables.Count).Select(c => Literal(row, c, true)).ToList();

        public string MintermText(int row) => string.Join(" ∧ ", Minterm(row));
        public string MaxtermText(int row) => string.Join(" ∨ ", Maxterm(row));

        /// <summary>主加法標準形（真の行の積を ∨ でつなぐ）。真の行が無ければ null。</summary>
        public string Dnf(IReadOnlyList<bool> column) => Join(column, true, MintermText, " ∨ ");
        /// <summary>主乗法標準形（偽の行の和を ∧ でつなぐ）。偽の行が無ければ null。</summary>
        public string Cnf(IReadOnlyList<bool> column) => Join(column, false, MaxtermText, " ∧ ");

        private string Join(IReadOnlyList<bool> column, bool want, Func<int, string> term, string by)
        {
            if (column.Count != RowCount) throw new ArgumentException("列の長さが行の数と違う。", nameof(column));
            var rows = Enumerable.Range(0, RowCount).Where(r => column[r] == want).Select(term).ToList();
            if (rows.Count == 0) return null;
            return rows.Count == 1 || Variables.Count == 1 ? string.Join(by, rows) : string.Join(by, rows.Select(t => "(" + t + ")"));
        }
    }
}
