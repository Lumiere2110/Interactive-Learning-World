using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;

namespace ILW.Lessons.Eng.Circuit
{
    /// <summary>
    /// 教材「直流回路（オームの法則とキルヒホッフの法則）」。例の回路を選び、電源と抵抗の値・スイッチを変えて、
    /// 電流・電圧・電位・電力を分数で正確に求める。
    ///
    /// パラメータ：preset（例の回路）、e1・e2（電源 1〜24 V）、r1〜r5（抵抗 1〜99 Ω）、switch（closed／open）。
    /// 例の回路が使わない値も持っておく（回路を切り替えても戻れるように）。例を選ぶと、その例の初期値になる。
    /// 不正な値は理由付きで拒否し、状態を変えない。文章はすべて教材データの texts から組み立てる。
    /// </summary>
    [Lesson(IdText)]
    public sealed class CircuitLesson : ILessonModule, IParameterizable, IExplainable, IRestorable, IAssessable
    {
        public const string IdText = "eng.circuit.dc";
        public const string PresetParameter = "preset";
        public const string SwitchParameter = "switch";
        public const string Closed = "closed";
        public const string Open = "open";
        public static readonly IReadOnlyList<string> VoltageParameters = Array.AsReadOnly(new[] { "e1", "e2" });
        public static readonly IReadOnlyList<string> ResistanceParameters = Array.AsReadOnly(new[] { "r1", "r2", "r3", "r4", "r5" });
        public const int MinVolts = 1, MaxVolts = 24, MinOhms = 1, MaxOhms = 99;
        public const string InitialPreset = CircuitPresets.Mixed;

        private static readonly LessonId LessonIdValue = LessonId.Parse(IdText);

        private static readonly IReadOnlyList<ParameterSpec> Specs = Array.AsReadOnly(
            new[] { ParameterSpec.Choice(PresetParameter, CircuitPresets.AllChoices.ToArray()), ParameterSpec.Choice(SwitchParameter, Closed, Open) }
                .Concat(VoltageParameters.Select(p => ParameterSpec.Integer(p, MinVolts, MaxVolts)))
                .Concat(ResistanceParameters.Select(p => ParameterSpec.Integer(p, MinOhms, MaxOhms)))
                .ToArray());

        private enum Phase { Created, Initialized, Loaded, ShutDown }

        private Phase phase = Phase.Created;
        private CircuitTexts texts;
        private string preset;
        private bool switchClosed;
        private readonly Dictionary<string, int> values = new Dictionary<string, int>();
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
            problems.AddRange(TextRequirement.Check(definition.Texts, CircuitTexts.Requirements()));
            if (problems.Count > 0) throw new LessonDataException(definition.Id.Value, problems);
            texts = new CircuitTexts(definition);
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
            // 使わない値にも決まった初期値を入れておく
            foreach (var p in VoltageParameters) values[p] = 12;
            foreach (var p in ResistanceParameters) values[p] = 2;
            ApplyPreset(InitialPreset);
            Recompute();
        }

        public void Shutdown()
        {
            if (phase == Phase.ShutDown) throw new InvalidOperationException("Shutdown は既に呼ばれている。");
            phase = Phase.ShutDown;
            snapshot = null;
        }

        private void ApplyPreset(string id)
        {
            var p = CircuitPresets.Get(id);
            preset = id;
            switchClosed = true;
            foreach (var kv in p.Defaults) values[kv.Key] = kv.Value;
        }

