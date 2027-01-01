using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using ILW.ExperimentUI;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.Lessons.Physics.Electrostatics;
using ILW.LessonViews.Physics.Electrostatics;
using ILW.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>
    /// クーロンの法則ガイド教材の受け入れテスト（実UI操作・焦点同期・逆2乗グラフ・誤答反例・黒板切替・自由実験・小画面対応）。
    /// 環境変数 ILW_COULOMB_SHOTS を指定すると検証時の画面 PNG を保存する。
    /// </summary>
    public sealed class GuidedCoulombAcceptanceTests
    {
        private GuidedLessonCoordinator guide;
        private GuidedCoulombAdapter adapter;
        private MemoryGuidedProgressStore store;
        private UnityEngine.Camera shotCam;
        private bool oldSmall;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            oldSmall = UiKit.SmallScreen;
            UiKit.SmallScreen = false;
            store = new MemoryGuidedProgressStore();
            GuidedPilotHost.StoreFactory = () => store;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (guide != null) UnityEngine.Object.Destroy(guide.gameObject);
            if (shotCam != null) UnityEngine.Object.Destroy(shotCam.gameObject);
            GuidedPilotHost.StoreFactory = null;
            UiKit.SmallScreen = oldSmall;
            yield return null;
        }

        private void Open(bool smallScreen = false, bool newRun = true)
        {
            UiKit.SmallScreen = smallScreen;
            var asset = Resources.Load<TextAsset>("Lessons/" + CoulombLesson.IdText);
            Assert.IsNotNull(asset);
            var def = LessonDefinitionParser.Parse(asset.text, CoulombLesson.IdText);
            adapter = new GuidedCoulombAdapter(GuidedCoulombContent.Parse(def));
            guide = GuidedPilotHost.Open(def.GuidedLearning, def.Texts,
                adapter, new UnsavedExerciseProgress(), newRun);
            Assert.IsNull(guide.Error, guide.Error);
        }

        private T Find<T>(string name) where T : Component =>
            guide.GetComponentsInChildren<T>().FirstOrDefault(x => x.name == name);

        private void Press(string name)
        {
            var b = Find<Button>(name);
            Assert.IsNotNull(b, "ボタンが無い：" + name);
            Assert.IsTrue(b.interactable, "ボタンが押せない：" + name);
            b.onClick.Invoke();
            Assert.IsNull(guide.Error, guide.Error);
        }

        private void CaptureIfRequested(string name, int w = 1600, int h = 900)
        {
            var dir = Environment.GetEnvironmentVariable("ILW_COULOMB_SHOTS");
            if (string.IsNullOrWhiteSpace(dir)) return;
            Directory.CreateDirectory(dir);
            if (shotCam == null)
            {
                var go = new GameObject("AcceptanceShotCam");
                shotCam = go.AddComponent<UnityEngine.Camera>();
                shotCam.clearFlags = CameraClearFlags.SolidColor;
                shotCam.backgroundColor = new Color(0.06f, 0.08f, 0.12f, 1f);
                shotCam.orthographic = true;
            }
            var canvas = guide.GetComponent<Canvas>();
            var oldMode = canvas.renderMode;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = shotCam;
            canvas.planeDistance = 1f;
            var rt = new RenderTexture(w, h, 24);
            shotCam.targetTexture = rt;
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvas.transform);
            Canvas.ForceUpdateCanvases();
            shotCam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            shotCam.targetTexture = null;
            canvas.renderMode = oldMode;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
            UnityEngine.Object.Destroy(rt);
        }

        private void CompleteActAndAdvance()
        {
            Press("ApplyOperation");
            for (int k = 0; k < 20 && (guide.State.Frame.PendingConditions & LearningCondition.AnimationCompleted) != 0; k++)
                guide.Tick(0.5f);
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");
        }

        [UnityTest]
        public IEnumerator 実UI操作で全導入ステップと逆2乗グラフと誤答反例と黒板切替を完走できる()
        {
            Open();
            yield return null;

            // Step 1: coulomb.sign (predict -> act -> reveal)
            Assert.AreEqual("coulomb.sign", guide.State.Frame.StepId);
            Assert.IsNotNull(Find<CoulombDiagramGraphic>("DiagramGraphic"));
            Assert.IsNull(Find<Text>("Force"), "予測前は答えの力を隠す");
            Assert.IsTrue(guide.GetComponentsInChildren<RectTransform>().Any(t => t.name == "GuideFocus_q1"));
            CaptureIfRequested("after_01_sign_predict");

            Press("Direction0"); // 引力（正解）
            Press("GuideNext");
            CompleteActAndAdvance();
            Assert.AreEqual(LearningPhase.Reveal, guide.State.Frame.Phase);
            Assert.IsNotNull(Find<Text>("Force"));
            Assert.IsNotNull(Find<Button>("GuideDetail"), "詳細解説の展開ボタンがある");
            Press("GuideNext");

            // Step 2: coulomb.zero
            Assert.AreEqual("coulomb.zero", guide.State.Frame.StepId);
            Press("Direction2"); // 力は0
            Press("GuideNext");
            CompleteActAndAdvance();
            StringAssert.Contains("0 N", Find<Text>("Force").text);
            Press("GuideNext");

            // Step 3: coulomb.charge (ratio button 2倍)
            Assert.AreEqual("coulomb.charge", guide.State.Frame.StepId);
            Press("RatioChoice_2倍");
            Press("GuideNext");
            CompleteActAndAdvance();
            Assert.IsNotNull(Find<Text>("Ratio"));
            StringAssert.Contains("2倍", Find<Text>("Ratio").text);
            Press("GuideNext");

            // Step 4: coulomb.distance (1/4倍 + 逆2乗グラフ + 黒板切替)
            Assert.AreEqual("coulomb.distance", guide.State.Frame.StepId);
            Press("RatioChoice_1_4倍");
            Press("GuideNext");
            CompleteActAndAdvance();
            Assert.AreEqual(LearningPhase.Reveal, guide.State.Frame.Phase);
            var plot = Find<PlotView>("InverseSquarePlot");
            Assert.IsNotNull(plot, "逆2乗則グラフが表示される");
            Assert.IsNotNull(plot.Data);
            Assert.AreEqual(2, plot.Data.Markers.Count);
            Assert.IsTrue(guide.GetComponentsInChildren<RectTransform>().Any(t => t.name == "GuideFocus_formula.distance"));
            Assert.IsTrue(guide.GetComponentsInChildren<RectTransform>().Any(t => t.name == "GuideFocus_graph.inverse-square"));
            yield return null;
            CaptureIfRequested("after_02_distance_reveal");

            Press("GuideBlackboard");
            yield return null;
            Assert.IsNotNull(Find<PlotView>("InverseSquarePlot"));
            Assert.IsNotNull(Find<Text>("SiHeading"), "黒板形式ではSI換算手順も併記される");
            CaptureIfRequested("after_03_blackboard_distance");
            Press("GuideSimulator");
            Press("GuideNext");

            // Step 5: coulomb.reaction (act -> reveal -> check + 誤答反例 + ドラフト保持 + 再挑戦正解)
            Assert.AreEqual("coulomb.reaction", guide.State.Frame.StepId);
            CompleteActAndAdvance();
            Assert.IsNotNull(Find<Text>("ReactionDetail"));
            Press("GuideNext");
            Assert.AreEqual(LearningPhase.Check, guide.State.Frame.Phase);
            Assert.IsNull(Find<Text>("Force"), "確認問題の回答中は答えとなる力を隠す");
            yield return null;
            CaptureIfRequested("after_04_reaction_check");

            // 未選択では採点しない
            Press("SubmitAnswer");
            Assert.AreEqual(0, guide.State.Assessment.AttemptCount);

            // 誤答（異なる大きさ）→ unequal-magnitude 反例復習へ
            Press("ReactLeft_Pos");
            Press("ReactRight_Neg");
            Press("ReactMag_Diff");
            Press("SubmitAnswer");
            Assert.AreEqual(LearningPhase.Remedy, guide.State.Frame.Phase);
            Assert.AreEqual("coulomb.mistake.unequal-magnitude", guide.State.Frame.RecoveryRef);
            Assert.IsNotNull(Find<Text>("ReactionDetail"));
            yield return null;
            CaptureIfRequested("after_07_mistake_remedy");
            Press("GuideRetry");

            // 黒板へ切り替えても選択ドラフトが保持される
            Press("ReactLeft_Pos");
            Press("ReactRight_Neg");
            Press("ReactMag_Same");
            Press("GuideBlackboard");
            Press("GuideSimulator");
            Press("SubmitAnswer");
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");

            // Step 6: coulomb.si (act -> reveal -> check + 4欄入力 + 単位未換算反例 + 正解)
            Assert.AreEqual("coulomb.si", guide.State.Frame.StepId);
            CompleteActAndAdvance();
            Assert.IsNotNull(Find<Text>("SiStep1"));
            Press("GuideNext");
            Assert.AreEqual(LearningPhase.Check, guide.State.Frame.Phase);
            Assert.IsNull(Find<Text>("Force"), "SI確認の回答中は答えの力を隠す");
            Assert.IsNull(Find<Text>("SiStep1"), "SI確認の回答中は換算済み答えを隠す");
            yield return null;
            CaptureIfRequested("after_05_si_check");

            // 単位未換算（nC/cm のまま）→ unit-not-converted 反例復習へ
            Find<InputField>("SiInput_q1").text = "3";
            Find<InputField>("SiInput_q2").text = "-2";
            Find<InputField>("SiInput_r").text = "5";
            Find<InputField>("SiInput_f").text = "2.16e-5";
            Press("SubmitAnswer");
            Assert.AreEqual(LearningPhase.Remedy, guide.State.Frame.Phase);
            Assert.AreEqual("coulomb.mistake.unit-not-converted", guide.State.Frame.RecoveryRef);
            Assert.IsNotNull(Find<Text>("SiStep1"));
            Press("GuideRetry");

            // 4欄入力のドラフトが黒板切替後も保持され、正しいSI値で合格
            Find<InputField>("SiInput_q1").text = "3e-9";
            Find<InputField>("SiInput_q2").text = "-2e-9";
            Find<InputField>("SiInput_r").text = "0.05";
            Find<InputField>("SiInput_f").text = "2.16e-5";
            Press("GuideBlackboard");
            Assert.AreEqual("3e-9", Find<InputField>("SiInput_q1").text);
            Assert.AreEqual("0.05", Find<InputField>("SiInput_r").text);
            Press("GuideSimulator");
            Press("SubmitAnswer");
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");

            // 最終確認 1 (coulomb.final.direction) の No-Hint マスク検証
            Assert.AreEqual("coulomb.final.direction", guide.State.Frame.StepId);
            Assert.IsTrue(guide.State.Frame.HideAnswerAids);
            Assert.IsNull(Find<Text>("Force"));
            Assert.IsNull(Find<Text>("Ratio"));
            Assert.IsNull(Find<Button>("Hint"));
            Assert.IsNotNull(Find<Text>("AfterSetting"));
            Assert.IsFalse(guide.GetComponentsInChildren<RectTransform>().Any(t => t.name.StartsWith("GuideFocus_")));
            yield return null;
            CaptureIfRequested("after_08_final_no_hint");

            // 最終確認 1 (coulomb.final.direction) 回答 → Step 8 へ
            var s7 = adapter.CurrentScenario;
            Press(s7.After.Kind == Interaction.Attract ? "Direction0" : s7.After.Kind == Interaction.Repel ? "Direction1" : "Direction2");
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");

            // Step 8: 最終確認 2 (coulomb.final.ratio) No-Hint マスク＋実UI回答
            Assert.AreEqual("coulomb.final.ratio", guide.State.Frame.StepId);
            Assert.IsTrue(guide.State.Frame.HideAnswerAids);
            Assert.IsNull(Find<Text>("Force"));
            Assert.IsNull(Find<Text>("Ratio"));
            Assert.IsNull(Find<Button>("Hint"));
            var s8 = adapter.CurrentScenario;
            Find<InputField>("AnswerInput").text = s8.Comparison.Ratio.Value.ToString("R", CultureInfo.InvariantCulture);
            Press("SubmitAnswer");
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");

            // Step 9: 最終確認 3 (coulomb.final.reaction) No-Hint マスク＋3段ボタン回答
            Assert.AreEqual("coulomb.final.reaction", guide.State.Frame.StepId);
            Assert.IsTrue(guide.State.Frame.HideAnswerAids);
            Assert.IsNull(Find<Text>("Force"));
            Assert.IsNull(Find<Button>("Hint"));
            var s9 = adapter.CurrentScenario;
            int l9 = System.Math.Sign(s9.After.ForceOn1.X), r9 = System.Math.Sign(s9.After.ForceOn2.X);
            Press(l9 < 0 ? "ReactLeft_Neg" : l9 > 0 ? "ReactLeft_Pos" : "ReactLeft_Zero");
            Press(r9 < 0 ? "ReactRight_Neg" : r9 > 0 ? "ReactRight_Pos" : "ReactRight_Zero");
            Press("ReactMag_Same");
            Press("SubmitAnswer");
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");

            // Step 10: 最終確認 4 (coulomb.final.si) No-Hint マスク＋4欄SI入力で全10ステップ完走
            Assert.AreEqual("coulomb.final.si", guide.State.Frame.StepId);
            Assert.IsTrue(guide.State.Frame.HideAnswerAids);
            Assert.IsNull(Find<Text>("Force"));
            Assert.IsNull(Find<Text>("SiStep1"));
            Assert.IsNull(Find<Button>("Hint"));
            var s10 = adapter.CurrentScenario;
            Find<InputField>("SiInput_q1").text = s10.After.Q1.ToString("R", CultureInfo.InvariantCulture);
            Find<InputField>("SiInput_q2").text = s10.After.Q2.ToString("R", CultureInfo.InvariantCulture);
            Find<InputField>("SiInput_r").text = s10.After.Distance.ToString("R", CultureInfo.InvariantCulture);
            Find<InputField>("SiInput_f").text = s10.After.Magnitude.ToString("R", CultureInfo.InvariantCulture);
            Press("SubmitAnswer");
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Assert.IsTrue(guide.State.Assessment.EventuallyCorrect, "最終確認の全4問に合格して10ステップ完走できる");
            Press("GuideNext");
            Assert.AreEqual(LearningRunStatus.Finished, guide.State.Status);
        }

        [UnityTest]
        public IEnumerator 自由実験のリアルタイム操作と範囲外拒否と安全復元が機能する()
        {
            Open();
            yield return null;
            var original = guide.State.LiveSource;

            Press("GuideFreeMode");
            Assert.AreEqual(LearningMode.FreeExperiment, guide.State.Mode);
            Assert.IsNotNull(Find<Button>("FreeQ1_Plus1"));
            Assert.IsNotNull(Find<Button>("FreeR_Plus5"));

            // 距離を広げてリアルタイムに図・グラフ・倍率バーを更新
            Press("FreePreset_Attract");
            Press("FreeR_Plus5");
            Assert.IsNotNull(Find<Text>("Force"));
            Assert.IsNotNull(Find<PlotView>("InverseSquarePlot"));
            yield return null;
            CaptureIfRequested("after_06_free_experiment");

            // 範囲外（r=0 以下）を拒否して状態を守り、案内を出す
            Press("FreePreset_Attract"); // r = 5 cm
            Press("FreeR_Minus5");       // r = 0 cm -> 拒否
            var err = Find<Text>("FreeError");
            Assert.IsNotNull(err);
            StringAssert.Contains("範囲外", err.text);

            // 元の状態へ安全に復元して授業へ戻れる
            Press("GuideRestore");
            Assert.AreEqual(LearningMode.Guided, guide.State.Mode);
            Assert.Greater(guide.State.LiveSource.Revision, original.Revision);
        }

        [UnityTest]
        public IEnumerator 小画面モードでも全ボタンとグラフと入力欄がエラーなく描画される()
        {
            Open(smallScreen: true);
            yield return null;
            Assert.IsNull(guide.Error, guide.Error);
            Press("Direction0");
            Press("GuideNext");
            CompleteActAndAdvance();
            Press("GuideNext");
            Press("Direction2");
            Press("GuideNext");
            CompleteActAndAdvance();
            Press("GuideNext");
            Press("RatioChoice_2倍");
            Press("GuideNext");
            CompleteActAndAdvance();
            Press("GuideNext");
            Press("RatioChoice_1_4倍");
            Press("GuideNext");
            CompleteActAndAdvance();
            Assert.IsNotNull(Find<PlotView>("InverseSquarePlot"));
            yield return null;
            CaptureIfRequested("after_09_mobile_distance", 844, 390);
        }

        [UnityTest]
        public IEnumerator 予測を出した直後も_力の向きと大きさを見せない()
        {
            Open();
            yield return null;
            Press("Direction0");
            Assert.AreEqual(LearningPhase.Predict, guide.State.Frame.Phase);
            Assert.IsNull(Find<Text>("ForceArrowLabel1"), "実験の前に力の矢印が見える");
            StringAssert.Contains("予測を記録しました", Find<Text>("InteractionBadgeText").text);
            Press("GuideNext");
            CompleteActAndAdvance();
            Assert.IsNotNull(Find<Text>("ForceArrowLabel1"), "実験の後は力を見せる");
        }

        [UnityTest]
        public IEnumerator 力と距離のラベルが_電荷と定規に重ならない([Values(false, true)] bool small)
        {
            Open(smallScreen: small);
            yield return null;
            Press("Direction0");
            Press("GuideNext");
            CompleteActAndAdvance();
            Canvas.ForceUpdateCanvases();
            yield return null;

            Rect In(RectTransform target)
            {
                var plane = Find<RectTransform>("ChargePlane");
                var b = RectTransformUtility.CalculateRelativeRectTransformBounds(plane, target);
                return new Rect(b.min, b.size);
            }
            // 枠ではなく、実際に文字が出る幅で比べる
            Rect Written(string name)
            {
                var text = Find<Text>(name);
                Assert.IsNotNull(text, "ラベルが無い：" + name);
                var box = In(text.rectTransform);
                float w = text.preferredWidth;
                float x = text.alignment == TextAnchor.MiddleRight ? box.xMax - w
                    : text.alignment == TextAnchor.MiddleLeft ? box.xMin : box.center.x - w / 2f;
                return new Rect(x, box.y, w, box.height);
            }

            var q1 = In(Find<RectTransform>("ChargeQ1"));
            var q2 = In(Find<RectTransform>("ChargeQ2"));
            Assert.IsFalse(Written("ForceArrowLabel1").Overlaps(q1), "F1 が電荷 q1 に重なる");
            Assert.IsFalse(Written("ForceArrowLabel2").Overlaps(q2), "F2 が電荷 q2 に重なる");
            var pill = In(Find<RectTransform>("DistancePill"));
            Assert.Greater(pill.xMin, q1.center.x, "距離の札が定規の左端を隠す");
            Assert.Less(pill.xMax, q2.center.x, "距離の札が定規の右端を隠す");
            Assert.LessOrEqual(Find<Text>("DistanceText").preferredWidth, pill.width, "距離の文字が札からはみ出す");
        }
    }
}
