using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;

namespace ILW.Lessons.Info.Graph
{
    /// <summary>
    /// 教材「最短経路（ダイクストラ法）」。重み付きグラフの出発点から各頂点への最短距離を、手順を1ステップずつ追って求める。
    ///
    /// パラメータ
    /// - size：頂点の数（2〜8）。変えると手で編集したグラフ（custom）になり、範囲に入る辺だけ残す
    /// - preset：例のグラフ。選ぶと頂点の数・向き・重み・出発点・目的地がその例になる。custom を選んでもグラフは変わらない
    /// - directed：undirected（無向）／directed（有向）。無向にするには重みの表が左右対称であること
    /// - weights：辺の重み（0〜9 の整数、0 は辺なし）。対角線は 0。無向では左右対称であること
    /// - source / target：出発点・目的地（頂点の番号）
    /// 不正な値は理由付きで拒否し、状態を変えない。文章はすべて教材データの texts から組み立てる。
    /// </summary>
    [Lesson(IdText)]
    public sealed class ShortestPathLesson : ILessonModule, IParameterizable, IExplainable, IRestorable, IAssessable
    {
        public const string IdText = "info.graph.shortest-path";
        public const string SizeParameter = "size";
        public const string PresetParameter = "preset";
        public const string DirectedParameter = "directed";
        public const string WeightsParameter = "weights";
        public const string SourceParameter = "source";
        public const string TargetParameter = "target";
        public const string Undirected = "undirected";
        public const string DirectedChoice = "directed";

        public const int MinSize = 2;
        /// <summary>頂点の数の上限。3D 表示と重みの表の見やすさによる（計算上の制限ではない）。</summary>
        public const int MaxSize = 8;
        public const int MinWeight = 0;
        public const int MaxWeight = 9;
        public const string InitialPreset = GraphPresets.Basic;

        private static readonly LessonId LessonIdValue = LessonId.Parse(IdText);

        private static readonly IReadOnlyList<ParameterSpec> Specs = Array.AsReadOnly(new[]
        {
            ParameterSpec.Integer(SizeParameter, MinSize, MaxSize),
            ParameterSpec.Choice(PresetParameter, GraphPresets.AllChoices.ToArray()),
            ParameterSpec.Choice(DirectedParameter, Undirected, DirectedChoice),
            ParameterSpec.IntegerMatrix(WeightsParameter, SizeParameter, MinWeight, MaxWeight),
            ParameterSpec.Integer(SourceParameter, 0, MaxSize - 1),
            ParameterSpec.Integer(TargetParameter, 0, MaxSize - 1),
        });

        private enum Phase { Created, Initialized, Loaded, ShutDown }

        private Phase phase = Phase.Created;
        private ShortestPathTexts texts;
        private int size;
        private string preset;
        private bool directed;
        private int[,] weights;
        private int source;
        private int target;
        private LessonSnapshot snapshot;
        private int version;

        public LessonId Id => LessonIdValue;
        public IReadOnlyList<ParameterSpec> Parameters => Specs;

        public void Initialize(LessonContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            Require(Phase.Created, "Initialize");
            phase = Phase.Initialized;
        }

        public void Load(LessonDefinition definition)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            Require(Phase.Initialized, "Load");
            var problems = new List<string>();
            if (definition.Id != Id) problems.Add("教材データのID \"" + definition.Id + "\" がこの教材 \"" + Id + "\" と違う。");
            problems.AddRange(definition.FindMissingTexts(Specs));
            problems.AddRange(TextRequirement.Check(definition.Texts, ShortestPathTexts.Requirements()));
            if (problems.Count > 0) throw new LessonDataException(definition.Id.Value, problems);
            texts = new ShortestPathTexts(definition);
            phase = Phase.Loaded;
            ResetToInitial();
        }

        public LessonSnapshot CurrentSnapshot
        {
            get { Require(Phase.Loaded, "CurrentSnapshot"); return snapshot; }
        }

