using System.Collections.Generic;
using Fomoxa;

namespace Fomoxa.Relay.Edge
{
    [Network]
    [Codec("rpc")]
    public class RoomProperty
    {
        public const byte Text = 1;
        public const byte Number = 2;
        public const byte Flag = 3;

        [Network("string")]
        [Codec("rpc")]
        public string Key { get; set; } = "";

        [Network("u8")]
        [Codec("rpc")]
        public byte Kind { get; set; }

        [Network("string")]
        [Codec("rpc")]
        public string TextValue { get; set; } = "";

        [Network("f64")]
        [Codec("rpc")]
        public double NumberValue { get; set; }

        [Network("bool")]
        [Codec("rpc")]
        public bool FlagValue { get; set; }
    }

    [Network]
    [Codec("rpc")]
    public class RoomOptions
    {
        public const ushort DefaultMaxPlayers = 16;
        public const uint DefaultEmptyRoomMs = 600_000;

        [Network("string")]
        [Codec("rpc")]
        public string Name { get; set; } = "";

        [Network("bool")]
        [Codec("rpc")]
        public bool Visible { get; set; } = true;

        [Network("bool")]
        [Codec("rpc")]
        public bool Open { get; set; } = true;

        [Network("u16")]
        [Codec("rpc")]
        public ushort MaxPlayers { get; set; } = DefaultMaxPlayers;

        [Network("Array<RoomProperty>")]
        [Codec("rpc")]
        public List<RoomProperty> Properties { get; set; } = new List<RoomProperty>();

        [Network("Array<string>")]
        [Codec("rpc")]
        public List<string> FilteredKeys { get; set; } = new List<string>();

        [Network("u32")]
        [Codec("rpc")]
        public uint EmptyRoomMs { get; set; } = DefaultEmptyRoomMs;
    }

    [Network]
    [Codec("rpc")]
    public class CreateRoomRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string RoomToken { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string Region { get; set; } = "";

        [Network("RoomOptions")]
        [Codec("rpc")]
        public RoomOptions Options { get; set; } = new RoomOptions();

        [Network("bool")]
        [Codec("rpc")]
        public bool HostChange { get; set; }
    }

    [Network]
    [Codec("rpc")]
    public class CreateRoomResponse
    {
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

    [Network]
    [Codec("rpc")]
    public class TakeOverRoomRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string RoomId { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string RoomToken { get; set; } = "";
    }

    [Network]
    [Codec("rpc")]
    public class JoinRoomRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string RoomCode { get; set; } = "";
    }

    [Network]
    [Codec("rpc")]
    public class JoinRoomByIdRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string RoomId { get; set; } = "";
    }

    [Network]
    [Codec("rpc")]
    public class JoinRoomResponse
    {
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
    }
}
