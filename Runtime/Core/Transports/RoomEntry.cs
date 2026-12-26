using System;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Networking;
using Fomoxa.Networking.Sessions;
using Fomoxa.Relay.Edge;

namespace Fomoxa.Relay.Transports
{
    internal sealed class RoomEntry
    {
        private readonly TaskCompletionSource<RelayRoom> entered = new TaskCompletionSource<RelayRoom>();
        private readonly CancellationTokenSource cancellation;
        private TimeSpan givesUpAt;
        private bool clientStopped;

        public RoomEntry(RelayRole role, ServerManager server, ClientManager client, bool asPlayer, TimeSpan now, CancellationToken cancellation)
        {
            Role = role;
            Server = server;
            Client = client;
            AsPlayer = asPlayer;
            Since = now;
            Renew(now);
            this.cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            client.OnClientConnectionState += Follow;
        }

        public RelayRole Role { get; set; }

        public ServerManager Server { get; }

        public ClientManager Client { get; }

        public bool AsPlayer { get; }

        public TimeSpan Since { get; }

        public bool IsMatch { get; set; }

        public string PartyId { get; set; } = "";

        public TimeSpan? RefusedAt { get; set; }

        public Task Answer { get; set; } = Task.CompletedTask;

        public Action Start { get; set; } = () => { };

        public bool Started { get; set; }

        public RoomReturn? Return { get; set; }

        public RelayError? LastError { get; set; }

        public CancellationToken Cancellation => cancellation.Token;

        public Task<RelayRoom> Entered => entered.Task;

        public bool WasStoppedByCore => Role == RelayRole.Host ? Server.State == ServerState.Stopped : clientStopped;

        public bool IsOverdue(TimeSpan now) => LastError != null && now >= givesUpAt;

        public void Renew(TimeSpan now) => givesUpAt = now + EdgeRetry.Patience;

        public void Complete(RelayRoom room)
        {
            Close();
            entered.SetResult(room);
        }

        public void Fail(Exception error)
        {
            Close();
            entered.SetException(error);
        }

        public void Stop(Exception reason)
        {
            cancellation.Cancel();
            Fail(reason);
        }

        public void Cancel()
        {
            cancellation.Cancel();
            Close();
            entered.SetCanceled();
        }

        private void Close()
        {
            Client.OnClientConnectionState -= Follow;
            cancellation.Dispose();
        }

        private void Follow(ConnectionStateArgs args) =>
            clientStopped = args.State == ConnectionState.Stopped && !args.WillRetry;
    }
}
