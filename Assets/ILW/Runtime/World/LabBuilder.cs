using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Campus;
using ILW.Lab.Layout;
using ILW.Player;
using ILW.Visualization.LowPoly;
using ILW.Visualization.Text;
using UnityEngine;
using static ILW.World.CampusBuilder;

namespace ILW.World
{
    /// <summary>組み立てた ALGORITHM LAB（ドア・研究室の端末・キャンパスへの出口を持つ）。</summary>
    public sealed class LabWorld : MonoBehaviour
    {
        public LabPlan Plan { get; internal set; }
        public IReadOnlyList<CampusDoor> Doors { get; internal set; }
        public IReadOnlyList<RoomTerminal> Terminals { get; internal set; }

        public RoomTerminal TerminalOf(string roomId) => Terminals.Single(t => t.LabRoomId == roomId);

        internal IReadOnlyDictionary<string, bool> Preparing;
        /// <summary>ロビーの案内板の文字。</summary>
        public TMPro.TMP_Text GuideText { get; internal set; }

        /// <summary>案内板に、研究室ごとの済んだ教材の数を書く（監査 X2。教材の無い研究室は書かない）。</summary>
        public void SetProgress(IReadOnlyDictionary<string, (int done, int total)> progress)
        {
            if (GuideText != null) GuideText.text = LabBuilder.GuideText(Plan, Preparing, progress);
        }
        public CampusDoor DoorOf(string roomId) => Doors.Single(d => d.Label == Plan.Room(roomId).Name);
    }

    /// <summary>
    /// ALGORITHM LAB の建物をコードで組み立てる（設計：docs/ALGORITHM_LAB_DESIGN.md）。配置は <see cref="LabLayout"/> に従う。
    /// 落ち着いた近未来の研究施設：明るい灰色の壁、濃い灰色の床、案内の光は控えめな水色。文字は不透明の板に出して読みやすくする。
    /// Phase 2 では研究室の中身（実験装置）はまだ無く、案内の端末と「準備中」の表示だけを置く。
    /// </summary>
    public static class LabBuilder
    {
        public const float EntranceHeight = 3.0f;
        private static readonly Color FloorA = new Color(0.30f, 0.33f, 0.37f);
        private static readonly Color FloorB = new Color(0.26f, 0.29f, 0.33f);
        private static readonly Color RoomFloorA = new Color(0.36f, 0.39f, 0.43f);
        private static readonly Color RoomFloorB = new Color(0.33f, 0.36f, 0.40f);
        private static readonly Color WallColor = new Color(0.84f, 0.86f, 0.89f);
        public static readonly Color Accent = new Color(0.35f, 0.78f, 0.95f);
        private static readonly Color PanelDark = new Color(0.10f, 0.13f, 0.18f);

        /// <summary>研究室ごとの目印の色（場所の順。色だけでなく名前の札でも区別できるようにする）。</summary>
        private static readonly Color[] RoomColors =
        {
            new Color(0.55f, 0.75f, 0.95f), new Color(0.95f, 0.65f, 0.35f), new Color(0.45f, 0.85f, 0.60f), new Color(0.85f, 0.55f, 0.85f),
            new Color(0.55f, 0.85f, 0.85f), new Color(0.95f, 0.80f, 0.35f), new Color(0.65f, 0.65f, 0.95f), new Color(0.95f, 0.55f, 0.55f),
            new Color(0.70f, 0.85f, 0.45f), new Color(0.80f, 0.70f, 0.55f), new Color(0.60f, 0.80f, 0.70f),
        };

        public static Color RoomColor(LabSlot slot) => RoomColors[(int)slot % RoomColors.Length];

        /// <summary>入口に立って北を向いたときの、場所の見え方。</summary>
        public static string Where(LabSlot slot)
        {
            switch (slot)
            {
                case LabSlot.SouthWest: return "左手前";
                case LabSlot.West1: case LabSlot.West2: case LabSlot.West3: return "左";
                case LabSlot.North1: return "正面の左";
                case LabSlot.North2: return "正面";
                case LabSlot.North3: return "正面の右";
                case LabSlot.East1: case LabSlot.East2: case LabSlot.East3: return "右";
                default: return "右手前";
            }
        }

