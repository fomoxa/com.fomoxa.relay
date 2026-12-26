using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Rpc;
using Fomoxa.Rpc.Net;

namespace Fomoxa.Relay.Edge
{
    internal abstract class EdgeCall
    {
        protected EdgeCall(TimeSpan givesUpAt, CancellationToken cancellation)
        {
            GivesUpAt = givesUpAt;
            Cancellation = cancellation;
        }

        public TimeSpan GivesUpAt { get; set; }

        public TimeSpan NotBefore { get; set; } = TimeSpan.MinValue;

        public int Failures { get; set; }

        public bool InFlight { get; set; }

        public RelayError? LastError { get; set; }

        public bool WaitsForHost { get; set; } = true;

        public CancellationToken Cancellation { get; }

        public abstract bool WaitsForRegion { get; }

        public virtual bool NeedsPings => false;

        public virtual bool IsOver => true;

        public virtual bool WaitsForProvider => false;

        public abstract void Follow(RegionRoute route);

        public abstract bool MoveToNextRegion();

        public virtual bool StartsOver(RelayError error) => false;

        public virtual bool IsDoneBy(RelayError error) => false;

        public abstract void Send(RpcConnection connection, TimeSpan deadline, Action<RelayError?> answered);

        public abstract void Complete();

        public abstract void Refuse(RelayError error);

        public abstract void Cancel();

        protected static RelayError? Unanswered(object? response) =>
            response == null ? new RelayError(RelayErrorCode.Unknown, "the cloud ended the call without an answer") : null;

        protected static void ReadOne<TRequest, TResponse>(RpcConnection connection, ServerStreamMethod<TRequest, TResponse> method, TRequest request, CallOptions options, Func<TResponse?, RelayError?> read, Action<RelayError?> answered)
            where TResponse : class
        {
            IAsyncEnumerator<TResponse> stream = connection.ServerStream(method, request, options).GetAsyncEnumerator();
            _ = stream.MoveNextAsync().AsTask().ContinueWith(
                move =>
                {
                    if (move.Status != TaskStatus.RanToCompletion)
                    {
                        answered(ErrorOf(move, method.Details));
                        return;
                    }

                    RelayError? error = read(move.Result ? stream.Current : null);
                    _ = stream.DisposeAsync().AsTask();
                    answered(error);
                },
                TaskContinuationOptions.ExecuteSynchronously);
        }

        protected static RelayError ErrorOf(Task call, IReadOnlyList<DetailCodec> details)
        {
            Exception? failure = call.Exception?.InnerException;
            return failure is RpcException rejected
                ? EdgeClient.ToError(rejected.Status, details)
                : new RelayError(RelayErrorCode.Unknown, failure?.Message);
        }
    }

    internal sealed class EdgeCall<TRequest, TResponse> : EdgeCall
    {
        private readonly UnaryMethod<TRequest, TResponse> method;
        private readonly Func<string, TRequest>? requestIn;
        private readonly TaskCompletionSource<TResponse> answer = new TaskCompletionSource<TResponse>();
        private TRequest request;
        private IReadOnlyList<string> route = Array.Empty<string>();
        private int region;
        private Task<TResponse>? succeeded;

        public EdgeCall(UnaryMethod<TRequest, TResponse> method, TRequest request, Func<string, TRequest>? requestIn, TimeSpan givesUpAt, CancellationToken cancellation)
            : base(givesUpAt, cancellation)
        {
            this.method = method;
            this.request = request;
            this.requestIn = requestIn;
        }

        public Task<TResponse> Answer => answer.Task;

        public override bool WaitsForRegion => requestIn != null && route.Count == 0;

        public override void Follow(RegionRoute found)
        {
            route = found.Names;
            request = requestIn!(route[0]);
        }

        public override bool MoveToNextRegion()
        {
            if (route.Count == 0)
            {
                return false;
            }

            region = (region + 1) % route.Count;
            request = requestIn!(route[region]);
            return region > 0;
        }

        public override void Send(RpcConnection connection, TimeSpan deadline, Action<RelayError?> answered)
        {
            CallOptions options = CallOptions.Within(deadline).CancelledBy(Cancellation);
            _ = connection.Unary(method, request, options).ContinueWith(
                call =>
                {
                    if (call.Status == TaskStatus.RanToCompletion)
                    {
                        succeeded = call;
                        answered(null);
                        return;
                    }

                    answered(ErrorOf(call, method.Details));
                },
                TaskContinuationOptions.ExecuteSynchronously);
        }

        public override void Complete() => answer.TrySetResult(succeeded!.Result);

        public override void Refuse(RelayError error) => answer.TrySetException(new RelayException(error));

        public override void Cancel() => answer.TrySetCanceled(Cancellation);
    }
}
