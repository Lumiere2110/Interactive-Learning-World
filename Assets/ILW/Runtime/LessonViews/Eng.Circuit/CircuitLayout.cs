using System.Collections.Generic;
using ILW.Lessons.Eng.Circuit;
using UnityEngine;

namespace ILW.LessonViews.Eng.Circuit
{
    /// <summary>
    /// 例の回路を机の上に並べる位置（表示だけの決まり。計算には使わない）。
    /// 素子ごとに From 側と To 側の端の位置（机の上の x・奥行き y、単位 m）。
    /// 節点の導線は、<see cref="CircuitPreset.Terminals"/> の順に端をつないで描く。
    /// </summary>
    public static class CircuitLayout
    {
        private static readonly Dictionary<string, Dictionary<string, (Vector2 from, Vector2 to)>> Layouts =
            new Dictionary<string, Dictionary<string, (Vector2, Vector2)>>
            {
                [CircuitPresets.Series] = new Dictionary<string, (Vector2, Vector2)>
                {
                    ["E1"] = (V(-1.8f, -0.6f), V(-1.8f, 0.6f)),
                    ["R1"] = (V(-1.0f, 0.9f), V(1.0f, 0.9f)),
                    ["R2"] = (V(1.8f, 0.6f), V(1.8f, -0.6f)),
                    ["R3"] = (V(1.0f, -0.9f), V(-1.0f, -0.9f)),
                },
                [CircuitPresets.Parallel] = new Dictionary<string, (Vector2, Vector2)>
                {
                    ["E1"] = (V(-1.8f, -0.9f), V(-1.8f, 0.9f)),
                    ["R1"] = (V(-0.6f, 0.9f), V(-0.6f, -0.9f)),
                    ["R2"] = (V(0.6f, 0.9f), V(0.6f, -0.9f)),
                    ["R3"] = (V(1.8f, 0.9f), V(1.8f, -0.9f)),
                },
                [CircuitPresets.Mixed] = new Dictionary<string, (Vector2, Vector2)>
                {
                    ["E1"] = (V(-1.8f, -0.9f), V(-1.8f, 0.9f)),
                    ["R1"] = (V(-1.0f, 0.9f), V(0.2f, 0.9f)),
                    ["R2"] = (V(0.6f, 0.9f), V(0.6f, -0.9f)),
                    ["R3"] = (V(1.8f, 0.9f), V(1.8f, -0.9f)),
                },
                [CircuitPresets.Bridge] = new Dictionary<string, (Vector2, Vector2)>
                {
                    ["E1"] = (V(-2.0f, -0.6f), V(-2.0f, 0.6f)),
                    ["R1"] = (V(0f, 1.0f), V(-1.2f, 0f)),
                    ["R2"] = (V(-1.2f, 0f), V(0f, -1.0f)),
                    ["R3"] = (V(0f, 1.0f), V(1.2f, 0f)),
                    ["R4"] = (V(1.2f, 0f), V(0f, -1.0f)),
                    ["R5"] = (V(-1.2f, 0f), V(1.2f, 0f)),
                },
                [CircuitPresets.TwoSources] = new Dictionary<string, (Vector2, Vector2)>
                {
                    ["E1"] = (V(-1.8f, -0.6f), V(-1.8f, 0.6f)),
                    ["E2"] = (V(1.8f, -0.6f), V(1.8f, 0.6f)),
                    ["R1"] = (V(-1.2f, 0.9f), V(-0.4f, 0.9f)),
                    ["R2"] = (V(1.2f, 0.9f), V(0.4f, 0.9f)),
                    ["R3"] = (V(0f, 0.9f), V(0f, -0.9f)),
                },
            };

        private static Vector2 V(float x, float y) => new Vector2(x, y);

        public static (Vector2 from, Vector2 to) Ends(string preset, string element) => Layouts[preset][element];

        /// <summary>素子 element の、節点 node 側の端の位置。</summary>
        public static Vector2 Terminal(CircuitPreset p, string element, int node)
        {
            var part = System.Linq.Enumerable.First(p.Parts, t => t.Name == element);
            var (from, to) = Ends(p.Id, element);
            return part.From == node ? from : to;
        }

        /// <summary>
        /// 2つの端を結ぶ導線の曲がり角。縦・横がずれていれば、回路の外側（中心から遠い方）の角で曲がる。
        /// </summary>
        public static Vector2 Corner(Vector2 a, Vector2 b)
        {
            var c1 = new Vector2(a.x, b.y);
            var c2 = new Vector2(b.x, a.y);
            return Mathf.Abs(c1.x) + Mathf.Abs(c1.y) >= Mathf.Abs(c2.x) + Mathf.Abs(c2.y) ? c1 : c2;
        }
    }
}
