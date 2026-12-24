using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Campus;
using ILW.EMBuilding.Layout;
using ILW.Player;
using ILW.Visualization.LowPoly;
using UnityEngine;
using static ILW.World.CampusBuilder;

namespace ILW.World
{
    /// <summary>組み立てた電磁気学研究棟（階・エレベーター・実験装置）。</summary>
    public sealed class EMBuildingWorld : MonoBehaviour
    {
        public EMBuildingPlan Plan { get; internal set; }
        /// <summary>階ごとのまとまり（いる階だけを出す。Web 版を軽くするため）。添字は階−1。</summary>
        public IReadOnlyList<Transform> FloorRoots { get; internal set; }
        /// <summary>階ごとのエレベーターの操作盤。添字は階−1。</summary>
        public IReadOnlyList<Interactable> ElevatorPanels { get; internal set; }
        /// <summary>入れる階の実験装置（端末）。入れない階は無い。</summary>
        public IReadOnlyList<RoomTerminal> Terminals { get; internal set; }
        /// <summary>今出している階。</summary>
        public int VisibleFloor { get; private set; }

        public RoomTerminal TerminalOf(int floor) => Terminals.Single(t => t.Label == Plan.Floor(floor).RoomName);
        /// <summary>端末のある階。</summary>
        public EMFloor FloorOf(RoomTerminal terminal) => Plan.Floors.Single(f => f.RoomName == terminal.Label);

        /// <summary>階 n だけを出す（ほかの階の形と当たり判定は消す）。</summary>
        public void ShowFloor(int number)
        {
            EMBuildingLayout.FloorY(number); // 範囲の確認
            for (var i = 0; i < FloorRoots.Count; i++) FloorRoots[i].gameObject.SetActive(i == number - 1);
            VisibleFloor = number;
        }
    }

    /// <summary>
    /// 電磁気学研究棟の建物をコードで組み立てる（設計：docs/EM_BUILDING_DESIGN.md §2）。配置は <see cref="EMBuildingLayout"/> に従う。
    /// 明るい実験棟：白い壁と灰色の床、案内の光は橙色（電磁気の色）。どの階も同じ間取りで、階ごとに高さを変えて重ねる。
    /// まだ作っていない階の実験室は、ガラス戸を閉じて「準備中」の札を出す（隠さない）。
    /// </summary>
    public static class EMBuildingBuilder
    {
        private static readonly Color FloorA = new Color(0.66f, 0.67f, 0.69f);
        private static readonly Color FloorB = new Color(0.60f, 0.61f, 0.63f);
        private static readonly Color RoomFloorA = new Color(0.52f, 0.58f, 0.62f);
        private static readonly Color RoomFloorB = new Color(0.48f, 0.54f, 0.58f);
        private static readonly Color CarFloor = new Color(0.36f, 0.38f, 0.42f);
        private static readonly Color WallColor = new Color(0.90f, 0.90f, 0.88f);
        private static readonly Color Dark = new Color(0.12f, 0.14f, 0.18f);
        public static Color Accent => EMAccent;
        public const float ExitDoorHeight = 3.0f;
        /// <summary>実験台の天板の高さ（m）。</summary>
        public const float BenchTop = 0.9f;

        public static EMBuildingWorld Build(EMBuildingPlan plan)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            var root = new GameObject("EMBuilding");
            var world = root.AddComponent<EMBuildingWorld>();
            world.Plan = plan;
            var t = root.transform;
            BuildLights(t);
            var roots = new List<Transform>();
            var panels = new List<Interactable>();
            var terminals = new List<RoomTerminal>();
            foreach (var floor in plan.Floors)
            {
                var f = Group(t, "Floor" + floor.Number);
                f.localPosition = new Vector3(0f, EMBuildingLayout.FloorY(floor.Number), 0f);
                BuildHall(f, plan, floor);
                panels.Add(BuildElevator(f, plan, floor));
                var terminal = BuildRoom(f, plan, floor);
                if (terminal != null) terminals.Add(terminal);
                roots.Add(f);
            }
            world.FloorRoots = roots;
            world.ElevatorPanels = panels;
            world.Terminals = terminals;
            world.ShowFloor(1);
            return world;
        }

        /// <summary>案内板の文（各階のエレベーターの横）。作っていない階は「準備中」と段階を書く。</summary>
        public static string DirectoryText(EMBuildingPlan plan)
        {
            var lines = plan.Floors.OrderByDescending(f => f.Number).Select(f =>
                "<b>" + f.Label + "</b>  " + f.RoomName + (f.Open ? "" : "  <color=#9AA4B0>準備中・Phase " + f.Phase + "</color>"));
            return "<size=120%>電磁気学研究棟 フロア案内</size>\n" + string.Join("\n", lines);
        }

