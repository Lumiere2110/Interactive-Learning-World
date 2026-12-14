using System.Collections;
using System.Linq;
using ILW.Camera;
using ILW.Game;
using ILW.Player;
using ILW.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>
    /// 実際にゲームを組み立てて動かす（S5 の完了条件：歩いてブースへ行き、教材を開ける）。
    /// 入力装置の代わりに、Game Core と同じ値を各システムへ直接渡す。
    /// </summary>
    [Timeout(60000)]
    public class GameFlowTests
    {
        private const float Dt = 1f / 60f;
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
            // テストが作ったものだけ消す（テストランナー自身のオブジェクトを消すと実行が止まる）
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        /// <summary>
        /// 固定の時間刻み Dt で seconds 秒ぶん進める。物理の1歩（step）はフレームを待たずに数歩ずつ進め、
        /// その間に1フレーム進めて Update も動かす（エディタのバッチ実行は1フレームが重いため）。
        /// step が true を返したら止める。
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

        private LessonBooth MathBooth => game.Booths.Single(b => b.LessonId.Value == "math.sets.binary-relation");

        [Test]
        public void 教材ごとにブースができ問題は無い()
        {
            CollectionAssert.IsEmpty(game.Catalog.Problems, string.Join("\n", game.Catalog.Problems));
            Assert.AreEqual(game.Catalog.Lessons.Count, game.Booths.Count);
            Assert.AreEqual("集合と二項関係", MathBooth.Title);
            var zone = FacilityLayout.ZoneCenter(ILW.Learning.Core.Subject.Mathematics);
            Assert.Less(Vector3.Distance(MathBooth.transform.position, zone), FacilityLayout.ZoneSize / 2f);
        }

        [UnityTest]
        public IEnumerator スタート地点から歩いてブースに着くと案内が出る()
        {
            var motor = game.Motor;
            var start = motor.transform.position;
            Assert.AreEqual(0f, Vector3.Distance(start, FacilityLayout.SpawnPosition), 0.2f);
            Assert.IsFalse(game.Hud.PromptVisible);

            // ブースへ向かって歩く（最大 12 秒）
            var reached = false;
            var realStart = Time.realtimeSinceStartup;
            var frameStart = Time.frameCount;
            yield return Simulate(12f, () =>
            {
                var to = MathBooth.transform.position - motor.transform.position;
                to.y = 0f;
                game.CameraRig.SetYaw(Quaternion.LookRotation(to).eulerAngles.y);
                motor.Step(to.magnitude > 1.8f ? Vector2.up : Vector2.zero, game.CameraRig.FlatForward, false, false, Dt);
                game.Interactor.Refresh();
                reached = game.Interactor.Current == MathBooth.Interactable;
                return reached;
            });
            var frames = Time.frameCount - frameStart;
            Debug.Log("[ILW.Tests] 歩行: " + frames + " フレーム / 実時間 " + (Time.realtimeSinceStartup - realStart).ToString("F2") + " 秒");

            Assert.IsTrue(reached, "ブースに着いて調べられる状態になる");
            Assert.IsTrue(game.Hud.PromptVisible);
            StringAssert.Contains("集合と二項関係", game.Hud.PromptText);
            Assert.IsTrue(MathBooth.IsFocused, "注目されたブースは光る");
            Assert.Greater(Vector3.Distance(start, motor.transform.position), 5f, "実際に移動している");
        }

        [UnityTest]
        public IEnumerator 調べると教材が開き閉じると探索に戻る()
        {
            PlaceInFrontOf(MathBooth);
            yield return null;
            Assert.IsTrue(game.Interactor.TryInteract());

            Assert.AreEqual(GameState.InLesson, game.States.State);
            Assert.IsNotNull(game.Session);
            Assert.AreEqual("math.sets.binary-relation", game.Session.Id.Value);
            Assert.IsTrue(game.LessonPanel.IsOpen);
            Assert.AreEqual("集合と二項関係", game.LessonPanel.TitleText);
            Assert.IsNotNull(game.LessonPanel.View, "この教材には専用の画面がある");
            StringAssert.DoesNotContain("開発中", game.LessonPanel.NoticeText, "この教材に未実装の項目は無い（S7 で解説と練習問題を実装）");
            Assert.IsNotNull(game.Stage, "3D 表示の場所がある");
            Assert.IsTrue(game.CameraRig.IsObserving, "カメラは観察に切り替わる");
            Assert.IsTrue(MathBooth.IsPresenting);
            Assert.IsFalse(game.Motor.InputEnabled, "教材中はキャラクターが動かない");
            Assert.IsFalse(game.Hud.PromptVisible);

            // 教材中に移動を指示しても動かない
            var p = game.Motor.transform.position;
            yield return Simulate(0.4f, () => { game.Motor.Step(Vector2.up, Vector3.forward, true, false, Dt); return false; });
            Assert.Less(Vector3.Distance(p, game.Motor.transform.position), 0.05f);

            var session = game.Session;
            game.CloseLesson();
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.IsTrue(session.IsEnded);
            Assert.IsNull(game.Session);
            Assert.IsFalse(game.LessonPanel.IsOpen);
            Assert.IsNull(game.Stage, "3D 表示は片付く");
            Assert.IsFalse(game.CameraRig.IsObserving);
            Assert.IsFalse(MathBooth.IsPresenting);
            Assert.IsTrue(game.Motor.InputEnabled);
            Assert.IsTrue(game.Hud.PromptVisible, "戻るとまたブースの案内が出る");
        }

        [UnityTest]
        public IEnumerator 教材を開き直すと前回の続きから始まり_最初に戻すで初期状態になる()
        {
            // S5 では「開き直すと初期状態」だったが、S7 で進捗を保存し続きから始めるようにした
            PlaceInFrontOf(MathBooth);
            yield return null;
            game.Interactor.TryInteract();
            game.Session.SetParameter("size", ILW.Learning.Core.ParameterValue.Integer(7));
            game.CloseLesson();
            game.Interactor.TryInteract();
            Assert.AreEqual(7, game.Session.Snapshot.Parameters["size"].AsInteger);
            game.LessonPanel.FindButton("ResetButton").onClick.Invoke();
            Assert.AreEqual(4, game.Session.Snapshot.Parameters["size"].AsInteger);
            game.CloseLesson();
        }

        [UnityTest]
        public IEnumerator 歩くと手足が動き止まると戻る()
        {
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
        public IEnumerator 壁を通り抜けない()
        {
            game.Motor.Teleport(new Vector3(0f, 0f, FacilityLayout.HallHalfSize - 2f), 0f);
            yield return Simulate(3f, () => { game.Motor.Step(Vector2.up, Vector3.forward, true, false, Dt); return false; });
            Assert.Less(game.Motor.transform.position.z, FacilityLayout.HallHalfSize);
        }

        [UnityTest]
        public IEnumerator 一人称と三人称を切り替えられる()
        {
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
            var booth = MathBooth.Interactable;
            var bp = booth.FocusPoint;
            var single = new[] { booth };
            Assert.AreSame(booth, PlayerInteractor.FindBest(bp + new Vector3(0, 0, -2f), Vector3.forward, single), "正面・範囲内");
            Assert.IsNull(PlayerInteractor.FindBest(bp + new Vector3(0, 0, -2f), Vector3.back, single), "背を向けている");
            Assert.IsNull(PlayerInteractor.FindBest(bp + new Vector3(0, 0, -4f), Vector3.forward, single), "遠すぎる");
        }

        private void PlaceInFrontOf(LessonBooth booth)
        {
            game.Motor.Teleport(booth.transform.position + new Vector3(0f, 0f, -1.9f), 0f);
            game.CameraRig.SetYaw(0f);
            game.Interactor.Refresh();
        }
    }
}
