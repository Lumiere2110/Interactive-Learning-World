using System;
using System.Collections.Generic;

namespace ILW.Learning.Core
{
    /// <summary>
    /// 全教材が必ず実装する最小の契約（設計書 §2.1）。
    /// 呼び出し順は Initialize → Load → （操作・ResetToInitial を何度でも）→ Shutdown。
    /// 順序を守らない呼び出しは InvalidOperationException。
    /// </summary>
    public interface ILessonModule
    {
        LessonId Id { get; }

        /// <summary>初期化（依存の受け取り）。</summary>
        void Initialize(LessonContext context);

        /// <summary>
        /// 教材データの読み込み。データとコードが食い違う（ID違い・パラメータの説明文が無い等）場合は
        /// <see cref="LessonDataException"/> を投げ、問題をすべて列挙する。読み込み後は初期状態になる。
        /// </summary>
        void Load(LessonDefinition definition);

        /// <summary>現在の計算結果（不変）。</summary>
        LessonSnapshot CurrentSnapshot { get; }

        /// <summary>初期状態へリセット。</summary>
        void ResetToInitial();

        /// <summary>終了処理。以後の呼び出しは不可。</summary>
        void Shutdown();
    }

    /// <summary>
    /// パラメータを持つ教材（設計書 §2.2・§2.3）。
    /// 不正な値は例外ではなく理由付きで拒否し、状態もスナップショットも変えない。
    /// </summary>
    public interface IParameterizable
    {
        IReadOnlyList<ParameterSpec> Parameters { get; }
        ParameterChangeResult TrySetParameter(string parameterId, ParameterValue value);
    }

    /// <summary>教材に渡す実行環境。教材が必要とするものだけをここに足していく。</summary>
    public sealed class LessonContext
    {
        public LessonContext(int randomSeed = 0) { RandomSeed = randomSeed; }

        /// <summary>問題生成などで使う乱数の種（同じ種なら同じ結果を再現できる）。</summary>
        public int RandomSeed { get; }
    }

    /// <summary>
    /// 教材クラスに付ける属性。<see cref="LessonRegistry.RegisterFromAssembly"/> がこれを見て自動登録する。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class LessonAttribute : Attribute
    {
        public LessonAttribute(string id) { Id = id; }
        public string Id { get; }
    }

    /// <summary>教材データの不備。見つかった問題をすべて持つ（1つずつ直させない）。</summary>
    public sealed class LessonDataException : Exception
    {
        public LessonDataException(string source, IReadOnlyList<string> problems)
            : base("教材データ \"" + source + "\" に問題がある:\n- " + string.Join("\n- ", problems))
        {
            DataSource = source;
            Problems = problems;
        }

        public string DataSource { get; }
        public IReadOnlyList<string> Problems { get; }
    }
}
