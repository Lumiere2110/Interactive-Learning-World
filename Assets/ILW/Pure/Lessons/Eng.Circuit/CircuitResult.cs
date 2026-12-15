using System.Collections.Generic;
using System.Linq;
using ILW.Models.Eng.Circuits;

namespace ILW.Lessons.Eng.Circuit
{
    /// <summary>「直流回路」教材の計算結果（不変）。すべて Model Engine の値をそのまま持つ。</summary>
    public sealed class CircuitResult
    {
        internal CircuitResult(CircuitPreset preset, IReadOnlyDictionary<string, int> values, bool switchClosed)
        {
            Preset = preset;
            Values = new Dictionary<string, int>(values.Where(kv => preset.UsedParameters.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value));
            SwitchClosed = switchClosed;
            Circuit = CircuitPresets.Build(preset, values, switchClosed);
            Solution = CircuitSolver.Solve(Circuit);
            Reduction = SeriesParallel.Reduce(Circuit);
            var wires = new Dictionary<int, IReadOnlyList<Rational>>();
            if (Solution.Solved)
                foreach (var kv in preset.Terminals)
                {
                    // 端子から入る電流を順に足す（電流則）。スイッチで外れた素子の端子は 0 として扱う（導線の形はそのまま描くため）
                    var along = new List<Rational>();
                    var sum = Rational.Zero;
                    for (var k = 0; k + 1 < kv.Value.Length; k++)
                    {
                        var e = Circuit.Elements.FirstOrDefault(x => x.Name == kv.Value[k]);
                        if (e != null) sum += WireCurrents.IntoNode(Solution, e, kv.Key);
                        along.Add(sum);
                    }
                    wires[kv.Key] = along.AsReadOnly();
                }
            Wires = wires;
        }

        public CircuitPreset Preset { get; }
        /// <summary>この回路で使う値（パラメータ → Ω または V）。</summary>
        public IReadOnlyDictionary<string, int> Values { get; }
        public bool SwitchClosed { get; }
        public Models.Eng.Circuits.Circuit Circuit { get; }
        public CircuitSolution Solution { get; }
        public SeriesParallelResult Reduction { get; }
        /// <summary>
        /// 節点ごとの導線の電流：<see cref="CircuitPreset.Terminals"/> の並び（スイッチで外れた素子を除く）で、
        /// k 番目と k+1 番目の端子の間を k→k+1 の向きに流れる電流（スイッチで外れた素子の端子も並びに含め、その分は 0）。
        /// </summary>
        public IReadOnlyDictionary<int, IReadOnlyList<Rational>> Wires { get; }

        /// <summary>導線の端子の並び（スイッチで外れた素子も含む）。</summary>
        public IReadOnlyList<string> TerminalsOf(int node) => Preset.Terminals[node];

        /// <summary>素子が回路に入っているか（スイッチが開いていれば、その枝の素子は入らない）。</summary>
        public bool Contains(string element) => Circuit.Elements.Any(e => e.Name == element);
    }
}
