using System.Collections;
using System.Collections.Generic;
using ILW.Camera;
using ILW.Campus;
using ILW.Game;
using ILW.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>
    /// スマホ対応 M1（docs/MOBILE_DESIGN.md）：タッチの画面のときだけ操作が出る・スティックで歩く・なぞると向きが変わる・
    /// ボタン（調べる・ジャンプ・走る・視点・メニュー）・縦向きの案内。PC の操作は変わらない。
    /// </summary>
    [Timeout(600000)]
    public class TouchControlsTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;
        private TouchControls T => game.Touch;

        private IEnumerator Create(bool touch)
        {
            TouchControls.ForceTouch = touch;
            TouchControls.ScreenOverride = new Vector2Int(1280, 720);
            GameBootstrap.FacilityOverride = GameBootstrap.Facility.AlgorithmLab;
            GameBootstrap.SceneLoader = _ => { };
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            yield return null;
            if (game.States.State == GameState.Title) game.StartGame();
            yield return null;
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;
            TouchControls.ForceTouch = null;
            TouchControls.ScreenOverride = null;
            GameBootstrap.FacilityOverride = null;
            GameBootstrap.SceneLoader = name => SceneManager.LoadScene(name);
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        private GameObject Area(string name) => T.transform.Find("Controls/" + name).gameObject;

        private static PointerEventData Pointer(int id, Vector2 position) =>
            new PointerEventData(EventSystem.current) { pointerId = id, position = position, pressPosition = position };

        private void Press(string name)
        {
            var b = T.FindButton(name);
            Assert.IsNotNull(b, name);
            Assert.IsTrue(b.interactable, name + " が押せる");
            b.onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator PCでは出ず_操作の説明もキーボードのまま()
        {
            yield return Create(false);
            Assert.IsNull(game.Touch);
            StringAssert.Contains("WASD", game.Hud.HelpText);
        }

        [UnityTest]
        public IEnumerator タッチの画面では歩く間だけ出て_端末を開くと隠れる()
        {
            yield return Create(true);
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.IsTrue(T.ControlsShown);
            Assert.AreEqual(GameHud.TouchHelp, game.Hud.HelpText);
            game.UseTerminal(game.Lab.TerminalOf("sorting"));
            Assert.IsFalse(T.ControlsShown, "一覧の間は出さない");
            game.CancelChoosing();
            Assert.IsTrue(T.ControlsShown);
        }

        [UnityTest]
        public IEnumerator スティックを上に倒すと前に歩き_離すと止まる()
        {
            yield return Create(true);
            var area = Area("StickArea");
            var start = new Vector2(Screen.width * 0.2f, Screen.height * 0.3f);
            var e = Pointer(1, start);
            ExecuteEvents.Execute(area, e, ExecuteEvents.pointerDownHandler);
            e.position = start + new Vector2(0, Screen.height * 0.5f); // 半径より大きく倒す
            ExecuteEvents.Execute(area, e, ExecuteEvents.dragHandler);
            Assert.AreEqual(1f, T.Move.magnitude, 1e-3f, "倒しすぎても長さは 1");
            Assert.Greater(T.Move.y, 0.99f);
            var p0 = game.Motor.transform.position;
            var forward = game.CameraRig.FlatForward;
            for (var i = 0; i < 30; i++) yield return null;
            var moved = game.Motor.transform.position - p0;
            Assert.Greater(Vector3.Dot(moved, forward), 0.5f, "前に歩いた");
            ExecuteEvents.Execute(area, e, ExecuteEvents.pointerUpHandler);
            Assert.AreEqual(Vector2.zero, T.Move);
            for (var i = 0; i < 10; i++) yield return null;
            var p1 = game.Motor.transform.position;
            for (var i = 0; i < 10; i++) yield return null;
            Assert.Less(Vector3.Distance(p1, game.Motor.transform.position), 0.05f, "離すと止まる");
        }

        [UnityTest]
        public IEnumerator 右側をなぞると向きが変わり_スティックと同時に使える()
        {
            yield return Create(true);
            var yaw0 = game.CameraRig.Yaw;
            var stick = Pointer(1, new Vector2(Screen.width * 0.2f, Screen.height * 0.3f));
            ExecuteEvents.Execute(Area("StickArea"), stick, ExecuteEvents.pointerDownHandler);
            var look = Pointer(2, new Vector2(Screen.width * 0.7f, Screen.height * 0.5f));
            look.delta = new Vector2(Screen.height * 0.25f, 0); // 画面の高さの 1/4 → 35 度
            ExecuteEvents.Execute(Area("LookArea"), look, ExecuteEvents.dragHandler);
            yield return null;
            Assert.AreEqual(TouchControls.LookDegreesPerScreen * 0.25f, Mathf.Abs(Mathf.DeltaAngle(yaw0, game.CameraRig.Yaw)), 0.5f);
            ExecuteEvents.Execute(Area("StickArea"), stick, ExecuteEvents.pointerUpHandler);
        }

        [UnityTest]
        public IEnumerator 調べるはドアの前でだけ押せて_押すとドアが開く()
        {
            yield return Create(true);
            game.Motor.Teleport(new Vector3(0, 0, -1000), 0f); // 何も無い所
            yield return null;
            yield return null;
            Assert.IsFalse(T.FindButton("Touch_Interact").interactable, "近くに何も無いと押せない");

            var room = game.LabPlan.Rooms[0];
            var into = CampusBuilder.V(Directions.Unit(room.Into));
            game.Motor.Teleport(CampusBuilder.V(room.Door) - into * 1.5f, room.StageYaw);
            game.CameraRig.SetYaw(room.StageYaw);
            game.Interactor.Refresh();
            yield return null;
            StringAssert.Contains("[調べる]", game.Hud.PromptText);
            var door = game.Lab.DoorOf(room.Id);
            Assert.IsFalse(door.IsOpen);
            Press("Touch_Interact");
            yield return null;
            Assert.IsTrue(door.IsOpen, "ドアが開いた");
        }

        [UnityTest]
        public IEnumerator 視点とメニューと走るのボタン()
        {
            yield return Create(true);
            var mode = game.CameraRig.Mode;
            Press("Touch_View");
            yield return null;
            Assert.AreNotEqual(mode, game.CameraRig.Mode, "視点が切り替わった");
            Assert.IsFalse(T.RunOn);
            Press("Touch_Run");
            Assert.IsTrue(T.RunOn);
            Press("Touch_Run");
            Assert.IsFalse(T.RunOn);
            Press("Touch_Menu");
            yield return null;
            Assert.AreEqual(GameState.Paused, game.States.State);
            Assert.IsFalse(T.ControlsShown);
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState, "タッチのときはマウスを閉じ込めない");
        }

        [UnityTest]
        public IEnumerator ジャンプのボタンで跳ぶ()
        {
            yield return Create(true);
            for (var i = 0; i < 20; i++) yield return null; // 着地を待つ
            var y0 = game.Motor.transform.position.y;
            Press("Touch_Jump");
            var top = y0;
            for (var i = 0; i < 20; i++)
            {
                yield return null;
                top = Mathf.Max(top, game.Motor.transform.position.y);
            }
            Assert.Greater(top - y0, 0.2f, "跳んだ");
        }

        [UnityTest]
        public IEnumerator 縦向きにすると横向きの案内で画面をふさぐ()
        {
            yield return Create(true);
            Assert.IsFalse(T.PortraitShown);
            TouchControls.ScreenOverride = new Vector2Int(390, 844);
            yield return null;
            Assert.IsTrue(T.PortraitShown);
            TouchControls.ScreenOverride = new Vector2Int(844, 390);
            yield return null;
            Assert.IsFalse(T.PortraitShown);
        }
    }
}
