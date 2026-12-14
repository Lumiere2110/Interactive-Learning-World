using System.Collections.Generic;
using ILW.Learning.Core;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using UnityEngine;

namespace ILW.World
{
    /// <summary>
    /// 家具・小物の形をコードで作る（S8）。外部のモデルは使わず、箱と角柱を組み合わせたロープリ。
    /// 置き場所は <see cref="FacilityProps"/> が決める。床に置くものには当たり判定を付ける（通り抜けない）。
    /// </summary>
    public static class FacilityPropBuilder
    {
        private static readonly Color Wood = new Color(0.62f, 0.47f, 0.33f);
        private static readonly Color WoodDark = new Color(0.45f, 0.33f, 0.23f);
        private static readonly Color Desk = new Color(0.86f, 0.88f, 0.90f);
        private static readonly Color Leaf = new Color(0.30f, 0.62f, 0.36f);
        private static readonly Color LeafDark = new Color(0.20f, 0.48f, 0.28f);
        private static readonly Color Pot = new Color(0.80f, 0.52f, 0.38f);
        private static readonly Color Screen = new Color(0.08f, 0.12f, 0.18f);
        private static readonly Color Board = new Color(0.97f, 0.98f, 0.99f);
        private static readonly Color Ink = new Color(0.10f, 0.20f, 0.45f);
        private static readonly Color ConeOrange = new Color(0.98f, 0.50f, 0.15f);

        private static readonly Color[] BookColors =
        {
            new Color(0.75f, 0.25f, 0.25f), new Color(0.25f, 0.45f, 0.75f), new Color(0.30f, 0.62f, 0.40f),
            new Color(0.85f, 0.70f, 0.25f), new Color(0.55f, 0.35f, 0.65f), new Color(0.90f, 0.90f, 0.88f),
        };

        public static GameObject Build(Transform parent, ICollection<Subject> subjectsWithLessons)
        {
            var root = new GameObject("Props");
            root.transform.SetParent(parent, false);
            var index = 0;
            foreach (var spot in FacilityProps.Spots(subjectsWithLessons))
            {
                var t = new GameObject(spot.Kind + "_" + index++).transform;
                t.SetParent(root.transform, false);
                t.localPosition = spot.Position;
                t.localRotation = Quaternion.Euler(0f, spot.Yaw, 0f);
                switch (spot.Kind)
                {
                    case PropKind.Desk: BuildDesk(t, spot); break;
                    case PropKind.Shelf: BuildShelf(t, index); break;
                    case PropKind.Whiteboard: BuildWhiteboard(t, spot); break;
                    case PropKind.Plant: BuildPlant(t); break;
                    case PropKind.Crate: BuildCrate(t); break;
                    case PropKind.Cone: BuildCone(t); break;
                }
                if (spot.OnFloor) AddCollider(t, spot);
            }
            return root;
        }

        private static void AddCollider(Transform t, PropSpot spot)
        {
            var height = spot.Kind == PropKind.Shelf ? 2.0f : spot.Kind == PropKind.Cone ? 0.6f : 0.9f;
            var c = t.gameObject.AddComponent<BoxCollider>();
            c.center = new Vector3(0f, height / 2f, 0f);
            c.size = new Vector3(spot.Footprint.x, height, spot.Footprint.y);
        }

        private static Color SubjectColor(PropSpot spot) =>
            spot.Subject.HasValue ? FacilityBuilder.SubjectColor(spot.Subject.Value) : Palette.Mathematics;

