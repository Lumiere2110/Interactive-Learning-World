using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Lab.Content;
using ILW.LearningUI;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.Lab.Runtime
{
    /// <summary>
    /// 最適化研究室（第 6 段階②：貪欲法・動的計画法・バックトラッキング）の表示：表の装置と、値の欄で問題を作る操作実験。
    /// 数値はすべてエンジンの記録・View から出す（ここでは計算しない）。
    /// </summary>
    public sealed partial class AlgoLessonPanel
    {
        /// <summary>表の装置（最適化研究室の教材だけで出す）。</summary>
        public GridDevice GridBoard { get; private set; }
        public bool GridBoardShown => GridBoard != null && GridBoard.gameObject.activeSelf;
        public IGridAlgorithm GridAlgorithm => Algorithm as IGridAlgorithm;
        /// <summary>操作実験の値の欄（GridAlgorithm.Params と同じ並び）。実験の入力はこれを操作の並びにしたもの。</summary>
        public int[] GridValues { get; private set; }

        private Transform gridTable;

        private void CreateGridBoard()
        {
            GridBoard = GridDevice.Create(stage);
            GridBoard.ViewOf = (s, e) => GridAlgorithm.View(s, e, Variant);
            GridBoard.gameObject.SetActive(false);
        }

        private void DestroyGridBoard()
        {
            if (GridBoard != null) Destroy(GridBoard.gameObject);
            GridBoard = null;
        }

        /// <summary>操作の並びの書き方（最後の操作の種類で決まる）。</summary>
        private string GridVariantOf(IReadOnlyList<int> ops)
        {
            var code = StructureOps.Decode(ops[ops.Count - 1]).code;
            return GridAlgorithm.VariantIds.First(v => GridAlgorithm.RunCode(v) == code);
        }

        /// <summary>
        /// 例の操作を、今の書き方に合わせる：例が今の書き方なら例のまま、違えば今の書き方の最初の例
        /// （その書き方の例が無ければ、値の欄の決まった値から作る）。
        /// </summary>
        private int[] GridExample(int[] raw)
        {
            if (GridVariantOf(raw) == Variant) return raw;
            for (var e = 0; e < ExampleCount; e++)
            {
                var other = RawExample(e);
                if (GridVariantOf(other) == Variant) return other;
            }
            return GridAlgorithm.OpsOf(GridAlgorithm.ParamsOf(new int[0], Variant), Variant);
        }

        private void InitGridExperiment() => GridValues = GridAlgorithm.ParamsOf(ExampleInput(0), Variant);

        private int[] GridOps() => GridAlgorithm.OpsOf(GridValues, Variant);

        /// <summary>具体例：問題と、書き方ごとの返す値（数値はすべてエンジンの結果）。</summary>
        public static string GridExampleText(IGridAlgorithm g, AlgorithmContent content, IReadOnlyList<int> ops)
        {
            var code = StructureOps.Decode(ops[ops.Count - 1]).code;
            var v = g.VariantIds.First(x => g.RunCode(x) == code);
            var t = g.Run(ops, v);
            var result = t.Events.Last(x => x.Kind == EventKind.Return).Result;
            var s = "【" + content.Variant(v).Label + "】" + g.ProblemText(ops, v) + "。" + StructureOps.Format(g, ops[ops.Count - 1]) + " は " + result + " を返す。" + CountText(t.Totals);
            var note = g.ExampleNote(ops, v);
            return note.Length > 0 ? s + "\n" + note : s;
        }

        /// <summary>例のボタンの文字：書き方が複数なら書き方の名前、1 つなら最後の操作（queens 4）。</summary>
        private string GridExampleButton(int e)
        {
            var raw = RawExample(e);
            return "例 " + (e + 1) + "（" + (GridAlgorithm.VariantIds.Count > 1 ? content.Variant(GridVariantOf(raw)).Label : StructureOps.Format(GridAlgorithm, raw[raw.Length - 1])) + "）";
        }

        private void GridLegend(Text l)
        {
            UiKit.SetWrapped(l,
                "マスの表で、硬貨の列・予定の帯（横が時刻）・dp の表・盤を表す。\n" +
                "<color=#FAD14D>■ 黄色・少し浮く</color>：今調べている・使う表のマス\n" +
                "<color=#FA8C40>■ 橙色</color>：今書いた\n" +
                "<color=#59CC80>■ 緑</color>：選んだ・置いた（クイーンの Q）\n" +
                "<color=#B885F2>■ 紫</color>：今の候補・今求めているマス\n" +
                "暗い台はまだ書いていないマス、暗い灰色はもう選べないもの（N クイーンでは盤の模様）。表の下の行に、今の値と見つけた答え。");
        }

        /// <summary>
        /// 操作実験：値の欄（硬貨の値・予定の時刻・品物の重さと価値・盤の大きさ）を ± で変える。数の欄より後ろの欄は出さない。
        /// 変えるたびに、作る操作の並びで実行し直し、最後の操作（pay・schedule・pack・queens）の始まりから見せる。
        /// </summary>
        private void BuildGridExperiment()
        {
            UiKit.Heading(left, "問題の値（± で変える）");
            var table = UiKit.CreateRect("GridTable", left, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.MakeColumn(table, 2f);
            gridTable = table;
            BuildGridTable();
            var r2 = UiKit.Row(left, "GridExRow", 42);
            for (var e = 0; e < ExampleCount; e++)
            {
                var index = e;
                UiKit.Button(r2, "Grid_Ex" + e, GridExampleButton(e), () =>
                {
                    Variant = GridVariantOf(RawExample(index));
                    SetGridValues(GridAlgorithm.ParamsOf(RawExample(index), Variant));
                }, 16);
            }
            UiKit.Button(r2, "Grid_Random", "乱数で作る", () => SetGridValues(GridAlgorithm.ParamsOf(GridAlgorithm.RandomOps(new SplitMix64(Seed++), 0, Variant), Variant)), 16);
            VariantRow(left, () =>
            {
                GridValues = GridAlgorithm.ParamsOf(ExampleInput(0), Variant);
                LoadOps();
                BuildGridTable();
            });
            OpsList(left);
            InfoColumn(right, true);
        }

        /// <summary>値の欄（Grid_名前_欄の番号 の ± ボタン）を作り直す。</summary>
        private void BuildGridTable()
        {
            if (gridTable == null || GridValues == null) return;
            Clear(gridTable);
            var ps = GridAlgorithm.Params(Variant);
            var count = ps.ToList().FindIndex(p => p.Name == "count");
            var rows = 0;
            foreach (var group in ps.Select((p, i) => (p, i)).GroupBy(x => x.p.Row))
            {
                var items = group.ToList();
                if (items[0].p.Item >= 0 && count >= 0 && items[0].p.Item >= GridValues[count]) continue;
                var row = UiKit.Row(gridTable, "GridRow_" + rows, 34);
                rows++;
                UiKit.Label(row, "GridHead", group.Key, 16, UiKit.SubTextColor);
                foreach (var (p, i) in items)
                {
                    var index = i;
                    var name = p.Name == "count" ? "数" : p.Name;
                    UiKit.Button(row, "Grid_Minus_" + i, "−", () => ChangeGridValue(index, -1), 16);
                    UiKit.CreateText("GridValue_" + i, row, name + " " + GridValues[i], 17, UiKit.TextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                    UiKit.Button(row, "Grid_Plus_" + i, "+", () => ChangeGridValue(index, 1), 16);
                }
            }
            UiKit.Height(gridTable, rows * 36f + 4f);
        }

        /// <summary>欄 i の値を d だけ変える（範囲の外や、作れない問題（硬貨が小さい順でない・開始 ≧ 終了）なら変えずに知らせる）。</summary>
        public void ChangeGridValue(int i, int d)
        {
            var p = GridAlgorithm.Params(Variant)[i];
            var next = GridValues[i] + d;
            if (next < p.Min || next > p.Max) { OpMessage = p.Row + " の" + (p.Name == "count" ? "数" : p.Name) + "は " + p.Min + "〜" + p.Max + "。"; Refresh(); return; }
            var values = (int[])GridValues.Clone();
            values[i] = next;
            SetGridValues(values);
        }

        public void SetGridValues(int[] values)
        {
            try { GridAlgorithm.Run(GridAlgorithm.OpsOf(values, Variant), Variant); }
            catch (InvalidOperationException ex) { OpMessage = ex.Message; Refresh(); return; }
            GridValues = values;
            OpMessage = "";
            LoadOps();
            BuildGridTable();
        }
    }
}
