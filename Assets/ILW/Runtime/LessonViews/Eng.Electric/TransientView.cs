using ILW.DiagramBoard;
using ILW.ExperimentUI;
using ILW.LearningUI;
using ILW.Learning.Core;
using ILW.Lessons.Eng.Electric;
using ILW.Models.Eng.Signals;
using TMPro;
using UnityEngine;

namespace ILW.LessonViews.Eng.Electric
{
    /// <summary>「過渡現象」の図：切りかえスイッチの回路・たまり具合の目盛り・エネルギーの内わけの棒。</summary>
    [LessonView(TransientLesson.IdText)]
    public sealed class TransientView : DiagramLabView
    {
        protected override void Draw(object result, bool answers)
        {
            var r = (TransientResult)result;
            Board.Clear();
            Circuit(r, answers);
            Level(r, answers);
            Energy(r, answers);
        }

        private void Circuit(TransientResult r, bool answers)
        {
            var m = r.Model;
            const float top = 1.15f, bottom = -0.35f, left = -2.2f, right = 0.75f;
            Color live = DiagramStage.Ink, idle = DiagramStage.Faint, part = m.IsCapacitor ? DiagramStage.Sky : CircuitSymbols.Green;
            // 切りかえスイッチ：上の接点は電源、下の接点は電源を通らない道
            Vector2 pivot = new Vector2(-0.95f, top), supply = new Vector2(-1.45f, top + 0.25f), around = new Vector2(-1.45f, top - 0.25f);
            Board.Battery("Source", new Vector2(left, bottom), new Vector2(left, supply.y), m.Driven ? DiagramStage.Orange : idle);
            Board.Text("Source_text", Quantity.Plain(m.E) + " V", new Vector2(left + 0.28f, 0.52f), 0.17f, m.Driven ? DiagramStage.Orange : idle, TextAlignmentOptions.Left, 0.5f);
            Board.Wire("SourceWire", m.Driven ? live : idle, new Vector2(left, supply.y), supply);
            Board.Wire("AroundWire", m.Driven ? idle : live, around, new Vector2(around.x, bottom));
            foreach (var (name, at) in new[] { ("ContactA", supply), ("ContactB", around), ("Pivot", pivot) }) Board.Disc(name, at, 0.045f, live);
            Board.Line("Switch", pivot, m.Driven ? supply : around, DiagramStage.Mark, 0.04f, 3);
            Board.Resistor("R", pivot, new Vector2(right, top), live);
            Board.Text("R_text", Quantity.Si(m.R, "Ω"), new Vector2((pivot.x + right) / 2f, top + 0.24f), 0.17f, maxWidth: 1.2f);
            Vector2 a = new Vector2(right, top), b = new Vector2(right, bottom);
            if (m.IsCapacitor) Board.Capacitor("Storage", a, b, part); else Board.Inductor("Storage", a, b, part);
            Board.Text("Storage_text", Quantity.Si(m.Storage, m.IsCapacitor ? "F" : "H"), new Vector2(right - 0.27f, 0.4f), 0.17f, part, TextAlignmentOptions.Right, 0.9f);
            Board.Wire("Ground", m.Driven ? live : idle, new Vector2(left, bottom), new Vector2(around.x, bottom));
            Board.Wire("Return", live, new Vector2(around.x, bottom), b);
            Board.Text("Title", Lab.Text("board.state." + (int)m.Kind), new Vector2(-0.6f, 1.84f), 0.22f, DiagramStage.Faint, maxWidth: 3.8f);
            var i = m.Current(r.Time);
            if (answers) Board.Flow("I", new Vector2((pivot.x + right) / 2f, top - 0.26f), Vector2.right, i, DiagramStage.Mark);
            Board.Text("I_text", "i = " + (answers ? Quantity.Si(i, "A") : "?"), new Vector2((pivot.x + right) / 2f, top - 0.46f), 0.18f, DiagramStage.Mark, maxWidth: 1.4f);
        }

