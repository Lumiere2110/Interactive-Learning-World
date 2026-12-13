using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Learning.Core
{
    /// <summary>
    /// 教材の現在の状態と計算結果（不変）。表示・解説はこれだけを見て描く（計算を再実装しない）。
    /// </summary>
    public sealed class LessonSnapshot
    {
        public LessonSnapshot(
            int version,
            IDictionary<string, ParameterValue> parameters,
            object result,
            IEnumerable<CalculationStep> steps = null,
            IEnumerable<Diagnostic> diagnostics = null)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            Version = version;
            Parameters = new Dictionary<string, ParameterValue>(parameters, StringComparer.Ordinal);
            Result = result;
            Steps = (steps ?? Enumerable.Empty<CalculationStep>()).ToList().AsReadOnly();
            Diagnostics = (diagnostics ?? Enumerable.Empty<Diagnostic>()).ToList().AsReadOnly();
        }

        /// <summary>状態が変わるたびに増える番号（表示側が「更新があったか」を判断する）。</summary>
        public int Version { get; }
        public IReadOnlyDictionary<string, ParameterValue> Parameters { get; }

        /// <summary>教材固有の計算結果（不変オブジェクト）。型は教材ごとに決まる。</summary>
        public object Result { get; }

        /// <summary>計算過程。</summary>
        public IReadOnlyList<CalculationStep> Steps { get; }

        /// <summary>警告・お知らせ（例：「表示のため要素数は8まで」）。未実装もここで明示する。</summary>
        public IReadOnlyList<Diagnostic> Diagnostics { get; }

        public T ResultAs<T>() where T : class =>
            Result as T ?? throw new InvalidOperationException("結果の型は " + (Result?.GetType().Name ?? "null") + " で " + typeof(T).Name + " ではない。");
    }

    /// <summary>計算過程の1ステップ。</summary>
    public sealed class CalculationStep
    {
        public CalculationStep(string title, string detail)
        {
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Detail = detail ?? "";
        }

        public string Title { get; }
        public string Detail { get; }
        public override string ToString() => Title + "：" + Detail;
    }

    public enum DiagnosticLevel { Info, Warning, NotImplemented }

    public sealed class Diagnostic
    {
        public Diagnostic(DiagnosticLevel level, string message)
        {
            Level = level;
            Message = message ?? throw new ArgumentNullException(nameof(message));
        }

        public DiagnosticLevel Level { get; }
        public string Message { get; }
        public override string ToString() => "[" + Level + "] " + Message;
    }
}
