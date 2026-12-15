using System;
using System.Collections;
using System.IO;
using System.Linq;
using ILW.Camera;
using ILW.World;
using UnityEngine;

namespace ILW.Game
{
    /// <summary>
    /// 動作確認用：起動引数 <c>-ilw-autoshot &lt;フォルダ&gt;</c> を付けて起動すると、
    /// 決まった場面を順に撮影して終了する（見た目の確認・記録用。通常のプレイでは何もしない）。
    /// 場面：スタート地点（三人称）→ 歩いている途中 → 一人称 → ブースの前（案内表示）→ 教材を開いた画面。
    /// </summary>
    public sealed class AutoShot : MonoBehaviour
    {
        public const string Argument = "-ilw-autoshot";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var dir = ArgumentValue(Environment.GetCommandLineArgs(), Argument);
            if (dir == null) return;
            var game = FindAnyObjectByType<GameBootstrap>();
            if (game == null) { Debug.LogError("[ILW] AutoShot: GameBootstrap が無い"); Application.Quit(1); return; }
            var shot = game.gameObject.AddComponent<AutoShot>();
            shot.StartCoroutine(shot.Run(game, dir));
        }

        public static string ArgumentValue(string[] args, string name)
        {
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private IEnumerator Run(GameBootstrap game, string dir)
        {
            Directory.CreateDirectory(dir);
            game.ReadDeviceInput = false;
            var rig = game.CameraRig;

            yield return Frames(30);
            rig.ApplyLook(new Vector2(0f, 0f));
            yield return Shot(dir, "01_spawn_third_person");

            // 数学の区画へ向かって歩く（歩行アニメーションの途中を撮る）
            var booth = game.Booths.FirstOrDefault(b => b.LessonId.Value == "math.sets.binary-relation") ?? game.Booths.FirstOrDefault();
            var target = booth != null ? booth.transform.position : Vector3.forward * 5f;
            for (var i = 0; i < 70; i++)
            {
                var to = target - game.Motor.transform.position;
                to.y = 0f;
                rig.SetYaw(Quaternion.LookRotation(to).eulerAngles.y + 25f);
                var local = Quaternion.Inverse(Quaternion.Euler(0f, rig.Yaw, 0f)) * to.normalized;
                game.Motor.Step(new Vector2(local.x, local.z), rig.FlatForward, true, false, Time.deltaTime);
                yield return null;
            }
            yield return Shot(dir, "02_running");

            rig.SetMode(ViewMode.FirstPerson);
            yield return Frames(5);
            yield return Shot(dir, "03_first_person");
            rig.SetMode(ViewMode.ThirdPerson);

            if (booth != null)
            {
                var front = booth.transform.position + new Vector3(0f, 0f, -1.9f);
                game.Motor.Teleport(front, 0f);
                rig.SetYaw(20f);
                yield return Frames(20);
                game.Interactor.Refresh();
                yield return Shot(dir, "04_booth_prompt");

                rig.SetYaw(0f);
                game.Interactor.TryInteract();
                game.Animator.PlayReach();
                yield return Seconds(1.2f);
                yield return Shot(dir, "05_lesson_open");

                // 教材画面の操作（ボタンの名前で押す。その教材に無いボタンは飛ばす）
                var steps = new[]
                {
                    ("06_counterexample", new[] { "Prop_Symmetric" }),
                    ("07_closure_step", new[] { "Prop_Symmetric", "Preset_empty", "Cell_0_1", "Cell_1_2", "Cell_2_3", "Mode_Closure", "Closure_Transitive", "StepPlay" }),
                    ("08_equivalence", new[] { "Preset_mod3", "SizePlus", "SizePlus", "SizePlus", "SizePlus", "Mode_Equivalence" }),
                    ("09_hasse", new[] { "Preset_divides", "Mode_Hasse" }),
                    ("10_exercise_properties", new[] { "Mode_Relation", "ViewTab_Exercise", "ExKind_properties", "ExChoice_Reflexive", "ExChoice_Symmetric", "ExCheck" }),
                    ("11_exercise_equivalence", new[] { "ExKind_equivalence", "ExCell_0_0", "ExCell_1_1", "ExCheck" }),
                    ("12_exercise_hasse", new[] { "ExKind_hasse", "ExCell_0_0", "ExCell_1_1", "ExCell_2_2" }),
                };
                foreach (var (name, buttons) in steps)
                {
                    foreach (var b in buttons)
                    {
                        var button = game.LessonPanel.FindButton(b);
                        if (button != null) button.onClick.Invoke();
                        yield return null;
                    }
                    yield return Seconds(1.2f);
                    yield return Shot(dir, name);
                }
                game.CloseLesson();

                // 家具のある施設（物理の区画：準備中の木箱とホワイトボード）
                yield return Frames(5);
                game.Motor.Teleport(new Vector3(1.5f, 0f, 1.5f), 35f);
                rig.SetYaw(35f);
                yield return Frames(40);
                yield return Shot(dir, "13_facility");
                // 西の壁の本棚と情報のホワイトボード
                game.Motor.Teleport(new Vector3(-8.5f, 0f, -12.5f), -60f);
                rig.SetYaw(-60f);
                yield return Frames(40);
                yield return Shot(dir, "14_facility_west");

                // 2つ目の教材（情報：最短経路）。ブースの前に立って開く
                var info = game.Booths.FirstOrDefault(b => b.LessonId.Value == "info.graph.shortest-path");
                if (info != null)
                {
                    game.Motor.Teleport(info.transform.position + new Vector3(0f, 0f, -1.9f), 0f);
                    rig.SetYaw(0f);
                    yield return Frames(20);
                    game.Interactor.Refresh();
                    yield return Shot(dir, "15_info_booth");
                    game.OpenLesson(info.LessonId);
                    yield return Seconds(1.2f);
                    yield return Shot(dir, "16_shortest_path");
                    var infoSteps = new[]
                    {
                        ("17_dijkstra_step", new[] { "StepPrev", "StepPrev", "StepPrev", "StepPrev" }),
                        ("18_exercise_next", new[] { "ViewTab_Exercise", "ExKind_next" }),
                        ("19_exercise_path", new[] { "ExKind_path", "ExCheck" }),
                        ("20_exercise_distance", new[] { "ExKind_distance", "ExNumPlus", "ExNumPlus", "ExNumPlus", "ExCheck" }),
                    };
                    foreach (var (name, buttons) in infoSteps)
                    {
                        foreach (var b in buttons)
                        {
                            var button = game.LessonPanel.FindButton(b);
                            if (button != null) button.onClick.Invoke();
                            yield return null;
                        }
                        yield return Seconds(1.2f);
                        yield return Shot(dir, name);
                    }
                    game.CloseLesson();
                }

                // 3つ目の教材（工学：直流回路）
                var eng = game.Booths.FirstOrDefault(b => b.LessonId.Value == "eng.circuit.dc");
                if (eng != null)
                {
                    game.Motor.Teleport(eng.transform.position + new Vector3(0f, 0f, -1.9f), 0f);
                    rig.SetYaw(0f);
                    yield return Seconds(0.6f);
                    game.Interactor.Refresh();
                    yield return Shot(dir, "21_eng_booth");
                    game.OpenLesson(eng.LessonId);
                    yield return Seconds(3f); // カメラが見下ろす角度に移り終わるまで待つ
                    yield return Shot(dir, "22_circuit_mixed");
                    var engSteps = new[]
                    {
                        ("23_circuit_select", new[] { "Sel_R1" }),
                        ("24_circuit_parallel_open", new[] { "Sel_R1", "Preset_parallel", "Switch" }),
                        ("25_circuit_bridge", new[] { "Preset_bridge", "Val_r1_plus" }),
                        ("26_circuit_twosources", new[] { "Preset_twosources" }),
                        ("27_exercise_kcl", new[] { "ViewTab_Exercise", "ExKind_kcl" }),
                        ("28_exercise_element", new[] { "ExKind_element", "ExNumPlus", "ExCheck" }),
                    };
                    foreach (var (name, buttons) in engSteps)
                    {
                        foreach (var b in buttons)
                        {
                            var button = game.LessonPanel.FindButton(b);
                            if (button != null) button.onClick.Invoke();
                            yield return null;
                        }
                        yield return Seconds(1.2f);
                        yield return Shot(dir, name);
                    }
                    game.CloseLesson();
                }
            }

            Debug.Log("[ILW] AutoShot: 撮影完了 → " + dir);
            yield return Frames(2);
            Application.Quit(0);
        }

        /// <summary>実時間で待つ（フレーム数だと、速い環境では演出の途中で撮ってしまう）。</summary>
        private static IEnumerator Seconds(float s)
        {
            var end = Time.realtimeSinceStartup + s;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        private static IEnumerator Frames(int n)
        {
            for (var i = 0; i < n; i++) yield return null;
        }

        private static IEnumerator Shot(string dir, string name)
        {
            yield return new WaitForEndOfFrame();
            var path = Path.Combine(dir, name + ".png");
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            Debug.Log("[ILW] AutoShot: " + path);
        }
    }
}