        /// <summary>急に変わらない量（コンデンサの電圧・コイルの電流）が、満ちた値の何割か。</summary>
        private void Level(TransientResult r, bool answers)
        {
            var m = r.Model;
            const float x = 1.95f, low = -0.3f, height = 1.6f, width = 0.5f;
            var color = m.IsCapacitor ? DiagramStage.Sky : CircuitSymbols.Green;
            var unit = m.IsCapacitor ? "V" : "A";
            var h = height * (float)(m.State(r.Time) / m.StateFull);
            if (answers && h > 0.004f) Board.Box("Level", new Vector2(x, low + h / 2f), new Vector2(width, h), color, 1);
            Board.Frame("Level_frame", new Vector2(x, low + height / 2f), new Vector2(width, height), DiagramStage.Faint, 0.02f);
            Board.Text("Level_full", Quantity.Si(m.StateFull, unit), new Vector2(x, low + height + 0.16f), 0.155f, DiagramStage.Faint, maxWidth: 1.2f);
            // 時定数ごとの目盛り
            for (var k = 1; k <= 3; k++)
            {
                var part = System.Math.Exp(-k);
                var y = low + height * (float)(m.Driven ? 1 - part : part);
                Board.Line("Tick_" + k, new Vector2(x + width / 2f, y), new Vector2(x + width / 2f + 0.09f, y), DiagramStage.Faint, 0.018f);
                Board.Text("Tick_" + k + "_text", (k == 1 ? "" : k.ToString()) + "τ", new Vector2(x + width / 2f + 0.12f, y), 0.125f, DiagramStage.Faint, TextAlignmentOptions.Left, 0.3f);
            }
            Board.Text("Level_text", (m.IsCapacitor ? "v = " : "i = ") + (answers ? Quantity.Si(m.State(r.Time), unit) : "?"), new Vector2(x, low - 0.18f), 0.18f, color, maxWidth: 1.4f);
        }

        private void Energy(TransientResult r, bool answers)
        {
            var m = r.Model;
            const float left = -2.5f, width = 5f, y = -1.2f, h = 0.32f;
            // 棒の全体は、グラフの終わりまでに出入りするエネルギー
            double full = m.Driven ? m.Supplied(TransientLesson.Span * m.Tau) : m.Stored(0), stored = m.Stored(r.Time), heat = m.Heat(r.Time);
            Board.Text("Energy_title", Lab.Text(m.Driven ? "board.supplied" : "board.first") + " " + (answers ? Quantity.Si(m.Driven ? m.Supplied(r.Time) : full, "J") : "?"), new Vector2(left, y + 0.35f), 0.18f, DiagramStage.Ink, TextAlignmentOptions.Left, 4.8f);
            Board.Frame("Energy_frame", new Vector2(left + width / 2f, y), new Vector2(width, h), DiagramStage.Faint, 0.014f);
            float s = width * (float)(stored / full), q = width * (float)(heat / full);
            var color = m.IsCapacitor ? DiagramStage.Sky : CircuitSymbols.Green;
            if (answers && s > 0.004f) Board.Box("Energy_stored", new Vector2(left + s / 2f, y), new Vector2(s, h), color, 1);
            if (answers && q > 0.004f) Board.Box("Energy_heat", new Vector2(left + s + q / 2f, y), new Vector2(q, h), CircuitSymbols.Red, 1);
            Board.Text("Stored_text", Lab.Text("board.stored") + " " + (answers ? Quantity.Si(stored, "J") : "?"), new Vector2(left, y - 0.37f), 0.18f, color, TextAlignmentOptions.Left, 2.4f);
            Board.Text("Heat_text", Lab.Text("board.heat") + " " + (answers ? Quantity.Si(heat, "J") : "?"), new Vector2(left + width, y - 0.37f), 0.18f, CircuitSymbols.Red, TextAlignmentOptions.Right, 2.4f);
        }
    }
}
