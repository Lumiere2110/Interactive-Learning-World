using System;
using System.Collections;
using System.IO;
using System.Linq;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.Lessons.Math.Sets;
using ILW.LessonViews.Math.Sets;
using ILW.Models.Math.Sets;
using ILW.Save;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>
    /// 集合と二項関係ガイド教材の受け入れテスト（実UIクリック完走・順序対/行列/グラフ同期・2ホップ経路・
    /// Warshall中継点・同値類島表示・クリック式回答・ドラフト保持・小画面対応）。
    /// 環境変数 ILW_RELATION_SHOTS を指定すると画面 PNG を保存する。
    /// </summary>
    public sealed class GuidedRelationAcceptanceTests
    {
        private GuidedLessonCoordinator guide;
        private GuidedRelationAdapter adapter;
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

        private void Open(bool smallScreen = false)
        {
            UiKit.SmallScreen = smallScreen;
            var asset = Resources.Load<TextAsset>("Lessons/" + BinaryRelationLesson.IdText);
            Assert.IsNotNull(asset);
            var def = LessonDefinitionParser.Parse(asset.text, BinaryRelationLesson.IdText);
            adapter = new GuidedRelationAdapter(GuidedRelationContent.Parse(def.GuidedLearning));
            guide = GuidedPilotHost.Open(def.GuidedLearning, def.Texts, adapter, new UnsavedExerciseProgress(), true);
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
            var dir = Environment.GetEnvironmentVariable("ILW_RELATION_SHOTS");
            if (string.IsNullOrWhiteSpace(dir)) return;
            Directory.CreateDirectory(dir);
            if (shotCam == null)
            {
                var go = new GameObject("RelShotCam");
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
            for (int k = 0; k < 25 && (guide.State.Frame.PendingConditions & LearningCondition.AnimationCompleted) != 0; k++)
                guide.Tick(0.5f);
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");
        }

        private void AnswerBoolean(bool yes)
        {
            Press(yes ? "BoolChoice0" : "BoolChoice1");
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");
        }

        [UnityTest]
        public IEnumerator 実UI操作で集合と二項関係の全14ステップを視覚要素とクリック回答で完走できる()
        {
            Open();
            yield return null;

            // Step 1: relation.set (クイック数字タップで要素数 3 を回答)
            Assert.AreEqual("relation.set", guide.State.Frame.StepId);
            Assert.IsNotNull(Find<RelationDiagramGraphic>("RelationGraphic"));
            CompleteActAndAdvance();
            Press("GuideNext");
            Press("CountChip_3");
            Press("SubmitAnswer");
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");

            // Step 2: relation.pair (順序対チップ・行列・グラフ同期)
            Assert.AreEqual("relation.pair", guide.State.Frame.StepId);
            CompleteActAndAdvance();
            Assert.IsNotNull(Find<RectTransform>("PairChipBar"));
            yield return null;
            CaptureIfRequested("rel_01_pair_sync");
            Press("GuideNext");
            AnswerBoolean(false);

            // Step 3: relation.reflexive
            Assert.AreEqual("relation.reflexive", guide.State.Frame.StepId);
            AnswerBoolean(false);
            CompleteActAndAdvance();
            Assert.IsNotNull(Find<RectTransform>("RelationFormulaBar"));
            Press("GuideNext");
            AnswerBoolean(true);

            // Step 4: relation.symmetric (欠落辺・反例ハイライト)
            Assert.AreEqual("relation.symmetric", guide.State.Frame.StepId);
            AnswerBoolean(true);
            CompleteActAndAdvance();
            Assert.IsNotNull(Find<RectTransform>("MissingEdge"));
            yield return null;
            CaptureIfRequested("rel_02_symmetric_counterexample");
            Press("GuideNext");
            AnswerBoolean(false);

            // Step 5: relation.antisymmetric
            Assert.AreEqual("relation.antisymmetric", guide.State.Frame.StepId);
            AnswerBoolean(true);
            CompleteActAndAdvance();
            Press("GuideNext");
            AnswerBoolean(false);

            // Step 6: relation.identity (複数選択トグル：対称律＋反対称律＋黒板ドラフト保持)
            Assert.AreEqual("relation.identity", guide.State.Frame.StepId);
            CompleteActAndAdvance();
            Press("GuideNext");
            Press("PropSelect_Symmetric");
            Press("GuideBlackboard");
            Press("PropSelect_Antisymmetric");
            Press("GuideSimulator");
            Press("SubmitAnswer");
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");

            // Step 7: relation.not-symmetric (複数選択トグル：誤答→復習→再挑戦で正解)
            Assert.AreEqual("relation.not-symmetric", guide.State.Frame.StepId);
            CompleteActAndAdvance();
            Press("GuideNext");
            var symAnti = GuidedRelationAssessment.CheckProperties(adapter.CurrentState.Result)
                .Where(p => p.Holds && (p.Property == RelationProperty.Symmetric || p.Property == RelationProperty.Antisymmetric))
                .Select(p => p.Property).ToList();
            if (symAnti.Count == 0) Press("PropSelect_none");
            else foreach (var p in symAnti) Press("PropSelect_" + p);
            Press("SubmitAnswer");
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");

            // Step 8: relation.transitive (2ホップ経路バナーと不足辺の可視化)
            Assert.AreEqual("relation.transitive", guide.State.Frame.StepId);
            AnswerBoolean(false);
            CompleteActAndAdvance();
            Assert.IsNotNull(Find<RectTransform>("TwoHopBanner"));
            yield return null;
            CaptureIfRequested("rel_03_transitive_twohop");
            Press("GuideNext");
            AnswerBoolean(true);

            // Step 9: relation.closure (Warshall 中継点再生 + クリック式追加対選択)
            Assert.AreEqual("relation.closure", guide.State.Frame.StepId);
            Press("GuideSpeedFast"); // 2x 速度で Warshall アニメーション確認
            CompleteActAndAdvance();
            Assert.IsNotNull(Find<RectTransform>("TwoHopBanner"));
            StringAssert.Contains("Warshall", Find<Text>("ResultSummary").text);
            yield return null;
            CaptureIfRequested("rel_04_closure_warshall");
            Press("GuideNext");
            // Check: 元の chain 関係で追加が必要な (1,3) = cell 0_2 をクリック選択
            Press("ClosurePair_0_2");
            Press("SubmitAnswer");
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");

            // Step 10: relation.equivalence
            Assert.AreEqual("relation.equivalence", guide.State.Frame.StepId);
            AnswerBoolean(true);
            CompleteActAndAdvance();
            Press("GuideNext");
            AnswerBoolean(true);

            // Step 11: relation.classes (同値類の島表示 + クリック式グループ分け)
            Assert.AreEqual("relation.classes", guide.State.Frame.StepId);
            CompleteActAndAdvance();
            Assert.IsNotNull(Find<RectTransform>("EquivalenceCard"));
            yield return null;
            CaptureIfRequested("rel_05_equivalence_islands");
            Press("GuideBlackboard");
            yield return null;
            CaptureIfRequested("rel_06_blackboard_equivalence");
            Press("GuideSimulator");
            Press("GuideNext");
            // Check: equivalence シナリオの同値類をクリックで割り当て
            SubmitPartitionForCurrent();
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");

            // Step 12: relation.final.properties (No-Hint マスク + 複数選択クリック回答)
            Assert.AreEqual("relation.final.properties", guide.State.Frame.StepId);
            Assert.IsTrue(guide.State.Frame.HideAnswerAids);
            Assert.IsNull(Find<Text>("ResultSummary"));
            Assert.IsNull(Find<Button>("Hint"));
            yield return null;
            CaptureIfRequested("rel_07_final_no_hint");
            var fProps = GuidedRelationAssessment.CheckProperties(adapter.CurrentState.Result)
                .Where(p => p.Holds).Select(p => p.Property).ToList();
            if (fProps.Count == 0) Press("PropSelect_none");
            else foreach (var p in fProps) Press("PropSelect_" + p);
            Press("SubmitAnswer");
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");

            // Step 13: relation.final.closure (No-Hint マスク + クリック式追加対回答)
            Assert.AreEqual("relation.final.closure", guide.State.Frame.StepId);
            Assert.IsTrue(guide.State.Frame.HideAnswerAids);
            Assert.IsNull(Find<Button>("Hint"));
            var fAdds = GuidedRelationAssessment.TransitiveAdditions(adapter.CurrentState.Result);
            if (fAdds.Count == 0) Press("ClosurePair_none");
            else foreach (var pair in fAdds) Press("ClosurePair_" + pair.First + "_" + pair.Second);
            Press("SubmitAnswer");
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");

            // Step 14: relation.final.classes (No-Hint マスク + クリック式同値類回答 → 学習完了)
            Assert.AreEqual("relation.final.classes", guide.State.Frame.StepId);
            Assert.IsTrue(guide.State.Frame.HideAnswerAids);
            Assert.IsNull(Find<Button>("Hint"));
            SubmitPartitionForCurrent();
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Press("GuideNext");
            Assert.AreEqual(LearningRunStatus.Finished, guide.State.Status);
        }

        [UnityTest]
        public IEnumerator 書きかけの選択は_前へ戻って履歴を見ても消えない()
        {
            Open();
            Until("relation.identity", LearningPhase.Check);
            Press("PropSelect_Symmetric");
            Press("GuideBack");
            Press("GuideNext");
            StringAssert.Contains("[選択]", Find<Button>("PropSelect_Symmetric").GetComponentInChildren<Text>().text);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 同値類の問題は_要素の数だけ類を選べる()
        {
            Open();
            Until("relation.classes", LearningPhase.Check);
            Press("PartMode_eq");
            var n = adapter.CurrentState.Result.Set.Size;
            Assert.AreEqual(n, guide.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("PartElem_0_G")),
                "全要素が別々の類になる関係も答えられる");
            yield return null;
        }

        [UnityTest]
        public IEnumerator 追加が無い段階では_追加したと表示しない()
        {
            Open();
            Until("relation.closure", LearningPhase.Act);
            Press("ApplyOperation");
            var steps = adapter.CurrentState.Result.TransitiveSteps;
            var empty = 0;
            for (var k = 0; k < 40; k++)
            {
                var summary = Find<Text>("ResultSummary");
                var banner = Find<Text>("TwoHopText");
                if (summary != null && summary.text.Contains("今回追加：なし"))
                {
                    empty++;
                    if (banner != null) StringAssert.DoesNotContain("を追加", banner.text);
                    Assert.IsFalse(guide.GetComponentsInChildren<Text>().Any(t => t.text == "⇒ (i,j) 追加"));
                }
                else if (banner != null) StringAssert.Contains("を追加", banner.text);
                if (guide.State.Status == LearningRunStatus.Completed) break;
                guide.Tick(0.4f);
            }
            Assert.Greater(empty, 0, "追加が無い段階が " + steps.Count(s => s.Added.Count == 0) + " 個ある");
            yield return null;
        }

        [UnityTest]
        public IEnumerator 同値類の図で_頂点が重ならない([Values(false, true)] bool small)
        {
            Open(smallScreen: small);
            Until("relation.classes", LearningPhase.Reveal);
            var at = guide.GetComponentsInChildren<RectTransform>().Where(t => t.name.StartsWith("Vertex_")).ToArray();
            Assert.Greater(at.Length, 1);
            for (var i = 0; i < at.Length; i++)
                for (var j = i + 1; j < at.Length; j++)
                    Assert.Greater(Vector2.Distance(at[i].anchoredPosition, at[j].anchoredPosition), at[i].rect.width + 10f,
                        at[i].name + " と " + at[j].name + " の間に矢印が見える");
            yield return null;
        }

        [UnityTest]
        public IEnumerator 対称律と反対称律の反例を並べ_確認問題では隠す()
        {
            Open();
            Until("relation.not-symmetric", LearningPhase.Reveal);
            var summary = Find<Text>("ResultSummary").text;
            StringAssert.Contains("\n対称律の反例：", summary);
            StringAssert.Contains("反対称律", summary);
            Until("relation.not-symmetric", LearningPhase.Check);
            Assert.IsFalse(guide.GetComponentsInChildren<Text>().Any(t => t.text.Contains("対称律の反例：")), "確認問題で反例が見える");
            yield return null;
        }

        private void Until(string step, LearningPhase phase)
        {
            for (var i = 0; i < 400; i++)
            {
                var s = guide.State;
                if (s.Frame.StepId == step && s.Frame.Phase == phase && (phase != LearningPhase.Check || s.Question != null)) return;
                var wait = s.Frame.PendingConditions;
                if ((wait & LearningCondition.AcceptedOperation) != 0) Press("ApplyOperation");
                else if ((wait & LearningCondition.AnimationCompleted) != 0) guide.Tick(0.4f);
                else if ((wait & LearningCondition.PredictionSubmitted) != 0)
                    guide.Receive(LearningFlowSignal.Prediction(s.Frame.Token, s.Question.InstanceId, true));
                else if ((wait & LearningCondition.AnswerSubmitted) != 0)
                    guide.Receive(LearningFlowSignal.Answer(s.Frame.Token, s.Question.InstanceId, true));
                else Press("GuideNext");
            }
            Assert.Fail("着かない：" + step);
        }

        private void SubmitPartitionForCurrent()
        {
            var res = adapter.CurrentState.Result;
            if (!res.Equivalence.IsEquivalence)
            {
                Press("PartMode_non");
                Press("SubmitAnswer");
                return;
            }
            Press("PartMode_eq");
            var classes = res.Equivalence.Classes;
            for (int g = 0; g < classes.Count; g++)
                foreach (var elem in classes[g].Elements)
                    Press("PartElem_" + elem + "_G" + g);
            Press("SubmitAnswer");
        }

        [UnityTest]
        public IEnumerator 自由実験のステッパーと小画面表示がエラーなく機能する()
        {
            Open(smallScreen: true);
            yield return null;
            Press("GuideFreeMode");
            Assert.IsNotNull(Find<Button>("FreeSize_Plus1"));
            Press("FreeSize_Plus1");
            Assert.AreEqual(4, adapter.CurrentState.DisplayRelation.Size);
            Press("RelationPresets3"); // 連鎖 (2ホップ表示)
            Assert.IsNotNull(Find<RelationDiagramGraphic>("RelationGraphic"));
            yield return null;
            CaptureIfRequested("rel_08_mobile_free", 844, 390);
            Press("GuideRestore");
            Assert.AreEqual(LearningMode.Guided, guide.State.Mode);
        }
    }
}
