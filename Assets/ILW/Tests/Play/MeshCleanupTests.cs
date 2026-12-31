using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Game;
using ILW.Learning.Core;
using ILW.PhysicsBoard;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>教材を閉じたら、コードで作った Mesh も消えること。3D の文字が部品に隠れないこと。</summary>
    [Timeout(120000)]
    public class MeshCleanupTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            GameBootstrap.SceneLoader = _ => { };
            GameBootstrap.NextArrival = GameBootstrap.Arrival.Default;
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

        private void Begin(GameBootstrap.Facility facility)
        {
            GameBootstrap.FacilityOverride = facility;
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.ReadDeviceInput = false;
        }

        private static Dictionary<string, int> MeshNames() =>
            Resources.FindObjectsOfTypeAll<Mesh>().GroupBy(m => m.name).ToDictionary(g => g.Key, g => g.Count());

        // 背景の板と縁（GameBootstrap.BuildStage）は、この変更の対象ではない（docs/CLAUDE_QUALITY_AUDIT.md の QA-08）
        private static readonly string[] StageMeshes = { "Backdrop", "Frame" };

        [UnityTest]
        public IEnumerator LABの教材を閉じたら装置のMeshが残らない([Values("info.sort.bubble", "info.tree.bst", "info.ds.list",
            "info.graph.bfs", "info.basics.recursion", "info.graph.astar", "info.search.kmp")] string id)
        {
            Begin(GameBootstrap.Facility.AlgorithmLab);
            yield return null;
            Dictionary<string, int> first = null;
            const int warm = 2, rounds = 4;
            for (var i = 0; i < warm + rounds; i++)
            {
                if (i == warm) first = MeshNames();
                game.OpenAlgorithm(LessonId.Parse(id));
                yield return null;
                yield return null;
                game.CloseLesson();
                yield return null;
                yield return null;
            }
            var left = MeshNames().Select(kv => (kv.Key, Count: kv.Value - (first.TryGetValue(kv.Key, out var n) ? n : 0)))
                .Where(x => x.Count > 0).OrderByDescending(x => x.Count).ToList();
            var text = string.Join("、", left.Select(x => "「" + x.Key + "」" + x.Count));
            Debug.Log("[QA] " + id + " を " + rounds + " 回開け閉めして残った Mesh：" + text);
            Assert.IsEmpty(left.Where(x => !StageMeshes.Contains(x.Key)), text);
        }

        [UnityTest]
        public IEnumerator 回路の文字は部品に隠れない()
        {
            Begin(GameBootstrap.Facility.Campus);
            game.StartGame();
            yield return null;
            game.OpenLesson(LessonId.Parse("eng.circuit.dc"));
            yield return null;
            var labels = game.Stage.GetComponentsInChildren<TextMeshPro>();
            Assert.Greater(labels.Length, 5);
            foreach (var l in labels)
                Assert.AreEqual((int)UnityEngine.Rendering.CompareFunction.Always, l.fontMaterial.GetInt("unity_GUIZTestMode"), l.text);
        }

        [UnityTest]
        public IEnumerator コンデンサの題名は_間隔を広げても上の極板に隠れない()
        {
            Begin(GameBootstrap.Facility.EMBuilding);
            yield return null;
            const string id = "physics.electrostatics.capacitor";
            var floor = game.EMPlan.FloorOf(id).Number;
            game.GoToFloor(floor);
            game.UseTerminal(game.EM.TerminalOf(floor));
            (game.Menus.FindButton("Pick_" + id) ?? game.LessonPanel.FindButton("Pick_" + id)).onClick.Invoke();
            yield return null;
            game.LessonPanel.FindButton("Step_experiment").onClick.Invoke();
            yield return null;
            var presets = game.LessonPanel.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Preset_")).Select(b => b.name).ToList();
            Assert.IsNotEmpty(presets, string.Join(" ", game.LessonPanel.GetComponentsInChildren<Button>().Select(b => b.name)));
            foreach (var preset in presets)
            {
                game.LessonPanel.FindButton(preset).onClick.Invoke();
                yield return null;
                yield return null;
                var board = game.Stage.GetComponentInChildren<BoardStage>();
                foreach (var name in new[] { "Before", "After" })
                {
                    var title = board.Find(name + "_Title").GetComponent<TextMeshPro>();
                    title.ForceMeshUpdate();
                    var plate = board.Find(name + "_High").GetComponent<Renderer>().bounds;
                    // 視点から文字の四隅へ線を引いて、極板に当たらないこと
                    var eye = game.CameraRig.GetComponentInChildren<UnityEngine.Camera>() ?? UnityEngine.Camera.main;
                    var b = title.textBounds;
                    foreach (var corner in new[] { new Vector3(b.min.x, b.min.y), new Vector3(b.max.x, b.min.y), new Vector3(b.min.x, b.max.y), new Vector3(b.max.x, b.max.y) })
                    {
                        var p = title.transform.TransformPoint(corner);
                        var ray = new Ray(eye.transform.position, p - eye.transform.position);
                        Assert.IsFalse(plate.IntersectRay(ray, out var d) && d < Vector3.Distance(eye.transform.position, p) - 0.001f, preset + " の " + name + " の題名が極板に隠れる");
                    }
                }
            }
        }
    }
}
