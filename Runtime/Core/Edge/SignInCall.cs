using System;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Relay.Edge.Services;
using Fomoxa.Rpc;
using Fomoxa.Rpc.Net;

namespace Fomoxa.Relay.Edge
{
    internal sealed class SignInCall : EdgeCall
    {
        private readonly PlayerSession player;
        private readonly PlayerProof? proof;
        private readonly Func<TimeSpan> clock;
        private readonly TaskCompletionSource<RelayPlayer> answer = new TaskCompletionSource<RelayPlayer>();
        private SignInResponse? signedIn;

        public SignInCall(PlayerSession player, PlayerProof? proof, Func<TimeSpan> clock, TimeSpan givesUpAt, CancellationToken cancellation)
            : base(givesUpAt, cancellation)
        {
            this.player = player;
            this.proof = proof;
            this.clock = clock;
        }

        public Task<RelayPlayer> Answer => answer.Task;

        public string UserId => signedIn!.UserId;

        public override bool WaitsForRegion => false;

        public override bool WaitsForProvider => proof != null;

        public override bool IsOver => signedIn != null;

        public override void Follow(RegionRoute route)
        {
        }

        public override bool MoveToNextRegion() => false;

        public override void Send(RpcConnection connection, TimeSpan deadline, Action<RelayError?> answered)
        {
            byte[] key;
            try
            {
                key = player.LoadKey();
            }
            catch (Exception exception)
            {
                answered(new RelayError(RelayErrorCode.Unknown, exception.Message));
                return;
            }

            CallOptions options = CallOptions.Within(deadline).CancelledBy(Cancellation);
            if (proof != null)
            {
                var proven = new SignInAsRequest
                {
                    Provider = proof.Provider,
                    Credential = proof.Credential,
                    Nonce = proof.Nonce,
                    DeviceKey = key,
                };
                ReadOne(connection, EdgeMethods.SignInAs, proven, options, response => Unanswered(signedIn = response), answered);
                return;
            }

            _ = connection.Unary(EdgeMethods.SignIn, new SignInRequest { DeviceKey = key }, options).ContinueWith(
                call =>
                {
                    if (call.Status != TaskStatus.RanToCompletion)
                    {
                        answered(ErrorOf(call, EdgeMethods.SignIn.Details));
                        return;
                    }

                    signedIn = call.Result;
                    answered(null);
                },
                TaskContinuationOptions.ExecuteSynchronously);
        }

        public override void Complete()
        {
            RelayPlayer accepted;
            try
            {
                accepted = player.Accept(signedIn!, clock());
            }
            catch (Exception exception)
            {
                answer.TrySetException(exception);
                return;
            }

            answer.TrySetResult(accepted);
        }

        public override void Refuse(RelayError error)
        {
            if (error.Code == RelayErrorCode.SignedOut)
            {
                player.SignOut(true);
            }

            answer.TrySetException(new RelayException(error));
        }

        public override void Cancel() => answer.TrySetCanceled(Cancellation);
    }
}