        public void ResetToInitial()
        {
            Require(Phase.Loaded, "ResetToInitial");
            ApplyPreset(GraphPresets.Get(InitialPreset));
            Recompute();
        }

        public void Shutdown()
        {
            if (phase == Phase.ShutDown) throw new InvalidOperationException("Shutdown は既に呼ばれている。");
            phase = Phase.ShutDown;
            snapshot = null;
        }

        private void ApplyPreset(GraphPreset p)
        {
            preset = p.Id;
            size = p.Size;
            directed = p.Directed;
            weights = p.Weights();
            source = p.Source;
            target = p.Target;
        }

        // ---------------- パラメータ ----------------

        public ParameterChangeResult TrySetParameter(string parameterId, ParameterValue value)
        {
            Require(Phase.Loaded, "TrySetParameter");
            if (value == null) return ParameterChangeResult.Reject("値が空。");
            ParameterChangeResult r;
            switch (parameterId)
            {
                case SizeParameter: r = SetSize(value); break;
                case PresetParameter: r = SetPreset(value); break;
                case DirectedParameter: r = SetDirected(value); break;
                case WeightsParameter: r = SetWeights(value); break;
                case SourceParameter: r = SetEndpoint(value, true); break;
                case TargetParameter: r = SetEndpoint(value, false); break;
                default: return ParameterChangeResult.Reject("パラメータ \"" + parameterId + "\" はこの教材に無い。");
            }
            if (r.Accepted) Recompute();
            return r;
        }

        private ParameterChangeResult SetSize(ParameterValue v)
        {
            if (v.Kind != ParameterKind.Integer) return ParameterChangeResult.Reject("頂点の数は整数で指定する。");
            var n = v.AsInteger;
            if (n < MinSize || n > MaxSize) return ParameterChangeResult.Reject("頂点の数は " + MinSize + "〜" + MaxSize + " の範囲で指定する（" + n + " は範囲外）。");
            var w = new int[n, n];
            for (var a = 0; a < System.Math.Min(n, size); a++)
                for (var b = 0; b < System.Math.Min(n, size); b++)
                    w[a, b] = weights[a, b];
            weights = w;
            size = n;
            // 範囲外になった出発点・目的地は、範囲の端に寄せる
            source = System.Math.Min(source, n - 1);
            target = System.Math.Min(target, n - 1);
            preset = GraphPresets.Custom;
            return ParameterChangeResult.Accept();
        }

        private ParameterChangeResult SetPreset(ParameterValue v)
        {
            if (v.Kind != ParameterKind.Choice) return ParameterChangeResult.Reject("例のグラフは選択肢から選ぶ。");
            var id = v.AsChoice;
            if (!GraphPresets.AllChoices.Contains(id)) return ParameterChangeResult.Reject("例のグラフ \"" + id + "\" は無い。");
            if (id == GraphPresets.Custom) preset = GraphPresets.Custom;
            else ApplyPreset(GraphPresets.Get(id));
            return ParameterChangeResult.Accept();
        }

        private ParameterChangeResult SetDirected(ParameterValue v)
        {
            if (v.Kind != ParameterKind.Choice || (v.AsChoice != Undirected && v.AsChoice != DirectedChoice))
                return ParameterChangeResult.Reject("向きは「無向」か「有向」から選ぶ。");
            var toDirected = v.AsChoice == DirectedChoice;
            if (!toDirected)
            {
                var asym = FindAsymmetry(weights);
                if (asym != null) return ParameterChangeResult.Reject("無向にできない：" + asym + "。無向では行きと帰りの重みが同じである必要がある。");
            }
            if (toDirected != directed) preset = GraphPresets.Custom;
            directed = toDirected;
            return ParameterChangeResult.Accept();
        }

