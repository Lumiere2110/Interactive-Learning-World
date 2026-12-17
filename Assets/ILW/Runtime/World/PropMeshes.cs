using System.Collections.Generic;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using UnityEngine;

namespace ILW.World
{
    /// <summary>
    /// 家具・小物の形をコードで作る。外部のモデルは使わず、箱と角柱を組み合わせたローポリ。
    /// どれも「置く場所の Transform」の中に作る。正面（人が立つ側）はローカルの -z。
    /// 床に置くものには当たり判定を付ける（通り抜けない）。
    /// </summary>
    public static class PropMeshes
    {
        public static readonly Color Wood = new Color(0.62f, 0.47f, 0.33f);
        public static readonly Color WoodDark = new Color(0.45f, 0.33f, 0.23f);
        public static readonly Color WoodLight = new Color(0.78f, 0.64f, 0.48f);
        private static readonly Color DeskTop = new Color(0.86f, 0.88f, 0.90f);
        public static readonly Color Leaf = new Color(0.30f, 0.62f, 0.36f);
        public static readonly Color LeafDark = new Color(0.20f, 0.48f, 0.28f);
        private static readonly Color Pot = new Color(0.80f, 0.52f, 0.38f);
        private static readonly Color Screen = new Color(0.08f, 0.12f, 0.18f);
        private static readonly Color Board = new Color(0.97f, 0.98f, 0.99f);
        private static readonly Color Chalkboard = new Color(0.16f, 0.30f, 0.24f);
        private static readonly Color Ink = new Color(0.10f, 0.20f, 0.45f);
        public static readonly Color Fabric = new Color(0.30f, 0.38f, 0.52f);

        public static readonly Vector2 DeskSize = new Vector2(1.6f, 0.6f);
        public static readonly Vector2 ShelfSize = new Vector2(1.4f, 0.45f);
        public static readonly Vector2 PlantSize = new Vector2(0.7f, 0.7f);
        public static readonly Vector2 BenchSize = new Vector2(2.0f, 0.6f);

        private static readonly Color[] BookColors =
        {
            new Color(0.75f, 0.25f, 0.25f), new Color(0.25f, 0.45f, 0.75f), new Color(0.30f, 0.62f, 0.40f),
            new Color(0.85f, 0.70f, 0.25f), new Color(0.55f, 0.35f, 0.65f), new Color(0.90f, 0.90f, 0.88f),
        };

        /// <summary>置き場所を作る（y 軸まわりに yaw 度回す）。</summary>
        public static Transform Spot(Transform parent, string name, Vector3 position, float yaw)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = position;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        public static void Collider(Transform t, Vector2 footprint, float height)
        {
            var c = t.gameObject.AddComponent<BoxCollider>();
            c.center = new Vector3(0f, height / 2f, 0f);
            c.size = new Vector3(footprint.x, height, footprint.y);
        }

        /// <summary>学生の机と椅子（椅子は机の -z 側。座る人は +z を向く）。</summary>
        public static void StudentDesk(Transform t)
        {
            var w = DeskSize.x;
            var d = DeskSize.y;
            var top = new MeshBuilder();
            top.Box(new Vector3(0, 0.72f, 0), new Vector3(w, 0.05f, d));
            Palette.CreateMeshObject("Top", top.Build("DeskTop"), WoodLight, t);
            var legs = new MeshBuilder();
            foreach (var x in new[] { -w / 2 + 0.06f, w / 2 - 0.06f })
                legs.Box(new Vector3(x, 0.35f, 0), new Vector3(0.05f, 0.70f, d - 0.1f));
            legs.Box(new Vector3(0, 0.55f, d / 2 - 0.04f), new Vector3(w - 0.1f, 0.25f, 0.03f)); // 前板
            Palette.CreateMeshObject("Legs", legs.Build("DeskLegs"), Palette.Metal, t);
            var chair = new MeshBuilder();
            foreach (var x in new[] { -0.4f, 0.4f })
            {
                chair.Box(new Vector3(x, 0.44f, -0.55f), new Vector3(0.42f, 0.05f, 0.4f));   // 座面
                chair.Box(new Vector3(x, 0.72f, -0.74f), new Vector3(0.42f, 0.45f, 0.04f));  // 背もたれ
                chair.Box(new Vector3(x, 0.22f, -0.55f), new Vector3(0.05f, 0.44f, 0.05f));  // 脚
            }
            Palette.CreateMeshObject("Chairs", chair.Build("Chairs"), Fabric, t);
            var c = t.gameObject.AddComponent<BoxCollider>();
            c.center = new Vector3(0f, 0.45f, -0.2f);
            c.size = new Vector3(w, 0.9f, d + 0.6f);
        }