        public static string PreparingText(EMFloor floor) => "準備中（Phase " + floor.Phase + " で公開）";

        private static void BuildHall(Transform f, EMBuildingPlan plan, EMFloor floor)
        {
            var t = Group(f, "Hall");
            var L = plan.Hall;
            var H = EMBuildingLayout.CeilingHeight;
            Floor(t, "HallFloor", L, FloorA, FloorB, 2f);
            var walls = new MeshBuilder();
            var cols = Group(t, "Colliders");
            WallLine(walls, cols, new Vec2(L.MinX, L.MaxZ), new Vec2(L.MaxX, L.MaxZ), H,
                new[] { new Gap(plan.ElevatorDoor.X - L.MinX, EMBuildingLayout.ElevatorDoorWidth, DoorHeight) });
            WallLine(walls, cols, new Vec2(L.MinX, L.MinZ), new Vec2(L.MinX, L.MaxZ), H);
            WallLine(walls, cols, new Vec2(L.MaxX, L.MinZ), new Vec2(L.MaxX, L.MaxZ), H,
                new[] { new Gap(plan.RoomDoor.Z - L.MinZ, EMBuildingLayout.DoorWidth, DoorHeight) });
            WallLine(walls, cols, new Vec2(L.MinX, L.MinZ), new Vec2(L.MaxX, L.MinZ), H,
                floor.Number == 1 ? new[] { new Gap(plan.Exit.X - L.MinX, EMBuildingLayout.ExitWidth, ExitDoorHeight) } : null);
            Palette.CreateMeshObject("Walls", walls.Build("EMHallWalls"), WallColor, t);
            Roof(t, "HallCeiling", L, H);

            // 壁の腰の橙色の帯（電磁気学研究棟の色）
            var band = new MeshBuilder();
            const float inset = WallThickness / 2f + 0.02f;
            band.Box(new Vector3(L.MinX + inset, 1.0f, L.Center.Z), new Vector3(0.03f, 0.08f, L.Depth));
            band.Box(new Vector3((L.MinX + plan.ElevatorDoor.X - 1.2f) / 2f, 1.0f, L.MaxZ - inset), new Vector3(plan.ElevatorDoor.X - 1.2f - L.MinX, 0.08f, 0.03f));
            band.Box(new Vector3((L.MaxX + plan.ElevatorDoor.X + 1.2f) / 2f, 1.0f, L.MaxZ - inset), new Vector3(L.MaxX - plan.ElevatorDoor.X - 1.2f, 0.08f, 0.03f));
            Palette.CreateMeshObject("Band", band.Build("EMHallBand"), Accent, t, 0.6f);

            // 階の番号（エレベーターの扉の上）と案内板
            SignBoard(t, "FloorNumber", floor.Label, new Vector3(plan.ElevatorDoor.X, DoorHeight + 0.55f, L.MaxZ - inset - 0.04f),
                Vector3.back, new Vector2(1.4f, 0.6f), Accent, 0.1f);
            SignBoard(t, "Directory", DirectoryText(plan), new Vector3(-4.6f, 1.9f, L.MaxZ - inset - 0.04f),
                Vector3.back, new Vector2(5.4f, 1.9f), Accent, 0.06f);
            // 実験室の扉の上の名前（ホールから読む）
            SignBoard(t, "RoomSign", floor.RoomName + (floor.Open ? "" : "\n<size=70%>" + PreparingText(floor) + "</size>"),
                new Vector3(L.MaxX - inset - 0.04f, DoorHeight + 0.55f, plan.RoomDoor.Z), Vector3.left, new Vector2(3.4f, 0.7f), Accent, 0.06f);

            if (floor.Number == 1)
            {
                SignText(t, "BuildingName", "電磁気学研究棟", new Vector3(5.0f, 2.75f, L.MaxZ - inset - 0.03f), Vector3.back, 0.12f, Dark);
                SignText(t, "BuildingNameEn", "Electromagnetism Building", new Vector3(5.0f, 2.05f, L.MaxZ - inset - 0.03f), Vector3.back, 0.05f, Dark);
                BuildExit(t, plan);
                foreach (var x in new[] { -6.5f, 6.5f })
                    PropMeshes.Bench(PropMeshes.Spot(t, "Bench", new Vector3(x, 0f, L.MinZ + 1.0f), 180f));
            }
            PropMeshes.Plant(PropMeshes.Spot(t, "Plant", new Vector3(L.MinX + 0.9f, 0f, L.MaxZ - 0.9f), 0f));
            PropMeshes.Plant(PropMeshes.Spot(t, "Plant", new Vector3(L.MaxX - 0.9f, 0f, L.MaxZ - 0.9f), 0f));

            var lights = new List<Vector3>();
            for (var x = L.MinX + 3f; x <= L.MaxX - 3f + 1e-3f; x += 6f)
                for (var z = L.MinZ + 3f; z <= L.MaxZ - 3f + 1e-3f; z += 6f)
                    lights.Add(new Vector3(x, H - 0.04f, z));
            LightPanels(t, "HallLightPanels", lights, new Vector3(2.0f, 0.05f, 0.7f));
            PointLight(t, new Vector3(-4f, H - 0.8f, -1f), 14f, 0.5f);
            PointLight(t, new Vector3(4f, H - 0.8f, -1f), 14f, 0.5f);
        }