        // 机：天板・脚・モニター（画面は分野の色でほのかに光る）・キーボード
        private static void BuildDesk(Transform t, PropSpot spot)
        {
            var w = FacilityProps.DeskSize.x;
            var d = FacilityProps.DeskSize.y;
            var top = new MeshBuilder();
            top.Box(new Vector3(0, 0.74f, 0), new Vector3(w, 0.05f, d));
            Palette.CreateMeshObject("Top", top.Build("DeskTop"), Desk, t);
            var legs = new MeshBuilder();
            foreach (var x in new[] { -w / 2 + 0.06f, w / 2 - 0.06f })
                foreach (var z in new[] { -d / 2 + 0.06f, d / 2 - 0.06f })
                    legs.Box(new Vector3(x, 0.36f, z), new Vector3(0.05f, 0.72f, 0.05f));
            Palette.CreateMeshObject("Legs", legs.Build("DeskLegs"), Palette.Metal, t);

            var monitor = new MeshBuilder();
            monitor.Box(new Vector3(0, 0.80f, 0.22f), new Vector3(0.22f, 0.04f, 0.16f));   // 台
            monitor.Box(new Vector3(0, 0.92f, 0.24f), new Vector3(0.05f, 0.22f, 0.04f));   // 首
            monitor.Box(new Vector3(0, 1.12f, 0.22f), new Vector3(0.78f, 0.46f, 0.04f));   // 枠
            Palette.CreateMeshObject("Monitor", monitor.Build("Monitor"), Palette.Trim, t);
            var screen = new MeshBuilder();
            screen.Box(new Vector3(0, 1.12f, 0.195f), new Vector3(0.70f, 0.38f, 0.01f));
            Palette.CreateMeshObject("Screen", screen.Build("Screen"), Color.Lerp(Screen, SubjectColor(spot), 0.45f), t, 0.9f);
            var keys = new MeshBuilder();
            keys.Box(new Vector3(0, 0.775f, -0.12f), new Vector3(0.5f, 0.02f, 0.16f));
            Palette.CreateMeshObject("Keyboard", keys.Build("Keyboard"), Palette.Pants, t);
        }

