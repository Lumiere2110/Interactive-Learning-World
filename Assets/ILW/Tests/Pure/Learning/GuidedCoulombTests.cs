using System;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using ILW.Lessons.Physics.Electrostatics;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    public sealed class GuidedCoulombTests
    {
        [Test]
        public void 10ステップの計算とSI採点は既存結果を正本にする()
        {
            var d = LessonTestData.Load(CoulombLesson.IdText);
            var c = GuidedCoulombContent.Parse(d);
            Assert.AreEqual(10, c.Definition.Steps.Count);
            Assert.IsTrue(c.Scenarios["sign"].GradeDirection(Interaction.Attract));
            Assert.IsTrue(c.Scenarios["zero"].GradeDirection(Interaction.None));
            Assert.IsTrue(c.Scenarios["zero"].GradeRatio(0));
            Assert.IsTrue(c.Scenarios["charge"].GradeRatio(2));
            Assert.IsTrue(c.Scenarios["distance"].GradeRatio(0.25));
            Assert.IsFalse(c.Scenarios["distance"].GradeRatio(0.5));
            var sample = c.Scenarios["si"];
            var r = sample.After;
            Assert.IsTrue(sample.GradeSi(r.Q1,r.Q2,r.Distance,r.Magnitude));
            Assert.IsFalse(sample.GradeSi(3,-2,5,r.Magnitude));
            Assert.IsFalse(sample.GradeSi(r.Q1,r.Q2,r.Distance,double.NaN));
            Assert.IsTrue(c.Scenarios["reaction"].GradeReaction(1,-1,true));
            Assert.IsFalse(c.Scenarios["reaction"].GradeReaction(1,1,true));
            var session = new LessonSession(new CoulombLesson(), d, new LessonContext());
            try
            {
                Assert.IsTrue(c.Scenarios["distance"].Apply(session, false).Accepted);
                Assert.IsTrue(c.Scenarios["distance"].Apply(session, true).Accepted);
                Assert.AreEqual(20,session.Snapshot.ResultAs<CoulombResult>().Setting.R);
            }
            finally { session.End(); }
        }
        [Test]
        public void 最終問題の向き倍率作用反作用は異なる設定を含む()
        {
            var c = GuidedCoulombContent.Parse(LessonTestData.Load(CoulombLesson.IdText));
            Assert.AreEqual(3,c.Candidates("direction").Select(s => s.After.Kind).Distinct().Count());
            Assert.AreEqual(3,c.Candidates("ratio").Select(s => s.Comparison.RatioText).Distinct().Count());
            Assert.IsTrue(c.Candidates("reaction").Any(s => s.GradeReaction(-1,1,true)));
            Assert.IsTrue(c.Candidates("reaction").Any(s => s.GradeReaction(1,-1,true)));
            Assert.IsTrue(c.Candidates("reaction").Any(s => s.GradeReaction(0,0,true)));
        }
        [TestCase("{\"adapter\":\"coulomb\",\"setting\":{\"q1\":1,\"q2\":2,\"r\":0}}")]
        [TestCase("{\"adapter\":\"coulomb\",\"setting\":{\"q1\":1,\"q2\":2,\"r\":30},\"change\":\"DistanceDouble\"}")]
        public void 距離0または範囲外変化を拒否する(string json) =>
            Assert.Throws<FormatException>(() => GuidedCoulombScenario.Parse(JsonValue.Parse(json)));
    }
}
