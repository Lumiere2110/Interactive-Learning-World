using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Eng.Circuits
{
    public enum CombineKind { Series, Parallel, Dangling }

    /// <summary>まとめる手順の1つ：2つの抵抗を1つにまとめた（または電流の流れない抵抗を取り除いた）。</summary>
    public sealed class CombineStep
    {
        internal CombineStep(CombineKind kind, string first, Rational firstValue, string second, Rational secondValue, string result, Rational value)
        {
            Kind = kind;
            First = first;
            FirstValue = firstValue;
            Second = second;
            SecondValue = secondValue;
            Result = result;
            Value = value;
        }

        public CombineKind Kind { get; }
        public string First { get; }
        public Rational FirstValue { get; }
        /// <summary>取り除いた場合（Dangling）は null。</summary>
        public string Second { get; }
        public Rational SecondValue { get; }
        /// <summary>まとめた抵抗の名前（例：R2∥R3 → "R23"）。</summary>
        public string Result { get; }
        public Rational Value { get; }
    }

    public sealed class SeriesParallelResult
    {
        internal SeriesParallelResult(IReadOnlyList<CombineStep> steps, Rational? equivalent, string problem)
        {
            Steps = steps;
            Equivalent = equivalent;
            Problem = problem;
        }

        public IReadOnlyList<CombineStep> Steps { get; }
        /// <summary>電源から見た合成抵抗（まとめきれなければ null）。</summary>
        public Rational? Equivalent { get; }
        /// <summary>まとめきれなかった理由（まとめきれたら null）。</summary>
        public string Problem { get; }
        public bool Reduced => Equivalent.HasValue;
    }

    /// <summary>
    /// 電源が1つの回路で、抵抗を直列・並列の組から1つずつまとめ、電源から見た合成抵抗を求める。
    /// 直列：2つの抵抗だけがつながる節点（電源の端子でない）があれば、R1 + R2。
    /// 並列：同じ2つの節点の間に抵抗が2つあれば、1 / (1/R1 + 1/R2)。
    /// 片方の端がほかにつながらない抵抗（電源の端子でない節点）は電流が流れないので取り除く。
    /// これ以上まとめられないのに1つにならなければ（ブリッジなど）、まとめられない理由を返す。
    /// </summary>
    public static class SeriesParallel
    {
        private sealed class R
        {
            public string Name;
            public int A, B;
            public Rational Value;
        }

        public static SeriesParallelResult Reduce(Circuit c)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            var sources = c.Sources.ToList();
            if (sources.Count != 1)
                return new SeriesParallelResult(new CombineStep[0], null, "電源が " + sources.Count + " 個あるので、直列・並列でまとめる方法は使えない（キルヒホッフの法則で解く）。");
            var src = sources[0];
            var rs = c.Resistors.Select(e => new R { Name = e.Name, A = e.From, B = e.To, Value = e.Value }).ToList();
            var steps = new List<CombineStep>();
            bool IsPort(int v) => v == src.From || v == src.To;

            while (true)
            {
                if (rs.Count == 1 && ((rs[0].A == src.From && rs[0].B == src.To) || (rs[0].A == src.To && rs[0].B == src.From)))
                    return new SeriesParallelResult(steps.AsReadOnly(), rs[0].Value, null);

                // 取り除く：端子でない節点に1つの抵抗しかつながっていない
                var dangling = rs.FirstOrDefault(r => Degree(rs, r.A) == 1 && !IsPort(r.A) || Degree(rs, r.B) == 1 && !IsPort(r.B));
                if (dangling != null)
                {
                    rs.Remove(dangling);
                    steps.Add(new CombineStep(CombineKind.Dangling, dangling.Name, dangling.Value, null, Rational.Zero, null, Rational.Zero));
                    continue;
                }

                // 並列：同じ2節点の間に2つ（名前の順で最初の組）
                var pair = FindParallel(rs);
                if (pair != null)
                {
                    var (x, y) = pair.Value;
                    var v = (x.Value.Inverse() + y.Value.Inverse()).Inverse();
                    Replace(rs, x, y, new R { Name = Merge(x.Name, y.Name), A = x.A, B = x.B, Value = v });
                    steps.Add(new CombineStep(CombineKind.Parallel, x.Name, x.Value, y.Name, y.Value, Merge(x.Name, y.Name), v));
                    continue;
                }

                // 直列：端子でない節点に、ちょうど2つの抵抗だけがつながる
                var series = FindSeries(rs, c.NodeCount, IsPort);
                if (series != null)
                {
                    var (x, y, mid) = series.Value;
                    var ends = new[] { x.A == mid ? x.B : x.A, y.A == mid ? y.B : y.A };
                    var v = x.Value + y.Value;
                    Replace(rs, x, y, new R { Name = Merge(x.Name, y.Name), A = ends[0], B = ends[1], Value = v });
                    steps.Add(new CombineStep(CombineKind.Series, x.Name, x.Value, y.Name, y.Value, Merge(x.Name, y.Name), v));
                    continue;
                }

                return new SeriesParallelResult(steps.AsReadOnly(), null,
                    rs.Count == 0 ? "電源の両端が抵抗でつながっていない。" : "直列・並列のどちらにもなっていない組がある（ブリッジなど）ので、まとめられない。");
            }
        }

        private static int Degree(List<R> rs, int v) => rs.Count(r => r.A == v || r.B == v);

        private static (R, R)? FindParallel(List<R> rs)
        {
            var ordered = rs.OrderBy(r => r.Name, StringComparer.Ordinal).ToList();
            for (var i = 0; i < ordered.Count; i++)
                for (var j = i + 1; j < ordered.Count; j++)
                {
                    var x = ordered[i];
                    var y = ordered[j];
                    if ((x.A == y.A && x.B == y.B) || (x.A == y.B && x.B == y.A)) return (x, y);
                }
            return null;
        }

        private static (R, R, int)? FindSeries(List<R> rs, int nodes, Func<int, bool> isPort)
        {
            for (var v = 0; v < nodes; v++)
            {
                if (isPort(v)) continue;
                var touching = rs.Where(r => r.A == v || r.B == v).OrderBy(r => r.Name, StringComparer.Ordinal).ToList();
                if (touching.Count == 2) return (touching[0], touching[1], v);
            }
            return null;
        }

        private static void Replace(List<R> rs, R x, R y, R merged)
        {
            var at = System.Math.Min(rs.IndexOf(x), rs.IndexOf(y));
            rs.Remove(x);
            rs.Remove(y);
            rs.Insert(at, merged);
        }

        /// <summary>R2 と R3 → R23、R1 と R23 → R123（数字だけをつなげる。名前が R＋数字でなければ「+」でつなぐ）。</summary>
        private static string Merge(string a, string b)
        {
            string Digits(string s) => s.StartsWith("R") && s.Length > 1 && s.Skip(1).All(char.IsDigit) ? s.Substring(1) : null;
            var da = Digits(a);
            var db = Digits(b);
            if (da == null || db == null) return a + "+" + b;
            var all = (da + db).OrderBy(ch => ch).ToArray();
            return "R" + new string(all);
        }
    }

    /// <summary>
    /// 導線の電流。節点を1本の導線（端子が順に並ぶ）として描くとき、隣り合う端子の間を流れる電流を、
    /// 各端子から入る電流を順に足して求める（電流則そのもの）。
    /// </summary>
    public static class WireCurrents
    {
        /// <summary>素子 e の、節点 node 側の端子から節点へ流れ込む電流。</summary>
        public static Rational IntoNode(CircuitSolution s, Element e, int node)
        {
            var i = s.Current(e); // From → To の向き
            if (e.To == node) return i;
            if (e.From == node) return -i;
            throw new ArgumentException("素子 " + e.Name + " は節点 " + node + " につながっていない。");
        }

        /// <summary>
        /// 端子の並び terminals（その節点につながる素子の名前を、導線に沿った順に）について、
        /// k 番目と k+1 番目の間を「k → k+1 の向きに」流れる電流（長さは terminals − 1）。
        /// </summary>
        public static IReadOnlyList<Rational> Along(CircuitSolution s, int node, IReadOnlyList<string> terminals)
        {
            var result = new List<Rational>();
            var sum = Rational.Zero;
            for (var k = 0; k + 1 < terminals.Count; k++)
            {
                sum += IntoNode(s, s.Circuit[terminals[k]], node);
                result.Add(sum);
            }
            return result.AsReadOnly();
        }
    }
}
