using System;

namespace Fomoxa.Relay
{
    public sealed class PlayerDataSlot : IEquatable<PlayerDataSlot>
    {
        public PlayerDataSlot(string userId, string group, string name)
            : this(PlayerDataPath.Name(userId, nameof(userId)), null, group, name)
        {
        }

        private PlayerDataSlot(string? userId, string? spaceId, string group, string name)
        {
            UserId = userId;
            SpaceId = spaceId;
            Group = PlayerDataPath.Name(group, nameof(group));
            Name = PlayerDataPath.Name(name, nameof(name));
        }

        public string? UserId { get; }

        public string? SpaceId { get; }

        public string Group { get; }

        public string Name { get; }

        internal string Owner => UserId ?? $"the shared space {SpaceId}";

        public static PlayerDataSlot Shared(string spaceId, string group, string name) =>
            new PlayerDataSlot(null, PlayerDataPath.Name(spaceId, nameof(spaceId)), group, name);

        public bool Equals(PlayerDataSlot? other) =>
            other != null && UserId == other.UserId && SpaceId == other.SpaceId && Group == other.Group && Name == other.Name;

        public override bool Equals(object? other) => Equals(other as PlayerDataSlot);

        public override int GetHashCode() => HashCode.Combine(UserId, SpaceId, Group, Name);

        public override string ToString() => $"{Owner}/{Group}/{Name}";
    }

    internal static class PlayerDataPath
    {
        public static string Name(string name, string parameter)
        {
            if (string.IsNullOrEmpty(name) || name == "." || name == "..")
            {
                throw new ArgumentException("a name is not empty and not . or ..", parameter);
            }

            return name;
        }

        public static string Player(string userId) => $"players/{Uri.EscapeDataString(userId)}/data";

        public static string Space(string spaceId) => $"spaces/{Uri.EscapeDataString(spaceId)}/data";

        public static string Item(PlayerDataSlot slot) =>
            $"{(slot.SpaceId == null ? Player(slot.UserId!) : Space(slot.SpaceId))}/{Uri.EscapeDataString(slot.Group)}/{Uri.EscapeDataString(slot.Name)}";
    }
}
