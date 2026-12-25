using System.Collections.Generic;
using Fomoxa;

namespace Fomoxa.Relay.Edge
{
    [Network]
    [Codec("rpc")]
    public class AboutRequest
    {
    }

    [Network]
    [Codec("rpc")]
    public class AboutResponse
    {
        [Network("string")]
        [Codec("rpc")]
        public string ServerVersion { get; set; } = "";

        [Network("Array<RelayRegion>")]
        [Codec("rpc")]
        public List<RelayRegion> Regions { get; set; } = new List<RelayRegion>();
    }

    [Network]
    [Codec("rpc")]
    public class RelayRegion
    {
        [Network("string")]
        [Codec("rpc")]
        public string Name { get; set; } = "";

        [Network("Array<RegionNode>")]
        [Codec("rpc")]
        public List<RegionNode> Nodes { get; set; } = new List<RegionNode>();
    }

    [Network]
    [Codec("rpc")]
    public class RegionNode
    {
        [Network("string")]
        [Codec("rpc")]
        public string Address { get; set; } = "";

        [Network("u16")]
        [Codec("rpc")]
        public ushort Port { get; set; }

        [Network("string")]
        [Codec("rpc")]
        public string WebSocketUrl { get; set; } = "";
    }
}