        /// <param name="preparing">研究室 ID → 準備中か（教材データから）。</param>
        public static LabWorld Build(LabPlan plan, IReadOnlyDictionary<string, bool> preparing)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            var root = new GameObject("AlgorithmLab");
            var world = root.AddComponent<LabWorld>();
            world.Plan = plan;
            var t = root.transform;
            BuildLights(t);
            BuildGround(t, plan);
            BuildLobby(t, plan, preparing);
            var doors = new List<CampusDoor>();
            var terminals = new List<RoomTerminal>();
            foreach (var room in plan.Rooms)
            {
                var color = RoomColor(room.Slot);
                BuildRoom(t, room, color, preparing.TryGetValue(room.Id, out var p) && p, terminals);
                doors.Add(CampusDoor.Build(t, room.Name, room.StageYaw, V(room.Door), color));
            }
            world.Doors = doors;
            world.Terminals = terminals;
            world.Preparing = preparing;
            world.GuideText = root.GetComponentsInChildren<TMPro.TMP_Text>(true).FirstOrDefault(x => x.name == "Text" && x.transform.parent != null && x.transform.parent.name == "Board");
            return world;
        }

        private static void BuildGround(Transform parent, LabPlan plan)
        {
            // 外は見えないが、屋根の上から見たときの下地
            var c = plan.Bounds.Center;
            var g = new MeshBuilder();
            g.Quad(new Vector3(c.X - 80, -0.03f, c.Z - 80), new Vector3(c.X - 80, -0.03f, c.Z + 80),
                new Vector3(c.X + 80, -0.03f, c.Z + 80), new Vector3(c.X + 80, -0.03f, c.Z - 80));
            Palette.CreateMeshObject("Ground", g.Build("LabGround"), new Color(0.22f, 0.24f, 0.27f), parent);
        }

