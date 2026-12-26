using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Relay.Edge.Services;
using Fomoxa.Rpc;
using Fomoxa.Rpc.Net;

namespace Fomoxa.Relay.Edge
{
    internal sealed class MatchCall : EdgeCall
    {
        private readonly EnqueueRequest request;
        private readonly string region;
        private readonly TimeSpan watchTimeout;
        private readonly TaskCompletionSource<MatchFound> answer = new TaskCompletionSource<MatchFound>();
        private string ticketId = "";
        private MatchFound? found;

        public MatchCall(EnqueueRequest request, string region, TimeSpan watchTimeout, TimeSpan givesUpAt, CancellationToken cancellation)
            : base(givesUpAt, cancellation)
        {
            this.region = region;
            this.watchTimeout = watchTimeout;
            this.request = new EnqueueRequest
            {
                Queue = request.Queue,
                RoomToken = request.RoomToken,
                CanHost = request.CanHost,
                HostChange = request.HostChange,
                Device = request.Device,
                Attributes = request.Attributes,
                Party = request.Party,
                MemberKey = request.MemberKey,
                PartySearch = request.PartySearch,
            };
            if (region != EdgeClient.AutoRegion && !NeedsPings)
            {
                this.request.RegionPings = RegionRoute.Unmeasured(region).PingsOf(region);
            }
        }

        public Task<MatchFound> Answer => answer.Task;

        public override bool WaitsForRegion => request.RegionPings.Count == 0;

        public override bool NeedsPings => request.CanHost;

        public override bool IsOver => found != null;

        public override void Follow(RegionRoute route) => request.RegionPings = route.PingsOf(region);

        public override bool MoveToNextRegion() => false;

        public override bool StartsOver(RelayError error)
        {
            if (error.Code != RelayErrorCode.TicketNotFound)
            {
                return false;
            }

            ticketId = "";
            return true;
        }

        public override void Send(RpcConnection connection, TimeSpan deadline, Action<RelayError?> answered)
        {
            if (ticketId.Length == 0)
            {
                Enter(connection, deadline, answered);
            }
            else
            {
                Watch(connection, answered);
            }
        }

        public override void Complete() => answer.TrySetResult(found!);

        public override void Refuse(RelayError error) => answer.TrySetException(new RelayException(error));

        public override void Cancel() => answer.TrySetCanceled(Cancellation);

        private void Enter(RpcConnection connection, TimeSpan deadline, Action<RelayError?> answered)
        {
            CallOptions options = CallOptions.Within(deadline).CancelledBy(Cancellation);
            _ = connection.Unary(EdgeMethods.Enqueue, request, options).ContinueWith(
                call =>
                {
                    if (call.Status != TaskStatus.RanToCompletion)
                    {
                        answered(ErrorOf(call, EdgeMethods.Enqueue.Details));
                        return;
                    }

                    ticketId = call.Result.TicketId;
                    answered(null);
                },
                TaskContinuationOptions.ExecuteSynchronously);
        }

        private void Watch(RpcConnection connection, Action<RelayError?> answered)
        {
            CallOptions options = CallOptions.Within(watchTimeout).CancelledBy(Cancellation);
            var request = new WatchTicketRequest { TicketId = ticketId };
            ReadOne(connection, EdgeMethods.WatchTicket, request, options, turn =>
            {
                found = turn;
                Failures = 0;
                return null;
            }, answered);
        }
    }
}
