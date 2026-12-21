using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>
    /// 電磁気学研究棟 1 階の実験 1「クーロンの法則」（設計：docs/EM_BUILDING_DESIGN.md §4）。
    /// 盤の上の 2 つの点電荷の電気量と距離を変え、はたらく力の大きさと向きを確かめる。
    ///
    /// パラメータ：q1・q2（−10〜+10 nC の整数）、r（1〜50 cm の整数）。計算は SI 単位で Model Engine（ILW.Models.Physics）が行う。
    /// 不正な値は理由付きで拒否し、状態を変えない。文章はすべて教材データの texts から組み立てる。
    /// 研究棟の教材なので、キャンパスの棟には出さない（<see cref="IsEMBuildingLesson"/>）。
    /// </summary>
    [Lesson(IdText)]
    public sealed class CoulombLesson : ILessonModule, IParameterizable, IExplainable, IRestorable, IAssessable
    {
        public const string IdText = "physics.electrostatics.coulomb";
        /// <summary>研究棟の教材の ID の始まり（キャンパスの棟には出さない）。</summary>
        public const string EMBuildingPrefix = "physics.electrostatics.";
        public const string Q1 = "q1", Q2 = "q2", R = "r";
        public static readonly CoulombSetting Initial = new CoulombSetting(3, -2, 5);

        public static bool IsEMBuildingLesson(LessonId id) => id.Value.StartsWith(EMBuildingPrefix, StringComparison.Ordinal);

        private static readonly LessonId LessonIdValue = LessonId.Parse(IdText);
        private static readonly IReadOnlyList<ParameterSpec> Specs = Array.AsReadOnly(new[]
        {
            ParameterSpec.Integer(Q1, CoulombSetting.MinCharge, CoulombSetting.MaxCharge),
            ParameterSpec.Integer(Q2, CoulombSetting.MinCharge, CoulombSetting.MaxCharge),
            ParameterSpec.Integer(R, CoulombSetting.MinDistance, CoulombSetting.MaxDistance),
        });

        private enum Phase { Created, Initialized, Loaded, ShutDown }

        private Phase phase = Phase.Created;
        private CoulombTexts texts;
        private CoulombSetting setting;
        private LessonSnapshot snapshot;
        private int version;

        public LessonId Id => LessonIdValue;
        public IReadOnlyList<ParameterSpec> Parameters => Specs;
        public CoulombTexts Texts { get { Require(Phase.Loaded, "Texts"); return texts; } }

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
            problems.AddRange(TextRequirement.Check(definition.Texts, CoulombTexts.Requirements()));
            if (problems.Count > 0) throw new LessonDataException(definition.Id.Value, problems);
            texts = new CoulombTexts(definition);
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
            setting = Initial;
            Recompute();
        }

        public void Shutdown()
        {
            if (phase == Phase.ShutDown) throw new InvalidOperationException("Shutdown は既に呼ばれている。");
            phase = Phase.ShutDown;
            snapshot = null;
        }

        public ParameterChangeResult TrySetParameter(string parameterId, ParameterValue value)
        {
            Require(Phase.Loaded, "TrySetParameter");
            if (value == null) return ParameterChangeResult.Reject("値が空。");
            if (parameterId != Q1 && parameterId != Q2 && parameterId != R) return ParameterChangeResult.Reject("パラメータ \"" + parameterId + "\" はこの教材に無い。");
            if (value.Kind != ParameterKind.Integer) return ParameterChangeResult.Reject("値は整数で指定する。");
            var v = value.AsInteger;
            if (parameterId == R)
            {
                if (v < CoulombSetting.MinDistance || v > CoulombSetting.MaxDistance)
                    return ParameterChangeResult.Reject("距離 r は " + CoulombSetting.MinDistance + "〜" + CoulombSetting.MaxDistance + " cm（" + v + " cm は範囲外）" +
                                                        (v <= 0 ? "。2 つの電荷を同じ点に重ねることはできない（r = 0 では力が決まらない）" : "。盤は 60 cm の幅") + "。");
                setting = new CoulombSetting(setting.Q1, setting.Q2, v);
            }
            else
            {
                if (v < CoulombSetting.MinCharge || v > CoulombSetting.MaxCharge)
                    return ParameterChangeResult.Reject("電気量は " + CoulombSetting.MinCharge + "〜+" + CoulombSetting.MaxCharge + " nC（" + v + " nC は範囲外）。");
                setting = parameterId == Q1 ? new CoulombSetting(v, setting.Q2, setting.R) : new CoulombSetting(setting.Q1, v, setting.R);
            }
            Recompute();
            return ParameterChangeResult.Accept();
        }

        /// <summary>まとめて変える（予測の問題の「実験する」で使う）。範囲外なら変えずに拒否する。</summary>
        public ParameterChangeResult TrySet(CoulombSetting s)
        {
            Require(Phase.Loaded, "TrySet");
            if (!s.IsValid) return ParameterChangeResult.Reject("範囲外の設定（" + s + "）。");
            setting = s;
            Recompute();
            return ParameterChangeResult.Accept();
        }

        private void Recompute()
        {
            var result = setting.Compute();
            var parameters = new Dictionary<string, ParameterValue>
            {
                { Q1, ParameterValue.Integer(setting.Q1) },
                { Q2, ParameterValue.Integer(setting.Q2) },
                { R, ParameterValue.Integer(setting.R) },
            };
            snapshot = new LessonSnapshot(++version, parameters, result, texts.Steps(result), Diagnostics);
        }

        private static readonly Diagnostic[] Diagnostics =
        {
            new Diagnostic(DiagnosticLevel.Info, "電荷は大きさの無い点（点電荷）、まわりは真空、電荷は止まっているとして計算している（理想化したモデル）。"),
        };

        public IReadOnlyList<Explanation> Explain()
        {
            Require(Phase.Loaded, "Explain");
            return texts.Explain(snapshot.ResultAs<CoulombResult>());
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
                if (!saved.TryGetValue(spec.Id, out var v) || v == null || v.Kind != ParameterKind.Integer) { p.Add("\"" + spec.Id + "\" が無いか、種類が違う。"); continue; }
                if (v.AsInteger < spec.Min || v.AsInteger > spec.Max) p.Add("\"" + spec.Id + "\" の " + v.AsInteger + " は範囲外。");
            }
            if (p.Count > 0) return ParameterChangeResult.Reject(string.Join(" ", p));
            setting = new CoulombSetting(saved[Q1].AsInteger, saved[Q2].AsInteger, saved[R].AsInteger);
            Recompute();
            return ParameterChangeResult.Accept();
        }

        public IReadOnlyList<ExerciseKind> ExerciseKinds
        {
            get { Require(Phase.Loaded, "ExerciseKinds"); return CoulombExercises.KindsOf(texts); }
        }

        public IExercise CreateExercise(string kindId, int seed)
        {
            Require(Phase.Loaded, "CreateExercise");
            return CoulombExercises.Create(texts, kindId, seed);
        }

        private void Require(Phase expected, string operation)
        {
            if (phase != expected)
                throw new InvalidOperationException(operation + " は " + expected + " の状態でのみ呼べる（現在は " + phase + "）。");
        }
    }
}