        private static void BuildLobby(Transform parent, LabPlan plan, IReadOnlyDictionary<string, bool> preparing)
        {
            var t = Group(parent, "LabLobby");
            var L = plan.Lobby;
            var H = LabLayout.LobbyHeight;
            Floor(t, "LobbyFloor", L, FloorA, FloorB, 2f);

            // 壁：研究室のドアと入口に穴をあける
            var gaps = new Dictionary<Direction, List<Gap>>
            {
                [Direction.North] = new List<Gap>(), [Direction.South] = new List<Gap>(),
                [Direction.East] = new List<Gap>(), [Direction.West] = new List<Gap>(),
            };
            foreach (var r in plan.Rooms)
            {
                var along = r.Into == Direction.North || r.Into == Direction.South ? r.Door.X - L.MinX : r.Door.Z - L.MinZ;
                gaps[r.Into].Add(new Gap(along, LabLayout.DoorWidth, CampusBuilder.DoorHeight));
            }
            gaps[Direction.South].Add(new Gap(plan.Entrance.X - L.MinX, LabLayout.EntranceWidth, EntranceHeight));
            var walls = new MeshBuilder();
            var cols = Group(t, "Colliders");
            WallLine(walls, cols, new Vec2(L.MinX, L.MaxZ), new Vec2(L.MaxX, L.MaxZ), H, gaps[Direction.North]);
            WallLine(walls, cols, new Vec2(L.MinX, L.MinZ), new Vec2(L.MaxX, L.MinZ), H, gaps[Direction.South]);
            WallLine(walls, cols, new Vec2(L.MinX, L.MinZ), new Vec2(L.MinX, L.MaxZ), H, gaps[Direction.West]);
            WallLine(walls, cols, new Vec2(L.MaxX, L.MinZ), new Vec2(L.MaxX, L.MaxZ), H, gaps[Direction.East]);
            Palette.CreateMeshObject("Walls", walls.Build("LabLobbyWalls"), WallColor, t);
            Roof(t, "LobbyRoof", L, H);

            // 壁の腰と上の、控えめな光の帯
            var strip = new MeshBuilder();
            var inset = WallThickness / 2f + 0.03f;
            foreach (var y in new[] { 0.6f, 4.2f })
            {
                strip.Box(new Vector3(0, y, L.MaxZ - inset), new Vector3(L.Width, 0.05f, 0.04f));
                strip.Box(new Vector3(0, y, L.MinZ + inset), new Vector3(L.Width, 0.05f, 0.04f));
                strip.Box(new Vector3(L.MinX + inset, y, 0), new Vector3(0.04f, 0.05f, L.Depth));
                strip.Box(new Vector3(L.MaxX - inset, y, 0), new Vector3(0.04f, 0.05f, L.Depth));
            }
            Palette.CreateMeshObject("LightStrips", strip.Build("LabLightStrips"), Accent, t, 0.9f);

            var panels = new List<Vector3>();
            for (var x = -9f; x <= 9f + 1e-3f; x += 6f)
                for (var z = -9f; z <= 9f + 1e-3f; z += 6f)
                    panels.Add(new Vector3(x, H - 0.04f, z));
            LightPanels(t, "LobbyLightPanels", panels, new Vector3(2.4f, 0.05f, 0.6f));
            foreach (var x in new[] { -7f, 7f })
                foreach (var z in new[] { -7f, 7f })
                    PointLight(t, new Vector3(x, H - 1.2f, z), 14f, 0.4f);

            SignText(t, "LabTitle", "ALGORITHM LAB", new Vector3(0f, 7.0f, L.MaxZ - WallThickness / 2f - 0.05f), Vector3.back, 0.16f, Palette.Trim);

            // 研究室のドアの横（ロビー側）の札と、床の目印
            foreach (var r in plan.Rooms)
            {
                var color = RoomColor(r.Slot);
                var into = V(Directions.Unit(r.Into));
                var side = V(Directions.Unit(Directions.Left(r.Into)));
                var label = r.Name + (preparing.TryGetValue(r.Id, out var p) && p ? "\n<size=70%>準備中</size>" : "");
                SignBoard(t, "RoomSign_" + r.Id, label, V(r.Door, CampusBuilder.DoorHeight + 0.6f) - into * (WallThickness / 2f + 0.05f), -into,
                    new Vector2(2.6f, 0.75f), color, 0.06f);
                var mark = new MeshBuilder();
                var c = V(r.Door, 0.012f) - into * 0.9f;
                mark.Box(c, new Vector3(Mathf.Abs(side.x) * 1.8f + Mathf.Abs(into.x) * 0.12f, 0.02f, Mathf.Abs(side.z) * 1.8f + Mathf.Abs(into.z) * 0.12f));
                Palette.CreateMeshObject("DoorMark_" + r.Id, mark.Build("DoorMark"), color, t, 0.6f);
            }

            BuildGuide(t, plan, preparing);
            BuildEntrance(t, plan);

            // 長椅子と観葉植物（通り道・入口・案内台はふさがない）
            foreach (var x in new[] { -6.5f, 6.5f })
                PropMeshes.Bench(PropMeshes.Spot(t, "Bench", new Vector3(x, 0f, -2.5f), x < 0 ? -90f : 90f)); // 座る側はロビーの中央
            var i = 0;
            foreach (var p in new[] { new Vector3(L.MinX + 0.9f, 0, L.MinZ + 0.9f), new Vector3(L.MaxX - 0.9f, 0, L.MinZ + 0.9f),
                                      new Vector3(L.MinX + 0.9f, 0, L.MaxZ - 0.9f), new Vector3(L.MaxX - 0.9f, 0, L.MaxZ - 0.9f) })
                PropMeshes.Plant(PropMeshes.Spot(t, "Plant" + i++, p, 0f), 1.2f);
        }

        /// <summary>中央の案内ホログラム：丸い台、光の輪、全研究室の場所と状態の板（入口から読む）。</summary>
        /// <summary>案内板の文：研究室・場所・状態（progress があれば済んだ数も）。</summary>
        public static string GuideText(LabPlan plan, IReadOnlyDictionary<string, bool> preparing, IReadOnlyDictionary<string, (int done, int total)> progress)
        {
            var lines = new List<string> { "<b>ALGORITHM LAB 案内</b>" };
            foreach (var r in plan.Rooms)
            {
                var c = ColorUtility.ToHtmlStringRGB(RoomColor(r.Slot));
                var state = preparing != null && preparing.TryGetValue(r.Id, out var p) && p ? "準備中" : "利用できます";
                var done = progress != null && progress.TryGetValue(r.Id, out var d) && d.total > 0
                    ? "　済み " + d.done + "/" + d.total + (d.done == d.total ? " ★" : "") : "";
                lines.Add("<color=#" + c + ">" + r.Name + "</color>（" + Where(r.Slot) + "）　" + state + done);
            }
            lines.Add("出口（後ろ）：キャンパスの情報棟へ");
            return string.Join("\n", lines);
        }

