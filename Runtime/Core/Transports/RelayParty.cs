using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Relay.Edge;

namespace Fomoxa.Relay.Transports
{
    public enum PartySearchState : byte
    {
        None,
        Searching,
        Matched,
        Cancelled,
        PlayerLeft,
        PlayerJoined,
        PlayerMissing,
        NoRoom,
        NoMatch,
    }

    public sealed class RelayParty
    {
        public const int MaxMembers = 8;

        private static readonly IReadOnlyList<RelayPartyMember> Nobody = Array.Empty<RelayPartyMember>();

        private readonly RelayTransportFactory factory;
        private readonly RelayRooms rooms;
        private PartyPlace? place;

        internal RelayParty(RelayTransportFactory factory, RelayRooms rooms)
        {
            this.factory = factory;
            this.rooms = rooms;
        }

        public event Action? Changed;

        public event Action<RelayError>? Lost;

        public event Action<Task<RelayRoom>>? SearchStarted;

        public Func<string, IEnumerable<RoomProperty>>? Attributes { get; set; }

        public bool IsInParty => place?.State != null;

        public bool IsLeader => Members.Any(member => member.IsYou && member.IsLeader);

        public IReadOnlyList<RelayPartyMember> Members { get; private set; } = Nobody;

        public string Code => IsInParty ? place!.Joined!.PartyCode : "";

        public string PartyId => IsInParty ? place!.Joined!.PartyId : "";

        public RelayInvitation? Invitation => IsInParty ? new RelayInvitation(place!.Joined!.Invitation) : null;

        public PartySearchState Search => (PartySearchState)(place?.State?.SearchState ?? 0);

        public string Queue => place?.State?.Queue ?? "";

        public Task Create(string name = "", CancellationToken cancellation = default) =>
            Enter(entering => factory.Edge.CreateParty(new CreatePartyRequest { MemberKey = entering.MemberKey, Name = name ?? "" }, entering.Cancellation), cancellation);

        public Task Join(string invitationOrCode, string name = "", CancellationToken cancellation = default)
        {
            if (string.IsNullOrWhiteSpace(invitationOrCode))
            {
                throw new ArgumentException("joining a party needs its invitation or its code", nameof(invitationOrCode));
            }

            string party = invitationOrCode.Trim();
            if (RelayInvitation.TryRead(party, out RelayInvitation? invitation))
            {
                if (!invitation.IsToParty)
                {
                    return Task.FromException(new RelayException(new RelayError(RelayErrorCode.InvalidRequest, "this invitation is to a room, not to a party")));
                }

                party = invitation.Id;
            }

            return Enter(entering => factory.Edge.JoinParty(new JoinPartyRequest { Party = party, MemberKey = entering.MemberKey, Name = name ?? "" }, entering.Cancellation), cancellation);
        }

        public Task Leave()
        {
            PartyPlace? left = place;
            if (left == null)
            {
                return Task.CompletedTask;
            }

            bool wasIn = IsInParty;
            Forget();
            left.Cancel();
            Task leaving = left.Joined == null
                ? Task.CompletedTask
                : factory.Edge.LeaveParty(new LeavePartyRequest { Invitation = left.Joined.Invitation, MemberKey = left.MemberKey });
            StopMatch(left);
            if (wasIn)
            {
                Changed?.Invoke();
            }

            return leaving;
        }

        public Task StartSearch(string queue = RelayMatchmaking.DefaultQueue, CancellationToken cancellation = default)
        {
            if (string.IsNullOrEmpty(queue))
            {
                throw new ArgumentException("matchmaking needs the name of a queue", nameof(queue));
            }

            if (!IsLeader)
            {
                throw new InvalidOperationException(IsInParty ? "only the leader of the party starts a search" : "this game is not in a party; call Create or Join first");
            }

            rooms.RequireReadyForMatch(place!.Match);
            var request = new StartPartySearchRequest { Invitation = place.Joined!.Invitation, MemberKey = place.MemberKey, Queue = queue };
            return factory.Edge.StartPartySearch(request, factory.Settings.Region, cancellation);
        }

        public Task StopSearch(CancellationToken cancellation = default) =>
            place?.IsSearching == true ? Stop(place, cancellation) : Task.CompletedTask;

        internal bool IsSearchingFor(Task<RelayRoom> match) =>
            place is { IsSearching: true } here && here.Match == match && here.State!.Search == here.FollowedSearch;

