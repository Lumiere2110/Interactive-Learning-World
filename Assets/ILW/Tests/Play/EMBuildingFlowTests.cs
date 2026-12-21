using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Campus;
using ILW.EMBuilding.Layout;
using ILW.Game;
using ILW.Save;
using ILW.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>
    /// 電磁気学研究棟（設計：docs/EM_BUILDING_DESIGN.md の E2）：キャンパスとの行き来・エレベーター・閉じた階・出口。
    /// シーンの切り替えは記録するだけに差し替える（実際の切り替えは自動撮影で確かめる）。
    /// </summary>
    [Timeout(120000)]
    public class EMBuildingFlowTests
    {
        private const float Dt = 1f / 60f;
        private GameBootstrap game;
        private HashSet<GameObject> before;
        private readonly List<string> loaded = new List<string>();

        private IEnumerator Create(GameBootstrap.Facility facility, GameBootstrap.Arrival arrival = GameBootstrap.Arrival.Default)
        {
            GameBootstrap.FacilityOverride = facility;
            GameBootstrap.NextArrival = arrival;
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.ReadDeviceInput = false;
            yield return null;
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = Dt;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            loaded.Clear();
            GameBootstrap.SceneLoader = name => loaded.Add(name);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            GameBootstrap.FacilityOverride = null;
            GameBootstrap.NextArrival = GameBootstrap.Arrival.Default;
            GameBootstrap.SceneLoader = name => SceneManager.LoadScene(name);
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        private static IEnumerator Simulate(float seconds, System.Func<bool> step, int stepsPerFrame = 6)
        {
            var n = Mathf.CeilToInt(seconds / Dt);
            for (var i = 0; i < n; i++)
            {
                if (step()) yield break;
                if (i % stepsPerFrame == stepsPerFrame - 1) yield return null;
            }
        }

        private IEnumerator WalkTo(Vector3 target, float seconds = 10f, float tolerance = 0.35f)
        {
            yield return Simulate(seconds, () =>
            {
                var to = target - game.Motor.transform.position;
                to.y = 0f;
                if (to.magnitude <= tolerance) return true;
                game.CameraRig.SetYaw(Quaternion.LookRotation(to).eulerAngles.y);
                game.Motor.Step(Vector2.up, game.CameraRig.FlatForward, false, false, Dt);
                return false;
            });
        }

        private float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        private void Press(string name)
        {
            var b = game.Menus.FindButton(name);
            Assert.IsNotNull(b, "ボタン " + name + " が画面にある");
            b.onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator キャンパスのロビーの連絡通路を調べると研究棟へ行く()
        {
            yield return Create(GameBootstrap.Facility.Campus);
            game.StartGame();
            var plan = game.Plan;
            Assert.IsNotNull(game.Campus.EMGate);
            var outward = CampusBuilder.V(Directions.Unit(plan.EMGateOutward));
            yield return WalkTo(CampusBuilder.V(plan.EMGateArrival), 12f, 0.4f);
            Assert.Less(FlatDistance(game.Motor.transform.position, CampusBuilder.V(plan.EMGateArrival)), 0.5f, "ロビーから歩いて行ける");
            game.CameraRig.SetYaw(CampusBuilder.YawOf(outward));
            game.Interactor.Refresh();
            StringAssert.Contains("電磁気学研究棟", game.Hud.PromptText);
            Assert.IsTrue(game.Interactor.TryInteract());
            CollectionAssert.AreEqual(new[] { GameBootstrap.EMScene }, loaded);
            Assert.IsFalse(game.Motor.InputEnabled, "切り替え中は歩かない");
        }

        [UnityTest]
        public IEnumerator 連絡通路はALGORITHM_LABのドアと別にあり_ガラス戸は通り抜けられない()
        {
            yield return Create(GameBootstrap.Facility.Campus);
            game.StartGame();
            Assert.IsNotNull(game.Campus.LabGate, "LAB のドアはそのまま");
            Assert.AreNotSame(game.Campus.LabGate, game.Campus.EMGate);
            var plan = game.Plan;
            var gate = CampusBuilder.V(plan.EMGate);
            var outward = CampusBuilder.V(Directions.Unit(plan.EMGateOutward));
            yield return WalkTo(CampusBuilder.V(plan.EMGateArrival), 12f, 0.4f);
            yield return WalkTo(gate + outward * 2f, 3f, 0.2f);
            Assert.Less(Vector3.Dot(game.Motor.transform.position - gate, outward), 0f, "ドアの向こう（壁の外）に出ない");
        }

        [UnityTest]
        public IEnumerator 研究棟はタイトル画面を出さず1階のホールから始まり_5つの階がある()
        {
            yield return Create(GameBootstrap.Facility.EMBuilding);
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.IsFalse(game.Menus.TitleVisible);
            Assert.AreEqual(5, game.EM.FloorRoots.Count);
            Assert.AreEqual(1, game.EM.VisibleFloor);
            Assert.IsTrue(game.EM.FloorRoots[0].gameObject.activeSelf);
            Assert.IsTrue(game.EM.FloorRoots.Skip(1).All(r => !r.gameObject.activeSelf), "ほかの階は出さない");
            Assert.AreEqual(1, game.EM.Terminals.Count, "入れるのは 1 階の実験室だけ");
            Assert.Less(FlatDistance(game.Motor.transform.position, CampusBuilder.V(game.EMPlan.Spawn)), 0.2f);
        }

        [UnityTest]
        public IEnumerator エレベーターの操作盤で階を選ぶと_その階のかごの中に立つ()
        {
            yield return Create(GameBootstrap.Facility.EMBuilding);
            var panel = game.EM.ElevatorPanels[0].transform.position;
            yield return WalkTo(CampusBuilder.V(game.EMPlan.ElevatorStand), 10f, 0.3f);
            Assert.Less(FlatDistance(game.Motor.transform.position, CampusBuilder.V(game.EMPlan.ElevatorStand)), 0.4f, "ホールからかごに入れる");
            game.CameraRig.SetYaw(Quaternion.LookRotation(new Vector3(panel.x, 0f, panel.z) - new Vector3(game.Motor.transform.position.x, 0f, game.Motor.transform.position.z)).eulerAngles.y);
            game.Interactor.Refresh();
            StringAssert.Contains("エレベーター", game.Hud.PromptText);
            Assert.IsTrue(game.Interactor.TryInteract());
            Assert.AreEqual(GameState.ChoosingLesson, game.States.State);
            for (var n = 1; n <= 5; n++) Assert.IsNotNull(game.Menus.FindButton("Pick_" + GameBootstrap.FloorChoice(n).Value), n + "階を選べる");

            Press("Pick_" + GameBootstrap.FloorChoice(4).Value);
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.AreEqual(4, game.EM.VisibleFloor);
            Assert.IsTrue(game.EM.FloorRoots[3].gameObject.activeSelf);
            Assert.IsFalse(game.EM.FloorRoots[0].gameObject.activeSelf);
            yield return Simulate(1f, () => false);
            var y = game.Motor.transform.position.y;
            Assert.AreEqual(EMBuildingLayout.FloorY(4), y, 0.1f, "4 階の床の上に立ち、落ちない");
            Assert.AreEqual(4, EMBuildingLayout.FloorAt(y));
        }

        [UnityTest]
        public IEnumerator 作っていない階の実験室は閉じていて入れない_出口は1階だけ()
        {
            yield return Create(GameBootstrap.Facility.EMBuilding);
            game.GoToFloor(2);
            yield return null;
            var p = game.EMPlan;
            var y = EMBuildingLayout.FloorY(2);
            yield return WalkTo(CampusBuilder.V(p.RoomDoor, y) + Vector3.left * 1.5f, 10f, 0.3f);
            yield return WalkTo(CampusBuilder.V(p.Bench, y), 3f, 0.3f);
            Assert.Less(game.Motor.transform.position.x, p.RoomDoor.X, "閉じたガラス戸の向こうに入れない");
            // 2 階には出口が無い：1 階の出口の位置に立っても確認は出ない
            game.Motor.Teleport(CampusBuilder.V(p.ExitTrigger.Center, y), 180f);
            game.CheckExit();
            Assert.AreEqual(GameState.Exploring, game.States.State);
        }

        [UnityTest]
        public IEnumerator 一階の実験室には入れて_実験装置を調べられる()
        {
            yield return Create(GameBootstrap.Facility.EMBuilding);
            var term = game.EM.TerminalOf(1);
            var stand = term.transform.position + Vector3.left * 0.9f;
            yield return WalkTo(CampusBuilder.V(game.EMPlan.RoomDoor) + Vector3.left * 1.2f, 10f, 0.3f);
            yield return WalkTo(stand, 10f, 0.3f);
            Assert.Less(FlatDistance(game.Motor.transform.position, stand), 0.4f, "ホールから扉を通って装置の前まで歩ける");
            game.CameraRig.SetYaw(90f);
            game.Interactor.Refresh();
            StringAssert.Contains("実験装置", game.Hud.PromptText);
            Assert.IsTrue(game.Interactor.TryInteract());
            Assert.AreEqual(GameState.ChoosingLesson, game.States.State);
        }

        [UnityTest]
        public IEnumerator 出口で確認してはいを選ぶとキャンパスの連絡通路の前へ戻る()
        {
            yield return Create(GameBootstrap.Facility.EMBuilding);
            var saves = ((MemorySaveStore)game.SaveStore).SaveCount;
            game.Motor.Teleport(CampusBuilder.V(game.EMPlan.ExitTrigger.Center), 180f);
            game.CheckExit();
            Assert.AreEqual(GameState.ConfirmingExit, game.States.State);
            Press("Exit_Yes");
            CollectionAssert.AreEqual(new[] { GameBootstrap.CampusScene }, loaded);
            Assert.AreEqual(GameBootstrap.Arrival.FromEMBuilding, GameBootstrap.NextArrival);
            Assert.Greater(((MemorySaveStore)game.SaveStore).SaveCount, saves, "切り替える前に保存する");
        }

        [UnityTest]
        public IEnumerator 研究棟から戻るとタイトル画面を出さず連絡通路の前に立つ()
        {
            yield return Create(GameBootstrap.Facility.Campus, GameBootstrap.Arrival.FromEMBuilding);
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.IsFalse(game.Menus.TitleVisible);
            Assert.Less(FlatDistance(game.Motor.transform.position, CampusBuilder.V(game.Plan.EMGateArrival)), 0.2f);
            Assert.AreEqual(GameBootstrap.Arrival.Default, GameBootstrap.NextArrival, "使ったら戻す");
        }
    }
}