        /// <summary>本棚：枠と4段の棚、背の高さ・色の違う本（並びは seed から決まる：毎回同じ）。背板は +z 側。</summary>
        public static void Shelf(Transform t, int seed)
        {
            var w = ShelfSize.x;
            var d = ShelfSize.y;
            const float h = 2.0f;
            var frame = new MeshBuilder();
            frame.Box(new Vector3(0, h / 2, d / 2 - 0.02f), new Vector3(w, h, 0.04f));
            frame.Box(new Vector3(-w / 2 + 0.025f, h / 2, 0), new Vector3(0.05f, h, d));
            frame.Box(new Vector3(w / 2 - 0.025f, h / 2, 0), new Vector3(0.05f, h, d));
            for (var i = 0; i <= 4; i++) frame.Box(new Vector3(0, 0.03f + i * 0.48f, 0), new Vector3(w, 0.04f, d));
            Palette.CreateMeshObject("Frame", frame.Build("ShelfFrame"), Wood, t);

            var books = new Dictionary<int, MeshBuilder>();
            var state = (uint)(seed * 2654435761u + 12345u);
            uint Next() { state ^= state << 13; state ^= state >> 17; state ^= state << 5; return state; }
            for (var shelf = 0; shelf < 4; shelf++)
            {
                var x = -w / 2 + 0.08f;
                while (x < w / 2 - 0.12f)
                {
                    var thick = 0.05f + (Next() % 5) * 0.012f;
                    var height = 0.28f + (Next() % 6) * 0.025f;
                    if ((Next() % 7) == 0) { x += 0.08f; continue; }
                    var color = (int)(Next() % (uint)BookColors.Length);
                    if (!books.TryGetValue(color, out var b)) books[color] = b = new MeshBuilder();
                    b.Box(new Vector3(x + thick / 2, 0.05f + shelf * 0.48f + height / 2, 0.02f), new Vector3(thick, height, d * 0.7f));
                    x += thick + 0.005f;
                }
            }
            foreach (var kv in books)
                Palette.CreateMeshObject("Books", kv.Value.Build("Books"), BookColors[kv.Key], t);
            Collider(t, ShelfSize, h);
        }

        /// <summary>黒板（壁に掛ける。板の面は -z を向く）。上に部屋の名前、下に正しい式だけを書く。</summary>
        public static void Blackboard(Transform t, float width, string title, string formula, Color accent)
        {
            var frame = new MeshBuilder();
            frame.Box(new Vector3(0, 3.0f, 0.03f), new Vector3(width + 0.16f, 1.96f, 0.05f));
            frame.Box(new Vector3(0, 1.98f, -0.07f), new Vector3(width * 0.9f, 0.04f, 0.12f)); // チョーク受け
            Palette.CreateMeshObject("Frame", frame.Build("BlackboardFrame"), WoodDark, t);
            var board = new MeshBuilder();
            board.Box(new Vector3(0, 3.0f, 0f), new Vector3(width, 1.8f, 0.02f));
            Palette.CreateMeshObject("Board", board.Build("Blackboard"), Chalkboard, t, 0.05f);
            var chalk = new MeshBuilder();
            chalk.Box(new Vector3(-0.5f, 2.02f, -0.08f), new Vector3(0.1f, 0.025f, 0.025f));
            chalk.Box(new Vector3(-0.3f, 2.02f, -0.08f), new Vector3(0.1f, 0.025f, 0.025f));
            Palette.CreateMeshObject("Chalk", chalk.Build("Chalk"), Color.white, t);
            var heading = Fonts.CreateWorldText("Title", title, t, new Vector3(0, 3.55f, -0.03f), 0.09f, accent);
            heading.transform.localRotation = Quaternion.identity;
            if (!string.IsNullOrEmpty(formula))
            {
                var text = Fonts.CreateWorldText("Formula", formula, t, new Vector3(0, 2.7f, -0.03f), 0.07f, new Color(0.95f, 0.96f, 0.92f));
                text.transform.localRotation = Quaternion.identity;
                text.rectTransform.sizeDelta = new Vector2(width - 0.4f, 1.0f);
                text.enableAutoSizing = true;
                text.fontSizeMax = text.fontSize;
                text.fontSizeMin = 0.5f;
                text.alignment = TMPro.TextAlignmentOptions.Center;
            }
        }

