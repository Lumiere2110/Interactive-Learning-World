using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.DiagramBoard;
using ILW.ExperimentUI;
using ILW.Experiments;
using ILW.Game;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Eng.Electric;
using ILW.Lessons.Info.Security;
using ILW.Lessons.Math.Calculus;
using ILW.Lessons.Math.Discrete;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>平らな図の教材（情報数学と電気・電子）の画面：流れ・図・数式の表示・記号と表のボタン。</summary>
    [Timeout(180000)]
    public class DiscreteViewTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;
        private static readonly string[] Ids = { PropositionLesson.IdText, FunctionLesson.IdText, ModularLesson.IdText, CountingLesson.IdText, ProbabilityLesson.IdText, GraphLesson.IdText, CodeLesson.IdText, AutomatonLesson.IdText,
            NetworkLesson.IdText, TransientLesson.IdText, ImpedanceLesson.IdText, ResponseLesson.IdText,
            DiodeLesson.IdText, TransistorLesson.IdText, OpAmpLesson.IdText, LogicLesson.IdText,
            LimitsLesson.IdText, DerivativeLesson.IdText, ExtremaLesson.IdText, TaylorLesson.IdText, IntegralLesson.IdText, NumericalLesson.IdText, OdeLesson.IdText, PartialLesson.IdText, DoubleLesson.IdText,
            InternetLesson.IdText, RiskLesson.IdText, AccessLesson.IdText, IncidentLesson.IdText, SymmetricLesson.IdText, PublicKeyLesson.IdText, FirewallLesson.IdText, WebLesson.IdText, MemoryLesson.IdText };

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            GameBootstrap.SceneLoader = _ => { };
            GameBootstrap.FacilityOverride = GameBootstrap.Facility.Campus;
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.ReadDeviceInput = false;
            yield return null;
            game.StartGame();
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

        private void Press(string name)
        {
            var b = game.Menus.FindButton(name) ?? game.LessonPanel.FindButton(name);
            Assert.IsNotNull(b, "ボタン " + name + " が画面にある");
            Assert.IsTrue(b.interactable, name + " を押せる");
            b.onClick.Invoke();
        }

        private DiagramLabView Open(string id)
        {
            var lesson = LessonId.Parse(id);
            game.UseTerminal(game.Campus.TerminalOf(game.Plan.RoomOf(lesson)));
            Press("Pick_" + id);
            Assert.AreEqual(GameState.InLesson, game.States.State);
            return (DiagramLabView)game.LessonPanel.View;
        }

        private List<string> Buttons(string prefix) => game.LessonPanel.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith(prefix)).Select(b => b.name).ToList();

        /// <summary>図が黒板の中に収まっている。</summary>
        private static void AssertInside(DiagramStage board, string what)
        {
            var e = board.Extent();
            Assert.LessOrEqual(e.xMax, 2.9f, what + " 右"); Assert.GreaterOrEqual(e.xMin, -2.9f, what + " 左");
            Assert.LessOrEqual(e.yMax, 2.2f, what + " 上"); Assert.GreaterOrEqual(e.yMin, -2.2f, what + " 下");
        }

        [UnityTest]
        public IEnumerator 予測_実験_比較_確認問題が通しでできる([ValueSource(nameof(Ids))] string id)
        {
            var view = Open(id);
            yield return null;
            StringAssert.Contains("更新日", view.TheoryText);
            Press("Step_experiment");
            yield return null;
            Assert.IsTrue(view.AnswersShown);
            Assert.Greater(view.Board.PartCount, 5, "図がある");
            Press("Step_predict");
            Assert.IsFalse(view.AnswersShown, "予測を考えている間は答えを出さない");
            view.Choose(view.Task.Correct);
            Press("Pred_commit"); Press("Exp_apply");
            Assert.IsTrue(view.AnswersShown);
            Press("Exp_compare");
            StringAssert.Contains("一致", view.CompareText);
            Press("Cmp_again");
            view.Choose(view.Task.Choices.First(c => !view.Task.IsCorrect(c.Id)).Id);
            Press("Pred_commit"); Press("Exp_apply"); Press("Exp_compare");
            StringAssert.Contains("外れ", view.CompareText);

            Press("ViewTab_Exercise");
            foreach (var b in Buttons("ExKind_"))
            {
                Press(b);
                yield return null;
                if (view.Board.PartCount > 0) AssertInside(view.Board, id + " " + b);
                var e = (SingleChoice)view.Exercises.Current;
                for (var h = 1; h <= 3; h++) Press("ExHint");
                StringAssert.Contains(e.Hints[2], view.Exercises.HintText);
                Press("ExChoice_" + e.Correct);
                Press("ExCheck");
                Assert.IsTrue(view.Exercises.LastGrade.Correct, b);
            }
            Assert.AreEqual(1, game.Progress.Lesson(LessonId.Parse(id)).Score(view.Exercises.Current.KindId).Correct);
            game.CloseLesson();
            yield return null;
            Assert.IsEmpty(Object.FindObjectsByType<DiagramStage>(FindObjectsSortMode.None), "閉じると図を片づける");
        }

        [UnityTest]
        public IEnumerator よく使う設定とボタンのすべてで_図は黒板に収まり_ボタンは列に収まる([ValueSource(nameof(Ids))] string id)
        {
            var view = Open(id);
            yield return null;
            Press("Step_experiment");
            var presets = Buttons("Preset_");
            Assert.GreaterOrEqual(presets.Count, 4);
            foreach (var p in presets)
            {
                Press(p);
                Assert.IsNotEmpty(view.ResultText);
                foreach (var g in Buttons("Group_").DefaultIfEmpty(null).ToList())
                {
                    if (g != null) Press(g);
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    foreach (var name in Buttons("Val_").Concat(Buttons("Cyc_")).Concat(Buttons("Bit_")).ToList())
                    {
                        var b = game.LessonPanel.FindButton(name);
                        if (b == null || !b.interactable || !b.gameObject.activeInHierarchy) continue;
                        b.onClick.Invoke();
                        AssertInside(view.Board, id + " " + p + " " + name);
                    }
                    Press(p);
                    if (g != null) Press(g);
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    var column = (RectTransform)game.LessonPanel.FindButton("Step_theory").transform.parent.parent;
                    foreach (var t in column.GetComponentsInChildren<Button>())
                    {
                        Vector3[] a = new Vector3[4], c = new Vector3[4];
                        ((RectTransform)t.transform).GetWorldCorners(a); column.GetWorldCorners(c);
                        Assert.GreaterOrEqual(a[0].y, c[0].y - 1f, id + " " + p + " " + g + " " + t.name + " が下にはみ出す");
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator 理論の式は_分数などの形で欄の幅に収まり_文字の間も重ならない([ValueSource(nameof(Ids))] string id)
        {
            var view = Open(id);
            for (var i = 0; i < 5; i++) yield return null;
            var formulas = game.LessonPanel.GetComponentsInChildren<FormulaView>();
            Assert.Greater(formulas.Length, 3);
            foreach (var f in formulas)
            {
                var rect = ((RectTransform)f.transform).rect;
                Assert.IsNotNull(f.Layout, f.name);
                Assert.LessOrEqual(f.Layout.Width, rect.width + 0.5, f.Plain);
                Assert.LessOrEqual(f.Layout.Height, rect.height + 0.5, f.Plain);
                StringAssert.Contains(f.Plain, view.TheoryText);
                foreach (var t in f.GetComponentsInChildren<Text>().Where(t => t.gameObject.activeInHierarchy))
                    Assert.LessOrEqual(t.preferredWidth, t.rectTransform.rect.width + 2f, f.Plain + "「" + t.text + "」");
            }
        }

        [UnityTest]
        public IEnumerator 命題論理_記号のボタンで式が変わり_反例の行に印が付く()
        {
            var view = Open(PropositionLesson.IdText);
            yield return null;
            Press("Step_experiment");
            Press("Preset_contra");
            Assert.IsFalse(view.Board.Names.Any(n => n.StartsWith("Diff_")), "対偶は同値");
            Press("Preset_converse");
            Assert.AreEqual(2, view.Board.Names.Count(n => n.StartsWith("Diff_")), "逆は 2 行で違う");
            var f = view.Board.TextOf("F");
            Press("Group_f");
            Press("Cyc_f0");
            Assert.AreNotEqual(f, view.Board.TextOf("F"));
            Press("Step_predict");
            Assert.AreEqual("?", view.Board.TextOf("Fv_0_text"), "予測の間は答えを隠す");
            Press("Step_experiment");
            Press("Preset_table");
            Press("Group_table");
            var was = view.Board.TextOf("Fv_0_text");
            Press("Bit_t_0");
            Assert.AreNotEqual(was, view.Board.TextOf("Fv_0_text"));
            Assert.IsNull(Buttons("Group_").FirstOrDefault(n => n == "Group_f"), "使わないまとまりは出さない");
        }

        [UnityTest]
        public IEnumerator 写像_剰余_数え上げの図は_計算の結果と同じ()
        {
            var f = Open(FunctionLesson.IdText);
            yield return null;
            Press("Step_experiment");
            Press("Preset_notmap");
            Assert.IsTrue(f.Board.Names.Any(n => n.StartsWith("A_") && !n.EndsWith("_text") && f.Board.ColorOf(n) == DiagramStage.Bad), "写像でない理由の要素が赤い");
            game.CloseLesson();
            yield return null;
            var m = Open(ModularLesson.IdText);
            yield return null;
            Press("Step_experiment");
            Press("Preset_many");
            Assert.AreEqual(2, m.Board.Names.Count(n => n.StartsWith("Solution_")));
            game.CloseLesson();
            yield return null;
            var c = Open(CountingLesson.IdText);
            yield return null;
            Press("Step_experiment");
            Press("Preset_multiset");
            var ways = ((CountingResult)game.Session.Snapshot.Result).List.Count;
            Assert.AreEqual(ways, c.Board.Names.Count(n => n.StartsWith("Leaf_")), "樹形図の葉の数 = 通り数");
        }

        [UnityTest]
        public IEnumerator 電気の図は_計算の結果と同じで_予測の間は答えを隠す()
        {
            var n = Open(NetworkLesson.IdText);
            yield return null;
            Press("Step_experiment");
            Press("Preset_basic");
            StringAssert.EndsWith(" 4 V", n.Board.TextOf("Both_VA"));
            StringAssert.EndsWith(" 2 V", n.Board.TextOf("First_VA"));
            Assert.IsTrue(n.Board.Has("First_V2_short") && n.Board.Has("Second_V1_short") && !n.Board.Has("Both_V1_short"), "働かせない電源は短絡");
            Press("Step_predict");
            StringAssert.EndsWith(" ?", n.Board.TextOf("Both_VA"));
            Press("Step_experiment");
            Press("Preset_equivalent");
            Assert.AreEqual("8 V", n.Board.TextOf("Thevenin_source_text"));
            Assert.AreEqual("4 A", n.Board.TextOf("Norton_source_text"));
            Press("Preset_matched");
            Assert.AreEqual("100.0%", n.Board.TextOf("Max_text"));
            game.CloseLesson();
            yield return null;

            var t = Open(TransientLesson.IdText);
            yield return null;
            Press("Step_experiment");
            Press("Preset_charge");
            StringAssert.Contains("6.32 V", t.Board.TextOf("Level_text"));
            StringAssert.Contains("368 μA", t.Board.TextOf("I_text"));
            Press("Preset_discharge");
            StringAssert.Contains("3.68 V", t.Board.TextOf("Level_text"));
            Press("Step_predict");
            StringAssert.EndsWith("?", t.Board.TextOf("Level_text"));
            Assert.IsFalse(t.Board.Has("Level"));
            game.CloseLesson();
            yield return null;

            var z = Open(ImpedanceLesson.IdText);
            yield return null;
            Press("Step_experiment");
            Press("Preset_resonance");
            StringAssert.StartsWith("Z = 10.0", z.Board.TextOf("Z"));
            Assert.IsTrue(z.Board.Has("VL") && z.Board.Has("VC"));
            Press("Preset_inductive");
            Assert.IsFalse(z.Board.Has("VC"), "コンデンサが無い");
            Press("Step_predict");
            Assert.IsFalse(z.Board.Has("V"), "予測の間はフェーザを出さない");
            game.CloseLesson();
            yield return null;

            var f = Open(ResponseLesson.IdText);
            yield return null;
            Press("Step_experiment");
            Press("Preset_stop");
            StringAssert.Contains("0.099", f.Board.TextOf("Bar_out_text"));
            StringAssert.Contains("遅れる", f.Board.TextOf("Shift"));
            Press("Preset_highstop");
            StringAssert.Contains("進む", f.Board.TextOf("Shift"));
            Press("Step_predict");
            Assert.IsFalse(f.Board.Has("Wave_out"));
        }

        [UnityTest]
        public IEnumerator 確率とグラフの図は_計算の結果と同じ()
        {
            var p = Open(ProbabilityLesson.IdText);
            yield return null;
            Press("Step_experiment");
            Press("Preset_rare");
            StringAssert.Contains("990", p.Board.TextOf("Hit"));
            StringAssert.Contains("4,950", p.Board.TextOf("Alarm"));
            StringAssert.Contains("16.67%", p.Board.TextOf("Inside_1_text"));
            Press("Step_predict");
            StringAssert.DoesNotContain("990", p.Board.TextOf("Hit"), "予測の間は人数を隠す");
            Press("Step_experiment");
            Press("Preset_binomial");
            Assert.AreEqual(6, p.Board.Names.Count(n => n.StartsWith("Bar_") && n != "Bar_text"), "0〜5 回の棒");
            game.CloseLesson();
            yield return null;
            var g = Open(GraphLesson.IdText);
            yield return null;
            Press("Step_experiment");
            Press("Preset_envelope");
            Assert.AreEqual(8, g.Board.Names.Count(n => n.StartsWith("Order_") && !n.EndsWith("_text")), "通る順番が辺の数だけある");
            Press("Preset_cube");
            Assert.AreEqual(8, g.Board.Names.Count(n => n.StartsWith("Edge_") && g.Board.ColorOf(n) == DiagramStage.Mark), "ハミルトン閉路の辺");
            Press("Preset_k5");
            Assert.AreEqual(DiagramStage.Bad, g.Board.ColorOf("Title"));
            Press("Group_edges");
            Press("Bit_e0_0");
            Assert.AreEqual(9, g.Board.Names.Count(n => n.StartsWith("Edge_")));
            Assert.AreEqual(DiagramStage.Good, g.Board.ColorOf("Title"), "辺を 1 本消すと平面グラフ");
        }

        [UnityTest]
        public IEnumerator 符号とオートマトンの図は_計算の結果と同じ()
        {
            var c = Open(CodeLesson.IdText);
            yield return null;
            Press("Step_experiment");
            Press("Preset_halves");
            Assert.AreEqual("0", c.Board.TextOf("Row_0_4_text"), "A の符号は 1 桁");
            Press("Preset_hamming");
            Press("Bit_flip_4");
            Assert.AreEqual(DiagramStage.Bad, c.Board.ColorOf("Received_5"));
            Assert.AreEqual(DiagramStage.Good, c.Board.ColorOf("Fixed_5"));
            Press("Step_predict");
            Assert.IsFalse(c.Board.Names.Any(n => n.StartsWith("Fixed_")), "予測の間は直した語を出さない");
            game.CloseLesson();
            yield return null;
            var a = Open(AutomatonLesson.IdText);
            yield return null;
            Press("Step_experiment");
            Press("Preset_nfa");
            var r = (AutomatonResult)game.Session.Snapshot.Result;
            Assert.AreEqual(r.Accepted ? DiagramStage.Good : DiagramStage.Bad, a.Board.ColorOf("Verdict"));
            for (var q = 0; q < 3; q++) Assert.AreEqual((r.Trace[r.Read] >> q & 1) != 0, a.Board.ColorOf("State_" + q) == DiagramStage.Mark, "q" + q);
            Press("Preset_subset");
            Assert.AreEqual(4, a.Board.Names.Count(n => n.StartsWith("Set_") && n.EndsWith("_0")));
            Press("Preset_ambiguous");
            Assert.AreEqual(5, a.Board.Names.Count(n => n.StartsWith("Leaf_")), "葉を並べると a+a*a");
        }

        [UnityTest]
        public IEnumerator 正面から図の大きさに合わせて見る()
        {
            Open(PropositionLesson.IdText);
            yield return null;
            Assert.AreEqual(0f, game.CameraRig.ObservePitch, 0.01f);
            Assert.AreEqual(5.2f, game.CameraRig.ObserveDistance, 0.01f);
        }
    }
}
