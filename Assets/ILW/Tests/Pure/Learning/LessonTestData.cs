using System.IO;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using ILW.Tests.Pure.Architecture;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>テストから本物の教材データ（Assets/ILW/Resources/Lessons/*.json）を読む。</summary>
    internal static class LessonTestData
    {
        public static string LessonsDirectory =>
            Path.Combine(AsmdefCatalog.FindProjectRoot(), "Assets", "ILW", "Resources", "Lessons");

        public static LessonDefinition Load(string id)
        {
            var path = Path.Combine(LessonsDirectory, id + ".json");
            return LessonDefinitionParser.Parse(File.ReadAllText(path), path);
        }
    }
}
