using System;
using System.Collections.Generic;
using ILW.Learning.Core;
using UnityEngine;

namespace ILW.World
{
    /// <summary>施設の家具・小物の種類（S8）。</summary>
    public enum PropKind { Desk, Shelf, Whiteboard, Plant, Crate, Cone }

    /// <summary>
    /// 家具1つの置き場所。Yaw は y 軸まわりの回転（度）で、家具の正面（人が立つ側）はローカルの -z。
    /// Footprint は回転前の床の上の大きさ（幅 x, 奥行き z）。壁に掛けるもの（ホワイトボード）は床を占めない。
    /// </summary>
    public readonly struct PropSpot
    {
        public PropSpot(PropKind kind, Vector3 position, float yaw, Vector2 footprint, Subject? subject = null)
        {
            Kind = kind;
            Position = position;
            Yaw = yaw;
            Footprint = footprint;
            Subject = subject;
        }

        public PropKind Kind { get; }
        public Vector3 Position { get; }
        public float Yaw { get; }
        public Vector2 Footprint { get; }
        /// <summary>分野に結び付いた家具（ホワイトボードの内容・画面の色）。無ければ null。</summary>
        public Subject? Subject { get; }
        public bool OnFloor => Kind != PropKind.Whiteboard;

        /// <summary>床の上で占める範囲（xz 平面の軸に沿った長方形の半分の大きさ）。回転は 90° 単位。</summary>
        public Vector2 HalfExtents
        {
            get
            {
                var quarter = Mathf.RoundToInt(Mathf.Repeat(Yaw, 180f) / 90f) % 2 == 1;
                return quarter ? new Vector2(Footprint.y, Footprint.x) / 2f : Footprint / 2f;
            }
        }
    }

    /// <summary>
    /// 家具の配置（S8）。家具は壁ぎわにだけ置き、区画の中（ブースの場所）と通路・スタート地点はふさがない。
    /// 柱の位置（壁ぞいに 6 m おき）を避け、柱と柱の間に置く。
    /// 教材がまだ無い区画には「準備中」の木箱と三角コーンを置く。
    /// </summary>
    public static class FacilityProps
    {
        public static readonly Vector2 DeskSize = new Vector2(1.6f, 0.8f);
        public static readonly Vector2 ShelfSize = new Vector2(1.4f, 0.45f);
        public static readonly Vector2 WhiteboardSize = new Vector2(3.0f, 0.08f);
        public static readonly Vector2 PlantSize = new Vector2(0.7f, 0.7f);
        public static readonly Vector2 CrateSize = new Vector2(0.7f, 0.7f);
        public static readonly Vector2 ConeSize = new Vector2(0.4f, 0.4f);

        /// <summary>柱の中心（壁ぞい）。<see cref="FacilityBuilder"/> の柱と同じ式。</summary>
        public static IEnumerable<Vector3> PillarCenters()
        {
            var h = FacilityLayout.HallHalfSize;
            for (var i = -2; i <= 2; i++)
            {
                var p = i * (h / 2.5f);
                yield return new Vector3(p, 0, h - 0.35f);
                yield return new Vector3(p, 0, -h + 0.35f);
                yield return new Vector3(h - 0.35f, 0, p);
                yield return new Vector3(-h + 0.35f, 0, p);
            }
        }

        public const float PillarRadius = 0.35f;

