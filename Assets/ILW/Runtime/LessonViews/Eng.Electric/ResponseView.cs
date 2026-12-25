using System.Linq;
using ILW.DiagramBoard;
using ILW.ExperimentUI;
using ILW.LearningUI;
using ILW.Learning.Core;
using ILW.Lessons.Eng.Electric;
using TMPro;
using UnityEngine;

namespace ILW.LessonViews.Eng.Electric
{
    /// <summary>「周波数応答とフィルタ」の図：RC の回路（出力を取る場所）・振幅の棒・入力と出力の波形。</summary>
    [LessonView(ResponseLesson.IdText)]
    public sealed class ResponseView : DiagramLabView
    {
        private static readonly Color In = DiagramStage.Sky, Out = DiagramStage.Orange;

        protected override void Draw(object result, bool answers)
        {
            var r = (ResponseResult)result;
            Board.Clear();
            Circuit(r);
            Bars(r, answers);
            Waves(r, answers);
        }

        private void Circuit(ResponseResult r)
        {
            var m = r.Model;
            const float left = -2.15f, node = -0.35f, right = 0.45f, top = 1.45f, bottom = 0.3f;
            Vector2 a = new Vector2(left, top), n = new Vector2(node, top), g = new Vector2(node, bottom);
            Board.AcSource("Source", new Vector2(left, bottom), a, In);
            Board.Text("In", Lab.Text("board.in"), new Vector2(left - 0.27f, (top + bottom) / 2f), 0.17f, In, TextAlignmentOptions.Right, 0.4f);
            string ohm = Quantity.Si(m.R, "Ω"), farad = Quantity.Si(m.C, "F");
            if (m.HighPass) { Board.Capacitor("C", a, n, DiagramStage.Ink); Board.Resistor("R", n, g, DiagramStage.Ink); }
            else { Board.Resistor("R", a, n, DiagramStage.Ink); Board.Capacitor("C", n, g, DiagramStage.Ink); }
            Board.Text("Series_text", m.HighPass ? farad : ohm, new Vector2((left + node) / 2f, top + 0.3f), 0.17f, maxWidth: 1.4f);
            Board.Text("Shunt_text", m.HighPass ? ohm : farad, new Vector2(node - 0.26f, (top + bottom) / 2f), 0.17f, align: TextAlignmentOptions.Right, maxWidth: 0.9f);
            Board.Wire("Ground", DiagramStage.Ink, new Vector2(left, bottom), new Vector2(right, bottom));
            Board.Wire("OutWire", Out, n, new Vector2(right, top));
            Board.Joint("Node", n, DiagramStage.Ink);
            Board.Joint("GroundNode", g, DiagramStage.Ink);
            Board.Ring("OutA", new Vector2(right + 0.05f, top), 0.05f, Out);
            Board.Ring("OutB", new Vector2(right + 0.05f, bottom), 0.05f, DiagramStage.Ink);
            Board.Text("Out", Lab.Text("board.out"), new Vector2(right + 0.05f, (top + bottom) / 2f), 0.17f, Out, maxWidth: 0.6f);
        }

        private void Bars(ResponseResult r, bool answers)
        {
            const float floor = 0.3f, height = 1.15f, width = 0.36f, x0 = 1.35f, x1 = 2.15f;
            var g = height * (float)r.Model.Gain(r.Hertz);
            Board.Line("Bars_floor", new Vector2(x0 - 0.35f, floor), new Vector2(x1 + 0.35f, floor), DiagramStage.Faint);
            Board.Box("Bar_in", new Vector2(x0, floor + height / 2f), new Vector2(width, height), In);
            if (answers && g > 0.004f) Board.Box("Bar_out", new Vector2(x1, floor + g / 2f), new Vector2(width, g), Out);
            Board.Text("Bar_in_text", "1", new Vector2(x0, floor + height + 0.15f), 0.18f, In);
            Board.Text("Bar_out_text", answers ? ResponseLesson.Ratio(r.Model.Gain(r.Hertz)) : "?", new Vector2(x1, floor + (answers ? g : 0f) + 0.15f), 0.18f, Out, maxWidth: 1f);
            Board.Text("Bar_in_name", Lab.Text("board.in"), new Vector2(x0, floor - 0.16f), 0.16f, In, maxWidth: 0.7f);
            Board.Text("Bar_out_name", Lab.Text("board.out"), new Vector2(x1, floor - 0.16f), 0.16f, Out, maxWidth: 0.7f);
        }

        /// <summary>入力と出力の 2 周期ぶんの波形（入力の振幅を 1 とする）。</summary>
        private void Waves(ResponseResult r, bool answers)
        {
            const float left = -2.45f, width = 4.9f, mid = -1.15f, height = 0.6f;
            Board.Line("Wave_axis", new Vector2(left, mid), new Vector2(left + width, mid), DiagramStage.Faint, 0.012f);
            Vector2[] Wave(double amplitude, double phase) => Enumerable.Range(0, 121).Select(i => new Vector2(left + width * i / 120f, mid + height * (float)(amplitude * System.Math.Sin(4 * System.Math.PI * i / 120.0 + phase)))).ToArray();
            Board.Path("Wave_in", Wave(1, 0), In, 0.03f, false);
            if (answers) Board.Path("Wave_out", Wave(r.Model.Gain(r.Hertz), r.Model.Phase(r.Hertz)), Out, 0.035f, false);
            Board.Text("Wave_title", Lab.Text("board.wave"), new Vector2(left, -0.37f), 0.16f, DiagramStage.Faint, TextAlignmentOptions.Left, 2.4f);
            Board.Text("Hertz", Quantity.Si(r.Hertz, "Hz"), new Vector2(left + width, -0.37f), 0.18f, DiagramStage.Mark, TextAlignmentOptions.Right, 1.6f);
            if (answers) Board.Text("Shift", Lab.Text(r.Model.HighPass ? "board.lead" : "board.lag").Replace("{a}", Quantity.Degrees(System.Math.Abs(r.Model.Phase(r.Hertz)))), new Vector2(0f, -1.92f), 0.17f, Out, maxWidth: 4.6f);
        }
    }
}
