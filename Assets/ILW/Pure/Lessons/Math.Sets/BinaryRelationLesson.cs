using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.Models.Math.Sets;

namespace ILW.Lessons.Math.Sets
{
    /// <summary>
    /// 教材「集合と二項関係」。A = {1, …, n} 上の関係 R を操作し、性質・同値類・半順序・閉包を観察する。
    ///
    /// パラメータ
    /// - size：要素数 n（1〜8）。変えると、プリセットを選んでいればその関係を作り直し、
    ///   手で編集した関係（custom）なら新しい範囲に入る対だけを残す。
    /// - preset：代表的な関係を選ぶ。custom を選んでも関係は変わらない（ラベルだけ変わる）。
    /// - relation：関係行列（n×n）。手で変えると preset は custom になる。
    ///
    /// 機能：解説（IExplainable）・保存からの復元（IRestorable）・練習問題（IAssessable）。
    /// 文章はすべて教材データの texts から組み立てる（<see cref="RelationTexts"/>）。
    /// </summary>
    [Lesson(IdText)]
    public sealed class BinaryRelationLesson : ILessonModule, IParameterizable, IExplainable, IRestorable, IAssessable
    {
        public const string IdText = "math.sets.binary-relation";
        public const string SizeParameter = "size";
        public const string PresetParameter = "preset";
        public const string RelationParameter = "relation";

        /// <summary>要素数の範囲。8 は 3D 表示・関係行列の見やすさによる上限で、計算上の制限ではない。</summary>
        public const int MinSize = 1;
        public const int MaxSize = 8;
        public const int InitialSize = 4;
        public const string InitialPreset = RelationPresets.LessOrEqual;

        private static readonly LessonId LessonIdValue = LessonId.Parse(IdText);

        private static readonly IReadOnlyList<ParameterSpec> Specs = Array.AsReadOnly(new[]
        {
            ParameterSpec.Integer(SizeParameter, MinSize, MaxSize),
            ParameterSpec.Choice(PresetParameter, RelationPresets.AllChoices.ToArray()),
            ParameterSpec.BooleanMatrix(RelationParameter, SizeParameter),
        });

        private enum Phase { Created, Initialized, Loaded, ShutDown }

        private Phase phase = Phase.Created;
        private int size;
        private string preset;
        private BinaryRelation relation;
        private LessonSnapshot snapshot;
        private int version;
        private RelationTexts texts;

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
            problems.AddRange(TextRequirement.Check(definition.Texts, RelationTexts.Requirements()));
            if (problems.Count > 0) throw new LessonDataException(definition.Id.Value, problems);
            texts = new RelationTexts(definition);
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
            size = InitialSize;
            preset = InitialPreset;
            relation = RelationPresets.Build(preset, RelationPresets.NumberSet(size));
            Recompute();
        }

        public void Shutdown()
        {
            if (phase == Phase.ShutDown) throw new InvalidOperationException("Shutdown は既に呼ばれている。");
            phase = Phase.ShutDown;
            snapshot = null;
            relation = null;
        }

        public ParameterChangeResult TrySetParameter(string parameterId, ParameterValue value)
        {
            Require(Phase.Loaded, "TrySetParameter");
            if (value == null) return ParameterChangeResult.Reject("値が空。");
            switch (parameterId)
            {
                case SizeParameter: return SetSize(value);
                case PresetParameter: return SetPreset(value);
                case RelationParameter: return SetRelation(value);
                default: return ParameterChangeResult.Reject("パラメータ \"" + parameterId + "\" はこの教材に無い。");
            }
        }

        private ParameterChangeResult SetSize(ParameterValue value)
        {
            if (value.Kind != ParameterKind.Integer) return ParameterChangeResult.Reject("要素数は整数で指定する。");
            var n = value.AsInteger;
            if (n < MinSize || n > MaxSize)
                return ParameterChangeResult.Reject("要素数は " + MinSize + "〜" + MaxSize + " の範囲で指定する（" + n + " は範囲外）。");
            var set = RelationPresets.NumberSet(n);
            if (preset == RelationPresets.Custom)
            {
                var old = relation;
                relation = BinaryRelation.FromPairs(set, old.Pairs.Where(p => p.First < n && p.Second < n));
            }
            else
            {
                relation = RelationPresets.Build(preset, set);
            }
            size = n;
            Recompute();
            return ParameterChangeResult.Accept();
        }

        private ParameterChangeResult SetPreset(ParameterValue value)
        {
            if (value.Kind != ParameterKind.Choice) return ParameterChangeResult.Reject("プリセットは選択肢から選ぶ。");
            var id = value.AsChoice;
            if (!RelationPresets.AllChoices.Contains(id)) return ParameterChangeResult.Reject("プリセット \"" + id + "\" は無い。");
            preset = id;
            if (id != RelationPresets.Custom) relation = RelationPresets.Build(id, RelationPresets.NumberSet(size));
            Recompute();
            return ParameterChangeResult.Accept();
        }

