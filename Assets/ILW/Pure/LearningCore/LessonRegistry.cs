using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace ILW.Learning.Core
{
    /// <summary>
    /// 教材の登録簿。教材IDから教材を作る。
    /// 新しい教材は [Lesson("id")] を付けたクラスを書くだけでよく、ゲーム本体を変更しない（設計書 §3.2）。
    /// </summary>
    public sealed class LessonRegistry
    {
        private readonly Dictionary<LessonId, Func<ILessonModule>> factories = new Dictionary<LessonId, Func<ILessonModule>>();

        public void Register(LessonId id, Func<ILessonModule> factory)
        {
            if (id.Value.Length == 0) throw new ArgumentException("教材IDが空。", nameof(id));
            if (factory == null) throw new ArgumentNullException(nameof(factory));
            if (factories.ContainsKey(id)) throw new InvalidOperationException("教材ID \"" + id + "\" は既に登録されている。");
            factories.Add(id, factory);
        }

        /// <summary>
        /// アセンブリから [Lesson] の付いたクラスを探して登録する。登録した件数を返す。
        /// 教材として使えないクラス（ILessonModule でない・抽象・引数なしコンストラクタが無い・ID不正）は例外。
        /// </summary>
        public int RegisterFromAssembly(Assembly assembly)
        {
            if (assembly == null) throw new ArgumentNullException(nameof(assembly));
            var count = 0;
            foreach (var type in assembly.GetTypes().OrderBy(t => t.FullName, StringComparer.Ordinal))
            {
                var attr = type.GetCustomAttribute<LessonAttribute>();
                if (attr == null) continue;
                if (!typeof(ILessonModule).IsAssignableFrom(type))
                    throw new InvalidOperationException(type.FullName + " に [Lesson] があるが ILessonModule を実装していない。");
                if (type.IsAbstract)
                    throw new InvalidOperationException(type.FullName + " は抽象クラスなので教材にできない。");
                var ctor = type.GetConstructor(Type.EmptyTypes);
                if (ctor == null)
                    throw new InvalidOperationException(type.FullName + " に引数なしの public コンストラクタが無い。");
                if (!LessonId.TryParse(attr.Id, out var id, out var error))
                    throw new InvalidOperationException(type.FullName + " の [Lesson] の ID が不正：" + error);
                Register(id, () => (ILessonModule)ctor.Invoke(null));
                count++;
            }
            return count;
        }

        /// <summary>登録済みの教材ID（ID順）。</summary>
        public IReadOnlyList<LessonId> Ids => factories.Keys.OrderBy(k => k).ToList().AsReadOnly();

        public bool Contains(LessonId id) => factories.ContainsKey(id);

        /// <summary>新しい教材インスタンスを作る（毎回別のインスタンス＝教材どうし・回どうしで状態を共有しない）。</summary>
        public ILessonModule Create(LessonId id)
        {
            if (!factories.TryGetValue(id, out var factory))
                throw new KeyNotFoundException("教材ID \"" + id + "\" は登録されていない。");
            var module = factory() ?? throw new InvalidOperationException("教材 \"" + id + "\" の生成結果が null。");
            if (module.Id != id)
                throw new InvalidOperationException("教材 \"" + id + "\" として作ったものの Id が \"" + module.Id + "\" になっている。");
            return module;
        }
    }
}
