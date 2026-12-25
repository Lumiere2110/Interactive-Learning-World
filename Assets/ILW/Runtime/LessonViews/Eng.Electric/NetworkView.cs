using ILW.DiagramBoard;
using ILW.ExperimentUI;
using ILW.LearningUI;
using ILW.Learning.Core;
using ILW.Lessons.Eng.Electric;
using ILW.Models.Eng.Circuits;
using ILW.Models.Eng.Networks;
using TMPro;
using UnityEngine;

namespace ILW.LessonViews.Eng.Electric
{
    /// <summary>「回路網解析の定理」の図：電源を片方ずつにした回路・テブナンとノートンの等価回路・等価電源の電力の内わけ。</summary>
    [LessonView(NetworkLesson.IdText)]
    public sealed class NetworkView : DiagramLabView
    {
        private static readonly Color First = DiagramStage.Orange, Second = DiagramStage.Sky, LoadColor = DiagramStage.Mark;

        protected override void Draw(object result, bool answers)
        {
            var r = (NetworkResult)result;
            var n = r.Network;
            Board.Clear();
            if (r.Case == NetworkCase.Superposition)
            {
                Original("Both", Rect.MinMaxRect(-1.45f, 0.32f, 1.45f, 1.4f), n, true, true, n.Voltage, answers, "board.both", 0.18f);
                Original("First", Rect.MinMaxRect(-2.05f, -1.75f, -0.55f, -0.87f), n, true, false, n.OnlyFirst, answers, "board.first", 0.155f);
                Original("Second", Rect.MinMaxRect(0.55f, -1.75f, 2.05f, -0.87f), n, false, true, n.OnlySecond, answers, "board.second", 0.155f);
                return;
            }
            if (r.Case == NetworkCase.Equivalent)
            {
                Original("Original", Rect.MinMaxRect(-2.05f, -0.55f, -0.05f, 0.75f), n, true, true, n.Voltage, answers, "board.original", 0.165f);
                Equivalent(Rect.MinMaxRect(0.95f, 0.45f, 2.05f, 1.4f), n, false, answers, answers);
                Equivalent(Rect.MinMaxRect(0.95f, -1.75f, 2.05f, -0.8f), n, true, answers, answers);
                return;
            }
            Equivalent(Rect.MinMaxRect(-1.7f, -0.6f, -0.3f, 0.9f), n, false, true, answers);
            Powers(n, answers);
        }

        private static string V(Rational x) => Quantity.Of(x, "V");
        private void Title(string name, string key, Rect a) => Board.Text(name + "_title", Lab.Text(key), new Vector2(a.center.x, a.yMax + 0.48f), 0.19f, DiagramStage.Faint, maxWidth: 2.6f);

        /// <summary>2 電源の回路。働かせない電源は短絡（導線）で描く。</summary>
        private void Original(string name, Rect a, TwoSourceNetwork n, bool first, bool second, Rational voltage, bool answers, string title, float letter)
        {
            var mid = a.center.x;
            Title(name, title, a);
            void Branch(string part, float x, bool alive, Rational volts, Rational ohms, Color color)
            {
                Vector2 low = new Vector2(x, a.yMin), high = new Vector2(x, a.yMax), node = new Vector2(mid, a.yMax);
                var left = x < mid;
                var c = alive ? color : DiagramStage.Faint;
                if (alive && !volts.IsZero) Board.Battery(name + "_" + part, low, high, c);
                else Board.Wire(name + "_" + part + "_short", c, low, high);
                var gap = alive ? 0.28f : 0.1f;
                Board.Text(name + "_" + part + "_text", alive ? V(volts) : Lab.Text("board.shorted"), new Vector2(x + (left ? -gap : gap), a.center.y), letter, c, left ? TextAlignmentOptions.Right : TextAlignmentOptions.Left, 0.5f);
                Board.Resistor(name + "_R" + part, high, node, DiagramStage.Ink);
                Board.Text(name + "_R" + part + "_text", Quantity.Of(ohms, "Ω"), new Vector2((x + mid) / 2f, a.yMax + 0.22f), letter, maxWidth: a.width * 0.45f);
                Board.Wire(name + "_" + part + "_ground", DiagramStage.Ink, low, new Vector2(mid, a.yMin));
            }
            Branch("V1", a.xMin, first, n.V1, n.R1, First);
            Branch("V2", a.xMax, second, n.V2, n.R2, Second);
            Load(name, new Vector2(mid, a.yMax), new Vector2(mid, a.yMin), n.Load, voltage, answers, letter);
        }

        private void Load(string name, Vector2 top, Vector2 bottom, Rational load, Rational voltage, bool answers, float letter)
        {
            Board.Resistor(name + "_RL", top, bottom, LoadColor);
            Board.Joint(name + "_A", top, DiagramStage.Ink);
            Board.Joint(name + "_B", bottom, DiagramStage.Ink);
            Board.Text(name + "_RL_text", Quantity.Of(load, "Ω"), new Vector2(top.x + 0.17f, (top.y + bottom.y) / 2f), letter, LoadColor, TextAlignmentOptions.Left, 0.6f);
            Board.Text(name + "_VA", Lab.Text("board.load") + " " + (answers ? V(voltage) : "?"), new Vector2(top.x, bottom.y - 0.17f), letter, LoadColor, maxWidth: 1.8f);
            if (answers) Board.Flow(name + "_I", new Vector2(top.x - 0.2f, (top.y + bottom.y) / 2f), Vector2.down, voltage.Sign, LoadColor, 0.32f);
        }

