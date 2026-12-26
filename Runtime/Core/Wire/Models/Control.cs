using Fomoxa;

namespace Fomoxa.Relay.Wire
{
    [Network]
    [Codec("wire")]
    public class PeerJoined
    {
        [Network("u16")]
        [Codec("wire")]
        public ushort Peer { get; set; }

        [Network("string")]
        [Codec("wire")]
        public string DeviceId { get; set; } = "";

        [Network("string")]
        [Codec("wire")]
        public string UserId { get; set; } = "";

        [Network("string")]
        [Codec("wire")]
        public string PartyId { get; set; } = "";
    }

    [Network]
    [Codec("wire")]
    public class PeerLeft
    {
        [Network("u16")]
        [Codec("wire")]
        public ushort Peer { get; set; }

        [Network("u8")]
        [Codec("wire")]
        public byte Reason { get; set; }
    }

    [Network]
    [Codec("wire")]
    public class RoomClosed
    {
        [Network("u16")]
        [Codec("wire")]
        public ushort Code { get; set; }
    }

    [Network]
    [Codec("wire")]
    public class Refused
    {
        [Network("u16")]
        [Codec("wire")]
        public ushort Code { get; set; }
    }

    [Network]
    [Codec("wire")]
    public class Kick
    {
        [Network("u16")]
        [Codec("wire")]
        public ushort Peer { get; set; }
    }

    [Network]
    [Codec("wire")]
    public class Ping
    {
    }

    [Network]
    [Codec("wire")]
    public class Pong
    {
    }
    [Network]
    [Codec("wire")]
    public class Ban
    {
        [Network("string")]
        [Codec("wire")]
        public string DeviceId { get; set; } = "";
    }
    [Network]
    [Codec("wire")]
    public class DirectOffer
    {
        [Network("u64")]
        [Codec("wire")]
        public ulong SessionId { get; set; }

        [Network("u16")]
        [Codec("wire")]
        public ushort NatPort { get; set; }
    }

    [Network]
    [Codec("wire")]
    public class DirectReady
    {
        [Network("u64")]
        [Codec("wire")]
        public ulong Stamp { get; set; }

        [Network("string")]
        [Codec("wire")]
        public string LocalAddress { get; set; } = "";
    }

    [Network]
    [Codec("wire")]
    public class DirectKey
    {
        [Network("u16")]
        [Codec("wire")]
        public ushort Peer { get; set; }

        [Network("u32")]
        [Codec("wire")]
        public uint Epoch { get; set; }

        [Network("bytes")]
        [Codec("wire")]
        public byte[] Key { get; set; } = System.Array.Empty<byte>();

        [Network("string")]
        [Codec("wire")]
        public string Address { get; set; } = "";

        [Network("string")]
        [Codec("wire")]
        public string LocalAddress { get; set; } = "";
    }

    [Network]
    [Codec("wire")]
    public class DirectKeyReceived
    {
        [Network("u16")]
        [Codec("wire")]
        public ushort Peer { get; set; }

        [Network("u32")]
        [Codec("wire")]
        public uint Epoch { get; set; }
    }

    [Network]
    [Codec("wire")]
    public class DirectClosed
    {
    }

    [Network]
    [Codec("wire")]
    public class DirectProbe
    {
        [Network("u64")]
        [Codec("wire")]
        public ulong Stamp { get; set; }

        [Network("u32")]
        [Codec("wire")]
        public uint NodeRttMs { get; set; }

        [Network("bytes")]
        [Codec("wire")]
        public byte[] Padding { get; set; } = System.Array.Empty<byte>();
    }

    [Network]
    [Codec("wire")]
    public class DirectProbeAnswer
    {
        [Network("u64")]
        [Codec("wire")]
        public ulong Stamp { get; set; }
    }
    [Network]
    [Codec("wire")]
    public class DirectReport
    {
        [Network("u8")]
        [Codec("wire")]
        public byte Platform { get; set; }

        [Network("u8")]
        [Codec("wire")]
        public byte Result { get; set; }

        [Network("u32")]
        [Codec("wire")]
        public uint OpeningMs { get; set; }

        [Network("u32")]
        [Codec("wire")]
        public uint DirectRttMs { get; set; }

        [Network("u32")]
        [Codec("wire")]
        public uint RelayRttMs { get; set; }

        [Network("u32")]
        [Codec("wire")]
        public uint SilentFalls { get; set; }

        [Network("u32")]
        [Codec("wire")]
        public uint SlowFalls { get; set; }
    }
    [Network]
    [Codec("wire")]
    public class BackupPart
    {
        [Network("u32")]
        [Codec("wire")]
        public uint Number { get; set; }

        [Network("u16")]
        [Codec("wire")]
        public ushort Index { get; set; }

        [Network("u16")]
        [Codec("wire")]
        public ushort Count { get; set; }

        [Network("bytes")]
        [Codec("wire")]
        public byte[] Data { get; set; } = System.Array.Empty<byte>();
    }
    [Network]
    [Codec("wire")]
    public class BackupPartReceived
    {
        [Network("u32")]
        [Codec("wire")]
        public uint Number { get; set; }

        [Network("u16")]
        [Codec("wire")]
        public ushort Index { get; set; }
    }
    [Network]
    [Codec("wire")]
    public class BackupWanted
    {
        [Network("u16")]
        [Codec("wire")]
        public ushort Index { get; set; }
    }
    [Network]
    [Codec("wire")]
    public class RoomReady
    {
    }
}
