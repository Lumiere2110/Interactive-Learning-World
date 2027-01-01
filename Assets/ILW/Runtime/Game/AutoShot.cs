using System;
using System.Collections;
using System.IO;
using System.Linq;
using ILW.Study;
using ILW.Camera;
using ILW.Campus;
using ILW.EMBuilding.Layout;
using ILW.Learning.Core;
using ILW.World;
using UnityEngine;

namespace ILW.Game
{
    /// <summary>
    /// 動作確認用：起動引数 <c>-ilw-autoshot &lt;フォルダ&gt;</c> を付けて起動すると、
    /// 決まった場面を順に撮影して終了する（見た目の確認・記録用。通常のプレイでは何もしない）。
    /// 場面：タイトル画面・設定 → ロビー → 棟の入口 → 廊下 → ドアを開ける → 部屋 → 教材を選ぶ → 3つの教材 → 出口の確認 → タイトル画面。
    /// </summary>
    public sealed class AutoShot : MonoBehaviour
    {
        public const string Argument = "-ilw-autoshot";

        /// <summary>テスト（-batchmode）では、人の邪魔にならないよう音を出さない。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void MuteInBatchMode()
        {
            if (Application.isBatchMode) AudioListener.volume = 0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var dir = ArgumentValue(Environment.GetCommandLineArgs(), Argument);
            if (dir == null) return;
            // ほかのウィンドウが前に出ても撮影を続ける（ふつうに遊ぶときは、切り替えると止まる＝Unity の標準のまま）
            Application.runInBackground = true;
            AudioListener.volume = 0f; // 見えない画面で動かすので、音も出さない
            var game = FindAnyObjectByType<GameBootstrap>();
            if (game == null) { Debug.LogError("[ILW] AutoShot: GameBootstrap が無い"); Application.Quit(1); return; }
            // シーンを切り替えても撮影を続けるよう、自分の GameObject に置いて残す
            var go = new GameObject("AutoShot");
            DontDestroyOnLoad(go);
            var shot = go.AddComponent<AutoShot>();
            var part = ArgumentValue(Environment.GetCommandLineArgs(), "-ilw-autoshot-part");
            shot.StartCoroutine(part == "em" || part == "study" || part == "math" || part == "poset" || part == "explainer" || part == "guide" || part == "guide-all" ? shot.RunPart(dir, part) : shot.Run(game, dir));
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
            var plan = game.Plan;

            // タイトル画面と設定
            yield return Seconds(1.5f);
            yield return Shot(dir, "01_title");
            Press(game, "Title_Settings");
            yield return Frames(3);
            yield return Shot(dir, "02_settings");
            game.Menus.HideSettings();

            // ロビー（スタート地点・三人称）
            game.StartGame();
            yield return Frames(20);
            yield return Shot(dir, "03_lobby");
            rig.SetMode(ViewMode.FirstPerson);
            rig.ApplyLook(new Vector2(0f, -6f));
            yield return Frames(5);
            yield return Shot(dir, "04_lobby_guide_first_person");
            rig.SetMode(ViewMode.ThirdPerson);

            // 数学棟の入口へ歩く（歩く動きの途中を撮る）
            var wing = plan.Wings.First();
            var room = wing.Rooms.First();
            var outward = CampusBuilder.V(Directions.Unit(wing.Outward));
            var into = CampusBuilder.V(Directions.Unit(room.Into));
            yield return Walk(game, CampusBuilder.V(wing.Entrance) - outward * 3f, 70);
            yield return Shot(dir, "05_walk_to_wing");

            // 廊下（部屋の札とドア）
            var door = CampusBuilder.V(room.Door);
            game.Motor.Teleport(door - into * 1.3f - outward * 3.5f, wing.Outward == Direction.North ? 0f : rig.Yaw);
            rig.SetYaw(CampusBuilder.YawOf(outward) + 15f);
            yield return Frames(20);
            yield return Shot(dir, "06_corridor");

            // ドアの前（案内）→ 開ける
            game.Motor.Teleport(door - into * 1.3f, room.StageYaw);
            rig.SetYaw(room.StageYaw + 10f);
            yield return Frames(10);
            game.Interactor.Refresh();
            yield return Shot(dir, "07_door_prompt");
            game.Interactor.TryInteract();
            yield return Seconds(1f);
            yield return Shot(dir, "08_door_open");

            // 部屋の中（端末の前）
            game.Motor.Teleport(CampusBuilder.V(room.StandPoint) - into * 2.5f, room.StageYaw);
            rig.SetYaw(room.StageYaw);
            yield return Frames(20);
            game.Interactor.Refresh();
            yield return Shot(dir, "09_room");
            game.UseTerminal(game.Campus.TerminalOf(room));
            yield return Frames(3);
            yield return Shot(dir, "10_room_menu");

            // 教材（数学）。ボタンの名前で押す（その教材に無いボタンは飛ばす）
            Press(game, "Pick_" + room.Lessons[0].Value);
            yield return Seconds(1.2f);
            yield return Shot(dir, "11_lesson_open");
            yield return Steps(game, dir, new[]
            {
                ("12_counterexample", new[] { "Prop_Symmetric" }),
                ("13_closure_step", new[] { "Prop_Symmetric", "Preset_empty", "Cell_0_1", "Cell_1_2", "Cell_2_3", "Mode_Closure", "Closure_Transitive", "StepPlay" }),
                ("14_hasse", new[] { "Preset_divides", "Mode_Hasse" }),
                ("15_exercise_properties", new[] { "Mode_Relation", "ViewTab_Exercise", "ExKind_properties", "ExChoice_Reflexive", "ExChoice_Symmetric", "ExCheck" }),
            });
            game.Pause();
            yield return Frames(3);
            yield return Shot(dir, "16_pause_menu_in_lesson");
            game.Resume();
            game.CloseLesson();

            // 情報：最短経路
            var info = plan.Rooms.FirstOrDefault(r => r.Subject == Subject.Information);
            if (info != null)
            {
                game.OpenLesson(info.Lessons[0]);
                yield return Seconds(1.2f);
                yield return Shot(dir, "17_shortest_path");
                yield return Steps(game, dir, new[]
                {
                    ("18_dijkstra_step", new[] { "StepPrev", "StepPrev", "StepPrev", "StepPrev" }),
                    ("19_exercise_distance", new[] { "ViewTab_Exercise", "ExKind_distance", "ExNumPlus", "ExNumPlus", "ExNumPlus", "ExCheck" }),
                });
                game.CloseLesson();
            }

            // 工学：直流回路
            var eng = plan.Rooms.FirstOrDefault(r => r.Subject == Subject.Engineering);
            if (eng != null)
            {
                game.OpenLesson(eng.Lessons[0]);
                yield return Seconds(3f); // カメラが見下ろす角度に移り終わるまで待つ
                yield return Shot(dir, "20_circuit_mixed");
                yield return Steps(game, dir, new[]
                {
                    ("21_circuit_bridge", new[] { "Preset_bridge", "Val_r1_plus" }),
                    ("22_exercise_element", new[] { "ViewTab_Exercise", "ExKind_element", "ExNumPlus", "ExCheck" }),
                });
                game.CloseLesson();
                // 工学棟の廊下（ロビーから見た入口）
                var engWing = plan.Wings.First(w => w.Subject == Subject.Engineering);
                var o = CampusBuilder.V(Directions.Unit(engWing.Outward));
                game.Motor.Teleport(CampusBuilder.V(engWing.Entrance) - o * 6f, CampusBuilder.YawOf(o));
                rig.SetYaw(CampusBuilder.YawOf(o));
                yield return Frames(20);
                yield return Shot(dir, "23_lobby_to_eng_wing");
            }

            // 出口の確認 → タイトル画面
            game.Motor.Teleport(CampusBuilder.V(plan.ExitTrigger.Center) + Vector3.forward * 3f, 180f);
            rig.SetYaw(180f);
            yield return Frames(10);
            yield return Shot(dir, "24_exit");
            game.Motor.Teleport(CampusBuilder.V(plan.ExitTrigger.Center), 180f);
            yield return Frames(5);
            yield return Shot(dir, "25_exit_confirm");
            Press(game, "Exit_Yes");
            yield return Seconds(1f);
            yield return Shot(dir, "26_back_to_title");

            // ALGORITHM LAB：情報棟の連絡通路からシーンを切り替えて入り、出口からキャンパスへ戻る（本当にシーンを切り替える）
            game.StartGame();
            yield return Frames(5);
            if (plan.LabGateArrival.HasValue)
            {
                var gateWing = plan.LabGateWing;
                var o = CampusBuilder.V(Directions.Unit(gateWing.Outward));
                game.Motor.Teleport(CampusBuilder.V(plan.LabGateArrival.Value), CampusBuilder.YawOf(o));
                rig.SetYaw(CampusBuilder.YawOf(o));
                yield return Frames(20);
                game.Interactor.Refresh();
                yield return Shot(dir, "27_lab_gate");
                game.Interactor.TryInteract();
                GameBootstrap lab = null;
                yield return WaitFor(GameBootstrap.Facility.AlgorithmLab, g => lab = g);
                if (lab == null) { Debug.LogError("[ILW] AutoShot: LAB のシーンに切り替わらなかった"); Application.Quit(1); yield break; }
                lab.ReadDeviceInput = false;
                var lrig = lab.CameraRig;
                yield return Frames(20);
                yield return Shot(dir, "28_lab_lobby");
                lrig.SetMode(ViewMode.FirstPerson);
                lab.Motor.Teleport(new Vector3(0f, 0f, -7.5f), 0f);
                lrig.SetYaw(0f);
                lrig.ApplyLook(new Vector2(0f, 4f));
                yield return Frames(5);
                yield return Shot(dir, "29_lab_guide");
                lrig.SetMode(ViewMode.ThirdPerson);
                lrig.ApplyLook(new Vector2(0f, -4f));

                var sorting = lab.LabPlan.Room("sorting");
                var sin = CampusBuilder.V(Directions.Unit(sorting.Into));
                lab.Motor.Teleport(CampusBuilder.V(sorting.Door) - sin * 2.2f, sorting.StageYaw);
                lrig.SetYaw(sorting.StageYaw - 15f);
                yield return Frames(15);
                lab.Interactor.Refresh();
                yield return Shot(dir, "30_lab_room_door");
                lab.Lab.DoorOf("sorting").Open();
                lab.Motor.Teleport(CampusBuilder.V(sorting.StandPoint) - sin * 2.5f, sorting.StageYaw);
                lrig.SetYaw(sorting.StageYaw);
                yield return Seconds(1f);
                yield return Shot(dir, "31_lab_room");
                lab.UseTerminal(lab.Lab.TerminalOf("sorting"));
                yield return Frames(3);
                yield return Shot(dir, "32_lab_room_info");

                // 最初の教材：バブルソート（5 段階）
                Press(lab, "Pick_info.sort.bubble");
                var ap = lab.AlgoPanel;
                yield return Seconds(1.5f);
                yield return Shot(dir, "32a_bubble_theory");
                ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Animation);
                ap.Player.JumpTo(2); // 最初の比較
                yield return Seconds(0.3f);
                yield return Shot(dir, "32b_bubble_compare");
                ap.Player.StepForward(); // 入れ替え（弧の途中を撮る）
                ap.Device.SwapSeconds = 2f;
                yield return Seconds(0.9f);
                yield return Shot(dir, "32c_bubble_swap_arc");
                ap.Player.JumpTo(ap.Player.Trace.Length / 2);
                yield return Seconds(0.3f);
                yield return Shot(dir, "32d_bubble_midway");
                ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Experiment);
                ap.Player.JumpTo(ap.Player.Trace.Length);
                yield return Seconds(0.3f);
                yield return Shot(dir, "32e_bubble_experiment");
                ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Code);
                ap.Player.JumpTo(2);
                yield return Seconds(0.3f);
                yield return Shot(dir, "32f_bubble_code");
                ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Quiz);
                yield return Seconds(0.3f);
                ap.Answer(ap.Question.Choices.First(c => !c.Correct).Id);
                yield return Frames(3);
                yield return Shot(dir, "32g_bubble_quiz_wrong");
                Press(lab, "QuizKind_bug");
                yield return Frames(3);
                yield return Shot(dir, "32h_bubble_quiz_bug");
                lab.CloseLesson();
                yield return Frames(3);

                // 2 つ目の教材：選択ソート（共通の画面と装置だけで作った教材）
                lab.UseTerminal(lab.Lab.TerminalOf("sorting"));
                yield return Frames(3);
                Press(lab, "Pick_info.sort.selection");
                yield return Seconds(1.5f);
                yield return Shot(dir, "32i_selection_theory");
                ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Animation);
                ap.Player.JumpTo(6); // 2 回目の比較の後（最小の候補が動いた後）
                yield return Seconds(0.6f);
                yield return Shot(dir, "32j_selection_min");
                ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Code);
                ap.Player.JumpTo(4);
                yield return Seconds(0.4f);
                yield return Shot(dir, "32k_selection_code");
                lab.CloseLesson();
                yield return Frames(3);

                // Phase 5：挿入・マージ・クイックソート（途中の様子を 1 枚ずつ）
                foreach (var (labRoom, id, at, name) in new[]
                         {
                             ("sorting", "info.sort.insertion", 9, "32l_insertion_shift"), ("sorting", "info.sort.merge", 30, "32m_merge_write"),
                             ("sorting", "info.sort.quick", 12, "32n_quick_partition"), ("basics", "info.basics.branch", 4, "32o_branch_condition"),
                             ("searching", "info.search.binary", 6, "32p_binary_range"),
                         })
                {
                    lab.UseTerminal(lab.Lab.TerminalOf(labRoom));
                    yield return Frames(3);
                    Press(lab, "Pick_" + id);
                    yield return Seconds(1.2f);
                    ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Animation);
                    ap.Player.JumpTo(at);
                    yield return Seconds(0.6f);
                    yield return Shot(dir, name);
                    lab.CloseLesson();
                    yield return Frames(3);
                }

                // 第 3 段階：データ構造（例を最後まで、または途中の場面。ノードで作る書き方は連結装置）
                foreach (var (id, example, variant, line, name) in new[]
                         {
                             ("info.ds.stack", 0, "", "", "32q_stack_end"), ("info.ds.queue", 1, "", "", "32r_queue_ring"),
                             ("info.ds.array", 0, "", "move", "32s_array_shift"), ("info.ds.list", 0, "", "linklast", "32t_list_addlast"),
                             ("info.ds.list", 1, "", "", "32u_list_end"), ("info.ds.hash", 0, "probe", "", "32v_hash_probe"),
                             ("info.ds.hash", 0, "chain", "", "32w_hash_chain"),
                         })
                {
                    lab.UseTerminal(lab.Lab.TerminalOf("data-structures"));
                    yield return Frames(3);
                    Press(lab, "Pick_" + id);
                    yield return Seconds(1.2f);
                    ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Animation);
                    if (variant.Length > 0) Press(lab, "Var_" + variant);
                    Press(lab, "Ex_" + example);
                    var tr = ap.Player.Trace;
                    // line があればその行の最初の処理の直後、無ければ最後まで
                    var at = line.Length > 0 ? tr.Events.Select((e, k) => (e, k)).First(x => x.e.LineId == line).k + 1 : tr.Length;
                    ap.Player.JumpTo(at);
                    yield return Seconds(0.6f);
                    yield return Shot(dir, name);
                    lab.CloseLesson();
                    yield return Frames(3);
                }
                // 操作実験：ボタンで 1 つずつ足す
                lab.UseTerminal(lab.Lab.TerminalOf("data-structures"));
                yield return Frames(3);
                Press(lab, "Pick_info.ds.queue");
                yield return Seconds(1.2f);
                ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Experiment);
                foreach (var x in new[] { 4, 7, 2 }) { ap.SetOpValue(x); Press(lab, "Op_enqueue"); }
                Press(lab, "Op_dequeue");
                ap.Player.JumpTo(ap.Player.Trace.Length);
                yield return Seconds(0.6f);
                yield return Shot(dir, "32x_queue_experiment");
                lab.CloseLesson();
                yield return Frames(3);

                // 第 4 段階：木構造研究室（再帰の途中・子が 2 つのノードの削除・ヒープを下へ・たどり方）
                foreach (var (id, example, variant, line, name) in new[]
                         {
                             ("info.tree.binary", 0, "", "csum", "32y1_binary_count"), ("info.tree.bst", 1, "", "copy", "32y2_bst_copy"),
                             ("info.tree.heap", 1, "", "downswap", "32y3_heap_down"), ("info.tree.traverse", 0, "in", "visit", "32y4_traverse_in"),
                             ("info.tree.traverse", 0, "level", "hasr", "32y5_traverse_level"),
                         })
                {
                    lab.UseTerminal(lab.Lab.TerminalOf("trees"));
                    yield return Frames(3);
                    Press(lab, "Pick_" + id);
                    yield return Seconds(1.2f);
                    ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Animation);
                    if (variant.Length > 0) Press(lab, "Var_" + variant);
                    Press(lab, "Ex_" + example);
                    var tr = ap.Player.Trace;
                    ap.Player.JumpTo(tr.Events.Select((e, k) => (e, k)).First(x => x.e.LineId == line).k + 1);
                    yield return Seconds(0.6f);
                    yield return Shot(dir, name);
                    lab.CloseLesson();
                    yield return Frames(3);
                }
                lab.UseTerminal(lab.Lab.TerminalOf("trees"));
                yield return Frames(3);
                Press(lab, "Pick_info.tree.binary");
                yield return Seconds(1.2f);
                ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Experiment);
                ap.SetOpValue(5);
                Press(lab, "Op_set_root");
                foreach (var (p, x, op) in new[] { (5, 3, "Op_add_left"), (5, 8, "Op_add_right"), (3, 4, "Op_add_right") })
                {
                    ap.SetOpParent(p);
                    ap.SetOpValue(x);
                    Press(lab, op);
                }
                Press(lab, "Op_height");
                ap.Player.JumpTo(ap.Player.Trace.Length);
                yield return Seconds(0.6f);
                yield return Shot(dir, "32y6_binary_experiment");
                lab.CloseLesson();
                yield return Frames(3);

                // 第 5 段階：グラフ理論研究室（キュー・再帰の呼び出し・距離の更新・クラスカル法の辺の一覧）
                foreach (var (id, example, variant, line, name) in new[]
                         {
                             ("info.graph.bfs", 0, "list", "found", "32z1_bfs_list"), ("info.graph.dfs", 0, "matrix.rec", "visit", "32z2_dfs_rec"),
                             ("info.graph.dfs", 0, "list.stack", "push", "32z3_dfs_stack"), ("info.graph.dijkstra", 0, "matrix", "upd", "32z4_dijkstra"),
                             ("info.graph.mst", 0, "list.prim", "upd", "32z5_prim"), ("info.graph.mst", 0, "edges.kruskal", "join", "32z6_kruskal"),
                         })
                {
                    lab.UseTerminal(lab.Lab.TerminalOf("graphs"));
                    yield return Frames(3);
                    Press(lab, "Pick_" + id);
                    yield return Seconds(1.2f);
                    ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Animation);
                    var parts = variant.Split('.');
                    Press(lab, "VarRep_" + parts[0]);
                    if (parts.Length > 1) Press(lab, "VarWay_" + parts[1]);
                    Press(lab, "Ex_" + example);
                    var tr = ap.Player.Trace;
                    // その行の、調べる操作の中で 3 回目（無ければ最後）の処理の直後
                    var hits = tr.Events.Select((e, k) => (e, k)).Where(x => x.e.LineId == line && x.k >= ILW.Lab.Runtime.AlgoLessonPanel.RunStart(tr)).ToList();
                    ap.Player.JumpTo(hits.Count == 0 ? tr.Length : hits[System.Math.Min(2, hits.Count - 1)].k + 1);
                    yield return Seconds(0.6f);
                    yield return Shot(dir, name);
                    lab.CloseLesson();
                    yield return Frames(3);
                }
                lab.UseTerminal(lab.Lab.TerminalOf("graphs"));
                yield return Frames(3);
                Press(lab, "Pick_info.graph.dijkstra");
                yield return Seconds(1.2f);
                ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Experiment);
                Press(lab, "Graph_Dir");
                Press(lab, "Cell_0_4");
                ap.Player.JumpTo(ap.Player.Trace.Length);
                yield return Seconds(0.6f);
                yield return Shot(dir, "32z7_dijkstra_experiment");
                lab.CloseLesson();
                yield return Frames(3);

                // 第 6 段階①：基礎研究室の再帰（呼び出しの木）・探索研究室の KMP 法（文字列の装置。fail を作る所と探す所）
                foreach (var (labRoom, id, example, variant, line, nth, name) in new[]
                         {
                             ("basics", "info.basics.recursion", 0, "fact", "mul", 1, "32za_fact"), ("basics", "info.basics.recursion", 1, "fib", "add", 4, "32zb_fib"),
                             ("searching", "info.search.kmp", 0, "kmp", "fback", 0, "32zc_kmp_build"), ("searching", "info.search.kmp", 0, "kmp", "back", 0, "32zd_kmp_scan"),
                             ("searching", "info.search.kmp", 1, "naive", "cmp", 14, "32ze_naive"),
                         })
                {
                    lab.UseTerminal(lab.Lab.TerminalOf(labRoom));
                    yield return Frames(3);
                    Press(lab, "Pick_" + id);
                    yield return Seconds(1.2f);
                    ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Animation);
                    Press(lab, "Var_" + variant);
                    Press(lab, "Ex_" + example);
                    var tr = ap.Player.Trace;
                    var hits = tr.Events.Select((e, k) => (e, k)).Where(x => x.e.LineId == line && x.e.Kind != ILW.Algo.Core.EventKind.Point).ToList();
                    if (hits.Any(x => x.e.Kind == ILW.Algo.Core.EventKind.Compare)) hits = hits.Where(x => x.e.Kind == ILW.Algo.Core.EventKind.Compare).ToList(); // 比べる行は、比べた所
                    ap.Player.JumpTo(hits.Count == 0 ? tr.Length : hits[System.Math.Min(nth, hits.Count - 1)].k + 1);
                    yield return Seconds(0.6f);
                    yield return Shot(dir, name);
                    lab.CloseLesson();
                    yield return Frames(3);
                }
                lab.UseTerminal(lab.Lab.TerminalOf("searching"));
                yield return Frames(3);
                Press(lab, "Pick_info.search.kmp");
                yield return Seconds(1.2f);
                ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Experiment);
                Press(lab, "Var_kmp");
                Press(lab, "StrP_4");
                ap.Player.JumpTo(ap.Player.Trace.Length);
                yield return Seconds(0.6f);
                yield return Shot(dir, "32zf_kmp_experiment");
                lab.CloseLesson();
                yield return Frames(3);
                lab.UseTerminal(lab.Lab.TerminalOf("basics"));
                yield return Frames(3);
                Press(lab, "Pick_info.basics.recursion");
                yield return Seconds(1.2f);
                ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Experiment);
                Press(lab, "Var_fib");
                for (var i = 0; i < 4; i++) Press(lab, "Rec_Plus");
                ap.Player.JumpTo(ap.Player.Trace.Length);
                yield return Seconds(0.6f);
                yield return Shot(dir, "32zg_fib7_experiment");
                lab.CloseLesson();
                yield return Frames(3);

                // 第 6 段階②：最適化研究室（表の装置。硬貨・予定の帯・dp の表・N クイーンの盤）
                foreach (var (id, example, variant, line, nth, name) in new[]
                         {
                             ("info.opt.greedy", 0, "coin", "fit", 3, "32zh_greedy_coin"), ("info.opt.greedy", 0, "coin", "done", 0, "32zi_greedy_done"),
                             ("info.opt.greedy", 1, "interval", "cand", 6, "32zj_interval"), ("info.opt.dp", 0, "coin", "use", 9, "32zk_dp_coin"),
                             ("info.opt.dp", 1, "knap", "take", 13, "32zl_knap"), ("info.opt.dp", 1, "knap", "done", 0, "32zm_knap_done"),
                             ("info.opt.queens", 0, "all", "hit", 40, "32zn_queens"), ("info.opt.queens", 0, "all", "done", 0, "32zo_queens_done"),
                         })
                {
                    lab.UseTerminal(lab.Lab.TerminalOf("optimization"));
                    yield return Frames(3);
                    Press(lab, "Pick_" + id);
                    yield return Seconds(1.2f);
                    ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Animation);
                    Press(lab, "Ex_" + example);
                    var tr = ap.Player.Trace;
                    var hits = tr.Events.Select((e, k) => (e, k)).Where(x => x.e.LineId == line).ToList();
                    ap.Player.JumpTo(hits.Count == 0 ? tr.Length : hits[System.Math.Min(nth, hits.Count - 1)].k + 1);
                    yield return Seconds(0.6f);
                    yield return Shot(dir, name);
                    lab.CloseLesson();
                    yield return Frames(3);
                }
                lab.UseTerminal(lab.Lab.TerminalOf("optimization"));
                yield return Frames(3);
                Press(lab, "Pick_info.opt.dp");
                yield return Seconds(1.2f);
                ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Experiment);
                Press(lab, "Var_knap");
                Press(lab, "Grid_Plus_11");
                ap.Player.JumpTo(ap.Player.Trace.Length);
                yield return Seconds(0.6f);
                yield return Shot(dir, "32zp_knap_experiment");
                lab.CloseLesson();
                yield return Frames(3);

                // 第 6 段階③：A* 探索（グラフ理論研究室）。A* の途中・壁を回り込む途中・終わり、h = 0 の終わり、操作実験
                foreach (var (example, zero, line, nth, name) in new[]
                         {
                             (0, false, "cand", 12, "32zq_astar_open"), (1, false, "relax", 30, "32zr_astar_wall"),
                             (1, false, "", 0, "32zs_astar_done"), (1, true, "", 0, "32zt_zero_done"),
                         })
                {
                    lab.UseTerminal(lab.Lab.TerminalOf("graphs"));
                    yield return Frames(3);
                    Press(lab, "Pick_info.graph.astar");
                    yield return Seconds(1.2f);
                    ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Animation);
                    if (zero) Press(lab, "Var_zero");
                    Press(lab, "Ex_" + example);
                    var tr = ap.Player.Trace;
                    var hits = tr.Events.Select((e, k) => (e, k)).Where(x => x.e.LineId == line).ToList();
                    ap.Player.JumpTo(hits.Count == 0 ? tr.Length : hits[System.Math.Min(nth, hits.Count - 1)].k + 1);
                    yield return Seconds(0.6f);
                    yield return Shot(dir, name);
                    lab.CloseLesson();
                    yield return Frames(3);
                }
                lab.UseTerminal(lab.Lab.TerminalOf("graphs"));
                yield return Frames(3);
                Press(lab, "Pick_info.graph.astar");
                yield return Seconds(1.2f);
                ap.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Experiment);
                Press(lab, "Grid_Ex1");
                Press(lab, "Map_4_4");
                ap.Player.JumpTo(ap.Player.Trace.Length);
                yield return Seconds(0.6f);
                yield return Shot(dir, "32zu_astar_experiment");
                lab.CloseLesson();
                yield return Frames(3);

                // 第 6 段階 6c：プログラミング研究室のコード実験室
                lab.UseTerminal(lab.Lab.TerminalOf("programming"));
                yield return Frames(3);
                yield return Shot(dir, "32zv_programming_terminal");
                Press(lab, "Pick_" + GameBootstrap.CodeLabChoice.Value);
                var cl = lab.CodeLab;
                yield return Seconds(0.5f);
                yield return Shot(dir, "32zw_codelab_hello");
                cl.Run();
                while (cl.Status == ILW.Lab.Runtime.CodeLabPanel.RunStatus.Running) yield return null;
                yield return Seconds(0.3f);
                yield return Shot(dir, "32zx_codelab_output");
                cl.LoadSample("bubble");
                cl.Run();
                while (cl.Status == ILW.Lab.Runtime.CodeLabPanel.RunStatus.Running) yield return null;
                yield return Seconds(0.3f);
                yield return Shot(dir, "32zy_codelab_bubble");
                cl.LoadSample("loop");
                cl.Run();
                while (cl.Status == ILW.Lab.Runtime.CodeLabPanel.RunStatus.Running) yield return null;
                yield return Seconds(0.3f);
                yield return Shot(dir, "32zy2_codelab_table");
                cl.LoadSample("bug-array");
                cl.Run();
                while (cl.Status == ILW.Lab.Runtime.CodeLabPanel.RunStatus.Running) yield return null;
                yield return Seconds(0.3f);
                yield return Shot(dir, "32zz_codelab_error");
                cl.Editor.text = "#include <stdio.h>\nint main(void)\n{\n    int x = 1\n    printf(\"%d\\n\", y);\n    return 0;\n}\n";
                cl.Run();
                yield return Seconds(0.3f);
                yield return Shot(dir, "32zz2_codelab_compile_error");
                cl.LoadSample("bug-loop");
                cl.LoadSample("bug-loop");
                cl.Run();
                yield return Frames(4);
                yield return Shot(dir, "32zz3_codelab_running");
                while (cl.Status == ILW.Lab.Runtime.CodeLabPanel.RunStatus.Running) yield return null;
                yield return Seconds(0.3f);
                yield return Shot(dir, "32zz4_codelab_limit");
                // 6d：1 歩ずつ・記憶の図
                cl.LoadSample("array");
                cl.LoadSample("array");
                cl.StepInto();
                cl.StepInto();
                yield return Seconds(0.3f);
                yield return Shot(dir, "32zz5_step_array");
                cl.Cancel();
                cl.LoadSample("list");
                cl.StepInto();
                while (cl.ShownMemory.Heap.Count < 3 || cl.Machine.Depth > 1) { cl.StepInto(); while (cl.StepPending) yield return null; }
                yield return Seconds(0.3f);
                yield return Shot(dir, "32zz6_step_list_arrows");
                cl.Cancel();
                cl.LoadSample("recursion");
                cl.StepInto();
                while (cl.Machine.Depth < 4) { cl.StepInto(); while (cl.StepPending) yield return null; }
                yield return Seconds(0.3f);
                yield return Shot(dir, "32zz7_step_recursion");
                cl.StepInto(); cl.StepInto();
                while (cl.StepPending) yield return null;
                yield return Seconds(0.3f);
                yield return Shot(dir, "32zz8_step_return");
                cl.Cancel();
                cl.LoadSample("bug-array");
                cl.StepInto();
                cl.Run();
                while (cl.GoingToEnd) yield return null;
                yield return Seconds(0.3f);
                yield return Shot(dir, "32zz9_step_stopped");
                cl.Cancel();
                cl.LoadSample("loop");
                cl.Limits = new ILW.CLang.CLimits { MaxHistory = 40 };
                cl.StepInto();
                cl.Run();
                while (cl.Machine.State == ILW.CLang.RunState.Running) yield return null;
                yield return Seconds(0.3f);
                yield return Shot(dir, "32zz9b_step_too_long");
                cl.Limits = ILW.CLang.CLimits.Default;
                cl.Cancel();
                // 6e：教材のコード
                cl.ShowPicker(true);
                yield return Seconds(0.3f);
                yield return Shot(dir, "32zza_lesson_picker");
                cl.OpenLessonCode("info.sort.bubble", "early");
                cl.OpenLessonCode("info.sort.bubble", "early");
                cl.Run();
                while (cl.Status == ILW.Lab.Runtime.CodeLabPanel.RunStatus.Running) yield return null;
                yield return Seconds(0.3f);
                yield return Shot(dir, "32zzb_lesson_bubble_counts");
                lab.CloseLesson();
                yield return Frames(3);
                lab.UseTerminal(lab.Lab.TerminalOf("programming"));
                yield return Frames(3);
                yield return Shot(dir, "32zzc_programming_choices");
                lab.CancelChoosing();
                lab.UseTerminal(lab.Lab.TerminalOf("graphs"));
                Press(lab, "Pick_info.graph.dfs");
                yield return Seconds(0.5f);
                lab.AlgoPanel.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Code);
                yield return Seconds(0.5f);
                yield return Shot(dir, "32zzd_step4_try_code");
                // 再帰の書き方を選ぶ（前に開いたときの書き方に戻っていることがあるため）
                lab.OpenLessonCodeFromLesson("info.graph.dfs", "matrix.rec");
                cl.StepInto();
                for (var guard = 0; cl.Machine.Depth < 3; guard++)
                {
                    if (guard > 2000) { Debug.LogError("[ILW] AutoShot: 深さ優先探索の呼び出しが 3 段にならない"); Application.Quit(1); yield break; }
                    cl.StepInto();
                    while (cl.StepPending) yield return null;
                }
                yield return Seconds(0.3f);
                yield return Shot(dir, "32zze_lesson_dfs_step");
                lab.CloseCodeLab();
                lab.CloseLesson();
                yield return Frames(3);

                var library = lab.LabPlan.Room("library");
                var lin = CampusBuilder.V(Directions.Unit(library.Into));
                lab.Lab.DoorOf("library").Open();
                lab.Motor.Teleport(CampusBuilder.V(library.Door) + lin * 1.5f, library.StageYaw);
                lrig.SetYaw(library.StageYaw);
                yield return Seconds(1f);
                yield return Shot(dir, "33_lab_library");

                lab.Motor.Teleport(CampusBuilder.V(lab.LabPlan.ExitTrigger.Center), 180f);
                lrig.SetYaw(180f);
                yield return Frames(5);
                yield return Shot(dir, "34_lab_exit_confirm");
                Press(lab, "Exit_Yes");
                GameBootstrap back = null;
                yield return WaitFor(GameBootstrap.Facility.Campus, g => back = g);
                if (back == null) { Debug.LogError("[ILW] AutoShot: キャンパスに戻らなかった"); Application.Quit(1); yield break; }
                back.ReadDeviceInput = false;
                yield return Frames(20);
                yield return Shot(dir, "35_back_from_lab");
                game = back;
                rig = back.CameraRig;
                plan = back.Plan;
            }

            // 電磁気学研究棟：ロビーの北の壁の連絡通路から入り、エレベーターで階を移り、出口からキャンパスへ戻る（設計：docs/EM_BUILDING_DESIGN.md）
            {
                var o = CampusBuilder.V(Directions.Unit(plan.EMGateOutward));
                game.Motor.Teleport(CampusBuilder.V(plan.EMGateArrival), CampusBuilder.YawOf(o));
                rig.SetYaw(CampusBuilder.YawOf(o));
                yield return Frames(20);
                game.Interactor.Refresh();
                yield return Shot(dir, "36_em_gate");
                game.Interactor.TryInteract();
                GameBootstrap em = null;
                yield return WaitFor(GameBootstrap.Facility.EMBuilding, g => em = g);
                if (em == null) { Debug.LogError("[ILW] AutoShot: 研究棟のシーンに切り替わらなかった"); Application.Quit(1); yield break; }
                em.ReadDeviceInput = false;
                var erig = em.CameraRig;
                yield return Frames(20);
                yield return Shot(dir, "37_em_hall");
                erig.SetMode(ViewMode.FirstPerson);
                em.Motor.Teleport(new Vector3(-2.5f, 0f, -1.5f), 0f);
                erig.SetYaw(0f);
                yield return Frames(5);
                yield return Shot(dir, "38_em_hall_directory");
                erig.SetMode(ViewMode.ThirdPerson);

                // エレベーター：操作盤を調べて階を選ぶ
                var panel = em.EM.ElevatorPanels[0].transform.position;
                em.Motor.Teleport(new Vector3(panel.x, 0f, panel.z - 0.3f), 0f);
                erig.SetYaw(0f);
                yield return Frames(10);
                em.Interactor.Refresh();
                yield return Shot(dir, "39_em_elevator_panel");
                em.Interactor.TryInteract();
                yield return Frames(5);
                yield return Shot(dir, "40_em_elevator_menu");
                Press(em, "Pick_" + GameBootstrap.FloorChoice(3).Value);
                yield return Frames(10);
                var p = em.EMPlan;
                em.Motor.Teleport(CampusBuilder.V(p.RoomDoor - new Vec2(3.5f, 0f), EMBuildingLayout.FloorY(3)), 90f);
                erig.SetYaw(90f);
                yield return Frames(10);
                yield return Shot(dir, "41_em_3f_door");

                // 1 階へ戻り、実験室の中
                em.Motor.Teleport(CampusBuilder.V(p.ElevatorStand, EMBuildingLayout.FloorY(3)), 0f);
                yield return Frames(3);
                em.Interactor.Refresh();
                em.UseElevator();
                yield return Frames(3);
                Press(em, "Pick_" + GameBootstrap.FloorChoice(1).Value);
                yield return Frames(5);
                var term = em.EM.TerminalOf(1);
                em.Motor.Teleport(term.transform.position + new Vector3(-0.9f, 0f, 0f), 90f);
                erig.SetYaw(90f);
                yield return Frames(10);
                em.Interactor.Refresh();
                yield return Shot(dir, "42_em_lab");

                // 実験 1：クーロンの法則（理論 → 予測 → 実験 → 比較 → 確認問題）
                em.Interactor.TryInteract();
                yield return Frames(3);
                Press(em, "Pick_physics.electrostatics.coulomb");
                yield return Seconds(1.2f);
                yield return Shot(dir, "42a_em_coulomb_theory");
                foreach (var s in em.LessonPanel.GetComponentsInChildren<UnityEngine.UI.ScrollRect>()) s.verticalNormalizedPosition = 0f;
                yield return Frames(3);
                yield return Shot(dir, "42a2_em_coulomb_theory_end");
                Press(em, "Step_predict");
                yield return Frames(3);
                Press(em, "Pred_ratio_1_4");
                Press(em, "Pred_kind_attract");
                yield return Frames(3);
                yield return Shot(dir, "42b_em_coulomb_predict");
                Press(em, "Pred_commit");
                yield return Frames(3);
                Press(em, "Exp_apply");
                yield return Frames(5);
                yield return Shot(dir, "42c_em_coulomb_experiment");
                Press(em, "Exp_compare");
                yield return Frames(3);
                yield return Shot(dir, "42d_em_coulomb_compare");
                Press(em, "ViewTab_Exercise");
                yield return Frames(5);
                yield return Shot(dir, "42e_em_coulomb_exercise");
                em.CloseLesson();
                yield return Frames(5);

                // 実験 2：電場と試験電荷
                em.Interactor.TryInteract();
                yield return Frames(3);
                Press(em, "Pick_physics.electrostatics.field");
                yield return Seconds(1.2f);
                Press(em, "Step_experiment");
                yield return Frames(5);
                yield return Shot(dir, "42f_em_field_experiment");
                Press(em, "Step_predict");
                yield return Frames(3);
                yield return Shot(dir, "42g_em_field_predict");
                em.CloseLesson();
                yield return Frames(5);

                // 実験 3：重ね合わせと電気力線（予測の間は線を隠す → 実験で出す）
                em.Interactor.TryInteract();
                yield return Frames(3);
                Press(em, "Pick_physics.electrostatics.superposition");
                yield return Seconds(1.2f);
                yield return Shot(dir, "42h_em_superposition_lines");
                Press(em, "Step_predict");
                yield return Frames(3);
                yield return Shot(dir, "42i_em_superposition_predict");
                Press(em, "Step_experiment");
                Press(em, "Preset_three");
                yield return Frames(5);
                yield return Shot(dir, "42j_em_superposition_three");
                Press(em, "ViewTab_Exercise");
                yield return Frames(5);
                yield return Shot(dir, "42k_em_superposition_exercise");
                em.CloseLesson();
                yield return Frames(5);

                yield return UpperFloors(em, dir);
                em.GoToFloor(1);
                yield return Frames(5);

                em.Motor.Teleport(CampusBuilder.V(p.ExitTrigger.Center), 180f);
                erig.SetYaw(180f);
                yield return Frames(5);
                yield return Shot(dir, "43_em_exit_confirm");
                Press(em, "Exit_Yes");
                GameBootstrap back2 = null;
                yield return WaitFor(GameBootstrap.Facility.Campus, g => back2 = g);
                if (back2 == null) { Debug.LogError("[ILW] AutoShot: 研究棟からキャンパスに戻らなかった"); Application.Quit(1); yield break; }
                back2.ReadDeviceInput = false;
                yield return Frames(20);
                yield return Shot(dir, "44_back_from_em");

                // ゲームパッドとマップ：3 つの施設の模型 → 別の施設の階へテレポート（本当にシーンを切り替える）
                back2.OpenTablet();
                yield return Frames(3);
                yield return Shot(dir, "45_tablet_home");
                yield return StudyShots(back2, dir);
                Press(back2, "TabletApp_map");
                yield return Frames(3);
                yield return Shot(dir, "46_map_campus");
                Press(back2, "Map_AlgorithmLab");
                yield return Frames(3);
                yield return Shot(dir, "47_map_lab");
                Press(back2, "Map_EMBuilding");
                Press(back2, "MapFloor_3");
                yield return Frames(3);
                yield return Shot(dir, "48_map_em_3f");
                back2.MapApp.Ask(back2.MapApp.Floor.Places.Last());
                yield return Frames(3);
                yield return Shot(dir, "49_map_confirm");
                Press(back2, "Teleport_Yes");
                GameBootstrap em3 = null;
                yield return WaitFor(GameBootstrap.Facility.EMBuilding, g => em3 = g);
                if (em3 == null) { Debug.LogError("[ILW] AutoShot: テレポートで研究棟に切り替わらなかった"); Application.Quit(1); yield break; }
                em3.ReadDeviceInput = false;
                yield return Frames(20);
                yield return Shot(dir, "50_teleported_em_3f");
            }

            Debug.Log("[ILW] AutoShot: 撮影完了 → " + dir);
            yield return Frames(2);
            Application.Quit(0);
        }

        /// <summary>研究棟の 2 階から上の実験（共通の画面）：理論・よく使う設定・予測・比較・確認問題を撮る。</summary>
        private static IEnumerator UpperFloors(GameBootstrap em, string dir)
        {
            foreach (var floor in em.EMPlan.Floors.Where(f => f.Number > 1 && f.Open))
            {
                em.GoToFloor(floor.Number);
                yield return Frames(5);
                foreach (var id in floor.Lessons)
                {
                    var shot = "42_em_" + floor.Number + "f_" + id.Substring(id.LastIndexOf('.') + 1);
                    em.UseTerminal(em.EM.TerminalOf(floor.Number));
                    yield return LabLesson(em, dir, id, shot);
                }
            }
        }

        /// <summary>キャンパスの部屋で開く「実験の教材」（情報数学）。</summary>
        private static IEnumerator CampusLabs(GameBootstrap game, string dir)
        {
            // -ilw-autoshot-only eng.,math.calculus のように、撮る教材の ID の頭をしぼれる
            var only = ArgumentValue(Environment.GetCommandLineArgs(), "-ilw-autoshot-only")?.Split(',');
            var other = new[] { "math.sets.binary-relation", "eng.circuit.dc", "info.graph.shortest-path" };
            foreach (var room in game.Plan.Rooms)
                foreach (var id in room.Lessons.Select(l => l.Value).Where(l => !other.Contains(l) && (only == null || only.Any(o => l.StartsWith(o)))))
                {
                    game.UseTerminal(game.Campus.TerminalOf(room));
                    yield return LabLesson(game, dir, id, (id.StartsWith("eng.") ? "47_" + id.Substring(4) : id.StartsWith("info.") ? "48_" + id.Substring(5) : "46_" + id.Substring(5)).Replace('.', '_'));
                }
        }

        /// <summary>端末の前で教材を選び、段階ごとの画面を撮って閉じる。</summary>
        private static IEnumerator LabLesson(GameBootstrap em, string dir, string id, string shot)
        {
            {
                {
                    Press(em, "Pick_" + id);
                    yield return Seconds(1.2f);
                    if (em.LessonPanel.View == null) { Debug.LogError("[ILW] AutoShot: " + id + " を開けない"); Application.Quit(1); yield break; }
                    void Pane(string side) { if (ILW.LearningUI.UiKit.SmallScreen) Press(em, "Pane_" + side); }
                    Pane("Left");
                    yield return Frames(3);
                    yield return Shot(dir, shot + "_1theory");
                    Press(em, "Step_experiment");
                    foreach (var preset in em.LessonPanel.GetComponentsInChildren<UnityEngine.UI.Button>().Where(b => b.name.StartsWith("Preset_")).Select(b => b.name).ToList())
                    {
                        Press(em, preset);
                        yield return Frames(5);
                        yield return Shot(dir, shot + "_2" + preset);
                    }
                    if (em.LessonPanel.FindButton("View_height") != null)
                    {
                        Press(em, "View_height");
                        yield return Frames(5);
                        yield return Shot(dir, shot + "_3height");
                        Press(em, "View_flat");
                    }
                    Press(em, "Step_predict");
                    yield return Frames(5);
                    yield return Shot(dir, shot + "_4predict");
                    Press(em, em.LessonPanel.GetComponentsInChildren<UnityEngine.UI.Button>().First(b => b.name.StartsWith("Pred_") && b.name != "Pred_new" && b.name != "Pred_commit").name);
                    Press(em, "Pred_commit");
                    Press(em, "Exp_apply");
                    Press(em, "Exp_compare");
                    yield return Frames(5);
                    yield return Shot(dir, shot + "_5compare");
                    Pane("Right");
                    yield return Frames(3);
                    yield return Shot(dir, shot + "_5right");
                    Press(em, "ViewTab_Exercise");
                    Press(em, "ExHint");
                    yield return Frames(5);
                    yield return Shot(dir, shot + "_6exercise");
                    em.CloseLesson();
                    yield return Frames(5);
                }
            }
        }

        /// <summary>研究棟の 2 階から上だけを撮って終わる（起動引数 -ilw-autoshot-part em。直した所だけを早く確かめる用）。</summary>
        /// <summary>
        /// 学習の記録と、AI への質問文。撮影の間の記録はメモリの中だけ（遊ぶ人の記録は変えない）なので、見本の記録を入れて撮る。
        /// </summary>
        private static IEnumerator StudyShots(GameBootstrap game, string dir)
        {
            var clock = GameBootstrap.Clock;
            var now = new DateTimeOffset(2026, 12, 25, 10, 0, 0, TimeSpan.FromHours(9));
            GameBootstrap.Clock = () => now;
            if (game.CurrentFacility == GameBootstrap.Facility.EMBuilding)
            {
                game.GoToFloor(2);
                yield return Frames(5);
                game.UseTerminal(game.EM.TerminalOf(2));
                Press(game, "Pick_physics.electrostatics.gauss");
                yield return Seconds(1.2f);
                Press(game, "AskButton");
                yield return Frames(5);
                yield return Shot(dir, "45h_question_lesson");
                game.LessonPanel.Back();
                game.CloseLesson();
                yield return Frames(5);
                game.OpenTablet();
                yield return Frames(3);
            }
            void Add(string lesson, StudyKind kind, string item, double days, bool ok, int hints = 0, string mistake = null) =>
                game.StudyLog.Add(new StudyEvent(now.AddDays(days), new StudyKey(lesson, kind, item), ok, mistake, hints));
            const string gauss = "physics.electrostatics.gauss", potential = "physics.electrostatics.potential", bubble = "info.sort.bubble";
            for (var i = 0; i < 3; i++) Add(gauss, StudyKind.Exercise, "ball", -2 + i * 0.01, false, i, "選んだ値は (r/R)²（面積の比）をかけた値。電気量は体積の比 (r/R)³。");
            Add(gauss, StudyKind.Exercise, "flux", -6, true);
            Add(gauss, StudyKind.Exercise, "flux", -2, true);
            for (var i = 0; i < 4; i++) Add(gauss, StudyKind.Prediction, "", -2 + i * 0.01, i == 0);
            Add(potential, StudyKind.Exercise, "work", 0, true, 1);
            Add(potential, StudyKind.Exercise, "value", 0, true);
            Add(potential, StudyKind.Exercise, "value", 0, true);
            Add(bubble, StudyKind.Exercise, "predict", -1, true);
            for (var i = 0; i < 24; i++) game.StudyLog.AddExperiment(gauss, now.Date.AddDays(-2));
            foreach (var (name, buttons) in new[]
                     {
                         ("45b_study_summary", new[] { "TabletApp_study" }), ("45c_study_lesson", new[] { "Study_lesson_" + gauss }), ("45d_study_weak", new[] { "Study_tab_Weak" }),
                         ("45e_study_review", new[] { "Study_tab_Review" }), ("45f_study_data", new[] { "Study_tab_Data" }), ("45g_study_question", new[] { "Study_tab_Weak", "Study_ask" }),
                     })
            {
                foreach (var b in buttons) { Press(game, b); yield return null; }
                yield return Frames(4);
                yield return Shot(dir, name);
            }
            game.StudyApp.Back();
            game.Tablet.ShowHome();
            yield return Frames(2);
            GameBootstrap.Clock = clock;
        }

        private IEnumerator RunPart(string dir, string part)
        {
            Directory.CreateDirectory(dir);
            if (part == "math")
            {
                var campus = FindAnyObjectByType<GameBootstrap>();
                campus.ReadDeviceInput = false;
                campus.StartGame();
                yield return Frames(20);
                yield return CampusLabs(campus, dir);
                Debug.Log("[ILW] AutoShot: 撮影完了 → " + dir);
                Application.Quit(0);
                yield break;
            }
            if (part == "explainer")
            {
                var campus = FindAnyObjectByType<GameBootstrap>();
                campus.ReadDeviceInput = false;
                campus.StartGame();
                yield return Frames(20);
                campus.OpenLesson(LessonId.Parse("math.sets.binary-relation"));
                yield return Frames(4);
                yield return Shot(dir, "x0_entry");
                Press(campus, "ExplainerOpen");
                var host = campus.LessonPanel.Explainer;
                if (host == null) { Debug.LogError("[ILW] AutoShot: 解説を開けない"); Application.Quit(1); yield break; }
                host.Controls.Pause();
                for (;;)
                {
                    // 字幕ごとに、演出が全部始まった後の時刻で撮る
                    var step = host.Snapshot.Step;
                    host.Controls.Seek(step.End - 0.1);
                    yield return new WaitForSeconds(0.8f);
                    yield return Shot(dir, "x" + (step.Index + 1).ToString("00"));
                    if (!host.Snapshot.CanNext) break;
                    host.Controls.Next();
                }
                Debug.Log("[ILW] AutoShot: 撮影完了 → " + dir);
                Application.Quit(0);
                yield break;
            }
            if (part == "poset")
            {
                var campus = FindAnyObjectByType<GameBootstrap>();
                campus.ReadDeviceInput = false;
                campus.StartGame();
                yield return Frames(20);
                campus.OpenLesson(LessonId.Parse("math.sets.binary-relation"));
                campus.LessonPanel.Small?.Show(ILW.LearningUI.SmallLessonLayout.Pane.Right);
                yield return Steps(campus, dir, new[]
                {
                    ("p1_hasse", new[] { "Preset_divides", "SizePlus", "SizePlus", "Mode_Hasse" }),
                    ("p2_list", new[] { "Subset_None", "Subset_1", "Subset_2" }),
                    ("p3_supremum", new[] { "Feature_Supremum" }),
                    ("p4_empty", new[] { "Subset_None", "Feature_Infimum" }),
                    ("p5_no_supremum", new[] { "Subset_Example" }),
                    ("p6_maximal", new[] { "Subset_All", "Feature_Maximal" }),
                    ("p7_not_order", new[] { "Preset_lt" }),
                });
                Debug.Log("[ILW] AutoShot: 撮影完了 → " + dir);
                Application.Quit(0);
                yield break;
            }
            if (part == "guide" || part == "guide-all")
            {
                var all = part == "guide-all";
                var campus = FindAnyObjectByType<GameBootstrap>();
                campus.ReadDeviceInput = false;
                campus.StartGame();
                yield return Frames(20);
                yield return all ? AutoShotGuide.WalkLesson(campus, "math.sets.binary-relation", "relation", n => Shot(dir, n))
                    : AutoShotGuide.Other(campus, "math.sets.binary-relation", "relation", n => Shot(dir, n));
                GameBootstrap.SceneLoader(GameBootstrap.EMScene);
                GameBootstrap building = null;
                yield return WaitFor(GameBootstrap.Facility.EMBuilding, g => building = g);
                if (building == null) { Debug.LogError("[ILW] AutoShot: 研究棟に切り替わらなかった"); Application.Quit(1); yield break; }
                building.ReadDeviceInput = false;
                yield return Frames(20);
                yield return all ? AutoShotGuide.WalkLesson(building, "physics.electrostatics.coulomb", "coulomb", n => Shot(dir, n))
                    : AutoShotGuide.Other(building, "physics.electrostatics.coulomb", "coulomb", n => Shot(dir, n));
                GameBootstrap.SceneLoader(GameBootstrap.LabScene);
                GameBootstrap lab = null;
                yield return WaitFor(GameBootstrap.Facility.AlgorithmLab, g => lab = g);
                if (lab == null) { Debug.LogError("[ILW] AutoShot: LAB に切り替わらなかった"); Application.Quit(1); yield break; }
                lab.ReadDeviceInput = false;
                yield return Frames(20);
                yield return all ? AutoShotGuide.WalkBubble(lab, n => Shot(dir, n)) : AutoShotGuide.Bubble(lab, n => Shot(dir, n));
                Debug.Log("[ILW] AutoShot: 撮影完了 → " + dir);
                Application.Quit(0);
                yield break;
            }
            GameBootstrap.SceneLoader(GameBootstrap.EMScene);
            GameBootstrap em = null;
            yield return WaitFor(GameBootstrap.Facility.EMBuilding, g => em = g);
            if (em == null) { Debug.LogError("[ILW] AutoShot: 研究棟に切り替わらなかった"); Application.Quit(1); yield break; }
            em.ReadDeviceInput = false;
            yield return Frames(20);
            yield return part == "study" ? StudyShots(em, dir) : UpperFloors(em, dir);
            Debug.Log("[ILW] AutoShot: 撮影完了 → " + dir);
            Application.Quit(0);
        }

        private static void Press(GameBootstrap game, string name)
        {
            var b = game.Menus.FindButton(name) ?? game.LessonPanel.FindButton(name) ?? game.AlgoPanel.FindButton(name) ?? game.Tablet.FindButton(name);
            if (b != null) b.onClick.Invoke();
            else Debug.LogWarning("[ILW] AutoShot: ボタン " + name + " が無い");
        }

        private static IEnumerator Steps(GameBootstrap game, string dir, (string name, string[] buttons)[] steps)
        {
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
        }

        /// <summary>target へ向かって frames フレーム歩く（少し斜めから映す）。</summary>
        private static IEnumerator Walk(GameBootstrap game, Vector3 target, int frames)
        {
            var rig = game.CameraRig;
            for (var i = 0; i < frames; i++)
            {
                var to = target - game.Motor.transform.position;
                to.y = 0f;
                if (to.magnitude < 0.5f) break;
                rig.SetYaw(Quaternion.LookRotation(to).eulerAngles.y + 20f);
                var local = Quaternion.Inverse(Quaternion.Euler(0f, rig.Yaw, 0f)) * to.normalized;
                game.Motor.Step(new Vector2(local.x, local.z), rig.FlatForward, true, false, Time.deltaTime);
                yield return null;
            }
        }

        /// <summary>シーンが切り替わり、その施設の Game Core ができるまで待つ（10 秒で諦めて null）。</summary>
        private static IEnumerator WaitFor(GameBootstrap.Facility facility, Action<GameBootstrap> got)
        {
            var end = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < end)
            {
                var g = FindAnyObjectByType<GameBootstrap>();
                if (g != null && g.CurrentFacility == facility && g.LeavingTo == null && g.States != null)
                {
                    got(g);
                    yield break;
                }
                yield return null;
            }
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
