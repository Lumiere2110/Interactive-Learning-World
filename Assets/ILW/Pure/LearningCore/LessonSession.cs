using System;
using System.Collections.Generic;

namespace ILW.Learning.Core
{
    /// <summary>
    /// 教材1回分の利用（ブースで教材を開いてから閉じるまで）。
    /// 教材のライフサイクル（Initialize → Load → … → Shutdown）を正しい順で呼び、
    /// 状態が変わったら <see cref="SnapshotChanged"/> で知らせる。UI・表示はこのクラスだけを相手にする。
    /// </summary>
    public sealed class LessonSession
    {
        private readonly ILessonModule module;

        public LessonSession(ILessonModule module, LessonDefinition definition, LessonContext context)
        {
            this.module = module ?? throw new ArgumentNullException(nameof(module));
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (definition.Id != module.Id)
                throw new LessonDataException(definition.Id.Value, new[] { "教材データのID \"" + definition.Id + "\" と教材 \"" + module.Id + "\" が一致しない。" });
            module.Initialize(context);
            module.Load(definition);
        }

        /// <summary>登録簿から教材を作ってセッションを始める。</summary>
        public static LessonSession Start(LessonRegistry registry, LessonDefinition definition, LessonContext context)
        {
            if (registry == null) throw new ArgumentNullException(nameof(registry));
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            return new LessonSession(registry.Create(definition.Id), definition, context);
        }

        public LessonId Id => module.Id;
        public LessonDefinition Definition { get; }
        public bool IsEnded { get; private set; }

        public event Action<LessonSnapshot> SnapshotChanged;

        public LessonSnapshot Snapshot { get { ThrowIfEnded(); return module.CurrentSnapshot; } }

        /// <summary>パラメータの仕様。パラメータを持たない教材なら空。</summary>
        public IReadOnlyList<ParameterSpec> Parameters
        {
            get
            {
                ThrowIfEnded();
                return module is IParameterizable p ? p.Parameters : (IReadOnlyList<ParameterSpec>)new ParameterSpec[0];
            }
        }

        /// <summary>機能別インターフェースを持っているか（例：Supports&lt;IParameterizable&gt;()）。UI の出し分けに使う。</summary>
        public bool Supports<T>() where T : class => module is T;

        public ParameterChangeResult SetParameter(string parameterId, ParameterValue value)
        {
            ThrowIfEnded();
            if (!(module is IParameterizable p))
                return ParameterChangeResult.Reject("この教材には変更できるパラメータが無い。");
            if (value == null) return ParameterChangeResult.Reject("値が空。");
            var result = p.TrySetParameter(parameterId, value);
            if (result.Accepted) SnapshotChanged?.Invoke(module.CurrentSnapshot);
            return result;
        }

        /// <summary>現在の状態の解説。解説を持たない教材なら空。</summary>
        public IReadOnlyList<Explanation> Explanations
        {
            get
            {
                ThrowIfEnded();
                return module is IExplainable e ? e.Explain() : (IReadOnlyList<Explanation>)new Explanation[0];
            }
        }

        /// <summary>
        /// 機能別インターフェースを取り出す（持っていなければ null）。練習問題（IAssessable）のように
        /// 教材の状態を変えない機能に使う。状態を変える操作は SetParameter / Restore を通す（変更通知のため）。
        /// </summary>
        public T Feature<T>() where T : class
        {
            ThrowIfEnded();
            if (typeof(T) == typeof(IParameterizable) || typeof(T) == typeof(IRestorable))
                throw new InvalidOperationException("状態を変える機能は SetParameter / Restore を使う（" + typeof(T).Name + "）。");
            return module as T;
        }

        /// <summary>保存しておいた状態に戻す。戻せなければ何も変えずに理由を返す。</summary>
        public ParameterChangeResult Restore(IReadOnlyDictionary<string, ParameterValue> saved)
        {
            ThrowIfEnded();
            if (saved == null) return ParameterChangeResult.Reject("保存された状態が空。");
            if (!(module is IRestorable r)) return ParameterChangeResult.Reject("この教材は状態を保存・復元できない。");
            var result = r.Restore(saved);
            if (result.Accepted) SnapshotChanged?.Invoke(module.CurrentSnapshot);
            return result;
        }

        public void Reset()
        {
            ThrowIfEnded();
            module.ResetToInitial();
            SnapshotChanged?.Invoke(module.CurrentSnapshot);
        }

        /// <summary>終了。2回目以降は何もしない。</summary>
        public void End()
        {
            if (IsEnded) return;
            IsEnded = true;
            SnapshotChanged = null;
            module.Shutdown();
        }

        private void ThrowIfEnded()
        {
            if (IsEnded) throw new InvalidOperationException("教材 \"" + module.Id + "\" のセッションは終了している。");
        }
    }
}
