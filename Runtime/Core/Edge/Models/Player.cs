using System.Collections.Generic;
using Fomoxa;

namespace Fomoxa.Relay.Edge
{
    [Network]
    [Codec("rpc")]
    public class SignInRequest
    {
        [Network("bytes")]
        [Codec("rpc")]
        public byte[] DeviceKey { get; set; } = System.Array.Empty<byte>();
    }

    [Network]
    [Codec("rpc")]
    public class SignInResponse
    {
        [Network("string")]
        [Codec("rpc")]
        public string UserId { get; set; } = "";

        [Network("bytes")]
        [Codec("rpc")]
        public byte[] DeviceKey { get; set; } = System.Array.Empty<byte>();

        [Network("bytes")]
        [Codec("rpc")]
        public byte[] Ticket { get; set; } = System.Array.Empty<byte>();

        [Network("u32")]
        [Codec("rpc")]
        public uint TicketLifetimeMs { get; set; }

        [Network("Array<string>")]
        [Codec("rpc")]
        public List<string> Providers { get; set; } = new List<string>();
    }

    [Network]
    [Codec("rpc")]
    public class SignInAsRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string Provider { get; set; } = "";

        [Network("bytes")]
        [Codec("rpc")]
        public byte[] Credential { get; set; } = System.Array.Empty<byte>();

        [Network("string")]
        [Codec("rpc")]
        public string Nonce { get; set; } = "";

        [Network("bytes")]
        [Codec("rpc")]
        public byte[] DeviceKey { get; set; } = System.Array.Empty<byte>();
    }

    [Network]
    [Codec("rpc")]
    public class LinkRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string Provider { get; set; } = "";

        [Network("bytes")]
        [Codec("rpc")]
        public byte[] Credential { get; set; } = System.Array.Empty<byte>();

        [Network("string")]
        [Codec("rpc")]
        public string Nonce { get; set; } = "";
    }

    [Network]
    [Codec("rpc")]
    public class UnlinkRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string Provider { get; set; } = "";
    }

    [Network]
    [Codec("rpc")]
    public class LinkedProviders
    {
        [Network("Array<string>")]
        [Codec("rpc")]
        public List<string> Providers { get; set; } = new List<string>();

        [Network("bytes")]
        [Codec("rpc")]
        public byte[] Ticket { get; set; } = System.Array.Empty<byte>();

        [Network("u32")]
        [Codec("rpc")]
        public uint TicketLifetimeMs { get; set; }
    }

    [Network]
    [Codec("rpc")]
    public class SignOutEverywhereRequest
    {
    }

    [Network]
    [Codec("rpc")]
    public class DeleteAccountRequest
    {
    }
}
