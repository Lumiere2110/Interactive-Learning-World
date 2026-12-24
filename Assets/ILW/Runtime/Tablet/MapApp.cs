using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Campus;
using ILW.LearningUI;
using ILW.WorldMap;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.Tablet
{
    /// <summary>今いる場所（マップに印を出す）。</summary>
    public readonly struct MapHere
    {
        public MapHere(MapFacility facility, int floor, Vec2 position, float yaw) { Facility = facility; Floor = floor; Position = position; Yaw = yaw; }
        public MapFacility Facility { get; }
        public int Floor { get; }
        public Vec2 Position { get; }
        public float Yaw { get; }
    }

    /// <summary>
    /// マップのアプリ：施設と階を選ぶと模型を出し、場所を押すと「テレポートする」かを聞く。
    /// 移動そのものは行わず、<see cref="TeleportRequested"/> で行き先を知らせるだけ。
    /// </summary>
    public sealed class MapApp : ITabletApp, IDisposable
    {
        private readonly Func<WorldMapData> data;
        private readonly Func<MapHere> here;
        private WorldMapData map;
        private MapPlace pending;
        private RectTransform side, floorArea, confirm;
        private Text confirmText, confirmNote, status;
        private readonly Dictionary<MapFacility, Button> facilityButtons = new Dictionary<MapFacility, Button>();

        public MapApp(Func<WorldMapData> data, Func<MapHere> here)
        {
            this.data = data ?? throw new ArgumentNullException(nameof(data));
            this.here = here ?? throw new ArgumentNullException(nameof(here));
        }

        public const string AppId = "map";
        public string Id => AppId;
        public string Title => "マップ";
        public string Description => "場所を見る・テレポートする";

        /// <summary>「はい」が押された。</summary>
        public event Action<MapDestination> TeleportRequested;

        public MapModelView Model { get; private set; }
        public FacilityMap Facility { get; private set; }
        public MapFloor Floor { get; private set; }
        /// <summary>テレポートするかを聞いている場所（聞いていなければ null）。</summary>
        public MapPlace Pending => pending;
        public string ConfirmText => confirmText.text;
        public string ConfirmNote => confirmNote.text;

        public void DrawIcon(RectTransform icon)
        {
            void Part(float x0, float y0, float x1, float y1, Color c) =>
                UiKit.CreatePanel("Part", icon, new Vector2(x0, y0), new Vector2(x1, y1), Vector2.zero, Vector2.zero, c);
            var paper = new Color(0.90f, 0.93f, 0.96f);
            Part(0.14f, 0.14f, 0.48f, 0.46f, paper);
            Part(0.14f, 0.54f, 0.48f, 0.86f, paper);
            Part(0.56f, 0.14f, 0.86f, 0.86f, paper);
            Part(0.64f, 0.52f, 0.78f, 0.66f, new Color(1f, 0.25f, 0.25f));
        }

        public void Build(RectTransform content)
        {
            var w = UiKit.Pick(300f, 200f);
            var pad = UiKit.Pick(16f, 8f);
            side = UiKit.CreateRect("Side", content, Vector2.zero, new Vector2(0, 1), new Vector2(pad, pad), new Vector2(pad + w, -pad));
            UiKit.MakeColumn(side, UiKit.Pick(8f, 5f));
            floorArea = null;

            var foot = UiKit.Pick(44f, 34f);
            var area = UiKit.CreateRect("ModelArea", content, Vector2.zero, Vector2.one, new Vector2(w + 2 * pad, foot + pad), new Vector2(-pad, -pad));
            Model = MapModelView.Create(area);
            Model.Clicked += Ask;
            status = UiKit.CreateText("Status", content, "", UiKit.Pick(22, 20), UiKit.SubTextColor, TextAnchor.MiddleLeft,
                Vector2.zero, new Vector2(1, 0), new Vector2(w + 2 * pad, 4), new Vector2(-pad, foot));

            // テレポートの確認（後ろの地図を押せないようにふさぐ）
            var shade = UiKit.CreatePanel("Confirm", content, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.6f));
            confirm = shade.rectTransform;
            var c = new Vector2(0.5f, 0.5f);
            var hw = UiKit.Pick(420f, 320f);
            var hh = UiKit.Pick(190f, 152f);
            var box = UiKit.CreatePanel("Box", confirm, c, c, new Vector2(-hw, -hh), new Vector2(hw, hh), new Color(0.13f, 0.18f, 0.26f, 1f));
            confirmText = UiKit.CreateText("Question", box.transform, "", UiKit.Pick(30, 24), UiKit.TextColor, TextAnchor.MiddleCenter,
                new Vector2(0, 0.56f), Vector2.one, new Vector2(20, 0), new Vector2(-20, -14));
            confirmNote = UiKit.CreateText("Note", box.transform, "", 20, UiKit.SubTextColor, TextAnchor.MiddleCenter,
                new Vector2(0, 0.36f), new Vector2(1, 0.56f), new Vector2(20, 0), new Vector2(-20, 0));
            Answer(box.transform, "Teleport_Yes", "はい", 0.08f, 0.48f, Accept, true);
            Answer(box.transform, "Teleport_No", "いいえ", 0.52f, 0.92f, Decline, false);
            confirm.gameObject.SetActive(false);
        }

        private static void Answer(Transform parent, string name, string label, float x0, float x1, Action onClick, bool main)
        {
            var b = UiKit.Button(parent, name, label, onClick, 26);
            UiKit.SetSelected(b, main);
            var rt = (RectTransform)b.transform;
            rt.anchorMin = new Vector2(x0, 0.08f);
            rt.anchorMax = new Vector2(x1, 0.32f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public void Opened()
        {
            map = data();
            var h = here();
            var f = map.Facility(h.Facility) ?? map.Facilities[0];
            BuildSide();
            Show(f.Facility, f.Facility == h.Facility ? h.Floor : 1);
        }

        private void BuildSide()
        {
            for (var i = side.childCount - 1; i >= 0; i--)
            {
                var o = side.GetChild(i).gameObject;
                o.SetActive(false);
                UnityEngine.Object.Destroy(o);
            }
            facilityButtons.Clear();
            UiKit.Label(side, "FacilityHeading", "施設", UiKit.Pick(22, 20), UiKit.SectionColor);
            foreach (var f in map.Facilities)
            {
                var facility = f.Facility;
                facilityButtons[facility] = UiKit.Height(UiKit.Button(side, "Map_" + facility, f.Name, () => Show(facility, DefaultFloor(facility)), UiKit.Pick(24, 20)), UiKit.Pick(56f, 40f));
            }
            floorArea = UiKit.CreateRect("Floors", side, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.MakeColumn(floorArea, UiKit.Pick(8f, 4f));
        }

        private int DefaultFloor(MapFacility f)
        {
            var h = here();
            return h.Facility == f ? h.Floor : 1;
        }

        /// <summary>施設と階を選んで模型を出す。</summary>
        public void Show(MapFacility facility, int floor)
        {
            Decline();
            Facility = map.Facility(facility) ?? throw new KeyNotFoundException("施設 " + facility + " が地図に無い。");
            Floor = Facility.Floor(floor);
            foreach (var b in facilityButtons) UiKit.SetSelected(b.Value, b.Key == facility);
            for (var i = floorArea.childCount - 1; i >= 0; i--)
            {
                var o = floorArea.GetChild(i).gameObject;
                o.SetActive(false);
                UnityEngine.Object.Destroy(o);
            }
            if (Facility.Floors.Count > 1)
            {
                UiKit.Label(floorArea, "FloorHeading", "階", UiKit.Pick(22, 20), UiKit.SectionColor);
                foreach (var l in Facility.Floors.Reverse())
                {
                    var n = l.Number;
                    var b = UiKit.Height(UiKit.Button(floorArea, "MapFloor_" + n, l.Label, () => Show(facility, n), UiKit.Pick(24, 20)), UiKit.Pick(48f, 34f));
                    UiKit.SetSelected(b, n == floor);
                }
            }
            var h = here();
            var isHere = h.Facility == facility && h.Floor == floor;
            Canvas.ForceUpdateCanvases(); // 欄の大きさが決まってから写す
            Model.Show(Floor, isHere ? h.Position : (Vec2?)null, h.Yaw);
            status.text = (isHere ? "<color=#FF6666>◆</color> 今いる場所　　" : "") + UiKit.Pick("行きたい場所を左クリックしてください", "行きたい場所をタップしてください");
        }

        /// <summary>場所が押された：テレポートするかを聞く。</summary>
        public void Ask(MapPlace place)
        {
            if (place == null || Floor == null || !Floor.Places.Contains(place)) return;
            map.TryFind(place.Id, out var d);
            pending = place;
            Model.SetSelected(place);
            confirmText.text = "「" + d.Title.Replace("　", " ") + "」へ\nテレポートする";
            confirmNote.text = place.Preparing ? "この部屋は準備中です。部屋の前に着きます。" : place.ArrivesAtDoor ? "部屋の入口の前に着きます。" : "";
            confirm.gameObject.SetActive(true);
        }

        public void Accept()
        {
            if (pending == null || !map.TryFind(pending.Id, out var d)) return;
            Decline();
            TeleportRequested?.Invoke(d);
        }

        public void Decline()
        {
            pending = null;
            if (Model != null) Model.SetSelected(null);
            confirm.gameObject.SetActive(false);
        }

        public bool Back()
        {
            if (pending == null) return false;
            Decline();
            return true;
        }

        public void Closed()
        {
            Decline();
            Model.Clear();
        }

        public void Dispose()
        {
            if (Model != null) Model.Clear();
        }
    }
}
