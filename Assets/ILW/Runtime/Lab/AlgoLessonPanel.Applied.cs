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
    /// 第 6 段階の教材（基礎の再帰・探索の KMP 法）の表示：呼び出しの木の装置・文字列の装置と、その操作実験。
    /// 数値はすべてエンジンの記録・View から出す（ここでは計算しない）。
    /// </summary>
    public sealed partial class AlgoLessonPanel
    {
        /// <summary>呼び出しの木の装置（再帰の教材だけで出す）。</summary>
        public CallTreeDevice CallBoard { get; private set; }
        public bool CallBoardShown => CallBoard != null && CallBoard.gameObject.activeSelf;
        /// <summary>文字列の装置（KMP 法の教材だけで出す）。</summary>
        public StringDevice StringBoard { get; private set; }
        public bool StringBoardShown => StringBoard != null && StringBoard.gameObject.activeSelf;
        public IRecursionAlgorithm RecursionAlgorithm => Algorithm as IRecursionAlgorithm;
        public IStringSearchAlgorithm StringAlgorithm => Algorithm as IStringSearchAlgorithm;
        private bool IsApplied => RecursionAlgorithm != null || StringAlgorithm != null || GridAlgorithm != null;
        /// <summary>再帰の操作実験の引数 n。</summary>
        public int RecursionArg { get; private set; } = 4;
        /// <summary>印の付いた書き方のボタン（テスト用）。</summary>
        public string SelectedVariantButton => variantButtons.Where(kv => kv.Value != null && UiKit.IsSelected(kv.Value)).Select(kv => kv.Key).FirstOrDefault();
        /// <summary>文字列の操作実験で作っている T と P。実験の入力はこれを操作の並びにしたもの。</summary>
        public StringSpec Strings { get; private set; }

        private void CreateAppliedBoards()
        {
            CallBoard = CallTreeDevice.Create(stage);
            CallBoard.gameObject.SetActive(false);
            StringBoard = StringDevice.Create(stage);
            StringBoard.ViewOf = s => StringAlgorithm.View(s, Variant);
            StringBoard.gameObject.SetActive(false);
            CreateGridBoard();
        }

        private void DestroyAppliedBoards()
        {
            if (CallBoard != null) Destroy(CallBoard.gameObject);
            CallBoard = null;
            if (StringBoard != null) Destroy(StringBoard.gameObject);
            StringBoard = null;
            DestroyGridBoard();
        }

        /// <summary>実験の入力を、例 1 から作る（再帰は例 1 の n、文字列は例 1 の T と P）。</summary>
        private void InitAppliedExperiment()
        {
            if (RecursionAlgorithm != null)
            {
                RecursionArg = StructureOps.Decode(RawExample(0)[0]).a;
                ExperimentInput = AppliedOps();
            }
            else if (StringAlgorithm != null)
            {
                Strings = StringSpec.FromOps(StringAlgorithm, ExampleInput(0));
                ExperimentInput = AppliedOps();
            }
            else if (GridAlgorithm != null)
            {
                InitGridExperiment();
                ExperimentInput = AppliedOps();
            }
        }

        /// <summary>教材データの例の操作（書き方に合わせる前）。</summary>
        private int[] RawExample(int index) => content.Theory.OpExamples[index].Select(o => StructureOps.Parse(Structure, o)).ToArray();

        /// <summary>再帰の例：今の書き方の関数で、例の n を呼ぶ（n はその関数の上限まで）。</summary>
        private int[] RecursionExample(int[] raw)
        {
            var r = RecursionAlgorithm;
            return raw.Select(op => StructureOps.Encode(r.RunCode(Variant), Mathf.Min(StructureOps.Decode(op).a, r.MaxArg(Variant)))).ToArray();
        }

        /// <summary>再帰の操作（呼ぶ関数）の書き方。</summary>
        private string RecursionVariantOf(int op) => RecursionAlgorithm.VariantIds.First(v => RecursionAlgorithm.RunCode(v) == StructureOps.Decode(op).code);

        /// <summary>今の実験の入力（再帰は今の書き方の関数で n を 1 回、文字列は T と P を作って探す）。</summary>
        private int[] AppliedOps()
        {
            if (RecursionAlgorithm != null)
            {
                RecursionArg = Mathf.Clamp(RecursionArg, 0, RecursionAlgorithm.MaxArg(Variant));
                return new[] { StructureOps.Encode(RecursionAlgorithm.RunCode(Variant), RecursionArg) };
            }
            if (GridAlgorithm != null) return GridOps();
            return Strings.ToOps(StringAlgorithm, Variant);
        }

        /// <summary>第 6 段階の装置を出す（それ以外の教材なら、その装置を隠して false）。</summary>
        private bool ShowAppliedDevices(int k)
        {
            var rec = RecursionAlgorithm != null;
            var str = StringAlgorithm != null;
            var grid = GridAlgorithm != null;
            CallBoard.gameObject.SetActive(rec);
            StringBoard.gameObject.SetActive(str);
            GridBoard.gameObject.SetActive(grid);
            if (!rec && !str && !grid) return false;
            Device.gameObject.SetActive(false);
            Chain.gameObject.SetActive(false);
            Tree.gameObject.SetActive(false);
            GraphBoard.gameObject.SetActive(false);
            if (rec) CallBoard.Show(Player.Trace, k);
            else if (grid) GridBoard.Show(Player.Trace, k);
            else StringBoard.Show(Player.Trace, k);
            return true;
        }

        /// <summary>再帰の具体例：呼んだ関数の返す値・呼んだ回数・回数（数値はすべてエンジンの結果）。</summary>
        public static string RecursionExampleText(IRecursionAlgorithm r, AlgorithmContent content, IReadOnlyList<int> ops)
        {
            var lines = new List<string>();
            foreach (var op in ops)
            {
                var v = r.VariantIds.First(x => r.RunCode(x) == StructureOps.Decode(op).code);
                var t = r.Run(new[] { op }, v);
                var deepest = CallTree.Build(t, t.Length).Max(n => n.Depth) + 1;
                lines.Add("【" + content.Variant(v).Label + "】" + StructureOps.Format(r, op) + " は " + t.Events.Last(x => x.Kind == EventKind.Return).Result + " を返す。" +
                          "関数を呼んだ回数 calls = " + t.Final.Pointers["calls"] + "、呼び出しの深さ " + deepest + "。" + CountText(content, v, t.Totals));
            }
            return string.Join("\n", lines);
        }

        /// <summary>文字列の具体例：T と P、書き方ごとの見つかった位置と回数（数値はすべてエンジンの結果）。</summary>
        public static string StringExampleText(IStringSearchAlgorithm g, AlgorithmContent content, IReadOnlyList<int> ops)
        {
            var lines = new List<string>();
            foreach (var v in g.VariantIds)
            {
                var t = g.Run(ops, v);
                if (lines.Count == 0) lines.Add(g.StringsText(t.Final));
                var view = g.View(t.Final, v);
                lines.Add("【" + content.Variant(v).Label + "】見つかった位置 " + (view.Found.Count == 0 ? "なし" : string.Join(", ", view.Found)) +
                          "（search は " + t.Events.Last(x => x.Kind == EventKind.Return).Result + " を返す）" +
                          (view.Fail != null ? "　fail = [" + string.Join(", ", view.Fail) + "]" : "") + "　" + CountText(content, v, t.Totals));
            }
            return string.Join("\n", lines);
        }

        /// <summary>アニメーションの例のボタンの文字。</summary>
        private string AppliedExampleButton(int e)
        {
            if (GridAlgorithm != null) return GridExampleButton(e);
            if (RecursionAlgorithm != null) return "例 " + (e + 1) + "（n = " + StructureOps.Decode(RawExample(e)[0]).a + "）"; // 関数は書き方で選ぶ（上限を超える n は上限にする）
            var s = StringSpec.FromOps(StringAlgorithm, ExampleInput(e));
            return "例 " + (e + 1) + "（T " + s.Text.Length + " 文字・P " + s.Pattern.Length + " 文字）";
        }

        private bool AppliedLegend(Transform parent)
        {
            if (!IsApplied) return false;
            UiKit.Heading(parent, "装置の見方");
            var l = UiKit.Label(parent, "Legend", "", 17, UiKit.TextColor);
            if (GridAlgorithm != null) GridLegend(l);
            else if (RecursionAlgorithm != null)
                UiKit.SetWrapped(l,
                    "箱が関数の呼び出し（中が関数と引数）、線が「呼んだ側 → 呼ばれた側」。下の段ほど深い呼び出し。\n" +
                    "<color=#FAD14D>■ 黄色・少し浮く</color>：今動いている呼び出し\n" +
                    "<color=#B885F2>■ 紫</color>：呼んだ先が戻るのを待っている呼び出し\n" +
                    "<color=#59CC80>■ 緑</color>：戻った呼び出し（「= 値」が返した値）\n" +
                    "木の下の行は、呼び出しの積み重ね（右が今）・calls・引数 n ごとの呼んだ回数（フィボナッチ数では同じ引数を何度も呼ぶ）。箱が多いときは、箱に n と返した値だけを出す。");
            else
                UiKit.SetWrapped(l,
                    "上の段が文字列 T（下の数が位置）、その下がパターン P。P は今当てている位置（ずれ）だけ右にずらして並べる。\n" +
                    "<color=#FAD14D>■ 黄色・少し浮く</color>：今比べている 2 文字\n" +
                    "<color=#59CC80>■ 緑</color>：P のそろった部分と、T のそれに当たる部分。T の下の緑の帯は見つけた位置\n" +
                    "<color=#FA8C40>■ 橙色</color>：今書いた文字・fail の値\n" +
                    "KMP 法では P の下の数が fail。fail を作る間は、その下に「P の先頭」をずらして並べ、P を P 自身と比べる。");
            return true;
        }

        private Transform stringTable;

        /// <summary>再帰の操作実験：関数（書き方）と n を決めると、その 1 回の呼び出しを最初から再生する。</summary>
        private void BuildRecursionExperiment()
        {
            var r = RecursionAlgorithm;
            UiKit.Heading(left, "呼ぶ関数と引数 n");
            var row = UiKit.Row(left, "RecArgRow", 46);
            UiKit.Button(row, "Rec_Minus", "n −1", () => SetRecursionArg(RecursionArg - 1), 20);
            UiKit.CreateText("RecArgText", row, "", 22, UiKit.TextColor, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.Button(row, "Rec_Plus", "n +1", () => SetRecursionArg(RecursionArg + 1), 20);
            VariantRow(left, LoadOps);
            var note = UiKit.Label(left, "RecNote", "", 17, UiKit.SubTextColor);
            UiKit.SetWrapped(note, "n は fact が 0〜" + r.MaxArg("fact") + "、fib が 0〜" + r.MaxArg("fib") +
                                   "（fib は n が 1 増えると呼ぶ回数がおよそ 1.6 倍になり、装置に並べきれなくなるため）。書き方を変えると、同じ n でもう一方の関数を呼ぶ（上限を超えるときは上限にする）。");
            OpsList(left);
            InfoColumn(right, true);
        }

        public void SetRecursionArg(int n)
        {
            var max = RecursionAlgorithm.MaxArg(Variant);
            if (n < 0 || n > max) { OpMessage = RecursionAlgorithm.Function(Variant) + " の n は 0〜" + max + "。"; Refresh(); return; }
            RecursionArg = n;
            OpMessage = "";
            LoadOps();
        }

        /// <summary>
        /// 文字列の操作実験：T と P の文字の札を押すと a→b→c→a と変わる。長さは ± で変える（T は 0〜16 文字、P は 1〜6 文字）。
        /// 変えるたびに、作る操作の並び（text・pattern・search）で実行し直し、search の始まりから見せる。
        /// </summary>
        private void BuildStringExperiment()
        {
            UiKit.Heading(left, "文字列 T とパターン P（文字を押すと a→b→c→a）");
            var table = UiKit.CreateRect("StringTable", left, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            UiKit.MakeColumn(table, 2f);
            UiKit.Height(table, 3 * 38f + 2 * 26f + 8f);
            stringTable = table;
            BuildStringTable();
            var r1 = UiKit.Row(left, "StrLenRow", 42);
            UiKit.Button(r1, "Str_TMinus", "T −1 文字", () => SetTextLength(Strings.Text.Length - 1), 17);
            UiKit.Button(r1, "Str_TPlus", "T +1 文字", () => SetTextLength(Strings.Text.Length + 1), 17);
            UiKit.Button(r1, "Str_PMinus", "P −1 文字", () => SetPatternLength(Strings.Pattern.Length - 1), 17);
            UiKit.Button(r1, "Str_PPlus", "P +1 文字", () => SetPatternLength(Strings.Pattern.Length + 1), 17);
            var r2 = UiKit.Row(left, "StrExRow", 42);
            for (var e = 0; e < ExampleCount; e++)
            {
                var index = e;
                UiKit.Button(r2, "Str_Ex" + e, "例 " + (e + 1), () => SetStrings(StringSpec.FromOps(StringAlgorithm, ExampleInput(index))), 18);
            }
            UiKit.Button(r2, "Str_Random", "乱数で作る", () => SetStrings(StringSpec.FromOps(StringAlgorithm, StringAlgorithm.RandomOps(new SplitMix64(Seed++), 0, Variant))), 18);
            VariantRow(left, LoadOps);
            InfoColumn(right, true);
        }

        /// <summary>T と P の札（StrT_i・StrP_j）を作り直す。</summary>
        private void BuildStringTable()
        {
            if (stringTable == null) return;
            Clear(stringTable);
            // 1 行に 8 文字（T は 2 行、P は 1 行）。札は今ある文字だけ
            void Row(string name, string head, string text, int rows, Action<int> cycle)
            {
                UiKit.Label(stringTable, "Head" + name, head, 17, UiKit.SubTextColor);
                var grid = UiKit.Grid(stringTable, "Grid" + name, new Vector2(48, 34), 8, 4);
                UiKit.Height(grid.transform, rows * 38f);
                for (var i = 0; i < text.Length; i++)
                {
                    var index = i;
                    UiKit.Button(grid.transform, "Str" + name + "_" + i, text[i].ToString(), () => cycle(index), 18);
                }
            }
            Row("T", "T（" + Strings.Text.Length + " 文字。0〜" + StringSpec.MaxText + " 文字）", Strings.Text, 2, i => CycleChar(true, i));
            Row("P", "P（" + Strings.Pattern.Length + " 文字。1〜" + StringSpec.MaxPattern + " 文字）", Strings.Pattern, 1, i => CycleChar(false, i));
        }

        private static char Next(char c) => StringSpec.Alphabet[(StringSpec.Alphabet.IndexOf(c) + 1) % StringSpec.Alphabet.Length];

        /// <summary>T（text が true）または P の i 文字目を次の文字にする。</summary>
        public void CycleChar(bool text, int i)
        {
            var x = Strings.Copy();
            var s = (text ? x.Text : x.Pattern).ToCharArray();
            if (i < 0 || i >= s.Length) return;
            s[i] = Next(s[i]);
            if (text) x.Text = new string(s); else x.Pattern = new string(s);
            SetStrings(x);
        }

        public void SetTextLength(int n)
        {
            if (n < 0 || n > StringSpec.MaxText) { OpMessage = "T は 0〜" + StringSpec.MaxText + " 文字。"; Refresh(); return; }
            var x = Strings.Copy();
            x.Text = n <= x.Text.Length ? x.Text.Substring(0, n) : x.Text + new string('a', n - x.Text.Length);
            SetStrings(x);
        }

        public void SetPatternLength(int n)
        {
            if (n < 1 || n > StringSpec.MaxPattern) { OpMessage = "P は 1〜" + StringSpec.MaxPattern + " 文字（空のパターンは探さない）。"; Refresh(); return; }
            var x = Strings.Copy();
            x.Pattern = n <= x.Pattern.Length ? x.Pattern.Substring(0, n) : x.Pattern + new string('a', n - x.Pattern.Length);
            SetStrings(x);
        }

        public void SetStrings(StringSpec s)
        {
            Strings = s;
            OpMessage = "";
            LoadOps();
            BuildStringTable();
        }

        /// <summary>文字列の操作の並び：T を作る（text の数）、P を作る（pattern の数）、search。今の操作に印。</summary>
        private string StringOpsText(Trace t, int k)
        {
            var rets = t.Events.Select((x, j) => (x, j)).Where(p => p.x.Kind == EventKind.Return).Select(p => p.x).ToList();
            var retAt = t.Events.Select((x, j) => (x, j)).Where(p => p.x.Kind == EventKind.Return).Select(p => p.j).ToList();
            var passes = t.Events.Take(k).Count(x => x.Kind == EventKind.Pass) - 1;
            var lines = new List<string>();
            var m = 0;
            foreach (var (prefix, label) in new[] { ("text", "T を作る"), ("pattern", "P を作る") })
            {
                var count = rets.Skip(m).TakeWhile(x => x.TextArgs["op"].StartsWith(prefix + " ", StringComparison.Ordinal)).Count();
                if (count == 0) continue;
                var now = passes >= m && passes < m + count;
                lines.Add((now ? "▶ " : "　") + (m + 1) + "〜" + (m + count) + ". " + label + "（" + prefix + " " + count + " 個）");
                m += count;
            }
            for (; m < rets.Count; m++)
                lines.Add((passes == m ? "▶ " : "　") + (m + 1) + ". " + rets[m].TextArgs["op"] + (retAt[m] < k ? " → " + rets[m].Result : ""));
            return string.Join("\n", lines);
        }

        /// <summary>変数の値（文字列の教材は、文字の変数 c を文字で出す）。</summary>
        public static string StringVariableText(AlgoEvent e)
        {
            if (e == null || e.Vars.Count == 0) return "—（この処理では、表示する変数の値の変化は無い）";
            return string.Join("　", e.Vars.Select(kv => kv.Key == "c" ? "c = '" + (char)kv.Value + "'" : kv.Key + " = " + kv.Value));
        }

        private void RefreshApplied()
        {
            // 例のボタンで書き方が変わることがあるので、書き方のボタンの印をいつも今の書き方に合わせる
            foreach (var kv in variantButtons)
                if (kv.Value != null) UiKit.SetSelected(kv.Value, kv.Key == Variant);
            var recText = left.GetComponentsInChildren<Text>().FirstOrDefault(x => x.name == "RecArgText");
            if (recText != null && RecursionAlgorithm != null) recText.text = RecursionAlgorithm.Function(Variant) + "(" + RecursionArg + ")";
        }
    }
}
