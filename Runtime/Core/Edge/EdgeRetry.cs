using System;

namespace Fomoxa.Relay.Edge
{
    internal static class EdgeRetry
    {
        public static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(0.5);
        private static readonly TimeSpan LongestDelay = TimeSpan.FromSeconds(8);

        public static bool Allows(RelayErrorCode code) => code switch
        {
            RelayErrorCode.RateLimited => true,
            RelayErrorCode.ServiceUnavailable => true,
            RelayErrorCode.RegionFull => true,
            RelayErrorCode.HostChanging => true,
            RelayErrorCode.Unreachable => true,
            RelayErrorCode.Disconnected => true,
            _ => false,
        };

        public static TimeSpan Delay(int failures, double jitter, TimeSpan? retryAfter)
        {
            double longest = Math.Min(LongestDelay.TotalSeconds, FirstDelay.TotalSeconds * Math.Pow(2, failures));
            TimeSpan delay = TimeSpan.FromSeconds(longest / 2 * (1 + jitter));
            return retryAfter > delay ? retryAfter.Value : delay;
        }
    }
}
