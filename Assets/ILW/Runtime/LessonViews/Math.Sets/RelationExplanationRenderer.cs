using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core.ModelExplanation;
using ILW.LearningUI;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using ILW.Visualization.Graph;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.LessonViews.Math.Sets
{
    /// <summary>
    /// モデル解説モードの中央ステージへ「集合と二項関係」の動くモデルを大きく描画する専用レンダラー。
    /// すべての判定・閉包・同値類・ハッセ図上界下界は Pure 計算エンジンの結果をそのまま投影する。
    /// </summary>
    internal static class RelationExplanationRenderer
    {
        private static readonly Color ArrowNormal = new Color(0.72f, 0.82f, 0.94f, 1f);
        private static readonly Color CauseCyan = new Color(0.24f, 0.85f, 0.95f, 1f);
        private static readonly Color AddedGold = new Color(0.96f, 0.78f, 0.22f, 1f);
        private static readonly Color AddedGreen = new Color(0.20f, 0.78f, 0.46f, 1f);
        private static readonly Color ViolationRed = new Color(0.93f, 0.30f, 0.30f, 1f);
        private static readonly Color IncompViolet = new Color(0.74f, 0.44f, 0.98f, 1f);

        public static void Render(RectTransform stage, ModelExplanationScene scene, float progress, bool compact)
        {
            var result = RelationExplanationCatalog.ResultForScene(
                scene.Id, progress, out var beforeRel, out int warshallStep, out var hasseSubset);
            var u = result.Set;

            var col = UiKit.CreateRect("ExpModelRoot", stage, Vector2.zero, Vector2.one,
                new Vector2(compact ? 6f : 14f, compact ? 4f : 8f),
                new Vector2(compact ? -6f : -14f, compact ? -4f : -8f));
            UiKit.MakeColumn(col, compact ? 3f : 6f, 0);

            // 1. 矢印・線の意味＋操作前後差分バー
            var topRow = UiKit.Row(col, "ExpModelLegendRow", compact ? 24f : 32f);
            bool isHasse = scene.Id == RelationExplanationCatalog.SceneHasseBounds ||
                           scene.Id == RelationExplanationCatalog.SceneIncomparable;
            string legend = isHasse
                ? "線の意味：下から上へたどれるとき a ≤ b（左右に離れ上下にたどれない組は比較不能）"
                : "矢印の意味：a → b は「a から b への関係 (a,b) ∈ R」";
            var legendCard = UiKit.CreatePanel("ExpLegendCard", topRow, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.12f, 0.19f, 0.29f, 0.95f));
            var legendTxt = UiKit.CreateText("ExpLegendText", legendCard.transform, legend, compact ? 12 : 16,
                new Color(0.78f, 0.91f, 1f, 1f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one,
                new Vector2(6, 0), new Vector2(-6, 0));
            legendTxt.supportRichText = false;
            legendTxt.verticalOverflow = VerticalWrapMode.Overflow;

            string diffBadge = BuildDiffBadge(scene.Id, result, beforeRel, warshallStep, hasseSubset);
            if (!string.IsNullOrEmpty(diffBadge))
            {
                var diffCard = UiKit.CreatePanel("ExpDiffCard", topRow, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    new Color(0.18f, 0.28f, 0.20f, 0.96f));
                var diffTxt = UiKit.CreateText("ExpDiffText", diffCard.transform, diffBadge, compact ? 12 : 16,
                    AddedGold, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(6, 0), new Vector2(-6, 0));
                diffTxt.supportRichText = false;
                diffTxt.verticalOverflow = VerticalWrapMode.Overflow;
            }

            // 2. メインの大きな図エリア（左：大きな動くグラフ／ハッセ図、右：同期情報パネル）
            var mainRow = UiKit.CreateRect("ExpMainRow", col, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var mainLe = mainRow.gameObject.AddComponent<LayoutElement>();
            mainLe.flexibleHeight = 1f;
            var hlg = mainRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = compact ? 6f : 12f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            var graphFrame = UiKit.CreatePanel("ExpHeroGraph", mainRow, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.07f, 0.11f, 0.17f, 1f));
            var gLe = graphFrame.gameObject.AddComponent<LayoutElement>();
            gLe.flexibleWidth = 1.65f;

            var sideFrame = UiKit.CreatePanel("ExpHeroInfo", mainRow, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.10f, 0.16f, 0.24f, 0.96f));
            var sLe = sideFrame.gameObject.AddComponent<LayoutElement>();
            sLe.flexibleWidth = 1f;
            UiKit.MakeColumn(sideFrame.rectTransform, compact ? 3f : 6f, compact ? 6 : 10);

            // 場面ごとに既存の RelationGraphMapper / HasseSubsetAnalysis をそのまま投影
            HasseSubsetResult subsetInfo = null;
            RelationGraph rg;
            int? relayNode = null;
            RelationTwoHopPath twoHop = null;
            float animGrow = 1f;

            if (isHasse)
            {
                rg = RelationGraphMapper.MapHasseWithSubset(result, hasseSubset, out subsetInfo);
            }
            else if (scene.Id == RelationExplanationCatalog.SceneClosure)
            {
                rg = RelationGraphMapper.Map(result, new RelationViewState
                {
                    Mode = RelationViewMode.Closure,
                    Closure = ClosureKind.Transitive,
                    Step = warshallStep
                });
                relayNode = result.TransitiveSteps[warshallStep].Via;
                var wPaths = GuidedRelationVisuals.ExtractWarshallPaths(result, warshallStep);
                if (wPaths.Count > 0)
                {
                    twoHop = wPaths[0];
                    // 追加辺が 0→1 で伸びる演出
                    animGrow = Mathf.Clamp01((progress - 0.33f) / 0.32f);
                }
            }
            else if (scene.Id == RelationExplanationCatalog.SceneEquivalence)
            {
                rg = RelationGraphMapper.Map(result, new RelationViewState { Mode = RelationViewMode.Equivalence });
            }
            else if (scene.Id == RelationExplanationCatalog.SceneProperties)
            {
                rg = RelationGraphMapper.Map(result, new RelationViewState
                {
                    Mode = RelationViewMode.Relation,
                    Focus = RelationProperty.Symmetric,
                    ShowSatisfiedWitnesses = true
                });
                if (progress >= 0.55f) animGrow = Mathf.Clamp01((progress - 0.55f) / 0.25f);
            }
            else
            {
                rg = RelationGraphMapper.Map(result, new RelationViewState { Mode = RelationViewMode.Relation });
                if (progress >= 0.35f) animGrow = Mathf.Clamp01((progress - 0.35f) / 0.35f);
            }

            DrawHeroDiagram(graphFrame.rectTransform, rg.Model,
                scene.Id == RelationExplanationCatalog.SceneEquivalence ? result.Equivalence : null,
                subsetInfo, scene.Id == RelationExplanationCatalog.SceneIncomparable,
                beforeRel, twoHop, relayNode, animGrow, compact, isHasse);

            DrawSideDetails(sideFrame.rectTransform, scene.Id, result, beforeRel, warshallStep, subsetInfo, twoHop, compact);
        }

        private static string BuildDiffBadge(string sceneId, BinaryRelationResult r, BinaryRelation beforeRel,
            int warshallStep, int[] hasseSubset)
        {
            if (sceneId == RelationExplanationCatalog.SceneHasseBounds && hasseSubset != null)
                return "選択中 S = {" + string.Join(", ", hasseSubset.Select(i => r.Set.LabelOf(i))) + "}";
            if (sceneId == RelationExplanationCatalog.SceneIncomparable)
                return "比較不能な組：(2, 3)（上下にたどれない）";
            if (sceneId == RelationExplanationCatalog.SceneClosure && warshallStep >= 0)
            {
                var step = r.TransitiveSteps[warshallStep];
                return "中継点 k=" + r.Set.LabelOf(step.Via) + "：追加 " +
                    (step.Added.Count == 0 ? "なし" : string.Join(" ", step.Added.Select(p => GuidedRelationVisuals.PairText(r.Set, p))));
            }
            if (beforeRel != null)
            {
                var added = r.Relation.Pairs.Where(p => !beforeRel.Contains(p)).ToList();
                var removed = beforeRel.Pairs.Where(p => !r.Relation.Contains(p)).ToList();
                if (added.Count > 0)
                    return "操作前 → 操作後：追加 +" + string.Join(" ", added.Select(p => GuidedRelationVisuals.PairText(r.Set, p)));
                if (removed.Count > 0)
                    return "操作前 → 操作後：削除 -" + string.Join(" ", removed.Select(p => GuidedRelationVisuals.PairText(r.Set, p)));
                return "操作前の状態（これから変化します）";
            }
            return "";
        }

        private static void DrawHeroDiagram(RectTransform parent, GraphModel model, EquivalenceResult eq,
            HasseSubsetResult subset, bool highlightIncomp, BinaryRelation beforeRel,
            RelationTwoHopPath twoHop, int? relayNode, float animGrow, bool compact, bool isHasse)
        {
            float scaleX = compact ? 102f : 190f;
            float scaleY = compact ? 54f : 124f;
            float nodeR = compact ? 14.5f : 23f;

            // バウンディングボックスの中心を (0,0) に揃えて、円形グラフもハッセ図も中央に大きく表示する
            float minX = model.Nodes.Min(n => n.Position.x), maxX = model.Nodes.Max(n => n.Position.x);
            float minY = model.Nodes.Min(n => n.Position.y), maxY = model.Nodes.Max(n => n.Position.y);
            float midX = (minX + maxX) * 0.5f, midY = (minY + maxY) * 0.5f;
            float halfX = Mathf.Max(0.8f, (maxX - minX) * 0.5f);
            float halfY = Mathf.Max(0.8f, (maxY - minY) * 0.5f);
            var points = model.Nodes.Select(n => new Vector2(
                (n.Position.x - midX) / halfX * scaleX,
                (n.Position.y - midY) / halfY * scaleY)).ToArray();

            var nodeSpecs = new List<RelationDiagramGraphic.NodeSpec>(points.Length);
            for (int i = 0; i < points.Length; i++)
            {
                var v = model.Nodes[i];
                bool isRelay = relayNode.HasValue && relayNode.Value == i;
                Color ring = Color.clear;
                if (subset != null && subset.Subset.Contains(i)) ring = Color.white;
                if (highlightIncomp && (i == 1 || i == 2)) ring = IncompViolet;
                nodeSpecs.Add(new RelationDiagramGraphic.NodeSpec
                {
                    Pos = points[i],
                    Fill = v.Color,
                    Highlight = v.Style == NodeStyle.Highlight,
                    IsRelay = isRelay,
                    RingColor = ring
                });
            }

            var edgeSpecs = new List<RelationDiagramGraphic.EdgeSpec>(model.Edges.Count);
            foreach (var e in model.Edges)
            {
                bool missing = e.Style == EdgeStyle.Missing;
                bool isNewFromBefore = beforeRel != null && !missing && !beforeRel.Contains(e.From, e.To);
                bool isCause = e.Style == EdgeStyle.Checked ||
                    (twoHop != null && ((e.From == twoHop.Start && e.To == twoHop.Via) ||
                                        (e.From == twoHop.Via && e.To == twoHop.End)));
                bool isAddedNow = e.Style == EdgeStyle.NewlyAdded || isNewFromBefore;

                Color col = missing || e.Style == EdgeStyle.Violation ? ViolationRed :
                    e.Style == EdgeStyle.NewlyAdded ? AddedGold :
                    isCause ? CauseCyan :
                    isNewFromBefore ? AddedGreen :
                    e.Style == EdgeStyle.Added ? AddedGreen : ArrowNormal;

                if (highlightIncomp && isHasse && ((e.From == 0 && e.To == 1) || (e.From == 1 && e.To == 5)))
                    col = CauseCyan; // 比較可能な鎖 1 ≤ 2 ≤ 6 を青緑で対比強調

                edgeSpecs.Add(new RelationDiagramGraphic.EdgeSpec
                {
                    From = e.From,
                    To = e.To,
                    Color = col,
                    Missing = missing,
                    Bidirectional = e.Directed && e.From != e.To && model.HasEdge(e.To, e.From),
                    Emphasized = isCause || isAddedNow || e.Style == EdgeStyle.Violation ||
                        (highlightIncomp && isHasse && ((e.From == 0 && e.To == 1) || (e.From == 1 && e.To == 5))),
                    Undirected = !e.Directed,
                    DrawRatio = isAddedNow ? Mathf.Max(0.15f, animGrow) : 1f
                });
            }

            var clusters = new List<RelationDiagramGraphic.ClusterSpec>();
            if (eq != null && eq.IsEquivalence)
            {
                for (int c = 0; c < eq.Classes.Count; c++)
                {
                    var elems = eq.Classes[c].Elements.ToList();
                    if (elems.Count == 0) continue;
                    var center = Vector2.zero;
                    foreach (var idx in elems) center += points[idx];
                    center /= elems.Count;
                    float maxD = 0f;
                    foreach (var idx in elems) maxD = Mathf.Max(maxD, Vector2.Distance(center, points[idx]));
                    clusters.Add(new RelationDiagramGraphic.ClusterSpec
                    {
                        Center = center,
                        Radius = maxD + nodeR + (compact ? 8f : 14f),
                        Color = RelationGraphMapper.ClassColors[c % RelationGraphMapper.ClassColors.Length]
                    });
                }
            }

            var incompSpecs = new List<RelationDiagramGraphic.IncomparableSpec>();
            if (subset != null && subset.IncomparablePairsInSubset.Count > 0)
            {
                foreach (var p in subset.IncomparablePairsInSubset)
                    incompSpecs.Add(new RelationDiagramGraphic.IncomparableSpec { A = p.First, B = p.Second, Color = IncompViolet });
            }

            var go = new GameObject("ExpRelationGraphic", typeof(RectTransform), typeof(CanvasRenderer), typeof(RelationDiagramGraphic));
            var grt = (RectTransform)go.transform;
            grt.SetParent(parent, false);
            grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 0.5f);
            grt.sizeDelta = new Vector2(scaleX * 2.6f, scaleY * 2.6f);
            grt.anchoredPosition = Vector2.zero;
            var graphic = go.GetComponent<RelationDiagramGraphic>();
            graphic.raycastTarget = false;
            graphic.SetDiagram(nodeSpecs, edgeSpecs, clusters, nodeR, incompSpecs);

            int labelFont = compact ? 15 : 22;
            for (int i = 0; i < points.Length; i++)
            {
                var p = points[i];
                var v = model.Nodes[i];
                var nr = UiKit.CreateRect("ExpVertex_" + i, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    p - new Vector2(nodeR, nodeR), p + new Vector2(nodeR, nodeR));
                bool darkText = v.Color.r * 0.3f + v.Color.g * 0.6f + v.Color.b * 0.1f > 0.62f;
                var txt = UiKit.CreateText("Label", nr, v.Label, labelFont,
                    darkText ? new Color(0.07f, 0.09f, 0.13f, 1f) : Color.white,
                    TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                txt.supportRichText = false;
                txt.verticalOverflow = VerticalWrapMode.Overflow;
                txt.raycastTarget = false;
            }
        }

        private static void DrawSideDetails(RectTransform side, string sceneId, BinaryRelationResult r,
            BinaryRelation beforeRel, int warshallStep, HasseSubsetResult subset,
            RelationTwoHopPath twoHop, bool compact)
        {
            int titleFont = compact ? 14 : 19;
            int bodyFont = compact ? 12 : 16;

            var h = UiKit.Label(side, "SideTitle", "モデルと定義の対応", titleFont, AddedGold);
            h.supportRichText = false;

            if (subset != null)
            {
                string sup = subset.Supremum.HasValue ? r.Set.LabelOf(subset.Supremum.Value) : "なし";
                string inf = subset.Infimum.HasValue ? r.Set.LabelOf(subset.Infimum.Value) : "なし";
                string max = subset.Maximum.HasValue ? r.Set.LabelOf(subset.Maximum.Value) : "なし";
                string min = subset.Minimum.HasValue ? r.Set.LabelOf(subset.Minimum.Value) : "なし";
                string inc = subset.IncomparablePairsInSubset.Count == 0
                    ? "なし（すべて比較可能）"
                    : string.Join(" ", subset.IncomparablePairsInSubset.Select(p => GuidedRelationVisuals.PairText(r.Set, p)));
                AddInfoLine(side, "HasseS", "選択 S = " + subset.Subset, bodyFont, new Color(0.65f, 0.85f, 1f, 1f));
                AddInfoLine(side, "HasseU", "上界：" + subset.UpperBounds + "　／　上限(sup)：" + sup, bodyFont, AddedGold);
                AddInfoLine(side, "HasseL", "下界：" + subset.LowerBounds + "　／　下限(inf)：" + inf, bodyFont, AddedGreen);
                AddInfoLine(side, "HasseMM", "S の最大元：" + max + "　／　最小元：" + min, bodyFont, UiKit.TextColor);
                AddInfoLine(side, "HasseInc", "比較不能な組：" + inc, bodyFont, IncompViolet);
                if (sceneId == RelationExplanationCatalog.SceneIncomparable)
                    AddInfoLine(side, "HasseCmp", "比較可能な鎖（青緑）：1 ≤ 2 ≤ 6", bodyFont, CauseCyan);
                return;
            }

            if (sceneId == RelationExplanationCatalog.SceneClosure && warshallStep >= 0)
            {
                var step = r.TransitiveSteps[warshallStep];
                AddInfoLine(side, "ClosureStep", "Warshall ステップ " + (warshallStep + 1) + "/" + r.TransitiveSteps.Count +
                    "（中継点 k=" + r.Set.LabelOf(step.Via) + "）", bodyFont, AddedGold);
                AddInfoLine(side, "ClosureCause", twoHop != null
                    ? "追加の原因経路：" + twoHop.Format(r.Set)
                    : "この中継点では新規の 2 ホップ経路なし", bodyFont, CauseCyan);
                AddInfoLine(side, "ClosureAfter", "現在の対：" + FormatPairs(step.After), bodyFont, UiKit.TextColor);
                return;
            }

            if (sceneId == RelationExplanationCatalog.SceneEquivalence)
            {
                var eq = GuidedRelationVisuals.BuildEquivalenceFormation(r);
                AddInfoLine(side, "EqCheck", "反射 " + (eq.Reflexive ? "○" : "×") +
                    "　対称 " + (eq.Symmetric ? "○" : "×") + "　推移 " + (eq.Transitive ? "○" : "×"), bodyFont, AddedGreen);
                AddInfoLine(side, "EqSum", eq.Summary, bodyFont, UiKit.TextColor);
                return;
            }

            if (sceneId == RelationExplanationCatalog.SceneProperties)
            {
                var sym = GuidedRelationVisuals.BuildPropertyFrame(r, RelationProperty.Symmetric);
                AddInfoLine(side, "PropStatus", sym.Headline, bodyFont, sym.Holds ? AddedGreen : ViolationRed);
                AddInfoLine(side, "PropReason", "理由：" + sym.Detail, bodyFont, UiKit.TextColor);
                AddInfoLine(side, "PropPairs", "現在の対：" + FormatPairs(r.Relation), bodyFont, UiKit.SubTextColor);
                return;
            }

            // SceneArrow
            if (beforeRel != null)
                AddInfoLine(side, "BeforePairs", "操作前 R0 = " + FormatPairs(beforeRel), bodyFont, UiKit.SubTextColor);
            AddInfoLine(side, "AfterPairs", "現在 R = " + FormatPairs(r.Relation), bodyFont, AddedGreen);
            AddInfoLine(side, "ArrowNote", "行列では「出発行 a・到着列 b」のマスが 1 になります。", bodyFont, UiKit.TextColor);
        }

        private static void AddInfoLine(Transform parent, string name, string text, int font, Color color)
        {
            var lbl = UiKit.Label(parent, name, text, font, color);
            lbl.supportRichText = false;
            UiKit.SetWrapped(lbl, text);
        }

        private static string FormatPairs(BinaryRelation rel) =>
            "{" + string.Join(", ", rel.Pairs.Select(p => GuidedRelationVisuals.PairText(rel.Carrier, p))) + "}";
    }
}