        /// <summary>1 階の出口（ガラス戸。近づくと「キャンパスに戻りますか？」を出す：Game Core）。</summary>
        private static void BuildExit(Transform parent, EMBuildingPlan plan)
        {
            var t = Group(parent, "Exit");
            var e = plan.Exit;
            var w = EMBuildingLayout.ExitWidth;
            var glass = new MeshBuilder();
            glass.Box(new Vector3(e.X - w / 4f, ExitDoorHeight / 2f, e.Z), new Vector3(w / 2f - 0.06f, ExitDoorHeight - 0.1f, 0.05f));
            glass.Box(new Vector3(e.X + w / 4f, ExitDoorHeight / 2f, e.Z), new Vector3(w / 2f - 0.06f, ExitDoorHeight - 0.1f, 0.05f));
            Palette.CreateMeshObject("Glass", glass.Build("EMExitGlass"), Glass, t, 0.3f);
            var col = t.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(e.X, ExitDoorHeight / 2f, e.Z);
            col.size = new Vector3(w, ExitDoorHeight, WallThickness);
            var mat = new MeshBuilder();
            mat.Box(new Vector3(e.X, 0.01f, e.Z + 0.9f), new Vector3(w, 0.02f, 1.4f));
            Palette.CreateMeshObject("Mat", mat.Build("EMExitMat"), Dark, t);
            SignBoard(t, "ExitSign", "出口：キャンパス（ロビー）へ", new Vector3(e.X, ExitDoorHeight + 0.35f, e.Z + WallThickness / 2f + 0.05f),
                Vector3.forward, new Vector2(3.0f, 0.45f), ExitGreen, 0.05f);
        }

