using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core;
using UnityEngine;

namespace ILW.World
{
    /// <summary>
    /// 研究施設の配置（どこに何を置くか）。形を作る処理（<see cref="FacilityBuilder"/>）から分けてあり、テストできる。
    /// 大広間を4つの区画（数学・物理・情報・工学）に分け、教材ブースは自分の分野の区画に教材ID順で並ぶ。
    /// 教材を追加すると、ブースは自動で増える（配置のコードを変えなくてよい）。
    /// </summary>
    public static class FacilityLayout
    {
        public const float HallHalfSize = 15f;     // 大広間は 30m × 30m
        public const float WallHeight = 6f;
        public const float BoothSpacing = 3.6f;
        public const int BoothsPerRow = 3;
        public const int MaxBoothsPerZone = 6;

        public static readonly Vector3 SpawnPosition = new Vector3(0f, 0f, -11f);
        public const float SpawnYaw = 0f; // +z（施設の奥）を向く

        public static IReadOnlyList<Subject> Subjects { get; } =
            new[] { Subject.Mathematics, Subject.Physics, Subject.Information, Subject.Engineering };

        /// <summary>区画の中心。</summary>
        public static Vector3 ZoneCenter(Subject subject)
        {
            switch (subject)
            {
                case Subject.Mathematics: return new Vector3(-7f, 0f, 6.5f);
                case Subject.Physics: return new Vector3(7f, 0f, 6.5f);
                case Subject.Information: return new Vector3(-7f, 0f, -5.5f);
                case Subject.Engineering: return new Vector3(7f, 0f, -5.5f);
                default: throw new ArgumentOutOfRangeException(nameof(subject), subject, null);
            }
        }

        /// <summary>区画の大きさ（正方形の一辺）。</summary>
        public const float ZoneSize = 11f;

        /// <summary>
        /// 教材ブースの位置。分野ごとに教材ID順で、区画の中に 3列×2行で並べる。
        /// 1区画に入りきらない（7個以上）場合は例外：黙って重ねたり外に置いたりしない。
        /// </summary>
        public static IReadOnlyDictionary<LessonId, Vector3> BoothPositions(IEnumerable<LessonId> lessons)
        {
            if (lessons == null) throw new ArgumentNullException(nameof(lessons));
            var result = new Dictionary<LessonId, Vector3>();
            foreach (var group in lessons.Distinct().GroupBy(l => l.Subject))
            {
                var ordered = group.OrderBy(l => l).ToList();
                if (ordered.Count > MaxBoothsPerZone)
                    throw new InvalidOperationException(
                        "分野 " + group.Key + " の教材が " + ordered.Count + " 個あり、区画に入りきらない（最大 " + MaxBoothsPerZone + "）。配置を拡張すること。");
                var center = ZoneCenter(group.Key);
                for (var i = 0; i < ordered.Count; i++)
                {
                    var col = i % BoothsPerRow;
                    var row = i / BoothsPerRow;
                    var offset = new Vector3((col - (BoothsPerRow - 1) / 2f) * BoothSpacing, 0f, (0.5f - row) * BoothSpacing);
                    result.Add(ordered[i], center + offset);
                }
            }
            return result;
        }

        /// <summary>分野の表示名。</summary>
        public static string SubjectLabel(Subject subject)
        {
            switch (subject)
            {
                case Subject.Mathematics: return "数学\nMathematics";
                case Subject.Physics: return "物理\nPhysics";
                case Subject.Information: return "情報\nInformation";
                case Subject.Engineering: return "工学\nEngineering";
                default: throw new ArgumentOutOfRangeException(nameof(subject), subject, null);
            }
        }
    }
}
