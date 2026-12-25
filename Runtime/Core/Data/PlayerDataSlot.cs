using System;

namespace Fomoxa.Relay
{
    public sealed class PlayerDataSlot : IEquatable<PlayerDataSlot>
    {
        public PlayerDataSlot(string userId, string group, string name)
        {
            UserId = PlayerDataPath.Name(userId, nameof(userId));
            Group = PlayerDataPath.Name(group, nameof(group));
            Name = PlayerDataPath.Name(name, nameof(name));
        }

        public string UserId { get; }

        public string Group { get; }

        public string Name { get; }

        public bool Equals(PlayerDataSlot? other) =>
            other != null && UserId == other.UserId && Group == other.Group && Name == other.Name;

        public override bool Equals(object? other) => Equals(other as PlayerDataSlot);

        public override int GetHashCode() => HashCode.Combine(UserId, Group, Name);

        public override string ToString() => $"{UserId}/{Group}/{Name}";
    }
}
