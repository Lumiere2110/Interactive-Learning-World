using System;
using System.Collections.Generic;
using ILW.Models.Math.Sets;

namespace ILW.Lessons.Math.Sets
{
    /// <summary>
    /// 教材で選べる代表的な関係。集合は A = {1, 2, …, n}（インデックス i の要素の値は i+1）。
    /// </summary>
    public static class RelationPresets
    {
        /// <summary>手で編集した関係（プリセットではない）。</summary>
        public const string Custom = "custom";
        public const string Empty = "empty";
        public const string Identity = "identity";
        public const string Full = "full";
        public const string LessOrEqual = "leq";
        public const string Less = "lt";
        public const string NotEqual = "neq";
        public const string Divides = "divides";
        public const string Mod2 = "mod2";
        public const string Mod3 = "mod3";

        /// <summary>選択肢の並び（Custom を含む）。</summary>
        public static readonly IReadOnlyList<string> AllChoices = Array.AsReadOnly(new[]
        {
            Custom, Empty, Identity, Full, LessOrEqual, Less, NotEqual, Divides, Mod2, Mod3,
        });

        /// <summary>A = {1, …, n}。</summary>
        public static Universe NumberSet(int n)
        {
            var labels = new string[n];
            for (var i = 0; i < n; i++) labels[i] = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return new Universe(labels);
        }

        /// <summary>{1, 2} の上界が 3 と 4 の 2 つで、どちらも最小にならない半順序（上限が無い例）。ほかの元は孤立する。n ≥ 4。</summary>
        public static BinaryRelation NoSupremumExample(Universe numberSet)
        {
            if (numberSet == null) throw new ArgumentNullException(nameof(numberSet));
            if (numberSet.Size < 4) throw new ArgumentException("要素が 4 つ以上要る。", nameof(numberSet));
            return BinaryRelation.FromPredicate(numberSet, (a, b) => a == b || (a < 2 && (b == 2 || b == 3)));
        }

        /// <summary>プリセットの関係を作る。Custom や未知のIDは例外。</summary>
        public static BinaryRelation Build(string presetId, Universe numberSet)
        {
            if (numberSet == null) throw new ArgumentNullException(nameof(numberSet));
            int V(int index) => index + 1;
            switch (presetId)
            {
                case Empty: return BinaryRelation.Empty(numberSet);
                case Identity: return BinaryRelation.Identity(numberSet);
                case Full: return BinaryRelation.Full(numberSet);
                case LessOrEqual: return BinaryRelation.FromPredicate(numberSet, (a, b) => V(a) <= V(b));
                case Less: return BinaryRelation.FromPredicate(numberSet, (a, b) => V(a) < V(b));
                case NotEqual: return BinaryRelation.FromPredicate(numberSet, (a, b) => V(a) != V(b));
                case Divides: return BinaryRelation.FromPredicate(numberSet, (a, b) => V(b) % V(a) == 0);
                case Mod2: return BinaryRelation.FromPredicate(numberSet, (a, b) => V(a) % 2 == V(b) % 2);
                case Mod3: return BinaryRelation.FromPredicate(numberSet, (a, b) => V(a) % 3 == V(b) % 3);
                default: throw new ArgumentException("プリセット \"" + presetId + "\" からは関係を作れない。", nameof(presetId));
            }
        }
    }
}
