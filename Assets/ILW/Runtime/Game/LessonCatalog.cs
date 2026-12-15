using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using UnityEngine;

namespace ILW.Game
{
    /// <summary>
    /// ゲームで遊べる教材の一覧。教材データ（Assets/ILW/Resources/Lessons/*.json）と、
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

        /// <summary>教材データを置く Resources の中の場所。</summary>
        public const string ResourcesFolder = "Lessons";

        /// <summary>
        /// ゲームに入れた教材データ（Resources/Lessons）から作る。Web 版（WebGL）ではファイルとして読めないので、
        /// どの環境でも Resources から読む。
        /// </summary>
        public static LessonCatalog FromResources()
        {
            var files = Resources.LoadAll<TextAsset>(ResourcesFolder).Select(t => (t.name + ".json", t.text)).ToList();
            if (files.Count == 0) return Load(files, "Resources/" + ResourcesFolder + " に教材データが無い。");
            return Load(files, null);
        }

        /// <summary>フォルダの *.json から作る（テスト・道具用）。</summary>
        public static LessonCatalog FromDirectory(string lessonsDirectory)
        {
            if (!Directory.Exists(lessonsDirectory)) return Load(new (string, string)[0], "教材データのフォルダが無い：" + lessonsDirectory);
            return Load(Directory.GetFiles(lessonsDirectory, "*.json").Select(f => (Path.GetFileName(f), File.ReadAllText(f))).ToList(), null);
        }

        /// <summary>教材データ（ファイル名と中身の組）と、読み込まれている教材クラスを突き合わせる。</summary>
        public static LessonCatalog Load(IEnumerable<(string fileName, string text)> files, string missingProblem)
        {
            var c = new LessonCatalog();
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()
                         .Where(a => a.GetName().Name.StartsWith(LessonAssemblyPrefix, StringComparison.Ordinal))
                         .OrderBy(a => a.GetName().Name, StringComparer.Ordinal))
            {
                try { c.Registry.RegisterFromAssembly(asm); }
                catch (Exception e) { c.problems.Add(asm.GetName().Name + "：" + e.Message); }
            }

            if (missingProblem != null)
            {
                c.problems.Add(missingProblem);
                return c;
            }

            foreach (var (fileName, text) in files.OrderBy(f => f.fileName, StringComparer.Ordinal))
            {
                try
                {
                    var def = LessonDefinitionParser.Parse(text, fileName);
                    if (def.Id.Value != Path.GetFileNameWithoutExtension(fileName))
                        c.problems.Add(fileName + "：ファイル名と教材ID \"" + def.Id + "\" が違う。");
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
