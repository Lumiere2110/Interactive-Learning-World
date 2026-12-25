using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Info.Networks
{
    /// <summary>IPv4 アドレスとサブネットの計算（連続したマスク、CIDR）。</summary>
    public static class Ipv4
    {
        public static uint Address(int a, int b, int c, int d) => (uint)a << 24 | (uint)b << 16 | (uint)c << 8 | (uint)d;
        public static string Text(uint x) => (x >> 24) + "." + (x >> 16 & 255) + "." + (x >> 8 & 255) + "." + (x & 255);
        public static uint Mask(int prefix) => prefix == 0 ? 0 : uint.MaxValue << (32 - prefix);
        public static uint Network(uint address, int prefix) => address & Mask(prefix);
        public static uint Broadcast(uint address, int prefix) => address | ~Mask(prefix);
        /// <summary>機器に割り当てられる数（/8〜/30）。両端の 2 つは使わない。</summary>
        public static long Hosts(int prefix)
        {
            if (prefix < 0 || prefix > 30) throw new ArgumentOutOfRangeException(nameof(prefix));
            return (1L << (32 - prefix)) - 2;
        }
        public static bool SameNetwork(uint a, uint b, int prefix) => Network(a, prefix) == Network(b, prefix);
    }

    public sealed class Route
    {
        public Route(uint network, int prefix, string to) { Network = network; Prefix = prefix; To = to; }
        public uint Network { get; }
        public int Prefix { get; }
        public string To { get; }
        public bool Matches(uint address) => Ipv4.Network(address, Prefix) == Network;
        public string Text => Ipv4.Text(Network) + "/" + Prefix;

        /// <summary>最長一致：合う行のうち、プレフィックスが一番長い行（無ければ null）。</summary>
        public static Route Choose(IEnumerable<Route> table, uint address) => table.Where(r => r.Matches(address)).OrderByDescending(r => r.Prefix).FirstOrDefault();
    }

    /// <summary>TCP/IP でデータを送るときの、イーサネットのフレームへの分け方（オプションと最小の長さの詰め物は無し）。</summary>
    public sealed class Encapsulation
    {
        public const int Mtu = 1500, Ip = 20, Tcp = 20, Ethernet = 18, Mss = Mtu - Ip - Tcp;

        public Encapsulation(int data)
        {
            if (data < 1) throw new ArgumentOutOfRangeException(nameof(data));
            Data = data;
            Payloads = Enumerable.Range(0, (data + Mss - 1) / Mss).Select(i => System.Math.Min(Mss, data - i * Mss)).ToArray();
        }

        public int Data { get; }
        /// <summary>フレームごとの、運ぶデータの長さ。</summary>
        public IReadOnlyList<int> Payloads { get; }
        public int Frames => Payloads.Count;
        public int Total => Data + Frames * (Ip + Tcp + Ethernet);
        public double Efficiency => (double)Data / Total;
    }

    /// <summary>TCP のやり取りの 1 本の矢印。</summary>
    public sealed class Segment
    {
        public Segment(bool fromClient, string flags, long seq, long ack, int length, bool lost = false, bool again = false)
        { FromClient = fromClient; Flags = flags; Seq = seq; Ack = ack; Length = length; Lost = lost; Again = again; }
        public bool FromClient { get; }
        /// <summary>SYN・SYN-ACK・ACK・DATA。</summary>
        public string Flags { get; }
        public long Seq { get; }
        public long Ack { get; }
        public int Length { get; }
        public bool Lost { get; }
        public bool Again { get; }
    }

    /// <summary>接続を作り、同じ長さのデータを 3 つ送る。1 つ失われたときは、確認応答を見て送り直す。</summary>
    public static class TcpExchange
    {
        public const int Count = 3;
        /// <param name="lost">失われるデータの番号（1〜3。0 なら無し）。</param>
        public static IReadOnlyList<Segment> Run(long clientStart, long serverStart, int length, int lost)
        {
            var list = new List<Segment>
            {
                new Segment(true, "SYN", clientStart, 0, 0), new Segment(false, "SYN-ACK", serverStart, clientStart + 1, 0), new Segment(true, "ACK", clientStart + 1, serverStart + 1, 0),
            };
            var got = new HashSet<int>();
            // 続けて届いた所までの次の番号を返す
            long Next() { var n = 0; while (got.Contains(n + 1)) n++; return clientStart + 1 + (long)n * length; }
            for (var i = 1; i <= Count; i++)
            {
                list.Add(new Segment(true, "DATA", clientStart + 1 + (i - 1L) * length, serverStart + 1, length, i == lost));
                if (i == lost) continue;
                got.Add(i);
                list.Add(new Segment(false, "ACK", serverStart + 1, Next(), 0));
            }
            if (lost > 0)
            {
                list.Add(new Segment(true, "DATA", clientStart + 1 + (lost - 1L) * length, serverStart + 1, length, false, true));
                got.Add(lost);
                list.Add(new Segment(false, "ACK", serverStart + 1, Next(), 0));
            }
            return list;
        }
    }
}
