using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Info.Security
{
    /// <summary>架空の学校のログの 1 行。</summary>
    public sealed class LogLine
    {
        public LogLine(string time, string user, string device, string what, bool success) { Time = time; User = user; Device = device; What = what; Success = success; }
        public string Time { get; }
        public string User { get; }
        public string Device { get; }
        public string What { get; }
        public bool Success { get; }

        /// <summary>同じ端末で、ログインの失敗が need 回以上続いた後に成功した端末。</summary>
        public static IReadOnlyList<string> Suspicious(IEnumerable<LogLine> log, int need) => log.Where(l => l.What == "ログイン").GroupBy(l => l.Device).Where(g =>
        {
            var run = 0;
            foreach (var l in g) { if (l.Success) { if (run >= need) return true; run = 0; } else run++; }
            return false;
        }).Select(g => g.Key).ToArray();
    }

    /// <summary>見つけて止めるまでに、影響を受ける端末の数（1 時間に決まった台数ずつ広がるモデル）。</summary>
    public static class Spread
    {
        public static int Affected(int all, int perHour, int hours) => System.Math.Min(all, 1 + perHour * hours);
    }

    /// <summary>控え（バックアップ）の計画。時間の単位は時間。</summary>
    public sealed class RecoveryPlan
    {
        public RecoveryPlan(int interval, int restore, int rpo, int rto) { Interval = interval; Restore = restore; Rpo = rpo; Rto = rto; }
        public int Interval { get; }
        public int Restore { get; }
        public int Rpo { get; }
        public int Rto { get; }
        /// <summary>一番悪いときに失うデータは、間隔のぶん。</summary>
        public bool MeetsPoint => Interval <= Rpo;
        public bool MeetsTime => Restore <= Rto;
    }

    public enum Disaster { DiskFailure, Fire, ConnectedRewrite }

    /// <summary>データの置き方：合計の数（本番も含む）、媒体の種類、離れた場所の数、普段は切り離してある数。</summary>
    public sealed class CopyPlan
    {
        public CopyPlan(int copies, int media, int away, int offline) { Copies = copies; Media = System.Math.Min(media, copies); Away = System.Math.Min(away, copies - 1); Offline = System.Math.Min(offline, copies - 1); }
        public int Copies { get; }
        public int Media { get; }
        public int Away { get; }
        public int Offline { get; }
        public bool ThreeTwoOne => Copies >= 3 && Media >= 2 && Away >= 1;
        /// <summary>起きた後に残る数。</summary>
        public int Left(Disaster d) => d == Disaster.DiskFailure ? Copies - 1 : d == Disaster.Fire ? Away : Offline;
    }
}
