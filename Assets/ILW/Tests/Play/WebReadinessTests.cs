using System.Linq;
using ILW.Game;
using ILW.Visualization.Text;
using NUnit.Framework;

namespace ILW.Tests.Play
{
    /// <summary>Web 版（WebGL）でも動くための前提：同梱フォントを使い、教材データを Resources から読む。</summary>
    public class WebReadinessTests
    {
        [Test]
        public void 画面と空間の文字は同梱の日本語フォントを使う()
        {
            Assert.IsNotNull(Fonts.Bundled, "Resources/" + Fonts.BundledFontPath + " が読める");
            Assert.AreSame(Fonts.Bundled, Fonts.Default, "PC のフォントではなく同梱フォント");
            Assert.AreSame(Fonts.Bundled, Fonts.World.sourceFontFile, "空間の文字も同梱フォントから作る");
        }

        [Test]
        public void 教材データはResourcesから読めて問題が無い()
        {
            var c = LessonCatalog.FromResources();
            CollectionAssert.IsEmpty(c.Problems, string.Join("\n", c.Problems));
            CollectionAssert.AreEquivalent(
                new[]
                {
                    "math.sets.binary-relation", "math.logic.propositional", "math.logic.quantifiers-functions", "math.number.modular", "math.counting.basics", "math.probability.bayes", "math.graph.basics", "math.information.codes", "math.language.automata", "info.graph.shortest-path", "eng.circuit.dc", "eng.circuit.theorems", "eng.circuit.transient", "eng.ac.impedance", "eng.ac.response", "eng.semiconductor.diode", "eng.semiconductor.transistor", "eng.semiconductor.opamp", "eng.digital.logic", "math.calculus.limits", "math.calculus.derivative", "math.calculus.extrema", "math.calculus.taylor", "math.calculus.integral", "math.calculus.numerical", "math.calculus.ode", "math.calculus.partial", "math.calculus.double", "info.network.basics", "info.security.risk", "info.security.access", "info.security.incident", "info.security.symmetric", "info.security.publickey", "info.security.firewall", "info.security.web", "info.security.memory",
                    "physics.electrostatics.coulomb", "physics.electrostatics.field", "physics.electrostatics.superposition",
                }.Concat(ILW.EMBuilding.Layout.EMBuildingLayout.FloorLessons.Where(f => f.Key > 1).SelectMany(f => f.Value)),
                c.Lessons.Select(l => l.Id.Value));
        }
    }
}
