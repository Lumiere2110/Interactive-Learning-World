using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using ILW.Models.Math.Sets;

namespace ILW.Lessons.Math.Sets
{
    /// <summary>
    /// ガイド専用の入力。既存教材と同じ1始まりのラベルを使用する。
    /// JSON の pairs は表示ラベルではなくゼロ始まりの内部インデックス。
    /// 結果は既存 BinaryRelationResult に集約し、画面へ判定ロジックを持ち込まない。
    /// </summary>
    public sealed class GuidedRelationScenario
    {
        private GuidedRelationScenario(string preset, BinaryRelation relation)
        {
            Preset = preset;
            Result = new BinaryRelationResult(relation);
        }

        public string Preset { get; }
        public BinaryRelationResult Result { get; }

        public static GuidedRelationScenario Parse(JsonValue value)
        {
            if (value == null || value.Kind != JsonKind.Object)
                throw new FormatException("relation シナリオはオブジェクトで指定する。");
            var validKeys = new[] { "adapter", "size", "preset", "labels", "pairs" };
            if (value.Members.Any(kv => !validKeys.Contains(kv.Key)))
                throw new FormatException("relation シナリオに未知のキーがある。");
            if (String(value["adapter"]) != "relation") throw new FormatException("adapter は relation。");
            var size = Index(value["size"], BinaryRelationLesson.MinSize, BinaryRelationLesson.MaxSize);
            var set = RelationPresets.NumberSet(size);
            if (value["labels"] != null &&
                (value["labels"].Kind != JsonKind.Array || !value["labels"].Items.Select(String).SequenceEqual(set.Labels)))
                throw new FormatException("試験教材のラベルは1からsizeまでの順番で指定する。");
            var preset = String(value["preset"]);
            if (!RelationPresets.AllChoices.Contains(preset)) throw new FormatException("未知の関係プリセット。");
            if (preset != RelationPresets.Custom)
            {
                if (value["pairs"] != null) throw new FormatException("プリセットと個別の対を同時指定できない。");
                return new GuidedRelationScenario(preset, RelationPresets.Build(preset, set));
            }
            var pairs = value["pairs"];
            if (pairs == null || pairs.Kind != JsonKind.Array) throw new FormatException("custom には pairs が必要。");
            var list = new List<OrderedPair>();
            var seen = new HashSet<OrderedPair>();
            foreach (var pair in pairs.Items)
            {
                if (pair.Kind != JsonKind.Array || pair.Items.Count != 2) throw new FormatException("順序対は2つのインデックス。");
                var p = new OrderedPair(Index(pair.Items[0], 0, size - 1), Index(pair.Items[1], 0, size - 1));
                if (!seen.Add(p)) throw new FormatException("シナリオに重複した順序対がある。");
                list.Add(p);
            }
            return new GuidedRelationScenario(preset, BinaryRelation.FromPairs(set, list));
        }

        /// <summary>既存の Restore を用いて全パラメータを一度に反映する。</summary>
        public ParameterChangeResult Apply(LessonSession session)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            if (session.Id.Value != BinaryRelationLesson.IdText) throw new ArgumentException("集合と二項関係のセッションが必要。", nameof(session));
            return session.Restore(new Dictionary<string, ParameterValue>
            {
                [BinaryRelationLesson.SizeParameter] = ParameterValue.Integer(Result.Set.Size),
                [BinaryRelationLesson.PresetParameter] = ParameterValue.Choice(Preset),
                [BinaryRelationLesson.RelationParameter] = ParameterValue.Matrix(RelationExercises.ToMatrix(Result.Relation))
            });
        }

        /// <summary>ラベル・対の内容に対する安定した指紋。プリセット名の違いだけでは別問題としない。</summary>
        public static string Fingerprint(BinaryRelation relation)
        {
            if (relation == null) throw new ArgumentNullException(nameof(relation));
            return "relation:" + relation.Size.ToString(CultureInfo.InvariantCulture) + ":" +
                string.Concat(relation.Carrier.Labels.Select(l => l.Length.ToString(CultureInfo.InvariantCulture) + ":" + l)) + ":" +
                string.Join(";", relation.Pairs.Select(p => p.First.ToString(CultureInfo.InvariantCulture) + "," +
                    p.Second.ToString(CultureInfo.InvariantCulture)));
        }

        private static string String(JsonValue value) =>
            value != null && value.Kind == JsonKind.String ? value.AsString : throw new FormatException("文字列が必要。");

        private static int Index(JsonValue value, int min, int max)
        {
            if (value == null || value.Kind != JsonKind.Number || value.AsNumber < min || value.AsNumber > max ||
                value.AsNumber != System.Math.Truncate(value.AsNumber))
                throw new FormatException("範囲内の整数インデックスが必要。");
            return (int)value.AsNumber;
        }
    }
}
