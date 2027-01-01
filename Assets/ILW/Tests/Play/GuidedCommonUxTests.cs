using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>Phase B 共通ガイド学習UIの受け入れテスト（進捗ヘッダー・操作ガイド・速度調節・誤答分類・Checkマスク・複数選択・数式強調・黒板差別化・小画面）。</summary>
    public sealed class GuidedCommonUxTests
    {
        private const string GuideJson = @"{
          ""format"":1,""startStepId"":""ux.step1"",""scenarios"":{""s1"":{""adapter"":""ux""},""s2"":{""adapter"":""ux""}},
          ""recoveries"":{
            ""mistake.missing"":{""scenarioRef"":""s2"",""explanationKey"":""remedy_missing"",""focusIds"":[""formula.termA""],""waitFor"":[]},
            ""review"":{""scenarioRef"":""s2"",""explanationKey"":""remedy_generic"",""focusIds"":[""model""],""waitFor"":[]}
          },
          ""equivalentPools"":{""pool"":{""generatorId"":""ux""}},
          ""assessments"":{
            ""a.predict"":{""evaluatorId"":""ux.predict"",""kindId"":""ux.p"",""questionGroupId"":""p"",
              ""inputFormat"":""choice"",""seedPolicy"":""fixed"",""visibility"":""guided"",
              ""recoveryRefs"":{""unknown"":""review""}},
            ""a.multi"":{""evaluatorId"":""ux.multi"",""kindId"":""ux.m"",""questionGroupId"":""m"",
              ""inputFormat"":""choice"",""seedPolicy"":""fixed"",""visibility"":""guided"",
              ""recoveryRefs"":{""missing-b"":""mistake.missing"",""unknown"":""review""}}
          },
          ""steps"":[
            {""id"":""ux.step1"",""scenarioRef"":""s1"",""phases"":[
              {""phase"":""predict"",""explanationKey"":""p_text"",""detailKey"":""p_detail"",""focusIds"":[""formula.termA""],
                ""waitFor"":[""prediction-submitted""],""assessmentRef"":""a.predict""},
              {""phase"":""act"",""explanationKey"":""a_text"",""focusIds"":[""formula.termB""],
                ""waitFor"":[""accepted-operation"",""animation-completed""],""operation"":{""type"":""step""}},
              {""phase"":""reveal"",""explanationKey"":""r_text"",""detailKey"":""r_detail"",""focusIds"":[""formula.termA"",""formula.termB""],""waitFor"":[]}
            ],""next"":""ux.step2""},
            {""id"":""ux.step2"",""scenarioRef"":""s2"",""phases"":[
              {""phase"":""check"",""explanationKey"":""c_text"",""focusIds"":[""formula.termA""],
                ""waitFor"":[""answer-submitted""],""assessmentRef"":""a.multi""}
            ],""next"":null}
          ]}";

        private static readonly Dictionary<string, string> Texts = new Dictionary<string, string>
        {
            ["p_text"] = "変化を予測しよう",
            ["p_detail"] = "予測の補足解説",
            ["a_text"] = "操作を実行して観察しよう",
            ["r_text"] = "結果を確認しよう",
            ["r_detail"] = "結果の詳しい解説",
            ["c_text"] = "該当する項目をすべて選ぼう",
            ["remedy_missing"] = "B の見落としを復習しよう",
            ["remedy_generic"] = "基本を確認しよう"
        };

        private sealed class DummyScenario { public string Id; }
        private sealed class DummyState { public DummyScenario Scenario; public int Pos; }

        private sealed class DummySource : GuidedPilotSource<DummyScenario, DummyState>
        {
            public DummySource(GuidedLessonDefinition def) : base(def) { Initialize(new DummyScenario { Id = "s1" }); }
            protected override DummyScenario Resolve(string id) => new DummyScenario { Id = id };
            protected override bool SelectFinal(string pool, int seed, IEnumerable<string> used, out DummyScenario result)
            { result = new DummyScenario { Id = "final" }; return true; }
            protected override IEnumerable<DummyScenario> FinalCandidates(string pool) => new[] { new DummyScenario { Id = "final" } };
            protected override DummyState Create(DummyScenario s, GuidedAssessmentDefinition a) => new DummyState { Scenario = s, Pos = 0 };
            protected override int LogicalPosition(DummyState s) => s.Pos;
            protected override string QuestionFingerprint(DummyState s) => s.Scenario.Id;
            protected override string Fingerprint(DummyState s) => s.Scenario.Id + ":" + s.Pos;
            protected override DummyState Operate(DummyState current, JsonValue operation, out int position)
            { position = 2; return new DummyState { Scenario = current.Scenario, Pos = 2 }; }
        }

        private sealed class DummyAdapter : GuidedPilotAdapter<DummyScenario, DummyState>
        {
            public bool LastMask { get; private set; }
            public int StepperValue { get; private set; } = 3;

            public DummyAdapter(GuidedLessonDefinition def) : base(new DummySource(def)) { }

            protected override void DrawModel(LearningRenderContext c, DummyState state, int position, bool mask, Dictionary<string, RectTransform> focus)
            {
                LastMask = mask;
                bool board = c.State.Presentation == PresentationStyle.Blackboard;
                GuidedAnswerWidgets.FormulaChipBar(c.Model, "FormulaBar", new[]
                {
                    new GuidedFormulaTerm("termA", "項A", true),
                    new GuidedFormulaTerm("termB", "項B", position > 0)
                }, focus, board);
                if (!mask) Label(c.Model, "SecretAnswer", "答え：pos=" + position, 18);
            }

            protected override void DrawFreeControls(LearningRenderContext c)
            {
                GuidedAnswerWidgets.StepperRow(c.Operations, "FreeStep", "値", StepperValue.ToString(),
                    () => FreeChange(c, () => StepperValue -= 5),
                    () => FreeChange(c, () => StepperValue -= 1),
                    () => FreeChange(c, () => StepperValue += 1),
                    () => FreeChange(c, () => StepperValue += 5));
            }

            protected override string OperationLabel(LearningPhaseDefinition definition, DummyState state) => "実験を実行";
            protected override string Hint(GuidedAssessmentDefinition assessment) => "基本ヒント";

            protected override void DrawQuestion(LearningRenderContext c, DummyState state, GuidedAssessmentDefinition assessment, Action<bool> submit) =>
                throw new InvalidOperationException("mistake対応オーバーロードが使われるべき");

            protected override void DrawQuestion(LearningRenderContext c, DummyState state, GuidedAssessmentDefinition assessment, Action<bool, string> submitWithMistake)
            {
                if (assessment.EvaluatorId == "ux.predict")
                {
                    Choices(c.Assessment, "PredChoice", new[]
                    {
                        ("正解予測", (Action)(() => submitWithMistake(true, null))),
                        ("誤答予測", (Action)(() => submitWithMistake(false, "unknown")))
                    });
                    return;
                }
                MultiSelectChoices(c, "PropToggle", "成立する項目をすべて選んでください",
                    new[] { ("A", "性質A"), ("B", "性質B") },
                    selected =>
                    {
                        bool hasA = selected.Contains("A"), hasB = selected.Contains("B");
                        if (hasA && hasB) return new GuidedAnswerResult(true);
                        if (hasA && !hasB) return new GuidedAnswerResult(false, "missing-b");
                        return new GuidedAnswerResult(false, "unknown");
                    }, submitWithMistake, allowNone: true, perRow: 2);
            }
        }

        private GuidedLessonCoordinator guide;
        private DummyAdapter adapter;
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
            UiKit.SmallScreen = oldSmall;
            yield return null;
        }

        private void Open(bool smallScreen = false)
        {
            UiKit.SmallScreen = smallScreen;
            var def = GuidedLessonParser.Parse(GuideJson, LessonId.Parse("math.test.ux"), Texts, "ux");
            adapter = new DummyAdapter(def);
            guide = GuidedLessonCoordinator.Create(def, Texts, adapter);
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

        [UnityTest]
        public IEnumerator 進捗ヘッダーと操作ガイドと速度調節と数式強調と黒板差別化が機能する()
        {
            Open();
            yield return null;

            // 1. 進捗ヘッダー・操作ガイド・Predictマスク・数式チップ焦点強調
            StringAssert.Contains("ステップ 1/2", Find<Text>("StepHeading").text);
            StringAssert.Contains("いまやること", Find<Text>("ActionGuideText").text);
            Assert.AreEqual(0.5f, Find<RectTransform>("StepProgressFill").anchorMax.x, 0.01f);
            Assert.IsTrue(adapter.LastMask, "予測前は答えをマスクする");
            Assert.IsNull(Find<Text>("SecretAnswer"));
            var focusMark = Find<RectTransform>("GuideFocus_formula.termA");
            Assert.IsNotNull(focusMark, "FormulaChipBar と LearningFocusOverlay が連動する");
            Assert.IsNotNull(focusMark.Find("Wash"), "半透明ハイライト面が描かれる");

            // 2. 折りたたみ式詳細解説の開閉と次段階での自動クローズ
            Assert.IsNull(Find<Text>("DetailText"), "初期状態では詳細解説は閉じている");
            Press("GuideDetail");
            Assert.IsNotNull(Find<Text>("DetailText"));
            StringAssert.Contains("予測の補足解説", Find<Text>("DetailText").text);

            // 3. シミュレーター vs 黒板形式の視覚差別化
            Assert.IsNotNull(Find<RectTransform>("LabAccentRail"));
            Assert.AreEqual(0, Find<RectTransform>("ModelCanvas").GetSiblingIndex(), "シミュレーターではモデルが先頭");
            Press("GuideBlackboard");
            Assert.IsNotNull(Find<RectTransform>("ChalkRail"));
            Assert.AreEqual(0, Find<RectTransform>("SynchronizedNarration").GetSiblingIndex(), "黒板形式では板書解説が先頭");
            Press("GuideSimulator");

            // 4. アニメーション速度 2x による再生短縮
            Press("PredChoice0");
            Press("GuideNext");
            Assert.IsNull(Find<Text>("DetailText"), "次段階では詳細解説が閉じ直す");
            Press("GuideSpeedFast");
            Assert.AreEqual(2f, guide.AnimationSpeed, 0.01f);
            Press("ApplyOperation");
            // 通常 1x なら 0.35s × 2回 = 0.70s 必要だが、2x なら 0.20s × 2回 = 0.40s で完了する
            guide.Tick(0.20f);
            Assert.AreNotEqual(LearningCondition.None, guide.State.Frame.PendingConditions);
            guide.Tick(0.20f);
            Assert.AreEqual(LearningCondition.None, guide.State.Frame.PendingConditions);
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);

            // 速度 0.5x 確認
            Press("GuideSpeedSlow");
            Assert.AreEqual(0.5f, guide.AnimationSpeed, 0.01f);
            Press("GuideNext"); // Reveal
            Assert.IsFalse(adapter.LastMask, "Revealでは結果を表示する");
            Assert.IsNotNull(Find<Text>("SecretAnswer"));
            Press("GuideNext"); // Step 2 Check
            StringAssert.Contains("ステップ 2/2", Find<Text>("StepHeading").text);
            Assert.AreEqual(1f, Find<RectTransform>("StepProgressFill").anchorMax.x, 0.01f);

            // 5. 中間 Check での答えマスク + 複数選択トグルのドラフト保持 + 誤答分類復習 + 再挑戦正解
            Assert.IsTrue(adapter.LastMask, "中間Check回答中は答えを共通マスクする");
            Assert.IsNull(Find<Text>("SecretAnswer"));

            // 未選択送信は採点しない
            Press("SubmitAnswer");
            Assert.AreEqual(0, guide.State.Assessment.AttemptCount);

            // A のみ選択 → 黒板へ切り替えても選択が保持される → 送信で missing-b 反例復習へ
            Press("PropToggle_A");
            Press("GuideBlackboard");
            StringAssert.Contains("[選択]", Find<Button>("PropToggle_A").GetComponentInChildren<Text>().text);
            Press("SubmitAnswer");
            Assert.AreEqual(LearningPhase.Remedy, guide.State.Frame.Phase);
            Assert.AreEqual("mistake.missing", guide.State.Frame.RecoveryRef);
            Assert.IsFalse(adapter.LastMask, "復習中は答え・理由を表示する");

            // 再挑戦で A + B 選択 → 正解で学習完了
            Press("GuideRetry");
            Assert.IsTrue(adapter.LastMask);
            Press("PropToggle_A");
            Press("PropToggle_B");
            Press("SubmitAnswer");
            Assert.AreEqual(LearningRunStatus.Completed, guide.State.Status);
            Assert.IsFalse(adapter.LastMask, "正解後は結果確認のためマスク解除");
            Press("GuideNext");
            Assert.AreEqual(LearningRunStatus.Finished, guide.State.Status);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 選択肢を押して図を描き直しても_強調の枠が残る([Values(false, true)] bool paused)
        {
            Open();
            Press("PredChoice0"); Press("GuideNext"); Press("ApplyOperation");
            guide.Tick(0.4f); guide.Tick(0.4f);
            Press("GuideNext"); Press("GuideNext");
            Assert.IsNotNull(Find<RectTransform>("GuideFocus_formula.termA"));
            if (paused) Press("GuidePauseResume");
            Press("PropToggle_A");
            guide.Tick(0f);
            Assert.IsNotNull(Find<RectTransform>("GuideFocus_formula.termA"));
            StringAssert.Contains("[選択]", Find<Button>("PropToggle_A").GetComponentInChildren<Text>().text);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 自動進行中は_次へを押すよう案内しない()
        {
            Open();
            Press("PredChoice0");
            StringAssert.Contains("「次へ」", Find<Text>("ActionGuideText").text);
            Press("GuideAuto");
            StringAssert.DoesNotContain("「次へ」", Find<Text>("ActionGuideText").text);
            StringAssert.Contains("自動進行中", Find<Text>("ActionGuideText").text);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 小画面では_操作を待つ間の実行ボタンが_スクロールしなくても見える([Values(false, true)] bool small)
        {
            Open(smallScreen: small);
            Press("PredChoice0");
            Press("GuideNext");
            Assert.AreEqual(LearningPhase.Act, guide.State.Frame.Phase);
            yield return null;
            var apply = Find<Button>("ApplyOperation");
            Assert.AreEqual(small, apply.GetComponentInParent<ScrollRect>() == null, "小画面だけ、スクロールの外に固定する");
            if (small)
                Assert.Greater(apply.transform.position.y, Find<Button>("GuideNext").transform.position.y, "下の操作バーの上に出る");

            // 自由実験の部品は数が多いので、スクロールの中に戻す
            Press("GuideFreeMode");
            yield return null;
            Assert.IsNotNull(Find<RectTransform>("OperationPanel").GetComponentInParent<ScrollRect>());
            Press("GuideRestore");
            yield return null;
            apply = Find<Button>("ApplyOperation");
            Assert.AreEqual(small, apply.GetComponentInParent<ScrollRect>() == null);
            apply.onClick.Invoke();
            Assert.IsNull(guide.Error, guide.Error);
        }

        [UnityTest]
        public IEnumerator 小画面モードと共通ステッパーがエラーなく動作する()
        {
            Open(smallScreen: true);
            yield return null;
            Assert.AreEqual("シミュ", Find<Button>("GuideSimulator").GetComponentInChildren<Text>().text);
            Assert.AreEqual("黒板", Find<Button>("GuideBlackboard").GetComponentInChildren<Text>().text);
            Assert.AreEqual("0.5x", Find<Button>("GuideSpeedSlow").GetComponentInChildren<Text>().text);

            Press("GuideFreeMode");
            Assert.IsNotNull(Find<Button>("FreeStep_Plus1"));
            Press("FreeStep_Plus1");
            Assert.AreEqual(4, adapter.StepperValue);
            Press("FreeStep_MinusBig");
            Assert.AreEqual(-1, adapter.StepperValue);
            yield return null;
        }
    }
}
