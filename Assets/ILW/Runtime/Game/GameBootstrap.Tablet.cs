using System.Collections.Generic;
using System.Linq;
using ILW.Campus;
using ILW.EMBuilding.Layout;
using ILW.Lab.Content;
using ILW.Lab.Layout;
using ILW.Tablet;
using ILW.Visualization.Audio;
using ILW.World;
using ILW.WorldMap;
using UnityEngine;

namespace ILW.Game
{
    /// <summary>ゲームパッド（G キー）とテレポート。設計：docs/PLATFORM_DESIGN.md §9。</summary>
    public sealed partial class GameBootstrap
    {
        /// <summary>次に読み込むシーンで立つ行き先（<see cref="Arrival.Teleport"/> のとき。使ったら null に戻す）。</summary>
        public static string NextDestination { get; set; }

        public TabletPanel Tablet { get; private set; }
        public MapApp MapApp { get; private set; }

        private WorldMapData worldMap;
        /// <summary>全施設の地図（最初に使うときに作る）。</summary>
        public WorldMapData WorldMap => worldMap ?? (worldMap = BuildWorldMap());

        /// <summary>テレポートで着いたときに出すお知らせ（画面ができてから出す）。</summary>
        private string arrivalNotice;

        private WorldMapData BuildWorldMap()
        {
            var campus = Plan ?? PlanCampus();
            var lab = LabPlan;
            var rooms = LabRooms;
            if (lab == null)
            {
                try
                {
                    rooms = ParseLabRooms();
                    if (rooms.Count > 0) lab = LabLayout.Plan(rooms.Select(r => r.ToSpec()));
                    else Debug.LogWarning("[ILW] 研究室データが無いので、ALGORITHM LAB をマップに出さない。");
                }
                catch (LabContentException e)
                {
                    Debug.LogWarning("[ILW] 研究室データが読めないので、ALGORITHM LAB をマップに出さない：" + string.Join("／", e.Problems));
                }
            }
            var preparing = new HashSet<string>(rooms.Where(r => r.IsPreparing).Select(r => r.Id));
            return WorldMapData.Build(campus, lab, preparing.Contains, EMPlan ?? EMBuildingLayout.Plan());
        }

        private void BuildTablet()
        {
            Tablet = TabletPanel.Create();
            MapApp = new MapApp(() => WorldMap, Here);
            MapApp.TeleportRequested += d => TeleportTo(d.Place.Id);
            Tablet.Register(MapApp);
            Tablet.CloseRequested += CloseTablet;
        }

        private MapFacility HereFacility => CurrentFacility == Facility.Campus ? MapFacility.Campus
            : CurrentFacility == Facility.EMBuilding ? MapFacility.EMBuilding : MapFacility.AlgorithmLab;

        private MapHere Here()
        {
            var p = Motor.transform.position;
            return new MapHere(HereFacility, EM != null ? EM.VisibleFloor : 1, new Vec2(p.x, p.z), Motor.transform.eulerAngles.y);
        }

        /// <summary>ゲームパッドを開く（歩いているときだけ。教材・コードの入力・メニューの間は開かない）。</summary>
        public void OpenTablet()
        {
            if (States.State != GameState.Exploring || LeavingTo != null) return;
            States.OpenTablet();
        }

        public void CloseTablet()
        {
            if (States.State != GameState.UsingTablet || LeavingTo != null) return;
            States.CloseTablet();
        }

        /// <summary>ゲームパッドの画面を、状態に合わせて出す・しまう。</summary>
        private void ApplyTabletState(GameState to)
        {
            if (to == GameState.UsingTablet) { Tablet.Open(); Sfx.Play(Sfx.Kind.Open); }
            else if (Tablet.IsOpen) Tablet.Close();
        }

        private void UpdateTablet()
        {
            if (!ReadDeviceInput || LeavingTo != null) return;
            if (input.TabletPressed) CloseTablet();
            else if (input.BackPressed && !Tablet.Back()) CloseTablet();
        }

        /// <summary>
        /// 行き先へ移る。同じ施設ならその場で、ほかの施設ならシーンを切り替えてから行き先に立つ。
        /// 行き先が無ければ何もせず知らせる。
        /// </summary>
        public bool TeleportTo(string placeId)
        {
            if ((States.State != GameState.Exploring && States.State != GameState.UsingTablet) || LeavingTo != null) return false;
            if (!WorldMap.TryFind(placeId, out var d))
            {
                Hud.ShowNotice("行き先が見つかりません：" + placeId);
                return false;
            }
            CloseTablet();
            if (d.Facility.Facility != HereFacility)
            {
                NextDestination = placeId;
                Leave(SceneOf(d.Facility.Facility), Arrival.Teleport);
                return true;
            }
            if (EM != null) EM.ShowFloor(d.Floor.Number);
            Motor.Teleport(StandOf(d), d.Place.Yaw);
            CameraRig.SetYaw(d.Place.Yaw);
            CameraRig.SnapNow();
            Interactor.Refresh();
            Sfx.Play(Sfx.Kind.Door);
            Hud.ShowNotice(ArrivalText(d));
            return true;
        }

        private static string SceneOf(MapFacility f) => f == MapFacility.Campus ? CampusScene : f == MapFacility.EMBuilding ? EMScene : LabScene;
        private static Vector3 StandOf(MapDestination d) => CampusBuilder.V(d.Place.Stand, d.Floor.Y);
        private static string ArrivalText(MapDestination d) =>
            d.Title.Replace("　", " ") + (d.Place.ArrivesAtDoor ? "の前に着きました" : "に着きました") + (d.Place.Preparing ? "（準備中）" : "");

        /// <summary>シーンを組み立てたあと、テレポートの行き先を立つ位置にする（プレイヤーを作る前に呼ぶ）。</summary>
        private void ApplyArrivalDestination()
        {
            var id = NextDestination;
            NextDestination = null;
            if (ArrivedAs != Arrival.Teleport) return;
            if (!WorldMap.TryFind(id, out var d) || d.Facility.Facility != HereFacility)
            {
                Debug.LogWarning("[ILW] テレポートの行き先 " + id + " がこの施設に無いので、入口に立つ。");
                arrivalNotice = "行き先が見つからないので、入口に着きました";
                return;
            }
            if (EM != null) EM.ShowFloor(d.Floor.Number);
            spawnPosition = StandOf(d);
            spawnYaw = d.Place.Yaw;
            arrivalNotice = ArrivalText(d);
        }
    }
}