        // 本棚：枠と4段の棚、背の高さ・色の違う本（並びは置き場所の番号から決まる：毎回同じ）
        private static void BuildShelf(Transform t, int seed)
        {
            var w = FacilityProps.ShelfSize.x;
            var d = FacilityProps.ShelfSize.y;
            const float h = 2.0f;
            var frame = new MeshBuilder();
            frame.Box(new Vector3(0, h / 2, d / 2 - 0.02f), new Vector3(w, h, 0.04f));        // 背板（壁側）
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
                    if ((Next() % 7) == 0) { x += 0.08f; continue; } // ところどころ隙間
                    var color = (int)(Next() % (uint)BookColors.Length);
                    if (!books.TryGetValue(color, out var b)) books[color] = b = new MeshBuilder();
                    b.Box(new Vector3(x + thick / 2, 0.05f + shelf * 0.48f + height / 2, 0.02f), new Vector3(thick, height, d * 0.7f));
                    x += thick + 0.005f;
                }
            }
            foreach (var kv in books)
                Palette.CreateMeshObject("Books", kv.Value.Build("Books"), BookColors[kv.Key], t);
        }

        // ホワイトボード：白い板と枠、マーカー受け、分野の式（正しい式だけを書く）
        private static void BuildWhiteboard(Transform t, PropSpot spot)
        {
            var w = FacilityProps.WhiteboardSize.x;
            var frame = new MeshBuilder();
            frame.Box(new Vector3(0, 1.75f, 0.01f), new Vector3(w + 0.1f, 1.4f, 0.05f));
            frame.Box(new Vector3(0, 1.03f, -0.06f), new Vector3(w * 0.8f, 0.04f, 0.1f)); // マーカー受け
            Palette.CreateMeshObject("Frame", frame.Build("WhiteboardFrame"), Palette.Metal, t);
            var board = new MeshBuilder();
            board.Box(new Vector3(0, 1.75f, -0.02f), new Vector3(w, 1.3f, 0.02f));
            Palette.CreateMeshObject("Board", board.Build("WhiteboardBoard"), Board, t, 0.15f);
            var markers = new MeshBuilder();
            markers.Box(new Vector3(-0.4f, 1.07f, -0.07f), new Vector3(0.14f, 0.03f, 0.03f));
            markers.Box(new Vector3(-0.15f, 1.07f, -0.07f), new Vector3(0.14f, 0.03f, 0.03f));
            Palette.CreateMeshObject("Markers", markers.Build("Markers"), SubjectColor(spot), t);
            if (spot.Subject.HasValue)
            {
                var text = Fonts.CreateWorldText("Formula", FacilityProps.WhiteboardText(spot.Subject.Value), t,
                    new Vector3(0, 1.8f, -0.04f), 0.07f, Ink);
                text.transform.localRotation = Quaternion.identity;
                // 板からはみ出さないよう、板の内側の大きさに合わせて文字を小さくする
                text.rectTransform.sizeDelta = new Vector2(w - 0.3f, 1.1f);
                text.enableAutoSizing = true;
                text.fontSizeMax = text.fontSize;
                text.fontSizeMin = 0.5f;
                text.alignment = TMPro.TextAlignmentOptions.Center;
            }
        }

        // 観葉植物：鉢と、大きさの違う葉の塊
        private static void BuildPlant(Transform t)
        {
            var pot = new MeshBuilder();
            pot.Prism(Vector3.zero, 0.24f, 0.30f, 0.45f, 8);
            Palette.CreateMeshObject("Pot", pot.Build("Pot"), Pot, t);
            var soil = new MeshBuilder();
            soil.Prism(new Vector3(0, 0.44f, 0), 0.27f, 0.27f, 0.02f, 8);
            Palette.CreateMeshObject("Soil", soil.Build("Soil"), WoodDark, t);
            var leaves = new MeshBuilder();
            leaves.Sphere(new Vector3(0, 0.85f, 0), 0.34f, 3, 7);
            leaves.Sphere(new Vector3(0.16f, 1.12f, 0.05f), 0.24f, 3, 6);
            leaves.Sphere(new Vector3(-0.14f, 1.05f, -0.08f), 0.22f, 3, 6);
            Palette.CreateMeshObject("Leaves", leaves.Build("Leaves"), Leaf, t);
            var leaves2 = new MeshBuilder();
            leaves2.Sphere(new Vector3(0.05f, 1.3f, -0.02f), 0.17f, 3, 6);
            Palette.CreateMeshObject("LeavesTop", leaves2.Build("LeavesTop"), LeafDark, t);
        }

        // 木箱：箱と縁の補強
        private static void BuildCrate(Transform t)
        {
            var s = FacilityProps.CrateSize.x;
            var box = new MeshBuilder();
            box.Box(new Vector3(0, s / 2, 0), new Vector3(s, s, s));
            Palette.CreateMeshObject("Box", box.Build("Crate"), Wood, t);
            var edges = new MeshBuilder();
            const float e = 0.06f;
            foreach (var y in new[] { e / 2, s - e / 2 })
            {
                edges.Box(new Vector3(0, y, -s / 2 - 0.005f), new Vector3(s + 0.01f, e, 0.02f));
                edges.Box(new Vector3(0, y, s / 2 + 0.005f), new Vector3(s + 0.01f, e, 0.02f));
                edges.Box(new Vector3(-s / 2 - 0.005f, y, 0), new Vector3(0.02f, e, s + 0.01f));
                edges.Box(new Vector3(s / 2 + 0.005f, y, 0), new Vector3(0.02f, e, s + 0.01f));
            }
            Palette.CreateMeshObject("Edges", edges.Build("CrateEdges"), WoodDark, t);
        }

        // 三角コーン：オレンジの円すいと白い帯、四角い台
        private static void BuildCone(Transform t)
        {
            var b = new MeshBuilder();
            b.Box(new Vector3(0, 0.02f, 0), new Vector3(0.38f, 0.04f, 0.38f));
            b.Prism(new Vector3(0, 0.04f, 0), 0.16f, 0.03f, 0.56f, 8);
            Palette.CreateMeshObject("Cone", b.Build("Cone"), ConeOrange, t);
            var stripe = new MeshBuilder();
            stripe.Prism(new Vector3(0, 0.30f, 0), 0.105f, 0.085f, 0.09f, 8);
            Palette.CreateMeshObject("Stripe", stripe.Build("ConeStripe"), Color.white, t, 0.3f);
        }
    }
}