        private ParameterChangeResult SetWeights(ParameterValue v)
        {
            if (v.Kind != ParameterKind.IntegerMatrix) return ParameterChangeResult.Reject("辺の重みは整数の表で指定する。");
            if (v.MatrixSize != size) return ParameterChangeResult.Reject("重みの表の大きさ " + v.MatrixSize + "×" + v.MatrixSize + " が頂点の数 " + size + " と合わない。");
            var m = v.ToIntMatrix();
            var problem = CheckWeights(m, directed);
            if (problem != null) return ParameterChangeResult.Reject(problem);
            weights = m;
            preset = GraphPresets.Custom;
            return ParameterChangeResult.Accept();
        }

        private ParameterChangeResult SetEndpoint(ParameterValue v, bool isSource)
        {
            var name = isSource ? "出発点" : "目的地";
            if (v.Kind != ParameterKind.Integer) return ParameterChangeResult.Reject(name + "は頂点の番号で指定する。");
            var i = v.AsInteger;
            if (i < 0 || i >= size) return ParameterChangeResult.Reject(name + "は 0〜" + (size - 1) + " の頂点（" + i + " は無い）。");
            if (isSource) source = i; else target = i;
            return ParameterChangeResult.Accept();
        }

        /// <summary>重みの表の問題（無ければ null）。</summary>
        private static string CheckWeights(int[,] m, bool isDirected)
        {
            var n = m.GetLength(0);
            for (var a = 0; a < n; a++)
            {
                if (m[a, a] != 0) return "自分自身への辺（" + Label(a) + " から " + Label(a) + "）は置けない。";
                for (var b = 0; b < n; b++)
                    if (m[a, b] < MinWeight || m[a, b] > MaxWeight)
                        return "重みは " + MinWeight + "〜" + MaxWeight + " の整数（0 は辺なし）。" + Label(a) + "→" + Label(b) + " の " + m[a, b] + " は範囲外" +
                               (m[a, b] < 0 ? "。負の重みではダイクストラ法が正しく働かない" : "") + "。";
            }
            if (!isDirected)
            {
                var asym = FindAsymmetry(m);
                if (asym != null) return "無向グラフでは行きと帰りの重みが同じであること：" + asym + "。";
            }
            return null;
        }

        private static string FindAsymmetry(int[,] m)
        {
            var n = m.GetLength(0);
            for (var a = 0; a < n; a++)
                for (var b = a + 1; b < n; b++)
                    if (m[a, b] != m[b, a])
                        return Label(a) + "→" + Label(b) + " は " + m[a, b] + "、" + Label(b) + "→" + Label(a) + " は " + m[b, a];
            return null;
        }

        private static string Label(int i) => ((char)('A' + i)).ToString();

        // ---------------- 計算 ----------------

        private void Recompute()
        {
            var result = new ShortestPathResult(GraphPresets.ToGraph(weights, directed), preset, source, target);
            var parameters = new Dictionary<string, ParameterValue>
            {
                { SizeParameter, ParameterValue.Integer(size) },
                { PresetParameter, ParameterValue.Choice(preset) },
                { DirectedParameter, ParameterValue.Choice(directed ? DirectedChoice : Undirected) },
                { WeightsParameter, ParameterValue.IntMatrix(weights) },
                { SourceParameter, ParameterValue.Integer(source) },
                { TargetParameter, ParameterValue.Integer(target) },
            };
            // Steps[0] は最初の状態、Steps[k] は k ステップ目（ダイクストラ法の記録と同じ順）
            var steps = new List<CalculationStep> { texts.Initial(result) };
            steps.AddRange(texts.Steps(result));
            snapshot = new LessonSnapshot(++version, parameters, result, steps, Diagnostics);
        }

        private static readonly Diagnostic[] Diagnostics =
        {
            new Diagnostic(DiagnosticLevel.Info, "頂点は 3D 表示と重みの表の見やすさのため 2〜8 個、重みは 0〜9 の整数にしている（計算上の制限ではない）。"),
        };

        // ---------------- 解説・復元・練習問題 ----------------

        public IReadOnlyList<Explanation> Explain()
        {
            Require(Phase.Loaded, "Explain");
            return texts.Explain(snapshot.ResultAs<ShortestPathResult>());
        }

