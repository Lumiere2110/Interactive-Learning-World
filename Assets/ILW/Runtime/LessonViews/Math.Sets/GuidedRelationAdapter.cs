using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core.Guided;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using ILW.Visualization.Graph;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LessonViews.Math.Sets
{
    /// <summary>
    /// 同じ関係モデルから順序対チップ・関係行列・高精細有向グラフを同期投影する。
    /// 四性質の理由・推移律の2ホップ経路・Warshall中継点・同値類の島形成を可視化し、
    /// 初学者が区切り記号なしで直感的に回答できる選択式UIを提供する。
    /// </summary>
    public sealed class GuidedRelationAdapter : GuidedPilotAdapter<GuidedRelationScenario, GuidedRelationState>
    {
        private static readonly Color ChalkCream = new Color(0.96f, 0.94f, 0.86f, 1f);
        private static readonly Color CardSimBg = new Color(0.12f, 0.18f, 0.27f, 0.95f);
        private static readonly Color CardBoardBg = new Color(0.07f, 0.27f, 0.22f, 0.95f);
        private static readonly Color TwoHopColor = new Color(0.24f, 0.84f, 0.94f, 1f);
        private static readonly Color ViolationRed = new Color(0.92f, 0.30f, 0.30f, 1f);
        private static readonly Color AddedGreen = new Color(0.20f, 0.76f, 0.43f, 1f);
        private static readonly Color CheckedGold = new Color(0.95f, 0.75f, 0.18f, 1f);

        private readonly GuidedRelationSource relation;
        private string trackedStepId;
        private BinaryRelation stepInitialRelation;

        public GuidedRelationAdapter(GuidedRelationContent content) : this(new GuidedRelationSource(content)) { }
        private GuidedRelationAdapter(GuidedRelationSource source) : base(source) { relation = source; }

        public GuidedRelationState CurrentState => relation.Current;

        private static string Pair(Universe s, OrderedPair p) => GuidedRelationVisuals.PairText(s, p);
        private static string Pairs(BinaryRelation r) => "{" + string.Join(", ", r.Pairs.Select(p => Pair(r.Carrier, p))) + "}";

        protected override void DrawModel(LearningRenderContext c, GuidedRelationState state, int position, bool mask, Dictionary<string, RectTransform> focus)
        {
            bool board = c.State.Presentation == PresentationStyle.Blackboard;
            bool compact = UiKit.SmallScreen;

            var result = state.Result;
            bool check = c.Frame.Phase == LearningPhase.Check && !c.AllowsFreeOperation;
            if (mask || check) position = 0;
            // 説明を出さない問題の間は図を詰め、回答欄が画面に入るようにする
            UiKit.Height(c.Model, mask || check ? UiKit.Pick(300f, 212f) : UiKit.Pick(480f, 380f));

            var r = position > 0 && position <= result.TransitiveSteps.Count
                ? result.TransitiveSteps[position - 1].After : result.Relation;
            var id = c.Frame.StepId;
            bool explain = !mask && !check && (c.Frame.Phase == LearningPhase.Reveal ||
                c.Frame.Phase == LearningPhase.Remedy || c.AllowsFreeOperation);

            var property = explain ? FocusProperty(id) : null;
            if (explain && id == "relation.not-symmetric") property = RelationProperty.Antisymmetric;
            if (explain && !property.HasValue && (id.Contains("not-symmetric") || id.Contains("equivalence") ||
                id == "relation.final.properties" || (id.Contains("closure") && position == 0)))
                property = GuidedRelationAssessment.CheckProperties(result)
                    .Where(p => !p.Holds && (!id.Contains("equivalence") || p.Property != RelationProperty.Antisymmetric)
                        && (!id.Contains("closure") || p.Property == RelationProperty.Transitive))
                    .Select(p => (RelationProperty?)p.Property).FirstOrDefault();

            var view = new RelationViewState { Focus = property, ShowSatisfiedWitnesses = explain };
            bool showEquivIslands = false;
            if (position > 0 && !mask)
            {
                view.Mode = RelationViewMode.Closure;
                view.Step = position - 1;
            }
            else if (explain && (state.InspectClasses || id.Contains("classes") ||
                (c.Frame.Phase == LearningPhase.Remedy && id.Contains("classes"))) && result.Equivalence.IsEquivalence)
            {
                view.Mode = RelationViewMode.Equivalence;
                showEquivIslands = true;
            }

            var projection = RelationGraphMapper.Map(result, view);
            var edges = projection.Model.Edges.ToDictionary(e => (e.From, e.To));

            // 1. 集合・順序対テキスト（最終確認でも前提情報として残す）
            var labels = Label(c.Model, "SetLabels", "A = " + r.Carrier + "    R = " + Pairs(r), UiKit.Pick(19, 15));
            labels.color = board ? ChalkCream : UiKit.TextColor;
            focus["labels"] = labels.rectTransform;

            // 1b. 矢印の意味＋操作前後の差分帯（最終確認や Check 回答待ちでは一切出さない）
            if (!c.AllowsFreeOperation && !c.Frame.IsReviewing && trackedStepId != c.Frame.StepId)
            {
                trackedStepId = c.Frame.StepId;
                stepInitialRelation = Source.TryAt(c.Frame.Before, out var initSt) && initSt != null
                    ? initSt.DisplayRelation : state.Result.Relation;
            }
            if (!mask && !check)
            {
                var arrowHelp = Label(c.Model, "ArrowLegend",
                    "矢印の意味：a → b は「a から b への関係 (a,b) ∈ R」（行 a → 列 b のマスが 1）",
                    UiKit.Pick(14, 12));
                arrowHelp.color = board ? ChalkCream : new Color(0.74f, 0.90f, 1f, 1f);

                BinaryRelation prev = null;
                if (Source.TryAt(c.Frame.Before, out var beforeState) && beforeState != null &&
                    !beforeState.DisplayRelation.Equals(r))
                    prev = beforeState.DisplayRelation;
                else if (!c.AllowsFreeOperation && stepInitialRelation != null && !stepInitialRelation.Equals(r))
                    prev = stepInitialRelation;

                if (prev != null && prev.Size == r.Size)
                {
                    var added = r.Pairs.Where(p => !prev.Contains(p)).Select(p => Pair(r.Carrier, p)).ToList();
                    var removed = prev.Pairs.Where(p => !r.Contains(p)).Select(p => Pair(r.Carrier, p)).ToList();
                    var parts = new List<string>();
                    if (added.Count > 0) parts.Add("追加 +" + string.Join(" ", added));
                    if (removed.Count > 0) parts.Add("削除 -" + string.Join(" ", removed));
                    if (parts.Count > 0)
                    {
                        var diffCard = UiKit.CreatePanel("OperationDiffStrip", c.Model, Vector2.zero, Vector2.one,
                            Vector2.zero, Vector2.zero, board ? CardBoardBg : CardSimBg);
                        UiKit.MakeColumn(diffCard.rectTransform, 1f, UiKit.Pick(5, 3));
                        var diffTxt = Label(diffCard.transform, "OperationDiffText",
                            "操作前 → 操作後：" + string.Join(" ／ ", parts), UiKit.Pick(15, 12));
                        diffTxt.color = AddedGreen;
                    }
                }
            }

            // 2. 性質の論理式チップバー（解説・復習・自由実験時に数式と図を同期強調）
            RelationTwoHopPath activeTwoHop = null;
            int? relayNode = null;
            if (!mask && !check && (explain || position > 0))
            {
                if (position > 0)
                {
                    var wStep = result.TransitiveSteps[position - 1];
                    relayNode = wStep.Via;
                    var wPaths = GuidedRelationVisuals.ExtractWarshallPaths(result, position - 1);
                    if (wPaths.Count > 0) activeTwoHop = wPaths[0];
                    else
                    {
                        for (int sIdx = position - 2; sIdx >= 0 && activeTwoHop == null; sIdx--)
                        {
                            var prevPaths = GuidedRelationVisuals.ExtractWarshallPaths(result, sIdx);
                            // 今回は追加が無いので、前の段階で加えた経路を「すでにある」として見せる
                            if (prevPaths.Count > 0)
                                activeTwoHop = new RelationTwoHopPath(prevPaths[0].Start, prevPaths[0].Via, prevPaths[0].End, true, false);
                        }
                    }
                    GuidedAnswerWidgets.FormulaChipBar(c.Model, "RelationFormulaBar", new[]
                    {
                        new GuidedFormulaTerm("via", "中継点 k=" + r.Carrier.LabelOf(wStep.Via), true),
                        new GuidedFormulaTerm("hop1", "(i,k)∈R", true),
                        new GuidedFormulaTerm("hop2", "(k,j)∈R", true),
                        new GuidedFormulaTerm("shortcut", wPaths.Count > 0 ? "⇒ (i,j) 追加" : "今回の追加なし", wPaths.Count > 0)
                    }, focus, board);
                }
                else if (property.HasValue)
                {
                    if (property.Value == RelationProperty.Transitive)
                        activeTwoHop = GuidedRelationVisuals.ExtractTransitiveTwoHop(result);
                    DrawPropertyFormulaChips(c.Model, property.Value, result, focus, board);
                }
                else if (showEquivIslands || id.Contains("equivalence"))
                {
                    var eq = GuidedRelationVisuals.BuildEquivalenceFormation(result);
                    GuidedAnswerWidgets.FormulaChipBar(c.Model, "RelationFormulaBar", new[]
                    {
                        new GuidedFormulaTerm("ref", "反射 " + (eq.Reflexive ? "○" : "×"), eq.Reflexive),
                        new GuidedFormulaTerm("sym", "対称 " + (eq.Symmetric ? "○" : "×"), eq.Symmetric),
                        new GuidedFormulaTerm("tra", "推移 " + (eq.Transitive ? "○" : "×"), eq.Transitive),
                        new GuidedFormulaTerm("eq", eq.IsEquivalence ? "⇒ 同値類 " + eq.Classes.Count + "個" : "⇒ 非同値", eq.IsEquivalence)
                    }, focus, board);
                }
            }

            // 3. 順序対カラー同期チップ（行列セル・グラフ辺と同じ色で対応を明示）
            if (!mask && !check)
                DrawPairChips(c.Model, r, projection.Model.Edges, activeTwoHop, board);

            // 4. 関係行列（左）＋ 高精細有向グラフ（右）
            var projRow = UiKit.Row(c.Model, "RelationProjections", UiKit.Pick(218f, 158f));

            var matCol = UiKit.PlainColumn(projRow, "MatrixPane", 3f);
            var matTitle = Label(matCol, "MatrixHeader", "関係行列 (行 a → 列 b)", UiKit.Pick(14, 12));
            matTitle.color = board ? ChalkCream : UiKit.SubTextColor;
            int n = r.Size;
            float cell = UiKit.Pick(n <= 4 ? 32f : 26f, n <= 4 ? 22f : 18f);
            var matrix = UiKit.Grid(matCol, "RelationMatrix", new Vector2(cell, cell), n + 1, 2);
            var corner = Label(matrix.transform, "Corner", "R", UiKit.Pick(14, 12));
            corner.alignment = TextAnchor.MiddleCenter;
            foreach (var l in r.Carrier.Labels)
            {
                var cl = Label(matrix.transform, "Col", l, UiKit.Pick(15, 12));
                cl.alignment = TextAnchor.MiddleCenter;
            }
            for (int a = 0; a < n; a++)
            {
                var rl = Label(matrix.transform, "Row", r.Carrier.LabelOf(a), UiKit.Pick(15, 12));
                rl.alignment = TextAnchor.MiddleCenter;
                for (int b = 0; b < n; b++)
                {
                    int x = a, y = b;
                    edges.TryGetValue((a, b), out var edge);
                    var button = UiKit.Button(matrix.transform, "Cell_" + a + "_" + b, r.Contains(a, b) ? "1" : "0", () =>
                    {
                        if (c.AllowsFreeOperation) FreeChange(c, () => relation.TogglePair(x, y));
                    }, UiKit.Pick(15, 12));
                    button.interactable = c.AllowsFreeOperation;
                    if (!button.interactable)
                    {
                        var colors = button.colors;
                        colors.disabledColor = Color.white;
                        button.colors = colors;
                    }
                    if (edge != null && edge.Style != EdgeStyle.Normal)
                        UiKit.SetButtonColor(button, EdgeColor(edge.Style));
                    else if (activeTwoHop != null && ((a == activeTwoHop.Start && b == activeTwoHop.Via) ||
                        (a == activeTwoHop.Via && b == activeTwoHop.End)))
                        UiKit.SetButtonColor(button, TwoHopColor);
                    else if (r.Contains(a, b))
                        UiKit.SetSelected(button, true);
                    else if (property == RelationProperty.Reflexive && a == b && !mask && !check)
                        UiKit.SetButtonColor(button, new Color(0.24f, 0.28f, 0.36f, 1f));
                    button.GetComponentInChildren<Text>().color = Readable(button.GetComponent<Image>().color);
                    focus["cell." + a + "." + b] = (RectTransform)button.transform;
                }
            }

            var graphCol = UiKit.PlainColumn(projRow, "GraphPane", 2f);
            var graphTitle = Label(graphCol, "GraphHeader",
                showEquivIslands ? "有向グラフ（同値類の島）" :
                relayNode.HasValue ? "有向グラフ（中継点 " + r.Carrier.LabelOf(relayNode.Value) + "）" :
                "有向グラフ (矢印の図)", UiKit.Pick(14, 12));
            graphTitle.color = board ? ChalkCream : UiKit.SubTextColor;
            var graph = UiKit.CreateRect("DirectedGraph", graphCol, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.Height(graph, UiKit.Pick(194f, 136f));
            DrawGraph(graph, projection.Model, showEquivIslands ? result.Equivalence : null, activeTwoHop, relayNode, compact);
            focus["graph"] = graph;

            // 5. 2ホップ経路 / 同値類形成の視覚バナー
            if (!mask && !check && activeTwoHop != null)
            {
                var card = UiKit.CreatePanel("TwoHopBanner", c.Model, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    board ? CardBoardBg : CardSimBg);
                UiKit.MakeColumn(card.rectTransform, 2f, UiKit.Pick(6, 4));
                var bText = Label(card.transform, "TwoHopText", "2ホップ経路：" + activeTwoHop.Format(r.Carrier), UiKit.Pick(16, 13));
                bText.color = activeTwoHop.ShortcutPresent ? AddedGreen : CheckedGold;
                UiKit.SetWrapped(bText, bText.text);
                focus["twohop"] = card.rectTransform;
            }
            if (!mask && !check && showEquivIslands)
            {
                var eq = GuidedRelationVisuals.BuildEquivalenceFormation(result);
                var eqCard = UiKit.CreatePanel("EquivalenceCard", c.Model, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    board ? CardBoardBg : CardSimBg);
                UiKit.MakeColumn(eqCard.rectTransform, 3f, UiKit.Pick(6, 4));
                var badgeRow = UiKit.Row(eqCard.transform, "EquivalenceBadges", UiKit.Pick(28f, 24f));
                for (int i = 0; i < eq.Classes.Count; i++)
                {
                    var cls = eq.Classes[i];
                    var col = RelationGraphMapper.ClassColors[i % RelationGraphMapper.ClassColors.Length];
                    var pill = UiKit.CreatePanel("ClassPill_" + i, badgeRow, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                        new Color(col.r, col.g, col.b, 0.35f));
                    var pt = UiKit.CreateText("ClassPillText", pill.transform,
                        "類" + (i + 1) + " {" + string.Join(", ", cls.Select(x => r.Carrier.LabelOf(x))) + "}",
                        UiKit.Pick(15, 13), Color.white, TextAnchor.MiddleCenter,
                        Vector2.zero, Vector2.one, new Vector2(4, 0), new Vector2(-4, 0));
                    pt.supportRichText = false;
                }
                focus["equivalence.classes"] = eqCard.rectTransform;
            }

            // 6. 簡潔な結果要約（既存テスト契約を維持：ResultSummary）
            if (!mask && !check && (explain || position > 0))
            {
                var text = new List<string>();
                if (position > 0)
                {
                    var step = result.TransitiveSteps[position - 1];
                    text.Add("Warshall " + position + "/" + result.TransitiveSteps.Count + "：中継点 " +
                        r.Carrier.LabelOf(step.Via) + "（今回追加：" +
                        (step.Added.Count == 0 ? "なし" : string.Join("、", step.Added.Select(p => Pair(r.Carrier, p)))) + "）");
                }
                else if (property.HasValue)
                {
                    var frameInfo = GuidedRelationVisuals.BuildPropertyFrame(result, property.Value);
                    text.Add(frameInfo.Headline + "　" + GuidedRelationVisuals.PropertyFormula(property.Value));
                    text.Add(frameInfo.Detail);
                }
                if (position == 0 && (c.AllowsFreeOperation || id == "relation.identity" || id == "relation.not-symmetric" ||
                    id == "relation.final.properties" || id.Contains("equivalence")))
                {
                    var properties = GuidedRelationAssessment.CheckProperties(result);
                    if (id == "relation.identity" || id == "relation.not-symmetric")
                        properties = properties.Where(p => p.Property == RelationProperty.Symmetric || p.Property == RelationProperty.Antisymmetric).ToArray();
                    else if (id.Contains("equivalence"))
                        properties = properties.Where(p => p.Property != RelationProperty.Antisymmetric).ToArray();
                    text.Add(string.Join("　", properties.Select(p => Name(p.Property) + ":" + (p.Holds ? "成立" : "不成立"))));
                    if (id == "relation.not-symmetric")
                    {
                        var symFrame = GuidedRelationVisuals.BuildPropertyFrame(result, RelationProperty.Symmetric);
                        if (!symFrame.Holds) text.Add("対称律の反例：" + symFrame.Detail);
                    }
                }
                if (view.Mode == RelationViewMode.Equivalence)
                    text.Add("同値類 " + string.Join("、", result.Equivalence.Classes));
                if (text.Count > 0)
                {
                    var summary = Label(c.Model, "ResultSummary", string.Join("\n", text), UiKit.Pick(16, 13));
                    summary.color = board ? ChalkCream : UiKit.TextColor;
                    UiKit.SetWrapped(summary, summary.text);
                }
            }
        }

        private static void DrawPropertyFormulaChips(Transform parent, RelationProperty prop, BinaryRelationResult result,
            Dictionary<string, RectTransform> focus, bool board)
        {
            bool holds = GuidedRelationAssessment.Property(result, prop).Holds;
            GuidedFormulaTerm[] terms;
            switch (prop)
            {
                case RelationProperty.Reflexive:
                    terms = new[]
                    {
                        new GuidedFormulaTerm("prop", "反射律", true),
                        new GuidedFormulaTerm("quant", "∀a∈A", true),
                        new GuidedFormulaTerm("cond", "(a,a)∈R（対角が1）", !holds)
                    };
                    break;
                case RelationProperty.Symmetric:
                    terms = new[]
                    {
                        new GuidedFormulaTerm("prop", "対称律", true),
                        new GuidedFormulaTerm("lhs", "(a,b)∈R", true),
                        new GuidedFormulaTerm("rhs", "⇒ (b,a)∈R（逆向き）", !holds)
                    };
                    break;
                case RelationProperty.Antisymmetric:
                    terms = new[]
                    {
                        new GuidedFormulaTerm("prop", "反対称律", true),
                        new GuidedFormulaTerm("lhs", "(a,b),(b,a)∈R", true),
                        new GuidedFormulaTerm("rhs", "⇒ a=b（双方向不可）", !holds)
                    };
                    break;
                default:
                    terms = new[]
                    {
                        new GuidedFormulaTerm("prop", "推移律", true),
                        new GuidedFormulaTerm("lhs", "(a,b),(b,c)∈R", true),
                        new GuidedFormulaTerm("rhs", "⇒ (a,c)∈R（短絡辺）", !holds)
                    };
                    break;
            }
            GuidedAnswerWidgets.FormulaChipBar(parent, "RelationFormulaBar", terms, focus, board);
        }

        private static void DrawPairChips(Transform parent, BinaryRelation r, IReadOnlyList<GraphEdge> graphEdges,
            RelationTwoHopPath twoHop, bool board)
        {
            var shown = new List<(string label, Color bg)>();
            var edgeLookup = graphEdges.ToDictionary(e => (e.From, e.To));
            foreach (var p in r.Pairs)
            {
                edgeLookup.TryGetValue((p.First, p.Second), out var e);
                Color bg;
                if (e != null && e.Style != EdgeStyle.Normal) bg = EdgeColor(e.Style);
                else if (twoHop != null && (p.Equals(twoHop.FirstHop) || p.Equals(twoHop.SecondHop))) bg = TwoHopColor;
                else bg = board ? new Color(0.11f, 0.34f, 0.27f, 1f) : new Color(0.16f, 0.26f, 0.39f, 1f);
                shown.Add((Pair(r.Carrier, p), bg));
            }
            foreach (var e in graphEdges)
            {
                if (e.Style == EdgeStyle.Missing)
                    shown.Add(("不足 " + Pair(r.Carrier, new OrderedPair(e.From, e.To)), ViolationRed));
            }
            if (shown.Count == 0) return;

            int cap = System.Math.Min(shown.Count, UiKit.Pick(8, 6));
            var row = UiKit.Row(parent, "PairChipBar", UiKit.Pick(28f, 24f));
            int font = UiKit.Pick(14, 12);
            for (int i = 0; i < cap; i++)
            {
                var chip = UiKit.CreatePanel("PairChip_" + i, row, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, shown[i].bg);
                var txt = UiKit.CreateText("PairChipText", chip.transform, shown[i].label, font, Readable(shown[i].bg),
                    TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(3, 0), new Vector2(-3, 0));
                txt.supportRichText = false;
                txt.verticalOverflow = VerticalWrapMode.Overflow;
            }
            if (shown.Count > cap)
            {
                var more = UiKit.Label(row, "PairChipMore", "+" + (shown.Count - cap) + "個", font, UiKit.SubTextColor);
                more.supportRichText = false;
            }
        }

        private static RelationProperty? FocusProperty(string id)
        {
            if (id.Contains("reflexive")) return RelationProperty.Reflexive;
            if (id.Contains("antisymmetric")) return RelationProperty.Antisymmetric;
            if (id.Contains("symmetric") && !id.Contains("not-symmetric")) return RelationProperty.Symmetric;
            if (id.Contains("transitive")) return RelationProperty.Transitive;
            return null;
        }

        /// <summary>黄色や水色の上では、白い文字が読めないので濃い色にする。</summary>
        private static Color Readable(Color background) =>
            0.299f * background.r + 0.587f * background.g + 0.114f * background.b > 0.6f ? new Color(0.06f, 0.08f, 0.12f, 1f) : Color.white;

        private static Color EdgeColor(EdgeStyle style)
        {
            switch (style)
            {
                case EdgeStyle.Missing:
                case EdgeStyle.Violation: return ViolationRed;
                case EdgeStyle.Added: return AddedGreen;
                case EdgeStyle.NewlyAdded:
                case EdgeStyle.Checked: return CheckedGold;
                default: return UiKit.ButtonSelectedColor;
            }
        }

        private static void DrawGraph(RectTransform graph, GraphModel model, EquivalenceResult eq,
            RelationTwoHopPath twoHop, int? relayNode, bool compact)
        {
            float radius = compact ? 44f : 66f;
            float nodeR = compact ? 11.5f : 15f;
            float extent = Mathf.Max(RelationGraphMapper.CircleRadius,
                model.Nodes.Max(n => Mathf.Max(Mathf.Abs(n.Position.x), Mathf.Abs(n.Position.y))));
            var points = model.Nodes.Select(n => new Vector2(n.Position.x, n.Position.y) * radius / extent).ToArray();

            if (eq != null && eq.IsEquivalence)
                foreach (var cls in eq.Classes) Spread(points, cls.Elements.ToList(), nodeR * 2f + (compact ? 16f : 24f));

            var nodeSpecs = new List<RelationDiagramGraphic.NodeSpec>(points.Length);
            for (int i = 0; i < points.Length; i++)
            {
                var v = model.Nodes[i];
                bool isRelay = relayNode.HasValue && relayNode.Value == i ||
                    (twoHop != null && !twoHop.ShortcutPresent && twoHop.Via == i);
                nodeSpecs.Add(new RelationDiagramGraphic.NodeSpec
                {
                    Pos = points[i],
                    Fill = v.Style == NodeStyle.Highlight ? UiKit.WarningColor : v.Color,
                    Highlight = v.Style == NodeStyle.Highlight,
                    IsRelay = isRelay
                });
            }

            var edgeSpecs = new List<RelationDiagramGraphic.EdgeSpec>(model.Edges.Count);
            bool anyMissing = false;
            Vector2 firstMissingMid = Vector2.zero;
            foreach (var edge in model.Edges)
            {
                bool missing = edge.Style == EdgeStyle.Missing;
                if (missing && !anyMissing)
                {
                    anyMissing = true;
                    firstMissingMid = (points[edge.From] + points[edge.To]) * 0.5f;
                }
                bool isTwoHopLeg = twoHop != null &&
                    ((edge.From == twoHop.Start && edge.To == twoHop.Via) ||
                     (edge.From == twoHop.Via && edge.To == twoHop.End));
                bool isShortcut = twoHop != null && edge.From == twoHop.Start && edge.To == twoHop.End;
                Color col = edge.Style != EdgeStyle.Normal ? EdgeColor(edge.Style) :
                    isTwoHopLeg ? TwoHopColor : new Color(0.68f, 0.78f, 0.90f, 0.95f);
                edgeSpecs.Add(new RelationDiagramGraphic.EdgeSpec
                {
                    From = edge.From,
                    To = edge.To,
                    Color = col,
                    Missing = missing,
                    Bidirectional = edge.From != edge.To && model.HasEdge(edge.To, edge.From),
                    Emphasized = isTwoHopLeg || isShortcut || edge.Style == EdgeStyle.NewlyAdded || edge.Style == EdgeStyle.Violation
                });
            }

            var clusterSpecs = new List<RelationDiagramGraphic.ClusterSpec>();
            if (eq != null && eq.IsEquivalence)
            {
                for (int c = 0; c < eq.Classes.Count; c++)
                {
                    var elems = eq.Classes[c].Elements.ToList();
                    if (elems.Count == 0) continue;
                    var center = Vector2.zero;
                    foreach (var idx in elems) center += points[idx];
                    center /= elems.Count;
                    float maxDist = 0f;
                    foreach (var idx in elems) maxDist = Mathf.Max(maxDist, Vector2.Distance(center, points[idx]));
                    clusterSpecs.Add(new RelationDiagramGraphic.ClusterSpec
                    {
                        Center = center,
                        Radius = maxDist + nodeR + (compact ? 7f : 11f),
                        Color = RelationGraphMapper.ClassColors[c % RelationGraphMapper.ClassColors.Length]
                    });
                }
            }

            var go = new GameObject("RelationGraphic", typeof(RectTransform), typeof(CanvasRenderer), typeof(RelationDiagramGraphic));
            var grt = (RectTransform)go.transform;
            grt.SetParent(graph, false);
            grt.anchorMin = new Vector2(0.5f, 0.5f);
            grt.anchorMax = new Vector2(0.5f, 0.5f);
            grt.sizeDelta = new Vector2(radius * 2.8f, radius * 2.8f);
            grt.anchoredPosition = Vector2.zero;
            var graphic = go.GetComponent<RelationDiagramGraphic>();
            graphic.raycastTarget = false;
            graphic.SetDiagram(nodeSpecs, edgeSpecs, clusterSpecs, nodeR);

            // 欠落辺の視覚マーカー（既存テスト契約 "MissingEdge" も維持）
            if (anyMissing)
            {
                var mark = UiKit.CreateRect("MissingEdge", graph, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    firstMissingMid - new Vector2(6, 6), firstMissingMid + new Vector2(6, 6));
                mark.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            }

            // 頂点ラベル（円の中央に鮮明に表示）
            int labelFont = compact ? 14 : 17;
            for (int i = 0; i < points.Length; i++)
            {
                var p = points[i];
                var v = model.Nodes[i];
                var nodeRect = UiKit.CreateRect("Vertex_" + i, graph, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    p - new Vector2(nodeR, nodeR), p + new Vector2(nodeR, nodeR));
                var labelColor = v.Style == NodeStyle.Highlight ? new Color(0.08f, 0.10f, 0.14f, 1f) : Color.white;
                var txt = UiKit.CreateText("VertexLabel", nodeRect, v.Label, labelFont, labelColor, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                txt.supportRichText = false;
                txt.verticalOverflow = VerticalWrapMode.Overflow;
                txt.raycastTarget = false;
            }
        }

        // 同じ類の頂点が重なって間の矢印が隠れないよう、横向きに広げる。頂点どうしの間隔は gap 以上にする。
        private static void Spread(Vector2[] points, List<int> elements, float gap)
        {
            if (elements.Count < 2) return;
            var center = Vector2.zero;
            foreach (var i in elements) center += points[i];
            center /= elements.Count;
            var nearest = float.MaxValue;
            for (int i = 0; i < elements.Count; i++)
                for (int j = i + 1; j < elements.Count; j++)
                    nearest = Mathf.Min(nearest, Vector2.Distance(points[elements[i]], points[elements[j]]));
            var scale = nearest < 0.01f ? 1f : Mathf.Max(1f, gap / nearest);
            foreach (var i in elements)
            {
                var d = (points[i] - center) * scale;
                points[i] = center + new Vector2(-d.y, d.x);
            }
        }

        protected override string OperationLabel(LearningPhaseDefinition def, GuidedRelationState state)
        {
            var op = def.Operation;
            if (op["type"].AsString == "set-pair")
            {
                var p = op["pair"].Items;
                return "(" + state.Result.Set.LabelOf((int)p[0].AsNumber) + "," +
                    state.Result.Set.LabelOf((int)p[1].AsNumber) + ") を" + (op["present"].AsBoolean ? "追加" : "削除");
            }
            if (op["type"].AsString == "warshall-all") return "推移閉包の各段階を再生";
            if (op["type"].AsString == "inspect-classes") return "同値類の島を表示";
            return "関係を確かめる";
        }

        protected override void DrawFreeControls(LearningRenderContext c)
        {
            var cur = relation.Current.DisplayRelation;
            var hint = Label(c.Operations, "FreeHint", "自由実験：関係行列のマスを押すと矢印をリアルタイムに切り替えられます。", UiKit.Pick(16, 13));
            hint.color = UiKit.AccentColor;
            GuidedAnswerWidgets.StepperRow(c.Operations, "FreeSize", "集合 A の要素数", cur.Size.ToString(),
                null,
                cur.Size > BinaryRelationLesson.MinSize ? (Action)(() => FreeChange(c, () => relation.ResizeFree(cur.Size - 1))) : null,
                cur.Size < BinaryRelationLesson.MaxSize ? (Action)(() => FreeChange(c, () => relation.ResizeFree(cur.Size + 1))) : null,
                null);
            Choices(c.Operations, "RelationPresets", new[]
            {
                ("空関係", (Action)(() => FreeChange(c, () => relation.SelectScenario("empty")))),
                ("相等", (Action)(() => FreeChange(c, () => relation.SelectScenario("identity")))),
                ("対称", (Action)(() => FreeChange(c, () => relation.SelectScenario("mutual")))),
                ("連鎖", (Action)(() => FreeChange(c, () => relation.SelectScenario("chain")))),
                ("同値", (Action)(() => FreeChange(c, () => relation.SelectScenario("equivalence"))))
            });
        }

        private static string Name(RelationProperty p) => GuidedRelationVisuals.PropertyName(p);

        protected override string Hint(GuidedAssessmentDefinition assessment)
        {
            switch (assessment.EvaluatorId)
            {
                case "relation.element-count": return "A に書かれた異なる頂点の数を数えよう。";
                case "relation.contains-reverse": return "順序対は第1成分が矢印の始点、第2成分が終点。逆向きのマスを探そう。";
                case "relation.reflexive": return "各頂点から自分自身への矢印、または行列の対角を確認しよう。";
                case "relation.symmetric": return "ある矢印に対して逆向きもあるか調べよう。";
                case "relation.antisymmetric": return "異なる2頂点間の両向きの矢印がないか探そう。";
                case "relation.transitive":
                case "relation.transitive-additions": return "2本の矢印で到達できる先に、直接の矢印があるか調べよう。";
                case "relation.is-equivalence":
                case "relation.partition": return "反射律・対称律・推移律を独立に確かめよう。";
                default: return "対称律と反対称律は別の条件。対称でないだけでは反対称とはいえない。";
            }
        }

        protected override string DetailedHint(GuidedAssessmentDefinition assessment)
        {
            switch (assessment.EvaluatorId)
            {
                case "relation.element-count": return "順序対の個数ではなく、集合 A の要素を重複なく数える。";
                case "relation.contains-reverse": return "(a,b) と (b,a) の行・列が交換されることに注意。";
                case "relation.reflexive": return GuidedRelationVisuals.PropertyFormula(RelationProperty.Reflexive) + "。対角以外の1は条件に影響しない。";
                case "relation.symmetric": return GuidedRelationVisuals.PropertyFormula(RelationProperty.Symmetric) + "。行列を対角線で折り返して比較。";
                case "relation.antisymmetric": return GuidedRelationVisuals.PropertyFormula(RelationProperty.Antisymmetric) + "。自己ループは違反ではない。";
                case "relation.transitive":
                case "relation.transitive-additions": return GuidedRelationVisuals.PropertyFormula(RelationProperty.Transitive) + "。閉包では既存の対ではなく不足する対を記録する。";
                case "relation.is-equivalence":
                case "relation.partition": return "3性質すべて成立して初めて類を作れる。各頂点はちょうど1つの類に属する。";
                default: return "相等関係では対称律と反対称律が同時に成立する。異なる頂点の両方向と片方向を別々に確認する。";
            }
        }

        protected override void DrawQuestion(LearningRenderContext c, GuidedRelationState state, GuidedAssessmentDefinition a, Action<bool> submit) =>
            DrawQuestion(c, state, a, (ok, _) => submit(ok));

        protected override void DrawQuestion(LearningRenderContext c, GuidedRelationState state, GuidedAssessmentDefinition a, Action<bool, string> submitWithMistake)
        {
            var r = state.Result;
            switch (a.EvaluatorId)
            {
                case "relation.element-count":
                    DrawElementCountQuestion(c, r, submitWithMistake);
                    break;
                case "relation.properties":
                case "relation.symmetric-antisymmetric":
                    DrawPropertiesMultiSelect(c, r, a.EvaluatorId == "relation.properties", submitWithMistake);
                    break;
                case "relation.transitive-additions":
                    DrawTransitiveAdditionsSelector(c, r, submitWithMistake);
                    break;
                case "relation.partition":
                    DrawPartitionSelector(c, r, submitWithMistake);
                    break;
                default:
                    string prompt = a.EvaluatorId == "relation.contains-reverse" ? "(2,1) は関係に含まれるか。" :
                        a.EvaluatorId == "relation.is-equivalence" ? "同値関係か。" :
                        a.EvaluatorId == "relation.reflexive" ? "反射律は成立するか。" :
                        a.EvaluatorId == "relation.symmetric" ? "対称律は成立するか。" :
                        a.EvaluatorId == "relation.antisymmetric" ? "反対称律は成立するか。" : "推移律は成立するか。";
                    Label(c.Assessment, "BooleanPrompt", prompt, UiKit.Pick(19, 16));
                    Choices(c.Assessment, "BoolChoice", new[]
                    {
                        ("はい（成立）", (Action)(() => submitWithMistake(GuidedRelationAssessment.GradeBoolean(r, a.EvaluatorId, true), null))),
                        ("いいえ（不成立）", (Action)(() => submitWithMistake(GuidedRelationAssessment.GradeBoolean(r, a.EvaluatorId, false), null)))
                    });
                    break;
            }
        }

        private void DrawElementCountQuestion(LearningRenderContext c, BinaryRelationResult r, Action<bool, string> submit)
        {
            // 既存テストの AnswerInput / SubmitAnswer 契約を維持しつつ、初学者向けワンタップ数字ボタンを併設
            var quickRow = UiKit.Row(c.Assessment, "CountQuickRow", UiKit.Pick(36f, 32f));
            var quickLbl = Label(quickRow, "CountQuickLabel", "クイック選択：", UiKit.Pick(15, 13));
            quickLbl.color = UiKit.SubTextColor;
            Input(c.Assessment, "集合 A の要素数を選んで（または入力して）確定",
                s => int.TryParse(s, out var n) ? (bool?)GuidedRelationAssessment.GradeElementCount(r, n) : null,
                ok => submit(ok, null));
            var inputField = c.Assessment.GetComponentsInChildren<InputField>().FirstOrDefault(x => x.name == "AnswerInput");
            for (int v = 1; v <= 6; v++)
            {
                int val = v;
                UiKit.Button(quickRow, "CountChip_" + val, val.ToString(), () =>
                {
                    if (inputField != null) inputField.text = val.ToString();
                }, UiKit.Pick(16, 14));
            }
        }

        private void DrawPropertiesMultiSelect(LearningRenderContext c, BinaryRelationResult r, bool allFour, Action<bool, string> submit)
        {
            var props = allFour
                ? GuidedRelationAssessment.Properties
                : new[] { RelationProperty.Symmetric, RelationProperty.Antisymmetric };
            var options = props.Select(p => (p.ToString(), Name(p))).ToList();
            MultiSelectChoices(c, "PropSelect",
                allFour ? "成立する性質をすべて選んでください（1つもなければ「該当なし」）"
                        : "対称律・反対称律のうち成立するものをすべて選んでください",
                options,
                selected =>
                {
                    var chosen = props.Where(p => selected.Contains(p.ToString())).ToList();
                    bool ok = allFour
                        ? GuidedRelationAssessment.GradeProperties(r, chosen)
                        : GuidedRelationAssessment.GradeSymmetryPair(r, chosen);
                    return new GuidedAnswerResult(ok);
                },
                submit, allowNone: true, perRow: allFour ? 2 : 3, noneLabel: "該当なし");
        }

        private void DrawTransitiveAdditionsSelector(LearningRenderContext c, BinaryRelationResult r, Action<bool, string> submit)
        {
            var candidates = GuidedRelationVisuals.CandidatePairsNotInRelation(r.Relation);
            var options = candidates.Select(p => (p.First + "_" + p.Second, Pair(r.Set, p))).ToList();
            MultiSelectChoices(c, "ClosurePair",
                "推移閉包のために新しく追加が必要な対をすべて選んでください（不要なら「追加なし」）",
                options,
                selected =>
                {
                    var chosen = candidates.Where(p => selected.Contains(p.First + "_" + p.Second)).ToList();
                    return new GuidedAnswerResult(GuidedRelationAssessment.GradeTransitiveAdditions(r, chosen));
                },
                submit, allowNone: true, perRow: UiKit.Pick(4, 3), noneLabel: "追加なし");
        }

        private void DrawPartitionSelector(LearningRenderContext c, BinaryRelationResult r, Action<bool, string> submit)
        {
            Label(c.Assessment, "QuestionPrompt", "同値関係なら各要素を同じ仲間の類へ分け、同値でなければ「非同値」を選んで確定してください。", UiKit.Pick(17, 14));
            string mode = GetDraft("part.mode", "");
            var modeItems = new List<(string id, string label, bool selected, Action onClick)>
            {
                ("non", (mode == "non" ? "[選択] " : "") + "同値関係ではない（非同値）", mode == "non", () =>
                {
                    SetDraft("part.mode", "non");
                    RefreshView(c);
                }),
                ("eq", (mode == "eq" ? "[選択] " : "") + "同値関係として類に分ける", mode == "eq", () =>
                {
                    SetDraft("part.mode", "eq");
                    RefreshView(c);
                })
            };
            GuidedAnswerWidgets.ChoiceGrid(c.Assessment, "PartMode", modeItems, 2);

            int n = r.Set.Size;
            int maxGroups = n; // 全要素が別々の類になる関係（相等など）も答えられるようにする
            if (mode == "eq")
            {
                for (int i = 0; i < n; i++)
                {
                    int elem = i;
                    string key = "part.g." + elem;
                    string cur = GetDraft(key, "");
                    var row = UiKit.Row(c.Assessment, "PartRow_" + elem, UiKit.Pick(36f, 30f));
                    var lbl = Label(row, "PartElemLabel_" + elem, "要素 " + r.Set.LabelOf(elem) + "：", UiKit.Pick(15, 13));
                    lbl.color = UiKit.TextColor;
                    for (int g = 0; g < maxGroups; g++)
                    {
                        int groupIdx = g;
                        bool sel = cur == groupIdx.ToString();
                        var btn = UiKit.Button(row, "PartElem_" + elem + "_G" + groupIdx,
                            (sel ? "[" : "") + "類" + (groupIdx + 1) + (sel ? "]" : ""), () =>
                            {
                                SetDraft(key, groupIdx.ToString());
                                RefreshView(c);
                            }, UiKit.Pick(15, 12));
                        if (sel) UiKit.SetButtonColor(btn, RelationGraphMapper.ClassColors[groupIdx % RelationGraphMapper.ClassColors.Length]);
                    }
                }
            }

            var error = Label(c.Assessment, "InputError", "", UiKit.Pick(16, 13));
            UiKit.Button(UiKit.Row(c.Assessment, "SubmitRow", UiKit.Pick(42f, 36f)), "SubmitAnswer", "回答を確定", () =>
            {
                string m = GetDraft("part.mode", "");
                if (m == "")
                {
                    UiKit.SetWrapped(error, "まず「非同値」か「類に分ける」を選んでください。まだ採点していません。");
                    return;
                }
                if (m == "non")
                {
                    submit(GuidedRelationAssessment.GradePartition(r, false, null), null);
                    return;
                }
                var assignments = new int[n];
                for (int i = 0; i < n; i++)
                {
                    if (!int.TryParse(GetDraft("part.g." + i, ""), out assignments[i]))
                    {
                        UiKit.SetWrapped(error, "すべての要素に類を割り当ててください。まだ採点していません。");
                        return;
                    }
                }
                var groups = GuidedRelationVisuals.BuildPartitionFromAssignments(r.Set, assignments);
                bool ok = groups != null && GuidedRelationAssessment.GradePartition(r, true, groups);
                submit(ok, null);
            }, UiKit.Pick(19, 16));
        }
    }
}
