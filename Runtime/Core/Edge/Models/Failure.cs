using Fomoxa;

namespace Fomoxa.Relay.Edge
{
    [Network]
    [Codec("rpc")]
    public class RelayFailure
    {
        [Network("u16")]
        [Codec("rpc")]
        public ushort Code { get; set; }

        [Network("string")]
        [Codec("rpc")]
        public string Message { get; set; } = "";

        [Network("u32")]
        [Codec("rpc")]
        public uint RetryAfterMs { get; set; }

        [Network("u64")]
        [Codec("rpc")]
        public ulong UntilUnixMs { get; set; }
    }
}