        /// <summary>6つのパラメータがすべてそろい、どれも正しいときだけ戻す。</summary>
        public ParameterChangeResult Restore(IReadOnlyDictionary<string, ParameterValue> saved)
        {
            Require(Phase.Loaded, "Restore");
            if (saved == null) return ParameterChangeResult.Reject("保存された状態が空。");
            var p = new List<string>();
            foreach (var key in saved.Keys)
                if (Specs.All(sp => sp.Id != key)) p.Add("知らないパラメータ \"" + key + "\"。");
            ParameterValue Get(string id, ParameterKind kind)
            {
                if (saved.TryGetValue(id, out var v) && v != null && v.Kind == kind) return v;
                p.Add("\"" + id + "\" が無いか、種類が違う。");
                return null;
            }
            var sz = Get(SizeParameter, ParameterKind.Integer);
            var pr = Get(PresetParameter, ParameterKind.Choice);
            var di = Get(DirectedParameter, ParameterKind.Choice);
            var we = Get(WeightsParameter, ParameterKind.IntegerMatrix);
            var so = Get(SourceParameter, ParameterKind.Integer);
            var ta = Get(TargetParameter, ParameterKind.Integer);
            if (p.Count > 0) return ParameterChangeResult.Reject(string.Join(" ", p));
            var n = sz.AsInteger;
            if (n < MinSize || n > MaxSize) p.Add("頂点の数 " + n + " は範囲外。");
            if (!GraphPresets.AllChoices.Contains(pr.AsChoice)) p.Add("例のグラフ \"" + pr.AsChoice + "\" は無い。");
            if (di.AsChoice != Undirected && di.AsChoice != DirectedChoice) p.Add("向き \"" + di.AsChoice + "\" は無い。");
            if (we.MatrixSize != n) p.Add("重みの表の大きさが頂点の数と合わない。");
            if (so.AsInteger < 0 || so.AsInteger >= n) p.Add("出発点 " + so.AsInteger + " は範囲外。");
            if (ta.AsInteger < 0 || ta.AsInteger >= n) p.Add("目的地 " + ta.AsInteger + " は範囲外。");
            if (p.Count == 0)
            {
                var problem = CheckWeights(we.ToIntMatrix(), di.AsChoice == DirectedChoice);
                if (problem != null) p.Add(problem);
            }
            if (p.Count > 0) return ParameterChangeResult.Reject(string.Join(" ", p));

            size = n;
            directed = di.AsChoice == DirectedChoice;
            weights = we.ToIntMatrix();
            source = so.AsInteger;
            target = ta.AsInteger;
            preset = pr.AsChoice;
            // 例のグラフと食い違う（例の定義が変わった等）なら、手で編集したグラフとして戻す
            if (preset != GraphPresets.Custom)
            {
                var def = GraphPresets.Get(preset);
                if (def.Size != size || def.Directed != directed || !SameMatrix(def.Weights(), weights)) preset = GraphPresets.Custom;
            }
            Recompute();
            return ParameterChangeResult.Accept();
        }

        private static bool SameMatrix(int[,] x, int[,] y)
        {
            if (x.GetLength(0) != y.GetLength(0)) return false;
            for (var a = 0; a < x.GetLength(0); a++)
                for (var b = 0; b < x.GetLength(0); b++)
                    if (x[a, b] != y[a, b]) return false;
            return true;
        }

        public IReadOnlyList<ExerciseKind> ExerciseKinds
        {
            get { Require(Phase.Loaded, "ExerciseKinds"); return ShortestPathExercises.KindsOf(texts); }
        }

        public IExercise CreateExercise(string kindId, int seed)
        {
            Require(Phase.Loaded, "CreateExercise");
            return ShortestPathExercises.Create(texts, kindId, seed);
        }

        private void Require(Phase expected, string operation)
        {
            if (phase != expected)
                throw new InvalidOperationException(operation + " は " + expected + " の状態でのみ呼べる（現在は " + phase + "）。");
        }
    }
}
