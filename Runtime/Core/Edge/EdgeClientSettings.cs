using System;
using Fomoxa.Net;
using Fomoxa.Networking.Transports;

namespace Fomoxa.Relay.Edge
{
    public sealed class EdgeClientSettings
    {
        public const ushort DefaultCloudPort = 443;

        public string AppId { get; set; } = "";

        public string CloudAddress { get; set; } = "";

        public ushort CloudPort { get; set; } = DefaultCloudPort;

        public bool CloudTls { get; set; } = true;

        public TlsSettings Tls { get; set; } = new TlsSettings();

        public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(5);

        public ITransportFactory? WebSocket { get; set; }

        public RegionCache Regions { get; set; } = new RegionCache();

        public PlayerSession? Player { get; set; }

        internal TimeSpan AttemptTimeout { get; set; } = TimeSpan.FromSeconds(10);

        internal TimeSpan WatchTimeout { get; set; } = TimeSpan.FromSeconds(12);

        internal Func<TimeSpan> Clock { get; set; } = () => MonotonicClock.Now;

        internal Func<double> Jitter { get; set; } = new Random().NextDouble;

        internal ITransportConnector CreateConnector() => WebSocket == null
            ? new TcpTransportFactory(CloudTls ? Tls : null).CreateConnector(CloudAddress, CloudPort)
            : WebSocket.CreateConnector(new UriBuilder(CloudTls ? "wss" : "ws", CloudAddress, CloudPort, "/").Uri.AbsoluteUri, CloudPort);

        internal void Validate()
        {
            if (string.IsNullOrEmpty(AppId))
            {
                throw new ArgumentException("EdgeClientSettings.AppId is empty; copy the AppId of the app from the Fomoxa dashboard");
            }

            if (string.IsNullOrEmpty(CloudAddress) || CloudPort == 0)
            {
                throw new ArgumentException("EdgeClientSettings needs the address and port of the Fomoxa Relay cloud");
            }

            if (CloudTls && Tls == null)
            {
                throw new ArgumentException("EdgeClientSettings.Tls is not set while CloudTls is on");
            }

            if (Regions == null)
            {
                throw new ArgumentException("EdgeClientSettings.Regions is not set");
            }

            if (ConnectTimeout <= TimeSpan.Zero)
            {
                throw new ArgumentException("EdgeClientSettings.ConnectTimeout is not positive");
            }
        }
    }
}
