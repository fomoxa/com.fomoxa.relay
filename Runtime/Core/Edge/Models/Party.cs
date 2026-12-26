using System.Collections.Generic;
using Fomoxa;

namespace Fomoxa.Relay.Edge
{
    [Network]
    [Codec("rpc")]
    public class CreatePartyRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string MemberKey { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string Name { get; set; } = "";
    }

    [Network]
    [Codec("rpc")]
    public class JoinPartyRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string Party { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string MemberKey { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string Name { get; set; } = "";
    }

    [Network]
    [Codec("rpc")]
    public class PartyJoined
    {
        [Network("string")]
        [Codec("rpc")]
        public string Invitation { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string PartyCode { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string PartyId { get; set; } = "";
    }

    [Network]
    [Codec("rpc")]
    public class LeavePartyRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string Invitation { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string MemberKey { get; set; } = "";
    }

    [Network]
    [Codec("rpc")]
    public class WatchPartyRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string Invitation { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string MemberKey { get; set; } = "";
    }

    [Network]
    [Codec("rpc")]
    public class PartyMember
    {
        [Network("string")]
        [Codec("rpc")]
        public string Name { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string UserId { get; set; } = "";

        [Network("bool")]
        [Codec("rpc")]
        public bool Leader { get; set; }

        [Network("bool")]
        [Codec("rpc")]
        public bool You { get; set; }
    }

    [Network]
    [Codec("rpc")]
    public class PartyState
    {
        [Network("Array<PartyMember>")]
        [Codec("rpc")]
        public List<PartyMember> Members { get; set; } = new List<PartyMember>();

        [Network("u32")]
        [Codec("rpc")]
        public uint Search { get; set; }

        [Network("u8")]
        [Codec("rpc")]
        public byte SearchState { get; set; }

        [Network("string")]
        [Codec("rpc")]
        public string Queue { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string Region { get; set; } = "";
    }

    [Network]
    [Codec("rpc")]
    public class StartPartySearchRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string Invitation { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string MemberKey { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string Queue { get; set; } = "";

        [Network("Array<RegionPing>")]
        [Codec("rpc")]
        public List<RegionPing> RegionPings { get; set; } = new List<RegionPing>();
    }

    [Network]
    [Codec("rpc")]
    public class StartPartySearchResponse
    {
        [Network("u32")]
        [Codec("rpc")]
        public uint Search { get; set; }
    }

    [Network]
    [Codec("rpc")]
    public class StopPartySearchRequest
    {
        [Network("string")]
        [Codec("rpc")]
        public string Invitation { get; set; } = "";

        [Network("string")]
        [Codec("rpc")]
        public string MemberKey { get; set; } = "";

        [Network("u32")]
        [Codec("rpc")]
        public uint Search { get; set; }
    }
}
