using System.Collections.Generic;
using Fomoxa;

namespace Fomoxa.Relay.Edge
{
    [Network]
    [Codec("rpc")]
    public class ListRoomsRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string Region { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string Filter { get; set; } = "";

        [Network("u16")]
        [Codec("rpc")]
        public ushort PageSize { get; set; }

        [Network("string")]
        [Codec("rpc")]
        public string After { get; set; } = "";
    }

    [Network]
    [Codec("rpc")]
    public class ListedRoom
    {
        [Network("string")]
        [Codec("rpc")]
        public string RoomId { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string Name { get; set; } = "";

        [Network("u16")]
        [Codec("rpc")]
        public ushort Players { get; set; }

        [Network("u16")]
        [Codec("rpc")]
        public ushort MaxPlayers { get; set; }

        [Network("bool")]
        [Codec("rpc")]
        public bool Open { get; set; }

        [Network("Array<RoomProperty>")]
        [Codec("rpc")]
        public List<RoomProperty> Properties { get; set; } = new List<RoomProperty>();

        [Network("bool")]
        [Codec("rpc")]
        public bool HostGranted { get; set; }
    }

    [Network]
    [Codec("rpc")]
    public class ListRoomsResponse
    {
        [Network("Array<ListedRoom>")]
        [Codec("rpc")]
        public List<ListedRoom> Rooms { get; set; } = new List<ListedRoom>();

        [Network("string")]
        [Codec("rpc")]
        public string Next { get; set; } = "";
    }

    [Network]
    [Codec("rpc")]
    public class QuickJoinRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string Region { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string Filter { get; set; } = "";

        [Network("bool")]
        [Codec("rpc")]
        public bool Create { get; set; }

        [Network("string")]
        [Codec("rpc")]
        public string RoomToken { get; set; } = "";

        [Network("RoomOptions")]
        [Codec("rpc")]
        public RoomOptions Options { get; set; } = new RoomOptions();

        [Network("bool")]
        [Codec("rpc")]
        public bool HostChange { get; set; }
    }

    [Network]
    [Codec("rpc")]
    public class QuickJoinResponse
    {
        [Network("bool")]
        [Codec("rpc")]
        public bool Created { get; set; }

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
    public class SetRoomPropertiesRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string RoomId { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string HostKey { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string Name { get; set; } = "";

        [Network("bool")]
        [Codec("rpc")]
        public bool Visible { get; set; }

        [Network("bool")]
        [Codec("rpc")]
        public bool Open { get; set; }

        [Network("Array<RoomProperty>")]
        [Codec("rpc")]
        public List<RoomProperty> Properties { get; set; } = new List<RoomProperty>();

        [Network("Array<string>")]
        [Codec("rpc")]
        public List<string> FilteredKeys { get; set; } = new List<string>();
    }

    [Network]
    [Codec("rpc")]
    public class SetRoomPropertiesResponse
    {
        [Network("u64")]
        [Codec("rpc")]
        public ulong Version { get; set; }
    }
}
