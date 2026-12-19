using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using static ILW.Algo.Core.AlgoArgs;

namespace ILW.Algo.Applied
{
    /// <summary>
    /// A* 探索（グラフ理論研究室、第 6 段階③）：8 × 6 の格子の地図で、スタートからゴールまでの最短の歩数（上下左右に 1 歩ずつ）を求める。
    /// 候補のマスのうち f = g + h（g：スタートからの歩数、h：ゴールまでの見込み）が最小のものを調べ、隣の g を更新する。f が同じなら h が小さい方、それも同じなら上の行・左の列を先にする。
    /// 書き方 astar は h = マンハッタン距離（横と縦の差の合計。壁を考えないので実際の歩数以下）、書き方 zero は h = 0（ダイクストラ法と同じ）。
    /// ゴールを調べた時点で終わり、その g を返す（道が無ければ −1）。調べたマスの数は count。
    /// 処理と行の印は表示する C のコードと一対一で、gcc で一致をテストしている。
    /// </summary>
    public sealed class AStar : OptimizationBase, IMapAlgorithm
    {
        public const string Id = "info.graph.astar";
        public const int W = 8, H = 6, Inf = 99;
        public static readonly AStar Instance = new AStar();

        string IArrayAlgorithm.Id => Id;
        public override IReadOnlyList<string> VariantIds { get; } = new[] { "astar", "zero" };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("cand_yes", "cand_no"), ("relax_yes", "relax_no") };
        public int Capacity => W * H;
        public int MapWidth => W;
        public int MapHeight => H;

        public override IReadOnlyList<StructureOp> Operations { get; } = new[]
        {
            new StructureOp(1, "start", "スタートを (x, y) にする", "x", "y"),
            new StructureOp(2, "goal", "ゴールを (x, y) にする", "x", "y"),
            new StructureOp(3, "wall", "(x, y) に壁を置く", "x", "y"),
            new StructureOp(4, "search", "最短の歩数を求める"),
        };

        protected override IReadOnlyDictionary<string, int[]> Codes { get; } = new Dictionary<string, int[]> { ["astar"] = new[] { 1, 2, 3, 4 }, ["zero"] = new[] { 1, 2, 3, 4 } };

