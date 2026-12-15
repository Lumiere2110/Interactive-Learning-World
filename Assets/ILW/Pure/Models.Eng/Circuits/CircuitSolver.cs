using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Eng.Circuits
{
    /// <summary>回路を解いた結果（不変）。解けなかったときは <see cref="Solved"/> が false で、<see cref="Problem"/> に理由。</summary>
    public sealed class CircuitSolution
    {
        internal CircuitSolution(Circuit circuit, string problem)
        {
            Circuit = circuit;
            Problem = problem;
        }

        internal CircuitSolution(Circuit circuit, Rational[] potentials, Dictionary<string, Rational> sourceCurrents)
        {
            Circuit = circuit;
            Potentials = Array.AsReadOnly(potentials);
            this.sourceCurrents = sourceCurrents;
        }

        private readonly Dictionary<string, Rational> sourceCurrents;

        public Circuit Circuit { get; }
        public bool Solved => Problem == null;
        public string Problem { get; }
        /// <summary>節点の電位（節点 0 が 0 V）。</summary>
        public IReadOnlyList<Rational> Potentials { get; }

        /// <summary>From から To へ進むときの電位の下がり：電位(From) − 電位(To)。電圧源では −起電力になる。</summary>
        public Rational Drop(Element e) => Potentials[e.From] - Potentials[e.To];

        /// <summary>抵抗の電圧の大きさ ＝ |電位差|。電圧源では起電力。</summary>
        public Rational Voltage(Element e) => e.Kind == ElementKind.Resistor ? Drop(e).Abs() : e.Value;

        /// <summary>
        /// 素子を From→To の向きに流れる電流（負なら逆向き）。抵抗はオームの法則 I = (電位(From) − 電位(To)) / R。
        /// 電圧源は −極（From）から＋極（To）へ電源の中を流れる電流（＝＋極から回路へ出ていく電流）。
        /// </summary>
        public Rational Current(Element e)
        {
            if (!Solved) throw new InvalidOperationException("回路が解けていない：" + Problem);
            return e.Kind == ElementKind.Resistor ? Drop(e) / e.Value : sourceCurrents[e.Name];
        }

        /// <summary>抵抗が使う電力（V × I ≥ 0）、電圧源が出す電力（起電力 × 電流）。</summary>
        public Rational Power(Element e) => e.Kind == ElementKind.Resistor ? Drop(e) * Current(e) : e.Value * Current(e);
    }

    /// <summary>
    /// 修正節点解析：各節点（基準の節点 0 以外）で電流則を立て、電圧源ごとに「＋極の電位 − −極の電位 ＝ 起電力」と
    /// 電圧源の電流を未知数に加え、分数のガウスの消去法で解く。解が1つに決まらなければ理由を返す（黙って 0 にしない）。
    /// </summary>
    public static class CircuitSolver
    {
        public static CircuitSolution Solve(Circuit c)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            var n = c.NodeCount;

            // どの素子にもつながっていない節点、基準の節点と素子でつながっていない節点は電位が決まらない
            var connected = Reach(c, 0);
            var floating = Enumerable.Range(1, n - 1).Where(v => !connected[v]).ToList();
            if (floating.Count > 0)
                return new CircuitSolution(c, "節点 " + string.Join("・", floating.Select(v => c.NodeLabels[v])) + " が基準の節点 " + c.NodeLabels[0] +
                                              " とつながっていないので、電位が決まらない。");

            var sources = c.Sources.ToList();
            var size = (n - 1) + sources.Count;
            var a = new Rational[size, size + 1];
            for (var i = 0; i < size; i++)
                for (var j = 0; j <= size; j++)
                    a[i, j] = Rational.Zero;
            int Row(int node) => node - 1; // 節点 0 は式を立てない

            // 電流則：節点から出ていく電流の和 = 0
            foreach (var e in c.Resistors)
            {
                var g = e.Value.Inverse();
                void Add(int r, int col, Rational v) { if (r >= 0 && col >= 0) a[r, col] += v; }
                Add(Row(e.From), Row(e.From), g);
                Add(Row(e.From), Row(e.To), -g);
                Add(Row(e.To), Row(e.To), g);
                Add(Row(e.To), Row(e.From), -g);
            }
            for (var k = 0; k < sources.Count; k++)
            {
                var s = sources[k];
                var col = (n - 1) + k; // 電源の電流：＋極（To）から回路へ出ていく
                if (s.To > 0) a[Row(s.To), col] -= Rational.One;
                if (s.From > 0) a[Row(s.From), col] += Rational.One;
                // 電位(To) − 電位(From) = 起電力
                var r = (n - 1) + k;
                if (s.To > 0) a[r, Row(s.To)] += Rational.One;
                if (s.From > 0) a[r, Row(s.From)] -= Rational.One;
                a[r, size] = s.Value;
            }

            var x = SolveLinear(a, size);
            if (x == null)
                return new CircuitSolution(c, "電圧が1つに決まらない（電圧の違う電源が並んでいる・電源だけで輪になっている など）。");
            var potentials = new Rational[n];
            potentials[0] = Rational.Zero;
            for (var v = 1; v < n; v++) potentials[v] = x[Row(v)];
            var currents = new Dictionary<string, Rational>();
            for (var k = 0; k < sources.Count; k++) currents[sources[k].Name] = x[(n - 1) + k];
            return new CircuitSolution(c, potentials, currents);
        }

        private static bool[] Reach(Circuit c, int start)
        {
            var seen = new bool[c.NodeCount];
            var stack = new Stack<int>();
            stack.Push(start);
            while (stack.Count > 0)
            {
                var v = stack.Pop();
                if (seen[v]) continue;
                seen[v] = true;
                foreach (var e in c.Elements)
                {
                    if (e.From == v) stack.Push(e.To);
                    if (e.To == v) stack.Push(e.From);
                }
            }
            return seen;
        }

        /// <summary>拡大係数行列のガウス–ジョルダンの消去法（分数なので誤差なし）。解が1つでなければ null。</summary>
        private static Rational[] SolveLinear(Rational[,] a, int size)
        {
            for (var col = 0; col < size; col++)
            {
                var pivot = -1;
                for (var r = col; r < size; r++) if (!a[r, col].IsZero) { pivot = r; break; }
                if (pivot < 0) return null;
                if (pivot != col)
                    for (var j = 0; j <= size; j++) { var t = a[col, j]; a[col, j] = a[pivot, j]; a[pivot, j] = t; }
                var p = a[col, col];
                for (var j = col; j <= size; j++) a[col, j] /= p;
                for (var r = 0; r < size; r++)
                {
                    if (r == col || a[r, col].IsZero) continue;
                    var f = a[r, col];
                    for (var j = col; j <= size; j++) a[r, j] -= f * a[col, j];
                }
            }
            var x = new Rational[size];
            for (var i = 0; i < size; i++) x[i] = a[i, size];
            return x;
        }
    }
}
