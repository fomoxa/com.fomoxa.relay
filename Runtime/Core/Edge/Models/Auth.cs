using Fomoxa;

namespace Fomoxa.Relay.Edge
{
    [Network]
    [Codec("rpc")]
    public class EdgeAuth
    {
        [Network("string")]
        [Codec("rpc")]
        public string AppId { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string SdkVersion { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string DeviceId { get; set; } = "";

        [Network("bytes")]
        [Codec("rpc")]
        public byte[] PlayerTicket { get; set; } = System.Array.Empty<byte>();
    }
}
