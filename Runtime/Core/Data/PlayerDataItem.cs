using System;

namespace Fomoxa.Relay
{
    public sealed class PlayerDataItem
    {
        private readonly IPlayerDataFormat? format;

        internal PlayerDataItem(string userId, string group, string name, long version, byte[] value, IPlayerDataFormat? format)
        {
            UserId = userId;
            Group = group;
            Name = name;
            Version = version;
            Value = value;
            this.format = format;
        }

        public string UserId { get; }

        public string Group { get; }

        public string Name { get; }

        public long Version { get; }

        public byte[] Value { get; }

        public T As<T>()
            where T : class, new() => PlayerDataFormat.Read<T>(format, this);

        public long AsNumber() => PlayerDataFormat.ReadNumber(this);

        public override string ToString() => $"{UserId}/{Group}/{Name}, version {Version}, {Value.Length} bytes";
    }
}
