using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Campus;
using ILW.Game;
using ILW.Lab.Layout;
using ILW.Save;
using ILW.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>
    /// ALGORITHM LAB（Phase 2）：建物・研究室への入室・案内の端末・キャンパスとの行き来。
    /// シーンの切り替えは記録するだけに差し替える（実際の切り替えは自動撮影で確かめる）。
    /// </summary>
    [Timeout(120000)]
    public class LabFlowTests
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

        private static Vec2 Flat(Vector3 p) => new Vec2(p.x, p.z);

        private void Press(string name)
        {
            var b = game.Menus.FindButton(name);
            Assert.IsNotNull(b, "ボタン " + name + " が画面にある");
            b.onClick.Invoke();
        }

        [UnityTest]
        public IEnumerator LABはタイトル画面を出さずロビーの入口から始まり_10の施設がある()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab);
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.IsFalse(game.Menus.TitleVisible);
            Assert.IsNull(game.Campus, "キャンパスは組み立てない");
            Assert.IsNotNull(game.Lab);
            Assert.Less(Vector2.Distance(new Vector2(game.Motor.transform.position.x, game.Motor.transform.position.z),
                new Vector2(game.LabPlan.Spawn.X, game.LabPlan.Spawn.Z)), 0.2f);
            Assert.AreEqual(10, game.LabRooms.Count);
            Assert.AreEqual(10, game.Lab.Doors.Count);
            Assert.AreEqual(10, game.Lab.Terminals.Count);
            CollectionAssert.IsEmpty(game.SaveProblems);
            Assert.IsNotNull(GameObject.Find("Guide"), "中央の案内ホログラム");
            Assert.AreEqual(LabSlot.North2, game.LabPlan.Room("library").Slot);
        }

        [UnityTest]
        public IEnumerator ロビーから歩いてソート研究室のドアを開けて入り_端末で題材とバブルソートが分かる()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab);
            var room = game.LabPlan.Room("sorting");
            var into = CampusBuilder.V(Directions.Unit(room.Into));
            var door = CampusBuilder.V(room.Door);
            yield return WalkTo(door - into * 1.2f, 12f);
            Assert.Less(Vector3.Distance(game.Motor.transform.position, door - into * 1.2f), 0.6f, "ドアの前に着いた");

            game.CameraRig.SetYaw(room.StageYaw);
            game.Interactor.Refresh();
            StringAssert.Contains("ソート研究室", game.Hud.PromptText);
            Assert.IsTrue(game.Interactor.TryInteract());
            var doorObj = game.Lab.DoorOf("sorting");
            yield return Simulate(1f, () => doorObj.IsFullyOpen, 1);
            Assert.IsTrue(doorObj.IsFullyOpen);

            yield return WalkTo(CampusBuilder.V(room.StandPoint), 8f, 0.3f);
            Assert.IsTrue(room.Area.Contains(Flat(game.Motor.transform.position)), "研究室の中にいる");
            game.CameraRig.SetYaw(room.StageYaw);
            game.Interactor.Refresh();
            var terminal = game.Lab.TerminalOf("sorting");
            Assert.AreSame(terminal.Interactable, game.Interactor.Current);
            Assert.IsTrue(game.Interactor.TryInteract());

            Assert.AreEqual(GameState.ChoosingLesson, game.States.State);
            Assert.AreEqual("ソート研究室", game.Menus.RoomTitleText);
            StringAssert.Contains("並べ替える", game.Menus.RoomLeadText);
            StringAssert.DoesNotContain("準備中の題材", game.Menus.RoomLeadText, "すべて使えるので、題材の一覧は書かない（ボタンと同じ）");
            // 監査 U1：教材が 5 つでも、名前・要約・成績（まだ開いていません）が切れずに見える
            Canvas.ForceUpdateCanvases();
            foreach (var id in new[] { "info.sort.bubble", "info.sort.selection", "info.sort.insertion", "info.sort.merge", "info.sort.quick" })
            {
                var text = game.Menus.FindButton("Pick_" + id).GetComponentInChildren<Text>();
                StringAssert.Contains("まだ開いていません", text.text, id);
                Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 1f, id + " の文がボタンに収まる");
            }
            Assert.IsNotNull(game.Menus.FindButton("Pick_info.sort.bubble"), "検証済みのバブルソートを選べる");
            Assert.AreEqual("", game.Menus.RoomEmptyText);
            Press("Pick_Cancel");
            Assert.AreEqual(GameState.Exploring, game.States.State);
        }

        [UnityTest]
        public IEnumerator すべての研究室に_ドアを開けて歩いて入れる()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab);
            foreach (var room in game.LabPlan.Rooms)
            {
                var into = CampusBuilder.V(Directions.Unit(room.Into));
                game.Motor.Teleport(CampusBuilder.V(room.Door) - into * 1.5f, room.StageYaw);
                var door = game.Lab.DoorOf(room.Id);
                Assert.IsFalse(door.IsOpen, room.Id);
                door.Open();
                for (var i = 0; i < 60; i++) door.Animate(Dt);
                yield return null;
                yield return WalkTo(CampusBuilder.V(room.StandPoint), 6f, 0.4f);
                Assert.IsTrue(room.Area.Contains(Flat(game.Motor.transform.position)), room.Id + " に入れた");
            }
        }

        [UnityTest]
        public IEnumerator 入口に近づくとキャンパスに戻るか聞かれ_はいで情報棟へ戻る()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab);
            var saves = ((MemorySaveStore)game.SaveStore).SaveCount;
            yield return WalkTo(CampusBuilder.V(game.LabPlan.ExitTrigger.Center), 6f, 0.3f);
            yield return null;
            Assert.AreEqual(GameState.ConfirmingExit, game.States.State);
            Assert.AreEqual("キャンパスに戻りますか？", game.Menus.ConfirmQuestionText);
            Press("Exit_No");
            Assert.AreEqual(GameState.Exploring, game.States.State);
            CollectionAssert.IsEmpty(loaded, "いいえなら切り替えない");

            game.Motor.Teleport(CampusBuilder.V(game.LabPlan.ExitTrigger.Center), 180f);
            yield return null;
            Press("Exit_Yes");
            CollectionAssert.AreEqual(new[] { GameBootstrap.CampusScene }, loaded);
            Assert.AreEqual(GameBootstrap.Arrival.FromLab, GameBootstrap.NextArrival, "情報棟の連絡通路の前に戻る");
            Assert.AreEqual(GameBootstrap.CampusScene, game.LeavingTo);
            Assert.Greater(((MemorySaveStore)game.SaveStore).SaveCount, saves, "切り替える前に保存する");
        }

        [UnityTest]
        public IEnumerator キャンパスの情報棟の連絡通路を調べるとLABへ行く()
        {
            yield return Create(GameBootstrap.Facility.Campus);
            Assert.AreEqual(GameState.Title, game.States.State);
            Assert.IsNotNull(game.Campus.LabGate);
            game.StartGame();
            var plan = game.Plan;
            var wing = plan.LabGateWing;
            var outward = CampusBuilder.V(Directions.Unit(wing.Outward));
            // ロビーから情報棟の廊下の奥まで歩く
            yield return WalkTo(CampusBuilder.V(wing.Entrance) - outward * 1.5f, 10f);
            yield return WalkTo(CampusBuilder.V(plan.LabGateArrival.Value), 12f, 0.4f);
            game.CameraRig.SetYaw(CampusBuilder.YawOf(outward));
            game.Interactor.Refresh();
            StringAssert.Contains("ALGORITHM LAB", game.Hud.PromptText);
            Assert.IsTrue(game.Interactor.TryInteract());
            CollectionAssert.AreEqual(new[] { GameBootstrap.LabScene }, loaded);
            Assert.AreEqual(GameBootstrap.Arrival.Default, GameBootstrap.NextArrival);
            Assert.IsFalse(game.Motor.InputEnabled, "切り替え中は歩かない");
        }

        [UnityTest]
        public IEnumerator LABから戻るとタイトル画面を出さず連絡通路の前に立つ()
        {
            yield return Create(GameBootstrap.Facility.Campus, GameBootstrap.Arrival.FromLab);
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.IsFalse(game.Menus.TitleVisible);
            var arrival = game.Plan.LabGateArrival.Value;
            Assert.Less(Vector2.Distance(new Vector2(game.Motor.transform.position.x, game.Motor.transform.position.z),
                new Vector2(arrival.X, arrival.Z)), 0.2f);
            Assert.AreEqual(GameBootstrap.Arrival.Default, GameBootstrap.NextArrival, "使ったら戻す");
        }
    }
}