        public ParameterChangeResult TrySetParameter(string parameterId, ParameterValue value)
        {
            Require(Phase.Loaded, "TrySetParameter");
            if (value == null) return ParameterChangeResult.Reject("値が空。");
            if (parameterId == PresetParameter)
            {
                if (value.Kind != ParameterKind.Choice || !CircuitPresets.AllChoices.Contains(value.AsChoice))
                    return ParameterChangeResult.Reject("例の回路は選択肢から選ぶ。");
                ApplyPreset(value.AsChoice);
            }
            else if (parameterId == SwitchParameter)
            {
                if (value.Kind != ParameterKind.Choice || (value.AsChoice != Closed && value.AsChoice != Open))
                    return ParameterChangeResult.Reject("スイッチは「閉じる」か「開く」。");
                if (CircuitPresets.Get(preset).Switched == null) return ParameterChangeResult.Reject("この回路にはスイッチが無い。");
                switchClosed = value.AsChoice == Closed;
            }
            else if (VoltageParameters.Contains(parameterId) || ResistanceParameters.Contains(parameterId))
            {
                var volts = VoltageParameters.Contains(parameterId);
                if (value.Kind != ParameterKind.Integer) return ParameterChangeResult.Reject("値は整数で指定する。");
                var min = volts ? MinVolts : MinOhms;
                var max = volts ? MaxVolts : MaxOhms;
                var v = value.AsInteger;
                if (v < min || v > max)
                    return ParameterChangeResult.Reject((volts ? "電源の電圧" : "抵抗値") + "は " + min + "〜" + max + (volts ? " V" : " Ω") + "（" + v + " は範囲外）" +
                                                        (!volts && v <= 0 ? "。0 Ω 以下の抵抗は置けない" : "") + "。");
                values[parameterId] = v;
            }
            else return ParameterChangeResult.Reject("パラメータ \"" + parameterId + "\" はこの教材に無い。");
            Recompute();
            return ParameterChangeResult.Accept();
        }

        private void Recompute()
        {
            var result = new CircuitResult(CircuitPresets.Get(preset), values, switchClosed);
            var parameters = new Dictionary<string, ParameterValue>
            {
                { PresetParameter, ParameterValue.Choice(preset) },
                { SwitchParameter, ParameterValue.Choice(switchClosed ? Closed : Open) },
            };
            foreach (var kv in values) parameters[kv.Key] = ParameterValue.Integer(kv.Value);
            snapshot = new LessonSnapshot(++version, parameters, result, texts.Combine(result), Diagnostics);
        }

        private static readonly Diagnostic[] Diagnostics =
        {
            new Diagnostic(DiagnosticLevel.Info, "電源は 1〜24 V、抵抗は 1〜99 Ω の整数にしている（計算は分数で正確に行う）。導線の抵抗と電源の内部抵抗は 0 とする。"),
        };

        public IReadOnlyList<Explanation> Explain()
        {
            Require(Phase.Loaded, "Explain");
            return texts.Explain(snapshot.ResultAs<CircuitResult>());
        }

        public ParameterChangeResult Restore(IReadOnlyDictionary<string, ParameterValue> saved)
        {
            Require(Phase.Loaded, "Restore");
            if (saved == null) return ParameterChangeResult.Reject("保存された状態が空。");
            var p = new List<string>();
            foreach (var key in saved.Keys)
                if (Specs.All(sp => sp.Id != key)) p.Add("知らないパラメータ \"" + key + "\"。");
            foreach (var spec in Specs)
            {
                if (!saved.TryGetValue(spec.Id, out var v) || v == null || v.Kind != spec.Kind) { p.Add("\"" + spec.Id + "\" が無いか、種類が違う。"); continue; }
                if (spec.Kind == ParameterKind.Integer && (v.AsInteger < spec.Min || v.AsInteger > spec.Max)) p.Add("\"" + spec.Id + "\" の " + v.AsInteger + " は範囲外。");
                if (spec.Kind == ParameterKind.Choice && !spec.Choices.Contains(v.AsChoice)) p.Add("\"" + spec.Id + "\" の \"" + v.AsChoice + "\" は無い。");
            }
            if (p.Count > 0) return ParameterChangeResult.Reject(string.Join(" ", p));
            preset = saved[PresetParameter].AsChoice;
            switchClosed = saved[SwitchParameter].AsChoice == Closed || CircuitPresets.Get(preset).Switched == null;
            foreach (var id in VoltageParameters.Concat(ResistanceParameters)) values[id] = saved[id].AsInteger;
            Recompute();
            return ParameterChangeResult.Accept();
        }

        public IReadOnlyList<ExerciseKind> ExerciseKinds
        {
            get { Require(Phase.Loaded, "ExerciseKinds"); return CircuitExercises.KindsOf(texts); }
        }

        public IExercise CreateExercise(string kindId, int seed)
        {
            Require(Phase.Loaded, "CreateExercise");
            return CircuitExercises.Create(texts, kindId, seed);
        }

        private void Require(Phase expected, string operation)
        {
            if (phase != expected)
                throw new InvalidOperationException(operation + " は " + expected + " の状態でのみ呼べる（現在は " + phase + "）。");
        }
    }
}