        private ParameterChangeResult SetRelation(ParameterValue value)
        {
            if (value.Kind != ParameterKind.BooleanMatrix) return ParameterChangeResult.Reject("関係は関係行列で指定する。");
            if (value.MatrixSize != size)
                return ParameterChangeResult.Reject("関係行列の大きさ " + value.MatrixSize + "×" + value.MatrixSize + " が要素数 " + size + " と合わない。");
            var cells = value.ToMatrix();
            relation = BinaryRelation.FromPredicate(RelationPresets.NumberSet(size), (a, b) => cells[a, b]);
            preset = RelationPresets.Custom;
            Recompute();
            return ParameterChangeResult.Accept();
        }

        private void Recompute()
        {
            var result = new BinaryRelationResult(relation);
            var matrix = new bool[size, size];
            for (var a = 0; a < size; a++)
                for (var b = 0; b < size; b++)
                    matrix[a, b] = relation.Contains(a, b);

            var parameters = new Dictionary<string, ParameterValue>
            {
                { SizeParameter, ParameterValue.Integer(size) },
                { PresetParameter, ParameterValue.Choice(preset) },
                { RelationParameter, ParameterValue.Matrix(matrix) },
            };

            snapshot = new LessonSnapshot(++version, parameters, result, texts.WarshallSteps(result), Diagnostics);
        }

        // ---------------- 解説 ----------------

        public IReadOnlyList<Explanation> Explain()
        {
            Require(Phase.Loaded, "Explain");
            return texts.Explain(snapshot.ResultAs<BinaryRelationResult>());
        }

        // ---------------- 保存からの復元 ----------------

        /// <summary>
        /// size・preset・relation の3つがそろい、どれも正しいときだけ戻す。
        /// 関係行列を正とし、preset の関係と食い違うとき（例の定義が変わった等）は custom として戻す。
        /// </summary>
        public ParameterChangeResult Restore(IReadOnlyDictionary<string, ParameterValue> saved)
        {
            Require(Phase.Loaded, "Restore");
            if (saved == null) return ParameterChangeResult.Reject("保存された状態が空。");
            var problems = new List<string>();
            foreach (var key in saved.Keys)
                if (Specs.All(sp => sp.Id != key)) problems.Add("知らないパラメータ \"" + key + "\"。");
            saved.TryGetValue(SizeParameter, out var sizeValue);
            saved.TryGetValue(PresetParameter, out var presetValue);
            saved.TryGetValue(RelationParameter, out var relationValue);
            if (sizeValue == null || sizeValue.Kind != ParameterKind.Integer) problems.Add("要素数（整数）が無い。");
            else if (sizeValue.AsInteger < MinSize || sizeValue.AsInteger > MaxSize) problems.Add("要素数 " + sizeValue.AsInteger + " は範囲外（" + MinSize + "〜" + MaxSize + "）。");
            if (presetValue == null || presetValue.Kind != ParameterKind.Choice) problems.Add("関係の例（選択肢）が無い。");
            else if (!RelationPresets.AllChoices.Contains(presetValue.AsChoice)) problems.Add("関係の例 \"" + presetValue.AsChoice + "\" は無い。");
            if (relationValue == null || relationValue.Kind != ParameterKind.BooleanMatrix) problems.Add("関係行列が無い。");
            else if (sizeValue != null && sizeValue.Kind == ParameterKind.Integer && relationValue.MatrixSize != sizeValue.AsInteger)
                problems.Add("関係行列の大きさ " + relationValue.MatrixSize + " が要素数 " + sizeValue.AsInteger + " と合わない。");
            if (problems.Count > 0) return ParameterChangeResult.Reject(string.Join(" ", problems));

            var n = sizeValue.AsInteger;
            var set = RelationPresets.NumberSet(n);
            var cells = relationValue.ToMatrix();
            var restored = BinaryRelation.FromPredicate(set, (a, b) => cells[a, b]);
            var restoredPreset = presetValue.AsChoice;
            if (restoredPreset != RelationPresets.Custom && !RelationPresets.Build(restoredPreset, set).Equals(restored))
                restoredPreset = RelationPresets.Custom;
            size = n;
            preset = restoredPreset;
            relation = restored;
            Recompute();
            return ParameterChangeResult.Accept();
        }

        // ---------------- 練習問題 ----------------

        public IReadOnlyList<ExerciseKind> ExerciseKinds
        {
            get { Require(Phase.Loaded, "ExerciseKinds"); return RelationExercises.KindsOf(texts); }
        }

        public IExercise CreateExercise(string kindId, int seed)
        {
            Require(Phase.Loaded, "CreateExercise");
            return RelationExercises.Create(texts, kindId, seed);
        }

        private static readonly Diagnostic[] Diagnostics =
        {
            new Diagnostic(DiagnosticLevel.Info, "要素数は 3D 表示と関係行列の見やすさのため 1〜8 にしている（計算上の制限ではない）。"),
        };

        private void Require(Phase expected, string operation)
        {
            if (phase != expected)
                throw new InvalidOperationException(operation + " は " + expected + " の状態でのみ呼べる（現在は " + phase + "）。");
        }
    }
}
