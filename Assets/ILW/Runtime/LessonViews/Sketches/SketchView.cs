using System.Linq;
using ILW.DiagramBoard;
using ILW.ExperimentUI;
using ILW.LearningUI;
using ILW.Lessons.Eng.Electric;
using ILW.Lessons.Info.Security;
using ILW.Lessons.Math.Calculus;
using ILW.Sketches;
using TMPro;
using UnityEngine;

namespace ILW.LessonViews.Sketches
{
    /// <summary>図を教材の側（純C#の Sketch）で決めている教材の画面。教材を足すときは、ID の行を足すだけでよい。</summary>
    [LessonView(DiodeLesson.IdText)]
    [LessonView(TransistorLesson.IdText)]
    [LessonView(OpAmpLesson.IdText)]
    [LessonView(LogicLesson.IdText)]
    [LessonView(LimitsLesson.IdText)]
    [LessonView(DerivativeLesson.IdText)]
    [LessonView(ExtremaLesson.IdText)]
    [LessonView(TaylorLesson.IdText)]
    [LessonView(IntegralLesson.IdText)]
    [LessonView(NumericalLesson.IdText)]
    [LessonView(OdeLesson.IdText)]
    [LessonView(PartialLesson.IdText)]
    [LessonView(DoubleLesson.IdText)]
    [LessonView(InternetLesson.IdText)]
    [LessonView(RiskLesson.IdText)]
    [LessonView(AccessLesson.IdText)]
    [LessonView(IncidentLesson.IdText)]
    [LessonView(SymmetricLesson.IdText)]
    [LessonView(PublicKeyLesson.IdText)]
    [LessonView(FirewallLesson.IdText)]
    [LessonView(WebLesson.IdText)]
    [LessonView(MemoryLesson.IdText)]
    public sealed class SketchView : DiagramLabView
    {
        protected override void Draw(object result, bool answers)
        {
            Board.Clear();
            var s = new Sketch();
            ((ISketchLesson)Lab).Draw(s, result, answers);
            foreach (var i in s.Items) Paint(i);
        }

        public static Color ColorOf(Tone tone)
        {
            switch (tone)
            {
                case Tone.Ink: return DiagramStage.Ink;
                case Tone.Faint: return DiagramStage.Faint;
                case Tone.Cell: return DiagramStage.Cell;
                case Tone.Blue: return DiagramStage.On;
                case Tone.Orange: return DiagramStage.Orange;
                case Tone.Sky: return DiagramStage.Sky;
                case Tone.Green: return CircuitSymbols.Green;
                case Tone.Red: return CircuitSymbols.Red;
                default: return DiagramStage.Mark;
            }
        }

        private void Paint(SketchItem i)
        {
            var p = i.Points.Select(q => new Vector2((float)q.x, (float)q.y)).ToArray();
            var c = ColorOf(i.Tone);
            float w = (float)i.Width, h = (float)i.Height;
            switch (i.Kind)
            {
                case SketchKind.Box: Board.Box(i.Name, p[0], new Vector2(w, h), c, (float)i.Depth); break;
                case SketchKind.Frame: Board.Frame(i.Name, p[0], new Vector2(w, h), c, 0.018f); break;
                case SketchKind.Path: Board.Path(i.Name, p, c, w, i.Head); break;
                case SketchKind.Arrow: Board.Arrow(i.Name, p[0], p[1], c, w); break;
                case SketchKind.Disc: Board.Disc(i.Name, p[0], w, c, 3); break;
                case SketchKind.Ring: Board.Ring(i.Name, p[0], w, c); break;
                case SketchKind.Text: Board.Text(i.Name, i.Text, p[0], h, c, i.Align < 0 ? TextAlignmentOptions.Left : i.Align > 0 ? TextAlignmentOptions.Right : TextAlignmentOptions.Center, w); break;
                case SketchKind.Resistor: Board.Resistor(i.Name, p[0], p[1], c); break;
                case SketchKind.Capacitor: Board.Capacitor(i.Name, p[0], p[1], c); break;
                case SketchKind.Inductor: Board.Inductor(i.Name, p[0], p[1], c); break;
                case SketchKind.Battery: Board.Battery(i.Name, p[0], p[1], c); break;
                case SketchKind.AcSource: Board.AcSource(i.Name, p[0], p[1], c); break;
                case SketchKind.Switch: Board.Switch(i.Name, p[0], p[1], i.Head, c); break;
            }
        }
    }
}
