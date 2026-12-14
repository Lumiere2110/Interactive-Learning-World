using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core;
using ILW.Models.Info.Graph;

namespace ILW.Lessons.Info.Graph
{
    /// <summary>
    /// 「最短経路」の文章を、教材データ（texts）のテンプレートとダイクストラ法の記録から組み立てる。
    /// 文の中の数（距離・重み・候補）はすべて計算の記録から取り、ここで計算し直さない。
    /// </summary>
    public sealed class ShortestPathTexts
    {
        private readonly LessonDefinition definition;

        public ShortestPathTexts(LessonDefinition definition)
        {
            this.definition = definition ?? throw new ArgumentNullException(nameof(definition));
        }

        public static IEnumerable<TextRequirement> Requirements()
        {
            yield return new TextRequirement("word.infinity");
            yield return new TextRequirement("word.none");
            yield return new TextRequirement("step.initial.title");
            yield return new TextRequirement("step.initial", "source");
            yield return new TextRequirement("step.title", "step", "vertex", "distance");
            yield return new TextRequirement("step.settle", "vertex", "distance");
            yield return new TextRequirement("step.tie", "vertex", "others", "distance");
            yield return new TextRequirement("step.relax.updated", "from", "to", "du", "w", "candidate", "before");
            yield return new TextRequirement("step.relax.kept", "from", "to", "du", "w", "candidate", "before");
            yield return new TextRequirement("step.relax.none", "vertex");
            yield return new TextRequirement("result.title");
            yield return new TextRequirement("result.path", "source", "target", "path", "sum", "length");
            yield return new TextRequirement("result.same", "source");
            yield return new TextRequirement("result.unreachable", "source", "target");
            yield return new TextRequirement("table.title");
            yield return new TextRequirement("table.row", "vertex", "distance", "previous", "state");
            yield return new TextRequirement("table.settled");
            yield return new TextRequirement("table.open");
            foreach (var r in ShortestPathExercises.Requirements()) yield return r;
        }

        public string T(string key) => definition.Text(key);
        public string Fill(string key, params string[] nameValues) => TextTemplate.Fill(definition.Text(key), nameValues);

        public string Distance(int? d) => d.HasValue ? d.Value.ToString() : T("word.infinity");

        /// <summary>経路の文字列「A → C → B」。</summary>
        public static string PathText(WeightedGraph g, IReadOnlyList<int> path) => string.Join(" → ", path.Select(g.LabelOf));

        /// <summary>経路の重みの和「2 + 1 + 5」（辺が1本も無ければ 0）。</summary>
        public static string SumText(WeightedGraph g, IReadOnlyList<int> path)
        {
            if (path.Count < 2) return "0";
            return string.Join(" + ", Enumerable.Range(0, path.Count - 1).Select(i => g.Weight(path[i], path[i + 1]).Value.ToString()));
        }

        /// <summary>最初の状態の説明（ステップの前）。</summary>
        public CalculationStep Initial(ShortestPathResult r) =>
            new CalculationStep(T("step.initial.title"), Fill("step.initial", "source", r.Graph.LabelOf(r.Source)));

        /// <summary>各ステップの説明：確定の理由・同点・調べた辺ごとの更新の理由。</summary>
        public IEnumerable<CalculationStep> Steps(ShortestPathResult r)
        {
            var g = r.Graph;
            foreach (var s in r.Dijkstra.Steps)
            {
                var v = g.LabelOf(s.Settled);
                var d = s.Distance.ToString();
                var title = Fill("step.title", "step", (s.Index + 1).ToString(), "vertex", v, "distance", d);
                var lines = new List<string> { Fill("step.settle", "vertex", v, "distance", d) };
                if (s.TiedWith.Count > 0)
                    lines.Add(Fill("step.tie", "vertex", v, "others", string.Join("・", s.TiedWith.Select(g.LabelOf)), "distance", d));
                if (s.Relaxations.Count == 0) lines.Add(Fill("step.relax.none", "vertex", v));
                foreach (var x in s.Relaxations)
                    lines.Add(Fill(x.Updated ? "step.relax.updated" : "step.relax.kept",
                        "from", g.LabelOf(x.From), "to", g.LabelOf(x.To), "du", d, "w", x.Weight.ToString(),
                        "candidate", x.Candidate.ToString(), "before", Distance(x.Before)));
                yield return new CalculationStep(title, string.Join("\n", lines));
            }
        }

        /// <summary>結果（最短経路とその長さ、または到達できない理由）。</summary>
        public string Result(ShortestPathResult r)
        {
            var g = r.Graph;
            if (r.Source == r.Target) return Fill("result.same", "source", g.LabelOf(r.Source));
            if (r.Path == null) return Fill("result.unreachable", "source", g.LabelOf(r.Source), "target", g.LabelOf(r.Target));
            return Fill("result.path", "source", g.LabelOf(r.Source), "target", g.LabelOf(r.Target),
                "path", PathText(g, r.Path), "sum", SumText(g, r.Path), "length", r.Distance.Value.ToString());
        }

        /// <summary>距離の表（step 回ステップを進めた状態。null なら最後まで）。</summary>
        public string Table(ShortestPathResult r, int? step)
        {
            var g = r.Graph;
            var dr = r.Dijkstra;
            IReadOnlyList<int?> dist;
            IReadOnlyList<int?> prev;
            IReadOnlyList<bool> settled;
            if (step.HasValue && step.Value < 0)
            {
                dist = dr.InitialDistances;
                prev = new int?[g.VertexCount];
                settled = new bool[g.VertexCount];
            }
            else if (step.HasValue && step.Value < dr.Steps.Count)
            {
                var s = dr.Steps[step.Value];
                dist = s.DistancesAfter;
                prev = s.PreviousAfter;
                settled = s.SettledAfter;
            }
            else
            {
                dist = dr.Distances;
                prev = dr.Previous;
                settled = Enumerable.Range(0, g.VertexCount).Select(v => dr.Distances[v].HasValue).ToList();
            }
            return string.Join("\n", Enumerable.Range(0, g.VertexCount).Select(v => Fill("table.row",
                "vertex", g.LabelOf(v), "distance", Distance(dist[v]),
                "previous", prev[v].HasValue ? g.LabelOf(prev[v].Value) : T("word.none"),
                "state", settled[v] ? T("table.settled") : T("table.open"))));
        }

        public IReadOnlyList<Explanation> Explain(ShortestPathResult r) => new[]
        {
            new Explanation("result", T("result.title"), Result(r)),
            new Explanation("table", T("table.title"), Table(r, null)),
        };
    }
}
