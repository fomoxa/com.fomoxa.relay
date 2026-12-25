using System;
using System.Collections.Generic;
using System.Linq;

namespace Fomoxa.Relay.Edge
{
    internal sealed class RegionMeter : IDisposable
    {
        public static readonly TimeSpan Reach = TimeSpan.FromMilliseconds(50);

        private readonly List<KeyValuePair<string, NodePing>> nodes;
        private readonly Func<TimeSpan> clock;
        private readonly TimeSpan endsAt;

        public RegionMeter(IEnumerable<RelayRegion> regions, Func<RegionNode, NodePing?> open, TimeSpan patience, Func<TimeSpan> clock)
        {
            this.clock = clock;
            endsAt = clock() + patience;
            nodes = new List<KeyValuePair<string, NodePing>>();
            foreach (RelayRegion region in regions)
            {
                foreach (RegionNode node in region.Nodes)
                {
                    NodePing? ping = open(node);
                    if (ping != null)
                    {
                        nodes.Add(new KeyValuePair<string, NodePing>(region.Name, ping));
                    }
                }
            }
        }

        public bool Tick()
        {
            foreach (KeyValuePair<string, NodePing> node in nodes)
            {
                node.Value.Tick();
            }

            return clock() >= endsAt || nodes.All(node => node.Value.IsOver);
        }

        public RegionRoute? Route()
        {
            var measured = nodes
                .Where(node => node.Value.Shortest != null)
                .GroupBy(node => node.Key, node => node.Value.Shortest!.Value)
                .Select(region => new { Name = region.Key, Ping = region.Min() })
                .OrderBy(region => region.Ping)
                .ToList();
            if (measured.Count == 0)
            {
                return null;
            }

            return new RegionRoute(
                measured.Where(region => region.Ping <= measured[0].Ping + Reach).Select(region => region.Name).ToArray(),
                measured.Select(region => new RegionPing { Region = region.Name, PingMs = (uint)region.Ping.TotalMilliseconds }).ToArray());
        }

        public void Dispose()
        {
            foreach (KeyValuePair<string, NodePing> node in nodes)
            {
                node.Value.Dispose();
            }
        }
    }
}
