using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Models.Eng.Circuits;

namespace ILW.Lessons.Eng.Circuit
{
    /// <summary>例の回路の素子（値はパラメータから取る）。</summary>
    public sealed class PartTemplate
    {
        internal PartTemplate(string name, ElementKind kind, int from, int to, string parameter)
        {
            Name = name;
            Kind = kind;
            From = from;
            To = to;
            Parameter = parameter;
        }

        public string Name { get; }
        public ElementKind Kind { get; }
        /// <summary>抵抗の端、電圧源なら −極。</summary>
        public int From { get; }
        /// <summary>抵抗の端、電圧源なら ＋極。</summary>
        public int To { get; }
        /// <summary>値を決めるパラメータ（e1・r1 など）。</summary>
        public string Parameter { get; }
    }

    /// <summary>閉路（電圧則を確かめる輪）：素子をこの順にたどる。Forward が true なら From→To の向き。</summary>
    public sealed class LoopTemplate
    {
        internal LoopTemplate(params (string name, bool forward)[] path) { Path = path; }
        public IReadOnlyList<(string name, bool forward)> Path { get; }
    }

    /// <summary>
    /// 例の回路（節点・素子・スイッチ・導線の端子の並び・閉路）。値の初期値で手計算した結果はテストで照合している。
    /// </summary>
    public sealed class CircuitPreset
    {
        internal CircuitPreset(string id, string[] nodes, PartTemplate[] parts, string switched,
            Dictionary<int, string[]> terminals, LoopTemplate[] loops, Dictionary<string, int> defaults)
        {
            Id = id;
            Nodes = nodes;
            Parts = parts;
            Switched = switched;
            Terminals = terminals;
            Loops = loops;
            Defaults = defaults;
        }

        public string Id { get; }
        public IReadOnlyList<string> Nodes { get; }
        public IReadOnlyList<PartTemplate> Parts { get; }
        /// <summary>スイッチがつながっている素子（開くとその枝が切れる）。スイッチが無ければ null。</summary>
        public string Switched { get; }
        /// <summary>節点ごとに、導線に沿った端子（素子の名前）の並び。</summary>
        public IReadOnlyDictionary<int, string[]> Terminals { get; }
        public IReadOnlyList<LoopTemplate> Loops { get; }
        /// <summary>使うパラメータとその初期値。</summary>
        public IReadOnlyDictionary<string, int> Defaults { get; }
        public IEnumerable<string> UsedParameters => Parts.Select(p => p.Parameter);
    }

    public static class CircuitPresets
    {
        public const string Series = "series";
        public const string Parallel = "parallel";
        public const string Mixed = "mixed";
        public const string Bridge = "bridge";
        public const string TwoSources = "twosources";
        public static readonly IReadOnlyList<string> AllChoices = Array.AsReadOnly(new[] { Series, Parallel, Mixed, Bridge, TwoSources });

        private const int G = 0, A = 1, B = 2, C = 3, M = 3;
        private static PartTemplate Src(string name, int minus, int plus, string p) => new PartTemplate(name, ElementKind.VoltageSource, minus, plus, p);
        private static PartTemplate Res(string name, int a, int b, string p) => new PartTemplate(name, ElementKind.Resistor, a, b, p);
        private static Dictionary<string, int> D(params (string, int)[] kv) => kv.ToDictionary(x => x.Item1, x => x.Item2);

