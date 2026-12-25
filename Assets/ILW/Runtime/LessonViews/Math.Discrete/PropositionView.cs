using System.Collections.Generic;
using System.Linq;
using ILW.DiagramBoard;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Lessons.Math.Discrete;
using ILW.Models.Math.Logic;
using TMPro;
using UnityEngine;

namespace ILW.LessonViews.Math.Discrete
{
    /// <summary>「命題論理と真理値表」の図：左に真理値表、右に式 F の木（表から作るときは、行ごとの積・和）。</summary>
    [LessonView(PropositionLesson.IdText)]
    public sealed class PropositionView : DiscreteView
    {
        protected override void Draw(object result, bool answers)
        {
            var r = (PropositionResult)result;
            Board.Clear();
            var t = r.Table;
            var fromTable = r.F == null;
            if (!fromTable)
            {
                Board.Text("F", "F = " + r.F, new Vector2(0f, 1.86f), 0.26f, maxWidth: 5.3f);
                if (r.G != null) Board.Text("G", "G = " + r.G, new Vector2(0f, 1.54f), 0.26f, maxWidth: 5.3f);
            }
            const float left = -2.65f, varWidth = 0.38f, valueWidth = 0.55f;
            var top = fromTable ? 1.95f : 1.30f;
            var h = Mathf.Min(0.38f, (top + 2f) / (t.RowCount + 1));
            var letter = h * 0.72f;
            float Y(int row) => top - h * (row + 1.5f);
            float X(int column) => left + varWidth * (column + 0.5f);
            var x = left + varWidth * t.Variables.Count;
            for (var c = 0; c < t.Variables.Count; c++) Cell("Head_" + c, Proposition.VariableNames[t.Variables[c]].ToString(), new Vector2(X(c), Y(-1)), new Vector2(varWidth, h), DiagramStage.Cell, letter, DiagramStage.Faint);
            Cell("Head_F", fromTable ? "T/F" : "F", new Vector2(x + valueWidth / 2f, Y(-1)), new Vector2(valueWidth, h), DiagramStage.Cell, letter, DiagramStage.Mark);
            if (r.G != null) Cell("Head_G", "G", new Vector2(x + valueWidth * 1.5f, Y(-1)), new Vector2(valueWidth, h), DiagramStage.Cell, letter, DiagramStage.Mark);
            for (var row = 0; row < t.RowCount; row++)
            {
                for (var c = 0; c < t.Variables.Count; c++) Cell("V_" + row + "_" + c, PropositionLesson.Tf(t.Value(row, c)), new Vector2(X(c), Y(row)), new Vector2(varWidth, h), DiagramStage.Cell, letter);
                Value("Fv_" + row, r.FColumn[row], answers || fromTable, new Vector2(x + valueWidth / 2f, Y(row)), new Vector2(valueWidth, h), letter);
                if (r.G == null) continue;
                Value("Gv_" + row, r.GColumn[row], answers, new Vector2(x + valueWidth * 1.5f, Y(row)), new Vector2(valueWidth, h), letter);
                if (answers && r.FColumn[row] != r.GColumn[row]) Board.Frame("Diff_" + row, new Vector2(x + valueWidth, Y(row)), new Vector2(valueWidth * 2f - 0.03f, h - 0.03f), DiagramStage.Mark, 0.035f);
            }
            if (fromTable) Terms(r, x + valueWidth + 0.15f, Y, letter, answers);
            else Tree(r.F, 0.25f, 2.65f, top - 0.2f);
        }

        private void Value(string name, bool value, bool shown, Vector2 at, Vector2 size, float letter) =>
            Cell(name, shown ? PropositionLesson.Tf(value) : "?", at, size, shown && value ? DiagramStage.On : DiagramStage.Cell, letter);

        /// <summary>行ごとの積（T の行）と和（F の行）。</summary>
        private void Terms(PropositionResult r, float x, System.Func<int, float> y, float letter, bool answers)
        {
            var two = 2.65f - x;
            Board.Text("TermHead", Lab.Text("board.minterm") + "／" + Lab.Text("board.maxterm"), new Vector2(x, y(-1)), letter, DiagramStage.Faint, TextAlignmentOptions.Left, two);
            if (!answers) return;
            for (var row = 0; row < r.Table.RowCount; row++)
                Board.Text("Term_" + row, r.FColumn[row] ? r.Table.MintermText(row) : r.Table.MaxtermText(row), new Vector2(x + (r.FColumn[row] ? 0f : two / 2f), y(row)), letter,
                    r.FColumn[row] ? DiagramStage.Ink : DiagramStage.Faint, TextAlignmentOptions.Left, two / 2f - 0.05f);
        }

        private void Tree(Proposition f, float left, float right, float top)
        {
            var step = f.Depth == 0 ? 0f : Mathf.Min(0.75f, (top + 1.8f) / f.Depth);
            int Leaves(Proposition p) => p.Children.Count == 0 ? 1 : p.Children.Sum(Leaves);
            var width = (right - left) / Leaves(f);
            var id = 0;
            Vector2 Place(Proposition p, float from, int level)
            {
                var name = "Node_" + id++;
                var at = new Vector2(from + width * Leaves(p) / 2f, top - 0.2f - step * level);
                var x = from;
                foreach (var c in p.Children)
                {
                    var child = Place(c, x, level + 1);
                    x += width * Leaves(c);
                    Board.Line(name + "_to_" + child.x, at, child, DiagramStage.Faint, 0.025f);
                }
                Board.Disc(name, at, 0.2f, p.Children.Count == 0 ? DiagramStage.On : new Color(0.28f, 0.34f, 0.44f));
                Board.Text(name + "_text", p.Symbol, at, 0.24f);
                return at;
            }
            Place(f, left, 0);
            Board.Text("TreeName", Lab.Text("board.tree"), new Vector2(right, -1.93f), 0.17f, DiagramStage.Faint, TextAlignmentOptions.Right);
        }
    }
}