        private static void BuildGuide(Transform parent, LabPlan plan, IReadOnlyDictionary<string, bool> preparing)
        {
            var t = Group(parent, "Guide");
            var b = new MeshBuilder();
            b.Prism(Vector3.zero, 2.0f, 1.9f, 0.18f, 16);
            Palette.CreateMeshObject("Platform", b.Build("GuidePlatform"), Palette.Trim, t);
            var ring = new MeshBuilder();
            ring.Prism(new Vector3(0, 0.18f, 0), 1.7f, 1.7f, 0.02f, 16);
            Palette.CreateMeshObject("Ring", ring.Build("GuideRing"), Accent, t, 1.0f);
            var col = t.gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 1f, 0);
            col.radius = 2.0f;
            col.height = 2f;

            var board = Group(t, "Board");
            board.localPosition = new Vector3(0f, 2.6f, 0f);
            var bm = new MeshBuilder();
            bm.Box(new Vector3(0, 0, 0.04f), new Vector3(4.2f, 3.2f, 0.06f));
            Palette.CreateMeshObject("Panel", bm.Build("GuidePanel"), PanelDark, board);
            var frame = new MeshBuilder();
            frame.Box(new Vector3(0, 1.62f, 0.04f), new Vector3(4.3f, 0.05f, 0.08f));
            frame.Box(new Vector3(0, -1.62f, 0.04f), new Vector3(4.3f, 0.05f, 0.08f));
            Palette.CreateMeshObject("Frame", frame.Build("GuideFrame"), Accent, board, 1.0f);
            var pole = new MeshBuilder();
            pole.Prism(new Vector3(0, -2.42f, 0.04f), 0.08f, 0.08f, 0.8f, 8);
            Palette.CreateMeshObject("Pole", pole.Build("GuidePole"), Palette.Metal, board);
            var text = Fonts.CreateWorldText("Text", GuideText(plan, preparing, null), board, new Vector3(0f, 0f, -0.02f), 0.05f, Color.white,
                TMPro.TextAlignmentOptions.Left);
            text.rectTransform.sizeDelta = new Vector2(3.9f, 3.0f);
            text.enableAutoSizing = true;
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = 0.3f;
        }

        /// <summary>入口（キャンパスへの連絡通路）：ガラス戸と表示。外へは出られない（近づくと確認を出す：Game Core）。</summary>
        private static void BuildEntrance(Transform parent, LabPlan plan)
        {
            var t = Group(parent, "Entrance");
            var e = plan.Entrance;
            var w = LabLayout.EntranceWidth;
            var glass = new MeshBuilder();
            glass.Box(new Vector3(e.X - w / 4f, EntranceHeight / 2f, e.Z), new Vector3(w / 2f - 0.06f, EntranceHeight - 0.1f, 0.05f));
            glass.Box(new Vector3(e.X + w / 4f, EntranceHeight / 2f, e.Z), new Vector3(w / 2f - 0.06f, EntranceHeight - 0.1f, 0.05f));
            Palette.CreateMeshObject("Glass", glass.Build("LabEntranceGlass"), Glass, t, 0.3f);
            var col = t.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(e.X, EntranceHeight / 2f, e.Z);
            col.size = new Vector3(w, EntranceHeight, WallThickness);
            var mat = new MeshBuilder();
            mat.Box(new Vector3(e.X, 0.01f, e.Z + 0.9f), new Vector3(w, 0.02f, 1.4f));
            Palette.CreateMeshObject("Mat", mat.Build("LabEntranceMat"), PanelDark, t);
            SignBoard(t, "EntranceSign", "出口：キャンパス（情報棟）へ", new Vector3(e.X, EntranceHeight + 0.5f, e.Z + WallThickness / 2f + 0.05f),
                Vector3.forward, new Vector2(3.0f, 0.5f), ExitGreen, 0.05f);
        }

        /// <summary>研究室：床・3つの壁・屋根・案内の端末・「準備中」の表示・作業台と棚。</summary>
        private static void BuildRoom(Transform parent, LabRoomPlan room, Color color, bool preparing, List<RoomTerminal> terminals)
        {
            var t = Group(parent, "LabRoom_" + room.Id);
            var into = Directions.Unit(room.Into);
            var side = Directions.Unit(Directions.Left(room.Into));
            Floor(t, "RoomFloor", room.Area, RoomFloorA, RoomFloorB, 1.5f);
            var roof = Roof(t, "RoomRoof", room.Area, LabLayout.RoomHeight);
            var walls = new MeshBuilder();
            var cols = Group(t, "Colliders");
            var w = LabLayout.RoomWidth / 2f;
            var d = LabLayout.RoomDepth;
            Vec2 Q(float lateral, float depth) => room.Door + side * lateral + into * depth;
            WallLine(walls, cols, Q(w, d), Q(-w, d), LabLayout.RoomHeight);
            WallLine(walls, cols, Q(w, 0f), Q(w, d), LabLayout.RoomHeight);
            WallLine(walls, cols, Q(-w, 0f), Q(-w, d), LabLayout.RoomHeight);
            Palette.CreateMeshObject("Walls", walls.Build("LabRoomWalls"), WallColor, t);

            var yaw = room.StageYaw;
            var intoV = V(into);
            var sideV = V(side);

            // 奥の壁：研究室の名前と状態
            SignBoard(t, "NameBoard", room.Name + (preparing ? "\n<size=60%>準備中：教材は、検証が終わったものから順に置きます</size>" : ""),
                V(Q(0f, d - WallThickness / 2f - 0.05f), 3.6f), -intoV, new Vector2(5.2f, 1.2f), color, 0.08f);

            // 作業台（左右の壁ぎわ）と棚
            PropMeshes.MonitorDesk(PropMeshes.Spot(t, "Bench", V(Q(w - 0.75f, 3.0f)), YawOf(sideV)), color);
            PropMeshes.MonitorDesk(PropMeshes.Spot(t, "Bench", V(Q(-w + 0.75f, 3.0f)), YawOf(-sideV)), color);
            PropMeshes.Shelf(PropMeshes.Spot(t, "Shelf", V(Q(w - 0.4f, d - 1.6f)), YawOf(sideV)), (int)room.Slot * 3 + 1);
            PropMeshes.Shelf(PropMeshes.Spot(t, "Shelf", V(Q(-w + 0.4f, d - 1.6f)), YawOf(-sideV)), (int)room.Slot * 3 + 2);

            // 床の装置の台（実験装置は Phase 3 以降。今は台と光の輪だけ）
            var pad = new MeshBuilder();
            pad.Prism(V(Q(0f, LabLayout.DeviceDepth + 1.2f)), 1.3f, 1.2f, 0.12f, 12);
            Palette.CreateMeshObject("DevicePad", pad.Build("DevicePad"), Palette.Trim, t);
            var padRing = new MeshBuilder();
            padRing.Prism(V(Q(0f, LabLayout.DeviceDepth + 1.2f), 0.12f), 1.1f, 1.1f, 0.015f, 12);
            Palette.CreateMeshObject("DevicePadRing", padRing.Build("DevicePadRing"), color, t, preparing ? 0.3f : 1.0f);

            var panels = new List<Vector3> { V(Q(0f, 2.5f), LabLayout.RoomHeight - 0.04f), V(Q(0f, 7f), LabLayout.RoomHeight - 0.04f) };
            LightPanels(t, "RoomLightPanels", panels, new Vector3(1.6f, 0.05f, 1.6f));
            PointLight(t, V(Q(0f, 5f), LabLayout.RoomHeight - 1.2f), 11f, 0.6f);

            var terminal = RoomTerminal.Build(t, room.Name, yaw, V(room.Device), color, "研究室の案内を見る（" + room.Name + "）", null, room.Id);
            terminal.SetRoof(new[] { roof });
            terminals.Add(terminal);
        }
    }
}
