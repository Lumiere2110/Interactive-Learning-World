using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Campus;
using ILW.EMBuilding.Layout;
using ILW.Game;
using ILW.LessonViews.Physics.Electrostatics;
using ILW.Lessons.Physics.Electrostatics;
using ILW.Save;
using ILW.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CompassDirection = ILW.Lessons.Physics.Electrostatics.CompassDirection;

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
            var b = game.Menus.FindButton(name) ?? game.LessonPanel.FindButton(name);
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
        private IEnumerator OpenCoulomb()
        {
            yield return Create(GameBootstrap.Facility.EMBuilding);
            game.UseTerminal(game.EM.TerminalOf(1));
            Assert.AreEqual(GameState.ChoosingLesson, game.States.State);
            Press("Pick_" + CoulombLesson.IdText);
            yield return null;
            Assert.AreEqual(GameState.InLesson, game.States.State);
        }

        [UnityTest]
        public IEnumerator 実験装置からクーロンの法則を開くと実験台の上に電荷と力の矢印が出る()
        {
            yield return OpenCoulomb();
            var view = game.LessonPanel.View as CoulombView;
            Assert.IsNotNull(view, "研究棟の教材の画面");
            Assert.AreEqual(2, view.Stage.ArrowCount);
            var expected = (float)CoulombDisplay.ForceScale.Length(view.Result.Magnitude);
            Assert.AreEqual(expected, view.Stage.ArrowLength1, 1e-5f, "矢印の長さは表示の約束（対数）どおり");
            // 引き合う：矢印は 2 つの電荷の外側から電荷を指す（相手の電荷を突き抜けない）
            var c1 = view.Stage.Charge1.localPosition;
            var c2 = view.Stage.Charge2.localPosition;
            Assert.LessOrEqual(view.Stage.ArrowStart1.x + view.Stage.ArrowLength1, c1.x + 1e-4f, "q1 の矢印は q1 より左にあり、先が q1 に向く");
            Assert.GreaterOrEqual(view.Stage.ArrowStart2.x - view.Stage.ArrowLength2, c2.x - 1e-4f, "q2 の矢印は q2 より右にあり、先が q2 に向く");
            StringAssert.Contains("21.6 μN", view.ResultText);
            StringAssert.Contains("k = 1/(4πε0) = 8.9876×10^9", view.TheoryText, "k は CODATA の ε0 から計算した値");
            // 盤の上：q1 は左、q2 は右（2 倍に拡大）、距離 5 cm → 3D で 10 cm
            Assert.AreEqual(0.10f, Vector3.Distance(view.Stage.Charge1.position, view.Stage.Charge2.position), 1e-3f);
            var bench = CampusBuilder.V(game.EMPlan.Bench);
            Assert.Less(Vector2.Distance(new Vector2(game.Stage.position.x, game.Stage.position.z), new Vector2(bench.x, bench.z)), 0.01f, "3D 表示は実験台の盤の上");
            Assert.IsFalse(game.Plan == null ? false : game.Plan.Wings.Any(w => w.Rooms.Any(r => r.Lessons.Any(id => id.Value == CoulombLesson.IdText))), "キャンパスの棟には出ない");
            game.CloseLesson();
            Assert.AreEqual(GameState.Exploring, game.States.State);
        }

        [UnityTest]
        public IEnumerator 予測を決めて実験し_比較で一致を判定する()
        {
            yield return OpenCoulomb();
            var view = (CoulombView)game.LessonPanel.View;
            view.SelectStep(CoulombStep.Predict);
            Assert.IsNotNull(view.Task);
            StringAssert.Contains("いま q1 = +3 nC、q2 = -2 nC、r = 5 cm。", view.PromptText);
            Press("Pred_commit");
            Assert.IsFalse(view.Committed, "倍率と向きを選ぶまで決められない");
            view.ChooseRatio(view.Task.CorrectRatio);
            view.ChooseKind(view.Task.CorrectKind);
            Press("Pred_commit");
            Assert.IsTrue(view.Committed);
            Assert.AreEqual(CoulombStep.Experiment, view.Step);
            var after = view.Task.After;
            Press("Exp_apply");
            Assert.IsTrue(view.Applied);
            Assert.AreEqual(after, view.Result.Setting, "予測した変更が実験台の設定になる");
            Assert.IsTrue(view.Comparison.RatioCorrect && view.Comparison.KindCorrect);
            Press("Exp_compare");
            Assert.AreEqual(CoulombStep.Compare, view.Step);
            StringAssert.Contains("一致", view.CompareText);
            Press("Cmp_again");
            Assert.AreEqual(CoulombStep.Predict, view.Step);
            Assert.IsFalse(view.Committed);
            Assert.AreEqual(after, view.Task.Before, "次の予測はいまの設定から");
        }

        [UnityTest]
        public IEnumerator 範囲外の値は理由を出して拒否し_確認問題では力の矢印を隠す()
        {
            yield return OpenCoulomb();
            var view = (CoulombView)game.LessonPanel.View;
            view.SelectStep(CoulombStep.Experiment);
            for (var i = 0; i < 3; i++) Press("Val_q1_plus5");
            Assert.AreEqual(8, view.Result.Setting.Q1, "+3 → +8 → 範囲外（13）は拒否して 8 のまま");
            StringAssert.Contains("範囲外", game.LessonPanel.NoticeText);
            Press("ViewTab_Exercise");
            Assert.IsTrue(view.ExerciseMode);
            Assert.AreEqual(0, view.Stage.ArrowCount, "力の矢印と値は答えになるので出さない");
            Press("ViewTab_Observe");
            Assert.AreEqual(2, view.Stage.ArrowCount);
        }

        private IEnumerator OpenEM(string id)
        {
            yield return Create(GameBootstrap.Facility.EMBuilding);
            game.UseTerminal(game.EM.TerminalOf(1));
            Press("Pick_" + id);
            yield return null;
            Assert.AreEqual(GameState.InLesson, game.States.State);
        }

        [UnityTest]
        public IEnumerator 実験装置のメニューは実験1_2_3の順に並ぶ()
        {
            yield return Create(GameBootstrap.Facility.EMBuilding);
            game.UseTerminal(game.EM.TerminalOf(1));
            var names = game.Menus.ButtonNames().Where(n => n.StartsWith("Pick_") && n != "Pick_Cancel").ToArray();
            CollectionAssert.AreEqual(new[] { "Pick_" + CoulombLesson.IdText, "Pick_" + FieldLesson.IdText, "Pick_" + SuperpositionLesson.IdText }, names);
        }

        [UnityTest]
        public IEnumerator 実験2_電場とFの矢印が出て_試験電荷を変えてもEは同じ()
        {
            yield return OpenEM(FieldLesson.IdText);
            var view = game.LessonPanel.View as FieldView;
            Assert.IsNotNull(view);
            var arrows = view.Stage.Arrows;
            Assert.IsTrue(arrows.ContainsKey("Field") && arrows.ContainsKey("Force"));
            Assert.Greater(arrows.Keys.Count(k => k.StartsWith("Grid_")), 20, "盤全体の電場の目安");
            Assert.AreEqual((float)FieldDisplay.FieldScale.Length(view.Result.Field.Length), arrows["Field"].length, 1e-5f);
            Assert.Greater(Vector3.Dot(arrows["Field"].dir, Vector3.right), 0.999f, "正の Q の右の点：E は右向き（外向き）");
            Assert.Greater(Vector3.Dot(arrows["Force"].dir, Vector3.right), 0.999f, "F（3.6 μN と小さい）も盤に沿って右向き（立たない）");
            StringAssert.Contains("3.60 kN/C", view.ResultText);
            view.SelectStep(CoulombStep.Experiment);
            Press("Val_test_plus");
            Assert.AreEqual(2, view.Result.Setting.Test);
            StringAssert.Contains("E = 3.60 kN/C", view.ResultText, "q を 2 倍にしても E は同じ");
            StringAssert.Contains("F = 7.19 μN", view.ResultText, "F は 2 倍");
            for (var i = 0; i < 2; i++) Press("Val_test_plus5");
            Assert.AreEqual(2, view.Result.Setting.Test, "+7 は範囲外で拒否");
            StringAssert.Contains("範囲外", game.LessonPanel.NoticeText);

            view.SelectStep(CoulombStep.Predict);
            Assert.IsNotNull(view.Task);
            view.ChooseRatio(view.Task.CorrectRatio);
            view.ChooseSame(view.Task.CorrectSame);
            Press("Pred_commit");
            Press("Exp_apply");
            Assert.AreEqual(view.Task.After, view.Result.Setting);
            Assert.IsTrue(view.Comparison.RatioCorrect && view.Comparison.DirectionCorrect);
            Press("Exp_compare");
            StringAssert.Contains("一致", view.CompareText);

            Press("ViewTab_Exercise");
            Assert.AreEqual(0, view.Stage.ArrowCount, "確認問題では電場・力の矢印を出さない");
            game.CloseLesson();
        }

        [UnityTest]
        public IEnumerator 実験3_予測を決めるまで電気力線を隠し_実験で重ね合わせを見せる()
        {
            yield return OpenEM(SuperpositionLesson.IdText);
            var view = game.LessonPanel.View as SuperpositionView;
            Assert.IsNotNull(view);
            Assert.Greater(view.Stage.LineCount, 8, "双極子の電気力線");
            var arrows = view.Stage.Arrows;
            Assert.IsTrue(arrows.ContainsKey("Field_A") && arrows.ContainsKey("Field_B") && arrows.ContainsKey("Net"));
            Assert.Greater(Vector3.Dot(arrows["Net"].dir, Vector3.right), 0.999f, "双極子の上の点：合成電場は右（+ から − へ）");
            StringAssert.Contains("2.54 kN/C", view.ResultText);

            view.SelectStep(CoulombStep.Predict);
            Assert.IsNotNull(view.Task);
            Assert.AreEqual(0, view.Stage.LineCount, "予測の間は電気力線を出さない");
            Assert.AreEqual(0, view.Stage.ArrowCount);
            Assert.IsNotNull(view.Stage.Find("Point"), "問題の P の印は出す");
            Press("Pred_dir_" + CompassDirection.Id(view.Task.CorrectDirection));
            Press("Pred_commit");
            Assert.AreEqual(CoulombStep.Experiment, view.Step);
            Assert.AreEqual(0, view.Stage.LineCount, "P を置くまでは出さない");
            Press("Exp_apply");
            Assert.AreEqual(view.Task.After, view.Result.Setting);
            Assert.Greater(view.Stage.LineCount, 0);
            Press("Exp_compare");
            StringAssert.Contains("一致", view.CompareText);

            view.SelectStep(CoulombStep.Experiment);
            Press("Preset_three");
            Assert.AreEqual(3, view.Result.Contributions.Count);
            Press("Edit_p");
            var px = view.Result.Setting.PX;
            Press("Val_px_plus5");
            Assert.AreEqual(px + 5, view.Result.Setting.PX);
            Press("Edit_a");
            for (var i = 0; i < 4; i++) Press("Val_xa_plus5");
            Assert.AreEqual(5, view.Result.Setting.Charges[0].X, "A を (−10, −5) から右へ。(10, −5) は B と同じ点なので 4 回目は拒否");
            StringAssert.Contains("同じ点", game.LessonPanel.NoticeText);

            Press("ViewTab_Exercise");
            Assert.AreEqual(0, view.Stage.LineCount, "確認問題では電気力線を出さない");
            game.CloseLesson();
        }
    }
}
