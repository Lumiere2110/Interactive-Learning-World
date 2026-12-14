using System;
using System.Collections.Generic;

namespace ILW.Learning.Core
{
    public enum ParameterKind
    {
        /// <summary>整数（最小値〜最大値）。</summary>
        Integer,
        /// <summary>選択肢から1つ。</summary>
        Choice,
        /// <summary>真偽値の正方行列（関係行列・隣接行列など）。大きさは別の整数パラメータで決まる。</summary>
        BooleanMatrix,
        /// <summary>整数の正方行列（辺の重みなど）。各マスは最小値〜最大値。大きさは別の整数パラメータで決まる。</summary>
        IntegerMatrix,
    }

    /// <summary>
    /// パラメータの仕様（コード側で決める）。表示名や説明文は教材データ（JSON）側に書く。
    /// </summary>
    public sealed class ParameterSpec
    {
        private ParameterSpec(string id, ParameterKind kind, int min, int max, IReadOnlyList<string> choices, string sizeParameterId)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("パラメータIDが空。", nameof(id));
            Id = id;
            Kind = kind;
            Min = min;
            Max = max;
            Choices = choices;
            SizeParameterId = sizeParameterId;
        }

        public string Id { get; }
        public ParameterKind Kind { get; }
        /// <summary>Integer・IntegerMatrix（各マス）の最小値。</summary>
        public int Min { get; }
        /// <summary>Integer・IntegerMatrix（各マス）の最大値。</summary>
        public int Max { get; }
        /// <summary>Choice の選択肢ID（Choice 以外は空）。</summary>
        public IReadOnlyList<string> Choices { get; }
        /// <summary>BooleanMatrix・IntegerMatrix の大きさを決める Integer パラメータのID（それ以外は null）。</summary>
        public string SizeParameterId { get; }

        public static ParameterSpec Integer(string id, int min, int max)
        {
            if (min > max) throw new ArgumentException("min > max", nameof(min));
            return new ParameterSpec(id, ParameterKind.Integer, min, max, new string[0], null);
        }

        public static ParameterSpec Choice(string id, params string[] choices)
        {
            if (choices == null || choices.Length == 0) throw new ArgumentException("選択肢が無い。", nameof(choices));
            if (new HashSet<string>(choices).Count != choices.Length) throw new ArgumentException("選択肢IDが重複している。", nameof(choices));
            return new ParameterSpec(id, ParameterKind.Choice, 0, 0, Array.AsReadOnly((string[])choices.Clone()), null);
        }

        public static ParameterSpec BooleanMatrix(string id, string sizeParameterId)
        {
            if (string.IsNullOrEmpty(sizeParameterId)) throw new ArgumentException("大きさを決めるパラメータIDが空。", nameof(sizeParameterId));
            return new ParameterSpec(id, ParameterKind.BooleanMatrix, 0, 0, new string[0], sizeParameterId);
        }