        /// <summary>テブナン（電圧源と直列の抵抗）・ノートン（電流源と並列の抵抗）の等価回路に、同じ負荷をつないだ図。</summary>
        private void Equivalent(Rect a, TwoSourceNetwork n, bool norton, bool answers, bool loaded)
        {
            var name = norton ? "Norton" : "Thevenin";
            const float letter = 0.165f;
            Title(name, norton ? "board.norton" : "board.thevenin", a);
            Vector2 low = a.min, high = new Vector2(a.xMin, a.yMax), top = a.max, bottom = new Vector2(a.xMax, a.yMin);
            string resistance = answers ? Quantity.Of(n.Resistance, "Ω") : "?", value = !answers ? "?" : norton ? Quantity.Of(n.Norton, "A") : V(n.Thevenin);
            if (norton)
            {
                // 負の電流は、矢印を逆にして大きさで書く。電流が 0 なら電流源は開放
                if (answers && n.Norton.IsZero) { Board.Joint(name + "_open_a", low, DiagramStage.Faint); Board.Joint(name + "_open_b", high, DiagramStage.Faint); }
                else if (n.Norton.Sign < 0 && answers) { Board.CurrentSource(name + "_I", high, low, CircuitSymbols.Green); value = Quantity.Of(n.Norton.Abs(), "A"); }
                else Board.CurrentSource(name + "_I", low, high, CircuitSymbols.Green);
                Vector2 rt = new Vector2(a.center.x, a.yMax), rb = new Vector2(a.center.x, a.yMin);
                Board.Resistor(name + "_R", rt, rb, DiagramStage.Ink);
                Board.Joint(name + "_ra", rt, DiagramStage.Ink); Board.Joint(name + "_rb", rb, DiagramStage.Ink);
                Board.Text(name + "_R_text", resistance, new Vector2(a.center.x, a.yMax + 0.17f), letter, maxWidth: 0.9f);
                Board.Wire(name + "_top", DiagramStage.Ink, high, top);
            }
            else
            {
                if (answers && n.Thevenin.IsZero) Board.Wire(name + "_short", CircuitSymbols.Green, low, high);
                else Board.Battery(name + "_V", low, high, CircuitSymbols.Green);
                Board.Resistor(name + "_R", high, top, DiagramStage.Ink);
                Board.Text(name + "_R_text", resistance, new Vector2(a.center.x, a.yMax + 0.22f), letter, maxWidth: 0.95f);
            }
            Board.Wire(name + "_ground", DiagramStage.Ink, low, bottom);
            Board.Text(name + "_source_text", value, new Vector2(a.xMin - 0.27f, a.center.y), letter, CircuitSymbols.Green, TextAlignmentOptions.Right, 0.72f);
            Load(name, top, bottom, n.Load, n.Voltage, loaded, letter);
        }

        /// <summary>等価電源が出す電力の内わけ（負荷と等価抵抗）。棒の長さは、この負荷での合計を 1 とする割合。</summary>
        private void Powers(TwoSourceNetwork n, bool answers)
        {
            const float left = 0.55f, width = 1.95f;
            void Label(string name, string text, float y, Color color, float height = 0.18f) => Board.Text(name, text, new Vector2(left, y), height, color, TextAlignmentOptions.Left, width);
            var lost = n.Current * n.Current * n.Resistance;
            Label("Share_title", Lab.Text("board.share"), 1.15f, DiagramStage.Faint, 0.19f);
            var share = (float)n.Efficiency.ToDouble();
            if (answers && !n.Current.IsZero)
            {
                Board.Box("Share_load", new Vector2(left + width * share / 2f, 0.8f), new Vector2(width * share, 0.3f), LoadColor);
                Board.Box("Share_lost", new Vector2(left + width * (1f + share) / 2f, 0.8f), new Vector2(width * (1f - share), 0.3f), CircuitSymbols.Red);
            }
            else Board.Frame("Share_unknown", new Vector2(left + width / 2f, 0.8f), new Vector2(width, 0.3f), DiagramStage.Faint, 0.014f);
            string W(Rational x) => answers ? Quantity.Of(x, "W") : "?";
            Label("Load_power", Lab.Text("board.load") + " " + W(n.Power), 0.42f, LoadColor);
            Label("Lost_power", Lab.Text("board.lost") + " " + W(lost), 0.12f, CircuitSymbols.Red);
            Label("Max_title", Lab.Text("board.most"), -0.38f, DiagramStage.Faint, 0.19f);
            var ratio = n.MaxPower.IsZero ? 0f : (float)(n.Power / n.MaxPower).ToDouble();
            if (answers && ratio > 0f) Board.Box("Max_bar", new Vector2(left + width * ratio / 2f, -0.73f), new Vector2(width * ratio, 0.3f), n.Matched ? CircuitSymbols.Green : LoadColor);
            Board.Frame("Max_frame", new Vector2(left + width / 2f, -0.73f), new Vector2(width, 0.3f), DiagramStage.Faint, 0.014f);
            Label("Max_text", (answers ? n.MaxPower.IsZero ? "0 W" : Quantity.Percent(ratio) : "?"), -1.1f, DiagramStage.Ink);
        }
    }
}
