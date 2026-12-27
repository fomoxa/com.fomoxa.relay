using System;
using System.Collections.Generic;
using Fomoxa.Relay.Edge;

namespace Fomoxa.Relay.Transports
{
    public sealed class RelayTransportRunner : IDisposable
    {
        private readonly EdgeClient edge;
        private readonly RelayTransportFactory factory;
        private readonly Action<RelayRole> stop;
        private readonly Queue<Action> raised = new Queue<Action>();
        private bool disposed;

        public RelayTransportRunner(EdgeClient edge, RelayTransportFactory factory, Action<RelayRole> stop)
        {
            this.edge = edge ?? throw new ArgumentNullException(nameof(edge));
            this.stop = stop ?? throw new ArgumentNullException(nameof(stop));
            this.factory = factory ?? throw new ArgumentNullException(nameof(factory));
            factory.OnRoomOpened += room => raised.Enqueue(() => OnRoomOpened?.Invoke(room));
            factory.OnRoomEntered += room => raised.Enqueue(() => OnRoomEntered?.Invoke(room));
            factory.OnError += error => raised.Enqueue(() => Raise(error));
        }

        public event Action<RelayRoom>? OnRoomOpened;

        public event Action<RelayTransportError>? OnError;

        internal event Action<RelayRoom>? OnRoomEntered;

        internal Func<RelayTransportError, bool>? Settles { get; set; }

        public void Tick()
        {
            edge.Tick();
            factory.Tick();
            while (!disposed && raised.Count > 0)
            {
                raised.Dequeue()();
            }
        }

        public void Dispose()
        {
            disposed = true;
            edge.Dispose();
            factory.Shutdown();
        }

        internal void Raise(RelayTransportError error)
        {
            if (Settles?.Invoke(error) == true)
            {
                return;
            }

            if (error.IsFinal)
            {
                stop(error.Role);
            }

            OnError?.Invoke(error);
        }
    }
}
