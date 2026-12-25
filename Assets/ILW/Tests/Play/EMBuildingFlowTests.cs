using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Campus;
using ILW.EMBuilding.Layout;
using ILW.Experiments;
using ILW.Game;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.LessonViews.Physics.Electrostatics;
using ILW.Lessons.Physics.Electrostatics;
using ILW.Models.Physics.Display;
using ILW.PhysicsBoard;
using ILW.Save;
using ILW.Visualization.Text;
using ILW.World;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using CompassDirection = ILW.Models.Physics.Display.CompassDirection;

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
            GameBootstrap.EMLessonsOverride = null;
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
            Assert.AreEqual(game.EMPlan.Floors.Count(f => f.Open), game.EM.Terminals.Count, "実験装置は教材のある階だけ");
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

        /// <summary>かごから扉を通ってホールへ出て、実験室の扉の前まで歩く（着けなければ失敗）。</summary>
        private IEnumerator WalkFromElevatorToRoomDoor(int floor)
        {
            var y = EMBuildingLayout.FloorY(floor);
            yield return WalkTo(CampusBuilder.V(game.EMPlan.ElevatorDoor + new Vec2(0f, -1.2f), y), 10f, 0.3f);
            var front = CampusBuilder.V(game.EMPlan.RoomDoor + new Vec2(-1.5f, 0f), y);
            yield return WalkTo(front, 10f, 0.3f);
            Assert.Less(FlatDistance(game.Motor.transform.position, front), 0.4f, floor + " 階の実験室の扉の前まで歩ける");
        }

        [UnityTest]
        public IEnumerator 作っていない階の実験室は閉じていて入れない_出口は1階だけ()
        {
            GameBootstrap.EMLessonsOverride = new Dictionary<int, IReadOnlyList<string>> { { 1, new[] { CoulombLesson.IdText } } };
            yield return Create(GameBootstrap.Facility.EMBuilding);
            game.GoToFloor(2);
            yield return null;
            var p = game.EMPlan;
            var y = EMBuildingLayout.FloorY(2);
            yield return WalkFromElevatorToRoomDoor(2);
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
            game.CloseLesson();
            Assert.AreEqual(GameState.Exploring, game.States.State);
        }

        [UnityTest]
        public IEnumerator 研究棟の実験1から3はキャンパスの棟に出ない()
        {
            yield return Create(GameBootstrap.Facility.Campus);
            Assert.IsNotNull(game.Plan, "キャンパス起動時は Plan がある");
            CollectionAssert.IsEmpty(game.Catalog.Problems, string.Join("\n", game.Catalog.Problems));
            foreach (var emId in new[] { CoulombLesson.IdText, FieldLesson.IdText, SuperpositionLesson.IdText })
            {
                Assert.IsTrue(game.Catalog.Lessons.Any(l => l.Id.Value == emId), emId + " は教材一覧にある");
                Assert.IsFalse(game.Plan.Wings.Any(w => w.Rooms.Any(r => r.Lessons.Any(id => id.Value == emId))), emId + " はキャンパスの棟に出ない");
            }
        }

        [UnityTest]
        public IEnumerator 予測を決めて実験し_比較で一致を判定する()
        {
            yield return OpenCoulomb();
            var view = (CoulombView)game.LessonPanel.View;
            view.SelectStep(ExperimentStep.Predict);
            Assert.IsNotNull(view.Task);
            StringAssert.Contains("いま q1 = +3 nC、q2 = -2 nC、r = 5 cm。", view.PromptText);
            Press("Pred_commit");
            Assert.IsFalse(view.Committed, "倍率と向きを選ぶまで決められない");
            view.ChooseRatio(view.Task.CorrectRatio);
            view.ChooseKind(view.Task.CorrectKind);
            Press("Pred_commit");
            Assert.IsTrue(view.Committed);
            Assert.AreEqual(ExperimentStep.Experiment, view.Step);
            var after = view.Task.After;
            Press("Exp_apply");
            Assert.IsTrue(view.Applied);
            Assert.AreEqual(after, view.Result.Setting, "予測した変更が実験台の設定になる");
            Assert.IsTrue(view.Comparison.RatioCorrect && view.Comparison.KindCorrect);
            Press("Exp_compare");
            Assert.AreEqual(ExperimentStep.Compare, view.Step);
            StringAssert.Contains("一致", view.CompareText);
            Press("Cmp_again");
            Assert.AreEqual(ExperimentStep.Predict, view.Step);
            Assert.IsFalse(view.Committed);
            Assert.AreEqual(after, view.Task.Before, "次の予測はいまの設定から");
        }

        [UnityTest]
        public IEnumerator 範囲外の値は理由を出して拒否し_確認問題では力の矢印を隠す()
        {
            yield return OpenCoulomb();
            var view = (CoulombView)game.LessonPanel.View;
            view.SelectStep(ExperimentStep.Experiment);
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
        public IEnumerator 教材を割り当てた階の実験室が開き_その階の実験だけが選べて_その階の実験台に出る()
        {
            GameBootstrap.EMLessonsOverride = new Dictionary<int, IReadOnlyList<string>>
            {
                { 1, new[] { CoulombLesson.IdText } }, { 2, new[] { SuperpositionLesson.IdText, FieldLesson.IdText } },
            };
            yield return Create(GameBootstrap.Facility.EMBuilding);
            string[] Picks() => game.Menus.ButtonNames().Where(n => n.StartsWith("Pick_") && n != "Pick_Cancel").ToArray();
            game.UseTerminal(game.EM.TerminalOf(1));
            CollectionAssert.AreEqual(new[] { "Pick_" + CoulombLesson.IdText }, Picks());
            game.CancelChoosing();

            game.GoToFloor(2);
            StringAssert.DoesNotContain("準備中", game.Hud.NoticeText);
            Assert.AreEqual(2, game.EM.Terminals.Count);
            game.WorldMap.TryFind("em.2.room", out var d);
            Assert.IsFalse(d.Place.Preparing, "マップにも準備中と出さない");
            // ホールから扉を通って実験室へ歩いて入れる
            yield return null;
            yield return WalkFromElevatorToRoomDoor(2);
            yield return WalkTo(CampusBuilder.V(game.EMPlan.RoomDoor + new Vec2(1.5f, 0f)), 6f);
            Assert.IsTrue(game.EMPlan.Room.Contains(new Vec2(game.Motor.transform.position.x, game.Motor.transform.position.z)), "2 階の実験室に入れる");

            game.UseTerminal(game.EM.TerminalOf(2));
            CollectionAssert.AreEqual(new[] { "Pick_" + SuperpositionLesson.IdText, "Pick_" + FieldLesson.IdText }, Picks());
            Press("Pick_" + FieldLesson.IdText);
            yield return null;
            Assert.AreEqual(GameState.InLesson, game.States.State);
            var view = (FieldView)game.LessonPanel.View;
            Assert.AreEqual(2, EMBuildingLayout.FloorAt(view.Stage.transform.position.y), "2 階の実験台の上に出る");
            StringAssert.Contains("更新日：2026-12-21", view.TheoryText);
            StringAssert.Contains("NIST", view.TheoryText);
        }

        [UnityTest]
        public IEnumerator 理論の文は_画面に入りきらなくても最後の出典まで流して読める([Values(CoulombLesson.IdText, FieldLesson.IdText, SuperpositionLesson.IdText)] string id)
        {
            yield return OpenEM(id);
            yield return null;
            Canvas.ForceUpdateCanvases();
            var text = game.LessonPanel.GetComponentsInChildren<UnityEngine.UI.Text>().Single(t => t.name == "Theory");
            StringAssert.Contains("更新日", UiKit.Plain(text), id);
            var scroll = text.GetComponentInParent<UnityEngine.UI.ScrollRect>();
            Assert.IsNotNull(scroll, id + "：流せる欄の中にある");
            scroll.verticalNormalizedPosition = 0f;
            Canvas.ForceUpdateCanvases();
            Vector3[] t4 = new Vector3[4], v4 = new Vector3[4], c4 = new Vector3[4];
            text.rectTransform.GetWorldCorners(t4);
            ((RectTransform)scroll.transform).GetWorldCorners(v4);
            ((RectTransform)scroll.transform.parent).GetWorldCorners(c4);
            Assert.GreaterOrEqual(t4[0].y, v4[0].y - 0.5f, id + "：最後まで流すと文の下の端が欄に入る");
            Assert.GreaterOrEqual(v4[0].y, c4[0].y - 0.5f, id + "：欄は列からはみ出さない");
            Assert.GreaterOrEqual(text.rectTransform.rect.height, text.preferredHeight - 1f, id + "：文は欠けない");
        }

        [UnityTest]
        public IEnumerator どの階にも割り当てていない研究棟の教材は_隠さず知らせる()
        {
            GameBootstrap.EMLessonsOverride = new Dictionary<int, IReadOnlyList<string>> { { 1, new[] { CoulombLesson.IdText, FieldLesson.IdText } } };
            yield return Create(GameBootstrap.Facility.EMBuilding);
            Assert.IsTrue(game.Hud.GetComponentsInChildren<UnityEngine.UI.Text>(true).Single(t => t.name == "Warnings").text.Contains(SuperpositionLesson.IdText));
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
            view.SelectStep(ExperimentStep.Experiment);
            Press("Val_test_plus");
            Assert.AreEqual(2, view.Result.Setting.Test);
            StringAssert.Contains("E = 3.60 kN/C", view.ResultText, "q を 2 倍にしても E は同じ");
            StringAssert.Contains("F = 7.19 μN", view.ResultText, "F は 2 倍");
            for (var i = 0; i < 2; i++) Press("Val_test_plus5");
            Assert.AreEqual(2, view.Result.Setting.Test, "+7 は範囲外で拒否");
            StringAssert.Contains("範囲外", game.LessonPanel.NoticeText);

            view.SelectStep(ExperimentStep.Predict);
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

            view.SelectStep(ExperimentStep.Predict);
            Assert.IsNotNull(view.Task);
            Assert.AreEqual(0, view.Stage.LineCount, "予測の間は電気力線を出さない");
            Assert.AreEqual(0, view.Stage.ArrowCount);
            Assert.IsNotNull(view.Stage.Find("Point"), "問題の P の印は出す");
            Press("Pred_dir_" + CompassDirection.Id(view.Task.CorrectDirection));
            Press("Pred_commit");
            Assert.AreEqual(ExperimentStep.Experiment, view.Step);
            Assert.AreEqual(0, view.Stage.LineCount, "P を置くまでは出さない");
            Press("Exp_apply");
            Assert.AreEqual(view.Task.After, view.Result.Setting);
            Assert.Greater(view.Stage.LineCount, 0);
            Press("Exp_compare");
            StringAssert.Contains("一致", view.CompareText);

            view.SelectStep(ExperimentStep.Experiment);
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

        private IEnumerator ReopenEM(string id)
        {
            if (game.States.State == GameState.InLesson) game.CloseLesson();
            game.UseTerminal(game.EM.TerminalOf(1));
            Press("Pick_" + id);
            yield return null;
            Assert.AreEqual(GameState.InLesson, game.States.State);
        }

        private void StepParameterTo(string id, int target)
        {
            while (game.Session.Snapshot.Parameters[id].AsInteger < target) Press("Val_" + id + "_plus");
            while (game.Session.Snapshot.Parameters[id].AsInteger > target) Press("Val_" + id + "_minus");
        }

        [UnityTest]
        public IEnumerator 実験1_予測とリセットや手動変更で矛盾しない()
        {
            yield return OpenCoulomb();
            var view = (CoulombView)game.LessonPanel.View;

            // 未確定のまま「2 予測」を開いてリセットすると、問題文と 3D が初期設定で揃う
            view.SelectStep(ExperimentStep.Experiment);
            Press("Val_q1_plus5");
            Assert.AreEqual(8, view.Result.Setting.Q1);
            view.SelectStep(ExperimentStep.Predict);
            StringAssert.Contains("q1 = +8 nC", view.PromptText);
            Press("ResetButton");
            Assert.AreEqual(CoulombLesson.Initial, view.Result.Setting);
            Assert.AreEqual(CoulombLesson.Initial, view.Task.Before);
            StringAssert.Contains("q1 = +3 nC", view.PromptText);
            StringAssert.DoesNotContain("q1 = +8 nC", view.PromptText);

            // 予測を確定し、手動で課題の「変えた後」と同じ設定にすると比較へ進める
            view.ChooseRatio(view.Task.CorrectRatio);
            view.ChooseKind(view.Task.CorrectKind);
            Press("Pred_commit");
            Assert.IsFalse(view.Applied);
            var after = view.Task.After;
            StepParameterTo(CoulombLesson.Q1, after.Q1);
            StepParameterTo(CoulombLesson.Q2, after.Q2);
            StepParameterTo(CoulombLesson.R, after.R);
            Assert.IsTrue(view.Applied, "手動で課題の変えた後にすると適用済みになる");
            Assert.IsNotNull(view.Comparison);
            StringAssert.Contains("変える前の力", view.ExperimentText);

            // 適用後に「最初に戻す」で別の設定に変えると、矛盾した倍率文は出ず、比較の記録は残る
            Press("ResetButton");
            Assert.AreEqual(CoulombLesson.Initial, view.Result.Setting);
            StringAssert.DoesNotContain("変える前の力", view.ExperimentText);
            StringAssert.Contains("値を自由に変えて", view.ExperimentText);
            Press("Exp_compare");
            StringAssert.Contains("一致", view.CompareText);

            // 予測確定後に課題と違う設定へ変えても、「予測した変更を行う」で課題の設定にできる
            Press("Cmp_again");
            view.ChooseRatio(view.Task.CorrectRatio);
            view.ChooseKind(view.Task.CorrectKind);
            Press("Pred_commit");
            var expectedAfter = view.Task.After;
            Press("Val_r_plus");
            Assert.IsFalse(view.Applied);
            Press("Exp_apply");
            Assert.IsTrue(view.Applied);
            Assert.AreEqual(expectedAfter, view.Result.Setting);
            game.CloseLesson();
        }

        [UnityTest]
        public IEnumerator 実験2_予測とリセットや手動変更で矛盾しない()
        {
            yield return OpenEM(FieldLesson.IdText);
            var view = (FieldView)game.LessonPanel.View;

            // 未確定のまま「2 予測」でリセットすると課題を作り直す
            view.SelectStep(ExperimentStep.Experiment);
            Press("Val_source_plus5");
            Assert.AreEqual(9, view.Result.Setting.Source);
            view.SelectStep(ExperimentStep.Predict);
            StringAssert.Contains("Q = +9 nC", view.PromptText);
            Press("ResetButton");
            Assert.AreEqual(FieldLesson.Initial, view.Result.Setting);
            Assert.AreEqual(FieldLesson.Initial, view.Task.Before);
            StringAssert.Contains("Q = +4 nC", view.PromptText);
            StringAssert.DoesNotContain("Q = +9 nC", view.PromptText);

            // 予測確定後、手動で課題の「変えた後」にすると適用済みになり比較へ進める
            view.ChooseRatio(view.Task.CorrectRatio);
            view.ChooseSame(view.Task.CorrectSame);
            Press("Pred_commit");
            var after = view.Task.After;
            StepParameterTo(FieldLesson.Source, after.Source);
            StepParameterTo(FieldLesson.Test, after.Test);
            StepParameterTo(FieldLesson.X, after.X);
            StepParameterTo(FieldLesson.Y, after.Y);
            Assert.IsTrue(view.Applied);
            Assert.IsNotNull(view.Comparison);
            StringAssert.Contains("変える前の E", view.ExperimentText);

            // 適用後に「最初に戻す」で別の設定に変えると自由実験の表示になり、比較の記録は残る
            Press("ResetButton");
            Assert.AreEqual(FieldLesson.Initial, view.Result.Setting);
            StringAssert.DoesNotContain("変える前の E", view.ExperimentText);
            StringAssert.Contains("Q・q・P を変えて", view.ExperimentText);
            Press("Exp_compare");
            StringAssert.Contains("一致", view.CompareText);
            game.CloseLesson();
        }

        [UnityTest]
        public IEnumerator 実験3_予測とリセットや手動変更やプリセットで電気力線が隠れたままにならない()
        {
            yield return OpenEM(SuperpositionLesson.IdText);
            var view = (SuperpositionView)game.LessonPanel.View;

            // 未確定のまま「2 予測」でリセットすると、初期配置の課題に作り直し答えは隠したまま
            view.SelectStep(ExperimentStep.Experiment);
            Press("Preset_three");
            view.SelectStep(ExperimentStep.Predict);
            StringAssert.Contains("C = -4 nC", view.PromptText);
            Assert.IsFalse(view.AnswersShown);
            Assert.AreEqual(0, view.Stage.LineCount);
            Press("ResetButton");
            Assert.AreEqual(SuperpositionLesson.Initial, view.Result.Setting);
            Assert.AreEqual(SuperpositionLesson.Initial, view.Task.Before);
            StringAssert.DoesNotContain("C = -4 nC", view.PromptText);
            Assert.IsFalse(view.AnswersShown, "予測を決める前は答えを見せない");
            Assert.AreEqual(0, view.Stage.LineCount);

            // 予測確定直後（まだ課題の前の設定のまま）は答えを見せない
            Press("Pred_dir_" + CompassDirection.Id(view.Task.CorrectDirection));
            Press("Pred_commit");
            Assert.IsFalse(view.AnswersShown);
            Assert.AreEqual(0, view.Stage.LineCount);
            Assert.AreEqual(0, view.Stage.ArrowCount);

            // 課題と違う設定（プリセット）に変えると、電気力線・矢印・結果が隠れたままにならない
            var taskAfter = view.Task.After;
            Press("Preset_three");
            Assert.IsFalse(view.Applied);
            Assert.IsTrue(view.AnswersShown, "課題と違う設定では隠れたままにしない");
            Assert.Greater(view.Stage.LineCount, 0);
            Assert.Greater(view.Stage.ArrowCount, 0);
            StringAssert.DoesNotContain("出さない", view.ResultText);

            // 後から「予測した変更を行う」を押すと課題の設定になり比較へ進める
            Press("Exp_apply");
            Assert.IsTrue(view.Applied);
            Assert.AreEqual(taskAfter, view.Result.Setting);
            Assert.IsTrue(view.AnswersShown);
            Press("Exp_compare");
            StringAssert.Contains("一致", view.CompareText);

            // 適用後に別設定に変えても比較の記録は残り、実験欄は自由実験の表示になる
            view.SelectStep(ExperimentStep.Experiment);
            Press("Preset_same");
            StringAssert.Contains("配置を選ぶか", view.ExperimentText);
            Press("Exp_compare");
            StringAssert.Contains("一致", view.CompareText);

            // 予測確定後、手動で課題の「変えた後」と同じ P に動かすと比較へ進める
            Press("ResetButton");
            Press("Cmp_again");
            Press("Pred_dir_" + CompassDirection.Id(view.Task.CorrectDirection));
            Press("Pred_commit");
            var target = view.Task.After;
            Assert.AreEqual(Presets.Dipole, view.Task.Before);
            void MoveCoord(string id, int dest)
            {
                while (game.Session.Snapshot.Parameters[id].AsInteger < dest) Press("Val_" + id + "_plus5");
                while (game.Session.Snapshot.Parameters[id].AsInteger > dest) Press("Val_" + id + "_minus5");
            }
            if (target.PX == -10 || target.PX == 10)
            {
                MoveCoord(SuperpositionLesson.PY, target.PY);
                MoveCoord(SuperpositionLesson.PX, target.PX);
            }
            else
            {
                MoveCoord(SuperpositionLesson.PX, target.PX);
                MoveCoord(SuperpositionLesson.PY, target.PY);
            }
            Assert.AreEqual(target, view.Result.Setting);
            Assert.IsTrue(view.Applied, "手動で課題の P に合わせると適用済みになる");
            Assert.IsTrue(view.AnswersShown);
            Assert.Greater(view.Stage.LineCount, 0);
            Press("Exp_compare");
            StringAssert.Contains("一致", view.CompareText);
            game.CloseLesson();
        }

        [UnityTest]
        public IEnumerator 実験1と実験2と実験3のステージは動的メッシュだけを破棄し共有マテリアルとフォントを壊さない()
        {
            List<Mesh> DynamicMeshes(Component root) =>
                root.GetComponentsInChildren<MeshFilter>(true).Where(mf => mf.GetComponent<TextMeshPro>() == null).Select(mf => mf.sharedMesh).ToList();
            List<Material> SharedMaterials(Component root) =>
                root.GetComponentsInChildren<MeshRenderer>(true).Where(mr => mr.GetComponentInParent<TextMeshPro>(true) == null).Select(mr => mr.sharedMaterial).Distinct().ToList();

            // 実験 1（CoulombStage）
            yield return OpenCoulomb();
            var v1 = (CoulombView)game.LessonPanel.View;
            var font = Fonts.World;
            Assert.IsNotNull(font);
            var m1 = DynamicMeshes(v1.Stage);
            var mats1 = SharedMaterials(v1.Stage);
            var names1 = mats1.Select(m => m.name).ToList();
            Assert.IsNotEmpty(m1);
            Assert.IsNotEmpty(mats1);
            v1.SelectStep(ExperimentStep.Experiment);
            Press("Val_r_plus");
            yield return null;
            Assert.IsTrue(m1.All(m => m == null), "CoulombStage 再描画で古い動的メッシュを破棄する");
            CollectionAssert.IsEmpty(names1.Where((_, i) => mats1[i] == null), "共有マテリアルは壊さない");
            Assert.IsTrue(font != null, "フォントは壊さない");

            var m1After = DynamicMeshes(v1.Stage);
            Assert.IsNotEmpty(m1After);
            Assert.IsTrue(m1After.All(m => m != null));
            game.CloseLesson();
            yield return null;
            Assert.IsTrue(m1After.All(m => m == null), "CoulombStage 破棄時に動的メッシュを破棄する");
            Assert.IsTrue(mats1.All(m => m != null));
            Assert.IsTrue(font != null);

            // 実験 2（BoardStage：球・点印・格子矢印・E/F 矢印）
            yield return ReopenEM(FieldLesson.IdText);
            var v2 = (FieldView)game.LessonPanel.View;
            var m2 = DynamicMeshes(v2.Stage);
            var mats2 = SharedMaterials(v2.Stage);
            Assert.Greater(m2.Count, 20);
            Assert.IsNotEmpty(mats2);
            v2.SelectStep(ExperimentStep.Experiment);
            Press("Val_test_plus");
            yield return null;
            Assert.IsTrue(m2.All(m => m == null), "実験 2 の再描画で古い動的メッシュを破棄する");
            Assert.IsTrue(mats2.All(m => m != null));
            Assert.IsTrue(font != null);
            var m2After = DynamicMeshes(v2.Stage);
            Assert.Greater(m2After.Count, 20);
            Assert.IsTrue(m2After.All(m => m != null));
            game.CloseLesson();
            yield return null;
            Assert.IsTrue(m2After.All(m => m == null), "実験 2 破棄時に動的メッシュを破棄する");

            // 実験 3（BoardStage：球・点印・矢印・電気力線）
            yield return ReopenEM(SuperpositionLesson.IdText);
            var v3 = (SuperpositionView)game.LessonPanel.View;
            var m3 = DynamicMeshes(v3.Stage);
            var mats3 = SharedMaterials(v3.Stage);
            Assert.Greater(m3.Count, 10);
            Assert.IsNotEmpty(mats3);
            v3.Stage.Clear();
            yield return null;
            Assert.IsTrue(m3.All(m => m == null), "BoardStage.Clear で動的メッシュを破棄する");
            Assert.IsTrue(mats3.All(m => m != null));
            Assert.IsTrue(font != null);

            v3.SelectStep(ExperimentStep.Experiment);
            Press("Preset_three");
            yield return null;
            var m3After = DynamicMeshes(v3.Stage);
            Assert.Greater(m3After.Count, 10);
            Assert.IsTrue(m3After.All(m => m != null));
            game.CloseLesson();
            yield return null;
            Assert.IsTrue(m3After.All(m => m == null), "BoardStage 破棄時に動的メッシュを破棄する");
            Assert.IsTrue(mats3.All(m => m != null));
            Assert.IsTrue(font != null);
        }

        [UnityTest]
        public IEnumerator 実験1_数値予測の仮数ボタンでも指数はマイナス12から0を外れない()
        {
            yield return OpenCoulomb();
            var view = (CoulombView)game.LessonPanel.View;
            view.SelectStep(ExperimentStep.Predict);
            Press("PredNum_on");
            Assert.IsTrue(view.NumericOn);

            // 下限（1.0 ×10^-12）で仮数 − を押しても止まる
            view.SetExponent(CoulombView.MinExponent);
            view.SetMantissa(10);
            for (var i = 0; i < 3; i++) Press("PredNum_m_minus");
            Assert.AreEqual(CoulombView.MinExponent, view.Exponent);
            Assert.AreEqual(10, view.Mantissa);

            // 下限の 1 つ上からは正常に繰り下がる
            view.SetExponent(CoulombView.MinExponent + 1);
            view.SetMantissa(10);
            Press("PredNum_m_minus");
            Assert.AreEqual(CoulombView.MinExponent, view.Exponent);
            Assert.AreEqual(99, view.Mantissa);

            // 上限（9.9 ×10^0）で仮数 + を押しても止まる
            view.SetExponent(CoulombView.MaxExponent);
            view.SetMantissa(99);
            for (var i = 0; i < 3; i++) Press("PredNum_m_plus");
            Assert.AreEqual(CoulombView.MaxExponent, view.Exponent);
            Assert.AreEqual(99, view.Mantissa);

            // 上限の 1 つ下からは正常に繰り上がる
            view.SetExponent(CoulombView.MaxExponent - 1);
            view.SetMantissa(99);
            Press("PredNum_m_plus");
            Assert.AreEqual(CoulombView.MaxExponent, view.Exponent);
            Assert.AreEqual(10, view.Mantissa);
            game.CloseLesson();
        }

        [UnityTest]
        public IEnumerator 実験2と実験3の凡例は10倍で2_6cmと出し実験1は5cmのまま()
        {
            yield return OpenCoulomb();
            var v1 = (CoulombView)game.LessonPanel.View;
            StringAssert.Contains("10倍で 5 cm", v1.LegendText);

            yield return ReopenEM(FieldLesson.IdText);
            var v2 = (FieldView)game.LessonPanel.View;
            StringAssert.Contains("10倍で 2.6 cm", v2.LegendText);
            StringAssert.DoesNotContain("10倍で 3 cm", v2.LegendText);

            yield return ReopenEM(SuperpositionLesson.IdText);
            var v3 = (SuperpositionView)game.LessonPanel.View;
            StringAssert.Contains("10倍で 2.6 cm", v3.LegendText);
            StringAssert.DoesNotContain("10倍で 3 cm", v3.LegendText);
            game.CloseLesson();
        }

        [UnityTest]
        public IEnumerator 実験装置のメニューで確認問題の進捗が種類数と済みで出る()
        {
            yield return Create(GameBootstrap.Facility.EMBuilding);
            var coulombId = LessonId.Parse(CoulombLesson.IdText);
            var superId = LessonId.Parse(SuperpositionLesson.IdText);

            Assert.AreEqual("まだ開いていません", game.RecordText(coulombId));
            Assert.IsFalse(game.IsEMLessonDone(coulombId));

            // 実験 1（4 種類）のうち 1 種類正解 → 1/4 種類（まだ済みではない）
            game.Progress.Lesson(coulombId).Record(CoulombExercises.Ratio, true);
            StringAssert.Contains("1/4 種類", game.RecordText(coulombId));
            StringAssert.DoesNotContain("★ 済み", game.RecordText(coulombId));
            Assert.IsFalse(game.IsEMLessonDone(coulombId));

            // 実験装置のメニュー表示にも反映される
            game.UseTerminal(game.EM.TerminalOf(1));
            var btn1 = game.Menus.FindButton("Pick_" + CoulombLesson.IdText).GetComponentInChildren<UnityEngine.UI.Text>().text;
            StringAssert.Contains("1/4 種類", btn1);
            StringAssert.DoesNotContain("★ 済み", btn1);
            Press("Pick_Cancel");

            // 実験 1 の全 4 種類に正解 → ★ 済み
            foreach (var k in CoulombExercises.Kinds) game.Progress.Lesson(coulombId).Record(k, true);
            Assert.IsTrue(game.IsEMLessonDone(coulombId));
            StringAssert.Contains("★ 済み", game.RecordText(coulombId));
            StringAssert.Contains("4 種類すべて", game.RecordText(coulombId));

            // 実験 3（2 種類：ExerciseKinds から数を取るので分母は 2）
            game.Progress.Lesson(superId).Record(SuperpositionExercises.Direction, true);
            Assert.IsFalse(game.IsEMLessonDone(superId));
            StringAssert.Contains("1/2 種類", game.RecordText(superId));
            game.Progress.Lesson(superId).Record(SuperpositionExercises.Value, true);
            Assert.IsTrue(game.IsEMLessonDone(superId));
            StringAssert.Contains("★ 済み", game.RecordText(superId));
            StringAssert.Contains("2 種類すべて", game.RecordText(superId));

            game.UseTerminal(game.EM.TerminalOf(1));
            StringAssert.Contains("★ 済み", game.Menus.FindButton("Pick_" + CoulombLesson.IdText).GetComponentInChildren<UnityEngine.UI.Text>().text);
            StringAssert.Contains("★ 済み", game.Menus.FindButton("Pick_" + SuperpositionLesson.IdText).GetComponentInChildren<UnityEngine.UI.Text>().text);
            Press("Pick_Cancel");
        }
    }
}
