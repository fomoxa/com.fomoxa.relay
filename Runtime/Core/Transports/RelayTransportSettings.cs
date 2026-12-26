using System;
using Fomoxa.Net;
using Fomoxa.Networking.Transports;
using Fomoxa.Relay.Direct;
using Fomoxa.Relay.Edge;

namespace Fomoxa.Relay.Transports
{
    public sealed class RelayTransportSettings
    {
        public string RoomToken { get; set; } = "";

        public string Region { get; set; } = EdgeClient.AutoRegion;

        public RoomOptions Room { get; set; } = new RoomOptions();

        public bool ReopenLostRoom { get; set; }

        public bool KeepRoomWhenHostLeaves { get; set; }

        public bool UseUdp { get; set; } = true;

        public bool CanHost { get; set; } = true;

        public RelayDevice Device { get; set; }

        public RelayPlatform Platform { get; set; }

        public TlsSettings Tls { get; set; } = new TlsSettings();

        public IConnectionTransportFactory? WebSocket { get; set; }

        internal IConnectionTransportFactory? Udp { get; set; }

        internal OpenDirectSocket OpenDirect { get; set; } = DirectSocket.Open;

        internal Func<TimeSpan> Clock { get; set; } = () => MonotonicClock.Now;

        internal Func<double> Jitter { get; set; } = new Random().NextDouble;
    }
}