        /// <summary>エレベーターのかご（扉は開いたまま）と操作盤。調べると階を選ぶ画面を出す（出すのは Game Core）。</summary>
        private static Interactable BuildElevator(Transform f, EMBuildingPlan plan, EMFloor floor)
        {
            var t = Group(f, "Elevator");
            var c = plan.Elevator;
            var H = EMBuildingLayout.CeilingHeight;
            Floor(t, "CarFloor", c, CarFloor, CarFloor, 1f);
            var walls = new MeshBuilder();
            var cols = Group(t, "Colliders");
            WallLine(walls, cols, new Vec2(c.MinX, c.MaxZ), new Vec2(c.MaxX, c.MaxZ), H);
            WallLine(walls, cols, new Vec2(c.MinX, c.MinZ), new Vec2(c.MinX, c.MaxZ), H);
            WallLine(walls, cols, new Vec2(c.MaxX, c.MinZ), new Vec2(c.MaxX, c.MaxZ), H);
            Palette.CreateMeshObject("Walls", walls.Build("EMCarWalls"), new Color(0.70f, 0.72f, 0.76f), t);
            Roof(t, "CarCeiling", c, H);
            // 開いた扉（左右の戸袋に寄せた金属の板）
            var doors = new MeshBuilder();
            var half = EMBuildingLayout.ElevatorDoorWidth / 2f;
            doors.Box(new Vector3(plan.ElevatorDoor.X - half - 0.3f, DoorHeight / 2f, plan.ElevatorDoor.Z + 0.22f), new Vector3(0.6f, DoorHeight, 0.05f));
            doors.Box(new Vector3(plan.ElevatorDoor.X + half + 0.3f, DoorHeight / 2f, plan.ElevatorDoor.Z + 0.22f), new Vector3(0.6f, DoorHeight, 0.05f));
            Palette.CreateMeshObject("Doors", doors.Build("EMCarDoors"), Palette.Metal, t);
            LightPanels(t, "CarLight", new[] { new Vector3(c.Center.X, H - 0.04f, c.Center.Z) }, new Vector3(1.6f, 0.05f, 1.6f));
            PointLight(t, new Vector3(c.Center.X, H - 0.6f, c.Center.Z), 5f, 0.5f);

            // 操作盤（奥の壁）
            var panelPos = new Vector3(c.Center.X + 0.9f, 1.25f, c.MaxZ - WallThickness / 2f - 0.04f);
            var p = new MeshBuilder();
            p.Box(panelPos, new Vector3(0.42f, 0.8f, 0.05f));
            Palette.CreateMeshObject("Panel", p.Build("EMCarPanel"), Dark, t);
            var buttons = new MeshBuilder();
            var lit = new MeshBuilder();
            for (var n = 1; n <= EMBuildingLayout.FloorCount; n++)
                (n == floor.Number ? lit : buttons).Box(panelPos + new Vector3(0f, -0.3f + (n - 1) * 0.14f, -0.03f), new Vector3(0.1f, 0.08f, 0.02f));
            Palette.CreateMeshObject("Buttons", buttons.Build("EMCarButtons"), Palette.Trim, t);
            Palette.CreateMeshObject("ButtonLit", lit.Build("EMCarButtonLit"), Accent, t, 1.6f);
            SignText(t, "PanelLabel", "階を選ぶ", panelPos + new Vector3(0f, 0.55f, -0.03f), Vector3.back, 0.05f, Dark);
            var focus = new GameObject("PanelFocus");
            focus.transform.SetParent(t, false);
            focus.transform.localPosition = new Vector3(panelPos.x, 0f, panelPos.z - 0.4f);
            var it = focus.AddComponent<Interactable>();
            it.Prompt = "エレベーターで階を移る（今：" + floor.Label + "）";
            it.Range = 2.2f;
            return it;
        }

        /// <summary>実験室：床・壁・天井・実験台・装置の端末（入れない階は端末を置かず、ガラス戸で閉じる）。</summary>
        private static RoomTerminal BuildRoom(Transform f, EMBuildingPlan plan, EMFloor floor)
        {
            var t = Group(f, "Room");
            var R = plan.Room;
            var H = EMBuildingLayout.CeilingHeight;
            Floor(t, "RoomFloor", R, RoomFloorA, RoomFloorB, 1.5f);
            var walls = new MeshBuilder();
            var cols = Group(t, "Colliders");
            WallLine(walls, cols, new Vec2(R.MinX, R.MaxZ), new Vec2(R.MaxX, R.MaxZ), H);
            WallLine(walls, cols, new Vec2(R.MinX, R.MinZ), new Vec2(R.MaxX, R.MinZ), H);
            WallLine(walls, cols, new Vec2(R.MaxX, R.MinZ), new Vec2(R.MaxX, R.MaxZ), H);
            Palette.CreateMeshObject("Walls", walls.Build("EMRoomWalls"), WallColor, t);
            var ceiling = Roof(t, "RoomCeiling", R, H);
            const float inset = WallThickness / 2f + 0.02f;

            // 奥の壁：実験室の名前と扱う内容
            SignBoard(t, "NameBoard", floor.RoomName + "\n<size=55%>" + floor.Topics + (floor.Open ? "" : "\n" + PreparingText(floor)) + "</size>",
                new Vector3(R.MaxX - inset - 0.04f, 2.5f, R.Center.Z), Vector3.left, new Vector2(6.0f, 1.4f), Accent, 0.08f);
            PropMeshes.Shelf(PropMeshes.Spot(t, "Shelf", new Vector3(R.MinX + 3f, 0f, R.MaxZ - 0.4f), 180f), floor.Number * 3 + 1);
            PropMeshes.Shelf(PropMeshes.Spot(t, "Shelf", new Vector3(R.MinX + 5f, 0f, R.MaxZ - 0.4f), 180f), floor.Number * 3 + 2);
            PropMeshes.MonitorDesk(PropMeshes.Spot(t, "Desk", new Vector3(R.MaxX - 2.5f, 0f, R.MinZ + 0.6f), 0f), Accent);

            var lights = new List<Vector3>();
            for (var x = R.MinX + 3f; x <= R.MaxX - 3f + 1e-3f; x += 6f)
                for (var z = R.MinZ + 3f; z <= R.MaxZ - 3f + 1e-3f; z += 6f)
                    lights.Add(new Vector3(x, H - 0.04f, z));
            LightPanels(t, "RoomLightPanels", lights, new Vector3(1.6f, 0.05f, 1.6f));
            PointLight(t, new Vector3(R.Center.X, H - 0.8f, R.Center.Z), 14f, 0.6f);

            BuildBench(t, plan, floor.Open);
            if (!floor.Open)
            {
                // 閉じたガラス戸（扉の穴をふさぐ）
                var d = plan.RoomDoor;
                var w = EMBuildingLayout.DoorWidth;
                var glass = new MeshBuilder();
                glass.Box(new Vector3(d.X, DoorHeight / 2f, d.Z), new Vector3(0.05f, DoorHeight - 0.05f, w - 0.05f));
                Palette.CreateMeshObject("ClosedDoor", glass.Build("EMClosedDoor"), Glass, t, 0.3f);
                var col = new GameObject("ClosedDoorCollider");
                col.transform.SetParent(t, false);
                var box = col.AddComponent<BoxCollider>();
                box.center = new Vector3(d.X, DoorHeight / 2f, d.Z);
                box.size = new Vector3(WallThickness, DoorHeight, w);
                SignBoard(t, "ClosedSign", PreparingText(floor), new Vector3(d.X - WallThickness / 2f - 0.06f, 1.5f, d.Z),
                    Vector3.left, new Vector2(1.4f, 0.4f), Accent, 0.04f);
                return null;
            }

            // 装置の端末（実験台の扉側。調べると実験を選ぶ画面を出す）
            var terminal = RoomTerminal.Build(t, floor.RoomName, 90f,
                new Vector3(plan.Bench.X - EMBuildingLayout.BenchDepth / 2f - 0.9f, 0f, plan.Bench.Z), Accent,
                "実験装置を使う（" + floor.RoomName + "）", null, null);
            terminal.SetRoof(new[] { ceiling });
            return terminal;
        }

