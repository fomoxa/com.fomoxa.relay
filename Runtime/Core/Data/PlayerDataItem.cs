namespace Fomoxa.Relay
{
    public sealed class PlayerDataItem
    {
        private readonly IPlayerDataFormat? format;

        internal PlayerDataItem(PlayerDataSlot slot, long version, byte[] value, IPlayerDataFormat? format)
        {
            Slot = slot;
            Version = version;
            Value = value;
            this.format = format;
        }

        public PlayerDataSlot Slot { get; }

        public string? UserId => Slot.UserId;

        public string? SpaceId => Slot.SpaceId;

        public string Group => Slot.Group;

        public string Name => Slot.Name;

        public long Version { get; }

        public byte[] Value { get; }

        public T As<T>()
            where T : class, new() => PlayerDataFormat.Read<T>(format, this);

        public long AsNumber() => PlayerDataFormat.ReadNumber(this);

        public override string ToString() => $"{Slot}, version {Version}, {Value.Length} bytes";
    }
}
