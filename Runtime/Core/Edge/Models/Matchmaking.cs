using System.Collections.Generic;
using Fomoxa;

namespace Fomoxa.Relay.Edge
{
    [Network]
    [Codec("rpc")]
    public class RegionPing
    {
        [Network("string")]
        [Codec("rpc")]
        public string Region { get; set; } = "";

        [Network("u32")]
        [Codec("rpc")]
        public uint PingMs { get; set; }
    }

    [Network]
    [Codec("rpc")]
    public class EnqueueRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string Queue { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string RoomToken { get; set; } = "";

        [Network("u8")]
        [Codec("rpc")]
        public byte Device { get; set; }

        [Network("Array<RoomProperty>")]
        [Codec("rpc")]
        public List<RoomProperty> Attributes { get; set; } = new List<RoomProperty>();

        [Network("Array<RegionPing>")]
        [Codec("rpc")]
        public List<RegionPing> RegionPings { get; set; } = new List<RegionPing>();

        [Network("bool")]
        [Codec("rpc")]
        public bool CanHost { get; set; }

        [Network("bool")]
        [Codec("rpc")]
        public bool HostChange { get; set; }

        [Network("string")]
        [Codec("rpc")]
        public string Party { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string MemberKey { get; set; } = "";

        [Network("u32")]
        [Codec("rpc")]
        public uint PartySearch { get; set; }
    }

    [Network]
    [Codec("rpc")]
    public class EnqueueResponse
    {
        [Network("string")]
        [Codec("rpc")]
        public string TicketId { get; set; } = "";
    }

    [Network]
    [Codec("rpc")]
    public class WatchTicketRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string TicketId { get; set; } = "";
    }

    [Network]
    [Codec("rpc")]
    public class MatchFound
    {
        [Network("bool")]
        [Codec("rpc")]
        public bool Host { get; set; }

        [Network("string")]
        [Codec("rpc")]
        public string RoomId { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string RoomCode { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string NodeAddress { get; set; } = "";

        [Network("u16")]
        [Codec("rpc")]
        public ushort NodePort { get; set; }

        [Network("string")]
        [Codec("rpc")]
        public string NodeWebSocketUrl { get; set; } = "";

        [Network("bytes")]
        [Codec("rpc")]
        public byte[] Grant { get; set; } = System.Array.Empty<byte>();

        [Network("string")]
        [Codec("rpc")]
        public string HostKey { get; set; } = "";
    }
}