        /// <summary>実験台：天板の上に方眼の盤（60 cm × 40 cm を 3D では 2 倍）。入れない階は布をかけた台だけ。</summary>
        private static void BuildBench(Transform t, EMBuildingPlan plan, bool open)
        {
            var b = plan.Bench;
            var depth = EMBuildingLayout.BenchDepth;
            var width = EMBuildingLayout.BenchWidth;
            const float top = BenchTop;
            var desk = new MeshBuilder();
            desk.Box(new Vector3(b.X, top - 0.03f, b.Z), new Vector3(depth, 0.06f, width));
            foreach (var dx in new[] { -1f, 1f })
                foreach (var dz in new[] { -1f, 1f })
                    desk.Box(new Vector3(b.X + dx * (depth / 2f - 0.08f), (top - 0.06f) / 2f, b.Z + dz * (width / 2f - 0.08f)), new Vector3(0.08f, top - 0.06f, 0.08f));
            Palette.CreateMeshObject("Bench", desk.Build("EMBench"), Palette.Metal, t);
            var col = new GameObject("BenchCollider");
            col.transform.SetParent(t, false);
            var box = col.AddComponent<BoxCollider>();
            box.center = new Vector3(b.X, top / 2f, b.Z);
            box.size = new Vector3(depth, top, width);
            if (!open)
            {
                var cloth = new MeshBuilder();
                cloth.Box(new Vector3(b.X, top + 0.02f, b.Z), new Vector3(depth + 0.04f, 0.04f, width + 0.04f));
                Palette.CreateMeshObject("Cloth", cloth.Build("EMBenchCloth"), new Color(0.40f, 0.44f, 0.50f), t);
                return;
            }
            // 盤（60 cm × 40 cm、3D では 1.2 m × 0.8 m。x が盤の横＝部屋の z）
            var board = new MeshBuilder();
            board.Box(new Vector3(b.X, top + 0.01f, b.Z), new Vector3(0.8f, 0.02f, 1.2f));
            Palette.CreateMeshObject("Board", board.Build("EMBoard"), new Color(0.94f, 0.95f, 0.96f), t);
            var grid = new MeshBuilder();
            for (var i = 0; i <= 6; i++) grid.Box(new Vector3(b.X, top + 0.021f, b.Z - 0.6f + i * 0.2f), new Vector3(0.8f, 0.002f, 0.006f));
            for (var i = 0; i <= 4; i++) grid.Box(new Vector3(b.X - 0.4f + i * 0.2f, top + 0.021f, b.Z), new Vector3(0.006f, 0.002f, 1.2f));
            Palette.CreateMeshObject("Grid", grid.Build("EMBoardGrid"), new Color(0.62f, 0.68f, 0.76f), t);
        }
    }
}