        public static ParameterSpec IntegerMatrix(string id, string sizeParameterId, int min, int max)
        {
            if (string.IsNullOrEmpty(sizeParameterId)) throw new ArgumentException("大きさを決めるパラメータIDが空。", nameof(sizeParameterId));
            if (min > max) throw new ArgumentException("min > max", nameof(min));
            return new ParameterSpec(id, ParameterKind.IntegerMatrix, min, max, new string[0], sizeParameterId);
        }
    }

    /// <summary>パラメータの値（不変。行列は受け取り時・取り出し時に複製する）。</summary>
    public sealed class ParameterValue : IEquatable<ParameterValue>
    {
        private readonly int integer;
        private readonly string choice;
        private readonly bool[,] matrix;
        private readonly int[,] intMatrix;

        private ParameterValue(ParameterKind kind, int integer, string choice, bool[,] matrix, int[,] intMatrix = null)
        {
            Kind = kind;
            this.integer = integer;
            this.choice = choice;
            this.matrix = matrix;
            this.intMatrix = intMatrix;
        }

        public ParameterKind Kind { get; }

        public static ParameterValue Integer(int value) => new ParameterValue(ParameterKind.Integer, value, null, null);

        public static ParameterValue Choice(string choiceId)
        {
            if (choiceId == null) throw new ArgumentNullException(nameof(choiceId));
            return new ParameterValue(ParameterKind.Choice, 0, choiceId, null);
        }

        public static ParameterValue Matrix(bool[,] cells)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            if (cells.GetLength(0) != cells.GetLength(1)) throw new ArgumentException("正方行列であること。", nameof(cells));
            return new ParameterValue(ParameterKind.BooleanMatrix, 0, null, (bool[,])cells.Clone());
        }

        public static ParameterValue IntMatrix(int[,] cells)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            if (cells.GetLength(0) != cells.GetLength(1)) throw new ArgumentException("正方行列であること。", nameof(cells));
            return new ParameterValue(ParameterKind.IntegerMatrix, 0, null, null, (int[,])cells.Clone());
        }

        public int AsInteger => Kind == ParameterKind.Integer ? integer : throw WrongKind(ParameterKind.Integer);
        public string AsChoice => Kind == ParameterKind.Choice ? choice : throw WrongKind(ParameterKind.Choice);

        /// <summary>行列の大きさ（BooleanMatrix・IntegerMatrix）。</summary>
        public int MatrixSize => Kind == ParameterKind.BooleanMatrix ? matrix.GetLength(0)
            : Kind == ParameterKind.IntegerMatrix ? intMatrix.GetLength(0)
            : throw WrongKind(ParameterKind.BooleanMatrix);

        public int IntCell(int row, int column)
        {
            if (Kind != ParameterKind.IntegerMatrix) throw WrongKind(ParameterKind.IntegerMatrix);
            return intMatrix[row, column];
        }

        /// <summary>整数の行列の複製。</summary>
        public int[,] ToIntMatrix() => Kind == ParameterKind.IntegerMatrix ? (int[,])intMatrix.Clone() : throw WrongKind(ParameterKind.IntegerMatrix);

        public bool Cell(int row, int column)
        {
            if (Kind != ParameterKind.BooleanMatrix) throw WrongKind(ParameterKind.BooleanMatrix);
            return matrix[row, column];
        }

        /// <summary>行列の複製（書き換えても元の値は変わらない）。</summary>
        public bool[,] ToMatrix() => Kind == ParameterKind.BooleanMatrix ? (bool[,])matrix.Clone() : throw WrongKind(ParameterKind.BooleanMatrix);

        private InvalidOperationException WrongKind(ParameterKind expected) =>
            new InvalidOperationException("この値は " + Kind + " で、" + expected + " ではない。");

        public bool Equals(ParameterValue other)
        {
            if (other == null || other.Kind != Kind) return false;
            switch (Kind)
            {
                case ParameterKind.Integer: return integer == other.integer;
                case ParameterKind.Choice: return string.Equals(choice, other.choice, StringComparison.Ordinal);
                case ParameterKind.IntegerMatrix:
                    var m = intMatrix.GetLength(0);
                    if (other.intMatrix.GetLength(0) != m) return false;
                    for (var r = 0; r < m; r++)
                        for (var c = 0; c < m; c++)
                            if (intMatrix[r, c] != other.intMatrix[r, c]) return false;
                    return true;
                default:
                    var n = matrix.GetLength(0);
                    if (other.matrix.GetLength(0) != n) return false;
                    for (var r = 0; r < n; r++)
                        for (var c = 0; c < n; c++)
                            if (matrix[r, c] != other.matrix[r, c]) return false;
                    return true;
            }
        }

        public override bool Equals(object obj) => Equals(obj as ParameterValue);

        public override int GetHashCode()
        {
            switch (Kind)
            {
                case ParameterKind.Integer: return integer;
                case ParameterKind.Choice: return StringComparer.Ordinal.GetHashCode(choice);
                case ParameterKind.IntegerMatrix:
                    var hi = intMatrix.GetLength(0);
                    foreach (var x in intMatrix) hi = unchecked(hi * 31 + x);
                    return hi;
                default:
                    var h = matrix.GetLength(0);
                    foreach (var b in matrix) h = unchecked(h * 2 + (b ? 1 : 0));
                    return h;
            }
        }

        public override string ToString()
        {
            switch (Kind)
            {
                case ParameterKind.Integer: return integer.ToString(System.Globalization.CultureInfo.InvariantCulture);
                case ParameterKind.Choice: return choice;
                case ParameterKind.IntegerMatrix: return "IntMatrix(" + intMatrix.GetLength(0) + "×" + intMatrix.GetLength(0) + ")";
                default: return "Matrix(" + matrix.GetLength(0) + "×" + matrix.GetLength(0) + ")";
            }
        }
    }

    /// <summary>パラメータ変更の結果。拒否のときは理由（そのまま画面に出せる日本語）を持つ。</summary>
    public sealed class ParameterChangeResult
    {
        private ParameterChangeResult(bool accepted, string reason)
        {
            Accepted = accepted;
            Reason = reason;
        }

        public bool Accepted { get; }
        /// <summary>拒否の理由。受理のときは null。</summary>
        public string Reason { get; }

        public static ParameterChangeResult Accept() => new ParameterChangeResult(true, null);

        public static ParameterChangeResult Reject(string reason)
        {
            if (string.IsNullOrEmpty(reason)) throw new ArgumentException("拒否には理由が必要。", nameof(reason));
            return new ParameterChangeResult(false, reason);
        }

        public override string ToString() => Accepted ? "Accepted" : "Rejected: " + Reason;
    }
}
