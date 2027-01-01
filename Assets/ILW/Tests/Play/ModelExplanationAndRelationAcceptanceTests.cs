using System;
using System.Collections;
using System.IO;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.LearningUI.ModelExplanation;
using ILW.Lessons.Math.Sets;
using ILW.LessonViews.Math.Sets;
using ILW.Models.Math.Sets;
using ILW.Save;
using ILW.Visualization.Graph;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>
    /// モデル解説モード（分離画面・中央アニメモデル・2行以内同期字幕・再生/停止/巻戻し/場面選択/速度変更・
    /// 解説後シミュレーター起動・小画面配置）および集合と二項関係改善（矢印説明・前後差分・推移閉包原因経路・
    /// 四性質具体対・ハッセ図部分集合の上界/下界/上限/下限/最大/最小/比較不能・最終問題強調非表示）の受け入れテスト。
    /// 環境変数 ILW_MODEL_EXP_SHOTS を指定すると画面 PNG を保存する。
    /// </summary>
    public sealed class ModelExplanationAndRelationAcceptanceTests
    {
        private LessonPanel panel;
        private LessonSession session;
        private GameObject stage;
        private GuidedLessonCoordinator guide;
        private UnityEngine.Camera shotCam;
        private bool oldSmall;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            oldSmall = UiKit.SmallScreen;
            UiKit.SmallScreen = false;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (guide != null) UnityEngine.Object.Destroy(guide.gameObject);
            if (panel != null)
            {
                panel.Close();
                UnityEngine.Object.Destroy(panel.gameObject);
            }
            session?.End();
            if (stage != null) UnityEngine.Object.Destroy(stage);
            if (shotCam != null) UnityEngine.Object.Destroy(shotCam.gameObject);
            GuidedPilotHost.StoreFactory = null;
            UiKit.SmallScreen = oldSmall;
            yield return null;
        }

        private void OpenRelationPanel(bool smallScreen = false)
        {
            UiKit.SmallScreen = smallScreen;
            var asset = Resources.Load<TextAsset>("Lessons/" + BinaryRelationLesson.IdText);
            Assert.IsNotNull(asset);
            var def = LessonDefinitionParser.Parse(asset.text, BinaryRelationLesson.IdText);
            session = new LessonSession(new BinaryRelationLesson(), def, new LessonContext());
            stage = new GameObject("RelAcceptanceStage");
            panel = LessonPanel.Create();
            panel.Open(session, stage.transform, new UnsavedExerciseProgress());
        }

        private static T FindIn<T>(Component root, string name) where T : Component =>
            root.GetComponentsInChildren<T>().FirstOrDefault(x => x.name == name);

        private static void PressIn(Component root, string name)
        {
            var b = FindIn<Button>(root, name);
            Assert.IsNotNull(b, "ボタンが無い：" + name);
            Assert.IsTrue(b.interactable, "ボタンが押せない：" + name);
            b.onClick.Invoke();
        }

        private void CaptureCanvas(Canvas canvas, string name, int w = 1600, int h = 900)
        {
            var dir = Environment.GetEnvironmentVariable("ILW_MODEL_EXP_SHOTS");
            if (string.IsNullOrWhiteSpace(dir) || canvas == null) return;
            Directory.CreateDirectory(dir);
            if (shotCam == null)
            {
                var go = new GameObject("ExpShotCam");
                shotCam = go.AddComponent<UnityEngine.Camera>();
                shotCam.clearFlags = CameraClearFlags.SolidColor;
                shotCam.backgroundColor = new Color(0.05f, 0.08f, 0.13f, 1f);
                shotCam.orthographic = true;
            }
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

        [UnityTest]
        public IEnumerator モデル解説モードの全操作と2行字幕制約と終了後シミュレーター起動が機能する()
        {
            OpenRelationPanel(smallScreen: false);
            yield return null;

            // 通常シミュレーターとは分離したモデル解説画面を開く
            PressIn(panel, "OpenModelExplanation");
            yield return null;
            var exp = panel.ActiveExplanation;
            Assert.IsNotNull(exp, "モデル解説画面が開く");
            Assert.IsFalse(stage.activeSelf, "解説中は通常3Dステージを分離して隠す");
            Assert.IsNotNull(FindIn<RelationDiagramGraphic>(exp, "ExpRelationGraphic"));

            // 全6場面を切り替え、2行以内の字幕と中央モデルを検証
            for (int i = 0; i < 6; i++)
            {
                PressIn(exp, "ExpScene_" + i);
                exp.Tick(0.6f);
                yield return null;
                Assert.AreEqual(i, exp.Playback.SceneIndex);
                Assert.LessOrEqual(exp.DisplayedSubtitleLines, 2, "字幕は2行以内：scene=" + i);
                Assert.IsFalse(exp.SubtitleLine1Text.Contains("\n"));
                Assert.IsFalse(exp.SubtitleLine2Text.Contains("\n"));
                Assert.IsNotNull(FindIn<RelationDiagramGraphic>(exp, "ExpRelationGraphic"));
                if (i == 0) CaptureCanvas(exp.GetComponent<Canvas>(), "exp_01_arrow");
                if (i == 2) { exp.Tick(1.4f); yield return null; CaptureCanvas(exp.GetComponent<Canvas>(), "exp_03_closure_path"); }
                if (i == 4) { exp.Tick(1.5f); yield return null; CaptureCanvas(exp.GetComponent<Canvas>(), "exp_05_hasse_bounds"); }
                if (i == 5) CaptureCanvas(exp.GetComponent<Canvas>(), "exp_06_incomparable");
            }

            // 速度変更・一時停止・再生・巻き戻し
            PressIn(exp, "ExpSpeedFast");
            Assert.AreEqual(2f, exp.Playback.Speed, 0.01f);
            PressIn(exp, "ExpSpeedSlow");
            Assert.AreEqual(0.5f, exp.Playback.Speed, 0.01f);
            PressIn(exp, "ExpPlayPause"); // 一時停止
            Assert.IsFalse(exp.Playback.IsPlaying);
            float tPaused = exp.Playback.ElapsedInScene;
            exp.Tick(1f);
            Assert.AreEqual(tPaused, exp.Playback.ElapsedInScene, 1e-4f);
            PressIn(exp, "ExpPlayPause"); // 再開
            Assert.IsTrue(exp.Playback.IsPlaying);
            PressIn(exp, "ExpRewind");
            Assert.AreEqual(0f, exp.Playback.ElapsedInScene, 1e-4f);

            // 最終場面を完了させると完了バナーと関連シミュレーター起動ボタンが出る
            PressIn(exp, "ExpScene_5");
            PressIn(exp, "ExpSpeedFast");
            exp.Tick(10f);
            yield return null;
            Assert.IsTrue(exp.Playback.IsCompleted);
            var openSim = FindIn<Button>(exp, "ExpOpenSimulator");
            Assert.IsNotNull(openSim, "解説完了後に関連シミュレーターを開くボタンが表示される");
            CaptureCanvas(exp.GetComponent<Canvas>(), "exp_07_completed_cta");

            // 関連シミュレーターを開く → ハッセ図・割り切り関係・{2,3} 選択済みで開く
            openSim.onClick.Invoke();
            yield return null;
            Assert.IsNull(panel.ActiveExplanation);
            Assert.IsTrue(stage.activeSelf);
            var view = (BinaryRelationView)panel.View;
            Assert.AreEqual(RelationViewMode.Hasse, view.State.Mode);
            Assert.IsNotNull(view.CurrentHasseSubset);
            StringAssert.Contains("上限 (sup)：6", view.HasseBoundsText);
            StringAssert.Contains("下限 (inf)：1", view.HasseBoundsText);
            StringAssert.Contains("比較不能な組 (S 内)：(2,3)", view.HasseBoundsText);
            CaptureCanvas(panel.GetComponent<Canvas>(), "sim_01_hasse_subset_from_exp");
        }

        [UnityTest]
        public IEnumerator 小画面でもモデル解説の字幕と操作ボタンが重ならず操作できる()
        {
            OpenRelationPanel(smallScreen: true);
            yield return null;
            PressIn(panel, "OpenModelExplanation");
            yield return null;
            var exp = panel.ActiveExplanation;
            Assert.IsNotNull(exp);
            PressIn(exp, "ExpScene_4");
            exp.Tick(1.6f);
            yield return null;
            Assert.LessOrEqual(exp.DisplayedSubtitleLines, 2);
            Assert.IsNotNull(FindIn<Button>(exp, "ExpRewind"));
            Assert.IsNotNull(FindIn<Button>(exp, "ExpPlayPause"));
            Assert.IsNotNull(FindIn<Button>(exp, "ExpSpeedFast"));
            CaptureCanvas(exp.GetComponent<Canvas>(), "exp_08_mobile_hasse", 844, 390);
            exp.RequestClose();
            yield return null;
            Assert.IsNull(panel.ActiveExplanation);
        }

        [UnityTest]
        public IEnumerator 集合シミュレーターの矢印説明と前後差分と推移閉包原因経路とハッセ図部分集合と演習非露出を確認する()
        {
            OpenRelationPanel(smallScreen: false);
            yield return null;
            var view = (BinaryRelationView)panel.View;

            // 1. 矢印の意味が表示され、セル操作で操作前→操作後の差分が出る
            StringAssert.Contains("矢印の意味", view.ArrowLegendText);
            PressIn(panel, "Preset_empty");
            PressIn(panel, "Cell_0_1");
            StringAssert.Contains("追加 +(1,2)", view.DiffBannerText);
            PressIn(panel, "Cell_0_1");
            StringAssert.Contains("削除 -(1,2)", view.DiffBannerText);

            // 2. 推移閉包で原因となる 2 ホップ経路が強調・説明される
            PressIn(panel, "Cell_0_1");
            PressIn(panel, "Cell_1_2");
            view.SetMode(RelationViewMode.Closure);
            view.TogglePlay(); // Step 0 -> 1 (中継点 2 で (1,3) 追加)
            view.TickPlayback(BinaryRelationView.PlayInterval);
            StringAssert.Contains("1 → 2 → 3", view.CaptionText);
            Assert.IsTrue(view.CurrentGraph.Model.Edges.Any(e => e.Style == EdgeStyle.Checked), "原因となる2ホップ辺が強調される");
            Assert.IsTrue(view.CurrentGraph.Model.Edges.Any(e => e.Style == EdgeStyle.NewlyAdded), "追加された短絡辺が強調される");

            // 3. ハッセ図で部分集合 {2,3} を選択し、上界・下界・上限・下限・最大・最小・比較不能を表示
            PressIn(panel, "SizePlus");
            PressIn(panel, "SizePlus");
            PressIn(panel, "Preset_divides");
            view.SetMode(RelationViewMode.Hasse);
            PressIn(panel, "HasseSub_1"); // 2
            PressIn(panel, "HasseSub_2"); // 3
            yield return null;
            Assert.AreEqual(5, view.CurrentHasseSubset.Supremum);
            Assert.AreEqual(0, view.CurrentHasseSubset.Infimum);
            Assert.IsNull(view.CurrentHasseSubset.Maximum);
            Assert.IsNull(view.CurrentHasseSubset.Minimum);
            Assert.AreEqual(RelationGraphMapper.HasseSupColor, view.CurrentGraph.Model.Nodes[5].Color);
            Assert.AreEqual(RelationGraphMapper.HasseInfColor, view.CurrentGraph.Model.Nodes[0].Color);
            Assert.AreEqual(RelationGraphMapper.HasseIncomparableColor, view.CurrentGraph.Model.Nodes[4].Color);

            // 4. 練習問題モードでは観察専用の部分集合解析・差分強調を完全に隠す
            view.SetExerciseMode(true);
            yield return null;
            Assert.IsNull(FindIn<RectTransform>(panel, "HasseSubsetPanel"), "演習モードではハッセ部分集合解説を隠す");
            Assert.IsNull(FindIn<Text>(panel, "DiffBanner"), "演習モードでは差分バナーを隠す");
        }

        [UnityTest]
        public IEnumerator ガイド授業の最終問題では矢印説明や差分や反例強調を必ず隠す()
        {
            var store = new MemoryGuidedProgressStore();
            GuidedPilotHost.StoreFactory = () => store;
            var asset = Resources.Load<TextAsset>("Lessons/" + BinaryRelationLesson.IdText);
            var def = LessonDefinitionParser.Parse(asset.text, BinaryRelationLesson.IdText);
            guide = GuidedPilotHost.Open(def.GuidedLearning, def.Texts,
                new GuidedRelationAdapter(GuidedRelationContent.Parse(def.GuidedLearning)), new UnsavedExerciseProgress(), true);
            yield return null;

            // Step 2 Reveal で OperationDiffStrip と ArrowLegend が出ることを確認
            for (int i = 0; i < 40 && !(guide.State.Frame.StepId == "relation.pair" && guide.State.Frame.Phase == LearningPhase.Reveal); i++)
            {
                var s = guide.State;
                if ((s.Frame.PendingConditions & LearningCondition.AcceptedOperation) != 0) PressIn(guide, "ApplyOperation");
                else if ((s.Frame.PendingConditions & LearningCondition.AnimationCompleted) != 0) guide.Tick(0.5f);
                else if (s.Question != null && (s.Frame.PendingConditions & (LearningCondition.PredictionSubmitted | LearningCondition.AnswerSubmitted)) != 0)
                    guide.Receive(s.Frame.Phase == LearningPhase.Predict
                        ? LearningFlowSignal.Prediction(s.Frame.Token, s.Question.InstanceId, true)
                        : LearningFlowSignal.Answer(s.Frame.Token, s.Question.InstanceId, true));
                else PressIn(guide, "GuideNext");
            }
            Assert.IsNotNull(FindIn<Text>(guide, "ArrowLegend"));
            Assert.IsNotNull(FindIn<RectTransform>(guide, "OperationDiffStrip"));
            StringAssert.Contains("追加 +(1,2)", FindIn<Text>(guide, "OperationDiffText").text);

            // 最終問題まで進め、答え・解法を示す強調がすべて消えていることを厳格に検証
            for (int i = 0; i < 200 && !guide.State.Frame.HideAnswerAids; i++)
            {
                var s = guide.State;
                if ((s.Frame.PendingConditions & LearningCondition.AcceptedOperation) != 0) PressIn(guide, "ApplyOperation");
                else if ((s.Frame.PendingConditions & LearningCondition.AnimationCompleted) != 0) guide.Tick(0.5f);
                else if (s.Question != null && (s.Frame.PendingConditions & (LearningCondition.PredictionSubmitted | LearningCondition.AnswerSubmitted)) != 0)
                    guide.Receive(s.Frame.Phase == LearningPhase.Predict
                        ? LearningFlowSignal.Prediction(s.Frame.Token, s.Question.InstanceId, true)
                        : LearningFlowSignal.Answer(s.Frame.Token, s.Question.InstanceId, true));
                else PressIn(guide, "GuideNext");
            }
            Assert.IsTrue(guide.State.Frame.HideAnswerAids);
            Assert.IsNull(FindIn<Text>(guide, "ArrowLegend"), "最終確認では補助説明を隠す");
            Assert.IsNull(FindIn<RectTransform>(guide, "OperationDiffStrip"), "最終確認では差分強調を隠す");
            Assert.IsNull(FindIn<RectTransform>(guide, "PairChipBar"), "最終確認では色分け順序対チップを隠す");
            Assert.IsNull(FindIn<Text>(guide, "ResultSummary"), "最終確認では結果要約を隠す");
            Assert.IsNull(FindIn<RectTransform>(guide, "MissingEdge"), "最終確認では欠落辺強調を隠す");
            Assert.IsNull(FindIn<Button>(guide, "Hint"), "最終確認ではヒントボタンを隠す");
            Assert.IsFalse(guide.GetComponentsInChildren<RectTransform>().Any(t => t.name.StartsWith("GuideFocus_")),
                "最終確認では焦点枠をすべて隠す");
        }
    }
}
