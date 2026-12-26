using System;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Relay.Edge.Services;
using Fomoxa.Rpc;
using Fomoxa.Rpc.Net;

namespace Fomoxa.Relay.Edge
{
    internal sealed class PartySearchCall : EdgeCall
    {
        private readonly StartPartySearchRequest request;
        private readonly string region;
        private readonly TaskCompletionSource<bool> answer = new TaskCompletionSource<bool>();

        public PartySearchCall(StartPartySearchRequest request, string region, TimeSpan givesUpAt, CancellationToken cancellation)
            : base(givesUpAt, cancellation)
        {
            this.request = request;
            this.region = region;
            if (region != EdgeClient.AutoRegion)
            {
                Follow(RegionRoute.Unmeasured(region));
            }
        }

        public Task Answer => answer.Task;

        public override bool WaitsForRegion => request.RegionPings.Count == 0;

        public override void Follow(RegionRoute route) => request.RegionPings = route.PingsOf(region);

        public override bool MoveToNextRegion() => false;

        public override void Send(RpcConnection connection, TimeSpan deadline, Action<RelayError?> answered)
        {
            CallOptions options = CallOptions.Within(deadline).CancelledBy(Cancellation);
            _ = connection.Unary(EdgeMethods.StartPartySearch, request, options).ContinueWith(
                call => answered(call.Status == TaskStatus.RanToCompletion ? null : ErrorOf(call, EdgeMethods.StartPartySearch.Details)),
                TaskContinuationOptions.ExecuteSynchronously);
        }

        public override void Complete() => answer.TrySetResult(true);

        public override void Refuse(RelayError error) => answer.TrySetException(new RelayException(error));

        public override void Cancel() => answer.TrySetCanceled(Cancellation);
    }
}
