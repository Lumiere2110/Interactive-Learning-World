using System;
using System.Collections.Generic;
using System.Globalization;
using ILW.ExperimentUI;
using ILW.Learning.Core.Guided;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.Lessons.Physics.Electrostatics;
using ILW.Models.Physics;
using ILW.Models.Physics.Display;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LessonViews.Physics.Electrostatics
{
    /// <summary>
    /// クーロンの法則のガイド学習アダプター。
    /// 既存の物理計算結果（<see cref="CoulombResult"/>・<see cref="CoulombForceComparison"/>・<see cref="GuidedCoulombPlot"/>）のみを投影し、
    /// シミュレーター形式と黒板授業形式の両方で図・式・逆2乗グラフ・SI換算・作用反作用を同期表示する。
    /// </summary>
    public sealed class GuidedCoulombAdapter : GuidedPilotAdapter<GuidedCoulombScenario, GuidedCoulombState>
    {
        private static readonly Color PositiveFill = new Color(0.84f, 0.27f, 0.31f, 1f);
        private static readonly Color PositiveRing = new Color(1f, 0.56f, 0.58f, 1f);
        private static readonly Color NegativeFill = new Color(0.20f, 0.47f, 0.88f, 1f);
        private static readonly Color NegativeRing = new Color(0.55f, 0.77f, 1f, 1f);
        private static readonly Color NeutralFill = new Color(0.42f, 0.47f, 0.54f, 1f);
        private static readonly Color NeutralRing = new Color(0.68f, 0.73f, 0.80f, 1f);
        private static readonly Color AttractColor = new Color(0.26f, 0.83f, 0.67f, 1f);
        private static readonly Color RepelColor = new Color(0.98f, 0.68f, 0.24f, 1f);
        private static readonly Color ChalkCream = new Color(0.96f, 0.94f, 0.86f, 1f);
        private static readonly Color CardSimBg = new Color(0.12f, 0.17f, 0.25f, 0.96f);
        private static readonly Color CardBoardBg = new Color(0.07f, 0.26f, 0.22f, 0.96f);
        private static readonly Color ChipIdleBg = new Color(0.16f, 0.22f, 0.31f, 1f);
        private static readonly Color ChipActiveBg = new Color(0.22f, 0.41f, 0.68f, 1f);
        private static readonly Color ChipBoardActiveBg = new Color(0.16f, 0.44f, 0.36f, 1f);

        private readonly GuidedCoulombSource coulomb;
        private string activeQuestionId;
        private int? draftLeftDir, draftRightDir;
        private bool? draftEqualMag;
        private string draftQ1 = "", draftQ2 = "", draftR = "", draftF = "", draftRatio = "";
        private string freeFeedback = "";

        public GuidedCoulombAdapter(GuidedScenarioCatalog<GuidedCoulombScenario> catalog)
            : this(new GuidedCoulombSource(catalog)) { }

        private GuidedCoulombAdapter(GuidedCoulombSource source) : base(source)
        {
            coulomb = source;
        }

        public GuidedCoulombScenario CurrentScenario => coulomb.Current.Scenario;

        private static string Setting(CoulombResult r) =>
            "q1 = " + CoulombTexts.NanoCoulomb(r.Setting.Q1) + "   q2 = " + CoulombTexts.NanoCoulomb(r.Setting.Q2) +
            "   r = " + CoulombTexts.Centimeter(r.Setting.R);

        private void SyncDraftQuestion(LearningRenderContext c)
        {
            var qid = c.State.Question?.InstanceId;
            if (activeQuestionId == qid) return;
            activeQuestionId = qid;
            draftLeftDir = null;
            draftRightDir = null;
            draftEqualMag = null;
            draftQ1 = draftQ2 = draftR = draftF = draftRatio = "";
        }

        protected override void DrawModel(LearningRenderContext c, GuidedCoulombState state, int position, bool mask, Dictionary<string, RectTransform> focus)
        {
            SyncDraftQuestion(c);
            bool blackboard = c.State.Presentation == PresentationStyle.Blackboard;
            bool free = c.AllowsFreeOperation;
            bool awaitingCheck = !free && c.Frame.Phase == LearningPhase.Check &&
                                 (c.Frame.PendingConditions & LearningCondition.AnswerSubmitted) != 0;
            // 最終確認だけでなく、中間確認の回答待ちでも答えとなる矢印・力・SI換算値を隠す。
            bool hideSolution = mask || awaitingCheck;

            var s = state.Scenario;
            var r = position == 0 ? s.Before : s.After;
            if (!hideSolution && c.Frame.Phase == LearningPhase.Remedy) r = s.After;
            if (hideSolution) r = s.After;

            var stepInfo = GuidedCoulombStepInfo.For(c.Frame.StepId);
            var cardBg = blackboard ? CardBoardBg : CardSimBg;
            var titleColor = blackboard ? ChalkCream : UiKit.TextColor;

            float height = 28f;

            // 1. ステップ進捗と現在の行動ガイド（初学者でも今何をしているか一目で分かる）
            var header = UiKit.Row(c.Model, "StepBanner", UiKit.Pick(34f, 36f), 8f);
            string progressLabel = free
                ? "自由実験モード（±ボタンでリアルタイム変化）"
                : "ステップ " + stepInfo.Number + "/" + stepInfo.Total + "：" + stepInfo.Title;
            var stepBadge = UiKit.CreatePanel("StepProgress", header, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                blackboard ? new Color(0.11f, 0.34f, 0.28f, 1f) : new Color(0.16f, 0.26f, 0.42f, 1f));
            var stepText = CreateCenteredText("StepProgressText", stepBadge.transform, progressLabel, UiKit.Pick(17, 16), titleColor);
            stepText.alignment = TextAnchor.MiddleLeft;
            stepText.rectTransform.offsetMin = new Vector2(10f, 0f);
            stepText.rectTransform.offsetMax = new Vector2(-10f, 0f);

            string cue = ActionCue(c, free, hideSolution);
            var cueBadge = UiKit.CreatePanel("ActionCue", header, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.24f, 0.31f, 0.40f, 0.95f));
            CreateCenteredText("ActionCueText", cueBadge.transform, cue, UiKit.Pick(16, 15), UiKit.WarningColor);
            height += UiKit.Pick(40f, 42f);

            // 2. パラメータ設定の表示（既存テスト互換の BeforeSetting / AfterSetting / Setting 名を維持）
            if (mask)
            {
                if (!s.Before.Setting.Equals(s.After.Setting))
                {
                    Label(c.Model, "BeforeSetting", "基準： " + Setting(s.Before), UiKit.Pick(18, 17));
                    Label(c.Model, "AfterSetting", "対象： " + Setting(s.After), UiKit.Pick(18, 17));
                    height += UiKit.Pick(56f, 60f);
                }
                else
                {
                    Label(c.Model, "AfterSetting", "対象： " + Setting(s.After), UiKit.Pick(18, 17));
                    height += UiKit.Pick(30f, 32f);
                }
            }
            else
            {
                var settingLine = s.Before.Setting.Equals(s.After.Setting) || position == 0
                    ? Setting(r)
                    : "変更前：" + Setting(s.Before) + "   →   現在：" + Setting(r);
                Label(c.Model, "Setting", settingLine, UiKit.Pick(18, 17));
                height += UiKit.Pick(32f, 36f);
            }

            // 3. 2点電荷と力のビジュアルステージ（円形電荷・距離定規・幾何学矢印・向きバッジ）
            float planeHeight = UiKit.Pick(176f, 162f);
            var stagePanel = UiKit.CreatePanel("ChargeStageCard", c.Model, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, cardBg);
            UiKit.Height(stagePanel, planeHeight);
            DrawChargeStage(stagePanel.rectTransform, r, hideSolution, blackboard, focus);
            height += planeHeight + 8f;

            // 4. 数式バー（各項をチップ化し、シミュレーターの対応箇所と強調連動）
            var formulaPanel = DrawFormulaBar(c.Model, stepInfo.ActiveTerms, hideSolution, blackboard, focus);
            height += UiKit.Pick(52f, 56f) + 6f;

            // 5. 結果・倍率バー・逆2乗グラフ・作用反作用・SI換算（隠すべき時は一切出さない）
            if (!hideSolution)
            {
                var breakdown = new GuidedCoulombBreakdown(r);
                var forceCard = UiKit.CreatePanel("ForceReadoutCard", c.Model, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, cardBg);
                UiKit.MakeColumn(forceCard.rectTransform, 3f, 8);
                var forceText = Label(forceCard.rectTransform, "Force",
                    "|F| = " + CoulombTexts.Force(r.Magnitude) + "   【" + breakdown.InteractionLabel + "】   （矢印長は対数表示）",
                    UiKit.Pick(19, 17));
                forceText.color = r.Kind == Interaction.Attract ? AttractColor : r.Kind == Interaction.Repel ? RepelColor : UiKit.SubTextColor;
                focus["arrows"] = forceCard.rectTransform;
                float forceCardH = UiKit.Pick(42f, 46f);

                bool showRatio = ((state.Applied && position == 1) || c.Frame.Phase == LearningPhase.Remedy || free) &&
                                 !s.Before.Setting.Equals(s.After.Setting);
                if (showRatio)
                {
                    var ratioText = Label(forceCard.rectTransform, "Ratio",
                        "基準に対する倍率：" + s.Comparison.RatioText +
                        "   （基準 |F0| = " + CoulombTexts.Force(s.Before.Magnitude) + " → 現在 |F| = " + CoulombTexts.Force(r.Magnitude) + "）",
                        UiKit.Pick(17, 16));
                    ratioText.color = titleColor;
                    var barRow = DrawRatioBar(forceCard.rectTransform, s.Comparison);
                    focus["ratio.compare"] = barRow;
                    forceCardH += UiKit.Pick(64f, 68f);
                }
                UiKit.Height(forceCard, forceCardH);
                height += forceCardH + 8f;

                // 作用・反作用パネル（自由実験では操作ボタンの視認性を優先し、授業・復習ステップで詳細表示）
                bool showReaction = stepInfo.ShowReactionCard ||
                                    (c.Frame.Phase == LearningPhase.Remedy && (c.Frame.StepId.Contains("reaction") || c.Frame.StepId.Contains("sign")));
                if (showReaction)
                {
                    var reactionCard = UiKit.CreatePanel("ReactionPanel", c.Model, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, cardBg);
                    UiKit.MakeColumn(reactionCard.rectTransform, 3f, 8);
                    var rHead = Label(reactionCard.rectTransform, "ReactionHeading", "作用・反作用の比較（|F1| = |F2|）", UiKit.Pick(17, 16));
                    rHead.color = UiKit.AccentColor;
                    Label(reactionCard.rectTransform, "ReactionDetail", breakdown.ActionReactionLine, UiKit.Pick(17, 16));
                    var rNote = Label(reactionCard.rectTransform, "ReactionNote", breakdown.ActionReactionEqualNote, UiKit.Pick(16, 15));
                    rNote.color = UiKit.SubTextColor;
                    float rh = UiKit.Pick(96f, 108f);
                    UiKit.Height(reactionCard, rh);
                    focus["reaction.panel"] = reactionCard.rectTransform;
                    height += rh + 8f;
                }

                // SI 単位換算と代入の可視化（SIステップ・黒板授業のReveal/Remedy・自由実験で表示）
                bool showSi = stepInfo.ShowSiCard ||
                              (blackboard && (c.Frame.Phase == LearningPhase.Reveal || c.Frame.Phase == LearningPhase.Remedy)) ||
                              (c.Frame.Phase == LearningPhase.Remedy && c.Frame.StepId.Contains("si"));
                if (showSi)
                {
                    var siCard = UiKit.CreatePanel("SiBreakdownPanel", c.Model, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, cardBg);
                    UiKit.MakeColumn(siCard.rectTransform, 2f, 8);
                    var sHead = Label(siCard.rectTransform, "SiHeading",
                        blackboard ? "黒板：SI 単位への換算と代入手順" : "計算過程と SI 単位の換算", UiKit.Pick(17, 16));
                    sHead.color = blackboard ? UiKit.WarningColor : UiKit.AccentColor;
                    Label(siCard.rectTransform, "SiStep1", "1) " + breakdown.Q1Line + "   ／   " + breakdown.Q2Line, UiKit.Pick(16, 15));
                    Label(siCard.rectTransform, "SiStep2", "2) " + breakdown.RLine, UiKit.Pick(16, 15));
                    Label(siCard.rectTransform, "SiStep3", "3) " + breakdown.SubstitutionLine, UiKit.Pick(16, 15));
                    float sh = UiKit.Pick(116f, 128f);
                    UiKit.Height(siCard, sh);
                    focus["si.breakdown"] = siCard.rectTransform;
                    height += sh + 8f;
                }

                // 逆2乗則 F(r) グラフ（距離・電荷・自由実験・距離系復習で表示）
                bool showPlot = (stepInfo.ShowInverseSquarePlot || free ||
                                 (c.Frame.Phase == LearningPhase.Remedy && (c.Frame.StepId.Contains("distance") || c.Frame.StepId.Contains("ratio")))) &&
                                r.Magnitude > 0;
                if (showPlot)
                {
                    var plotData = GuidedCoulombPlot.BuildInverseSquare(s.Before, r, showBefore: showRatio || free);
                    if (plotData != null)
                    {
                        var plotCard = UiKit.CreatePanel("InverseSquareGraphCard", c.Model, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, cardBg);
                        UiKit.MakeColumn(plotCard.rectTransform, 2f, 8);
                        var pv = PlotView.Create(plotCard.rectTransform, "InverseSquarePlot");
                        pv.Show(plotData);
                        float ph = UiKit.Pick(290f, 315f);
                        UiKit.Height(plotCard, ph);
                        focus["graph.inverse-square"] = plotCard.rectTransform;
                        height += ph + 8f;
                    }
                }
            }

            // 未登録の focusId がある段階でも安全にフォールバックできるようにする
            if (!focus.ContainsKey("arrows")) focus["arrows"] = stagePanel.rectTransform;
            if (!focus.ContainsKey("ratio.compare")) focus["ratio.compare"] = formulaPanel;
            if (!focus.ContainsKey("graph.inverse-square")) focus["graph.inverse-square"] = formulaPanel;
            if (!focus.ContainsKey("reaction.panel")) focus["reaction.panel"] = stagePanel.rectTransform;
            if (!focus.ContainsKey("si.breakdown")) focus["si.breakdown"] = formulaPanel;

            UiKit.Height(c.Model, height);
        }

        private static string ActionCue(LearningRenderContext c, bool free, bool hideSolution)
        {
            if (free) return "いまやること：±ボタンや例で値を変えて観察";
            if (c.State.Status == LearningRunStatus.Finished) return "完了：全ステップを達成しました";
            if (c.State.Status == LearningRunStatus.Reviewing) return "履歴を表示中（「次へ」で戻る）";
            if (c.Frame.Phase == LearningPhase.Remedy) return "復習：図と式を確かめて「再挑戦」";
            if ((c.Frame.PendingConditions & LearningCondition.PredictionSubmitted) != 0) return "いまやること：下の選択肢で予測する";
            if ((c.Frame.PendingConditions & LearningCondition.AcceptedOperation) != 0) return "いまやること：下のボタンで設定を適用";
            if ((c.Frame.PendingConditions & LearningCondition.AnimationCompleted) != 0) return "変化を再生中...";
            if ((c.Frame.PendingConditions & LearningCondition.AnswerSubmitted) != 0)
                return hideSolution ? "いまやること：図の数値から考えて回答" : "いまやること：下の欄に回答を入力";
            return "確認したら「次へ」を押す";
        }

        private static void DrawChargeStage(RectTransform stage, CoulombResult r, bool hideSolution, bool blackboard,
            Dictionary<string, RectTransform> focus)
        {
            var plane = UiKit.CreateRect("ChargePlane", stage, Vector2.zero, Vector2.one, new Vector2(10f, 8f), new Vector2(-10f, -8f));
            var graphic = UiKit.CreateRect("DiagramGraphic", plane, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero)
                .gameObject.AddComponent<CoulombDiagramGraphic>();
            graphic.raycastTarget = false;

            float spanScale = UiKit.Pick(760f, 380f);
            float halfMax = UiKit.Pick(240f, 128f);
            float rawX = Mathf.Abs((float)r.Charge1.Position.X) * spanScale;
            float dx = Mathf.Clamp(rawX, UiKit.Pick(78f, 56f), halfMax);
            float x1 = -dx;
            float x2 = dx;
            float cy = 10f;

            float rad1 = ChargePixelRadius(r.Setting.Q1);
            float rad2 = ChargePixelRadius(r.Setting.Q2);

            var segments = new List<CoulombDiagramGraphic.Segment>();
            var circles = new List<CoulombDiagramGraphic.Circle>
            {
                new CoulombDiagramGraphic.Circle(new Vector2(x1, cy), rad1, ChargeFill(r.Setting.Q1), ChargeRing(r.Setting.Q1)),
                new CoulombDiagramGraphic.Circle(new Vector2(x2, cy), rad2, ChargeFill(r.Setting.Q2), ChargeRing(r.Setting.Q2)),
            };
            var arrows = new List<CoulombDiagramGraphic.Arrow>();

            // 距離定規（電荷の下に |─────| を描画）
            float rulerY = -56f;
            var rulerColor = blackboard ? new Color(0.84f, 0.88f, 0.80f, 0.78f) : new Color(0.68f, 0.78f, 0.90f, 0.82f);
            segments.Add(new CoulombDiagramGraphic.Segment(new Vector2(x1, rulerY), new Vector2(x2, rulerY), 2.5f, rulerColor));
            segments.Add(new CoulombDiagramGraphic.Segment(new Vector2(x1, rulerY - 7f), new Vector2(x1, rulerY + 7f), 2.5f, rulerColor));
            segments.Add(new CoulombDiagramGraphic.Segment(new Vector2(x2, rulerY - 7f), new Vector2(x2, rulerY + 7f), 2.5f, rulerColor));

            // 力の矢印（幾何学的に描画。答えを隠す段階では描かない）
            if (!hideSolution && r.Magnitude > 0)
            {
                float arrowLen = Mathf.Clamp((float)CoulombDisplay.ForceScale.Length(r.Magnitude) * UiKit.Pick(155f, 88f),
                    UiKit.Pick(44f, 28f), UiKit.Pick(145f, 82f));
                int dir1 = System.Math.Sign(r.ForceOn1.X);
                int dir2 = System.Math.Sign(r.ForceOn2.X);
                var arrowColor = r.Kind == Interaction.Attract ? AttractColor : RepelColor;

                // 既存3Dと同じ約束：2電荷の外側に描き、斥力は外向き・引力は電荷を指す内向き
                AddForceArrow(arrows, x1, cy, rad1, dir1, -1, arrowLen, arrowColor);
                AddForceArrow(arrows, x2, cy, rad2, dir2, 1, arrowLen, arrowColor);

                var fLabelText = CoulombTexts.Force(r.Magnitude);
                // 上部バッジと重ならないよう、矢印の外側・下側に配置する
                CreateFloatingLabel("ForceArrowLabel1", plane, (dir1 < 0 ? "← " : "") + "F1" + (dir1 > 0 ? " →" : "") + " " + fLabelText,
                    x1 - rad1 - arrowLen * 0.5f - 28f, cy - 22f, 150f, 26f, UiKit.Pick(14, 13), arrowColor);
                CreateFloatingLabel("ForceArrowLabel2", plane, (dir2 < 0 ? "← " : "") + "F2" + (dir2 > 0 ? " →" : "") + " " + fLabelText,
                    x2 + rad2 + arrowLen * 0.5f + 28f, cy - 22f, 150f, 26f, UiKit.Pick(14, 13), arrowColor);
            }

            graphic.Set(segments, circles, arrows);

            // 電荷の符号・ラベル・フォーカス領域（NotoSansJPでも切れない十分な高さ＋Overflow）
            focus["q1"] = CreateChargeLabels(plane, "ChargeQ1", x1, cy, rad1, "q1", r.Setting.Q1);
            focus["q2"] = CreateChargeLabels(plane, "ChargeQ2", x2, cy, rad2, "q2", r.Setting.Q2);

            // 距離のラベルチップ
            var distPill = UiKit.CreatePanel("DistancePill", plane, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-68f, rulerY - 14f), new Vector2(68f, rulerY + 14f),
                blackboard ? new Color(0.05f, 0.20f, 0.17f, 0.96f) : new Color(0.09f, 0.13f, 0.20f, 0.96f));
            CreateCenteredText("DistanceText", distPill.transform, "r = " + CoulombTexts.Centimeter(r.Setting.R),
                UiKit.Pick(16, 15), blackboard ? ChalkCream : UiKit.TextColor);
            focus["distance"] = distPill.rectTransform;

            // 上部中央の相互作用バッジ（答え非表示時は「力の向き：？」として答えを隠す）
            var badgeBg = hideSolution
                ? new Color(0.20f, 0.25f, 0.34f, 0.92f)
                : r.Kind == Interaction.Attract ? new Color(0.11f, 0.35f, 0.30f, 0.96f)
                : r.Kind == Interaction.Repel ? new Color(0.42f, 0.26f, 0.09f, 0.96f)
                : new Color(0.24f, 0.27f, 0.32f, 0.96f);
            string badgeText = hideSolution
                ? "力の向き・大きさ：考えてみよう"
                : r.Kind == Interaction.Attract ? "引力：引き合う（異符号）"
                : r.Kind == Interaction.Repel ? "斥力：しりぞけ合う（同符号）"
                : "力なし：0 N（電荷が 0）";
            var badge = UiKit.CreatePanel("InteractionBadge", plane, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-145f, -26f), new Vector2(145f, 0f), badgeBg);
            CreateCenteredText("InteractionBadgeText", badge.transform, badgeText, UiKit.Pick(15, 14),
                hideSolution ? UiKit.SubTextColor : UiKit.TextColor);
        }

        private static void AddForceArrow(List<CoulombDiagramGraphic.Arrow> arrows, float chargeX, float cy, float radius,
            int direction, int outside, float length, Color color)
        {
            float gap = 6f;
            float near = chargeX + outside * (radius + gap);
            float far = near + outside * length;
            Vector2 start = direction == outside ? new Vector2(near, cy) : new Vector2(far, cy);
            Vector2 end = direction == outside ? new Vector2(far, cy) : new Vector2(near, cy);
            arrows.Add(new CoulombDiagramGraphic.Arrow(start, end, 5f, 15f, 15f, color));
        }

        private static RectTransform CreateChargeLabels(RectTransform plane, string name, float x, float cy, float radius, string id, int q)
        {
            var box = UiKit.CreateRect(name, plane, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x - Mathf.Max(radius + 14f, 48f), cy - radius - 30f), new Vector2(x + Mathf.Max(radius + 14f, 48f), cy + radius + 8f));
            var sign = CreateCenteredText("Sign_" + id, plane, q > 0 ? "+" : q < 0 ? "−" : "0",
                UiKit.Pick(24, 20), UiKit.TextColor);
            sign.rectTransform.anchorMin = sign.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            sign.rectTransform.offsetMin = new Vector2(x - radius, cy - radius);
            sign.rectTransform.offsetMax = new Vector2(x + radius, cy + radius);

            CreateFloatingLabel("Label_" + id, plane, id + " = " + CoulombTexts.NanoCoulomb(q),
                x, cy - radius - 16f, 120f, 26f, UiKit.Pick(15, 14), UiKit.TextColor);
            return box;
        }

        private static RectTransform DrawFormulaBar(Transform parent, CoulombFormulaTerm active, bool hideSolution, bool blackboard,
            Dictionary<string, RectTransform> focus)
        {
            var row = UiKit.Row(parent, "FormulaStrip", UiKit.Pick(48f, 52f), 6f);
            focus["formula.bar"] = row;
            var activeBg = blackboard ? ChipBoardActiveBg : ChipActiveBg;
            var idleBg = blackboard ? new Color(0.08f, 0.24f, 0.20f, 1f) : ChipIdleBg;
            var textCol = blackboard ? ChalkCream : UiKit.TextColor;

            bool on(CoulombFormulaTerm t) => !hideSolution && (active & t) != 0;

            focus["formula.force"] = FormulaChip(row, "FormulaForce", "F（力の大きさ）", on(CoulombFormulaTerm.Force) ? activeBg : idleBg, textCol, 1.15f);
            FormulaSymbol(row, "＝");
            focus["formula.k"] = FormulaChip(row, "FormulaK", "k（定数）", on(CoulombFormulaTerm.Constant) ? activeBg : idleBg, textCol, 0.85f);
            FormulaSymbol(row, "×");
            focus["formula.charges"] = FormulaChip(row, "FormulaCharges", "|q1 · q2|（電荷の積）", on(CoulombFormulaTerm.Charges) ? activeBg : idleBg, textCol, 1.45f);
            FormulaSymbol(row, "÷");
            focus["formula.distance"] = FormulaChip(row, "FormulaDistance", "r²（距離の2乗）", on(CoulombFormulaTerm.Distance) ? activeBg : idleBg, textCol, 1.25f);
            return row;
        }

        private static RectTransform FormulaChip(Transform row, string name, string label, Color bg, Color fg, float weight)
        {
            var panel = UiKit.CreatePanel(name, row, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, bg);
            var le = panel.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = weight;
            CreateCenteredText(name + "Text", panel.transform, label, UiKit.Pick(16, 14), fg);
            return panel.rectTransform;
        }

        private static void FormulaSymbol(Transform row, string sym)
        {
            var t = UiKit.Label(row, "FormulaSym", sym, UiKit.Pick(19, 17), UiKit.SubTextColor, TextAnchor.MiddleCenter);
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 24f;
            le.flexibleWidth = 0f;
        }

        private static RectTransform DrawRatioBar(Transform parent, CoulombForceComparison comparison)
        {
            var container = UiKit.PlainColumn(parent, "RatioBarBox", 4f);
            if (!comparison.Ratio.HasValue)
            {
                Label(container, "RatioBarNote", "基準の力が 0 N のため倍率バーは表示しません。", 15);
                return container;
            }
            double ratio = comparison.Ratio.Value;
            double maxScale = System.Math.Max(4.0, System.Math.Min(ratio, 9.0));
            AddBarLine(container, "基準 |F0|", 1.0 / maxScale, "1倍", new Color(0.45f, 0.56f, 0.70f, 1f));
            double clamped = System.Math.Min(ratio, maxScale);
            string suffix = ratio > maxScale ? comparison.RatioText + "（上限表示）" : comparison.RatioText;
            AddBarLine(container, "現在 |F|", clamped / maxScale, suffix, UiKit.AccentColor);
            return container;
        }

        private static void AddBarLine(Transform parent, string label, double fraction, string valueText, Color fillColor)
        {
            var row = UiKit.Row(parent, "BarRow_" + label, 22f, 8f);
            var nameText = UiKit.Label(row, "BarName", label, 15, UiKit.SubTextColor, TextAnchor.MiddleLeft);
            var nle = nameText.gameObject.AddComponent<LayoutElement>();
            nle.preferredWidth = 88f;
            nle.flexibleWidth = 0f;

            var track = UiKit.CreatePanel("BarTrack", row, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.07f, 0.10f, 0.15f, 1f));
            var tle = track.gameObject.AddComponent<LayoutElement>();
            tle.flexibleWidth = 1f;
            float f = Mathf.Clamp01((float)fraction);
            if (f > 0f)
                UiKit.CreatePanel("BarFill", track.transform, Vector2.zero, new Vector2(Mathf.Max(0.015f, f), 1f), Vector2.zero, Vector2.zero, fillColor);

            var val = UiKit.Label(row, "BarVal", valueText, 15, UiKit.TextColor, TextAnchor.MiddleRight);
            var vle = val.gameObject.AddComponent<LayoutElement>();
            vle.preferredWidth = 110f;
            vle.flexibleWidth = 0f;
        }

        private static float ChargePixelRadius(int q)
        {
            float baseR = (float)CoulombDisplay.SphereRadius(q) * UiKit.Pick(520f, 380f);
            return Mathf.Clamp(baseR, UiKit.Pick(19f, 15f), UiKit.Pick(30f, 23f));
        }

        private static Color ChargeFill(int q) => q > 0 ? PositiveFill : q < 0 ? NegativeFill : NeutralFill;
        private static Color ChargeRing(int q) => q > 0 ? PositiveRing : q < 0 ? NegativeRing : NeutralRing;

        private static Text CreateCenteredText(string name, Transform parent, string text, int size, Color color)
        {
            var t = UiKit.CreateText(name, parent, text, size, color, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f));
            t.supportRichText = false;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static void CreateFloatingLabel(string name, Transform parent, string text, float cx, float cy, float w, float h, int size, Color color)
        {
            var t = UiKit.CreateText(name, parent, text, size, color, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(cx - w * 0.5f, cy - h * 0.5f), new Vector2(cx + w * 0.5f, cy + h * 0.5f));
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
        }

        protected override string OperationLabel(LearningPhaseDefinition definition, GuidedCoulombState state) =>
            "設定を適用：" + Setting(state.Scenario.After);

        protected override string Hint(GuidedAssessmentDefinition a)
        {
            switch (a.EvaluatorId)
            {
                case "coulomb.direction": return "同符号どうしは斥力（しりぞけ合う）、異符号どうしは引力（引き合う）。片方が 0 なら力は 0。";
                case "coulomb.ratio": return "力は電荷の積 |q1・q2| に比例し、距離 r の 2 乗（r²）に反比例します。";
                case "coulomb.reaction": return "作用・反作用の法則：2つの電荷が受ける力は、電気量が違っても大きさは同じで向きは反対です。";
                default: return "nC は ×10^(-9) C、cm は ×10^(-2) m に換算してから F = k|q1 q2|/r² に代入します。";
            }
        }

        protected override string DetailedHint(GuidedAssessmentDefinition a)
        {
            switch (a.EvaluatorId)
            {
                case "coulomb.direction": return "q1 と q2 の符号（+ か − か）と、0 でないかを順に確かめましょう。";
                case "coulomb.ratio": return "距離が 2 倍なら 1/2² = 1/4 倍、3 倍なら 1/3² = 1/9 倍、半分なら 2² = 4 倍です。";
                case "coulomb.reaction": return "引力なら q1 は右向き(+1)・q2 は左向き(-1)。斥力なら q1 は左向き(-1)・q2 は右向き(+1)です。";
                default: return "例：+3 nC = 3×10^(-9) C、5 cm = 0.05 m、r² = 2.5×10^(-3) m²。r を 2 乗し忘れないよう注意。";
            }
        }

        protected override void DrawFreeControls(LearningRenderContext c)
        {
            var cur = coulomb.Current.Result.Setting;
            var heading = Label(c.Operations, "FreeHeading", "自由実験：電荷と距離を操作して力の変化をリアルタイム確認", UiKit.Pick(18, 17));
            heading.color = UiKit.AccentColor;

            StepperRow(c, "FreeQ1", "q1（nC）", CoulombTexts.NanoCoulomb(cur.Q1),
                () => TryApplyFree(c, cur.Q1 - 5, cur.Q2, cur.R),
                () => TryApplyFree(c, cur.Q1 - 1, cur.Q2, cur.R),
                () => TryApplyFree(c, cur.Q1 + 1, cur.Q2, cur.R),
                () => TryApplyFree(c, cur.Q1 + 5, cur.Q2, cur.R));

            StepperRow(c, "FreeQ2", "q2（nC）", CoulombTexts.NanoCoulomb(cur.Q2),
                () => TryApplyFree(c, cur.Q1, cur.Q2 - 5, cur.R),
                () => TryApplyFree(c, cur.Q1, cur.Q2 - 1, cur.R),
                () => TryApplyFree(c, cur.Q1, cur.Q2 + 1, cur.R),
                () => TryApplyFree(c, cur.Q1, cur.Q2 + 5, cur.R));

            StepperRow(c, "FreeR", "距離 r（cm）", CoulombTexts.Centimeter(cur.R),
                () => TryApplyFree(c, cur.Q1, cur.Q2, cur.R - 5),
                () => TryApplyFree(c, cur.Q1, cur.Q2, cur.R - 1),
                () => TryApplyFree(c, cur.Q1, cur.Q2, cur.R + 1),
                () => TryApplyFree(c, cur.Q1, cur.Q2, cur.R + 5));

            var presetRow = UiKit.ChoiceRow(c.Operations, "FreePresets", 38f, 3);
            UiKit.Button(presetRow, "FreePreset_Attract", "異符号(引力)", () => TryApplyFree(c, 3, -2, 5), 16);
            UiKit.Button(presetRow, "FreePreset_Repel", "同符号(斥力)", () => TryApplyFree(c, 3, 2, 5), 16);
            UiKit.Button(presetRow, "FreePreset_DoubleR", "距離2倍(1/4)", () => TryApplyFree(c, 2, -2, 20), 16);
            UiKit.Button(presetRow, "FreePreset_Zero", "電荷0", () => TryApplyFree(c, 0, -2, 5), 16);
            UiKit.Button(presetRow, "FreePreset_Unequal", "大小の電荷", () => TryApplyFree(c, 8, -2, 10), 16);

            if (!string.IsNullOrEmpty(freeFeedback))
            {
                var err = Label(c.Operations, "FreeError", freeFeedback, 16);
                err.color = UiKit.WarningColor;
            }
        }

        private void StepperRow(LearningRenderContext c, string name, string title, string currentValue,
            Action minus5, Action minus1, Action plus1, Action plus5)
        {
            var row = UiKit.Row(c.Operations, name, 38f, 6f);
            var lbl = UiKit.Label(row, name + "_Label", title, 16, UiKit.SubTextColor, TextAnchor.MiddleLeft);
            var lle = lbl.gameObject.AddComponent<LayoutElement>();
            lle.preferredWidth = UiKit.Pick(115f, 95f);
            lle.flexibleWidth = 0f;
            UiKit.Button(row, name + "_Minus5", "−5", minus5, 16);
            UiKit.Button(row, name + "_Minus1", "−1", minus1, 16);
            var val = UiKit.Label(row, name + "_Value", currentValue, 18, UiKit.TextColor, TextAnchor.MiddleCenter);
            var vle = val.gameObject.AddComponent<LayoutElement>();
            vle.preferredWidth = UiKit.Pick(95f, 78f);
            vle.flexibleWidth = 0f;
            UiKit.Button(row, name + "_Plus1", "+1", plus1, 16);
            UiKit.Button(row, name + "_Plus5", "+5", plus5, 16);
        }

        private void TryApplyFree(LearningRenderContext c, int q1, int q2, int r)
        {
            var setting = new CoulombSetting(q1, q2, r);
            if (!setting.IsValid)
            {
                freeFeedback = "範囲外です（電荷は −10〜+10 nC、距離は 1〜50 cm で設定してください）。";
                FreeChange(c, () => { });
                return;
            }
            freeFeedback = "";
            FreeChange(c, () => coulomb.ApplyFreeSetting(setting));
        }

        private void EmitGraded(LearningRenderContext c, bool correct, string mistakeId)
        {
            if (c.State.Question == null) return;
            var id = c.State.Question.InstanceId;
            var signal = c.Frame.Phase == LearningPhase.Predict
                ? LearningFlowSignal.Prediction(c.Frame.Token, id, correct, mistakeId)
                : LearningFlowSignal.Answer(c.Frame.Token, id, correct, mistakeId);
            c.Emit(signal);
        }

        private static bool Number(string s, out double x) =>
            double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out x) &&
            !double.IsNaN(x) && !double.IsInfinity(x);

        protected override void DrawQuestion(LearningRenderContext c, GuidedCoulombState state, GuidedAssessmentDefinition a, Action<bool> submit)
        {
            SyncDraftQuestion(c);
            var s = state.Scenario;
            switch (a.EvaluatorId)
            {
                case "coulomb.direction":
                    DrawDirectionQuestion(c, s);
                    break;
                case "coulomb.ratio":
                    DrawRatioQuestion(c, s);
                    break;
                case "coulomb.reaction":
                    DrawReactionQuestion(c, s);
                    break;
                default:
                    DrawSiQuestion(c, s, c.Frame.HideAnswerAids);
                    break;
            }
        }

        private void DrawDirectionQuestion(LearningRenderContext c, GuidedCoulombScenario s)
        {
            Label(c.Assessment, "QuestionPrompt", "対象の 2 つの電荷にはたらく力の向きはどれですか？", 19);
            void Pick(Interaction chosen) =>
                EmitGraded(c, s.GradeDirection(chosen), GuidedCoulombMistake.ClassifyDirection(s.After, chosen));
            Choices(c.Assessment, "Direction", new (string, Action)[]
            {
                ("引力（引き合う）", () => Pick(Interaction.Attract)),
                ("斥力（しりぞけ合う）", () => Pick(Interaction.Repel)),
                ("力は 0（はたらかない）", () => Pick(Interaction.None)),
            });
        }

        private void DrawRatioQuestion(LearningRenderContext c, GuidedCoulombScenario s)
        {
            Label(c.Assessment, "QuestionPrompt", "対象の力の大きさは、基準の何倍になりますか？（ボタンを選ぶか直接入力）", 19);
            void PickRatio(double value) =>
                EmitGraded(c, s.GradeRatio(value), GuidedCoulombMistake.ClassifyRatio(s, value));

            var quick = new (string label, double val)[]
            {
                ("1/9倍", 1.0 / 9.0), ("1/4倍", 0.25), ("1/2倍", 0.5),
                ("1倍", 1.0), ("2倍", 2.0), ("3倍", 3.0),
                ("4倍", 4.0), ("9倍", 9.0), ("0倍", 0.0),
            };
            for (int rowIdx = 0; rowIdx < 3; rowIdx++)
            {
                var row = UiKit.Row(c.Assessment, "RatioChoices_" + rowIdx, 40f, 6f);
                for (int col = 0; col < 3; col++)
                {
                    var item = quick[rowIdx * 3 + col];
                    UiKit.Button(row, "RatioChoice_" + item.label.Replace("/", "_"), item.label, () => PickRatio(item.val), 18);
                }
            }

            var customRow = UiKit.Row(c.Assessment, "RatioCustomRow", 42f, 6f);
            var field = CreateTextField(customRow, "AnswerInput", draftRatio, "直接入力（例：1/4 または 0.25）", v => draftRatio = v);
            var err = Label(c.Assessment, "InputError", "", 16);
            err.color = UiKit.WarningColor;
            var btn = UiKit.Button(customRow, "SubmitAnswer", "入力値で確定", () =>
            {
                if (!TryParseRatio(field.text, out var val))
                {
                    UiKit.SetWrapped(err, "数値または分数（例：1/4、0.25）を入力してください。まだ採点していません。");
                    return;
                }
                PickRatio(val);
            }, 17);
            var ble = btn.gameObject.AddComponent<LayoutElement>();
            ble.preferredWidth = 150f;
            ble.flexibleWidth = 0f;
        }

        private void DrawReactionQuestion(LearningRenderContext c, GuidedCoulombScenario s)
        {
            Label(c.Assessment, "QuestionPrompt", "左右それぞれの電荷が受ける力の向きと、2つの力の大きさを選んで確定してください。", 19);

            var leftRow = UiKit.Row(c.Assessment, "ReactionLeftRow", 40f, 6f);
            var lTitle = UiKit.Label(leftRow, "LeftTitle", "q1（左）の向き", 16, UiKit.SubTextColor, TextAnchor.MiddleLeft);
            lTitle.gameObject.AddComponent<LayoutElement>().preferredWidth = 130f;
            lTitle.GetComponent<LayoutElement>().flexibleWidth = 0f;
            var lLeft = UiKit.Button(leftRow, "ReactLeft_Neg", "← 左向き", () => { draftLeftDir = -1; RefreshReactionSelection(c); }, 17);
            var lZero = UiKit.Button(leftRow, "ReactLeft_Zero", "力なし (0)", () => { draftLeftDir = 0; RefreshReactionSelection(c); }, 17);
            var lRight = UiKit.Button(leftRow, "ReactLeft_Pos", "右向き →", () => { draftLeftDir = 1; RefreshReactionSelection(c); }, 17);
            UiKit.SetSelected(lLeft, draftLeftDir == -1);
            UiKit.SetSelected(lZero, draftLeftDir == 0);
            UiKit.SetSelected(lRight, draftLeftDir == 1);

            var rightRow = UiKit.Row(c.Assessment, "ReactionRightRow", 40f, 6f);
            var rTitle = UiKit.Label(rightRow, "RightTitle", "q2（右）の向き", 16, UiKit.SubTextColor, TextAnchor.MiddleLeft);
            rTitle.gameObject.AddComponent<LayoutElement>().preferredWidth = 130f;
            rTitle.GetComponent<LayoutElement>().flexibleWidth = 0f;
            var rLeft = UiKit.Button(rightRow, "ReactRight_Neg", "← 左向き", () => { draftRightDir = -1; RefreshReactionSelection(c); }, 17);
            var rZero = UiKit.Button(rightRow, "ReactRight_Zero", "力なし (0)", () => { draftRightDir = 0; RefreshReactionSelection(c); }, 17);
            var rRight = UiKit.Button(rightRow, "ReactRight_Pos", "右向き →", () => { draftRightDir = 1; RefreshReactionSelection(c); }, 17);
            UiKit.SetSelected(rLeft, draftRightDir == -1);
            UiKit.SetSelected(rZero, draftRightDir == 0);
            UiKit.SetSelected(rRight, draftRightDir == 1);

            var magRow = UiKit.Row(c.Assessment, "ReactionMagRow", 40f, 6f);
            var mTitle = UiKit.Label(magRow, "MagTitle", "2つの力の大きさ", 16, UiKit.SubTextColor, TextAnchor.MiddleLeft);
            mTitle.gameObject.AddComponent<LayoutElement>().preferredWidth = 130f;
            mTitle.GetComponent<LayoutElement>().flexibleWidth = 0f;
            var mSame = UiKit.Button(magRow, "ReactMag_Same", "同じ大きさ（|F1| = |F2|）", () => { draftEqualMag = true; RefreshReactionSelection(c); }, 17);
            var mDiff = UiKit.Button(magRow, "ReactMag_Diff", "異なる大きさ", () => { draftEqualMag = false; RefreshReactionSelection(c); }, 17);
            UiKit.SetSelected(mSame, draftEqualMag == true);
            UiKit.SetSelected(mDiff, draftEqualMag == false);

            var err = Label(c.Assessment, "InputError", "", 16);
            err.color = UiKit.WarningColor;
            UiKit.Button(UiKit.Row(c.Assessment, "SubmitRow", 44f), "SubmitAnswer", "回答を確定", () =>
            {
                if (!draftLeftDir.HasValue || !draftRightDir.HasValue || !draftEqualMag.HasValue)
                {
                    UiKit.SetWrapped(err, "q1 の向き・q2 の向き・大きさの 3 つをすべて選んでから確定してください。まだ採点していません。");
                    return;
                }
                bool ok = s.GradeReaction(draftLeftDir.Value, draftRightDir.Value, draftEqualMag.Value);
                string mistake = GuidedCoulombMistake.ClassifyReaction(s.After, draftLeftDir.Value, draftRightDir.Value, draftEqualMag.Value);
                EmitGraded(c, ok, mistake);
            }, 19);
        }

        private void RefreshReactionSelection(LearningRenderContext c)
        {
            if (c.Assessment == null) return;
            void Mark(string name, bool selected)
            {
                foreach (var b in c.Assessment.GetComponentsInChildren<Button>())
                    if (b.name == name) UiKit.SetSelected(b, selected);
            }
            Mark("ReactLeft_Neg", draftLeftDir == -1);
            Mark("ReactLeft_Zero", draftLeftDir == 0);
            Mark("ReactLeft_Pos", draftLeftDir == 1);
            Mark("ReactRight_Neg", draftRightDir == -1);
            Mark("ReactRight_Zero", draftRightDir == 0);
            Mark("ReactRight_Pos", draftRightDir == 1);
            Mark("ReactMag_Same", draftEqualMag == true);
            Mark("ReactMag_Diff", draftEqualMag == false);
        }

        private void DrawSiQuestion(LearningRenderContext c, GuidedCoulombScenario s, bool hideAnswerAids)
        {
            string kText = PhysicalConstants.Coulomb.ToString("G10", CultureInfo.InvariantCulture);
            Label(c.Assessment, "QuestionPrompt",
                "定数 k = " + kText + " N·m²/C² を用い、SI 単位に換算した q1・q2・r と力の大きさ |F| を入力してください（指数表記 e 可）。", 18);

            var fQ1 = SiFieldRow(c.Assessment, "SiInput_q1", "q1（C）", draftQ1, hideAnswerAids ? "C 単位" : "例：3e-9", v => draftQ1 = v);
            var fQ2 = SiFieldRow(c.Assessment, "SiInput_q2", "q2（C）", draftQ2, hideAnswerAids ? "C 単位" : "例：-2e-9", v => draftQ2 = v);
            var fR = SiFieldRow(c.Assessment, "SiInput_r", "距離 r（m）", draftR, hideAnswerAids ? "m 単位" : "例：0.05", v => draftR = v);
            var fMag = SiFieldRow(c.Assessment, "SiInput_f", "力の大きさ |F|（N）", draftF, hideAnswerAids ? "N 単位" : "例：2.16e-5", v => draftF = v);

            var err = Label(c.Assessment, "InputError", "", 16);
            err.color = UiKit.WarningColor;
            UiKit.Button(UiKit.Row(c.Assessment, "SubmitRow", 44f), "SubmitAnswer", "回答を確定", () =>
            {
                if (!Number(fQ1.text.Trim(), out var q1) || !Number(fQ2.text.Trim(), out var q2) ||
                    !Number(fR.text.Trim(), out var r) || !Number(fMag.text.Trim(), out var f) || f < 0)
                {
                    UiKit.SetWrapped(err, "4 つの欄すべてに有効な数値（|F| は 0 以上、指数表記可）を入力してください。まだ採点していません。");
                    return;
                }
                bool ok = s.GradeSi(q1, q2, r, f);
                string mistake = GuidedCoulombMistake.ClassifySi(s.After, q1, q2, r, f);
                EmitGraded(c, ok, mistake);
            }, 19);
        }

        private static InputField SiFieldRow(Transform parent, string name, string caption, string initial, string placeholder, Action<string> onChanged)
        {
            var row = UiKit.Row(parent, name + "_Row", 40f, 8f);
            var lbl = UiKit.Label(row, name + "_Label", caption, 16, UiKit.SubTextColor, TextAnchor.MiddleLeft);
            var lle = lbl.gameObject.AddComponent<LayoutElement>();
            lle.preferredWidth = UiKit.Pick(155f, 130f);
            lle.flexibleWidth = 0f;
            return CreateTextField(row, name, initial, placeholder, onChanged);
        }

        private static InputField CreateTextField(Transform parent, string name, string initial, string placeholder, Action<string> onChanged)
        {
            var panel = UiKit.CreatePanel(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UiKit.ButtonColor);
            var ple = panel.gameObject.AddComponent<LayoutElement>();
            ple.flexibleWidth = 1f;
            var field = panel.gameObject.AddComponent<InputField>();
            var ph = UiKit.CreateText("Placeholder", panel.transform, placeholder, 16, new Color(0.58f, 0.65f, 0.75f, 0.85f),
                TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(10f, 2f), new Vector2(-10f, -2f));
            ph.supportRichText = false;
            var text = UiKit.CreateText("InputText", panel.transform, "", 18, UiKit.TextColor,
                TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(10f, 2f), new Vector2(-10f, -2f));
            text.supportRichText = false;
            field.textComponent = text;
            field.placeholder = ph;
            field.targetGraphic = panel;
            field.lineType = InputField.LineType.SingleLine;
            field.text = initial ?? "";
            field.onValueChanged.AddListener(v => onChanged(v));
            return field;
        }

        private static bool TryParseRatio(string text, out double value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var trimmed = text.Trim();
            if (Number(trimmed, out value)) return true;
            var parts = trimmed.Split('/');
            if (parts.Length == 2 && Number(parts[0].Trim(), out var num) && Number(parts[1].Trim(), out var den) && den != 0)
            {
                value = num / den;
                return !double.IsNaN(value) && !double.IsInfinity(value);
            }
            return false;
        }
    }
}
