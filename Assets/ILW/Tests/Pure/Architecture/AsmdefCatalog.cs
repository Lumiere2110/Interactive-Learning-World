using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ILW.Tests.Pure.Architecture
{
    /// <summary>
    /// プロジェクト内の ILW の asmdef を読み取る（テスト専用）。
    /// Unity エディタ・dotnet test のどちらからでも同じ結果になるよう、ファイルを直接読む。
    /// </summary>
    internal static class AsmdefCatalog
    {
        internal sealed class Asmdef
        {
            public string Name;
            public string Path;          // プロジェクトルートからの相対パス（/ 区切り）
            public bool NoEngineReferences;
            public IReadOnlyList<string> References;
            public bool IsPure => Path.StartsWith("Assets/ILW/Pure/", StringComparison.Ordinal);
            public bool IsRuntime => Path.StartsWith("Assets/ILW/Runtime/", StringComparison.Ordinal);
            public bool IsTest => Path.StartsWith("Assets/ILW/Tests/", StringComparison.Ordinal);
            /// <summary>エディタ専用の道具（ビルドには入らない）。</summary>
            public bool IsEditorTool => Path.StartsWith("Assets/ILW/Editor/", StringComparison.Ordinal);
        }

        /// <summary>Assets/ILW を含むディレクトリ（= Unity プロジェクトのルート）を探す。</summary>
        public static string FindProjectRoot()
        {
            var starts = new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            foreach (var start in starts)
            {
                for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                {
                    if (Directory.Exists(System.IO.Path.Combine(dir.FullName, "Assets", "ILW")))
                        return dir.FullName;
                }
            }
            throw new DirectoryNotFoundException("Assets/ILW を含むプロジェクトルートが見つからない。");
        }

        public static IReadOnlyList<Asmdef> LoadAll()
        {
            var root = FindProjectRoot();
            var ilw = System.IO.Path.Combine(root, "Assets", "ILW");
            return Directory.GetFiles(ilw, "*.asmdef", SearchOption.AllDirectories)
                .Select(f => Parse(root, f))
                .OrderBy(a => a.Name, StringComparer.Ordinal)
                .ToList();
        }

        // asmdef は単純な JSON なので、必要な3項目だけを正規表現で取り出す
        // （Unity の .NET プロファイルには System.Text.Json が無いため）。
        private static Asmdef Parse(string root, string file)
        {
            var text = File.ReadAllText(file);
            var name = Regex.Match(text, "\"name\"\\s*:\\s*\"([^\"]*)\"");
            if (!name.Success) throw new FormatException("name が無い asmdef: " + file);

            var refs = new List<string>();
            var refBlock = Regex.Match(text, "\"references\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline);
            if (refBlock.Success)
                foreach (Match m in Regex.Matches(refBlock.Groups[1].Value, "\"([^\"]*)\""))
                    refs.Add(m.Groups[1].Value);

            var rel = file.Substring(root.Length).Replace('\\', '/').TrimStart('/');
            return new Asmdef
            {
                Name = name.Groups[1].Value,
                Path = rel,
                NoEngineReferences = Regex.IsMatch(text, "\"noEngineReferences\"\\s*:\\s*true"),
                References = refs,
            };
        }
    }
}