        public static IReadOnlyList<PropSpot> Spots(ICollection<Subject> subjectsWithLessons)
        {
            if (subjectsWithLessons == null) throw new ArgumentNullException(nameof(subjectsWithLessons));
            var h = FacilityLayout.HallHalfSize;
            var list = new List<PropSpot>();
            // 壁からの距離（家具の中心）。正面は大広間の内側を向く
            float Inset(Vector2 size) => h - size.y / 2f - 0.08f;
            const float north = 0f, south = 180f, west = -90f, east = 90f;

            // 北の壁：数学（西寄り）と物理（東寄り）のホワイトボードと机
            list.Add(new PropSpot(PropKind.Whiteboard, new Vector3(-9f, 0, h - 0.06f), north, WhiteboardSize, Subject.Mathematics));
            list.Add(new PropSpot(PropKind.Desk, new Vector3(-3f, 0, Inset(DeskSize)), north, DeskSize, Subject.Mathematics));
            list.Add(new PropSpot(PropKind.Whiteboard, new Vector3(9f, 0, h - 0.06f), north, WhiteboardSize, Subject.Physics));
            list.Add(new PropSpot(PropKind.Desk, new Vector3(3f, 0, Inset(DeskSize)), north, DeskSize, Subject.Physics));

            // 西の壁：情報のホワイトボード、本棚
            list.Add(new PropSpot(PropKind.Whiteboard, new Vector3(-h + 0.06f, 0, -9f), west, WhiteboardSize, Subject.Information));
            list.Add(new PropSpot(PropKind.Shelf, new Vector3(-Inset(ShelfSize), 0, -3f), west, ShelfSize));
            list.Add(new PropSpot(PropKind.Shelf, new Vector3(-Inset(ShelfSize), 0, 3f), west, ShelfSize));
            list.Add(new PropSpot(PropKind.Shelf, new Vector3(-Inset(ShelfSize), 0, 9f), west, ShelfSize));

            // 東の壁：工学のホワイトボード、本棚
            list.Add(new PropSpot(PropKind.Whiteboard, new Vector3(h - 0.06f, 0, -9f), east, WhiteboardSize, Subject.Engineering));
            list.Add(new PropSpot(PropKind.Shelf, new Vector3(Inset(ShelfSize), 0, -3f), east, ShelfSize));
            list.Add(new PropSpot(PropKind.Shelf, new Vector3(Inset(ShelfSize), 0, 3f), east, ShelfSize));
            list.Add(new PropSpot(PropKind.Shelf, new Vector3(Inset(ShelfSize), 0, 9f), east, ShelfSize));

            // 南の壁：入口の両側に机と観葉植物
            list.Add(new PropSpot(PropKind.Desk, new Vector3(-9f, 0, -Inset(DeskSize)), south, DeskSize, Subject.Information));
            list.Add(new PropSpot(PropKind.Desk, new Vector3(9f, 0, -Inset(DeskSize)), south, DeskSize, Subject.Engineering));
            list.Add(new PropSpot(PropKind.Plant, new Vector3(-3f, 0, -h + 0.6f), south, PlantSize));
            list.Add(new PropSpot(PropKind.Plant, new Vector3(3f, 0, -h + 0.6f), south, PlantSize));

            // 四隅の観葉植物
            foreach (var x in new[] { -1f, 1f })
                foreach (var z in new[] { -1f, 1f })
                    list.Add(new PropSpot(PropKind.Plant, new Vector3(x * (h - 0.9f), 0, z * (h - 0.9f)), 0f, PlantSize));

            // 教材がまだ無い区画：木箱と三角コーン（区画の奥寄り）
            foreach (var subject in FacilityLayout.Subjects)
            {
                if (subjectsWithLessons.Contains(subject)) continue;
                var c = FacilityLayout.ZoneCenter(subject);
                list.Add(new PropSpot(PropKind.Crate, c + new Vector3(-0.5f, 0, 0.6f), 12f, CrateSize, subject));
                list.Add(new PropSpot(PropKind.Crate, c + new Vector3(0.45f, 0, 0.75f), -8f, CrateSize, subject));
                list.Add(new PropSpot(PropKind.Cone, c + new Vector3(-0.2f, 0, -0.6f), 0f, ConeSize, subject));
                list.Add(new PropSpot(PropKind.Cone, c + new Vector3(0.8f, 0, -0.4f), 0f, ConeSize, subject));
            }
            return list;
        }

        /// <summary>
        /// ホワイトボードに書く式。飾りでも正しいことだけを書く（指示書：正確性が最優先）。
        /// </summary>
        public static string WhiteboardText(Subject subject)
        {
            switch (subject)
            {
                case Subject.Mathematics: return "R ⊆ A × A\naRb ∧ bRc ⇒ aRc";
                case Subject.Physics: return "運動方程式\nF = ma";
                case Subject.Information: return "2進数\n1 + 1 = 10";
                case Subject.Engineering: return "オームの法則\nV = RI";
                default: throw new ArgumentOutOfRangeException(nameof(subject), subject, null);
            }
        }
    }
}
