using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Relay.Edge;

namespace Fomoxa.Relay.Transports
{
    internal sealed class PartyPlace
    {
        private readonly TaskCompletionSource<bool> entered = new TaskCompletionSource<bool>();
        private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        private readonly CancellationToken entering;
        private PartyState? arrived;

        public PartyPlace(CancellationToken entering)
        {
            this.entering = entering;
            Cancellation = cancellation.Token;
        }

        public string MemberKey { get; } = Guid.NewGuid().ToString("N");

        public Task<PartyJoined> Asked { get; set; } = null!;

        public PartyJoined? Joined { get; set; }

        public Task? Lost { get; set; }

        public PartyState? State { get; private set; }

        public uint FollowedSearch { get; set; }

        public Task<RelayRoom>? Match { get; set; }

        public Task Entered => entered.Task;

        public CancellationToken Cancellation { get; }

        public bool IsGivenUp => !entered.Task.IsCompleted && entering.IsCancellationRequested;

        public bool IsSearching => State?.SearchState == (byte)PartySearchState.Searching;

        public void See(PartyState state) => arrived = state;

        public bool TakeNews()
        {
            PartyState? news = arrived;
            arrived = null;
            if (news == null || (State != null && AreSame(State, news)))
            {
                return false;
            }

            State = news;
            return true;
        }

        public void Enter() => entered.TrySetResult(true);

        public void Refuse(RelayError error)
        {
            Close();
            entered.TrySetException(new RelayException(error));
        }

        public void Cancel()
        {
            Close();
            entered.TrySetCanceled();
        }

        private static bool AreSame(PartyState one, PartyState other) =>
            (one.Search, one.SearchState, one.Queue) == (other.Search, other.SearchState, other.Queue)
            && one.Members.Select(Shown).SequenceEqual(other.Members.Select(Shown));

        private static (string, string, bool, bool) Shown(PartyMember member) =>
            (member.Name, member.UserId, member.Leader, member.You);

        private void Close()
        {
            cancellation.Cancel();
            cancellation.Dispose();
        }
    }
}
