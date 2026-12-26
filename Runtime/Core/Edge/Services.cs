using Fomoxa.Rpc;

namespace Fomoxa.Relay.Edge.Services
{
    [Service("EdgeAuthentication")]
    internal partial interface IEdgeAuthentication
    {
        [Unary(Details = new[] { typeof(RelayFailure) })]
        void Authenticate(EdgeAuth request);
    }

    [Service("Edge")]
    internal partial interface IEdge
    {
        [Unary(Idempotent = true, Details = new[] { typeof(RelayFailure) })]
        AboutResponse About(AboutRequest request);

        [Unary(Details = new[] { typeof(RelayFailure) })]
        SignInResponse SignIn(SignInRequest request);

        [ServerStream(Details = new[] { typeof(RelayFailure) })]
        void SignInAs(ItemStream<SignInResponse> stream, SignInAsRequest request);

        [ServerStream(Details = new[] { typeof(RelayFailure) })]
        void Link(ItemStream<LinkedProviders> stream, LinkRequest request);

        [Unary(Details = new[] { typeof(RelayFailure) })]
        LinkedProviders Unlink(UnlinkRequest request);

        [Unary(Details = new[] { typeof(RelayFailure) })]
        void SignOutEverywhere(SignOutEverywhereRequest request);

        [Unary(Details = new[] { typeof(RelayFailure) })]
        void DeleteAccount(DeleteAccountRequest request);

        [Unary(Details = new[] { typeof(RelayFailure) })]
        CreateRoomResponse CreateRoom(CreateRoomRequest request);

        [Unary(Details = new[] { typeof(RelayFailure) })]
        CreateRoomResponse TakeOverRoom(TakeOverRoomRequest request);

        [Unary(Details = new[] { typeof(RelayFailure) })]
        JoinRoomResponse JoinRoom(JoinRoomRequest request);

        [Unary(Details = new[] { typeof(RelayFailure) })]
        JoinRoomResponse JoinRoomById(JoinRoomByIdRequest request);

        [Unary(Idempotent = true, Details = new[] { typeof(RelayFailure) })]
        ListRoomsResponse ListRooms(ListRoomsRequest request);

        [Unary(Details = new[] { typeof(RelayFailure) })]
        QuickJoinResponse QuickJoin(QuickJoinRequest request);

        [Unary(Details = new[] { typeof(RelayFailure) })]
        SetRoomPropertiesResponse SetRoomProperties(SetRoomPropertiesRequest request);

        [Unary(Details = new[] { typeof(RelayFailure) })]
        EnqueueResponse Enqueue(EnqueueRequest request);

        [ServerStream(Details = new[] { typeof(RelayFailure) })]
        void WatchTicket(ItemStream<MatchFound> stream, WatchTicketRequest request);

        [Unary(Details = new[] { typeof(RelayFailure) })]
        PartyJoined CreateParty(CreatePartyRequest request);

        [Unary(Details = new[] { typeof(RelayFailure) })]
        PartyJoined JoinParty(JoinPartyRequest request);

        [Unary(Details = new[] { typeof(RelayFailure) })]
        void LeaveParty(LeavePartyRequest request);

        [ServerStream(Details = new[] { typeof(RelayFailure) })]
        void WatchParty(ItemStream<PartyState> stream, WatchPartyRequest request);

        [Unary(Details = new[] { typeof(RelayFailure) })]
        StartPartySearchResponse StartPartySearch(StartPartySearchRequest request);

        [Unary(Details = new[] { typeof(RelayFailure) })]
        void StopPartySearch(StopPartySearchRequest request);
    }
}
