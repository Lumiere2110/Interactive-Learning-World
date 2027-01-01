using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ILW.Learning.Core.ModelExplanation;
using ILW.Models.Math.Sets;

namespace ILW.Lessons.Math.Sets
{
    /// <summary>
    /// 集合と二項関係のモデル解説モード用 6 場面カタログ。
    /// すべての数値・性質・閉包・同値類・ハッセ図上界下界は既存 Pure エンジンから生成する。
    /// </summary>
    public static class RelationExplanationCatalog
    {
        public const string SceneArrow = "arrow";
        public const string SceneProperties = "properties";
        public const string SceneClosure = "closure";
        public const string SceneEquivalence = "equivalence";
        public const string SceneHasseBounds = "hasse-bounds";
        public const string SceneIncomparable = "incomparable";

        public static IReadOnlyList<ModelExplanationScene> CreateScenes() => new[]
        {
            new ModelExplanationScene(
                SceneArrow,
                "1. 矢印の意味",
                "矢印 a → b は「a から b への関係 (a,b) ∈ R」を表します。",
                "操作後に (1,2) が追加されても、逆向きの (2,1) は別の対です。",
                4.2f, "Relation", "empty"),
            new ModelExplanationScene(
                SceneProperties,
                "2. 四性質と反例",
                "性質が不成立のときは赤い実線（反例）と赤い破線（不足）で理由を示します。",
                "対称律は逆向き (2,1) の有無、反射律は対角ループ (a,a) の有無を見ます。",
                5.0f, "Relation", "custom"),
            new ModelExplanationScene(
                SceneClosure,
                "3. 推移閉包の経路",
                "1 → 2 → 3 の 2 ホップ経路が原因で、短絡辺 (1,3) が追加されます。",
                "Warshall 法は中継点 k を順に増やし、たどれる対を段階的に補います。",
                5.0f, "Closure", "lt"),
            new ModelExplanationScene(
                SceneEquivalence,
                "4. 同値類の島",
                "反射・対称・推移の 3 条件がそろうと、同じ仲間どうしが島に分かれます。",
                "どの要素もちょうど 1 つの同値類（重ならないグループ）に属します。",
                4.6f, "Equivalence", "mod2"),
            new ModelExplanationScene(
                SceneHasseBounds,
                "5. ハッセ図と上限・下限",
                "割り切り関係で部分集合 S = {2, 3} を選ぶと、上界は {6}、下界は {1} です。",
                "上界の最小が上限 6、下界の最大が下限 1。S の最大元・最小元はありません。",
                5.4f, "Hasse", "divides"),
            new ModelExplanationScene(
                SceneIncomparable,
                "6. 比較不能な元",
                "2 と 3 は上下に線をたどれないため「比較不能」で、大小が定まりません。",
                "1 → 2 → 6 は比較可能ですが、比較不能な組があると最大元が存在しないことがあります。",
                5.2f, "Hasse", "divides")
        };

        private static Universe OneBased(int n) =>
            new Universe(Enumerable.Range(1, n).Select(i => i.ToString(CultureInfo.InvariantCulture)));

        /// <summary>解説場面 ID と進行度 (0..1) から、既存 Pure エンジンで計算したモデル結果を返す。</summary>
        public static BinaryRelationResult ResultForScene(string sceneId, float progress,
            out BinaryRelation beforeRelation, out int warshallStepIndex, out int[] hasseSubset)
        {
            beforeRelation = null;
            warshallStepIndex = -1;
            hasseSubset = null;
            var u3 = OneBased(3);
            var u4 = OneBased(4);
            var u6 = OneBased(6);

            switch (sceneId)
            {
                case SceneArrow:
                {
                    var before = BinaryRelation.FromPairs(u3, new[] { new OrderedPair(0, 0) });
                    var after = progress < 0.35f ? before : before.With(0, 1);
                    beforeRelation = before;
                    return new BinaryRelationResult(after);
                }
                case SceneProperties:
                {
                    // 前半: 対称律不成立 (1,2) のみ / 後半: (2,1) 追加で対称律成立
                    var before = BinaryRelation.FromPairs(u3, new[] { new OrderedPair(0, 1) });
                    var after = progress < 0.55f ? before : before.With(1, 0);
                    beforeRelation = before;
                    return new BinaryRelationResult(after);
                }
                case SceneClosure:
                {
                    var chain = BinaryRelation.FromPairs(u3, new[] { new OrderedPair(0, 1), new OrderedPair(1, 2) });
                    beforeRelation = chain;
                    warshallStepIndex = progress < 0.33f ? 0 : progress < 0.72f ? 1 : 2;
                    return new BinaryRelationResult(chain);
                }
                case SceneEquivalence:
                {
                    var mod2 = RelationPresets.Build("mod2", u4);
                    beforeRelation = BinaryRelation.Identity(u4);
                    return new BinaryRelationResult(progress < 0.25f ? beforeRelation : mod2);
                }
                case SceneHasseBounds:
                {
                    var div = RelationPresets.Build("divides", u6);
                    hasseSubset = progress < 0.25f ? new[] { 1 } : new[] { 1, 2 }; // {2} -> {2, 3}
                    return new BinaryRelationResult(div);
                }
                default:
                {
                    var div = RelationPresets.Build("divides", u6);
                    hasseSubset = new[] { 1, 2 }; // 2 と 3 は比較不能
                    return new BinaryRelationResult(div);
                }
            }
        }
    }
}
