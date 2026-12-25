using System;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Relay.Edge.Services;
using Fomoxa.Rpc;
using Fomoxa.Rpc.Net;

namespace Fomoxa.Relay.Edge
{
    internal sealed class LinkCall : EdgeCall
    {
        private readonly PlayerSession player;
        private readonly PlayerProof? proof;
        private readonly string provider;
        private readonly Func<TimeSpan> clock;
        private readonly TaskCompletionSource<RelayPlayer> answer = new TaskCompletionSource<RelayPlayer>();
        private LinkedProviders? linked;

        public LinkCall(PlayerSession player, PlayerProof proof, Func<TimeSpan> clock, TimeSpan givesUpAt, CancellationToken cancellation)
            : this(player, proof.Provider, clock, givesUpAt, cancellation)
        {
            this.proof = proof;
        }

        public LinkCall(PlayerSession player, string provider, Func<TimeSpan> clock, TimeSpan givesUpAt, CancellationToken cancellation)
            : base(givesUpAt, cancellation)
        {
            this.player = player;
            this.provider = provider;
            this.clock = clock;
        }

        public Task<RelayPlayer> Answer => answer.Task;

        public override bool WaitsForRegion => false;

        public override bool WaitsForProvider => proof != null;

        public override bool IsOver => linked != null;

        public override void Follow(RegionRoute route)
        {
        }

        public override bool MoveToNextRegion() => false;

        public override void Send(RpcConnection connection, TimeSpan deadline, Action<RelayError?> answered)
        {
            CallOptions options = CallOptions.Within(deadline).CancelledBy(Cancellation);
            if (proof != null)
            {
                var link = new LinkRequest { Provider = provider, Credential = proof.Credential, Nonce = proof.Nonce };
                ReadOne(connection, EdgeMethods.Link, link, options, response => Unanswered(linked = response), answered);
                return;
            }

            _ = connection.Unary(EdgeMethods.Unlink, new UnlinkRequest { Provider = provider }, options).ContinueWith(
                call =>
                {
                    if (call.Status != TaskStatus.RanToCompletion)
                    {
                        answered(ErrorOf(call, EdgeMethods.Unlink.Details));
                        return;
                    }

                    linked = call.Result;
                    answered(null);
                },
                TaskContinuationOptions.ExecuteSynchronously);
        }

        public override void Complete() => answer.TrySetResult(player.Relink(linked!, clock()));

        public override void Refuse(RelayError error)
        {
            if (error.Code == RelayErrorCode.SignedOut)
            {
                player.SignOut(false);
            }

            answer.TrySetException(new RelayException(error));
        }

        public override void Cancel() => answer.TrySetCanceled(Cancellation);
    }
}
