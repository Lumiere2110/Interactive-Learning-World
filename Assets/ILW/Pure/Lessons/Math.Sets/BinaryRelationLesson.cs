using System;
using System.Collections.Generic;
using System.Linq;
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
    /// </summary>
    [Lesson(IdText)]
    public sealed class BinaryRelationLesson : ILessonModule, IParameterizable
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
            if (problems.Count > 0) throw new LessonDataException(definition.Id.Value, problems);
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

            snapshot = new LessonSnapshot(++version, parameters, result, DescribeSteps(result), Diagnostics);
        }

        // 推移閉包（Warshall 法）の各ステップを文章にする。
        // TODO(S7)：文言を教材データ（JSON）側のテンプレートへ移す。
        private static IEnumerable<CalculationStep> DescribeSteps(BinaryRelationResult r)
        {
            var set = r.Set;
            foreach (var s in r.TransitiveSteps)
            {
                var k = set.LabelOf(s.Via);
                var title = "推移閉包 ステップ " + (s.Via + 1) + "：" + k + " を中継点にする";
                string detail;
                if (s.Added.Count == 0)
                {
                    detail = "新しく加わる対は無い。";
                }
                else
                {
                    var parts = s.Added.Select(p =>
                        p.ToString(set) + "（" + new OrderedPair(p.First, s.Via).ToString(set) + " と " +
                        new OrderedPair(s.Via, p.Second).ToString(set) + " があるため）");
                    detail = "追加：" + string.Join("、", parts);
                }
                yield return new CalculationStep(title, detail);
            }
        }

        private static readonly Diagnostic[] Diagnostics =
        {
            new Diagnostic(DiagnosticLevel.Info, "要素数は 3D 表示と関係行列の見やすさのため 1〜8 にしている（計算上の制限ではない）。"),
            new Diagnostic(DiagnosticLevel.NotImplemented, "いまの関係に合わせた解説の連動と練習問題はまだ無い（開発中：S7）。"),
        };

        private void Require(Phase expected, string operation)
        {
            if (phase != expected)
                throw new InvalidOperationException(operation + " は " + expected + " の状態でのみ呼べる（現在は " + phase + "）。");
        }
    }
}
