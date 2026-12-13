using System.Collections.Generic;
using ILW.Models.Math.Sets;

namespace ILW.Tests.Pure.Math.Sets
{
    /// <summary>
    /// テスト用の基準実装。本体（ビット演算）とは独立に、bool の行列と定義どおりの全探索で判定する。
    /// 速さより「定義をそのまま書いたこと」が読み取れることを優先する。
    /// </summary>
    internal sealed class NaiveRelation
    {
        public readonly int N;
        public readonly bool[,] M;

        public NaiveRelation(int n, long code)
        {
            N = n;
            M = new bool[n, n];
            for (var a = 0; a < n; a++)
                for (var b = 0; b < n; b++)
                    M[a, b] = ((code >> (a * n + b)) & 1) != 0;
        }

        /// <summary>同じ code から本体の関係を作る（ビット a*n+b が (a,b)）。</summary>
        public static BinaryRelation ToRelation(int n, long code) =>
            BinaryRelation.FromPredicate(Universe.OfSize(n), (a, b) => ((code >> (a * n + b)) & 1) != 0);

        // 定義：∀a aRa
        public bool Reflexive(out OrderedPair[] present, out OrderedPair[] missing)
        {
            present = missing = new OrderedPair[0];
            for (var a = 0; a < N; a++)
                if (!M[a, a]) { missing = new[] { P(a, a) }; return false; }
            return true;
        }

        // 定義：∀a ¬aRa
        public bool Irreflexive(out OrderedPair[] present, out OrderedPair[] missing)
        {
            present = missing = new OrderedPair[0];
            for (var a = 0; a < N; a++)
                if (M[a, a]) { present = new[] { P(a, a) }; return false; }
            return true;
        }

        // 定義：∀a∀b (aRb ⇒ bRa)
        public bool Symmetric(out OrderedPair[] present, out OrderedPair[] missing)
        {
            present = missing = new OrderedPair[0];
            for (var a = 0; a < N; a++)
                for (var b = 0; b < N; b++)
                    if (Implies(M[a, b], M[b, a]) == false) { present = new[] { P(a, b) }; missing = new[] { P(b, a) }; return false; }
            return true;
        }

        // 定義：∀a∀b (aRb ∧ bRa ⇒ a=b)
        public bool Antisymmetric(out OrderedPair[] present, out OrderedPair[] missing)
        {
            present = missing = new OrderedPair[0];
            for (var a = 0; a < N; a++)
                for (var b = 0; b < N; b++)
                    if (Implies(M[a, b] && M[b, a], a == b) == false) { present = new[] { P(a, b), P(b, a) }; return false; }
            return true;
        }

        // 定義：∀a∀b (aRb ⇒ ¬bRa)
        public bool Asymmetric(out OrderedPair[] present, out OrderedPair[] missing)
        {
            present = missing = new OrderedPair[0];
            for (var a = 0; a < N; a++)
                for (var b = 0; b < N; b++)
                    if (Implies(M[a, b], !M[b, a]) == false)
                    {
                        present = a == b ? new[] { P(a, a) } : new[] { P(a, b), P(b, a) };
                        return false;
                    }
            return true;
        }

        // 定義：∀a∀b∀c (aRb ∧ bRc ⇒ aRc)
        public bool Transitive(out OrderedPair[] present, out OrderedPair[] missing)
        {
            present = missing = new OrderedPair[0];
            for (var a = 0; a < N; a++)
                for (var b = 0; b < N; b++)
                    for (var c = 0; c < N; c++)
                        if (Implies(M[a, b] && M[b, c], M[a, c]) == false)
                        { present = new[] { P(a, b), P(b, c) }; missing = new[] { P(a, c) }; return false; }
            return true;
        }

        public delegate bool Checker(out OrderedPair[] present, out OrderedPair[] missing);

        public Dictionary<RelationProperty, Checker> Checkers() => new Dictionary<RelationProperty, Checker>
        {
            { RelationProperty.Reflexive, Reflexive },
            { RelationProperty.Irreflexive, Irreflexive },
            { RelationProperty.Symmetric, Symmetric },
            { RelationProperty.Antisymmetric, Antisymmetric },
            { RelationProperty.Asymmetric, Asymmetric },
            { RelationProperty.Transitive, Transitive },
        };

        private static bool Implies(bool p, bool q) => !p || q;
        private static OrderedPair P(int a, int b) => new OrderedPair(a, b);
    }
}
