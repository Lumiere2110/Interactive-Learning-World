using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Game;
using ILW.Campus;
using ILW.LearningUI;
using ILW.Tablet;
using ILW.World;
using ILW.WorldMap;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>
    /// ゲームパッドとマップ（docs/PLATFORM_DESIGN.md §9）：歩いているときだけ開く・場所を押すと聞く・「はい」で移る・
    /// ほかの施設へはシーンを切り替えて行き先に立つ・全部の行き先に本当に立てる。
    /// </summary>
    [Timeout(600000)]
    public class TabletTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;
        private readonly List<string> loaded = new List<string>();

        private IEnumerator Create(GameBootstrap.Facility facility, bool touch = false)
        {
            TouchControls.ForceTouch = touch;
            TouchControls.ScreenOverride = new Vector2Int(1280, 720);
            GameBootstrap.FacilityOverride = facility;
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.ReadDeviceInput = false;
            yield return null;
            if (game.States.State == GameState.Title) game.StartGame();
            yield return null;
        }

        private IEnumerator Clean()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            loaded.Clear();
            GameBootstrap.SceneLoader = n => loaded.Add(n);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;
            TouchControls.ForceTouch = null;
            TouchControls.ScreenOverride = null;
            UiKit.SmallScreen = false;
            GameBootstrap.FacilityOverride = null;
            GameBootstrap.NextArrival = GameBootstrap.Arrival.Default;
            GameBootstrap.NextDestination = null;
            GameBootstrap.EMLessonsOverride = null;
            GameBootstrap.SceneLoader = n => SceneManager.LoadScene(n);
            yield return Clean();
        }

        private void Press(string name)
        {
            var b = game.Tablet.FindButton(name);
            Assert.IsNotNull(b, "ボタン " + name + " がゲームパッドにある");
            b.onClick.Invoke();
        }

        private void OpenMap()
        {
            game.OpenTablet();
            Press("TabletApp_map");
        }

        /// <summary>模型の上の場所を、画面の点を通して左クリックする。</summary>
        private void ClickPlace(string id)
        {
            var m = game.MapApp.Model;
            var place = m.Floor.Places.Single(p => p.Id == id);
            var rt = (RectTransform)m.transform;
            var local = Rect.NormalizedToPoint(rt.rect, m.ViewportOf(place.Area.Center));
            var e = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(local)), button = PointerEventData.InputButton.Left };
            m.OnPointerClick(e);
        }

        [UnityTest]
        public IEnumerator 歩いているときだけ開き_閉じると元に戻る()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab);
            game.UseTerminal(game.Lab.TerminalOf("sorting"));
            game.OpenTablet();
            Assert.IsFalse(game.Tablet.IsOpen, "教材選びの間は開かない");
            game.CancelChoosing();
            game.Pause();
            game.OpenTablet();
            Assert.IsFalse(game.Tablet.IsOpen, "メニューの間は開かない");
            game.Resume();

            game.OpenTablet();
            Assert.IsTrue(game.Tablet.IsOpen);
            Assert.AreEqual(GameState.UsingTablet, game.States.State);
            Assert.IsFalse(game.Motor.InputEnabled, "開いている間は歩かない");
            CollectionAssert.AreEqual(new[] { "map", "study" }, game.Tablet.Apps.Select(a => a.Id), "作っていないアプリは並べない");
            Press("Tablet_Close");
            Assert.IsFalse(game.Tablet.IsOpen);
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.IsTrue(game.Motor.InputEnabled);
        }

        [UnityTest]
        public IEnumerator マップは今いる施設から始まり_施設と階を選べる()
        {
            yield return Create(GameBootstrap.Facility.EMBuilding);
            game.GoToFloor(3);
            OpenMap();
            Assert.AreEqual(MapFacility.EMBuilding, game.MapApp.Facility.Facility);
            Assert.AreEqual(3, game.MapApp.Floor.Number);
            Assert.IsTrue(game.MapApp.Model.MarkerVisible, "今いる階には現在地");
            Press("MapFloor_5");
            Assert.AreEqual(5, game.MapApp.Floor.Number);
            Assert.IsFalse(game.MapApp.Model.MarkerVisible);
            Press("Map_AlgorithmLab");
            Assert.AreEqual(game.WorldMap.Facility(MapFacility.AlgorithmLab).Floors[0].Places.Count, game.MapApp.Model.Floor.Places.Count);
            Assert.IsNull(game.Tablet.FindButton("MapFloor_1"), "階が 1 つの施設に階のボタンは無い");
            Press("Map_Campus");
            Assert.AreEqual(MapFacility.Campus, game.MapApp.Facility.Facility);
            Press("Tablet_Home");
            Assert.IsNull(game.MapApp.Model.ModelCamera, "アプリを出ると模型を片付ける");
            yield return null;
            Assert.IsNull(GameObject.Find("MapModelRoot"));
        }

        [UnityTest]
        public IEnumerator 模型の全部の場所は_押した点から正しく選べる()
        {
            yield return Create(GameBootstrap.Facility.Campus);
            OpenMap();
            foreach (var f in game.WorldMap.Facilities)
            foreach (var l in f.Floors)
            {
                game.MapApp.Show(f.Facility, l.Number);
                foreach (var p in l.Places)
                {
                    var v = game.MapApp.Model.ViewportOf(p.Area.Center);
                    Assert.IsTrue(v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f, p.Id + " が欄の中に写る");
                    ClickPlace(p.Id);
                    Assert.AreSame(p, game.MapApp.Pending, p.Id);
                    StringAssert.Contains("テレポートする", game.MapApp.ConfirmText);
                    if (p.Preparing) StringAssert.Contains("準備中", game.MapApp.ConfirmNote);
                    Press("Teleport_No");
                    Assert.IsNull(game.MapApp.Pending);
                }
            }
            Assert.AreEqual(GameState.UsingTablet, game.States.State, "「いいえ」では移らない");
            CollectionAssert.IsEmpty(loaded);
        }

        private Color32[] ModelPixels()
        {
            var rt = game.MapApp.Model.ModelCamera.targetTexture;
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = old;
            var p = t.GetPixels32();
            Object.Destroy(t);
            return p;
        }

        [UnityTest]
        public IEnumerator 施設や階を切り替えても_前の模型が重なって写らない()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab);
            OpenMap();
            var m = game.MapApp.Model;
            var lab = game.WorldMap.Facility(MapFacility.AlgorithmLab).Floors[0];
            yield return null;
            m.Clear();
            yield return null;
            m.Show(lab, null, 0f);
            var clean = ModelPixels();
            Assert.Greater(clean.Distinct().Count(), 10, "模型が写っている");
            // 同じフレームの中で、ほかの施設から切り替える
            foreach (var f in new[] { MapFacility.Campus, MapFacility.EMBuilding })
            {
                m.Show(game.WorldMap.Facility(f).Floors[0], new Vec2(0f, 0f), 0f);
                var other = ModelPixels();
                Assert.Greater(Different(clean, other), clean.Length / 50, f + " は LAB と違う絵");
                m.Show(lab, null, 0f);
                Assert.Less(Different(clean, ModelPixels()), clean.Length / 1000, f + " の模型が残って写る");
            }
        }

        private static int Different(Color32[] a, Color32[] b)
        {
            Assert.AreEqual(a.Length, b.Length);
            var n = 0;
            for (var i = 0; i < a.Length; i++)
                if (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b) > 24) n++;
            return n;
        }

        [UnityTest]
        public IEnumerator 右クリックでは聞かない_戻る操作は確認だけを閉じる()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab);
            OpenMap();
            var m = game.MapApp.Model;
            var rt = (RectTransform)m.transform;
            m.OnPointerClick(new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center)), button = PointerEventData.InputButton.Right });
            Assert.IsNull(game.MapApp.Pending);
            ClickPlace("lab.sorting");
            Assert.IsTrue(game.Tablet.Back());
            Assert.IsNull(game.MapApp.Pending);
            Assert.IsTrue(game.Tablet.IsOpen);
            Assert.IsFalse(game.Tablet.Back(), "もう一度なら、呼んだ側がゲームパッドを閉じる");
        }

        [UnityTest]
        public IEnumerator 同じ施設では_はいで部屋の前に移り_ドアを開けられる()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab);
            OpenMap();
            ClickPlace("lab.sorting");
            Press("Teleport_Yes");
            Assert.IsFalse(game.Tablet.IsOpen);
            Assert.AreEqual(GameState.Exploring, game.States.State);
            CollectionAssert.IsEmpty(loaded, "同じ施設ではシーンを切り替えない");
            game.WorldMap.TryFind("lab.sorting", out var d);
            Assert.Less(Vector3.Distance(game.Motor.transform.position, CampusBuilder.V(d.Place.Stand)), 0.05f);
            StringAssert.Contains("ソート研究室", game.Hud.NoticeText);
            StringAssert.Contains("ドアを開ける（ソート研究室）", game.Hud.PromptText);
        }

        [UnityTest]
        public IEnumerator 研究棟の別の階へ移ると_その階だけが出る()
        {
            // 今はどの階にも教材があるので、4 階の教材を外して「準備中」の案内を確かめる
            GameBootstrap.EMLessonsOverride = ILW.EMBuilding.Layout.EMBuildingLayout.FloorLessons.Where(f => f.Key != 4).ToDictionary(f => f.Key, f => f.Value);
            yield return Create(GameBootstrap.Facility.EMBuilding);
            Assert.IsTrue(game.TeleportTo("em.4.room"));
            Assert.AreEqual(4, game.EM.VisibleFloor);
            Assert.AreEqual(ILW.EMBuilding.Layout.EMBuildingLayout.FloorY(4), game.Motor.transform.position.y, 0.05f);
            StringAssert.Contains("準備中", game.Hud.NoticeText);
        }

        [UnityTest]
        public IEnumerator ほかの施設へは_シーンを切り替えて行き先に立つ()
        {
            yield return Create(GameBootstrap.Facility.Campus);
            OpenMap();
            Press("Map_EMBuilding");
            Press("MapFloor_3");
            ClickPlace("em.3.room");
            Press("Teleport_Yes");
            CollectionAssert.AreEqual(new[] { GameBootstrap.EMScene }, loaded);
            Assert.AreEqual(GameBootstrap.Arrival.Teleport, GameBootstrap.NextArrival);
            Assert.IsFalse(game.TeleportTo("campus.lobby"), "切り替え中は受け付けない");
            yield return Clean();

            yield return Create(GameBootstrap.Facility.EMBuilding);
            game.WorldMap.TryFind("em.3.room", out var d);
            Assert.AreEqual(3, game.EM.VisibleFloor);
            Assert.Less(Vector3.Distance(game.Motor.transform.position, CampusBuilder.V(d.Place.Stand, d.Floor.Y)), 0.05f);
            StringAssert.Contains("磁場実験室", game.Hud.NoticeText);
            Assert.IsNull(GameBootstrap.NextDestination, "使ったら消える");
            Assert.IsTrue(game.TeleportTo("campus.mathematics"));
            CollectionAssert.AreEqual(new[] { GameBootstrap.EMScene, GameBootstrap.CampusScene }, loaded);
            yield return Clean();

            GameBootstrap.FacilityOverride = GameBootstrap.Facility.Campus;
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.ReadDeviceInput = false;
            yield return null;
            Assert.AreEqual(GameState.Exploring, game.States.State, "タイトル画面は出さない");
            game.WorldMap.TryFind("campus.mathematics", out var c);
            Assert.Less(Vector3.Distance(game.Motor.transform.position, CampusBuilder.V(c.Place.Stand)), 0.05f);
        }

        [UnityTest]
        public IEnumerator 行き先が無いときは_動かずに知らせる()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab);
            var p = game.Motor.transform.position;
            Assert.IsFalse(game.TeleportTo("lab.nothing"));
            Assert.AreEqual(p, game.Motor.transform.position);
            StringAssert.Contains("見つかりません", game.Hud.NoticeText);
            yield return Clean();
            GameBootstrap.NextArrival = GameBootstrap.Arrival.Teleport;
            GameBootstrap.NextDestination = "em.99.room";
            yield return Create(GameBootstrap.Facility.EMBuilding);
            Assert.AreEqual(1, game.EM.VisibleFloor);
            StringAssert.Contains("入口に着きました", game.Hud.NoticeText);
        }

        [UnityTest]
        public IEnumerator 全部の行き先で_物に重ならず床に立てる()
        {
            var facilities = new[] { GameBootstrap.Facility.Campus, GameBootstrap.Facility.AlgorithmLab, GameBootstrap.Facility.EMBuilding };
            var maps = new[] { MapFacility.Campus, MapFacility.AlgorithmLab, MapFacility.EMBuilding };
            for (var i = 0; i < facilities.Length; i++)
            {
                yield return Create(facilities[i]);
                foreach (var d in game.WorldMap.Destinations.Where(x => x.Facility.Facility == maps[i]).ToList())
                {
                    Assert.IsTrue(game.TeleportTo(d.Place.Id), d.Place.Id);
                    yield return new WaitForFixedUpdate();
                    var stand = CampusBuilder.V(d.Place.Stand, d.Floor.Y);
                    var body = game.Motor.GetComponent<CharacterController>();
                    var r = body.radius;
                    var hits = Physics.OverlapCapsule(stand + Vector3.up * (r + 0.1f), stand + Vector3.up * (body.height - r), r, ~0, QueryTriggerInteraction.Ignore)
                        .Where(c => !(c is CharacterController)).Select(c => c.name).ToList();
                    CollectionAssert.IsEmpty(hits, d.Place.Id + " の立つ位置に物がある");
                    for (var n = 0; n < 40; n++) game.Motor.Step(Vector2.zero, Vector3.forward, false, false, 1f / 60f);
                    Assert.Less(Vector3.Distance(game.Motor.transform.position, stand), 0.12f, d.Place.Id + " で床に立つ");
                    yield return null;
                    Assert.AreEqual(GameState.Exploring, game.States.State, d.Place.Id + " に着いても出口の確認は出ない");
                }
                yield return Clean();
            }
        }

        [UnityTest]
        public IEnumerator スマホでは_パッドのボタンで開く()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab, true);
            game.ReadDeviceInput = true;
            game.Touch.FindButton("Touch_Tablet").onClick.Invoke();
            yield return null;
            yield return null;
            Assert.IsTrue(game.Tablet.IsOpen);
            Assert.IsFalse(game.Touch.ControlsShown);
            Press("Tablet_Close");
            yield return null;
            Assert.IsTrue(game.Touch.ControlsShown);
            Assert.IsFalse(game.Tablet.IsOpen, "閉じたあと、また開かない");
        }
    }
}
