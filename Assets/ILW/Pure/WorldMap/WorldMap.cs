using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Campus;
using ILW.EMBuilding.Layout;
using ILW.Lab.Layout;
using ILW.Learning.Core;

namespace ILW.WorldMap
{
    /// <summary>マップに出す施設。</summary>
    public enum MapFacility { Campus, AlgorithmLab, EMBuilding }

    /// <summary>場所の種類（マップの色分けに使う）。</summary>
    public enum MapPlaceKind { Hall, Corridor, Room, Elevator }

    /// <summary>マップで選べる場所 1 つと、テレポートで立つ位置。</summary>
    public sealed class MapPlace
    {
        internal MapPlace(string id, string name, MapPlaceKind kind, Box2 area, Vec2 stand, float yaw, bool preparing = false, Subject? subject = null, Vec2? door = null)
        {
            Id = id; Name = name; Kind = kind; Area = area; Stand = stand; Yaw = yaw; Preparing = preparing; Subject = subject; Door = door;
        }

        /// <summary>全施設で 1 つだけの名前（シーンをまたいで行き先を伝えるのに使う）。</summary>
        public string Id { get; }
        public string Name { get; }
        public MapPlaceKind Kind { get; }
        public Box2 Area { get; }
        /// <summary>立つ位置。部屋はドアの手前（部屋の外）。</summary>
        public Vec2 Stand { get; }
        /// <summary>立ったときの向き（度。部屋はドアの方）。</summary>
        public float Yaw { get; }
        /// <summary>まだ作っていない場所（部屋の前までは行ける）。</summary>
        public bool Preparing { get; }
        public Subject? Subject { get; }
        /// <summary>部屋のドアの中心（部屋だけ）。</summary>
        public Vec2? Door { get; }
        /// <summary>部屋の中ではなく、入口の前に着く。</summary>
        public bool ArrivesAtDoor => Kind == MapPlaceKind.Room;
        public override string ToString() => Id;
    }

    /// <summary>施設の 1 つの階。</summary>
    public sealed class MapFloor
    {
        internal MapFloor(int number, string name, float y, IReadOnlyList<MapPlace> places)
        {
            Number = number; Name = name; Y = y; Places = places;
            Bounds = places.Select(p => p.Area).Aggregate((a, b) => a.Union(b));
        }

        public int Number { get; }
        public string Name { get; }
        public string Label => Number + "階";
        /// <summary>床の高さ。</summary>
        public float Y { get; }
        public IReadOnlyList<MapPlace> Places { get; }
        public Box2 Bounds { get; }

        /// <summary>地図の上の点にある場所（無ければ null）。境の上では部屋を先に選ぶ。</summary>
        public MapPlace PlaceAt(Vec2 p) =>
            Places.Where(x => x.Area.Contains(p)).OrderBy(x => x.Kind == MapPlaceKind.Room ? 0 : 1).FirstOrDefault();
    }

    public sealed class FacilityMap
    {
        internal FacilityMap(MapFacility facility, string name, IReadOnlyList<MapFloor> floors) { Facility = facility; Name = name; Floors = floors; }

        public MapFacility Facility { get; }
        public string Name { get; }
        /// <summary>下の階から順。</summary>
        public IReadOnlyList<MapFloor> Floors { get; }
        public MapFloor Floor(int number) => Floors.Single(f => f.Number == number);
    }

    /// <summary>行き先（施設・階・場所）。</summary>
    public readonly struct MapDestination
    {
        internal MapDestination(FacilityMap facility, MapFloor floor, MapPlace place) { Facility = facility; Floor = floor; Place = place; }
        public FacilityMap Facility { get; }
        public MapFloor Floor { get; }
        public MapPlace Place { get; }
        /// <summary>画面に出す行き先の名前（階が 1 つだけの施設では階を書かない）。</summary>
        public string Title => Facility.Name + "　" + (Facility.Floors.Count > 1 ? Floor.Label + "　" : "") + Place.Name;
    }

    /// <summary>
    /// 全施設の地図（設計：docs/PLATFORM_DESIGN.md §9）。建物の配置データから作るので、部屋が増えればマップも自動で増える。
    /// 立つ位置は配置で決まった点だけ（壁の中や物の上に出ない。テストで全部の行き先を確かめる）。
    /// </summary>
    public sealed class WorldMapData
    {
        /// <summary>部屋の前に立つときの、ドアからの距離。</summary>
        public const float DoorDistance = 1.3f;
        public const string CampusName = "キャンパス", LabName = "ALGORITHM LAB", EMName = "電磁気学研究棟";

