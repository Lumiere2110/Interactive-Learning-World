using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Study
{
    /// <summary>記録の種類：練習問題・予測・実験（値を変えた）。</summary>
    public enum StudyKind { Exercise, Prediction, Experiment }

    /// <summary>何についての記録か（教材・種類・問題の種類）。予測と実験は問題の種類が空。</summary>
    public readonly struct StudyKey : IEquatable<StudyKey>
    {
        public StudyKey(string lesson, StudyKind kind, string item)
        {
            if (string.IsNullOrEmpty(lesson)) throw new ArgumentException("教材の ID が空。", nameof(lesson));
            Lesson = lesson; Kind = kind; Item = item ?? "";
        }

        public string Lesson { get; }
        public StudyKind Kind { get; }
        public string Item { get; }

        public bool Equals(StudyKey o) => Lesson == o.Lesson && Kind == o.Kind && Item == o.Item;
        public override bool Equals(object obj) => obj is StudyKey k && Equals(k);
        public override int GetHashCode() => (Lesson.GetHashCode() * 397 ^ Item.GetHashCode()) * 397 ^ (int)Kind;
        public override string ToString() => Lesson + "/" + Kind + "/" + Item;
    }

    /// <summary>1 回の答え（練習問題の最初の答え合わせ、または予測を確かめた結果）。</summary>
    public sealed class StudyEvent
    {
        public const int MaxMistake = 200;

        public StudyEvent(DateTimeOffset at, StudyKey key, bool correct, string mistake = null, int hints = 0)
        {
            if (key.Kind == StudyKind.Experiment) throw new ArgumentException("実験は回数だけを日ごとに数える。", nameof(key));
            if (hints < 0) throw new ArgumentOutOfRangeException(nameof(hints));
            // 秒より細かい時刻は保存しない（読み直しても同じ記録になるように）
            At = new DateTimeOffset(at.Year, at.Month, at.Day, at.Hour, at.Minute, at.Second, at.Offset);
            Key = key; Correct = correct; Hints = hints;
            Mistake = correct || string.IsNullOrEmpty(mistake) ? null : mistake.Length > MaxMistake ? mistake.Substring(0, MaxMistake) : mistake;
        }

        public DateTimeOffset At { get; }
        /// <summary>解いた所の時計での日付。</summary>
        public DateTime Date => At.Date;
        public StudyKey Key { get; }
        public bool Correct { get; }
        /// <summary>どのよくある間違いか（分かるときだけ）。</summary>
        public string Mistake { get; }
        /// <summary>答えるまでに見たヒントの数。</summary>
        public int Hints { get; }
        /// <summary>ヒントなしで正解した。</summary>
        public bool Clean => Correct && Hints == 0;

        public bool SameAs(StudyEvent o) => At == o.At && Key.Equals(o.Key) && Correct == o.Correct && Mistake == o.Mistake && Hints == o.Hints;
    }

    /// <summary>1 日分のまとめ。</summary>
    public sealed class StudyDay
    {
        private readonly Dictionary<string, int> mistakes = new Dictionary<string, int>(StringComparer.Ordinal);

        public StudyDay(DateTime date, StudyKey key, int attempts = 0, int correct = 0, int clean = 0, int hints = 0)
        {
            if (attempts < 0 || correct < 0 || clean < 0 || hints < 0 || correct > attempts || clean > correct)
                throw new ArgumentOutOfRangeException(nameof(attempts), "0 ≤ ヒントなしの正解 ≤ 正解 ≤ 回数 であること（" + clean + "/" + correct + "/" + attempts + "）。");
            Date = date.Date; Key = key; Attempts = attempts; Correct = correct; Clean = clean; Hints = hints;
        }

        public DateTime Date { get; }
        public StudyKey Key { get; }
        public int Attempts { get; private set; }
        public int Correct { get; private set; }
        /// <summary>ヒントなしの正解。</summary>
        public int Clean { get; private set; }
        public int Hints { get; private set; }
        public IReadOnlyDictionary<string, int> Mistakes => mistakes;

        internal void Add(StudyEvent e)
        {
            Attempts++;
            if (e.Correct) Correct++;
            if (e.Clean) Clean++;
            Hints += e.Hints;
            AddMistake(e.Mistake, 1);
        }

        internal void Add(StudyDay d)
        {
            Attempts += d.Attempts; Correct += d.Correct; Clean += d.Clean; Hints += d.Hints;
            foreach (var m in d.mistakes) AddMistake(m.Key, m.Value);
        }

        internal void AddMistake(string text, int count)
        {
            if (text == null) return;
            mistakes.TryGetValue(text, out var n);
            mistakes[text] = n + count;
        }

        internal void Count() => Attempts++;
    }

    /// <summary>
    /// 学習の履歴（設計：docs/PLATFORM_DESIGN.md §8）。進み具合（ILW.Save の progress.json）とは別に持つ。
    /// 新しい答えは 1 回ずつ、古い答えは日ごとのまとめで持ち、大きくなりすぎないようにする。
    /// </summary>
    public sealed class StudyLog
    {
        /// <summary>この日数より古い答えは、日ごとにまとめる。</summary>
        public const int KeepDays = 30;
        /// <summary>1 回ずつ持つ答えの数の上限（超えたら古い順にまとめる）。</summary>
        public const int MaxEvents = 2000;
        /// <summary>問題の種類ごとに、いちばん新しいこの数だけは古くてもまとめない（理解の判定に使う）。</summary>
        public const int KeepLast = 5;

        private List<StudyEvent> events = new List<StudyEvent>();
        private readonly Dictionary<(DateTime, StudyKey), StudyDay> days = new Dictionary<(DateTime, StudyKey), StudyDay>();

        /// <summary>1 回ずつの記録（古い順）。</summary>
        public IReadOnlyList<StudyEvent> Events => events;
        /// <summary>日ごとにまとめた分（日付順。<see cref="Events"/> とは重ならない）。</summary>
        public IEnumerable<StudyDay> Days => days.Values.OrderBy(d => d.Date).ThenBy(d => d.Key.ToString(), StringComparer.Ordinal);
        public bool IsEmpty => events.Count == 0 && days.Count == 0;

        public void Add(StudyEvent e)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));
            // 時計を戻したときも古い順に並ぶように入れる
            var i = events.Count;
            while (i > 0 && events[i - 1].At > e.At) i--;
            events.Insert(i, e);
        }

        /// <summary>実験で値を変えた（回数だけ数える）。</summary>
        public void AddExperiment(string lesson, DateTime date) => Day(date.Date, new StudyKey(lesson, StudyKind.Experiment, "")).Count();

        internal void AddDay(StudyDay d) => Day(d.Date, d.Key).Add(d);

        private StudyDay Day(DateTime date, StudyKey key)
        {
            if (!days.TryGetValue((date, key), out var d)) days[(date, key)] = d = new StudyDay(date, key);
            return d;
        }

        /// <summary>1 回ずつの記録も合わせた、日ごとの合計（日付順）。</summary>
        public IReadOnlyList<StudyDay> Totals()
        {
            var all = new StudyLog();
            foreach (var d in days.Values) all.AddDay(d);
            foreach (var e in events) all.Day(e.Date, e.Key).Add(e);
            return all.Days.ToList();
        }

        /// <summary>古い答えを日ごとにまとめる。合計は変わらない。</summary>
        public void Compact(DateTime today)
        {
            var limit = today.Date.AddDays(-KeepDays);
            var left = events.GroupBy(e => e.Key).ToDictionary(g => g.Key, g => g.Count());
            var over = events.Count - MaxEvents;
            var kept = new List<StudyEvent>();
            foreach (var e in events)
            {
                if ((e.Date < limit || over > 0) && left[e.Key] > KeepLast)
                {
                    left[e.Key]--;
                    over--;
                    Day(e.Date, e.Key).Add(e);
                }
                else kept.Add(e);
            }
            events = kept;
        }

        /// <summary>
        /// 書き出した履歴を足す。同じ答えは 2 回数えない。
        /// 同じ日・同じ問題の種類がどちらかでまとめてあるときは、1 回ずつ比べられないので、回数の多い方だけを使う。
        /// </summary>
        public void Merge(StudyLog other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            var mine = Parts();
            var theirs = other.Parts();
            events = new List<StudyEvent>();
            days.Clear();
            foreach (var k in mine.Keys.Union(theirs.Keys))
            {
                mine.TryGetValue(k, out var a);
                theirs.TryGetValue(k, out var b);
                if (a == null || b == null || a.Day != null || b.Day != null)
                {
                    var use = a == null ? b : b == null ? a : b.Attempts > a.Attempts ? b : a;
                    if (use.Day != null) AddDay(use.Day);
                    foreach (var e in use.Events) Add(e);
                    continue;
                }
                foreach (var e in a.Events) Add(e);
                // 同じ秒に同じ答えが 2 つあることもあるので、数で比べて足りない分だけ足す
                var rest = a.Events.ToList();
                foreach (var e in b.Events)
                {
                    var i = rest.FindIndex(e.SameAs);
                    if (i >= 0) rest.RemoveAt(i);
                    else Add(e);
                }
            }
        }

        private sealed class Part
        {
            public StudyDay Day;
            public readonly List<StudyEvent> Events = new List<StudyEvent>();
            public int Attempts => (Day?.Attempts ?? 0) + Events.Count;
        }

        private Dictionary<(DateTime, StudyKey), Part> Parts()
        {
            var map = new Dictionary<(DateTime, StudyKey), Part>();
            foreach (var d in days) map[d.Key] = new Part { Day = d.Value };
            foreach (var e in events)
            {
                if (!map.TryGetValue((e.Date, e.Key), out var p)) map[(e.Date, e.Key)] = p = new Part();
                p.Events.Add(e);
            }
            return map;
        }
    }
}
