using System;

namespace Fomoxa.Relay.Edge
{
    public sealed class RegionCache
    {
        private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

        private RegionRoute? route;
        private string cloud = "";
        private TimeSpan keptAt;

        internal RegionRoute? Find(string ofCloud, TimeSpan now) =>
            cloud == ofCloud && now - keptAt < Lifetime ? route : null;

        internal void Keep(string ofCloud, RegionRoute found, TimeSpan now)
        {
            cloud = ofCloud;
            route = found;
            keptAt = now;
        }
    }
}
