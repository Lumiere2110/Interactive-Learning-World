using System.Collections.Generic;
using ILW.Lessons.Physics.Electrostatics;
using ILW.Models.Physics;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using UnityEngine;

namespace ILW.LessonViews.Physics.Electrostatics
{
    /// <summary>
    /// 実験 2・3 の盤の上の 3D 表示の部品（計算はしない。渡された値を表示の約束どおりに置くだけ）。
    /// ステージの原点が盤の中心。盤の (x, y) [m] はローカルの (x, 高さ, y) × <see cref="CoulombDisplay.BoardToWorld"/>（+y は奥）。
    /// </summary>
    public sealed class BoardStage : MonoBehaviour
    {
        public static readonly Color FieldColor = new Color(0.30f, 0.85f, 0.95f);
        public static readonly Color NetColor = new Color(0.18f, 0.72f, 0.36f);
        public static readonly Color GridColor = new Color(0.45f, 0.62f, 0.75f);
        public static readonly Color LineColor = new Color(0.20f, 0.24f, 0.32f);
        public static readonly Color PointColor = new Color(0.62f, 0.38f, 0.92f);
        private static readonly Color LabelColor = new Color(0.10f, 0.12f, 0.16f);
        public const float LabelSize = CoulombStage.LabelSize;

        private readonly List<GameObject> parts = new List<GameObject>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly Dictionary<string, Transform> named = new Dictionary<string, Transform>();
        private readonly Dictionary<string, (Vector3 start, Vector3 dir, float length)> arrows = new Dictionary<string, (Vector3, Vector3, float)>();

        public int ArrowCount => arrows.Count;
        public int LineCount { get; private set; }
        public IReadOnlyDictionary<string, (Vector3 start, Vector3 dir, float length)> Arrows => arrows;
        public Transform Find(string name) => named.TryGetValue(name, out var t) ? t : null;

        public static BoardStage Create(Transform stage, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(stage, false);
            return go.AddComponent<BoardStage>();
        }

        public static Vector3 ToLocal(double boardX, double boardY, float height) =>
            new Vector3((float)(boardX * CoulombDisplay.BoardToWorld), height, (float)(boardY * CoulombDisplay.BoardToWorld));

        public static Vector3 ToLocal(Vec3 board, float height) => ToLocal(board.X, board.Y, height);

        /// <summary>盤のベクトルの向き → ローカルの単位ベクトル。double のまま正規化する（3.6 μN のような小さな値を float にして正規化すると、Unity は 0 にしてしまう）。</summary>
        public static Vector3 Dir(Vec3 v)
        {
            var len = System.Math.Sqrt(v.X * v.X + v.Y * v.Y);
            return len == 0 ? Vector3.zero : new Vector3((float)(v.X / len), 0f, (float)(v.Y / len));
        }

        public void Clear()
        {
            foreach (var p in parts) if (p != null) Destroy(p);
            parts.Clear();
            foreach (var m in meshes) if (m != null) Destroy(m);
            meshes.Clear();
            named.Clear();
            arrows.Clear();
            LineCount = 0;
        }

        private void OnDestroy() => Clear();

        /// <summary>電荷の球（正 = 赤、負 = 青）と、奥に名前。</summary>
        public Transform Charge(string name, Vec3 boardPosition, int nanoCoulomb, string label)
        {
            var radius = (float)CoulombDisplay.SphereRadius(nanoCoulomb);
            var center = ToLocal(boardPosition, radius);
            var b = new MeshBuilder();
            b.Sphere(Vector3.zero, radius, 6, 12);
            var mesh = b.Build(name);
            var go = Palette.CreateMeshObject(name, mesh, CoulombStage.ChargeColor(nanoCoulomb), transform, 0.4f);
            go.transform.localPosition = center;
            AddMesh(go, name, mesh);
            if (label != null) Label(name + "_Label", label, new Vector3(center.x, 0.01f, center.z + radius + 0.07f));
            return go.transform;
        }

        /// <summary>調べる点の印（盤の上の平たい菱形）。</summary>
        public void PointMark(string name, Vec3 boardPosition, string label, Color color)
        {
            var c = ToLocal(boardPosition, 0.004f);
            var b = new MeshBuilder();
            b.Gem(Vector3.zero, 0.022f, 0.012f);
            var mesh = b.Build(name);
            var go = Palette.CreateMeshObject(name, mesh, color, transform, 0.8f);
            go.transform.localPosition = c;
            AddMesh(go, name, mesh);
            if (label != null) Label(name + "_Label", label, new Vector3(c.x - 0.035f, 0.01f, c.z + 0.04f));
        }

        /// <summary>盤に沿った矢印（start から盤の向き dir へ length）。軸と先の円すい。</summary>
        public void Arrow(string name, Vector3 start, Vec3 boardDirection, float length, Color color, float thickness = 0.008f)
        {
            if (length <= 0f || boardDirection.Length == 0) return;
            var dir = Dir(boardDirection);
            var head = Mathf.Min(thickness * 7f, length * 0.45f);
            var b = new MeshBuilder();
            b.Prism(Vector3.zero, thickness, thickness, length - head, 8);
            b.Prism(new Vector3(0f, length - head, 0f), thickness * 2.6f, 0f, head, 8);
            var mesh = b.Build(name);
            var go = Palette.CreateMeshObject(name, mesh, color, transform, 0.8f);
            go.transform.localPosition = start;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir); // 上向き（+y）の矢印を盤に沿って倒す
            AddMesh(go, name, mesh);
            arrows[name] = (start, dir, length);
        }

        /// <summary>盤の上の折れ線（電気力線）。平たい帯を両面で描く。点は盤の座標 [m]。</summary>
        public void Polyline(string name, IReadOnlyList<Vec3> points, Color color, float width = 0.006f)
        {
            if (points.Count < 2) return;
            // 点が細かすぎるので、盤の上で 3 mm 以上離れた点だけを使う（形は変わらない程度）
            var kept = new List<Vec3> { points[0] };
            for (var i = 1; i < points.Count - 1; i++)
                if (Vec3.Distance(points[i], kept[kept.Count - 1]) >= 0.003) kept.Add(points[i]);
            kept.Add(points[points.Count - 1]);
            var b = new MeshBuilder();
            const float h = 0.003f;
            for (var i = 0; i + 1 < kept.Count; i++)
            {
                var a = ToLocal(kept[i], h);
                var c = ToLocal(kept[i + 1], h);
                var d = c - a;
                if (d.sqrMagnitude < 1e-10f) continue;
                var side = Vector3.Cross(Vector3.up, d.normalized) * (width / 2f);
                b.Quad(a - side, c - side, c + side, a + side);
                b.Quad(a + side, c + side, c - side, a - side);
            }
            var mesh = b.Build(name);
            AddMesh(Palette.CreateMeshObject(name, mesh, color, transform), name, mesh);
            LineCount++;
        }

        public void Label(string name, string text, Vector3 position)
        {
            var t = Fonts.CreateWorldText(name, text, transform, new Vector3(position.x, 0.004f, position.z), LabelSize, LabelColor);
            t.transform.localRotation = CoulombStage.FlatOnBoard; // 盤に寝かせる（立てると下半分が盤に隠れる）
            Add(t.gameObject, name);
        }

        private void Add(GameObject go, string name)
        {
            parts.Add(go);
            named[name] = go.transform;
        }

        private void AddMesh(GameObject go, string name, Mesh mesh)
        {
            Add(go, name);
            meshes.Add(mesh);
        }
    }
}
