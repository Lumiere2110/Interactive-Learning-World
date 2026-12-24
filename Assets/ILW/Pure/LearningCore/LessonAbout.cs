using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Learning.Core
{
    /// <summary>出典（名前・場所・確かめた日）。</summary>
    public sealed class LessonSource
    {
        public LessonSource(string name, string url, string checkedOn)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Url = url;
            Checked = checkedOn ?? throw new ArgumentNullException(nameof(checkedOn));
        }

        public string Name { get; }
        /// <summary>Web の場所（本などで無ければ null）。</summary>
        public string Url { get; }
        /// <summary>内容を確かめた日（yyyy-MM-dd）。</summary>
        public string Checked { get; }
    }

    /// <summary>
    /// 教材そのものについての情報：更新日・出典・前提と関係する教材・簡略化した点（設計：docs/PLATFORM_DESIGN.md §8）。
    /// 2026-12-25 より前の教材データには無くてもよい。新しい教材では必ず書く（テストで確かめる）。
    /// </summary>
    public sealed class LessonAbout
    {
        public LessonAbout(string updated, string asOf, IEnumerable<LessonSource> sources,
            IEnumerable<LessonId> prerequisites, IEnumerable<LessonId> related, IEnumerable<string> simplifications)
        {
            Updated = updated ?? throw new ArgumentNullException(nameof(updated));
            AsOf = asOf;
            Sources = (sources ?? throw new ArgumentNullException(nameof(sources))).ToList().AsReadOnly();
            Prerequisites = (prerequisites ?? throw new ArgumentNullException(nameof(prerequisites))).ToList().AsReadOnly();
            Related = (related ?? throw new ArgumentNullException(nameof(related))).ToList().AsReadOnly();
            Simplifications = (simplifications ?? throw new ArgumentNullException(nameof(simplifications))).ToList().AsReadOnly();
        }

        /// <summary>内容を最後に直した日（yyyy-MM-dd）。</summary>
        public string Updated { get; }
        /// <summary>法令・規格など、変わる内容がいつの時点のものか（yyyy-MM-dd。無ければ null）。</summary>
        public string AsOf { get; }
        public IReadOnlyList<LessonSource> Sources { get; }
        /// <summary>先に学ぶ教材。</summary>
        public IReadOnlyList<LessonId> Prerequisites { get; }
        /// <summary>関係する教材。</summary>
        public IReadOnlyList<LessonId> Related { get; }
        /// <summary>現実より簡単にした点。</summary>
        public IReadOnlyList<string> Simplifications { get; }
    }
}
