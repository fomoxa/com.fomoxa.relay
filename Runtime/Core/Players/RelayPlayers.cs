using System;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Relay.Edge;

namespace Fomoxa.Relay
{
    public sealed class RelayPlayers
    {
        private readonly EdgeClient edge;
        private Task? changing;

        public RelayPlayers(EdgeClient edge)
        {
            this.edge = edge ?? throw new ArgumentNullException(nameof(edge));
        }

        public RelayPlayer? Current => edge.Player.Current;

        public Task<RelayPlayer> SignIn(CancellationToken cancellation = default)
        {
            if (Current != null)
            {
                return Task.FromResult(Current);
            }

            RequireIdle();
            return Changing(edge.SignIn(cancellation));
        }

        public Task<RelayPlayer> SignInWith(PlayerProof proof, CancellationToken cancellation = default)
        {
            Require(proof);
            RequireIdle();
            return Changing(edge.SignInWith(proof, cancellation));
        }

        public Task<RelayPlayer> Link(PlayerProof proof, CancellationToken cancellation = default)
        {
            Require(proof);
            RequireSignedIn();
            RequireIdle();
            return Changing(edge.Link(proof, cancellation));
        }

        public Task<RelayPlayer> Unlink(string provider, CancellationToken cancellation = default)
        {
            if (string.IsNullOrEmpty(provider))
            {
                throw new ArgumentException("name the login provider to unlink", nameof(provider));
            }

            RequireSignedIn();
            RequireIdle();
            return Changing(edge.Unlink(provider, cancellation));
        }

        public Task SignOutEverywhere(CancellationToken cancellation = default)
        {
            RequireSignedIn();
            RequireIdle();
            return changing = edge.SignOutEverywhere(cancellation);
        }

        public Task DeleteAccount(CancellationToken cancellation = default)
        {
            RequireSignedIn();
            RequireIdle();
            return changing = edge.DeleteAccount(cancellation);
        }

        public void SignOut(bool forgetPlayer = false)
        {
            RequireIdle();
            edge.Player.SignOut(forgetPlayer);
        }

        private Task<RelayPlayer> Changing(Task<RelayPlayer> call)
        {
            changing = call;
            return call;
        }

        private static void Require(PlayerProof proof)
        {
            if (proof == null)
            {
                throw new ArgumentNullException(nameof(proof));
            }
        }

        private void RequireSignedIn()
        {
            if (Current == null)
            {
                throw new InvalidOperationException("sign the player in first");
            }
        }

        private void RequireIdle()
        {
            if (changing?.IsCompleted == false)
            {
                throw new InvalidOperationException("the last call about the player still runs; wait for it or cancel it first");
            }
        }
    }
}
