using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Game;
using ILW.Learning.Core;
using ILW.LessonViews.Eng.Circuit;
using ILW.Lessons.Eng.Circuit;
using ILW.Models.Eng.Circuits;
using ILW.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>3つ目の教材「直流回路」の画面：ボタンを押して「操作 → 計算 → 表示」が一致すること。</summary>
    [Timeout(60000)]
    public class CircuitViewTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.ReadDeviceInput = false;
            yield return null;
            game.OpenLesson(LessonId.Parse(CircuitLesson.IdText));
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        private CircuitView View => (CircuitView)game.LessonPanel.View;
        private CircuitResult Result => game.Session.Snapshot.ResultAs<CircuitResult>();
        private Rational I(string n) => Result.Solution.Current(Result.Circuit[n]);

        private void Click(string name)
        {
            var b = game.LessonPanel.FindButton(name);
            Assert.IsNotNull(b, "ボタン " + name + " が画面にある");
            b.onClick.Invoke();
        }

        [Test]
        public void 工学の区画にブースが立ち_机の回路は上から見下ろす()
        {
            var booth = game.Booths.Single(b => b.LessonId.Value == CircuitLesson.IdText);
            var c = FacilityLayout.ZoneCenter(Subject.Engineering);
            Assert.Less(Mathf.Abs(booth.transform.position.x - c.x), FacilityLayout.ZoneSize / 2f);
            Assert.AreEqual(game.Catalog.Lessons.Count, game.Booths.Count, "教材の数だけブースがある");
            Assert.AreEqual(View.ObservePitch, game.CameraRig.ObservePitch, "教材の望む角度にカメラを合わせる");
        }

        [Test]
        public void 節点の高さは電位に比例し_文字は計算結果_電流のある所に光の粒が流れる()
        {
            var r = Result; // 直並列：A 12 V、B 6 V、G 0 V
            Assert.AreEqual(0f, View.Display.NodeHeight(0));
            Assert.AreEqual("B 6 V", View.Display.NodeLabels["B"], "観察では節点の電位を見せる");
            Assert.AreEqual(CircuitDisplay.MaxHeight, View.Display.NodeHeight(1), 1e-4f, "一番高い電位が一番高い");
            Assert.AreEqual(CircuitDisplay.MaxHeight / 2f, View.Display.NodeHeight(2), 1e-4f, "6 V は 12 V の半分の高さ");
            StringAssert.Contains("3 A・6 V", View.Display.ElementLabels["R1"]);
            StringAssert.Contains("1 A・6 V", View.Display.ElementLabels["R3"]);
            Assert.Greater(View.Display.DotCount, 0);
            StringAssert.Contains("R1　2 Ω　6 V　3 A　18 W", View.TableText);
        }

        [Test]
        public void 値のボタンで変わり_範囲外は理由が出る()
        {
            Click("Val_r1_plus"); // R1 2 → 3 Ω：合成 5 Ω、電流 12/5
            Assert.AreEqual(new Rational(12, 5), I("R1"));
            StringAssert.Contains("≈2.4 A", View.Display.ElementLabels["R1"], "3D は短く近い値");
            StringAssert.Contains("12/5（≈ 2.4） A", View.TableText, "表は正確な分数も");
            Click("Val_r1_minus10"); // 3 − 10 は範囲外
            Assert.AreEqual(3, game.Session.Snapshot.Parameters["r1"].AsInteger);
            StringAssert.Contains("範囲外", game.LessonPanel.NoticeText);
        }

        [Test]
        public void スイッチを開くと枝が切れ_高さを消すと平らになる()
        {
            Click("Preset_parallel");
            Assert.AreEqual((Rational)12, I("E1"));
            Click("Switch");
            Assert.AreEqual((Rational)10, I("E1"));
            StringAssert.Contains("切れている", View.Display.ElementLabels["R3"]);
            StringAssert.Contains("切れている", View.TableText);
            Click("Heights");
            Assert.IsFalse(View.Heights);
            Assert.AreEqual(0f, View.Display.NodeHeight(1));
        }

        [Test]
        public void まとめる手順と_選んだ素子の説明()
        {
            Click("CombPrev");
            Assert.AreEqual(game.Session.Snapshot.Steps.Count - 1, View.CombineStep);
            StringAssert.Contains("12 / 4 = 3 A", View.CombineText);
            Click("Sel_R1");
            StringAssert.Contains("R1：V = RI → 6 V = 2 Ω × 3 A", View.InfoText);
            StringAssert.Contains("節点 B（電位 6 V）：入る 3 A（R1）", View.InfoText, "両端の節点の電流則も出す");
            Click("Sel_node_B");
            StringAssert.Contains("キルヒホッフの電流則", View.InfoText);
        }

        [Test]
        public void ブリッジが釣り合うと真ん中に粒が流れない()
        {
            Click("Preset_bridge");
            Assert.AreEqual(Rational.Zero, I("R5"));
            StringAssert.Contains("0 A", View.Display.ElementLabels["R5"]);
            StringAssert.Contains("釣り合い", View.InfoText);
            var flowsBalanced = View.Display.FlowCount;
            Click("Val_r5_plus"); // 釣り合いは R5 の値によらない
            Assert.AreEqual(Rational.Zero, I("R5"));
            Click("Val_r1_plus"); // 釣り合いが崩れる
            Assert.AreNotEqual(Rational.Zero, I("R5"));
            Assert.Greater(View.Display.FlowCount, flowsBalanced, "R5 にも粒が流れる");
        }

        [UnityTest]
        public IEnumerator 練習問題_合成抵抗は答えが図に出ず_数で答えて正解する()
        {
            View.SetExerciseMode(true);
            View.StartExercise(CircuitExercises.Equivalent, 4);
            yield return null;
            var d = (CircuitExerciseData)View.CurrentExercise.Data;
            Assert.AreEqual(0, View.Display.DotCount, "電流の粒は出さない");
            Assert.IsFalse(View.Display.ElementLabels.Values.Any(l => l.Contains(" A")), "電流の値は出さない");
            Assert.AreEqual(0f, View.Display.NodeHeight(1), "高さ（電位）は出さない");
            Assert.IsFalse(View.Display.NodeLabels.Values.Any(l => l.Contains(" V")), "節点の電位も出さない（差が電圧の答えになる）");
            var answer = d.Result.Reduction.Equivalent.Value.ToInt();
            for (var i = 0; i < answer / 10; i++) Click("ExNumPlus10");
            for (var i = 0; i < answer % 10; i++) Click("ExNumPlus");
            Click("ExCheck");
            Assert.IsTrue(View.LastGrade.Correct, View.Exercises.FeedbackText);
            Assert.IsTrue(View.Display.IsGlowing);
            Assert.IsNull(game.LessonPanel.FindButton("ExNoNumber"), "答えはいつも数なので「答えが無い」は出さない");
        }

        [UnityTest]
        public IEnumerator 練習問題_電流則は聞いている素子だけ隠す()
        {
            View.SetExerciseMode(true);
            View.StartExercise(CircuitExercises.Kcl, 9);
            yield return null;
            var d = (CircuitExerciseData)View.CurrentExercise.Data;
            StringAssert.Contains("？", View.Display.ElementLabels[d.Asked]);
            var others = d.Result.Circuit.Elements.Where(e => (e.From == d.Node || e.To == d.Node) && e.Name != d.Asked).ToList();
            foreach (var e in others) StringAssert.Contains(" A", View.Display.ElementLabels[e.Name], "ほかの電流は見せる");
            Click("ExCheck"); // 0 A と答える → 不正解
            Assert.IsFalse(View.LastGrade.Correct);
            Assert.IsTrue(View.Display.IsShaking);
        }
    }
}