        /// <summary>観葉植物：鉢と、大きさの違う葉の塊。</summary>
        public static void Plant(Transform t, float scale = 1f)
        {
            var pot = new MeshBuilder();
            pot.Prism(Vector3.zero, 0.24f * scale, 0.30f * scale, 0.45f * scale, 8);
            Palette.CreateMeshObject("Pot", pot.Build("Pot"), Pot, t);
            var soil = new MeshBuilder();
            soil.Prism(new Vector3(0, 0.44f * scale, 0), 0.27f * scale, 0.27f * scale, 0.02f, 8);
            Palette.CreateMeshObject("Soil", soil.Build("Soil"), WoodDark, t);
            var leaves = new MeshBuilder();
            leaves.Sphere(new Vector3(0, 0.85f, 0) * scale, 0.34f * scale, 3, 7);
            leaves.Sphere(new Vector3(0.16f, 1.12f, 0.05f) * scale, 0.24f * scale, 3, 6);
            leaves.Sphere(new Vector3(-0.14f, 1.05f, -0.08f) * scale, 0.22f * scale, 3, 6);
            Palette.CreateMeshObject("Leaves", leaves.Build("Leaves"), Leaf, t);
            var leaves2 = new MeshBuilder();
            leaves2.Sphere(new Vector3(0.05f, 1.3f, -0.02f) * scale, 0.17f * scale, 3, 6);
            Palette.CreateMeshObject("LeavesTop", leaves2.Build("LeavesTop"), LeafDark, t);
            Collider(t, PlantSize * scale, 1.2f * scale);
        }

        /// <summary>ロビーの長椅子（座る側は -z）。</summary>
        public static void Bench(Transform t)
        {
            var b = new MeshBuilder();
            b.Box(new Vector3(0, 0.45f, 0), new Vector3(BenchSize.x, 0.08f, BenchSize.y));
            b.Box(new Vector3(0, 0.72f, 0.27f), new Vector3(BenchSize.x, 0.45f, 0.06f));
            Palette.CreateMeshObject("Seat", b.Build("Bench"), WoodLight, t);
            var legs = new MeshBuilder();
            foreach (var x in new[] { -0.85f, 0.85f }) legs.Box(new Vector3(x, 0.21f, 0), new Vector3(0.08f, 0.42f, 0.5f));
            Palette.CreateMeshObject("Legs", legs.Build("BenchLegs"), Palette.Metal, t);
            Collider(t, BenchSize, 0.8f);
        }

        /// <summary>モニターの付いた机。画面は accent の色でほのかに光る。</summary>
        public static void MonitorDesk(Transform t, Color accent)
        {
            const float w = 1.6f, d = 0.8f;
            var top = new MeshBuilder();
            top.Box(new Vector3(0, 0.74f, 0), new Vector3(w, 0.05f, d));
            Palette.CreateMeshObject("Top", top.Build("DeskTop"), DeskTop, t);
            var legs = new MeshBuilder();
            foreach (var x in new[] { -w / 2 + 0.06f, w / 2 - 0.06f })
                foreach (var z in new[] { -d / 2 + 0.06f, d / 2 - 0.06f })
                    legs.Box(new Vector3(x, 0.36f, z), new Vector3(0.05f, 0.72f, 0.05f));
            Palette.CreateMeshObject("Legs", legs.Build("DeskLegs"), Palette.Metal, t);
            var monitor = new MeshBuilder();
            monitor.Box(new Vector3(0, 0.80f, 0.22f), new Vector3(0.22f, 0.04f, 0.16f));
            monitor.Box(new Vector3(0, 0.92f, 0.24f), new Vector3(0.05f, 0.22f, 0.04f));
            monitor.Box(new Vector3(0, 1.12f, 0.22f), new Vector3(0.78f, 0.46f, 0.04f));
            Palette.CreateMeshObject("Monitor", monitor.Build("Monitor"), Palette.Trim, t);
            var screen = new MeshBuilder();
            screen.Box(new Vector3(0, 1.12f, 0.195f), new Vector3(0.70f, 0.38f, 0.01f));
            Palette.CreateMeshObject("Screen", screen.Build("Screen"), Color.Lerp(Screen, accent, 0.45f), t, 0.9f);
            Collider(t, new Vector2(w, d), 0.9f);
        }

        /// <summary>屋外の木（幹と葉の塊）。屋外へは出られないので当たり判定なし。</summary>
        public static void Tree(Transform t, int seed)
        {
            var s = 0.8f + (seed * 37 % 5) * 0.12f;
            var trunk = new MeshBuilder();
            trunk.Prism(Vector3.zero, 0.22f * s, 0.16f * s, 2.2f * s, 7);
            Palette.CreateMeshObject("Trunk", trunk.Build("Trunk"), WoodDark, t);
            var leaves = new MeshBuilder();
            leaves.Sphere(new Vector3(0, 3.0f, 0) * s, 1.3f * s, 4, 8);
            leaves.Sphere(new Vector3(0.6f, 3.6f, 0.2f) * s, 0.9f * s, 3, 7);
            leaves.Sphere(new Vector3(-0.5f, 3.4f, -0.4f) * s, 0.85f * s, 3, 7);
            Palette.CreateMeshObject("Leaves", leaves.Build("TreeLeaves"), seed % 2 == 0 ? Leaf : LeafDark, t);
        }
    }
}