        private readonly Dictionary<string, MapDestination> byId = new Dictionary<string, MapDestination>(StringComparer.Ordinal);

        private WorldMapData(IReadOnlyList<FacilityMap> facilities)
        {
            Facilities = facilities;
            foreach (var f in facilities)
            foreach (var l in f.Floors)
            foreach (var p in l.Places)
            {
                if (byId.ContainsKey(p.Id)) throw new ArgumentException("行き先 " + p.Id + " が2回ある。");
                byId[p.Id] = new MapDestination(f, l, p);
            }
        }

        public IReadOnlyList<FacilityMap> Facilities { get; }
        public IEnumerable<MapDestination> Destinations => byId.Values;
        public FacilityMap Facility(MapFacility f) => Facilities.FirstOrDefault(x => x.Facility == f);
        public bool TryFind(string id, out MapDestination destination)
        {
            destination = default;
            return id != null && byId.TryGetValue(id, out destination);
        }

        /// <param name="lab">LAB の配置（データが読めないときは null：LAB は地図に出さない）。</param>
        /// <param name="labPreparing">準備中の研究室か。</param>
        public static WorldMapData Build(CampusPlan campus, LabPlan lab, Func<string, bool> labPreparing, EMBuildingPlan em)
        {
            if (campus == null) throw new ArgumentNullException(nameof(campus));
            if (em == null) throw new ArgumentNullException(nameof(em));
            var list = new List<FacilityMap> { Campus(campus) };
            if (lab != null) list.Add(Lab(lab, labPreparing ?? (_ => false)));
            list.Add(EM(em));
            return new WorldMapData(list);
        }

        private static Vec2 InFront(Vec2 door, Direction into) => door - Directions.Unit(into) * DoorDistance;

        private static FacilityMap Campus(CampusPlan plan)
        {
            var places = new List<MapPlace> { new MapPlace("campus.lobby", "ロビー", MapPlaceKind.Hall, plan.Lobby, plan.Spawn, plan.SpawnYaw) };
            foreach (var w in plan.Wings)
            {
                var key = "campus." + w.Subject.ToString().ToLowerInvariant();
                places.Add(new MapPlace(key, w.Name, MapPlaceKind.Corridor, w.Corridor,
                    w.Entrance + Directions.Unit(w.Outward) * 2f, Directions.Yaw(w.Outward), false, w.Subject));
                // 部屋の番号ではなく単元の名前を ID にする（部屋が増えて並びが変わっても同じ行き先を指す）
                foreach (var r in w.Rooms)
                    places.Add(new MapPlace(key + "." + r.Unit, r.Name, MapPlaceKind.Room, r.Area, InFront(r.Door, r.Into), r.StageYaw, false, w.Subject, r.Door));
            }
            return new FacilityMap(MapFacility.Campus, CampusName, new[] { new MapFloor(1, CampusName, 0f, places) });
        }

        private static FacilityMap Lab(LabPlan plan, Func<string, bool> preparing)
        {
            var places = new List<MapPlace> { new MapPlace("lab.lobby", "ロビー", MapPlaceKind.Hall, plan.Lobby, plan.Spawn, plan.SpawnYaw) };
            foreach (var r in plan.Rooms)
                places.Add(new MapPlace("lab." + r.Id, r.Name, MapPlaceKind.Room, r.Area, InFront(r.Door, r.Into), r.StageYaw, preparing(r.Id), Learning.Core.Subject.Information, r.Door));
            return new FacilityMap(MapFacility.AlgorithmLab, LabName, new[] { new MapFloor(1, LabName, 0f, places) });
        }

        private static FacilityMap EM(EMBuildingPlan plan)
        {
            var floors = plan.Floors.OrderBy(f => f.Number).Select(f =>
            {
                var key = "em." + f.Number + ".";
                return new MapFloor(f.Number, f.RoomName, EMBuildingLayout.FloorY(f.Number), new[]
                {
                    new MapPlace(key + "hall", "ホール", MapPlaceKind.Hall, plan.Hall, plan.Spawn, plan.SpawnYaw),
                    new MapPlace(key + "elevator", "エレベーター", MapPlaceKind.Elevator, plan.Elevator, plan.ElevatorStand, 180f),
                    new MapPlace(key + "room", f.RoomName, MapPlaceKind.Room, plan.Room, InFront(plan.RoomDoor, Direction.East), Directions.Yaw(Direction.East),
                        !f.Open, Learning.Core.Subject.Physics, plan.RoomDoor),
                });
            }).ToList();
            return new FacilityMap(MapFacility.EMBuilding, EMName, floors);
        }
    }
}
