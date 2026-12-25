using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Campus;
using ILW.Learning.Core;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace ILW.World
{
    /// <summary>組み立てたキャンパス（ドアと端末を持つ）。</summary>
    public sealed class CampusWorld : MonoBehaviour
    {
        public CampusPlan Plan { get; internal set; }
        public IReadOnlyList<CampusDoor> Doors { get; internal set; }
        public IReadOnlyList<RoomTerminal> Terminals { get; internal set; }
        /// <summary>ALGORITHM LAB への連絡通路のドア（情報棟が無ければ null）。</summary>
        public Player.Interactable LabGate { get; internal set; }
        /// <summary>電磁気学研究棟への連絡通路のドア（物理棟が無ければロビーの北の壁、あれば物理棟の突き当たり）。</summary>
        public Player.Interactable EMGate { get; internal set; }

        public RoomTerminal TerminalOf(CampusRoom room) => Terminals.Single(t => t.Room == room);
        public CampusDoor DoorOf(CampusRoom room) => Doors.Single(d => d.Room == room);
    }

    /// <summary>
    /// 大学のキャンパスをコードで組み立てる（ロビー・棟の廊下・部屋・屋外）。配置は <see cref="CampusLayout"/> に従う。
    /// 壁・床・家具には当たり判定を付ける。屋外には出られない（出口はガラス戸で閉じている）。
    /// </summary>
    public static class CampusBuilder
    {
        public const float WallThickness = 0.3f;
        private const float RoofThickness = 0.3f;
        public const float DoorHeight = 2.45f;
        public const float ExitHeight = 3.2f;

        private static readonly Color LobbyFloorA = new Color(0.70f, 0.70f, 0.68f);
        private static readonly Color LobbyFloorB = new Color(0.56f, 0.58f, 0.61f);
        private static readonly Color CorridorFloor = new Color(0.72f, 0.74f, 0.76f);
        private static readonly Color RoomFloorA = new Color(0.70f, 0.56f, 0.40f);
        private static readonly Color RoomFloorB = new Color(0.64f, 0.50f, 0.36f);
        private static readonly Color Outer = new Color(0.86f, 0.82f, 0.74f);   // 外壁（れんが色に近い明るい色）
        private static readonly Color RoofColor = new Color(0.36f, 0.40f, 0.46f);
        private static readonly Color Grass = new Color(0.46f, 0.66f, 0.38f);
        private static readonly Color Paving = new Color(0.74f, 0.72f, 0.68f);
        internal static readonly Color Glass = new Color(0.62f, 0.80f, 0.92f);
        internal static readonly Color ExitGreen = new Color(0.20f, 0.72f, 0.40f);

        public static CampusWorld Build(CampusPlan plan)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            var root = new GameObject("Campus");
            var world = root.AddComponent<CampusWorld>();
            world.Plan = plan;
            var t = root.transform;

            BuildLights(t);
            BuildExterior(t, plan);
            BuildLobby(t, plan);
            var doors = new List<CampusDoor>();
            var terminals = new List<RoomTerminal>();
            foreach (var wing in plan.Wings)
                BuildWing(t, plan, wing, doors, terminals, world);
            if (plan.EMGateOnLobby)
                world.EMGate = BuildEMGate(t, V(plan.EMGate), YawOf(V(plan.EMGateOutward)));
            world.Doors = doors;
            world.Terminals = terminals;
            return world;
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

        /// <summary>
        /// 部屋の黒板に書く式。飾りでも正しいことだけを書く（指示書：正確性が最優先）。
        /// </summary>
        public static string BlackboardFormula(Subject subject, string unit = null)
        {
            switch (unit)
            {
                case "論理と写像": return "対偶は元の命題と同じ\n(P ⇒ Q) ≡ (¬Q ⇒ ¬P)";
                case "整数": return "互除法\ngcd(a, b) = gcd(b, a mod b)";
                case "確率": return "ベイズの定理\nP(A|B) = P(B|A) P(A) / P(B)";
                case "グラフ理論": return "握手補題\n次数の合計 = 2 × 辺の数";
                case "情報と符号": return "平均の情報量\nH = −Σ p log<sub>2</sub> p";
                case "オートマトン": return "a と b を同じ数だけ並べる文法\nS → aSb | ab";
                case "交流": return "直列回路のインピーダンス\nZ<sup>2</sup> = R<sup>2</sup> + (X<sub>L</sub> − X<sub>C</sub>)<sup>2</sup>";
                case "ネットワーク": return "あて先に最もくわしく\n一致する経路を選ぶ";
                case "情報セキュリティ": return "機密性・完全性・可用性\nリスク = 起きやすさ × 影響";
                case "暗号": return "ケルクホフスの原理\n秘密にするのは鍵だけ";
                case "安全な設計": return "多層防御\n必要なものだけを許す";
                case "微分": return "f'(a) = lim (f(a + h) − f(a)) / h";
                case "積分": return "∫ f(x) dx = F(b) − F(a)";
                case "多変数": return "∇f = (∂f/∂x, ∂f/∂y)";
                case "半導体": return "ショックレーの式\nI = I<sub>S</sub>(e<sup>V/(nV<sub>T</sub>)</sup> − 1)";
                case "論理回路": return "ド・モルガンの法則\n¬(A · B) = ¬A + ¬B";
                case "数え上げ": return "パスカルの恒等式\nC(n, r) = C(n−1, r−1) + C(n−1, r)";
            }
            switch (subject)
            {
                case Subject.Mathematics: return "R ⊆ A × A\naRb ∧ bRc ⇒ aRc";
                case Subject.Physics: return "運動方程式\nF = ma";
                case Subject.Information: return "最短距離 d について\nd(v) ≤ d(u) + w(u, v)";
                case Subject.Engineering: return "オームの法則\nV = RI";
                default: throw new ArgumentOutOfRangeException(nameof(subject), subject, null);
            }
        }

        public static Vector3 V(Vec2 p, float y = 0f) => new Vector3(p.X, y, p.Z);
        private static Vector3 V(Direction d) => V(Directions.Unit(d));

        /// <summary>水平の向き dir を向く y 軸の角度（度）。</summary>
        public static float YawOf(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

        // ------------------------------------------------------------ 共通の部品

        internal static void Floor(Transform parent, string name, Box2 box, Color a, Color b, float tile)
        {
            var ma = new MeshBuilder();
            var mb = new MeshBuilder();
            for (var x = box.MinX; x < box.MaxX - 1e-3f; x += tile)
                for (var z = box.MinZ; z < box.MaxZ - 1e-3f; z += tile)
                {
                    var x1 = Mathf.Min(x + tile, box.MaxX);
                    var z1 = Mathf.Min(z + tile, box.MaxZ);
                    var target = (Mathf.RoundToInt((x - box.MinX) / tile + (z - box.MinZ) / tile) & 1) == 0 ? ma : mb;
                    target.Quad(new Vector3(x, 0, z), new Vector3(x, 0, z1), new Vector3(x1, 0, z1), new Vector3(x1, 0, z));
                }
            Palette.CreateMeshObject(name + "A", ma.Build(name + "A"), a, parent);
            if (mb.VertexCount > 0) Palette.CreateMeshObject(name + "B", mb.Build(name + "B"), b, parent);
            var col = new GameObject(name + "Collider");
            col.transform.SetParent(parent, false);
            var box3 = col.AddComponent<BoxCollider>();
            box3.center = new Vector3(box.Center.X, -0.5f, box.Center.Z);
            box3.size = new Vector3(box.Width + WallThickness, 1f, box.Depth + WallThickness);
        }

        /// <summary>屋根（天井を兼ねる厚い板）。影は落とさない（中を暗くしない）。</summary>
        internal static Renderer Roof(Transform parent, string name, Box2 box, float height)
        {
            var b = new MeshBuilder();
            var c = box.Center;
            b.Box(new Vector3(c.X, height + RoofThickness / 2f, c.Z), new Vector3(box.Width + WallThickness, RoofThickness, box.Depth + WallThickness));
            var go = Palette.CreateMeshObject(name, b.Build(name), RoofColor, parent);
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            return r;
        }

        /// <summary>壁の穴（at：壁の始点からの距離、width：幅、height：穴の高さ）。</summary>
        internal readonly struct Gap
        {
            public Gap(float at, float width, float height) { At = at; Width = width; Height = height; }
            public float At { get; }
            public float Width { get; }
            public float Height { get; }
        }

        /// <summary>
        /// from から to まで（軸に沿った）まっすぐな壁。穴の上はまぐさ（横の板）でふさぐ。
        /// 当たり判定は穴のない部分だけ。壁は両端を厚みの半分だけ延ばし、角にすき間を作らない。
        /// </summary>
        internal static void WallLine(MeshBuilder mesh, Transform colliders, Vec2 from, Vec2 to, float height, IEnumerable<Gap> gaps = null)
        {
            var length = Vec2.Distance(from, to);
            if (length < 1e-3f) return;
            var dir = (to - from) * (1f / length);
            var ext = WallThickness / 2f;
            var cursor = -ext;
            void Solid(float a, float b, float y0, float y1, bool collide)
            {
                if (b - a < 1e-3f || y1 - y0 < 1e-3f) return;
                var mid = from + dir * ((a + b) / 2f);
                var along = b - a;
                var size = Mathf.Abs(dir.X) > 0.5f
                    ? new Vector3(along, y1 - y0, WallThickness)
                    : new Vector3(WallThickness, y1 - y0, along);
                var center = new Vector3(mid.X, (y0 + y1) / 2f, mid.Z);
                mesh.Box(center, size);
                if (!collide) return;
                var go = new GameObject("WallCollider");
                go.transform.SetParent(colliders, false);
                var c = go.AddComponent<BoxCollider>();
                c.center = center;
                c.size = size;
            }
            foreach (var g in (gaps ?? Enumerable.Empty<Gap>()).OrderBy(g => g.At))
            {
                var g0 = g.At - g.Width / 2f;
                var g1 = g.At + g.Width / 2f;
                Solid(cursor, g0, 0f, height, true);
                Solid(g0, g1, g.Height, height, false);
                cursor = g1;
            }
            Solid(cursor, length + ext, 0f, height, true);
        }

        internal static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        /// <summary>看板の文字。reader は看板から見て読む人のいる向き。</summary>
        internal static TMPro.TextMeshPro SignText(Transform parent, string name, string text, Vector3 position, Vector3 reader, float size, Color color)
        {
            var holder = Group(parent, name);
            holder.localPosition = position;
            holder.localRotation = Quaternion.LookRotation(-reader);
            return Fonts.CreateWorldText("Text", text, holder, Vector3.zero, size, color);
        }

        /// <summary>壁に付ける看板の板と文字。</summary>
        internal static void SignBoard(Transform parent, string name, string text, Vector3 position, Vector3 reader, Vector2 size, Color accent, float textSize)
        {
            var holder = Group(parent, name);
            holder.localPosition = position;
            holder.localRotation = Quaternion.LookRotation(-reader);
            var b = new MeshBuilder();
            b.Box(new Vector3(0, 0, 0.04f), new Vector3(size.x, size.y, 0.06f));
            Palette.CreateMeshObject("Board", b.Build("SignBoard"), Palette.Trim, holder);
            var stripe = new MeshBuilder();
            stripe.Box(new Vector3(0, -size.y / 2f + 0.04f, 0f), new Vector3(size.x, 0.06f, 0.02f));
            Palette.CreateMeshObject("Stripe", stripe.Build("SignStripe"), accent, holder, 1.2f);
            var tm = Fonts.CreateWorldText("Text", text, holder, new Vector3(0, 0.02f, -0.02f), textSize, Color.white);
            tm.rectTransform.sizeDelta = new Vector2(size.x - 0.1f, size.y - 0.1f);
            tm.enableAutoSizing = true;
            tm.fontSizeMax = tm.fontSize;
            tm.fontSizeMin = 0.3f;
        }

        internal static void PointLight(Transform parent, Vector3 position, float range, float intensity, Color? color = null)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = position;
            l.type = LightType.Point;
            l.range = range;
            l.intensity = intensity;
            l.color = color ?? new Color(1f, 0.97f, 0.92f);
            l.shadows = LightShadows.None;
        }

        /// <summary>天井の光るパネル。</summary>
        internal static void LightPanels(Transform parent, string name, IEnumerable<Vector3> centers, Vector3 size)
        {
            var b = new MeshBuilder();
            foreach (var c in centers) b.Box(c, size);
            if (b.VertexCount == 0) return;
            var go = Palette.CreateMeshObject(name, b.Build(name), Color.white, parent, 1.6f);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------ 光

        internal static void BuildLights(Transform parent)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.70f, 0.76f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.54f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.34f, 0.35f, 0.36f);
            var sun = new GameObject("KeyLight").AddComponent<Light>();
            sun.transform.SetParent(parent, false);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            sun.intensity = 0.75f;
            sun.color = new Color(1f, 0.97f, 0.92f);
            sun.shadows = LightShadows.Soft;
        }

        // ------------------------------------------------------------ 屋外

        private static void BuildExterior(Transform parent, CampusPlan plan)
        {
            var t = Group(parent, "Exterior");
            var bounds = plan.Bounds;
            var c = bounds.Center;
            const float size = 260f;
            var ground = new MeshBuilder();
            ground.Quad(new Vector3(c.X - size / 2, -0.03f, c.Z - size / 2), new Vector3(c.X - size / 2, -0.03f, c.Z + size / 2),
                new Vector3(c.X + size / 2, -0.03f, c.Z + size / 2), new Vector3(c.X + size / 2, -0.03f, c.Z - size / 2));
            Palette.CreateMeshObject("Ground", ground.Build("Ground"), Grass, t);

            // 出口の前の広場と、南へ延びる道
            var plaza = new MeshBuilder();
            var exit = plan.Exit;
            plaza.Box(new Vector3(exit.X, -0.02f, exit.Z - 7f), new Vector3(16f, 0.02f, 14f));
            plaza.Box(new Vector3(exit.X, -0.02f, exit.Z - 30f), new Vector3(5f, 0.02f, 34f));
            Palette.CreateMeshObject("Plaza", plaza.Build("Plaza"), Paving, t);

            // 外の看板（出口の上、外側）
            SignText(t, "CampusName", "Interactive Learning World", new Vector3(exit.X, 6.6f, exit.Z - WallThickness / 2f - 0.05f),
                Vector3.back, 0.16f, Palette.Trim);

            // 木：建物から離れた場所に、決まった並びで植える
            var index = 0;
            var areas = plan.Areas.ToList();
            bool Free(float x, float z) => areas.All(a => x < a.MinX - 4f || x > a.MaxX + 4f || z < a.MinZ - 4f || z > a.MaxZ + 4f)
                                          && !(Mathf.Abs(x - exit.X) < 9f && z < exit.Z && z > exit.Z - 15f)
                                          && !(Mathf.Abs(x - exit.X) < 3.5f && z < exit.Z);
            for (var x = bounds.MinX - 16f; x <= bounds.MaxX + 16f; x += 8f)
                for (var z = bounds.MinZ - 20f; z <= bounds.MaxZ + 14f; z += 8f)
                {
                    var jx = x + ((index * 13) % 5 - 2) * 0.6f;
                    var jz = z + ((index * 7) % 5 - 2) * 0.6f;
                    index++;
                    if (!Free(jx, jz)) continue;
                    // 建物のすぐ近く（外周の 2 列）だけに植え、遠くは草地のまま
                    var near = areas.Any(a => jx > a.MinX - 20f && jx < a.MaxX + 20f && jz > a.MinZ - 20f && jz < a.MaxZ + 20f);
                    if (!near) continue;
                    PropMeshes.Tree(PropMeshes.Spot(t, "Tree", new Vector3(jx, 0f, jz), index * 47f), index);
                }

            // 広場の街灯
            var lamps = new MeshBuilder();
            var heads = new MeshBuilder();
            foreach (var sx in new[] { -1f, 1f })
                for (var k = 0; k < 3; k++)
                {
                    var p = new Vector3(exit.X + sx * 7f, 0f, exit.Z - 3f - k * 5f);
                    lamps.Prism(p, 0.09f, 0.07f, 3.6f, 6);
                    heads.Box(p + Vector3.up * 3.7f, new Vector3(0.35f, 0.25f, 0.35f));
                }
            Palette.CreateMeshObject("LampPosts", lamps.Build("LampPosts"), Palette.Trim, t);
            Palette.CreateMeshObject("LampHeads", heads.Build("LampHeads"), new Color(1f, 0.95f, 0.8f), t, 1.2f);
        }

        // ------------------------------------------------------------ ロビー

        private static void BuildLobby(Transform parent, CampusPlan plan)
        {
            var t = Group(parent, "Lobby");
            var L = plan.Lobby;
            var H = CampusLayout.LobbyHeight;
            Floor(t, "LobbyFloor", L, LobbyFloorA, LobbyFloorB, 2f);

            // 壁：棟への入口と出口に穴をあける
            var walls = new MeshBuilder();
            var cols = Group(t, "Colliders");
            var north = new List<Gap>();
            var west = new List<Gap>();
            var east = new List<Gap>();
            foreach (var w in plan.Wings)
            {
                var gap = new Gap(0f, CampusLayout.CorridorWidth, CampusLayout.CorridorHeight);
                switch (w.Outward)
                {
                    case Direction.North: north.Add(new Gap(w.Entrance.X - L.MinX, gap.Width, gap.Height)); break;
                    case Direction.West: west.Add(new Gap(w.Entrance.Z - L.MinZ, gap.Width, gap.Height)); break;
                    case Direction.East: east.Add(new Gap(w.Entrance.Z - L.MinZ, gap.Width, gap.Height)); break;
                    default: throw new InvalidOperationException("南向きの棟には対応していない（出口がある）。");
                }
            }
            // 電磁気学研究棟への連絡通路（物理棟が無いあいだはロビーの北の壁の、物理棟の予定地）
            if (plan.EMGateOnLobby) north.Add(new Gap(plan.EMGate.X - L.MinX, LabGateWidth, LabGateHeight));
            WallLine(walls, cols, new Vec2(L.MinX, L.MaxZ), new Vec2(L.MaxX, L.MaxZ), H, north);
            WallLine(walls, cols, new Vec2(L.MinX, L.MinZ), new Vec2(L.MinX, L.MaxZ), H, west);
            WallLine(walls, cols, new Vec2(L.MaxX, L.MinZ), new Vec2(L.MaxX, L.MaxZ), H, east);
            WallLine(walls, cols, new Vec2(L.MinX, L.MinZ), new Vec2(L.MaxX, L.MinZ), H,
                new[] { new Gap(plan.Exit.X - L.MinX, CampusLayout.ExitWidth, ExitHeight) });
            Palette.CreateMeshObject("Walls", walls.Build("LobbyWalls"), Outer, t);
            Roof(t, "LobbyRoof", L, H);

            // 2階の手すりのような帯と、壁ぞいの柱（入口・出口はよける）
            var trim = new MeshBuilder();
            const float inset = WallThickness / 2f + 0.05f;
            trim.Box(new Vector3(0, 4.9f, L.MaxZ - inset), new Vector3(L.Width, 0.25f, 0.1f));
            trim.Box(new Vector3(0, 4.9f, L.MinZ + inset), new Vector3(L.Width, 0.25f, 0.1f));
            trim.Box(new Vector3(L.MinX + inset, 4.9f, 0), new Vector3(0.1f, 0.25f, L.Depth));
            trim.Box(new Vector3(L.MaxX - inset, 4.9f, 0), new Vector3(0.1f, 0.25f, L.Depth));
            trim.Box(new Vector3(0, 1.0f, L.MaxZ - inset), new Vector3(L.Width, 0.1f, 0.06f));
            trim.Box(new Vector3(0, 1.0f, L.MinZ + inset), new Vector3(L.Width, 0.1f, 0.06f));
            Palette.CreateMeshObject("Trim", trim.Build("LobbyTrim"), Palette.Trim, t);
            var pillars = new MeshBuilder();
            bool NearGap(float along, List<Gap> gaps) => gaps.Any(g => Mathf.Abs(g.At - along) < g.Width / 2f + 0.8f);
            var southGaps = new List<Gap> { new Gap(plan.Exit.X - L.MinX, CampusLayout.ExitWidth, ExitHeight) };
            for (var x = L.MinX + 4f; x <= L.MaxX - 4f + 1e-3f; x += 4f)
            {
                if (!NearGap(x - L.MinX, north)) pillars.Prism(new Vector3(x, 0, L.MaxZ - 0.45f), 0.32f, 0.28f, H, 8);
                if (!NearGap(x - L.MinX, southGaps)) pillars.Prism(new Vector3(x, 0, L.MinZ + 0.45f), 0.32f, 0.28f, H, 8);
            }
            Palette.CreateMeshObject("Pillars", pillars.Build("LobbyPillars"), Palette.Metal, t);

            // 天井の照明
            var panels = new List<Vector3>();
            for (var x = L.MinX + 4f; x <= L.MaxX - 4f + 1e-3f; x += 6f)
                for (var z = L.MinZ + 3f; z <= L.MaxZ - 3f + 1e-3f; z += 6f)
                    panels.Add(new Vector3(x, H - 0.04f, z));
            LightPanels(t, "LobbyLightPanels", panels, new Vector3(2.4f, 0.05f, 0.8f));
            foreach (var x in new[] { -8f, 8f })
                foreach (var z in new[] { -4f, 4f })
                    PointLight(t, new Vector3(x, H - 1.2f, z), 16f, 0.35f);

            // 正面（北の壁の上の方）の名前
            SignText(t, "LobbyTitle", "Interactive Learning World", new Vector3(0f, 7.3f, L.MaxZ - 1.0f), // 柱より手前
                Vector3.back, 0.14f, Palette.Trim);

            // 各棟の入口の看板（ロビー側の壁の上）
            foreach (var w in plan.Wings)
            {
                var outward = V(w.Outward);
                var color = SubjectColor(w.Subject);
                var pos = V(w.Entrance, CampusLayout.CorridorHeight + 1.35f) - outward * (WallThickness / 2f + 0.06f); // 手すりの帯より上
                SignBoard(t, "WingSign_" + w.Subject, w.Name + "\n" + EnglishName(w.Subject), pos, -outward, new Vector2(3.6f, 1.1f), color, 0.08f);
                // 入口の床に分野の色の線
                var line = new MeshBuilder();
                var across = V(Directions.Left(w.Outward));
                var center = V(w.Entrance, 0.012f) - outward * 0.8f;
                line.Box(center, new Vector3(Mathf.Abs(across.x) * CampusLayout.CorridorWidth + Mathf.Abs(outward.x) * 0.2f, 0.02f,
                    Mathf.Abs(across.z) * CampusLayout.CorridorWidth + Mathf.Abs(outward.z) * 0.2f));
                Palette.CreateMeshObject("EntranceLine", line.Build("EntranceLine"), color, t, 0.6f);
            }

            BuildGuideBoard(t, plan);
            BuildExitDoors(t, plan);

            // 家具：長椅子・受付・観葉植物（通り道とスタート地点はふさがない）
            foreach (var x in new[] { -8f, 8f })
                PropMeshes.Bench(PropMeshes.Spot(t, "Bench", new Vector3(x, 0f, L.MinZ + 1.2f), 180f));
            var reception = PropMeshes.Spot(t, "Reception", new Vector3(10.5f, 0f, L.MinZ + 3.2f), -90f);
            PropMeshes.MonitorDesk(reception, Palette.Mathematics);
            SignText(t, "ReceptionSign", "受付", new Vector3(10.5f, 1.75f, L.MinZ + 3.2f), Vector3.left, 0.08f, Palette.Trim);
            var plantIndex = 0;
            foreach (var p in new[]
                     {
                         new Vector3(L.MinX + 0.9f, 0, L.MinZ + 0.9f), new Vector3(L.MaxX - 0.9f, 0, L.MinZ + 0.9f),
                         new Vector3(L.MinX + 0.9f, 0, L.MaxZ - 0.9f), new Vector3(L.MaxX - 0.9f, 0, L.MaxZ - 0.9f),
                         new Vector3(-2.8f, 0, L.MinZ + 0.9f), new Vector3(2.8f, 0, L.MinZ + 0.9f),
                     })
                PropMeshes.Plant(PropMeshes.Spot(t, "Plant" + plantIndex++, p, 0f), 1.3f);
        }

        private static string EnglishName(Subject s) =>
            s == Subject.Mathematics ? "Mathematics" : s == Subject.Physics ? "Physics" : s == Subject.Information ? "Information" : "Engineering";

        private static string Arrow(Direction d) =>
            d == Direction.North ? "正面の奥" : d == Direction.West ? "左" : d == Direction.East ? "右" : "後ろ";

        /// <summary>案内板：ロビーの中央奥。どの棟がどちらにあり、どの部屋があるか（スタート地点から北を向いて読む）。</summary>
        private static void BuildGuideBoard(Transform parent, CampusPlan plan)
        {
            var t = Group(parent, "GuideBoard");
            t.localPosition = new Vector3(0f, 0f, 3.5f);
            var post = new MeshBuilder();
            post.Box(new Vector3(-2.0f, 1.0f, 0.2f), new Vector3(0.12f, 2.0f, 0.12f)); // 脚は板の後ろ
            post.Box(new Vector3(2.0f, 1.0f, 0.2f), new Vector3(0.12f, 2.0f, 0.12f));
            post.Box(new Vector3(0f, 1.75f, 0.08f), new Vector3(4.4f, 1.9f, 0.08f));
            Palette.CreateMeshObject("Board", post.Build("GuideBoard"), Palette.Trim, t);
            var c = t.gameObject.AddComponent<BoxCollider>();
            c.center = new Vector3(0, 1.4f, 0.05f);
            c.size = new Vector3(4.4f, 2.8f, 0.3f);
            var lines = new List<string> { "<b>案内</b>" };
            foreach (var w in plan.Wings)
            {
                var where = w.Outward == Direction.North ? (w.Entrance.X < 0 ? "左奥" : "右奥") : Arrow(w.Outward);
                var color = ColorUtility.ToHtmlStringRGB(SubjectColor(w.Subject));
                lines.Add("<color=#" + color + ">" + w.Name + "（" + where + "）</color>\n" + string.Join("・", w.Rooms.Select(r => "<nobr>" + r.Name + "</nobr>")));
            }
            lines.Add("出口（後ろ）：タイトル画面へ");
            var text = Fonts.CreateWorldText("Text", string.Join("\n", lines), t, new Vector3(0f, 1.75f, -0.02f), 0.05f, Color.white);
            text.rectTransform.sizeDelta = new Vector2(3.9f, 1.7f);
            text.enableAutoSizing = true;
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = 0.3f;
            // 部屋が増えても文字が小さくならないよう折り返す（部屋の名前の途中では切らない）
            text.textWrappingMode = TMPro.TextWrappingModes.Normal;
            text.alignment = TMPro.TextAlignmentOptions.Left;
        }

        /// <summary>出口のガラス戸（通れない）と「出口」の表示。</summary>
        private static void BuildExitDoors(Transform parent, CampusPlan plan)
        {
            var t = Group(parent, "Exit");
            var e = plan.Exit;
            var glass = new MeshBuilder();
            var w = CampusLayout.ExitWidth;
            glass.Box(new Vector3(e.X - w / 4f, ExitHeight / 2f, e.Z), new Vector3(w / 2f - 0.06f, ExitHeight - 0.1f, 0.05f));
            glass.Box(new Vector3(e.X + w / 4f, ExitHeight / 2f, e.Z), new Vector3(w / 2f - 0.06f, ExitHeight - 0.1f, 0.05f));
            Palette.CreateMeshObject("Glass", glass.Build("ExitGlass"), Glass, t, 0.25f);
            var frame = new MeshBuilder();
            frame.Box(new Vector3(e.X, ExitHeight / 2f, e.Z), new Vector3(0.08f, ExitHeight, 0.12f));
            frame.Box(new Vector3(e.X, 1.05f, e.Z - 0.08f), new Vector3(w - 0.4f, 0.05f, 0.05f)); // 押し棒
            Palette.CreateMeshObject("Frame", frame.Build("ExitFrame"), Palette.Metal, t);
            var col = t.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(e.X, ExitHeight / 2f, e.Z);
            col.size = new Vector3(w, ExitHeight, WallThickness);
            var mat = new MeshBuilder();
            mat.Box(new Vector3(e.X, 0.01f, e.Z + 0.9f), new Vector3(w, 0.02f, 1.4f));
            Palette.CreateMeshObject("Mat", mat.Build("ExitMat"), new Color(0.25f, 0.27f, 0.30f), t);
            var sign = new MeshBuilder();
            sign.Box(new Vector3(e.X, ExitHeight + 0.45f, e.Z + WallThickness / 2f + 0.05f), new Vector3(1.6f, 0.5f, 0.06f));
            Palette.CreateMeshObject("ExitSign", sign.Build("ExitSign"), ExitGreen, t, 0.8f);
            SignText(t, "ExitText", "出口 EXIT", new Vector3(e.X, ExitHeight + 0.45f, e.Z + WallThickness / 2f + 0.09f), Vector3.forward, 0.06f, Color.white);
        }

        // ------------------------------------------------------------ 棟（廊下と部屋）

        private static void BuildWing(Transform parent, CampusPlan plan, CampusWing wing, List<CampusDoor> doors, List<RoomTerminal> terminals, CampusWorld world)
        {
            var t = Group(parent, "Wing_" + wing.Subject);
            var color = SubjectColor(wing.Subject);
            var along = Directions.Unit(wing.Outward);
            var leftDir = Directions.Left(wing.Outward);
            var left = Directions.Unit(leftDir);
            var half = CampusLayout.CorridorWidth / 2f;
            var length = wing.Rooms.Count == 0 ? 0f : Vec2.Distance(wing.Entrance, Project(wing));
            Vec2 P(float s, float lateral) => wing.Entrance + along * s + left * lateral;

            Floor(t, "CorridorFloor", wing.Corridor, CorridorFloor, CorridorFloor, 2f);
            // 廊下の中央に分野の色の線
            var stripe = new MeshBuilder();
            var sc = (wing.Entrance + P(length, 0f)) * 0.5f;
            stripe.Box(V(sc, 0.012f), new Vector3(Mathf.Abs(along.X) * length + Mathf.Abs(left.X) * 0.25f, 0.02f, Mathf.Abs(along.Z) * length + Mathf.Abs(left.Z) * 0.25f));
            Palette.CreateMeshObject("CorridorLine", stripe.Build("CorridorLine"), color, t, 0.4f);

            var walls = new MeshBuilder();
            var roomWalls = new MeshBuilder();
            var cols = Group(t, "Colliders");

            // 廊下の左右の壁：部屋のある区間は部屋の高さ（ドアの穴あり）、それ以外は廊下の高さ
            foreach (var side in new[] { 1f, -1f })
            {
                var sideDir = side > 0 ? leftDir : Directions.Right(wing.Outward);
                var rooms = wing.Rooms.Where(r => r.Into == sideDir).Select(r => (room: r, start: AlongOf(wing, r))).OrderBy(x => x.start).ToList();
                var cursor = 0f;
                foreach (var (room, start) in rooms)
                {
                    WallLine(walls, cols, P(cursor, side * half), P(start, side * half), CampusLayout.CorridorHeight);
                    WallLine(roomWalls, cols, P(start, side * half), P(start + CampusLayout.RoomLength, side * half), CampusLayout.RoomHeight,
                        new[] { new Gap(CampusLayout.RoomLength / 2f, CampusLayout.DoorWidth, DoorHeight) });
                    cursor = start + CampusLayout.RoomLength;
                }
                WallLine(walls, cols, P(cursor, side * half), P(length, side * half), CampusLayout.CorridorHeight);
            }
            // 突き当たりの壁と窓（情報棟は ALGORITHM LAB への連絡通路のドア）
            var isLabGate = plan.LabGateWing == wing;
            var isEMGate = plan.EMGateWing == wing;
            var isGate = isLabGate || isEMGate;
            WallLine(walls, cols, P(length, half), P(length, -half), CampusLayout.CorridorHeight,
                isGate ? new[] { new Gap(half, LabGateWidth, LabGateHeight) } : null);
            if (isLabGate) world.LabGate = BuildLabGate(t, V(P(length, 0f)), CampusBuilder.YawOf(V(wing.Outward)));
            if (isEMGate) world.EMGate = BuildEMGate(t, V(P(length, 0f)), CampusBuilder.YawOf(V(wing.Outward)));
            var window = new MeshBuilder();
            if (!isGate)
            window.Box(V(P(length - WallThickness / 2f - 0.02f, 0f), 2.0f),
                new Vector3(Mathf.Abs(left.X) * 2.4f + Mathf.Abs(along.X) * 0.03f, 1.6f, Mathf.Abs(left.Z) * 2.4f + Mathf.Abs(along.Z) * 0.03f));
            Palette.CreateMeshObject("Window", window.Build("CorridorWindow"), Glass, t, 0.5f);
            Palette.CreateMeshObject("Walls", walls.Build("CorridorWalls"), Palette.Wall, t);
            Roof(t, "CorridorRoof", wing.Corridor, CampusLayout.CorridorHeight);

            var lights = new List<Vector3>();
            for (var s = 2f; s < length - 0.5f; s += 4.5f) lights.Add(V(P(s, 0f), CampusLayout.CorridorHeight - 0.04f));
            LightPanels(t, "CorridorLightPanels", lights, new Vector3(1.0f, 0.05f, 1.0f));
            for (var s = 4f; s < length; s += 9f) PointLight(t, V(P(s, 0f), CampusLayout.CorridorHeight - 0.6f), 9f, 0.45f);

            // 廊下の入口の看板（廊下の中から見上げる）
            SignBoard(t, "WingInnerSign", wing.Name, V(P(1.2f, 0f), CampusLayout.CorridorHeight - 0.55f), -V(wing.Outward), new Vector2(2.2f, 0.6f), color, 0.07f);

            var roomRoot = Group(t, "Rooms");
            var seed = 0;
            foreach (var room in wing.Rooms)
            {
                var r = BuildRoom(roomRoot, wing, room, roomWalls, cols, color, seed++, out var roof);
                var door = CampusDoor.Build(roomRoot, room, V(room.Door), color);
                doors.Add(door);
                r.SetRoof(new[] { roof });
                terminals.Add(r);
            }
            Palette.CreateMeshObject("RoomWalls", roomWalls.Build("RoomWalls"), Palette.Wall, t);
        }

        public const float LabGateWidth = 2.4f;
        public const float LabGateHeight = 2.8f;

        /// <summary>
        /// ALGORITHM LAB への連絡通路のドア（自動ドアのガラス戸と看板）。調べるとシーンを切り替える（切り替えは Game Core）。
        /// position は壁の上のドアの中心、outward は廊下の先（LAB の方）の向き（度）。
        /// </summary>
        private static Player.Interactable BuildLabGate(Transform parent, Vector3 position, float outwardYaw) =>
            BuildGate(parent, "LabGate", position, outwardYaw, "ALGORITHM LAB 連絡通路", Palette.Information, new Color(0.35f, 0.75f, 0.95f), "ALGORITHM LAB へ行く");

        /// <summary>電磁気学研究棟への連絡通路のドア（設計：docs/EM_BUILDING_DESIGN.md §2.1）。</summary>
        public static readonly Color EMAccent = new Color(0.98f, 0.66f, 0.22f);
        private static Player.Interactable BuildEMGate(Transform parent, Vector3 position, float outwardYaw) =>
            BuildGate(parent, "EMGate", position, outwardYaw, "電磁気学研究棟 連絡通路", EMAccent, new Color(0.95f, 0.78f, 0.45f), "電磁気学研究棟へ行く");

        private static Player.Interactable BuildGate(Transform parent, string name, Vector3 position, float outwardYaw, string sign, Color accent, Color glassColor, string prompt)
        {
            var g = Group(parent, name);
            g.localPosition = position;
            g.localRotation = Quaternion.Euler(0f, outwardYaw, 0f); // ローカルの +z が LAB の方
            var glass = new MeshBuilder();
            glass.Box(new Vector3(-LabGateWidth / 4f, LabGateHeight / 2f, 0f), new Vector3(LabGateWidth / 2f - 0.05f, LabGateHeight - 0.08f, 0.05f));
            glass.Box(new Vector3(LabGateWidth / 4f, LabGateHeight / 2f, 0f), new Vector3(LabGateWidth / 2f - 0.05f, LabGateHeight - 0.08f, 0.05f));
            Palette.CreateMeshObject("Glass", glass.Build("LabGateGlass"), glassColor, g, 0.6f);
            var frame = new MeshBuilder();
            frame.Box(new Vector3(0f, LabGateHeight + 0.05f, 0f), new Vector3(LabGateWidth + 0.2f, 0.1f, 0.35f));
            frame.Box(new Vector3(-LabGateWidth / 2f - 0.05f, LabGateHeight / 2f, 0f), new Vector3(0.1f, LabGateHeight, 0.35f));
            frame.Box(new Vector3(LabGateWidth / 2f + 0.05f, LabGateHeight / 2f, 0f), new Vector3(0.1f, LabGateHeight, 0.35f));
            Palette.CreateMeshObject("Frame", frame.Build("LabGateFrame"), Palette.Trim, g);
            var col = g.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, LabGateHeight / 2f, 0f);
            col.size = new Vector3(LabGateWidth, LabGateHeight, WallThickness);
            SignBoard(g, name + "Sign", sign, new Vector3(0f, LabGateHeight + 0.55f, -WallThickness / 2f - 0.05f),
                Vector3.back, new Vector2(2.6f, 0.5f), accent, 0.05f); // 廊下の側（ローカルの -z）から読む
            var focus = new GameObject("Focus");
            focus.transform.SetParent(g, false);
            focus.transform.localPosition = new Vector3(0f, 0f, -0.4f);
            var it = focus.AddComponent<Player.Interactable>();
            it.Prompt = prompt;
            it.Range = 2.4f;
            return it;
        }

        /// <summary>廊下の突き当たり（入口から一番遠い点）。</summary>
        private static Vec2 Project(CampusWing w)
        {
            var c = w.Corridor;
            switch (w.Outward)
            {
                case Direction.North: return new Vec2(w.Entrance.X, c.MaxZ);
                case Direction.South: return new Vec2(w.Entrance.X, c.MinZ);
                case Direction.East: return new Vec2(c.MaxX, w.Entrance.Z);
                default: return new Vec2(c.MinX, w.Entrance.Z);
            }
        }

        /// <summary>部屋の始まりの、廊下に沿った距離（入口から）。</summary>
        private static float AlongOf(CampusWing wing, CampusRoom room)
        {
            var along = Directions.Unit(wing.Outward);
            var a = room.Area;
            // 部屋の角のうち入口に近い方の、廊下に沿った距離
            var corners = new[] { new Vec2(a.MinX, a.MinZ), new Vec2(a.MaxX, a.MaxZ) };
            return corners.Min(p => (p.X - wing.Entrance.X) * along.X + (p.Z - wing.Entrance.Z) * along.Z);
        }

        private static RoomTerminal BuildRoom(Transform parent, CampusWing wing, CampusRoom room, MeshBuilder walls, Transform cols,
            Color color, int seed, out Renderer roof)
        {
            var t = Group(parent, "Room_" + room.Name);
            var into = Directions.Unit(room.Into);
            var along = Directions.Unit(wing.Outward);
            var a = room.Area;
            Floor(t, "RoomFloor", a, RoomFloorA, RoomFloorB, 1.5f);
            roof = Roof(t, "RoomRoof", a, CampusLayout.RoomHeight);

            // 部屋の、廊下側以外の3つの壁
            var door0 = room.Door - along * (CampusLayout.RoomLength / 2f);   // 廊下側の壁の始点
            Vec2 Q(float s, float depth) => door0 + along * s + into * depth;
            WallLine(walls, cols, Q(0f, CampusLayout.RoomDepth), Q(CampusLayout.RoomLength, CampusLayout.RoomDepth), CampusLayout.RoomHeight);
            WallLine(walls, cols, Q(0f, 0f), Q(0f, CampusLayout.RoomDepth), CampusLayout.RoomHeight);
            WallLine(walls, cols, Q(CampusLayout.RoomLength, 0f), Q(CampusLayout.RoomLength, CampusLayout.RoomDepth), CampusLayout.RoomHeight);

            var yawInto = room.StageYaw;
            var mid = CampusLayout.RoomLength / 2f;

            // 黒板（奥の壁）と、腰の高さの帯
            var board = PropMeshes.Spot(t, "Blackboard", V(Q(mid, CampusLayout.RoomDepth - WallThickness / 2f - 0.05f)), yawInto);
            PropMeshes.Blackboard(board, 5.5f, room.Name, BlackboardFormula(room.Subject, room.Unit), color);

            // 学生の机（中央の通路をあけて左右に2列）
            for (var row = 0; row < 2; row++)
                foreach (var lateral in new[] { -2.6f, 2.6f })
                    PropMeshes.StudentDesk(PropMeshes.Spot(t, "Desk", V(Q(mid + lateral, 2.6f + row * 1.7f)), yawInto));

            // 本棚（左右の壁ぎわ、奥寄り）
            var sideOut = new Vector3(along.X, 0f, along.Z);
            PropMeshes.Shelf(PropMeshes.Spot(t, "Shelf", V(Q(WallThickness / 2f + 0.25f, CampusLayout.RoomDepth - 1.4f)), YawOf(-sideOut)), seed * 2 + 1);
            PropMeshes.Shelf(PropMeshes.Spot(t, "Shelf", V(Q(CampusLayout.RoomLength - WallThickness / 2f - 0.25f, CampusLayout.RoomDepth - 1.4f)), YawOf(sideOut)), seed * 2 + 2);
            PropMeshes.Plant(PropMeshes.Spot(t, "Plant", V(Q(0.7f, 0.8f)), 0f));
            PropMeshes.Plant(PropMeshes.Spot(t, "Plant", V(Q(CampusLayout.RoomLength - 0.7f, 0.8f)), 0f));

            // 天井の照明と光
            var panels = new List<Vector3>();
            foreach (var s in new[] { mid - 2.2f, mid + 2.2f })
                foreach (var d in new[] { 2.5f, 6.5f })
                    panels.Add(V(Q(s, d), CampusLayout.RoomHeight - 0.04f));
            LightPanels(t, "RoomLightPanels", panels, new Vector3(1.2f, 0.05f, 1.2f));
            PointLight(t, V(Q(mid, 4.5f), CampusLayout.RoomHeight - 1.5f), 12f, 0.7f);

            // ドアの横の札（廊下側の壁）と、廊下に突き出た札（廊下の両方向から読める）
            var reader = -new Vector3(into.X, 0f, into.Z);
            var plateAt = V(room.Door + along * (CampusLayout.DoorWidth / 2f + 0.75f) - into * (WallThickness / 2f + 0.05f), 1.65f);
            SignBoard(t, "NamePlate", room.Name, plateAt, reader, new Vector2(1.1f, 0.36f), color, 0.05f);
            var hangAt = V(room.Door - into * (WallThickness / 2f + 0.45f), DoorHeight + 0.45f);
            var alongV = new Vector3(along.X, 0f, along.Z);
            SignBoard(t, "HangingSignA", room.Name, hangAt, -alongV, new Vector2(0.8f, 0.3f), color, 0.04f);
            SignBoard(t, "HangingSignB", room.Name, hangAt + alongV * 0.13f, alongV, new Vector2(0.8f, 0.3f), color, 0.04f);

            return RoomTerminal.Build(t, room, V(room.Terminal), color);
        }
    }
}
