using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core;
using ILW.Models.Eng.Circuits;

namespace ILW.Lessons.Eng.Circuit
{
    /// <summary>
    /// 「直流回路」の文章を、教材データ（texts）のテンプレートと計算結果から組み立てる。
    /// 数はすべて計算結果（分数）から取り、整数でなければ分数と小数を並べる。
    /// </summary>
    public sealed class CircuitTexts
    {
        private readonly LessonDefinition definition;

        public CircuitTexts(LessonDefinition definition)
        {
            this.definition = definition ?? throw new ArgumentNullException(nameof(definition));
        }

        public static IEnumerable<TextRequirement> Requirements()
        {
            yield return new TextRequirement("value.fraction", "fraction", "decimal");
            yield return new TextRequirement("element.resistor", "name", "r", "v", "i");
            yield return new TextRequirement("element.resistor.zero", "name", "p");
            yield return new TextRequirement("element.resistor.off", "name");
            yield return new TextRequirement("element.source", "name", "e", "i", "p");
            yield return new TextRequirement("element.source.charging", "name", "e", "i", "p");
            yield return new TextRequirement("element.power", "name", "p", "v", "i");
            yield return new TextRequirement("node.kcl", "node", "v", "in", "out");
            yield return new TextRequirement("node.term", "i", "name");
            yield return new TextRequirement("loop.kvl", "loop", "terms");
            yield return new TextRequirement("loop.term", "sign", "v", "name");
            yield return new TextRequirement("power.balance", "supplied", "used", "list");
            yield return new TextRequirement("combine.title", "step");
            yield return new TextRequirement("combine.series", "a", "av", "b", "bv", "v", "name");
            yield return new TextRequirement("combine.parallel", "a", "av", "b", "bv", "v", "name");
            yield return new TextRequirement("combine.dangling", "a");
            yield return new TextRequirement("combine.result.title");
            yield return new TextRequirement("combine.result", "r", "e", "i");
            yield return new TextRequirement("combine.none.title");
            yield return new TextRequirement("bridge.balanced", "a", "b");
            yield return new TextRequirement("bridge.unbalanced", "a", "b", "i");
            yield return new TextRequirement("bridge.open");
            yield return new TextRequirement("unsolved", "reason");
            yield return new TextRequirement("title.element", "name");
            yield return new TextRequirement("title.node", "node");
            yield return new TextRequirement("title.loops");
            yield return new TextRequirement("title.power");
            yield return new TextRequirement("title.bridge");
            yield return new TextRequirement("title.unsolved");
            yield return new TextRequirement("word.none");
            foreach (var r in CircuitExercises.Requirements()) yield return r;
        }

        public string T(string key) => definition.Text(key);
        public string Fill(string key, params string[] nv) => TextTemplate.Fill(definition.Text(key), nv);

        /// <summary>数の表し方：整数ならそのまま、そうでなければ「4/3（≈ 1.33）」。</summary>
        public string V(Rational x) => x.IsInteger ? x.ToString() : Fill("value.fraction", "fraction", x.ToString(), "decimal", x.ToDecimalString());

        public string Element(CircuitResult r, string name)
        {
            var c = r.Circuit;
            if (c.Elements.All(e => e.Name != name)) return Fill("element.resistor.off", "name", name);
            var e = c[name];
            var s = r.Solution;
            var i = s.Current(e);
            if (e.Kind == ElementKind.VoltageSource)
                return Fill(i.Sign < 0 ? "element.source.charging" : "element.source", "name", e.Name, "e", V(e.Value), "i", V(i.Abs()), "p", V(s.Power(e).Abs()));
            if (i.IsZero) return Fill("element.resistor.zero", "name", e.Name, "p", V(s.Potentials[e.From]));
            return Fill("element.resistor", "name", e.Name, "r", V(e.Value), "v", V(s.Voltage(e)), "i", V(i.Abs())) + "\n"
                   + Fill("element.power", "name", e.Name, "p", V(s.Power(e)), "v", V(s.Voltage(e)), "i", V(i.Abs()));
        }

        /// <summary>節点の電流則：入る電流の和 ＝ 出る電流の和。</summary>
        public string Node(CircuitResult r, int node)
        {
            var s = r.Solution;
            var ins = new List<string>();
            var outs = new List<string>();
            foreach (var e in r.Circuit.Elements.Where(e => e.From == node || e.To == node))
            {
                var into = WireCurrents.IntoNode(s, e, node);
                if (into.IsZero) continue;
                var term = Fill("node.term", "i", V(into.Abs()), "name", e.Name);
                if (into.Sign > 0) ins.Add(term); else outs.Add(term);
            }
            return Fill("node.kcl", "node", r.Circuit.NodeLabels[node], "v", V(s.Potentials[node]),
                "in", ins.Count == 0 ? T("word.none") : string.Join(" ＋ ", ins),
                "out", outs.Count == 0 ? T("word.none") : string.Join(" ＋ ", outs));
        }