        internal void Tick()
        {
            PartyPlace? here = place;
            if (here == null)
            {
                return;
            }

            if (here.IsGivenUp)
            {
                Leave();
            }
            else if (here.Joined == null)
            {
                WatchWhenJoined(here);
            }
            else if (here.Lost!.IsCompleted)
            {
                Lose(here, RelayErrors.Of(here.Lost));
            }
            else
            {
                if (here.TakeNews())
                {
                    Members = here.State!.Members.Select(member => new RelayPartyMember(member)).ToArray();
                    here.Enter();
                    Changed?.Invoke();
                }

                if (here.State != null)
                {
                    FollowTheSearch(here, here.State);
                }
            }
        }

        internal void Dispose()
        {
            PartyPlace? left = place;
            Forget();
            left?.Cancel();
        }

        private Task Enter(Func<PartyPlace, Task<PartyJoined>> ask, CancellationToken cancellation)
        {
            if (place != null)
            {
                throw new InvalidOperationException("the game is already in a party or entering one; call Leave first");
            }

            var entering = new PartyPlace(cancellation);
            entering.Asked = ask(entering);
            place = entering;
            return entering.Entered;
        }

        private void WatchWhenJoined(PartyPlace here)
        {
            if (here.Asked.Status == TaskStatus.RanToCompletion)
            {
                here.Joined = here.Asked.Result;
                var request = new WatchPartyRequest { Invitation = here.Joined.Invitation, MemberKey = here.MemberKey };
                here.Lost = factory.Edge.WatchParty(request, here.See, here.Cancellation);
            }
            else if (here.Asked.IsCompleted)
            {
                Forget();
                here.Refuse(RelayErrors.Of(here.Asked));
            }
        }

        private void Lose(PartyPlace here, RelayError error)
        {
            bool wasIn = here.State != null;
            Forget();
            StopMatch(here);
            here.Refuse(error);
            if (wasIn)
            {
                Changed?.Invoke();
                Lost?.Invoke(error);
            }
        }

        private void FollowTheSearch(PartyPlace here, PartyState state)
        {
            bool isStopped = Search is PartySearchState.Cancelled or PartySearchState.PlayerLeft or PartySearchState.PlayerJoined or PartySearchState.PlayerMissing;
            bool isNew = here.IsSearching && state.Search != here.FollowedSearch;
            if (isStopped || isNew)
            {
                StopMatch(here);
            }

            if (place != here)
            {
                return;
            }

            if (isNew && rooms.IsFree)
            {
                here.FollowedSearch = state.Search;
                here.Match = FindMatch(here, state);
                SearchStarted?.Invoke(here.Match);
            }
            else if (here.Match?.IsCompleted == true)
            {
                bool hasFailed = here.Match.Status != TaskStatus.RanToCompletion;
                here.Match = null;
                if (hasFailed && here.IsSearching && state.Search == here.FollowedSearch)
                {
                    _ = Stop(here, default);
                }
            }
        }

        private Task<RelayRoom> FindMatch(PartyPlace here, PartyState state)
        {
            try
            {
                var ticket = new EnqueueRequest
                {
                    Queue = state.Queue,
                    Attributes = Attributes?.Invoke(state.Queue)?.ToList() ?? new List<RoomProperty>(),
                    Party = here.Joined!.Invitation,
                    MemberKey = here.MemberKey,
                    PartySearch = state.Search,
                };
                return rooms.FindMatch(ticket, true, here.Joined.PartyId, default);
            }
            catch (Exception failure)
            {
                return Task.FromException<RelayRoom>(failure);
            }
        }

        private void StopMatch(PartyPlace here)
        {
            Task<RelayRoom>? match = here.Match;
            here.Match = null;
            if (match != null)
            {
                rooms.StopMatch(match, new RelayError(RelayErrorCode.PartySearchStopped));
            }
        }

        private async Task Stop(PartyPlace here, CancellationToken cancellation)
        {
            var request = new StopPartySearchRequest { Invitation = here.Joined!.Invitation, MemberKey = here.MemberKey, Search = here.State!.Search };
            try
            {
                await factory.Edge.StopPartySearch(request, cancellation);
            }
            catch (RelayException refused) when (refused.Error.Code is RelayErrorCode.PartySearchStopped or RelayErrorCode.PartyNotFound)
            {
            }
        }

        private void Forget()
        {
            place = null;
            Members = Nobody;
        }
    }
}
