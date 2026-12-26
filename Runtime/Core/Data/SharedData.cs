using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;

namespace Fomoxa.Relay
{
    public sealed class SharedData
    {
        private readonly PlayerDataStore store;

        internal SharedData(PlayerDataStore store, string spaceId)
        {
            this.store = store;
            SpaceId = spaceId;
        }

        public string SpaceId { get; }

        public Task<PlayerDataItem?> Read(string group, string name, CancellationToken cancellation = default) =>
            store.Read(Slot(group, name), cancellation);

        public async Task<T?> Read<T>(string group, string name, CancellationToken cancellation = default)
            where T : class, new() =>
            (await Read(group, name, cancellation))?.As<T>();

        public async Task<long> ReadNumber(string group, string name, CancellationToken cancellation = default) =>
            (await Read(group, name, cancellation))?.AsNumber() ?? 0;

        public Task<IReadOnlyList<PlayerDataItem>> ReadAll(string? group = null, CancellationToken cancellation = default) =>
            store.ReadPages(Slot, PlayerDataPath.Space(SpaceId), group, cancellation);

        public Task<PlayerDataItem> Create(string group, string name, byte[] value, CancellationToken cancellation = default) =>
            store.WriteOne(new PlayerDataBatch().Create(Slot(group, name), value), cancellation);

        public Task<PlayerDataItem> Create<T>(string group, string name, T value, CancellationToken cancellation = default)
            where T : class, new() =>
            store.WriteOne(new PlayerDataBatch().Create(Slot(group, name), value), cancellation);

        public Task<PlayerDataItem> Save(PlayerDataItem read, byte[] value, CancellationToken cancellation = default) =>
            store.Save(Mine(read), value, cancellation);

        public Task<PlayerDataItem> Save<T>(PlayerDataItem read, T value, CancellationToken cancellation = default)
            where T : class, new() =>
            store.Save(Mine(read), value, cancellation);

        public Task<PlayerDataItem> Overwrite(string group, string name, byte[] value, CancellationToken cancellation = default) =>
            store.WriteOne(new PlayerDataBatch().Overwrite(Slot(group, name), value), cancellation);

        public Task<PlayerDataItem> Overwrite<T>(string group, string name, T value, CancellationToken cancellation = default)
            where T : class, new() =>
            store.WriteOne(new PlayerDataBatch().Overwrite(Slot(group, name), value), cancellation);

        public Task Delete(PlayerDataItem read, CancellationToken cancellation = default) =>
            store.Delete(Mine(read), cancellation);

        public Task DeleteAll(CancellationToken cancellation = default) => store.DeleteSpace(SpaceId, cancellation);

        public Task<PlayerDataItem?> Change(string group, string name, Func<byte[]?, byte[]?> change, CancellationToken cancellation = default) =>
            store.Change(Slot(group, name), change, cancellation);

        public Task<T> Change<T>(string group, string name, Action<T> change, CancellationToken cancellation = default)
            where T : class, new() =>
            store.Change(Slot(group, name), change, cancellation);

        [Obsolete(PlayerDataStore.NothingToWaitFor, true)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public Task<T> Change<T>(string group, string name, Func<T, Task> change, CancellationToken cancellation = default)
            where T : class, new() =>
            throw new NotSupportedException();

        public Task<bool> TryChange<T>(string group, string name, Func<T, bool> change, CancellationToken cancellation = default)
            where T : class, new() =>
            store.TryChange(Slot(group, name), change, cancellation);

        public Task<long> Add(string group, string name, long amount, CancellationToken cancellation = default) =>
            store.Add(Slot(group, name), amount, cancellation);

        public Task<long?> TryAdd(string group, string name, long amount, long atLeast = 0, CancellationToken cancellation = default) =>
            store.TryAdd(Slot(group, name), amount, atLeast, cancellation);

        private PlayerDataSlot Slot(string group, string name) => PlayerDataSlot.Shared(SpaceId, group, name);

        private PlayerDataItem Mine(PlayerDataItem read) => read == null || read.SpaceId == SpaceId
            ? read!
            : throw new ArgumentException($"{read.Slot} is not in the shared space {SpaceId}", nameof(read));
    }
}
