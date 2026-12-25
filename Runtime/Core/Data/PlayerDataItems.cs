using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;

namespace Fomoxa.Relay
{
    public sealed class PlayerDataItems
    {
        private readonly PlayerDataSlot[] slots;
        private readonly PlayerDataItem?[] before;
        private readonly PlayerDataItem?[] now;
        private readonly IPlayerDataFormat? format;

        internal PlayerDataItems(PlayerDataSlot[] slots, PlayerDataItem?[] before, IPlayerDataFormat? format)
        {
            this.slots = slots;
            this.before = before;
            this.format = format;
            now = (PlayerDataItem?[])before.Clone();
        }

        public byte[]? Read(PlayerDataSlot slot) => (byte[]?)now[PlaceOf(slot)]?.Value.Clone();

        public T? Read<T>(PlayerDataSlot slot)
            where T : class, new() => now[PlaceOf(slot)]?.As<T>();

        public long ReadNumber(PlayerDataSlot slot) => now[PlaceOf(slot)]?.AsNumber() ?? 0;

        public void Write(PlayerDataSlot slot, byte[] value) =>
            Put(slot, (byte[])(value ?? throw new ArgumentNullException(nameof(value))).Clone());

        public void Write<T>(PlayerDataSlot slot, T value)
            where T : class, new() =>
            Put(slot, PlayerDataFormat.Write(format, value ?? throw new ArgumentNullException(nameof(value))));

        public T Change<T>(PlayerDataSlot slot, Action<T> change)
            where T : class, new()
        {
            if (change == null)
            {
                throw new ArgumentNullException(nameof(change));
            }

            T value = Read<T>(slot) ?? new T();
            change(value);
            Write(slot, value);
            return value;
        }

        [Obsolete(PlayerDataStore.NothingToWaitFor, true)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public T Change<T>(PlayerDataSlot slot, Func<T, Task> change)
            where T : class, new() =>
            throw new NotSupportedException();

        public long Add(PlayerDataSlot slot, long amount) => TryAdd(slot, amount, long.MinValue)!.Value;

        public long? TryAdd(PlayerDataSlot slot, long amount, long atLeast = 0)
        {
            long sum = checked(ReadNumber(slot) + amount);
            if (sum < atLeast)
            {
                return null;
            }

            Put(slot, PlayerDataFormat.Write(sum));
            return sum;
        }

        public void Delete(PlayerDataSlot slot) => now[PlaceOf(slot)] = null;

        internal PlayerDataBatch Edited()
        {
            var batch = new PlayerDataBatch();
            for (int place = 0; place < slots.Length; place++)
            {
                PlayerDataItem? held = before[place];
                byte[]? value = now[place]?.Value;
                if (held != null && value != null)
                {
                    batch.Save(held, value);
                }
                else if (held != null)
                {
                    batch.Delete(held);
                }
                else if (value != null)
                {
                    batch.Create(slots[place].UserId, slots[place].Group, slots[place].Name, value);
                }
            }

            return batch;
        }

        private void Put(PlayerDataSlot slot, byte[] value) =>
            now[PlaceOf(slot)] = new PlayerDataItem(slot.UserId, slot.Group, slot.Name, 0, value, format);

        private int PlaceOf(PlayerDataSlot slot)
        {
            int place = Array.IndexOf(slots, slot ?? throw new ArgumentNullException(nameof(slot)));
            return place >= 0 ? place : throw new ArgumentException($"{slot} is not among the items that were given to the store for this change", nameof(slot));
        }
    }
}
