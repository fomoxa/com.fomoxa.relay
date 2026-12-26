using Fomoxa;

namespace Fomoxa.Relay.Wire
{
    [Network]
    [Codec("wire")]
    public class RelayGrantData
    {
        [Network("string")]
        [Codec("wire")]
        public string AppId { get; set; } = "";

        [Network("string")]
        [Codec("wire")]
        public string RoomId { get; set; } = "";

        [Network("u8")]
        [Codec("wire")]
        public byte Role { get; set; }

        [Network("string")]
        [Codec("wire")]
        public string ReservationId { get; set; } = "";

        [Network("bool")]
        [Codec("wire")]
        public bool DirectAllowed { get; set; }

        [Network("string")]
        [Codec("wire")]
        public string DeviceId { get; set; } = "";

        [Network("string")]
        [Codec("wire")]
        public string HostGrantId { get; set; } = "";

        [Network("string")]
        [Codec("wire")]
        public string UserId { get; set; } = "";

        [Network("u16")]
        [Codec("wire")]
        public ushort MaxPlayers { get; set; }

        [Network("u32")]
        [Codec("wire")]
        public uint EmptyRoomMs { get; set; }

        [Network("u32")]
        [Codec("wire")]
        public uint SessionPacketsPerSecond { get; set; }

        [Network("u32")]
        [Codec("wire")]
        public uint SessionBytesPerSecond { get; set; }

        [Network("u32")]
        [Codec("wire")]
        public uint AppSessions { get; set; }

        [Network("bytes")]
        [Codec("wire")]
        public byte[] Lobby { get; set; } = System.Array.Empty<byte>();

        [Network("u64")]
        [Codec("wire")]
        public ulong LobbyVersion { get; set; }

        [Network("bool")]
        [Codec("wire")]
        public bool HostChange { get; set; }

        [Network("u32")]
        [Codec("wire")]
        public uint Generation { get; set; }

        [Network("string")]
        [Codec("wire")]
        public string PartyId { get; set; } = "";
    }
}
