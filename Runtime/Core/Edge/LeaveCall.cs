using System;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Rpc;
using Fomoxa.Rpc.Net;

namespace Fomoxa.Relay.Edge
{
    internal sealed class LeaveCall<TRequest> : EdgeCall
    {
        private readonly PlayerSession player;
        private readonly UnaryMethod<TRequest, FRpcVoid> method;
        private readonly TRequest request;
        private readonly TaskCompletionSource<bool> answer = new TaskCompletionSource<bool>();

        public LeaveCall(PlayerSession player, UnaryMethod<TRequest, FRpcVoid> method, TRequest request, TimeSpan givesUpAt, CancellationToken cancellation)
            : base(givesUpAt, cancellation)
        {
            this.player = player;
            this.method = method;
            this.request = request;
        }

        public Task Answer => answer.Task;

        public override bool WaitsForRegion => false;

        public override void Follow(RegionRoute route)
        {
        }

        public override bool MoveToNextRegion() => false;

        public override bool IsDoneBy(RelayError error) => error.Code == RelayErrorCode.SignedOut;

        public override void Send(RpcConnection connection, TimeSpan deadline, Action<RelayError?> answered)
        {
            CallOptions options = CallOptions.Within(deadline).CancelledBy(Cancellation);
            _ = connection.Unary(method, request, options).ContinueWith(
                call => answered(call.Status == TaskStatus.RanToCompletion ? null : ErrorOf(call, method.Details)),
                TaskContinuationOptions.ExecuteSynchronously);
        }

        public override void Complete()
        {
            try
            {
                player.SignOut(true);
            }
            catch (Exception exception)
            {
                answer.TrySetException(exception);
                return;
            }

            answer.TrySetResult(true);
        }

        public override void Refuse(RelayError error) => answer.TrySetException(new RelayException(error));

        public override void Cancel() => answer.TrySetCanceled(Cancellation);
    }
}
