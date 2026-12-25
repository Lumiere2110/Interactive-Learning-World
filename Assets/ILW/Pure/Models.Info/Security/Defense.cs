using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Info.Security
{
    /// <summary>無作為に選んだパスワードを、全部順に試したときの計算。</summary>
    public static class PasswordSearch
    {
        public static double Count(int characters, int length) => System.Math.Pow(characters, length);
        /// <summary>平均で半分を試したところで当たるとした時間（秒）。</summary>
        public static double AverageSeconds(int characters, int length, double perSecond) => Count(characters, length) / 2 / perSecond;
    }

    /// <summary>権限の集まり：資源 r を読むのが 2r 桁目、書くのが 2r + 1 桁目。</summary>
    public static class Permissions
    {
        public const int Resources = 4;
        public static int Read(params int[] resources) => resources.Sum(r => 1 << 2 * r);
        public static int Write(params int[] resources) => resources.Sum(r => 2 << 2 * r);
        public static int Count(int set) { var n = 0; for (; set > 0; set &= set - 1) n++; return n; }
        /// <summary>役割は持っているが、仕事に要らない権限の数。</summary>
        public static int Extra(int role, int duty) => Count(role & ~duty);
        /// <summary>仕事に要るが、役割が持っていない権限の数。</summary>
        public static int Missing(int role, int duty) => Count(duty & ~role);
    }

    public enum Zone { Outside, Dmz, Inside }

    /// <summary>1 つの通信（どこからどこへ、宛先のポート）。</summary>
    public readonly struct Traffic
    {
        public Traffic(Zone from, Zone to, int port) { From = from; To = to; Port = port; }
        public Zone From { get; }
        public Zone To { get; }
        public int Port { get; }
    }

    /// <summary>ファイアウォールの規則。null は「どれでも」。</summary>
    public sealed class FirewallRule
    {
        public FirewallRule(Zone? from, Zone? to, int? port, bool allow) { From = from; To = to; Port = port; Allow = allow; }
        public Zone? From { get; }
        public Zone? To { get; }
        public int? Port { get; }
        public bool Allow { get; }
        public bool Matches(Traffic t) => (From ?? t.From) == t.From && (To ?? t.To) == t.To && (Port ?? t.Port) == t.Port;
        /// <summary>other に合う通信が、すべてこの規則にも合う。</summary>
        public bool Covers(FirewallRule other) => (From == null || From == other.From) && (To == null || To == other.To) && (Port == null || Port == other.Port);

        /// <summary>上から見て最初に合った規則の番号（無ければ −1）。null の行は飛ばす。</summary>
        public static int First(IReadOnlyList<FirewallRule> rules, Traffic t) { for (var i = 0; i < rules.Count; i++) if (rules[i] != null && rules[i].Matches(t)) return i; return -1; }
        /// <summary>どの規則にも合わなければ拒否。</summary>
        public static bool Allowed(IReadOnlyList<FirewallRule> rules, Traffic t) { var i = First(rules, t); return i >= 0 && rules[i].Allow; }
        /// <summary>上の 1 つの規則に隠れて、決して使われない行か。</summary>
        public static bool Hidden(IReadOnlyList<FirewallRule> rules, int row) => rules[row] != null && Enumerable.Range(0, row).Any(i => rules[i] != null && rules[i].Covers(rules[row]));
    }
}
