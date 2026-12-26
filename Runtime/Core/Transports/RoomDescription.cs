using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Fomoxa.Relay.Edge;

namespace Fomoxa.Relay.Transports
{
    internal sealed class RoomDescription
    {
        private readonly Queue<(Task Call, RoomOptions Options)> changes = new Queue<(Task Call, RoomOptions Options)>();
        private RoomOptions options;

        public RoomDescription(RoomOptions options) => this.options = Copy(options);

        public RoomOptions Current
        {
            get
            {
                Settle();
                return options;
            }
        }

        public void Follow(Task call, RoomOptions wanted)
        {
            Settle();
            RoomOptions changed = Copy(wanted);
            changed.MaxPlayers = options.MaxPlayers;
            changed.EmptyRoomMs = options.EmptyRoomMs;
            changes.Enqueue((call, changed));
        }

        private static RoomOptions Copy(RoomOptions from) => new RoomOptions
        {
            Name = from.Name,
            Visible = from.Visible,
            Open = from.Open,
            MaxPlayers = from.MaxPlayers,
            Properties = from.Properties.Select(Copy).ToList(),
            FilteredKeys = from.FilteredKeys.ToList(),
            EmptyRoomMs = from.EmptyRoomMs,
        };

        private static RoomProperty Copy(RoomProperty from) => new RoomProperty
        {
            Key = from.Key,
            Kind = from.Kind,
            TextValue = from.TextValue,
            NumberValue = from.NumberValue,
            FlagValue = from.FlagValue,
        };

        private void Settle()
        {
            while (changes.Count > 0 && changes.Peek().Call.IsCompleted)
            {
                (Task call, RoomOptions changed) = changes.Dequeue();
                if (call.Status == TaskStatus.RanToCompletion)
                {
                    options = changed;
                }
            }
        }
    }
}
