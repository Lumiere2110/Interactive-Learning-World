using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Math.Functions
{
    /// <summary>
    /// 有限集合 A から B への対応（2 変数の述語 R(x, y) の表と同じもの）。要素は 0 から数える。行 x の y 桁目が 1 なら R(x, y) が成り立つ。
    /// </summary>
    public sealed class FiniteRelation
    {
        private readonly int[] rows;

        public FiniteRelation(IEnumerable<int> rowBits, int width)
        {
            if (width < 1 || width > 30) throw new ArgumentOutOfRangeException(nameof(width));
            Width = width;
            rows = rowBits.Select(r => r & ((1 << width) - 1)).ToArray();
            if (rows.Length == 0) throw new ArgumentException("A が空。", nameof(rowBits));
        }

        /// <summary>写像（x の行き先を並べる）。</summary>
        public static FiniteRelation Map(int width, params int[] targets)
        {
            if (targets.Any(t => t < 0 || t >= width)) throw new ArgumentOutOfRangeException(nameof(targets));
            return new FiniteRelation(targets.Select(t => 1 << t), width);
        }

        /// <summary>A の要素の数。</summary>
        public int Count => rows.Length;
        /// <summary>B の要素の数。</summary>
        public int Width { get; }
        public bool this[int x, int y] => (rows[x] >> y & 1) == 1;
        public IReadOnlyList<int> Targets(int x) => Enumerable.Range(0, Width).Where(y => this[x, y]).ToList();
        public IReadOnlyList<int> Sources(int y) => Enumerable.Range(0, Count).Where(x => this[x, y]).ToList();

        // ---- 量化子（証人・反例はいちばん小さいもの。無ければ null） ----

        /// <summary>∀x∃y R(x, y) の反例：どの y とも成り立たない x。</summary>
        public int? RowWithoutAny => First(Count, x => Targets(x).Count == 0);
        /// <summary>∃y∀x R(x, y) の証人：すべての x と成り立つ y。</summary>
        public int? CommonTarget => First(Width, y => Sources(y).Count == Count);
        /// <summary>∀y∃x R(x, y) の反例：どの x とも成り立たない y（写像なら、像に入らない要素）。</summary>
        public int? TargetWithoutAny => First(Width, y => Sources(y).Count == 0);
        /// <summary>∃x∀y R(x, y) の証人：すべての y と成り立つ x。</summary>
        public int? RowWithAll => First(Count, x => Targets(x).Count == Width);

        public bool ForAllExists => RowWithoutAny == null;
        public bool ExistsForAll => CommonTarget != null;

        private static int? First(int count, Func<int, bool> ok)
        {
            for (var i = 0; i < count; i++) if (ok(i)) return i;
            return null;
        }

        // ---- 写像 ----

        /// <summary>行き先が 2 つ以上ある x（写像にならない理由）。</summary>
        public int? RowWithMany => First(Count, x => Targets(x).Count > 1);
        /// <summary>写像か（どの x にも行き先がちょうど 1 つ）。</summary>
        public bool IsMap => RowWithoutAny == null && RowWithMany == null;

        private void RequireMap()
        {
            if (!IsMap) throw new InvalidOperationException("写像ではない。");
        }

        public int Apply(int x) { RequireMap(); return Targets(x)[0]; }

        /// <summary>同じ行き先を持つ 2 つの要素（単射でない理由）。単射なら null。</summary>
        public (int a, int b, int target)? Collision
        {
            get
            {
                RequireMap();
                for (var y = 0; y < Width; y++)
                {
                    var s = Sources(y);
                    if (s.Count > 1) return (s[0], s[1], y);
                }
                return null;
            }
        }

        public bool IsInjective => IsMap && Collision == null;
        public bool IsSurjective => IsMap && TargetWithoutAny == null;
        public bool IsBijective => IsInjective && IsSurjective;

        /// <summary>この写像のあとに next を行う合成 next∘this。</summary>
        public FiniteRelation Then(FiniteRelation next)
        {
            RequireMap(); next.RequireMap();
            if (next.Count != Width) throw new ArgumentException("行き先の集合と、次の写像の元の集合が違う。", nameof(next));
            return Map(next.Width, Enumerable.Range(0, Count).Select(x => next.Apply(Apply(x))).ToArray());
        }

        /// <summary>逆写像（全単射のときだけ）。</summary>
        public FiniteRelation Inverse()
        {
            if (!IsBijective) throw new InvalidOperationException("全単射でないので逆写像は無い。");
            return Map(Count, Enumerable.Range(0, Width).Select(y => Sources(y)[0]).ToArray());
        }
    }
}
