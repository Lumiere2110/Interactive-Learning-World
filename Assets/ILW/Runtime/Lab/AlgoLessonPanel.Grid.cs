using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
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

        /// <summary>地図の教材（A*）。書き方（A* と h = 0）は同じ操作を使うので、操作の並びからは決まらない。</summary>
        public IMapAlgorithm MapAlgorithm => Algorithm as IMapAlgorithm;
        /// <summary>操作実験の地図（地図の教材だけ）。</summary>
        public MapSpec GridMap { get; private set; }
        /// <summary>マスを押したときに置くもの（wall・start・goal）。</summary>
        public string MapMode { get; private set; } = "wall";

        /// <summary>操作の並びの書き方（最後の操作の種類で決まる。地図の教材は今の書き方のまま）。</summary>
        private string GridVariantOf(IReadOnlyList<int> ops)
        {
            if (MapAlgorithm != null) return Variant;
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

        private void InitGridExperiment()
        {
            GridValues = GridAlgorithm.ParamsOf(ExampleInput(0), Variant);
            if (MapAlgorithm != null) GridMap = MapAlgorithm.MapOf(ExampleInput(0));
        }

        private int[] GridOps() => MapAlgorithm != null ? MapAlgorithm.OpsOfMap(GridMap, Variant) : GridAlgorithm.OpsOf(GridValues, Variant);

        /// <summary>予測の問題の書き方：地図の教材は問題の文に書いた書き方の名前から（ほかは操作の並びから）。</summary>
        private string GridQuestionVariant(QuizQuestion q) =>
            MapAlgorithm == null ? GridVariantOf(q.Array) : GridAlgorithm.VariantIds.FirstOrDefault(v => q.Prompt.Contains("（" + content.Variant(v).Label + "）")) ?? Variant;

        /// <summary>具体例：問題と、書き方ごとの返す値（数値はすべてエンジンの結果）。</summary>
        public static string GridExampleText(IGridAlgorithm g, AlgorithmContent content, IReadOnlyList<int> ops)
        {
            if (g is IMapAlgorithm map)
            {
                // 地図：返す値（最短の歩数）は書き方によらない。調べるマスの数を書き方ごとに並べる
                var r = g.Run(ops, g.VariantIds[0]).Events.Last(x => x.Kind == EventKind.Return).Result;
                return g.ProblemText(ops, g.VariantIds[0]) + "。search は " + (r < 0 ? "−1（道が無い）" : r + "（最短の歩数）") + " を返す。\n" + g.ExampleNote(ops, g.VariantIds[0]);
            }
            var code = StructureOps.Decode(ops[ops.Count - 1]).code;
            var v = g.VariantIds.First(x => g.RunCode(x) == code);
            var t = g.Run(ops, v);
            var result = t.Events.Last(x => x.Kind == EventKind.Return).Result;
            var s = "【" + content.Variant(v).Label + "】" + g.ProblemText(ops, v) + "。" + StructureOps.Format(g, ops[ops.Count - 1]) + " は " + result + " を返す。" + CountText(content, v, t.Totals);
            var note = g.ExampleNote(ops, v);
            return note.Length > 0 ? s + "\n" + note : s;
        }

        /// <summary>例のボタンの文字：書き方が複数なら書き方の名前、1 つなら最後の操作（queens 4）。</summary>
        private string GridExampleButton(int e)
        {
            var raw = RawExample(e);
            if (MapAlgorithm != null) return "例 " + (e + 1) + "（壁 " + MapAlgorithm.MapOf(raw).WallCount + " 個）";
            return "例 " + (e + 1) + "（" + (GridAlgorithm.VariantIds.Count > 1 ? content.Variant(GridVariantOf(raw)).Label : StructureOps.Format(GridAlgorithm, raw[raw.Length - 1])) + "）";
        }

        private void GridLegend(Text l)
        {
            if (MapAlgorithm != null)
            {
                UiKit.SetWrapped(l,
                    "マスの表が地図（x が横、y が縦）。S がスタート、G がゴール、暗い灰色の「壁」には入れない。マスの数は g + h（h = 0 の書き方は g）。\n" +
                    "<color=#FAD14D>■ 黄色・少し浮く</color>：今調べているマス・隣のマス\n" +
                    "<color=#FA8C40>■ 橙色</color>：今 g を書いたマス\n" +
                    "<color=#59CC80>■ 緑</color>：調べ終えた（歩数が確定した）マス\n" +
                    "<color=#7FA8E0>■ 青</color>：候補（見つけたが、まだ調べていない）\n" +
                    "<color=#B885F2>■ 紫</color>：今の候補（f が最小）。見つけた後は最短経路\n" +
                    "暗い台はまだ見つけていないマス。表の下の行に、調べたマスの数。");
                return;
            }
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
            if (MapAlgorithm != null) { BuildMapExperiment(); return; }
            UiKit.Heading(left, "問題の値（± で変える）");
            var table = UiKit.CreateRect("GridTable", left, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.MakeColumn(table, 2f);
            gridTable = table;
            BuildGridTable();
            var r2 = UiKit.ChoiceRow(left, "GridExRow", 42, 2);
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

        // ---- 地図の操作実験（A*） ----

        private static string[] MapModes => new[] { "wall", "start", "goal" };
        private static string MapModeLabel(string m) => m == "wall" ? "壁を置く・消す" : m == "start" ? "スタートを置く" : "ゴールを置く";

        /// <summary>
        /// 地図の操作実験：置くもの（壁・スタート・ゴール）を選び、地図のマス（Map_x_y）を押す。壁は押すたびに置く・消す。
        /// 変えるたびに、地図を操作の並び（start・goal・壁・search）にして実行し直し、search の始まりから見せる。
        /// </summary>
        private void BuildMapExperiment()
        {
            UiKit.Heading(left, "地図（マスを押して置く）");
            var modes = UiKit.Row(left, "MapModes", 40);
            foreach (var m in MapModes)
            {
                var mode = m;
                UiKit.Button(modes, "MapMode_" + m, MapModeLabel(m), () => { MapMode = mode; RefreshMapButtons(); }, 15);
            }
            var w = MapAlgorithm.MapWidth;
            var grid = UiKit.Grid(left, "Map", new Vector2(50, 32), w, 3);
            for (var y = 0; y < MapAlgorithm.MapHeight; y++)
            for (var x = 0; x < w; x++)
            {
                int cx = x, cy = y;
                UiKit.Button(grid.transform, "Map_" + x + "_" + y, "", () => PressMapCell(cx, cy), 15);
            }
            UiKit.Height(grid, MapAlgorithm.MapHeight * 35f + 4f);
            var r2 = UiKit.ChoiceRow(left, "GridExRow", 40, 2);
            for (var e = 0; e < ExampleCount; e++)
            {
                var index = e;
                UiKit.Button(r2, "Grid_Ex" + e, GridExampleButton(e), () => SetMap(MapAlgorithm.MapOf(RawExample(index))), 15);
            }
            UiKit.Button(r2, "Grid_Random", "乱数で作る", () => SetMap(MapAlgorithm.MapOf(GridAlgorithm.RandomOps(new SplitMix64(Seed++), 0, Variant))), 15);
            UiKit.Button(r2, "Map_Clear", "壁を消す", () =>
            {
                var m = GridMap.Clone();
                m.Walls = new bool[m.Width, m.Height];
                SetMap(m);
            }, 15);
            VariantRow(left, LoadOps);
            OpsList(left);
            InfoColumn(right, true);
            RefreshMapButtons();
        }

        /// <summary>マス (x, y) を押す：今の置くものに合わせて地図を変える（置けなければ理由を出して変えない）。</summary>
        public void PressMapCell(int x, int y)
        {
            var m = GridMap.Clone();
            bool isStart = x == m.Sx && y == m.Sy, isGoal = x == m.Gx && y == m.Gy;
            string why = null;
            if (MapMode == "wall")
            {
                if (isStart || isGoal) why = "スタートとゴールのマスには壁を置けない。";
                else m.Walls[x, y] = !m.Walls[x, y];
            }
            else
            {
                var start = MapMode == "start";
                if (m.Walls[x, y]) why = "(" + x + ", " + y + ") は壁なので、" + (start ? "スタート" : "ゴール") + "にできない（先に壁を消す）。";
                else if (start ? isGoal : isStart) why = "スタートとゴールは別のマスにする。";
                else if (start) { m.Sx = x; m.Sy = y; }
                else { m.Gx = x; m.Gy = y; }
            }
            if (why != null) { OpMessage = why; Refresh(); return; }
            SetMap(m);
        }

        public void SetMap(MapSpec m)
        {
            try { GridAlgorithm.Run(MapAlgorithm.OpsOfMap(m, Variant), Variant); }
            catch (InvalidOperationException ex) { OpMessage = ex.Message; Refresh(); return; }
            GridMap = m;
            OpMessage = "";
            LoadOps();
            RefreshMapButtons();
        }

        /// <summary>地図のボタンの文字と色（壁・S・G）と、置くもののボタンの印。</summary>
        private void RefreshMapButtons()
        {
            if (MapAlgorithm == null || GridMap == null) return;
            foreach (var m in MapModes)
            {
                var b = FindButton("MapMode_" + m);
                if (b != null) UiKit.SetSelected(b, m == MapMode);
            }
            for (var y = 0; y < MapAlgorithm.MapHeight; y++)
            for (var x = 0; x < MapAlgorithm.MapWidth; x++)
            {
                var b = FindButton("Map_" + x + "_" + y);
                if (b == null) continue;
                var s = x == GridMap.Sx && y == GridMap.Sy ? "S" : x == GridMap.Gx && y == GridMap.Gy ? "G" : GridMap.Walls[x, y] ? "壁" : "";
                UiKit.SetButtonText(b, s);
                UiKit.SetButtonColor(b, GridMap.Walls[x, y] ? new Color(0.16f, 0.17f, 0.20f) : s.Length > 0 ? new Color(0.25f, 0.45f, 0.70f) : UiKit.ButtonColor);
            }
        }

        /// <summary>地図の操作の並び：start・goal・壁（まとめて個数）・search。今の操作に印。</summary>
        private string MapOpsText(Trace t, int k)
        {
            var rets = t.Events.Where(e => e.Kind == EventKind.Return).ToList();
            var passes = t.Events.Take(k).Count(x => x.Kind == EventKind.Pass) - 1;
            var lines = new List<string>();
            for (var m = 0; m < rets.Count; m++)
            {
                var op = rets[m].TextArgs["op"];
                var done = t.Events.Take(k).Count(x => x.Kind == EventKind.Return) > m;
                if (op.StartsWith("wall", StringComparison.Ordinal))
                {
                    if (m > 0 && rets[m - 1].TextArgs["op"].StartsWith("wall", StringComparison.Ordinal)) continue;
                    var last = m;
                    while (last + 1 < rets.Count && rets[last + 1].TextArgs["op"].StartsWith("wall", StringComparison.Ordinal)) last++;
                    var nowW = passes >= m && passes <= last;
                    lines.Add((nowW ? "▶ " : "　") + (m + 1) + (last > m ? "〜" + (last + 1) : "") + ". wall（壁 " + (last - m + 1) + " 個）");
                    continue;
                }
                lines.Add((passes == m ? "▶ " : "　") + (m + 1) + ". " + op + (done ? " → " + rets[m].Result : ""));
            }
            return string.Join("\n", lines);
        }
    }
}
