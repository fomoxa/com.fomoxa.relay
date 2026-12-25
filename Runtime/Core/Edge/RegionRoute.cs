using System.Collections.Generic;
using System.Linq;

namespace Fomoxa.Relay.Edge
{
    internal sealed class RegionRoute
    {
        public const uint UnmeasuredPing = uint.MaxValue;

        private readonly IReadOnlyList<RegionPing> pings;

        public RegionRoute(IReadOnlyList<string> names, IReadOnlyList<RegionPing> pings)
        {
            Names = names;
            this.pings = pings;
        }

        public IReadOnlyList<string> Names { get; }

        public bool IsMeasured => pings[0].PingMs != UnmeasuredPing;

        public static RegionRoute Unmeasured(string region) =>
            new RegionRoute(new[] { region }, new[] { new RegionPing { Region = region, PingMs = UnmeasuredPing } });

        public List<RegionPing> PingsOf(string region)
        {
            if (region == EdgeClient.AutoRegion)
            {
                return pings.ToList();
            }

            RegionPing? measured = pings.FirstOrDefault(ping => ping.Region == region);
            return measured == null ? Unmeasured(region).PingsOf(region) : new List<RegionPing> { measured };
        }
    }
}