        private static string[] Cand => new[] { "x", "y", "g", "h", "f", "bf", "bh", "why" };
        private static string[] Next => new[] { "x", "y", "dir" };
        private static string[] Relax => new[] { "x", "y", "ng", "gv" };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } =
            new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0], ["op"] = new[] { "k", "op" }, ["ret"] = new[] { "op", "r" },
                ["set_start"] = new[] { "x", "y" }, ["set_start_y"] = new[] { "x", "y" },
                ["set_goal"] = new[] { "x", "y" }, ["set_goal_y"] = new[] { "x", "y" },
                ["wall"] = new[] { "x", "y" },
                ["fill_g"] = new string[0], ["fill_open"] = new string[0], ["fill_done"] = new string[0], ["fill_from"] = new string[0],
                ["count0"] = new string[0], ["begin"] = new[] { "x", "y" }, ["open_s"] = new[] { "x", "y" },
                ["round"] = new[] { "k" },
                ["cand_yes"] = Cand, ["cand_no"] = Cand, ["better"] = new[] { "x", "y", "f" },
                ["none_yes"] = new string[0], ["none_no"] = new[] { "x", "y" },
                ["take"] = new[] { "x", "y", "g", "h", "f" }, ["done1"] = new[] { "x", "y" }, ["count_up"] = new[] { "k" },
                ["reach_yes"] = new[] { "x", "y", "d" }, ["reach_no"] = new[] { "x", "y" },
                ["next_yes"] = Next, ["next_out"] = Next, ["next_wall"] = Next, ["next_done"] = Next,
                ["relax_yes"] = Relax, ["relax_no"] = Relax,
                ["upd"] = new[] { "x", "y", "ng" }, ["from_set"] = new[] { "x", "y", "px", "py" }, ["open_set"] = new[] { "x", "y" },
            };

        /// <summary>上・下・左・右（C のコードの dx・dy と同じ順）。</summary>
        public static readonly int[] Dx = { 0, 0, -1, 1 }, Dy = { -1, 1, 0, 0 };
        private static string[] DirNames => new[] { "上", "下", "左", "右" };

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            OpCodes(variantId);
            var r = new OpRecorder();
            var initial = new Dictionary<string, int> { ["sx"] = 0, ["sy"] = 0, ["gx"] = W - 1, ["gy"] = H - 1, ["count"] = 0, ["best"] = -1 };
            foreach (var kv in initial) r.Ptr[kv.Key] = kv.Value;
            for (var k = 0; k < input.Count; k++)
            {
                var (code, a, b) = StructureOps.Decode(input[k]);
                CheckOp(code, variantId);
                var opText = StructureOps.Format(this, input[k]);
                if (code != 4 && (a >= W || b >= H)) throw new InvalidOperationException("マスは x = 0〜" + (W - 1) + "、y = 0〜" + (H - 1) + "。");
                r.Op(k, opText);
                switch (code)
                {
                    case 1:
                    case 2:
                    {
                        var start = code == 1;
                        if (r.Get("wall", b * W + a) == 1) throw new InvalidOperationException("(" + a + ", " + b + ") は壁なので、" + (start ? "スタート" : "ゴール") + "にできない。");
                        var key = start ? "set_start" : "set_goal";
                        r.Point(start ? "sx" : "gx", a, start ? "start" : "goal", V("x", a, "y", b), key, T("x", S(a), "y", S(b)));
                        r.Point(start ? "sy" : "gy", b, null, null, key + "_y", T("x", S(a), "y", S(b)));
                        r.Return(0, opText);
                        break;
                    }
                    case 3:
                        if (r.Get("wall", b * W + a) == 1) throw new InvalidOperationException("(" + a + ", " + b + ") にはもう壁がある。");
                        if ((a == r.Ptr["sx"] && b == r.Ptr["sy"]) || (a == r.Ptr["gx"] && b == r.Ptr["gy"]))
                            throw new InvalidOperationException("スタートとゴールのマスには壁を置けない。");
                        r.Set("wall", b * W + a, 1, "wall", V("x", a, "y", b), "wall", T("x", S(a), "y", S(b)));
                        r.Return(0, opText);
                        break;
                    default:
                        if (r.Ptr["sx"] == r.Ptr["gx"] && r.Ptr["sy"] == r.Ptr["gy"]) throw new InvalidOperationException("スタートとゴールは別のマスにする。");
                        r.Return(Search(r, variantId == "astar"), opText);
                        break;
                }
            }
            return r.Build(new ArrayState(new int[0], pointers: initial));
        }

        /// <summary>見込みの歩数 h（astar はマンハッタン距離、zero は 0）。</summary>
        public static int Heuristic(bool astar, int x, int y, int gx, int gy) => astar ? Math.Abs(x - gx) + Math.Abs(y - gy) : 0;

        private static int Search(OpRecorder r, bool astar)
        {
            int sx = r.Ptr["sx"], sy = r.Ptr["sy"], gx = r.Ptr["gx"], gy = r.Ptr["gy"];
            int Hh(int x, int y) => Heuristic(astar, x, y, gx, gy);
            string Inf2(int v) => v >= Inf ? "∞" : S(v);
            r.Fill("g", W * H, Inf, 0, null, null, "fill_g", T());
            r.Fill("open", W * H, 0, 0, null, null, "fill_open", T());
            r.Fill("done", W * H, 0, 0, null, null, "fill_done", T());
            r.Fill("from", W * H, -1, 0, null, null, "fill_from", T());
            r.Point("count", 0, null, null, "count0", T());
            r.Set("g", sy * W + sx, 0, "begin", V("sx", sx, "sy", sy), "begin", T("x", S(sx), "y", S(sy)));
            r.Set("open", sy * W + sx, 1, null, null, "open_s", T("x", S(sx), "y", S(sy)));
            while (true)
            {
                var count = r.Ptr["count"];
                r.Point("best", -1, "round", V("count", count), "round", T("k", S(count + 1)));
                int bx = -1, by = -1, bf = Inf, bh = Inf;
                for (var y = 0; y < H; y++)
                for (var x = 0; x < W; x++)
                {
                    if (r.Get("open", y * W + x) != 1) continue;
                    int gv = r.Get("g", y * W + x), h = Hh(x, y), f = gv + h;
                    var yes = f < bf || (f == bf && h < bh);
                    string why;
                    if (bf >= Inf) why = "まだ候補が無い";
                    else if (f < bf) why = "今の候補の f = " + S(bf) + " より小さい";
                    else if (f > bf) why = "今の候補の f = " + S(bf) + " より大きい";
                    else why = "今の候補と f が同じで、h = " + S(h) + (h < bh ? " は今の候補の h = " + S(bh) + " より小さい" : " は今の候補の h = " + S(bh) + " 以上");
                    r.Compare(y * W + x, by * W + bx, yes, "cand", new Dictionary<string, int> { ["x"] = x, ["y"] = y, ["f"] = f, ["bf"] = bf }, yes ? "cand_yes" : "cand_no",
                        T("x", S(x), "y", S(y), "g", S(gv), "h", S(h), "f", S(f), "bf", Inf2(bf), "bh", Inf2(bh), "why", why));
                    if (!yes) continue;
                    r.Point("best", y * W + x, "better", V("x", x, "y", y, "f", f), "better", T("x", S(x), "y", S(y), "f", S(f)));
                    bx = x; by = y; bf = f; bh = h;
                }
                var none = bx == -1;
                r.Step("none", V("count", count), none ? "none_yes" : "none_no", none ? T() : T("x", S(bx), "y", S(by)));
                if (none) return -1;
                var b = by * W + bx;
                int bg = r.Get("g", b), bhh = Hh(bx, by);
                r.Set("open", b, 0, "take", V("bx", bx, "by", by), "take", T("x", S(bx), "y", S(by), "g", S(bg), "h", S(bhh), "f", S(bg + bhh)));
                r.Set("done", b, 1, null, null, "done1", T("x", S(bx), "y", S(by)));
                r.Point("count", count + 1, null, null, "count_up", T("k", S(count + 1)));
                var reach = bx == gx && by == gy;
                r.Step("reach", V("bx", bx, "by", by), reach ? "reach_yes" : "reach_no", reach ? T("x", S(bx), "y", S(by), "d", S(bg)) : T("x", S(bx), "y", S(by)));
                if (reach) return bg;
                for (var k = 0; k < 4; k++)
                {
                    int nx = bx + Dx[k], ny = by + Dy[k];
                    var inside = nx >= 0 && nx < W && ny >= 0 && ny < H;
                    var key = !inside ? "next_out" : r.Get("wall", ny * W + nx) == 1 ? "next_wall" : r.Get("done", ny * W + nx) == 1 ? "next_done" : "next_yes";
                    r.Step("next", V("nx", nx, "ny", ny), key, T("x", S(nx), "y", S(ny), "dir", DirNames[k]));
                    if (key != "next_yes") continue;
                    var n = ny * W + nx;
                    int ng = bg + 1, old = r.Get("g", n);
                    var better = ng < old;
                    r.Compare(n, b, better, "relax", V("nx", nx, "ny", ny), better ? "relax_yes" : "relax_no", T("x", S(nx), "y", S(ny), "ng", S(ng), "gv", Inf2(old)));
                    if (!better) continue;
                    r.Set("g", n, ng, "upd", V("nx", nx, "ny", ny), "upd", T("x", S(nx), "y", S(ny), "ng", S(ng)));
                    r.Set("from", n, b, null, null, "from_set", T("x", S(nx), "y", S(ny), "px", S(bx), "py", S(by)));
                    r.Set("open", n, 1, null, null, "open_set", T("x", S(nx), "y", S(ny)));
                }
            }
        }

        // ---- 状態の読み方 ----

        private static List<int> Cells(ArrayState s, string name, int otherwise = 0)
        {
            var l = s.List(name);
            return Enumerable.Range(0, W * H).Select(i => i < l.Count ? l[i] : otherwise).ToList();
        }

        /// <summary>行ごとの印を 1 つの数に（x 列目が 1 なら 2^x を足す）。C のテスト用の main と同じ。</summary>
        private static IEnumerable<int> RowBits(IReadOnlyList<int> cells) =>
            Enumerable.Range(0, H).Select(y => Enumerable.Range(0, W).Sum(x => cells[y * W + x] != 0 ? 1 << x : 0));

        /// <summary>C のテスト用の main と同じ形（" sx sy gx gy count / wall の行 / open の行 / done の行 / g / from"）。</summary>
        public string Dump(ArrayState s, string variantId) =>
            " " + S(P(s, "sx")) + " " + S(P(s, "sy")) + " " + S(P(s, "gx")) + " " + S(P(s, "gy")) + " " + S(P(s, "count")) +
            " /" + Join(RowBits(Cells(s, "wall"))) + " /" + Join(RowBits(Cells(s, "open"))) + " /" + Join(RowBits(Cells(s, "done"))) +
            " /" + Join(Cells(s, "g")) + " /" + Join(Cells(s, "from"));

        public string Show(ArrayState s, string variantId)
        {
            var walls = Cells(s, "wall").Count(v => v == 1);
            return "スタート (" + P(s, "sx") + ", " + P(s, "sy") + ")、ゴール (" + P(s, "gx") + ", " + P(s, "gy") + ")、壁 " + walls + " 個。調べたマス " + P(s, "count") + " 個";
        }

        public string ProblemText(IReadOnlyList<int> ops, string variantId)
        {
            var m = MapOf(ops);
            return W + " × " + H + " の地図、スタート (" + m.Sx + ", " + m.Sy + ")、ゴール (" + m.Gx + ", " + m.Gy + ")、壁 " + m.WallCount + " 個";
        }

        /// <summary>調べたマスの数（search の後の count）。search が無ければ −1。</summary>
        public int Examined(IReadOnlyList<int> ops, string variantId) =>
            ops.Count == 0 || StructureOps.Decode(ops.Last()).code != 4 ? -1 : P(Run(ops, variantId).Final, "count");

        public override string ExampleNote(IReadOnlyList<int> ops, string variantId)
        {
            var a = Examined(ops, "astar");
            if (a < 0) return "";
            var z = Examined(ops, "zero");
            return "調べるマス：A* は " + a + " 個、h = 0（ダイクストラ法）は " + z + " 個。";
        }

        /// <summary>経路（ゴールから from をたどってスタートまで。ゴールを調べ終えていなければ空）。</summary>
        public static List<int> Path(ArrayState s)
        {
            int gx = P(s, "gx", W - 1), gy = P(s, "gy", H - 1);
            var done = Cells(s, "done");
            var from = Cells(s, "from", -1);
            var path = new List<int>();
            if (done[gy * W + gx] != 1) return path;
            for (var c = gy * W + gx; c >= 0 && path.Count <= W * H; c = from[c]) path.Add(c);
            return path;
        }

        public GridView View(ArrayState s, AlgoEvent e, string variantId)
        {
            var astar = variantId == "astar";
            var g = GridView.Make(H, W);
            for (var x = 0; x < W; x++) g.ColLabels[x] = "x " + x;
            for (var y = 0; y < H; y++) g.RowLabels[y] = "y " + y;
            int sx = P(s, "sx"), sy = P(s, "sy"), gx = P(s, "gx", W - 1), gy = P(s, "gy", H - 1);
            var wall = Cells(s, "wall");
            var gs = Cells(s, "g");
            var open = Cells(s, "open");
            var done = Cells(s, "done");
            var from = Cells(s, "from");
            // 探し始めたか：from を −1 で埋めた後（スタートの from は −1 のまま）、または g を ∞ で埋めた後
            var started = from.Any(v => v == -1) || gs.Any(v => v == Inf);
            int Hh(int x, int y) => Heuristic(astar, x, y, gx, gy);
            for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
            {
                var i = y * W + x;
                var mark = x == sx && y == sy ? "S" : x == gx && y == gy ? "G" : "";
                if (wall[i] == 1) { g.Put(y, x, "壁", GridRole.Dim); continue; }
                var known = started && gs[i] < Inf;
                var value = !known ? "" : astar ? gs[i] + "+" + Hh(x, y) : S(gs[i]);
                var role = !known ? GridRole.Empty : done[i] == 1 ? GridRole.Chosen : open[i] == 1 ? GridRole.Normal : GridRole.Empty;
                g.Put(y, x, mark.Length > 0 && value.Length > 0 ? mark + "\n" + value : mark + value, role);
            }
            var path = started ? Path(s) : new List<int>();
            foreach (var c in path) g.Mark(c / W, c % W, GridRole.Pointed);
            var best = P(s, "best", -1);
            if (started && best >= 0 && path.Count == 0) g.Mark(best / W, best % W, GridRole.Pointed);
            if (e != null && started)
            {
                if (e.LineId == "cand") g.Mark(e.Vars["y"], e.Vars["x"], GridRole.Compared);
                else if (e.LineId == "take" || e.LineId == "reach") g.Mark(e.Vars["by"], e.Vars["bx"], GridRole.Compared);
                else if (e.LineId == "next" || e.LineId == "relax") g.Mark(e.Vars["ny"], e.Vars["nx"], GridRole.Compared);
                else if (e.LineId == "upd") g.Mark(e.Vars["ny"], e.Vars["nx"], GridRole.Written);
            }
            g.Lines.Add("S = スタート (" + sx + ", " + sy + ")、G = ゴール (" + gx + ", " + gy + ")");
            g.Lines.Add(astar ? "マスの数は g + h（g：歩数、h：ゴールまでの横と縦の差の合計）" : "マスの数は g（スタートからの歩数。h = 0 なので f = g）");
            if (started)
            {
                var line = "調べたマス " + P(s, "count") + " 個・候補 " + open.Count(v => v == 1) + " 個";
                if (path.Count > 0) line += "。最短 " + gs[gy * W + gx] + " 歩（紫が経路）";
                else if (e != null && (e.TextKey == "none_yes" || (e.Kind == EventKind.Return && e.Result < 0))) line += "。候補が無くなった：ゴールへの道は無い";
                else if (best >= 0) line += "。今の候補 (" + best % W + ", " + best / W + ")：f = " + (gs[best] + Hh(best % W, best / W));
                g.Lines.Add(line);
            }
            return g;
        }

        // ---- 操作実験（地図） ----

        public MapSpec MapOf(IReadOnlyList<int> ops)
        {
            var m = MapSpec.Empty(W, H);
            m.Sx = 0; m.Sy = 0; m.Gx = W - 1; m.Gy = H - 1;
            foreach (var op in ops)
            {
                var (code, a, b) = StructureOps.Decode(op);
                if (a >= W || b >= H) continue;
                if (code == 1) { m.Sx = a; m.Sy = b; }
                else if (code == 2) { m.Gx = a; m.Gy = b; }
                else if (code == 3) m.Walls[a, b] = true;
            }
            return m;
        }

        public int[] OpsOfMap(MapSpec m, string variantId)
        {
            OpCodes(variantId);
            var ops = new List<int> { StructureOps.Encode(1, m.Sx, m.Sy), StructureOps.Encode(2, m.Gx, m.Gy) };
            for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
                if (m.Walls[x, y]) ops.Add(StructureOps.Encode(3, x, y));
            ops.Add(StructureOps.Encode(4));
            return ops.ToArray();
        }

        public IReadOnlyList<GridParam> Params(string variantId)
        {
            OpCodes(variantId);
            return new GridParam[0];
        }

        public int[] ParamsOf(IReadOnlyList<int> ops, string variantId) => new int[0];

        public int[] OpsOf(IReadOnlyList<int> v, string variantId) => OpsOfMap(MapOf(new int[0]), variantId);

        /// <summary>乱数の地図：スタートとゴール（マンハッタン距離 5 以上）と、壁 6〜14 個。</summary>
        public int[] RandomOps(SplitMix64 rng, int count, string variantId)
        {
            var m = MapSpec.Empty(W, H);
            do
            {
                m.Sx = rng.NextInt(0, W - 1); m.Sy = rng.NextInt(0, H - 1);
                m.Gx = rng.NextInt(0, W - 1); m.Gy = rng.NextInt(0, H - 1);
            } while (Math.Abs(m.Sx - m.Gx) + Math.Abs(m.Sy - m.Gy) < 5);
            var walls = rng.NextInt(6, 14);
            while (m.WallCount < walls)
            {
                int x = rng.NextInt(0, W - 1), y = rng.NextInt(0, H - 1);
                if ((x == m.Sx && y == m.Sy) || (x == m.Gx && y == m.Gy)) continue;
                m.Walls[x, y] = true;
            }
            return OpsOfMap(m, variantId);
        }
    }
}
