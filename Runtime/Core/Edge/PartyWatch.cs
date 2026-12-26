using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Relay.Edge.Services;
using Fomoxa.Rpc;
using Fomoxa.Rpc.Net;

namespace Fomoxa.Relay.Edge
{
    internal sealed class PartyWatch : EdgeCall
    {
        private readonly WatchPartyRequest request;
        private readonly Action<PartyState> seen;
        private readonly TimeSpan watchTimeout;
        private readonly TaskCompletionSource<bool> answer = new TaskCompletionSource<bool>();

        public PartyWatch(WatchPartyRequest request, Action<PartyState> seen, TimeSpan watchTimeout, TimeSpan givesUpAt, CancellationToken cancellation)
            : base(givesUpAt, cancellation)
        {
            this.request = request;
            this.seen = seen;
            this.watchTimeout = watchTimeout;
        }

        public Task Lost => answer.Task;

        public override bool WaitsForRegion => false;

        public override bool IsOver => false;

        public override void Follow(RegionRoute route)
        {
        }

        public override bool MoveToNextRegion() => false;

        public override void Send(RpcConnection connection, TimeSpan deadline, Action<RelayError?> answered)
        {
            CallOptions options = CallOptions.Within(watchTimeout).CancelledBy(Cancellation);
            ReadOn(connection.ServerStream(EdgeMethods.WatchParty, request, options).GetAsyncEnumerator(), answered);
        }

        public override void Complete() => answer.TrySetResult(true);

        public override void Refuse(RelayError error) => answer.TrySetException(new RelayException(error));

        public override void Cancel() => answer.TrySetCanceled(Cancellation);

        private void ReadOn(IAsyncEnumerator<PartyState> stream, Action<RelayError?> answered)
        {
            _ = stream.MoveNextAsync().AsTask().ContinueWith(
                move =>
                {
                    if (move.Status != TaskStatus.RanToCompletion)
                    {
                        answered(ErrorOf(move, EdgeMethods.WatchParty.Details));
                    }
                    else if (!move.Result)
                    {
                        _ = stream.DisposeAsync().AsTask();
                        answered(null);
                    }
                    else
                    {
                        Failures = 0;
                        seen(stream.Current);
                        ReadOn(stream, answered);
                    }
                },
                TaskContinuationOptions.ExecuteSynchronously);
        }
    }
}
