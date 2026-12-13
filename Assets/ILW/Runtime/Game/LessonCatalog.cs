using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;

namespace ILW.Game
{
    /// <summary>
    /// ゲームで遊べる教材の一覧。教材データ（StreamingAssets/Lessons/*.json）と、
    /// 読み込まれている ILW.Lessons.* アセンブリの教材クラスを突き合わせる。
    /// Game Core は個々の教材を参照しない（教材を追加してもこのクラスを変更しない）。
    /// 突き合わせの問題は隠さず <see cref="Problems"/> に入れ、画面に出す。
    /// </summary>
    public sealed class LessonCatalog
    {
        public const string LessonAssemblyPrefix = "ILW.Lessons.";

        private readonly Dictionary<LessonId, LessonDefinition> definitions = new Dictionary<LessonId, LessonDefinition>();
        private readonly List<string> problems = new List<string>();

        public LessonRegistry Registry { get; } = new LessonRegistry();
        public IReadOnlyList<string> Problems => problems;

        /// <summary>データとクラスの両方が揃っている教材（ID順）。</summary>
        public IReadOnlyList<LessonDefinition> Lessons =>
            definitions.Values.Where(d => Registry.Contains(d.Id)).OrderBy(d => d.Id).ToList();

        public LessonDefinition Definition(LessonId id) => definitions[id];

        public static LessonCatalog Load(string lessonsDirectory)
        {
            var c = new LessonCatalog();
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()
                         .Where(a => a.GetName().Name.StartsWith(LessonAssemblyPrefix, StringComparison.Ordinal))
                         .OrderBy(a => a.GetName().Name, StringComparer.Ordinal))
            {
                try { c.Registry.RegisterFromAssembly(asm); }
                catch (Exception e) { c.problems.Add(asm.GetName().Name + "：" + e.Message); }
            }

            if (!Directory.Exists(lessonsDirectory))
            {
                c.problems.Add("教材データのフォルダが無い：" + lessonsDirectory);
                return c;
            }

            foreach (var file in Directory.GetFiles(lessonsDirectory, "*.json").OrderBy(f => f, StringComparer.Ordinal))
            {
                try
                {
                    var def = LessonDefinitionParser.Parse(File.ReadAllText(file), Path.GetFileName(file));
                    if (def.Id.Value != Path.GetFileNameWithoutExtension(file))
                        c.problems.Add(Path.GetFileName(file) + "：ファイル名と教材ID \"" + def.Id + "\" が違う。");
                    else if (!c.Registry.Contains(def.Id))
                        c.problems.Add("教材データ \"" + def.Id + "\" に対応する教材クラスが無い。");
                    else
                        c.definitions[def.Id] = def;
                }
                catch (LessonDataException e)
                {
                    c.problems.Add(e.Message);
                }
            }

            foreach (var id in c.Registry.Ids.Where(i => !c.definitions.ContainsKey(i)))
                c.problems.Add("教材クラス \"" + id + "\" に対応する教材データ（" + id + ".json）が無い。");
            return c;
        }
    }
}
