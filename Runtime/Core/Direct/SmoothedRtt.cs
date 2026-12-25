using System;

namespace Fomoxa.Relay.Direct
{
    internal struct SmoothedRtt
    {
        private const int Weight = 4;
        private TimeSpan? value;

        public TimeSpan? Value => value;

        public void Add(TimeSpan sample) =>
            value = value == null ? sample : value.Value + TimeSpan.FromTicks((sample - value.Value).Ticks / Weight);
    }
}
