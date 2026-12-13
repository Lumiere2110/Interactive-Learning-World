using System;
using System.Collections.Generic;

namespace ILW.Models.Math.Sets
{
    /// <summary>
    /// Warshall 法で推移閉包を求めるときの1ステップ（中継点 k を1つ追加した段階）。
    /// </summary>
    public sealed class WarshallStep
    {
        internal WarshallStep(int via, BinaryRelation before, BinaryRelation after, IReadOnlyList<OrderedPair> added)
        {
            Via = via;
            Before = before;
            After = after;
            Added = added;
        }

        /// <summary>このステップで中継点として使えるようになった要素 k。</summary>
        public int Via { get; }
        public BinaryRelation Before { get; }
        public BinaryRelation After { get; }

        /// <summary>
        /// このステップで新しく加わった対 (i,j)（辞書式順）。
        /// どれも Before に (i,k) と (k,j) があったために加わった（k = <see cref="Via"/>）。
        /// </summary>
        public IReadOnlyList<OrderedPair> Added { get; }
    }

    /// <summary>
    /// 閉包：R を含み、指定の性質を持つ関係のうち最小のもの。
    /// </summary>
    public static class RelationClosures
    {
        /// <summary>反射閉包 R ∪ I_A。</summary>
        public static BinaryRelation Reflexive(BinaryRelation r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            return r.Union(BinaryRelation.Identity(r.Carrier));
        }

        /// <summary>対称閉包 R ∪ R⁻¹。</summary>
        public static BinaryRelation Symmetric(BinaryRelation r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            return r.Union(r.Inverse());
        }

        /// <summary>推移閉包 R⁺（Warshall 法）。</summary>
        public static BinaryRelation Transitive(BinaryRelation r)
        {
            var steps = TransitiveSteps(r);
            return steps.Count == 0 ? r : steps[steps.Count - 1].After;
        }

        /// <summary>
        /// Warshall 法の全ステップ。k = 0, 1, …, n-1 の順に
        /// 「i から k へ行けて、k から j へ行けるなら、i から j へ行ける」を適用する。
        /// ステップ数は要素数 n（何も増えないステップも含む）。最後の After が推移閉包。
        /// </summary>
        public static IReadOnlyList<WarshallStep> TransitiveSteps(BinaryRelation r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            var n = r.Size;
            var rows = new ulong[n];
            for (var i = 0; i < n; i++) rows[i] = r.Row(i);

            var steps = new List<WarshallStep>(n);
            var before = r;
            for (var k = 0; k < n; k++)
            {
                var added = new List<OrderedPair>();
                var rowK = rows[k];
                for (var i = 0; i < n; i++)
                {
                    if (!Bits.Has(rows[i], k)) continue;      // i → k が無い
                    var gained = rowK & ~rows[i];            // k → j はあるが i → j はまだ無い j
                    if (gained == 0) continue;
                    for (var j = 0; j < n; j++)
                        if (Bits.Has(gained, j)) added.Add(new OrderedPair(i, j));
                    rows[i] |= rowK;
                }
                // i == k の行も更新されうるが、rowK は更新前の値を使っている。
                // k の行に k → k があっても rows[k] |= rows[k] は変化しないので、どちらの順でも結果は同じ。
                var after = BinaryRelation.FromRows(r.Carrier, rows);
                steps.Add(new WarshallStep(k, before, after, added.AsReadOnly()));
                before = after;
            }
            return steps.AsReadOnly();
        }

        /// <summary>
        /// 同値閉包：R を含む最小の同値関係 = (R ∪ I ∪ R⁻¹) の推移閉包。
        /// 「R の対をつなげて同じグループになる要素どうし」を同値とみなすことに当たる。
        /// </summary>
        public static BinaryRelation Equivalence(BinaryRelation r) => Transitive(Symmetric(Reflexive(r)));
    }
}
