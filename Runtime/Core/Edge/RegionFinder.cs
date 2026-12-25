using System;
using System.Collections.Generic;
using System.Linq;
using Fomoxa.Networking.Transports;

namespace Fomoxa.Relay.Edge
{
    internal sealed class RegionFinder : IDisposable
    {
        public static readonly TimeSpan UdpPatience = TimeSpan.FromSeconds(1);
        public static readonly TimeSpan WebSocketPatience = TimeSpan.FromSeconds(3);

        private readonly EdgeClientSettings settings;
        private readonly string cloud;
        private readonly ITransportFactory webSocket;
        private List<RelayRegion> candidates = new List<RelayRegion>();
        private RegionMeter? meter;
        private bool overUdp;

        public RegionFinder(EdgeClientSettings settings)
        {
            this.settings = settings;
            cloud = $"{settings.CloudAddress}:{settings.CloudPort}";
            webSocket = settings.WebSocket ?? new WebSocketTransportFactory(new WebSocketSettings { Tls = settings.Tls });
        }

        public bool UsesUdp { get; set; } = true;

        public bool IsMeasuring => meter != null;

        public RegionRoute? Known(bool withPings)
        {
            RegionRoute? route = settings.Regions.Find(cloud, settings.Clock());
            return route != null && (route.IsMeasured || !withPings) ? route : null;
        }

        public RegionRoute? Start(AboutResponse about, bool withPings)
        {
            candidates = about.Regions.Where(region => region.Nodes.Count > 0).ToList();
            switch (candidates.Count)
            {
                case 0:
                    return RegionRoute.Unmeasured(about.Regions[0].Name);
                case 1 when !withPings:
                    return Keep(RegionRoute.Unmeasured(candidates[0].Name));
                default:
                    Measure(UsesUdp);
                    return null;
            }
        }

        public RegionRoute? Tick()
        {
            if (meter == null || !meter.Tick())
            {
                return null;
            }

            RegionRoute? route = meter.Route();
            Dispose();
            if (route != null)
            {
                return Keep(route);
            }

            if (overUdp)
            {
                Measure(false);
                return null;
            }

            return RegionRoute.Unmeasured(candidates[0].Name);
        }

        public void Dispose()
        {
            meter?.Dispose();
            meter = null;
        }

        private void Measure(bool withUdp)
        {
            overUdp = withUdp;
            meter = new RegionMeter(candidates, Open, withUdp ? UdpPatience : WebSocketPatience, settings.Clock);
        }

        private NodePing? Open(RegionNode node)
        {
            if (overUdp)
            {
                return new NodePing(new UdpPingConnector(node.Address, node.Port), settings.Clock);
            }

            return node.WebSocketUrl.Length == 0
                ? null
                : new NodePing(webSocket.CreateConnector(node.WebSocketUrl, node.Port), settings.Clock);
        }

        private RegionRoute Keep(RegionRoute route)
        {
            settings.Regions.Keep(cloud, route, settings.Clock());
            return route;
        }
    }
}
