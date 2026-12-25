using System.Collections.Generic;
using ILW.DiagramBoard;
using ILW.ExperimentUI;
using ILW.LearningUI;
using ILW.Learning.Core;
using ILW.Lessons.Eng.Electric;
using TMPro;
using UnityEngine;

namespace ILW.LessonViews.Eng.Electric
{
    /// <summary>「交流回路とインピーダンス」の図：電流を横に置いたフェーザ図と、R・L・C の直列回路。長さは実効値。</summary>
    [LessonView(ImpedanceLesson.IdText)]
    public sealed class ImpedanceView : DiagramLabView
    {
        private static readonly Color Rc = DiagramStage.Orange, Lc = CircuitSymbols.Green, Cc = DiagramStage.Sky, Vc = DiagramStage.Mark;

        protected override void Draw(object result, bool answers)
        {
            var r = (ImpedanceResult)result;
            Board.Clear();
            Circuit(r, answers);
            if (answers) Phasors(r);
            else Board.Text("Unknown", "?", new Vector2(-1.35f, 0f), 0.5f, DiagramStage.Faint);
        }

        private void Phasors(ImpedanceResult r)
        {
            var m = r.Model;
            float vr = (float)m.ResistorVoltage, vl = (float)m.InductorVoltage, vc = (float)m.CapacitorVoltage;
            // 右に V_R、そこから上に V_L、下に V_C。全体が枠に入る大きさにする
            float top = Mathf.Max(vl, 0f), low = Mathf.Min(vl - vc, 0f), tall = Mathf.Max(top - low, 1e-6f);
            var scale = Mathf.Min(2.0f / vr, 2.9f / tall);
            var origin = new Vector2(-2.5f, -(top + low) / 2f * scale - 0.1f);
            Vector2 corner = origin + Vector2.right * vr * scale, up = corner + Vector2.up * vl * scale, tip = corner + Vector2.up * (vl - vc) * scale;
            Board.Line("Axis", origin, origin + Vector2.right * 2.25f, DiagramStage.Faint, 0.012f);
            Board.Text("Axis_text", Lab.Text("board.current"), origin + new Vector2(2.28f, 0f), 0.14f, DiagramStage.Faint, TextAlignmentOptions.Left, 0.5f);
            Board.Arrow("VR", origin, corner, Rc, 0.04f);
            // V_C は V_L と重なるので、少し右にずらして描く
            var shift = r.HasL && r.HasC ? Vector2.right * 0.13f : Vector2.zero;
            if (r.HasL) Board.Arrow("VL", corner, up, Lc, 0.04f);
            if (r.HasC) Board.Arrow("VC", up + shift, tip + shift, Cc, 0.04f);
            // 横に重なるとき（抵抗だけ・共振）は、V_R の矢印の下にずらして両方見せる
            var down = Mathf.Abs(vl - vc) * scale < 0.1f ? Vector2.down * 0.13f : Vector2.zero;
            Board.Arrow("V", origin + down, tip + down, Vc, 0.045f);
            if (Mathf.Abs(vl - vc) * scale > 0.12f && vr * scale > 0.25f)
            {
                var radius = Mathf.Min(0.42f, vr * scale * 0.5f);
                var points = new List<Vector2>();
                for (var i = 0; i <= 16; i++) { var a = (float)m.Phase * i / 16f; points.Add(origin + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius); }
                Board.Path("Phi", points, DiagramStage.Ink, 0.018f, false);
                var half = (float)m.Phase / 2f;
                Board.Text("Phi_text", "φ", origin + new Vector2(Mathf.Cos(half), Mathf.Sin(half)) * (radius + 0.13f), 0.17f);
            }
        }

        private void Circuit(ImpedanceResult r, bool answers)
        {
            var m = r.Model;
            const float left = 0.75f, right = 2.45f, top = 1.55f, bottom = 0.55f;
            Board.AcSource("Source", new Vector2(left, bottom), new Vector2(left, top), Vc);
            var parts = new List<string> { "R" };
            if (r.HasL) parts.Add("L");
            if (r.HasC) parts.Add("C");
            var step = (right - left) / parts.Count;
            for (var i = 0; i < parts.Count; i++)
            {
                Vector2 a = new Vector2(left + step * i, top), b = new Vector2(left + step * (i + 1), top);
                var (color, text) = parts[i] == "R" ? (Rc, Quantity.Plain(m.R) + " Ω") : parts[i] == "L" ? (Lc, Quantity.Plain(m.L * 1e3) + " mH") : (Cc, Quantity.Plain(m.C.Value * 1e6) + " μF");
                if (parts[i] == "R") Board.Resistor("R", a, b, color); else if (parts[i] == "L") Board.Inductor("L", a, b, color); else Board.Capacitor("C", a, b, color);
                Board.Text(parts[i] + "_text", text, (a + b) / 2f + Vector2.up * 0.3f, 0.155f, color, maxWidth: step * 0.96f);
            }
            Board.Wire("Return", DiagramStage.Ink, new Vector2(right, top), new Vector2(right, bottom), new Vector2(left, bottom));
            Board.Text("Source_text", Quantity.Plain(m.Volts) + " V、" + Quantity.Plain(m.Hertz) + " Hz", new Vector2(left + 0.3f, (top + bottom) / 2f), 0.165f, Vc, TextAlignmentOptions.Left, 1.3f);

            void Row(string name, string label, double value, float y, Color color)
            {
                Board.Text(name, label, new Vector2(0.75f, y), 0.19f, color, TextAlignmentOptions.Left, 0.9f);
                Board.Text(name + "_value", answers || name == "Row_V" ? Quantity.Si(value, "V") : "?", new Vector2(2.5f, y), 0.19f, color, TextAlignmentOptions.Right, 1.1f);
            }
            var at = 0.2f;
            Row("Row_R", Lab.Text("board.r"), m.ResistorVoltage, at, Rc);
            if (r.HasL) Row("Row_L", Lab.Text("board.l"), m.InductorVoltage, at -= 0.33f, Lc);
            if (r.HasC) Row("Row_C", Lab.Text("board.c"), m.CapacitorVoltage, at -= 0.33f, Cc);
            Row("Row_V", Lab.Text("board.source"), m.Volts, at -= 0.33f, Vc);
            Board.Text("Z", "Z = " + (answers ? Quantity.Si(m.Impedance, "Ω") : "?"), new Vector2(0.75f, at -= 0.42f), 0.19f, align: TextAlignmentOptions.Left, maxWidth: 1.8f);
            Board.Text("I", "I = " + (answers ? Quantity.Si(m.Current, "A") : "?"), new Vector2(0.75f, at -= 0.33f), 0.19f, align: TextAlignmentOptions.Left, maxWidth: 1.8f);
            Board.Text("Angle", "φ = " + (answers ? Quantity.Degrees(m.Phase) : "?"), new Vector2(0.75f, at - 0.33f), 0.19f, align: TextAlignmentOptions.Left, maxWidth: 1.8f);
        }
    }
}
