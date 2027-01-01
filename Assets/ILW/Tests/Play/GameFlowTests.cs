using System.Collections;
using System.Linq;
using ILW.Campus;
using ILW.Camera;
using ILW.Game;
using ILW.Learning.Core;
using ILW.Player;
using ILW.Save;
using ILW.Visualization.Audio;
using ILW.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>
    /// 実際にゲームを組み立てて動かす：タイトル画面 → ロビー → 棟の廊下 → ドアを開けて部屋へ → 端末で教材を選ぶ、
    /// Esc のメニュー・設定・出口の確認。入力装置の代わりに、Game Core と同じ値を各システムへ直接渡す。
    /// </summary>
    [Timeout(90000)]
    public class GameFlowTests
    {
        private const float Dt = 1f / 60f;
        private const string MathId = "math.sets.binary-relation";
        private GameBootstrap game;
        private System.Collections.Generic.HashSet<GameObject> before;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // 実行環境によらず同じ時間の進み方にする（バッチ実行では deltaTime が 0 や不規則になりうる）
            Time.captureDeltaTime = Dt;
            before = new System.Collections.Generic.HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            Debug.Log("[ILW.Tests] " + TestContext.CurrentContext.Test.Name);
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.ReadDeviceInput = false;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            // テストが作ったものだけ消す（テストランナー自身のオブジェクトを消すと実行が止まる）
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        /// <summary>
        /// 固定の時間刻み Dt で seconds 秒ぶん進める。物理の1歩（step）はフレームを待たずに数歩ずつ進め、
        /// その間に1フレーム進めて Update も動かす。step が true を返したら止める。
        /// </summary>
        private static IEnumerator Simulate(float seconds, System.Func<bool> step, int stepsPerFrame = 6)
        {
            var n = Mathf.CeilToInt(seconds / Dt);
            for (var i = 0; i < n; i++)
            {
                if (step()) yield break;
                if (i % stepsPerFrame == stepsPerFrame - 1) yield return null;
            }
        }

        /// <summary>target へ向かってまっすぐ歩く（tolerance m 以内に着いたら止まる）。</summary>
        private IEnumerator WalkTo(Vector3 target, float seconds = 8f, float tolerance = 0.35f)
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

        /// <summary>置き直した直後は床から少し浮いているので、何歩か止まって床に落ち着かせる。</summary>
        private IEnumerator Settle()
        {
            yield return Simulate(0.3f, () => { game.Motor.Step(Vector2.zero, Vector3.forward, false, false, Dt); return false; }, 1);
        }

        private static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        private static Vec2 Flat(Vector3 p) => new Vec2(p.x, p.z);
        private CampusRoom MathRoom => game.Plan.RoomOf(LessonId.Parse(MathId));

        private void Press(string name)
        {
            var b = game.Menus.FindButton(name) ?? game.LessonPanel.FindButton(name);
            Assert.IsNotNull(b, "ボタン " + name + " が画面にある");
            b.onClick.Invoke();
        }

        [Test]
        public void タイトル画面から始まり_はじめるでロビーのスタート地点に立つ()
        {
            Assert.AreEqual(GameState.Title, game.States.State);
            Assert.IsTrue(game.Menus.TitleVisible);
            Assert.IsTrue(game.CameraRig.IsObserving, "タイトル画面ではキャンパスを外から映す");
            Assert.IsNotNull(game.Menus.FindButton("Title_Settings"));
            Assert.IsNotNull(game.Menus.FindButton("Title_Quit"), "Windows 版（とエディタ）には終了ボタンがある");
            Assert.IsFalse(game.Motor.InputEnabled);
            Assert.IsTrue(game.Menus.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t => t.text.Contains("v" + Application.version)), "どの版か分かる");
            game.Menus.ShowSettings(new ILW.Save.GameSettings());
            var shown = game.Menus.GetComponentsInChildren<UnityEngine.UI.Text>().Single(t => t.name == "Settings_Version").text;
            StringAssert.EndsWith(" v" + Application.version, shown, "設定画面もタイトル画面と同じ書き方の版を出す");
            game.Menus.HideSettings();

            Press("Title_Start");
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.IsFalse(game.Menus.TitleVisible);
            Assert.IsFalse(game.CameraRig.IsObserving);
            Assert.IsTrue(game.Motor.InputEnabled);
            Assert.Less(FlatDistance(game.Motor.transform.position, CampusBuilder.V(game.Plan.Spawn)), 0.2f);
        }

        [Test]
        public void 教材ごとに部屋があり_部屋ごとにドアと端末がある()
        {
            CollectionAssert.IsEmpty(game.Catalog.Problems, string.Join("\n", game.Catalog.Problems));
            // 研究棟の教材（実験装置から開く）はキャンパスの部屋に置かない
            var campusLessons = game.Catalog.Lessons.Count(l => !ILW.EMBuilding.Layout.EMBuildingLayout.IsBuildingLesson(l.Id.Value));
            Assert.AreEqual(37, campusLessons);
            CollectionAssert.AllItemsAreUnique(game.Plan.Rooms.Select(r => r.Name).ToList(), "マップで同じ名前の部屋が 2 つあると、どちらか分からない");
            Assert.AreEqual(campusLessons, game.Plan.Rooms.Sum(r => r.Lessons.Count));
            Assert.AreEqual(game.Plan.Rooms.Count, game.Campus.Doors.Count);
            Assert.AreEqual(game.Plan.Rooms.Count, game.Campus.Terminals.Count);
            Assert.AreEqual("集合と関係室", MathRoom.Name);
            Assert.IsFalse(game.Plan.Wings.Any(w => w.Subject == Subject.Physics), "教材の無い物理棟は作らない");
            Assert.IsNotNull(GameObject.Find("NamePlate"), "ドアの横に部屋の札がある");
        }

        [UnityTest]
        public IEnumerator ロビーから歩いて廊下へ行き_ドアを開けて部屋に入り_端末で教材を選ぶ()
        {
            game.StartGame();
            var wing = game.Plan.Wings.Single(w => w.Subject == Subject.Mathematics);
            var room = MathRoom;
            var outward = CampusBuilder.V(Directions.Unit(wing.Outward));
            var into = CampusBuilder.V(Directions.Unit(room.Into));
            var door = CampusBuilder.V(room.Door);

            // ロビー → 棟の入口 → ドアの前
            yield return WalkTo(CampusBuilder.V(wing.Entrance) - outward * 1.5f, 12f);
            yield return WalkTo(CampusBuilder.V(wing.Entrance) + outward * 2f);
            yield return WalkTo(door - into * 1.2f);
            Assert.Less(FlatDistance(game.Motor.transform.position, door - into * 1.2f), 0.5f, "ドアの前に着いた");

            // 閉じたドアは通れない
            var front = game.Motor.transform.position;
            yield return Simulate(1.2f, () =>
            {
                game.CameraRig.SetYaw(room.StageYaw);
                game.Motor.Step(Vector2.up, game.CameraRig.FlatForward, false, false, Dt);
                return false;
            });
            Assert.Less(Vector3.Dot(game.Motor.transform.position - door, into), 0.1f, "閉じたドアの向こうへは行けない");

            // ドアを調べると開く
            game.Motor.Teleport(front, room.StageYaw);
            game.CameraRig.SetYaw(room.StageYaw);
            game.Interactor.Refresh();
            StringAssert.Contains("集合と関係室", game.Hud.PromptText);
            Assert.IsTrue(game.Interactor.TryInteract());
            var doorObj = game.Campus.DoorOf(room);
            Assert.IsTrue(doorObj.IsOpen);
            Assert.AreEqual(Sfx.Kind.Door, Sfx.LastPlayed);
            yield return Simulate(1f, () => doorObj.IsFullyOpen, 1); // 1歩ごとに1フレーム（板は Update で回る）
            Assert.IsTrue(doorObj.IsFullyOpen);

            // 部屋に入り、端末の前へ
            yield return WalkTo(CampusBuilder.V(room.StandPoint), 8f, 0.3f);
            Assert.IsTrue(room.Area.Contains(Flat(game.Motor.transform.position)), "部屋の中にいる");
            game.CameraRig.SetYaw(room.StageYaw);
            game.Interactor.Refresh();
            var terminal = game.Campus.TerminalOf(room);
            Assert.AreSame(terminal.Interactable, game.Interactor.Current);
            Assert.IsTrue(terminal.IsFocused);

            // 端末を調べると、この部屋の教材の一覧が出る
            Assert.IsTrue(game.Interactor.TryInteract());
            Assert.AreEqual(GameState.ChoosingLesson, game.States.State);
            Assert.IsTrue(game.Menus.RoomVisible);
            Assert.AreEqual("集合と関係室", game.Menus.RoomTitleText);
            Assert.IsFalse(game.Motor.InputEnabled, "選んでいる間は歩かない");

            Press("Pick_" + MathId);
            Assert.AreEqual(GameState.InLesson, game.States.State);
            Assert.AreEqual(MathId, game.Session.Id.Value);
            Assert.IsFalse(game.Menus.RoomVisible);
            Assert.AreSame(terminal, game.PresentingTerminal);
            Assert.IsTrue(terminal.IsPresenting);
            Assert.Less(Vector3.Distance(game.Stage.position, terminal.StagePosition), 0.01f, "3D 表示は端末の上");
        }

        [UnityTest]
        public IEnumerator 教材の一覧で戻るを押すと歩ける状態に戻る()
        {
            game.StartGame();
            yield return null;
            game.UseTerminal(game.Campus.TerminalOf(MathRoom));
            Assert.AreEqual(GameState.ChoosingLesson, game.States.State);
            Press("Pick_Cancel");
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.IsFalse(game.Menus.RoomVisible);
        }

        [UnityTest]
        public IEnumerator 教材を開くと部屋の中で観察し_閉じると探索に戻る()
        {
            game.StartGame();
            yield return null;
            game.OpenLesson(LessonId.Parse(MathId));
            var room = MathRoom;

            Assert.AreEqual(GameState.InLesson, game.States.State);
            Assert.IsNotNull(game.Session);
            Assert.IsTrue(game.LessonPanel.IsOpen);
            Assert.AreEqual("集合と二項関係", game.LessonPanel.TitleText);
            Assert.IsNotNull(game.LessonPanel.View, "この教材には専用の画面がある");
            StringAssert.DoesNotContain("開発中", game.LessonPanel.NoticeText);
            Assert.IsTrue(game.CameraRig.IsObserving);
            Assert.IsFalse(game.Motor.InputEnabled, "教材中はキャラクターが動かない");
            Assert.IsTrue(room.Area.Contains(Flat(game.Motor.transform.position)), "キャラクターは教材の部屋の端末の前にいる");

            // 離れても、カメラは部屋の中に収まる（ドアの側の壁を越えない）
            for (var i = 0; i < 40; i++) game.CameraRig.Zoom(-1f);
            Assert.LessOrEqual(game.CameraRig.ObserveDistance, CampusLayout.TerminalDepth - 0.6f + 1e-4f);
            yield return Simulate(1.5f, () => false, 1);
            Assert.IsTrue(room.Area.Contains(Flat(game.CameraRig.transform.position)), "カメラは部屋の中");

            var session = game.Session;
            game.CloseLesson();
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.IsTrue(session.IsEnded);
            Assert.IsNull(game.Session);
            Assert.IsFalse(game.LessonPanel.IsOpen);
            Assert.IsNull(game.Stage, "3D 表示は片付く");
            Assert.IsFalse(game.CameraRig.IsObserving);
            Assert.IsFalse(game.Campus.TerminalOf(room).IsPresenting);
            Assert.IsTrue(game.Motor.InputEnabled);
            Assert.IsTrue(game.Hud.PromptVisible, "戻ると端末の案内が出る");
        }

        [UnityTest]
        public IEnumerator 教材を開き直すと前回の続きから始まり_最初に戻すで初期状態になる()
        {
            game.StartGame();
            yield return null;
            game.OpenLesson(LessonId.Parse(MathId));
            game.Session.SetParameter("size", ParameterValue.Integer(7));
            game.CloseLesson();
            game.OpenLesson(LessonId.Parse(MathId));
            Assert.AreEqual(7, game.Session.Snapshot.Parameters["size"].AsInteger);
            game.LessonPanel.FindButton("ResetButton").onClick.Invoke();
            Assert.AreEqual(4, game.Session.Snapshot.Parameters["size"].AsInteger);
            game.CloseLesson();
        }

        [UnityTest]
        public IEnumerator Escのメニュー_再開で戻り_教材中は教材を閉じるがある()
        {
            game.StartGame();
            yield return null;
            game.Pause();
            Assert.AreEqual(GameState.Paused, game.States.State);
            Assert.IsTrue(game.Menus.PauseVisible);
            Assert.AreEqual(0f, Time.timeScale, "メニューの間は止まる");
            Assert.IsFalse(game.Motor.InputEnabled);
            Assert.IsNotNull(game.Menus.FindButton("Pause_Resume"));
            Assert.IsNotNull(game.Menus.FindButton("Pause_Settings"));
            Assert.IsNotNull(game.Menus.FindButton("Pause_Quit"));
            Assert.IsNull(game.Menus.FindButton("Pause_CloseLesson"), "教材を開いていなければ出さない");
            Press("Pause_Resume");
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(game.Menus.PauseVisible);

            game.OpenLesson(LessonId.Parse(MathId));
            game.Pause();
            Assert.AreEqual(GameState.InLesson, game.States.ResumeTo);
            Press("Pause_Resume");
            Assert.AreEqual(GameState.InLesson, game.States.State, "再開すると教材に戻る");
            Assert.IsNotNull(game.Session);

            game.Pause();
            Press("Pause_CloseLesson");
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.IsNull(game.Session);
            Assert.AreEqual(1f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator 設定を変えるとすぐ反映され_閉じると保存される()
        {
            game.StartGame();
            yield return null;
            game.Pause();
            Press("Pause_Settings");
            Assert.IsTrue(game.Menus.SettingsVisible);
            var store = (MemorySettingsStore)game.SettingsStore;
            var saves = store.SaveCount;

            Press("Settings_VolumePlus");
            Assert.AreEqual(0.6f, game.Settings.Volume, 1e-5f);
            Assert.AreEqual(0.6f, Sfx.Volume, 1e-5f, "音量はすぐ変わる");
            Press("Settings_SensitivityMinus");
            Assert.AreEqual(0.10f, game.Settings.MouseSensitivity, 1e-5f);
            Press("Settings_View");
            Assert.IsTrue(game.Settings.FirstPerson);
            Assert.AreEqual(ViewMode.FirstPerson, game.CameraRig.Mode, "視点もすぐ変わる");

            Press("Settings_Close");
            Assert.IsFalse(game.Menus.SettingsVisible);
            Assert.Greater(store.SaveCount, saves, "閉じると保存する");
            var saved = SettingsSerializer.FromJson(store.Json, out var problems);
            CollectionAssert.IsEmpty(problems);
            Assert.AreEqual(0.6f, saved.Volume, 1e-5f);
            Assert.IsTrue(saved.FirstPerson);
            Assert.AreEqual(GameState.Paused, game.States.State, "メニューには残る");
        }

        [UnityTest]
        public IEnumerator 出口に近づくと確認が出て_いいえで戻り_はいでタイトル画面に戻る()
        {
            game.StartGame();
            yield return null;
            var exit = game.Plan.ExitTrigger;
            yield return WalkTo(CampusBuilder.V(exit.Center), 6f, 0.3f);
            yield return null;
            Assert.AreEqual(GameState.ConfirmingExit, game.States.State);
            Assert.IsTrue(game.Menus.ConfirmVisible);
            Assert.IsFalse(game.Motor.InputEnabled);

            Press("Exit_No");
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.IsFalse(exit.Contains(Flat(game.Motor.transform.position)), "出口から離れたところに戻る（続けて聞かれない）");
            yield return null;
            Assert.AreEqual(GameState.Exploring, game.States.State);

            game.Motor.Teleport(CampusBuilder.V(exit.Center), 180f);
            yield return null;
            Assert.AreEqual(GameState.ConfirmingExit, game.States.State);
            Press("Exit_Yes");
            Assert.AreEqual(GameState.Title, game.States.State);
            Assert.IsTrue(game.Menus.TitleVisible);
            Assert.IsTrue(game.CameraRig.IsObserving, "タイトル画面の景色に戻る");
        }

        [UnityTest]
        public IEnumerator 出口のガラス戸の外へは出られない()
        {
            game.StartGame();
            yield return null;
            // 確認を「いいえ」にしても、歩いて外へは出られない
            game.Motor.Teleport(CampusBuilder.V(game.Plan.Exit) + Vector3.forward * 0.8f, 180f);
            yield return null;
            Press("Exit_No");
            game.Motor.Teleport(CampusBuilder.V(game.Plan.Exit) + Vector3.forward * 0.5f, 180f);
            yield return Simulate(1.5f, () =>
            {
                game.CameraRig.SetYaw(180f);
                game.Motor.Step(Vector2.up, game.CameraRig.FlatForward, false, false, Dt);
                return false;
            }, 60);
            Assert.Greater(game.Motor.transform.position.z, game.Plan.Exit.Z, "ガラス戸を通り抜けない");
        }

        [UnityTest]
        public IEnumerator ゲームを終了は進捗と設定を保存してから終わる()
        {
            game.StartGame();
            yield return null;
            var quit = 0;
            game.QuitHandler = () => quit++;
            var saves = ((MemorySaveStore)game.SaveStore).SaveCount;
            var settingSaves = ((MemorySettingsStore)game.SettingsStore).SaveCount;
            game.Pause();
            Press("Pause_Quit");
            Assert.AreEqual(1, quit);
            Assert.Greater(((MemorySaveStore)game.SaveStore).SaveCount, saves);
            Assert.Greater(((MemorySettingsStore)game.SettingsStore).SaveCount, settingSaves);
        }

        [UnityTest]
        public IEnumerator 歩くと手足が動き止まると戻る()
        {
            game.StartGame();
            var anim = game.Animator;
            yield return Simulate(1f, () =>
            {
                game.Motor.Step(Vector2.up, Vector3.forward, false, false, Dt);
                anim.Tick(Dt);
                return false;
            });
            Assert.Greater(anim.MoveBlend, 0.9f);
            var swing = Mathf.Abs(Mathf.DeltaAngle(0f, game.Avatar.LeftHip.localEulerAngles.x))
                        + Mathf.Abs(Mathf.DeltaAngle(0f, game.Avatar.LeftShoulder.localEulerAngles.x));
            Assert.Greater(swing, 1f, "脚か腕が振れている");

            yield return Simulate(1.5f, () =>
            {
                game.Motor.Step(Vector2.zero, Vector3.forward, false, false, Dt);
                anim.Tick(Dt);
                return false;
            });
            Assert.Less(anim.MoveBlend, 0.01f);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(0f, game.Avatar.LeftHip.localEulerAngles.x)), 0.5f, "止まると脚はまっすぐ");
        }

        [UnityTest]
        public IEnumerator ロビーの壁を通り抜けない()
        {
            game.StartGame();
            game.Motor.Teleport(new Vector3(0f, 0f, game.Plan.Lobby.MaxZ - 2f), 0f);
            yield return Simulate(3f, () => { game.Motor.Step(Vector2.up, Vector3.forward, true, false, Dt); return false; });
            Assert.Less(game.Motor.transform.position.z, game.Plan.Lobby.MaxZ);
        }

        [UnityTest]
        public IEnumerator 一人称と三人称を切り替えられる()
        {
            game.StartGame();
            var rig = game.CameraRig;
            Assert.AreEqual(ViewMode.ThirdPerson, rig.Mode);
            yield return null;
            var player = game.Motor.transform.position;
            Assert.Greater(Vector3.Distance(rig.transform.position, player + Vector3.up * 1.6f), 1f, "三人称は後ろから");

            rig.ToggleMode();
            yield return null;
            Assert.AreEqual(ViewMode.FirstPerson, rig.Mode);
            Assert.AreEqual(1.62f, rig.transform.position.y - player.y, 0.05f, "一人称は目の高さ");
            var offset = rig.transform.position - player;
            offset.y = 0f;
            Assert.AreEqual(CameraRig.FirstPersonForward, offset.magnitude, 0.01f, "目は体の中心から少し前");
            Assert.Greater(Vector3.Dot(offset, rig.FlatForward), 0f, "向いている方向に出る");

            rig.ToggleMode();
            Assert.AreEqual(ViewMode.ThirdPerson, rig.Mode);
        }

        [UnityTest]
        public IEnumerator ジャンプは約1m跳んで着地し_空中ではもう一度跳べない()
        {
            game.StartGame();
            yield return Settle();
            var y0 = game.Motor.transform.position.y;
            var top = y0;
            var landed = false;
            var frames = 0;
            yield return Simulate(2f, () =>
            {
                // 最初の 1 歩と、空中（0.2 秒後）で跳ぶ指示を出す
                var jump = frames == 0 || frames == 12;
                game.Motor.Step(Vector2.zero, Vector3.forward, false, false, Dt, jump);
                frames++;
                top = Mathf.Max(top, game.Motor.transform.position.y);
                if (frames > 20 && game.Motor.IsGrounded) { landed = true; return true; }
                return false;
            }, 1);
            Assert.AreEqual(PlayerMotor.JumpHeight, top - y0, 0.15f, "跳ぶ高さ（空中の指示で高くならない）");
            Assert.IsTrue(landed, "着地する");
            // 着地した高さは、キャラクターの当たり判定の「皮」（skinWidth）の分だけ違うことがある
            var skin = game.Motor.GetComponent<CharacterController>().skinWidth;
            Assert.AreEqual(y0, game.Motor.transform.position.y, skin + 0.02f, "床に戻る");
        }

        [UnityTest]
        public IEnumerator 教材を開いている間は跳ばない()
        {
            game.StartGame();
            yield return null;
            game.OpenLesson(LessonId.Parse(MathId));
            yield return Settle();
            var y0 = game.Motor.transform.position.y;
            yield return Simulate(0.5f, () => { game.Motor.Step(Vector2.zero, Vector3.forward, false, false, Dt, true); return false; }, 1);
            Assert.AreEqual(y0, game.Motor.transform.position.y, 0.05f);
        }

        [UnityTest]
        public IEnumerator ドアはEでもう一度調べると閉まり_閉まると通れない_人がいると閉めない()
        {
            game.StartGame();
            var room = MathRoom;
            var into = CampusBuilder.V(Directions.Unit(room.Into));
            var door = game.Campus.DoorOf(room);
            var front = CampusBuilder.V(room.Door) - into * 1.2f;
            game.Motor.Teleport(front, room.StageYaw);
            game.CameraRig.SetYaw(room.StageYaw);
            yield return null;
            game.Interactor.Refresh();
            StringAssert.Contains("ドアを開ける", game.Hud.PromptText);
            Assert.IsTrue(game.Interactor.TryInteract());
            Assert.IsTrue(door.IsOpen);
            yield return Simulate(1f, () => door.IsFullyOpen, 1);
            game.Interactor.Refresh();
            StringAssert.Contains("ドアを閉める", game.Hud.PromptText, "開いたドアは閉められる");

            // 板が動く範囲に人がいると閉めない
            game.Motor.Teleport(CampusBuilder.V(room.Door) + into * 0.6f, room.StageYaw);
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(door.Close());
            Assert.IsTrue(door.IsOpen);
            StringAssert.Contains("離れて", game.Hud.NoticeText);

            // 廊下に戻って E で閉める
            game.Motor.Teleport(front, room.StageYaw);
            yield return new WaitForFixedUpdate();
            game.Interactor.Refresh();
            Assert.IsTrue(game.Interactor.TryInteract());
            Assert.IsFalse(door.IsOpen);
            Assert.AreEqual(Sfx.Kind.Door, Sfx.LastPlayed);
            yield return Simulate(1f, () => door.IsFullyClosed, 1);
            Assert.IsTrue(door.IsFullyClosed);
            yield return Simulate(1.2f, () =>
            {
                game.CameraRig.SetYaw(room.StageYaw);
                game.Motor.Step(Vector2.up, game.CameraRig.FlatForward, false, false, Dt);
                return false;
            });
            Assert.Less(Vector3.Dot(game.Motor.transform.position - CampusBuilder.V(room.Door), into), 0.1f, "閉めたドアは通れない");
        }

        [Test]
        public void 上下の視点は範囲内に収まる()
        {
            var rig = game.CameraRig;
            rig.ApplyLook(new Vector2(0f, 1000f));
            Assert.AreEqual(CameraRig.MinPitch, rig.Pitch, 1e-4f);
            rig.ApplyLook(new Vector2(0f, -1000f));
            Assert.AreEqual(CameraRig.MaxPitch, rig.Pitch, 1e-4f);
            rig.SetYaw(-30f);
            Assert.AreEqual(330f, rig.Yaw, 1e-4f);
        }

        [Test]
        public void 調べる対象は前方の範囲内だけ()
        {
            var terminal = game.Campus.TerminalOf(MathRoom).Interactable;
            var tp = terminal.FocusPoint;
            var into = CampusBuilder.V(Directions.Unit(MathRoom.Into));
            var single = new[] { terminal };
            Assert.AreSame(terminal, PlayerInteractor.FindBest(tp - into * 1.5f, into, single), "正面・範囲内");
            Assert.IsNull(PlayerInteractor.FindBest(tp - into * 1.5f, -into, single), "背を向けている");
            Assert.IsNull(PlayerInteractor.FindBest(tp - into * 4f, into, single), "遠すぎる");
        }
    }

    /// <summary>ゲームの状態の移り方（許されない移り方は例外）。</summary>
    public class GameStateMachineTests
    {
        [Test]
        public void タイトルから始まり_決まった移り方だけができる()
        {
            var s = new GameStateMachine();
            Assert.AreEqual(GameState.Title, s.State);
            Assert.Throws<System.InvalidOperationException>(() => s.EnterLesson());
            Assert.Throws<System.InvalidOperationException>(() => s.Pause());
            s.Start();
            s.UseTerminal();
            Assert.Throws<System.InvalidOperationException>(() => s.Pause(), "教材選びの間はメニューを開かない");
            s.EnterLesson();
            s.Pause();
            Assert.AreEqual(GameState.InLesson, s.ResumeTo);
            s.Resume();
            Assert.AreEqual(GameState.InLesson, s.State);
            s.Pause();
            s.CloseLessonFromPause();
            Assert.AreEqual(GameState.Exploring, s.State);
            s.Pause();
            Assert.Throws<System.InvalidOperationException>(() => s.CloseLessonFromPause(), "教材を開いていない");
            s.Resume();
            s.OpenTablet();
            Assert.Throws<System.InvalidOperationException>(() => s.Pause(), "ゲームパッドの間はメニューを開かない");
            Assert.Throws<System.InvalidOperationException>(() => s.EnterLesson());
            s.CloseTablet();
            Assert.Throws<System.InvalidOperationException>(() => s.CloseTablet());
            s.AskExit();
            s.DeclineExit();
            s.AskExit();
            s.ConfirmExit();
            Assert.AreEqual(GameState.Title, s.State);
            Assert.Throws<System.InvalidOperationException>(() => s.ConfirmExit());
        }
    }
}
