using System.Collections.Generic;
using ILW.Learning.Core;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace ILW.World
{
    /// <summary>
    /// 研究施設の建物をコードで組み立てる（床・壁・柱・天井の照明・区画の看板）。
    /// 配置は <see cref="FacilityLayout"/> に従う。
    /// </summary>
    public static class FacilityBuilder
    {
        public static GameObject Build(ICollection<Subject> subjectsWithLessons)
        {
            var root = new GameObject("Facility");
            var t = root.transform;
            var h = FacilityLayout.HallHalfSize;

            BuildFloor(t, h);
            BuildWalls(t, h);
            BuildCeiling(t, h);
            BuildLights(t, h);

            foreach (var subject in FacilityLayout.Subjects)
                BuildZone(t, subject, subjectsWithLessons.Contains(subject));

            BuildEntrance(t);
            FacilityPropBuilder.Build(t, subjectsWithLessons);
            return root;
        }

        private static void BuildFloor(Transform parent, float h)
        {
            // 2m 四方のタイルを2色で市松にする（距離感がつかみやすい）
            var light = new MeshBuilder();
            var dark = new MeshBuilder();
            for (var x = -h; x < h; x += 2f)
                for (var z = -h; z < h; z += 2f)
                {
                    var b = (Mathf.RoundToInt((x + z) / 2f) & 1) == 0 ? light : dark;
                    b.Quad(new Vector3(x, 0, z), new Vector3(x, 0, z + 2f), new Vector3(x + 2f, 0, z + 2f), new Vector3(x + 2f, 0, z));
                }
            Palette.CreateMeshObject("FloorA", light.Build("FloorA"), Palette.Floor, parent);
            Palette.CreateMeshObject("FloorB", dark.Build("FloorB"), Palette.FloorAccent, parent);
            var col = new GameObject("FloorCollider");
            col.transform.SetParent(parent, false);
            var box = col.AddComponent<BoxCollider>();
            box.center = new Vector3(0, -0.5f, 0);
            box.size = new Vector3(h * 2f, 1f, h * 2f);
        }

        private static void BuildWalls(Transform parent, float h)
        {
            var H = FacilityLayout.WallHeight;
            const float thick = 0.4f;
            Wall(parent, "WallN", new Vector3(0, H / 2, h + thick / 2), new Vector3(h * 2 + thick * 2, H, thick));
            Wall(parent, "WallS", new Vector3(0, H / 2, -h - thick / 2), new Vector3(h * 2 + thick * 2, H, thick));
            Wall(parent, "WallE", new Vector3(h + thick / 2, H / 2, 0), new Vector3(thick, H, h * 2));
            Wall(parent, "WallW", new Vector3(-h - thick / 2, H / 2, 0), new Vector3(thick, H, h * 2));

            // 腰の高さの帯と柱（単調にならないように）
            var trim = new MeshBuilder();
            trim.Box(new Vector3(0, 1.0f, h - 0.03f), new Vector3(h * 2, 0.12f, 0.06f));
            trim.Box(new Vector3(0, 1.0f, -h + 0.03f), new Vector3(h * 2, 0.12f, 0.06f));
            trim.Box(new Vector3(h - 0.03f, 1.0f, 0), new Vector3(0.06f, 0.12f, h * 2));
            trim.Box(new Vector3(-h + 0.03f, 1.0f, 0), new Vector3(0.06f, 0.12f, h * 2));
            Palette.CreateMeshObject("WallTrim", trim.Build("WallTrim"), Palette.Trim, parent);

            var pillars = new MeshBuilder();
            for (var i = -2; i <= 2; i++)
            {
                var p = i * (h / 2.5f);
                pillars.Prism(new Vector3(p, 0, h - 0.35f), 0.35f, 0.3f, H, 6);
                pillars.Prism(new Vector3(p, 0, -h + 0.35f), 0.35f, 0.3f, H, 6);
                pillars.Prism(new Vector3(h - 0.35f, 0, p), 0.35f, 0.3f, H, 6);
                pillars.Prism(new Vector3(-h + 0.35f, 0, p), 0.35f, 0.3f, H, 6);
            }
            Palette.CreateMeshObject("Pillars", pillars.Build("Pillars"), Palette.Metal, parent);
        }

        private static void Wall(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var b = new MeshBuilder();
            b.Box(center, size);
            var go = Palette.CreateMeshObject(name, b.Build(name), Palette.Wall, parent);
            var col = go.AddComponent<BoxCollider>();
            col.center = center;
            col.size = size;
        }

        private static void BuildCeiling(Transform parent, float h)
        {
            var H = FacilityLayout.WallHeight;
            var b = new MeshBuilder();
            // 下から見える向き（下向きの面）
            b.Quad(new Vector3(-h, H, -h), new Vector3(h, H, -h), new Vector3(h, H, h), new Vector3(-h, H, h));
            var ceiling = Palette.CreateMeshObject("Ceiling", b.Build("Ceiling"), Palette.Wall, parent);
            ceiling.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // 光るパネル
            var panels = new MeshBuilder();
            for (var x = -10f; x <= 10f; x += 5f)
                for (var z = -10f; z <= 10f; z += 5f)
                    panels.Box(new Vector3(x, H - 0.03f, z), new Vector3(2.2f, 0.05f, 0.7f));
            var p = Palette.CreateMeshObject("LightPanels", panels.Build("LightPanels"), Color.white, parent, 1.6f);
            p.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void BuildLights(Transform parent, float h)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.66f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.52f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.33f, 0.36f);

            // 天井の照明を表す、影を落とす主光源（天井は影を落とさない設定）
            var sun = new GameObject("KeyLight").AddComponent<Light>();
            sun.transform.SetParent(parent, false);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(62f, -35f, 0f);
            sun.intensity = 0.65f;
            sun.color = new Color(1f, 0.97f, 0.92f);
            sun.shadows = LightShadows.Soft;

            for (var x = -1; x <= 1; x += 2)
                for (var z = -1; z <= 1; z += 2)
                {
                    var l = new GameObject("FillLight").AddComponent<Light>();
                    l.transform.SetParent(parent, false);
                    l.transform.localPosition = new Vector3(x * h / 2f, FacilityLayout.WallHeight - 0.6f, z * h / 2f);
                    l.type = LightType.Point;
                    l.range = 16f;
                    l.intensity = 0.3f;
                    l.shadows = LightShadows.None;
                }
        }

        private static void BuildZone(Transform parent, Subject subject, bool hasLessons)
        {
            var color = SubjectColor(subject);
            var center = FacilityLayout.ZoneCenter(subject);
            var s = FacilityLayout.ZoneSize / 2f;

            // 区画の床の縁取り（分野の色）
            var border = new MeshBuilder();
            const float w = 0.18f;
            border.Box(center + new Vector3(0, 0.01f, s), new Vector3(s * 2, 0.02f, w));
            border.Box(center + new Vector3(0, 0.01f, -s), new Vector3(s * 2, 0.02f, w));
            border.Box(center + new Vector3(s, 0.01f, 0), new Vector3(w, 0.02f, s * 2));
            border.Box(center + new Vector3(-s, 0.01f, 0), new Vector3(w, 0.02f, s * 2));
            Palette.CreateMeshObject("ZoneBorder_" + subject, border.Build("ZoneBorder"), color, parent, 0.6f);

            // 吊り看板
            var sign = new GameObject("ZoneSign_" + subject).transform;
            sign.SetParent(parent, false);
            sign.localPosition = center + new Vector3(0, 4.2f, -s + 0.5f);
            var board = new MeshBuilder();
            board.Box(Vector3.zero, new Vector3(3.6f, 1.3f, 0.1f));
            Palette.CreateMeshObject("Board", board.Build("Board"), Palette.Trim, sign);
            var stripe = new MeshBuilder();
            stripe.Box(new Vector3(0, -0.6f, -0.06f), new Vector3(3.6f, 0.1f, 0.02f));
            Palette.CreateMeshObject("Stripe", stripe.Build("Stripe"), color, sign, 1.2f);
            var label = FacilityLayout.SubjectLabel(subject) + (hasLessons ? "" : "\n（教材準備中）");
            var text = Fonts.CreateWorldText("Label", label, sign, new Vector3(0, 0.05f, -0.07f), 0.06f, Color.white);
            text.transform.localRotation = Quaternion.identity;
            // TextMesh は表から見て正しく読める向き：-z 側から見る（入口側から見上げる）
        }

        private static void BuildEntrance(Transform parent)
        {
            // スタート地点の目印（円形の台）と案内板
            var pad = new MeshBuilder();
            pad.Prism(FacilityLayout.SpawnPosition, 1.4f, 1.3f, 0.06f, 12);
            Palette.CreateMeshObject("SpawnPad", pad.Build("SpawnPad"), Palette.Metal, parent);
            var ring = new MeshBuilder();
            ring.Prism(FacilityLayout.SpawnPosition + Vector3.up * 0.06f, 1.15f, 1.15f, 0.015f, 12);
            Palette.CreateMeshObject("SpawnRing", ring.Build("SpawnRing"), Palette.Mathematics, parent, 0.8f);

            var sign = new GameObject("WelcomeSign").transform;
            sign.SetParent(parent, false);
            sign.localPosition = new Vector3(0, 3.2f, -FacilityLayout.HallHalfSize + 0.25f);
            sign.localRotation = Quaternion.Euler(0, 180f, 0);
            Fonts.CreateWorldText("Text", "Interactive Learning World\n研究施設へようこそ", sign, Vector3.zero, 0.07f, Palette.Trim);
        }

        public static Color SubjectColor(Subject subject)
        {
            switch (subject)
            {
                case Subject.Mathematics: return Palette.Mathematics;
                case Subject.Physics: return Palette.Physics;
                case Subject.Information: return Palette.Information;
                default: return Palette.Engineering;
            }
        }
    }
}
