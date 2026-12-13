using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ILW.Visualization.Graph
{
    /// <summary>
    /// 頂点の並べ方（表示のための座標計算のみ。数学的な判定はしない）。
    /// 座標はグラフ中心を原点とし、x が右・y が上の縦の平面（z = 0）に置く。
    /// </summary>
    public static class GraphLayouts
    {
        /// <summary>円周上に、真上から時計回りに等間隔で並べる。1個なら中心。</summary>
        public static Vector3[] Circle(int count, float radius)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            var result = new Vector3[count];
            if (count == 1) return result;
            for (var i = 0; i < count; i++)
            {
                var angle = Mathf.PI / 2f - 2f * Mathf.PI * i / count;
                result[i] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
            }
            return result;
        }

        /// <summary>
        /// 段ごとに下から上へ並べる（ハッセ図）。heights[i] が頂点 i の段（0 が一番下）。
        /// 同じ段の中は番号順に左から並べ、全体の中心を原点にする。
        /// </summary>
        public static Vector3[] Layered(IReadOnlyList<int> heights, float rowSpacing, float columnSpacing)
        {
            if (heights == null) throw new ArgumentNullException(nameof(heights));
            if (heights.Any(h => h < 0)) throw new ArgumentException("段は 0 以上。", nameof(heights));
            var result = new Vector3[heights.Count];
            if (heights.Count == 0) return result;
            var top = heights.Max();
            foreach (var row in Enumerable.Range(0, heights.Count).GroupBy(i => heights[i]))
            {
                var members = row.OrderBy(i => i).ToList();
                for (var j = 0; j < members.Count; j++)
                {
                    var x = (j - (members.Count - 1) / 2f) * columnSpacing;
                    var y = (row.Key - top / 2f) * rowSpacing;
                    result[members[j]] = new Vector3(x, y, 0f);
                }
            }
            return result;
        }

        /// <summary>
        /// グループ（同値類など）ごとに島のように集める。グループの中心を大きな円周上に置き、
        /// 各グループの頂点をその周りの小さな円に並べる。groups はすべての頂点をちょうど1回ずつ含むこと。
        /// </summary>
        public static Vector3[] Clusters(int count, IReadOnlyList<IReadOnlyList<int>> groups, float radius, float memberSpacing)
        {
            if (groups == null) throw new ArgumentNullException(nameof(groups));
            var seen = new bool[count];
            foreach (var g in groups)
                foreach (var i in g)
                {
                    if (i < 0 || i >= count) throw new ArgumentOutOfRangeException(nameof(groups), "頂点 " + i + " が範囲外。");
                    if (seen[i]) throw new ArgumentException("頂点 " + i + " が2つのグループに入っている。", nameof(groups));
                    seen[i] = true;
                }
            if (seen.Any(s => !s)) throw new ArgumentException("どのグループにも入っていない頂点がある。", nameof(groups));

            var result = new Vector3[count];
            var centers = Circle(groups.Count, radius);
            for (var gi = 0; gi < groups.Count; gi++)
            {
                var members = groups[gi];
                // 隣どうしの間隔が memberSpacing になる小円
                var small = members.Count <= 1 ? 0f : memberSpacing / (2f * Mathf.Sin(Mathf.PI / members.Count));
                var local = Circle(members.Count, small);
                for (var j = 0; j < members.Count; j++) result[members[j]] = centers[gi] + local[j];
            }
            // 上下・左右の広がりの中心を原点に合わせる（島が3つのとき上に寄らないように）
            if (count > 0)
            {
                var min = result[0];
                var max = result[0];
                foreach (var p in result) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
                var mid = (min + max) / 2f;
                for (var i = 0; i < count; i++) result[i] -= mid;
            }
            return result;
        }
    }
}
