using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.ExperimentUI;
using ILW.Game;
using ILW.LessonViews.Physics.Magnetism;
using ILW.Lessons.Physics.Magnetism;
using ILW.PhysicsBoard;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>磁場・力・電磁誘導・電磁波の図の矢印が、物理の決まり（右ねじ・フレミング・レンツ）どおりの向きか。x = 右、y（Unity）= 上、z = 奥。</summary>
    [Timeout(120000)]
    public class MagnetismViewTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            GameBootstrap.SceneLoader = _ => { };
            GameBootstrap.FacilityOverride = GameBootstrap.Facility.EMBuilding;
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.ReadDeviceInput = false;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;
            GameBootstrap.FacilityOverride = null;
            GameBootstrap.SceneLoader = name => SceneManager.LoadScene(name);
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        private void Press(string name) => (game.Menus.FindButton(name) ?? game.LessonPanel.FindButton(name)).onClick.Invoke();

        private BoardStage Show(string id, string preset)
        {
            if (game.States.State == GameState.InLesson) game.CloseLesson();
            var floor = game.EMPlan.FloorOf(id).Number;
            game.GoToFloor(floor);
            game.UseTerminal(game.EM.TerminalOf(floor));
            Press("Pick_" + id);
            Press("Step_experiment");
            Press("Preset_" + preset);
            return ((MagnetismView)game.LessonPanel.View).Stage;
        }

        private static void Along(BoardStage s, string arrow, Vector3 dir)
        {
            Assert.IsTrue(s.Arrows.ContainsKey(arrow), arrow + " がある：" + string.Join(",", s.Arrows.Keys));
            Assert.Greater(Vector3.Dot(s.Arrows[arrow].dir.normalized, dir), 0.999f, arrow + " の向き " + s.Arrows[arrow].dir);
        }

        /// <summary>輪の矢印が、軸の右ねじの向きにまわる（Unity は左手系なので外積の符号が逆）。</summary>
        private static void Around(BoardStage s, string prefix, Vector3 axis)
        {
            var all = s.Arrows.Where(a => a.Key.StartsWith(prefix)).Select(a => a.Value).ToList();
            Assert.Greater(all.Count, 2);
            var center = all.Aggregate(Vector3.zero, (sum, a) => sum + a.start + a.dir.normalized * (a.length / 2f)) / all.Count;
            foreach (var a in all) Assert.Less(Vector3.Dot(Vector3.Cross(a.start + a.dir.normalized * (a.length / 2f) - center, a.dir).normalized, axis), -0.9f, prefix);
        }

        [UnityTest]
        public IEnumerator 電流がつくる磁場は右ねじの向き()
        {
            var s = Show(MagneticFieldLesson.IdText, "one");
            Along(s, "Current_0", Vector3.up);
            Along(s, "Net", Vector3.forward); // 上向きの電流の右側では奥向き
            Assert.Greater(s.Arrows.Keys.Count(k => k.StartsWith("Field_")), 60);
            s = Show(MagneticFieldLesson.IdText, "loop");
            Along(s, "Net", Vector3.right);
            Around(s, "Current_", Vector3.right);
            s = Show(MagneticFieldLesson.IdText, "solenoid");
            Along(s, "Inside_0_0", Vector3.right);
            Around(s, "Current_0_", Vector3.right);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 磁場の力はフレミングの向きで_平行な電流は引き合う()
        {
            var s = Show(MagneticForceLesson.IdText, "circle");
            var view = (MagneticForceView)game.LessonPanel.View;
            Along(s, "Velocity", Vector3.right);
            Along(s, "B_0.4_0", Vector3.up);
            Along(s, "Force", Vector3.back); // 正の電気（陽子）：右 × 上 ＝ 手前
            Assert.Greater(view.MetersPerUnit, 0f);
            s = Show(MagneticForceLesson.IdText, "wire");
            Along(s, "Current", Vector3.right);
            Along(s, "Force", Vector3.up); // 右向きの電流 × 奥まわりの磁場
            s = Show(MagneticForceLesson.IdText, "pair");
            Along(s, "Force_0", Vector3.right);
            Along(s, "Force_1", Vector3.left);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 誘導電流は変化をさまたげる向き()
        {
            var s = Show(InductionLesson.IdText, "up");
            Around(s, "Induced_", Vector3.down); // 上向きの磁場が増える → 下向きの磁場をつくる
            s = Show(InductionLesson.IdText, "down");
            Around(s, "Induced_", Vector3.up);
            s = Show(InductionLesson.IdText, "rod");
            Along(s, "Velocity", Vector3.right);
            Along(s, "Current_bar", Vector3.back);
            Along(s, "Current_near", Vector3.left);
            Along(s, "Current_far", Vector3.right);
            Along(s, "Brake", Vector3.left);
            s = Show(InductionLesson.IdText, "self");
            Along(s, "Change", Vector3.right);
            Along(s, "Emf", Vector3.left);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 電磁波は電場_磁場_進む向きが右ねじの関係で_変位電流のまわりにも磁場ができる()
        {
            var s = Show(WaveLesson.IdText, "vacuum");
            Along(s, "Propagation", Vector3.right);
            foreach (var e in s.Arrows.Where(a => a.Key.StartsWith("EArrow_")))
            {
                var b = s.Arrows[e.Key.Replace("EArrow", "BArrow")];
                Assert.Less(Vector3.Dot(Vector3.Cross(e.Value.dir, b.dir).normalized, Vector3.right), -0.999f, e.Key); // 左手系
            }
            s = Show(WaveLesson.IdText, "inside");
            Along(s, "Current", Vector3.up);
            Around(s, "B_", Vector3.up);
            yield return null;
        }
    }
}
