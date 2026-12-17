using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace ILW.Tests.Pure.Architecture
{
    /// <summary>
    /// 画面に出す文字がすべて同梱の日本語フォント（Noto Sans JP）にあるか。
    /// Web 版（WebGL）では PC のフォントが使えないので、フォントに無い文字は表示されない（豆腐になる）。
    /// 調べる文字：教材データ（JSON）の全文と、コードの文字列（"…"）の中の文字。コメントは調べない。
    /// </summary>
    public class FontCoverageTests
    {
        private static string Root => AsmdefCatalog.FindProjectRoot();
        private static string FontPath => Path.Combine(Root, "Assets", "ILW", "Resources", "Fonts", "NotoSansJP-Regular.otf");

        /// <summary>OpenType の cmap 表（形式 4・12）から、フォントにある文字の一覧を読む。</summary>
        internal static HashSet<int> Glyphs(string path)
        {
            var b = File.ReadAllBytes(path);
            int U16(int o) => (b[o] << 8) | b[o + 1];
            long U32(int o) => ((long)b[o] << 24) | ((long)b[o + 1] << 16) | ((long)b[o + 2] << 8) | b[o + 3];
            var tables = U16(4);
            var cmap = -1;
            for (var i = 0; i < tables; i++)
            {
                var r = 12 + i * 16;
                if (b[r] == 'c' && b[r + 1] == 'm' && b[r + 2] == 'a' && b[r + 3] == 'p') cmap = (int)U32(r + 8);
            }
            if (cmap < 0) throw new InvalidDataException("cmap 表が無い。");
            var has = new HashSet<int>();
            var count = U16(cmap + 2);
            for (var i = 0; i < count; i++)
            {
                var off = cmap + (int)U32(cmap + 8 + i * 8);
                var format = U16(off);
                if (format == 12)
                {
                    var groups = U32(off + 12);
                    for (var k = 0; k < groups; k++)
                        for (var c = U32(off + 16 + k * 12); c <= U32(off + 20 + k * 12); c++) has.Add((int)c);
                }
                else if (format == 4)
                {
                    var seg = U16(off + 6) / 2;
                    for (var k = 0; k < seg; k++)
                    {
                        var end = U16(off + 14 + k * 2);
                        var start = U16(off + 16 + seg * 2 + k * 2);
                        for (var c = start; c <= end && c != 0xFFFF; c++) has.Add(c);
                    }
                }
            }
            return has;
        }

        private static IEnumerable<(int ch, string where)> UsedCharacters()
        {
            // 教材データ（キャンパスの教材と、ALGORITHM LAB の研究室・教材）
            // 表示する C のコード（コメントに日本語がある）も調べる
            var resources = Path.Combine(Root, "Assets", "ILW", "Resources");
            foreach (var f in Directory.GetFiles(resources, "*.json", SearchOption.AllDirectories)
                         .Concat(Directory.GetFiles(resources, "*.c.txt", SearchOption.AllDirectories)))
                foreach (var (c, i) in Chars(File.ReadAllText(f)))
                    yield return (c, Path.GetFileName(f));
            var literal = new Regex("\"(?:[^\"\\\\]|\\\\.)*\"");
            foreach (var dir in new[] { "Runtime", "Pure" })
                foreach (var f in Directory.GetFiles(Path.Combine(Root, "Assets", "ILW", dir), "*.cs", SearchOption.AllDirectories))
                    foreach (var line in File.ReadAllLines(f))
                    {
                        var code = line.TrimStart();
                        if (code.StartsWith("//")) continue;
                        var cut = code.IndexOf("//", StringComparison.Ordinal);
                        foreach (Match m in literal.Matches(code))
                        {
                            if (cut >= 0 && m.Index > cut && !code.Substring(0, cut).Contains("\"")) continue;
                            foreach (var (c, _) in Chars(m.Value)) yield return (c, Path.GetFileName(f));
                        }
                    }
        }

        private static IEnumerable<(int, int)> Chars(string s)
        {
            for (var i = 0; i < s.Length; i++)
            {
                var c = char.ConvertToUtf32(s, i);
                if (char.IsHighSurrogate(s[i])) i++;
                if (c >= 0x20 && c != 0xFEFF) yield return (c, i);
            }
        }

        [Test]
        public void 教材データとコードの文字列の文字はすべて同梱フォントにある()
        {
            Assert.IsTrue(File.Exists(FontPath), "同梱フォントが無い：" + FontPath);
            var glyphs = Glyphs(FontPath);
            Assert.Greater(glyphs.Count, 10000);
            var missing = UsedCharacters().Where(u => !glyphs.Contains(u.ch))
                .GroupBy(u => u.ch).Select(g => "U+" + g.Key.ToString("X4") + " " + char.ConvertFromUtf32(g.Key) + "（" + g.First().where + "）").ToList();
            CollectionAssert.IsEmpty(missing, "フォントに無い文字（Web 版で表示されない）：\n" + string.Join("\n", missing));
        }

        [Test]
        public void フォントのライセンスを一緒に置いている()
        {
            var license = Path.Combine(Root, "Assets", "ILW", "Resources", "Fonts", "NotoSansJP-OFL.txt");
            Assert.IsTrue(File.Exists(license));
            StringAssert.Contains("SIL Open Font License", File.ReadAllText(license));
        }
    }
}