        /// <summary>閉路の電圧則：素子をたどるときの電位の上がり（＋）・下がり（−）の和が 0。</summary>
        public IEnumerable<string> Loops(CircuitResult r)
        {
            var s = r.Solution;
            var c = r.Circuit;
            foreach (var loop in r.Preset.Loops)
            {
                if (loop.Path.Any(p => c.Elements.All(e => e.Name != p.name))) continue; // スイッチで切れた輪
                var terms = new List<string>();
                foreach (var (name, forward) in loop.Path)
                {
                    var e = c[name];
                    var from = forward ? e.From : e.To;
                    var to = forward ? e.To : e.From;
                    var rise = s.Potentials[to] - s.Potentials[from];
                    terms.Add(Fill("loop.term", "sign", rise.Sign < 0 ? "−" : "＋", "v", V(rise.Abs()), "name", name));
                }
                yield return Fill("loop.kvl", "loop", string.Join("→", loop.Path.Select(p => p.name)), "terms", string.Join(" ", terms));
            }
        }

        public string Power(CircuitResult r)
        {
            var s = r.Solution;
            var c = r.Circuit;
            var supplied = c.Sources.Aggregate(Rational.Zero, (a, e) => a + s.Power(e));
            var used = c.Resistors.Aggregate(Rational.Zero, (a, e) => a + s.Power(e));
            return Fill("power.balance", "supplied", V(supplied), "used", V(used),
                "list", string.Join(" ＋ ", c.Resistors.Select(e => e.Name + " " + V(s.Power(e)))));
        }

        /// <summary>合成抵抗をまとめる手順（計算過程）。まとめられなければその理由。</summary>
        public IEnumerable<CalculationStep> Combine(CircuitResult r)
        {
            var sp = r.Reduction;
            var k = 0;
            foreach (var st in sp.Steps)
            {
                k++;
                string text;
                switch (st.Kind)
                {
                    case CombineKind.Series:
                        text = Fill("combine.series", "a", st.First, "av", V(st.FirstValue), "b", st.Second, "bv", V(st.SecondValue), "v", V(st.Value), "name", st.Result);
                        break;
                    case CombineKind.Parallel:
                        text = Fill("combine.parallel", "a", st.First, "av", V(st.FirstValue), "b", st.Second, "bv", V(st.SecondValue), "v", V(st.Value), "name", st.Result);
                        break;
                    default:
                        text = Fill("combine.dangling", "a", st.First);
                        break;
                }
                yield return new CalculationStep(Fill("combine.title", "step", k.ToString()), text);
            }
            if (sp.Reduced && r.Solution.Solved)
            {
                var e = r.Circuit.Sources.Single();
                yield return new CalculationStep(T("combine.result.title"),
                    Fill("combine.result", "r", V(sp.Equivalent.Value), "e", V(e.Value), "i", V(r.Solution.Current(e))));
            }
            else yield return new CalculationStep(T("combine.none.title"), sp.Problem ?? T("word.none"));
        }

        public string BridgeNote(CircuitResult r)
        {
            if (!r.SwitchClosed) return T("bridge.open");
            var v = r.Values;
            var a = v["r1"] * v["r4"];
            var b = v["r2"] * v["r3"];
            return a == b
                ? Fill("bridge.balanced", "a", a.ToString(), "b", b.ToString())
                : Fill("bridge.unbalanced", "a", a.ToString(), "b", b.ToString(), "i", V(r.Solution.Current(r.Circuit["R5"]).Abs()));
        }

        public IReadOnlyList<Explanation> Explain(CircuitResult r)
        {
            var list = new List<Explanation>();
            if (!r.Solution.Solved)
            {
                list.Add(new Explanation("unsolved", T("title.unsolved"), Fill("unsolved", "reason", r.Solution.Problem)));
                return list;
            }
            foreach (var t in r.Preset.Parts)
                list.Add(new Explanation("element." + t.Name, Fill("title.element", "name", t.Name), Element(r, t.Name)));
            for (var n = 0; n < r.Circuit.NodeCount; n++)
                list.Add(new Explanation("node." + r.Circuit.NodeLabels[n], Fill("title.node", "node", r.Circuit.NodeLabels[n]), Node(r, n)));
            list.Add(new Explanation("loops", T("title.loops"), string.Join("\n", Loops(r))));
            list.Add(new Explanation("power", T("title.power"), Power(r)));
            if (r.Preset.Id == CircuitPresets.Bridge) list.Add(new Explanation("bridge", T("title.bridge"), BridgeNote(r)));
            return list;
        }
    }
}