        private static readonly CircuitPreset[] All =
        {
            // 直列：12 V に 1・2・3 Ω。電流 2 A、電圧 2・4・6 V
            new CircuitPreset(Series, new[] { "G", "A", "B", "C" },
                new[] { Src("E1", G, A, "e1"), Res("R1", A, B, "r1"), Res("R2", B, C, "r2"), Res("R3", C, G, "r3") }, null,
                new Dictionary<int, string[]> { { A, new[] { "E1", "R1" } }, { B, new[] { "R1", "R2" } }, { C, new[] { "R2", "R3" } }, { G, new[] { "R3", "E1" } } },
                new[] { new LoopTemplate(("E1", true), ("R1", true), ("R2", true), ("R3", true)) },
                D(("e1", 12), ("r1", 1), ("r2", 2), ("r3", 3))),
            // 並列：12 V に 2・3・6 Ω（R3 にスイッチ）。電流 6・4・2 A、合計 12 A、合成抵抗 1 Ω
            new CircuitPreset(Parallel, new[] { "G", "A" },
                new[] { Src("E1", G, A, "e1"), Res("R1", A, G, "r1"), Res("R2", A, G, "r2"), Res("R3", A, G, "r3") }, "R3",
                new Dictionary<int, string[]> { { A, new[] { "E1", "R1", "R2", "R3" } }, { G, new[] { "E1", "R1", "R2", "R3" } } },
                new[] { new LoopTemplate(("E1", true), ("R1", true)), new LoopTemplate(("R1", false), ("R2", true)) },
                D(("e1", 12), ("r1", 2), ("r2", 3), ("r3", 6))),
            // 直並列：12 V に 2 Ω と（3 Ω ∥ 6 Ω）。合成 4 Ω、電流 3 A、R2 2 A・R3 1 A
            new CircuitPreset(Mixed, new[] { "G", "A", "B" },
                new[] { Src("E1", G, A, "e1"), Res("R1", A, B, "r1"), Res("R2", B, G, "r2"), Res("R3", B, G, "r3") }, null,
                new Dictionary<int, string[]> { { A, new[] { "E1", "R1" } }, { B, new[] { "R1", "R2", "R3" } }, { G, new[] { "E1", "R2", "R3" } } },
                new[] { new LoopTemplate(("E1", true), ("R1", true), ("R2", true)), new LoopTemplate(("R2", false), ("R3", true)) },
                D(("e1", 12), ("r1", 2), ("r2", 3), ("r3", 6))),
            // ホイートストンブリッジ：R1/R2 = R3/R4 で釣り合い、R5 は 0 A（R5 にスイッチ）
            new CircuitPreset(Bridge, new[] { "G", "A", "B", "C" },
                new[] { Src("E1", G, A, "e1"), Res("R1", A, B, "r1"), Res("R2", B, G, "r2"), Res("R3", A, C, "r3"), Res("R4", C, G, "r4"), Res("R5", B, C, "r5") }, "R5",
                new Dictionary<int, string[]> { { A, new[] { "E1", "R1", "R3" } }, { B, new[] { "R1", "R2", "R5" } }, { C, new[] { "R5", "R3", "R4" } }, { G, new[] { "R2", "R4", "E1" } } },
                new[]
                {
                    new LoopTemplate(("E1", true), ("R1", true), ("R2", true)),
                    new LoopTemplate(("R1", true), ("R5", true), ("R3", false)),
                    new LoopTemplate(("R2", false), ("R5", true), ("R4", true)),
                },
                D(("e1", 12), ("r1", 1), ("r2", 2), ("r3", 2), ("r4", 4), ("r5", 5))),
            // 電源が2つ：E1 10 V・E2 5 V、R1 2 Ω・R2 2 Ω・R3 1 Ω。M の電位 15/4 V
            new CircuitPreset(TwoSources, new[] { "G", "A", "B", "M" },
                new[] { Src("E1", G, A, "e1"), Src("E2", G, B, "e2"), Res("R1", A, M, "r1"), Res("R2", B, M, "r2"), Res("R3", M, G, "r3") }, null,
                new Dictionary<int, string[]> { { A, new[] { "E1", "R1" } }, { B, new[] { "E2", "R2" } }, { M, new[] { "R1", "R3", "R2" } }, { G, new[] { "E1", "R3", "E2" } } },
                new[] { new LoopTemplate(("E1", true), ("R1", true), ("R3", true)), new LoopTemplate(("E2", true), ("R2", true), ("R3", true)) },
                D(("e1", 10), ("e2", 5), ("r1", 2), ("r2", 2), ("r3", 1))),
        };

        public static CircuitPreset Get(string id) =>
            All.FirstOrDefault(p => p.Id == id) ?? throw new ArgumentException("例の回路 \"" + id + "\" は無い。", nameof(id));

        /// <summary>値とスイッチから回路を作る。スイッチが開いていれば、その枝の素子は回路に入れない。</summary>
        public static Models.Eng.Circuits.Circuit Build(CircuitPreset p, IReadOnlyDictionary<string, int> values, bool switchClosed)
        {
            var es = new List<Element>();
            foreach (var t in p.Parts)
            {
                if (t.Name == p.Switched && !switchClosed) continue;
                var v = values[t.Parameter];
                es.Add(t.Kind == ElementKind.Resistor ? Element.Resistor(t.Name, t.From, t.To, v) : Element.Source(t.Name, t.From, t.To, v));
            }
            return new Models.Eng.Circuits.Circuit(p.Nodes, es);
        }
    }
}
