using System.Linq;
using ILW.Learning.Core.Guided;
using ILW.Lessons.Physics.Electrostatics;
using ILW.Models.Physics.Electrostatics;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>クーロンの法則ガイドの視覚データ・逆2乗グラフ・誤答分類・復習ルーティングの純C#検証。</summary>
    public sealed class GuidedCoulombVisualAndMistakeTests
    {
        [Test]
        public void 全10ステップの案内情報と強調項が定義されている()
        {
            var catalog = GuidedCoulombContent.Parse(LessonTestData.Load(CoulombLesson.IdText));
            Assert.AreEqual(10, catalog.Definition.Steps.Count);
            int expected = 1;
            foreach (var step in catalog.Definition.Steps)
            {
                var info = GuidedCoulombStepInfo.For(step.Id);
                Assert.AreEqual(expected++, info.Number, step.Id);
                Assert.AreEqual(10, info.Total);
                Assert.IsFalse(string.IsNullOrWhiteSpace(info.Title), step.Id);
                Assert.AreNotEqual(CoulombFormulaTerm.None, info.ActiveTerms, step.Id);
            }
        }

        [Test]
        public void 誤答分類は数式と物理法則の明確なパターンのみ返し復習定義へ接続できる()
        {
            var catalog = GuidedCoulombContent.Parse(LessonTestData.Load(CoulombLesson.IdText));
            var def = catalog.Definition;

            // 符号・向き
            var sign = catalog.Scenarios["sign"]; // (-3, +2, 5) -> Attract
            Assert.IsNull(GuidedCoulombMistake.ClassifyDirection(sign.After, Interaction.Attract));
            Assert.AreEqual(GuidedCoulombMistake.OppositeSign, GuidedCoulombMistake.ClassifyDirection(sign.After, Interaction.Repel));
            Assert.AreEqual(GuidedCoulombMistake.ZeroNonZero, GuidedCoulombMistake.ClassifyDirection(sign.After, Interaction.None));
            Assert.AreEqual("coulomb.mistake.opposite-sign", def.Assessments["coulomb.final.direction.check"].RecoveryFor(GuidedCoulombMistake.OppositeSign));
            Assert.AreEqual("coulomb.mistake.zero-nonzero", def.Assessments["coulomb.final.direction.check"].RecoveryFor(GuidedCoulombMistake.ZeroNonZero));

            // 距離の逆2乗（1/2 を選ぶ典型誤答 → inverse-linear）
            var dist = catalog.Scenarios["distance"]; // r: 10 -> 20, ratio = 1/4
            Assert.IsNull(GuidedCoulombMistake.ClassifyRatio(dist, 0.25));
            Assert.AreEqual(GuidedCoulombMistake.InverseLinear, GuidedCoulombMistake.ClassifyRatio(dist, 0.5));
            Assert.AreEqual(GuidedCoulombMistake.InvertedRatio, GuidedCoulombMistake.ClassifyRatio(dist, 4.0));
            Assert.AreEqual(GuidedCoulombMistake.IgnoredChange, GuidedCoulombMistake.ClassifyRatio(dist, 1.0));
            Assert.IsNull(GuidedCoulombMistake.ClassifyRatio(dist, 0.73)); // 曖昧な数値は原因不明（unknown）へ
            Assert.AreEqual("coulomb.mistake.inverse-linear", def.Assessments["coulomb.final.ratio.check"].RecoveryFor(GuidedCoulombMistake.InverseLinear));

            // 作用・反作用
            var react = catalog.Scenarios["reaction"]; // (+3, -2, 5) -> Attract: F1=+1, F2=-1
            Assert.IsNull(GuidedCoulombMistake.ClassifyReaction(react.After, 1, -1, true));
            Assert.AreEqual(GuidedCoulombMistake.UnequalMagnitude, GuidedCoulombMistake.ClassifyReaction(react.After, 1, -1, false));
            Assert.AreEqual(GuidedCoulombMistake.WrongDirection, GuidedCoulombMistake.ClassifyReaction(react.After, -1, 1, true));
            Assert.AreEqual("coulomb.mistake.unequal-magnitude", def.Assessments["coulomb.final.reaction.check"].RecoveryFor(GuidedCoulombMistake.UnequalMagnitude));

            // SI 単位換算と r² 忘れ
            var si = catalog.Scenarios["si"]; // (+3 nC, -2 nC, 5 cm)
            var r = si.After;
            Assert.IsNull(GuidedCoulombMistake.ClassifySi(r, r.Q1, r.Q2, r.Distance, r.Magnitude));
            Assert.AreEqual(GuidedCoulombMistake.UnitNotConverted, GuidedCoulombMistake.ClassifySi(r, 3, -2, 5, r.Magnitude));
            Assert.AreEqual(GuidedCoulombMistake.ForgotSquare, GuidedCoulombMistake.ClassifySi(r, r.Q1, r.Q2, r.Distance, r.Magnitude * r.Distance));
            Assert.AreEqual("coulomb.mistake.unit-not-converted", def.Assessments["coulomb.final.si.check"].RecoveryFor(GuidedCoulombMistake.UnitNotConverted));
            Assert.AreEqual("coulomb.mistake.forgot-square", def.Assessments["coulomb.final.si.check"].RecoveryFor(GuidedCoulombMistake.ForgotSquare));
        }

        [Test]
        public void 逆2乗グラフは既存の物理計算と一致し基準と現在マーカーが枠内に収まる()
        {
            var catalog = GuidedCoulombContent.Parse(LessonTestData.Load(CoulombLesson.IdText));
            var dist = catalog.Scenarios["distance"];
            var plot = GuidedCoulombPlot.BuildInverseSquare(dist.Before, dist.After, showBefore: true);
            Assert.IsNotNull(plot);
            Assert.AreEqual(2, plot.Markers.Count);
            foreach (var m in plot.Markers)
                Assert.IsTrue(plot.Visible(m), "マーカーがグラフ枠内：" + m.Label);

            // 曲線上のサンプル点が既存 Electrostatics.ForceMagnitude と一致する（単位変換のみ）
            var curve = plot.Series[0];
            Assert.Greater(curve.Points.Count, 50);
            var sample = curve.Points[curve.Points.Count / 2];
            var expectedN = Electrostatics.ForceMagnitude(dist.After.Q1, dist.After.Q2, sample.x * 1e-2);
            double scale = plot.Y.Label.Contains("mN") ? 1e3 : plot.Y.Label.Contains("µN") ? 1e6 : 1e9;
            Assert.AreEqual(expectedN * scale, sample.y, expectedN * scale * 1e-9);

            // 電荷 0 ではグラフを生成しない
            Assert.IsNull(GuidedCoulombPlot.BuildInverseSquare(catalog.Scenarios["zero"].Before, catalog.Scenarios["zero"].After, true));
        }

        [Test]
        public void SI換算と作用反作用の内訳テキストが既存計算結果と一致する()
        {
            var catalog = GuidedCoulombContent.Parse(LessonTestData.Load(CoulombLesson.IdText));
            var b = new GuidedCoulombBreakdown(catalog.Scenarios["si"].After);
            StringAssert.Contains("+3 nC", b.Q1Line);
            StringAssert.Contains("C", b.Q1Line);
            StringAssert.Contains("0.05 m", b.RLine);
            StringAssert.Contains("r²", b.RLine);
            StringAssert.Contains("引力", b.InteractionLabel);
            StringAssert.Contains("|F1| = |F2|", b.ActionReactionEqualNote);

            var zero = new GuidedCoulombBreakdown(catalog.Scenarios["zero"].After);
            StringAssert.Contains("0 N", zero.InteractionLabel);
            StringAssert.Contains("0 N", zero.ActionReactionLine);
        }

        [Test]
        public void 学習ステップに詳細解説キーと意味のある強調対象が設定されている()
        {
            var catalog = GuidedCoulombContent.Parse(LessonTestData.Load(CoulombLesson.IdText));
            var revealsWithDetail = catalog.Definition.Steps
                .SelectMany(s => s.Phases)
                .Count(p => p.Phase == LearningPhase.Reveal && p.DetailKey != null);
            Assert.AreEqual(6, revealsWithDetail, "6つの導入ステップの Reveal に展開式の詳細解説がある");
            Assert.IsTrue(catalog.Definition.Steps.SelectMany(s => s.Phases).Any(p => p.FocusIds.Contains("formula.distance")));
            Assert.IsTrue(catalog.Definition.Steps.SelectMany(s => s.Phases).Any(p => p.FocusIds.Contains("graph.inverse-square")));
            Assert.IsTrue(catalog.Definition.Steps.SelectMany(s => s.Phases).Any(p => p.FocusIds.Contains("reaction.panel")));
            Assert.IsTrue(catalog.Definition.Steps.SelectMany(s => s.Phases).Any(p => p.FocusIds.Contains("si.breakdown")));
        }
    }
}
