using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>
    /// 整数のパラメータだけを持つ研究棟の教材の共通部分（実験 2・3）：状態の移り変わり、範囲の検査、保存からの復元、まとめての変更。
    /// 値の組み合わせの検査（電荷を重ねない等）と計算は派生クラスが決める。不正な値は理由付きで拒否し、状態を変えない。
    /// </summary>
    public abstract class IntegerLessonBase : ILessonModule, IParameterizable, IExplainable, IRestorable, IAssessable
    {
        private enum Phase { Created, Initialized, Loaded, ShutDown }

        private Phase phase = Phase.Created;
        private Dictionary<string, int> values;
        private LessonSnapshot snapshot;
        private int version;

        protected IntegerLessonBase(string id, IReadOnlyList<ParameterSpec> specs)
        {
            Id = LessonId.Parse(id);
            Parameters = specs;
        }

        public LessonId Id { get; }
        public IReadOnlyList<ParameterSpec> Parameters { get; }
        protected LessonDefinition Definition { get; private set; }

        /// <summary>はじめの値。</summary>
        protected abstract IReadOnlyDictionary<string, int> InitialValues { get; }
        /// <summary>教材データの texts が足りているか（足りない・余計な所を返す）。</summary>
        protected abstract IEnumerable<string> CheckTexts(LessonDefinition definition);
        /// <summary>教材データを読んだあと（文章を組み立てる部品を作る）。</summary>
        protected abstract void OnLoaded(LessonDefinition definition);
        /// <summary>値の組み合わせが正しくない理由（正しければ null）。範囲は基底クラスが調べてある。</summary>
        protected abstract string CombinationProblem(IReadOnlyDictionary<string, int> v);
        /// <summary>計算して、結果・計算の手順を返す。</summary>
        protected abstract (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v);
        protected abstract IReadOnlyList<Explanation> ExplainResult(object result);
        protected abstract IReadOnlyList<ExerciseKind> Kinds { get; }
        protected abstract IExercise MakeExercise(string kindId, int seed);
        /// <summary>範囲外の値を拒否するときの理由（パラメータごとに分かる言葉で）。</summary>
        protected abstract string RangeProblem(ParameterSpec spec, int value);

        protected virtual IReadOnlyList<Diagnostic> Diagnostics => new Diagnostic[0];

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
            problems.AddRange(definition.FindMissingTexts(Parameters));
            problems.AddRange(CheckTexts(definition));
            if (problems.Count > 0) throw new LessonDataException(definition.Id.Value, problems);
            Definition = definition;
            OnLoaded(definition);
            phase = Phase.Loaded;
            ResetToInitial();
        }

        public LessonSnapshot CurrentSnapshot
        {
            get { Require(Phase.Loaded, "CurrentSnapshot"); return snapshot; }
        }

        /// <summary>いまの値（読むだけ）。</summary>
        public IReadOnlyDictionary<string, int> Values
        {
            get { Require(Phase.Loaded, "Values"); return values; }
        }

        public void ResetToInitial()
        {
            Require(Phase.Loaded, "ResetToInitial");
            var p = Problem(InitialValues);
            if (p != null) throw new InvalidOperationException("はじめの値が正しくない：" + p);
            values = new Dictionary<string, int>(InitialValues.ToDictionary(kv => kv.Key, kv => kv.Value));
            Recompute();
        }

        public void Shutdown()
        {
            if (phase == Phase.ShutDown) throw new InvalidOperationException("Shutdown は既に呼ばれている。");
            phase = Phase.ShutDown;
            snapshot = null;
        }

        private string Problem(IReadOnlyDictionary<string, int> v)
        {
            foreach (var spec in Parameters)
            {
                if (!v.TryGetValue(spec.Id, out var x)) return "\"" + spec.Id + "\" が無い。";
                if (x < spec.Min || x > spec.Max) return RangeProblem(spec, x);
            }
            foreach (var key in v.Keys)
                if (Parameters.All(sp => sp.Id != key)) return "パラメータ \"" + key + "\" はこの教材に無い。";
            return CombinationProblem(v);
        }

        public ParameterChangeResult TrySetParameter(string parameterId, ParameterValue value)
        {
            Require(Phase.Loaded, "TrySetParameter");
            if (value == null) return ParameterChangeResult.Reject("値が空。");
            if (Parameters.All(sp => sp.Id != parameterId)) return ParameterChangeResult.Reject("パラメータ \"" + parameterId + "\" はこの教材に無い。");
            if (value.Kind != ParameterKind.Integer) return ParameterChangeResult.Reject("値は整数で指定する。");
            var next = new Dictionary<string, int>(values) { [parameterId] = value.AsInteger };
            return TrySetAll(next);
        }

        /// <summary>まとめて変える（プリセット・予測した変更を行うときに使う）。どこかが正しくなければ何も変えずに拒否する。</summary>
        public ParameterChangeResult TrySetAll(IReadOnlyDictionary<string, int> next)
        {
            Require(Phase.Loaded, "TrySetAll");
            if (next == null) return ParameterChangeResult.Reject("値が空。");
            var p = Problem(next);
            if (p != null) return ParameterChangeResult.Reject(p);
            values = next.ToDictionary(kv => kv.Key, kv => kv.Value);
            Recompute();
            return ParameterChangeResult.Accept();
        }

        private void Recompute()
        {
            var (result, steps) = Compute(values);
            var parameters = values.ToDictionary(kv => kv.Key, kv => ParameterValue.Integer(kv.Value));
            snapshot = new LessonSnapshot(++version, parameters, result, steps, Diagnostics);
        }

        public IReadOnlyList<Explanation> Explain()
        {
            Require(Phase.Loaded, "Explain");
            return ExplainResult(snapshot.Result);
        }

        public ParameterChangeResult Restore(IReadOnlyDictionary<string, ParameterValue> saved)
        {
            Require(Phase.Loaded, "Restore");
            if (saved == null) return ParameterChangeResult.Reject("保存された状態が空。");
            var v = new Dictionary<string, int>();
            foreach (var kv in saved)
            {
                if (kv.Value == null || kv.Value.Kind != ParameterKind.Integer) return ParameterChangeResult.Reject("\"" + kv.Key + "\" の種類が違う。");
                v[kv.Key] = kv.Value.AsInteger;
            }
            return TrySetAll(v);
        }

        public IReadOnlyList<ExerciseKind> ExerciseKinds
        {
            get { Require(Phase.Loaded, "ExerciseKinds"); return Kinds; }
        }

        public IExercise CreateExercise(string kindId, int seed)
        {
            Require(Phase.Loaded, "CreateExercise");
            return MakeExercise(kindId, seed);
        }

        private void Require(Phase expected, string operation)
        {
            if (phase != expected)
                throw new InvalidOperationException(operation + " は " + expected + " の状態でのみ呼べる（現在は " + phase + "）。");
        }
    }
}
