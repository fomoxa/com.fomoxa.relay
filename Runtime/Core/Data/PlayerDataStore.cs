using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Fomoxa.Relay.Data;
using Fomoxa.Relay.Edge;

namespace Fomoxa.Relay
{
    public sealed class PlayerDataStore : IDisposable
    {
        internal const string NothingToWaitFor = "the change is saved when your function returns; do not wait for anything in there";
        private const int ChangesAtMost = 10;
        private const int SlotsAtMost = 20;
        private const int ReadsAtOnce = 4;
        private static readonly TimeSpan AnswerPatience = TimeSpan.FromSeconds(10);
        private readonly PlayerDataSite site;
        private readonly string appId;
        private readonly Dictionary<string, (PlayerDataKeys Keys, bool ReadsPlain)> encrypted = new Dictionary<string, (PlayerDataKeys, bool)>();
        private readonly TimeSpan patience;
        private readonly Func<TimeSpan, CancellationToken, Task> wait;
        private readonly Random jitter = new Random();
        private IPlayerDataFormat? format;

        public PlayerDataStore(string address, string appId, string secretKey, HttpMessageHandler? handler = null)
            : this(address, appId, secretKey, handler, EdgeRetry.Patience, AnswerPatience, Task.Delay)
        {
        }

        internal PlayerDataStore(string address, string appId, string secretKey, HttpMessageHandler? handler, TimeSpan patience, TimeSpan answerPatience, Func<TimeSpan, CancellationToken, Task> wait)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            throw new PlatformNotSupportedException("a page in a browser cannot keep a secret key; read and write player data on a server of your own");
#else
            site = new PlayerDataSite(address, appId, secretKey, handler, answerPatience);
            this.appId = appId;
            this.patience = patience;
            this.wait = wait;
#endif
        }

        public PlayerDataStore Encrypt(string group, PlayerDataKeys keys, bool readsPlain = false)
        {
            encrypted.Add(PlayerDataPath.Name(group, nameof(group)), (keys ?? throw new ArgumentNullException(nameof(keys)), readsPlain));
            return this;
        }

        public PlayerDataStore Format(IPlayerDataFormat format)
        {
            this.format = format ?? throw new ArgumentNullException(nameof(format));
            return this;
        }

        public SharedData Shared(string spaceId) => new SharedData(this, PlayerDataPath.Name(spaceId, nameof(spaceId)));

        public Task<PlayerDataItem?> Read(string userId, string group, string name, CancellationToken cancellation = default) =>
            Read(new PlayerDataSlot(userId, group, name), cancellation);

        public async Task<T?> Read<T>(string userId, string group, string name, CancellationToken cancellation = default)
            where T : class, new() =>
            (await Read(userId, group, name, cancellation))?.As<T>();

        public async Task<long> ReadNumber(string userId, string group, string name, CancellationToken cancellation = default) =>
            (await Read(userId, group, name, cancellation))?.AsNumber() ?? 0;

        public Task<IReadOnlyList<PlayerDataItem>> ReadAll(string userId, string? group = null, CancellationToken cancellation = default) =>
            ReadPages((itemGroup, name) => new PlayerDataSlot(userId, itemGroup, name), PlayerDataPath.Player(PlayerDataPath.Name(userId, nameof(userId))), group, cancellation);

        public Task<PlayerDataItem> Create(string userId, string group, string name, byte[] value, CancellationToken cancellation = default) =>
            WriteOne(new PlayerDataBatch().Create(userId, group, name, value), cancellation);

        public Task<PlayerDataItem> Create<T>(string userId, string group, string name, T value, CancellationToken cancellation = default)
            where T : class, new() =>
            WriteOne(new PlayerDataBatch().Create(userId, group, name, value), cancellation);

        public Task<PlayerDataItem> Save(PlayerDataItem read, byte[] value, CancellationToken cancellation = default) =>
            WriteOne(new PlayerDataBatch().Save(read, value), cancellation);

        public Task<PlayerDataItem> Save<T>(PlayerDataItem read, T value, CancellationToken cancellation = default)
            where T : class, new() =>
            WriteOne(new PlayerDataBatch().Save(read, value), cancellation);

        public Task<PlayerDataItem> Overwrite(string userId, string group, string name, byte[] value, CancellationToken cancellation = default) =>
            WriteOne(new PlayerDataBatch().Overwrite(userId, group, name, value), cancellation);

        public Task<PlayerDataItem> Overwrite<T>(string userId, string group, string name, T value, CancellationToken cancellation = default)
            where T : class, new() =>
            WriteOne(new PlayerDataBatch().Overwrite(userId, group, name, value), cancellation);

        public Task Delete(PlayerDataItem read, CancellationToken cancellation = default) =>
            Commit(new PlayerDataBatch().Delete(read), cancellation);

        public Task<IReadOnlyList<PlayerDataItem?>> Commit(PlayerDataBatch batch, CancellationToken cancellation = default)
        {
            if (batch == null)
            {
                throw new ArgumentNullException(nameof(batch));
            }

            PlayerDataWrite[] writes = batch.Writes.Select(write => write.InBytes(format)).ToArray();
            return Write(writes, cancellation);
        }

        public Task<PlayerDataItem?> Change(string userId, string group, string name, Func<byte[]?, byte[]?> change, CancellationToken cancellation = default) =>
            Change(new PlayerDataSlot(userId, group, name), change, cancellation);

        public Task<T> Change<T>(string userId, string group, string name, Action<T> change, CancellationToken cancellation = default)
            where T : class, new() =>
            Change(new PlayerDataSlot(userId, group, name), change, cancellation);

        [Obsolete(NothingToWaitFor, true)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public Task<T> Change<T>(string userId, string group, string name, Func<T, Task> change, CancellationToken cancellation = default)
            where T : class, new() =>
            throw new NotSupportedException();

        public Task<bool> TryChange<T>(string userId, string group, string name, Func<T, bool> change, CancellationToken cancellation = default)
            where T : class, new() =>
            TryChange(new PlayerDataSlot(userId, group, name), change, cancellation);

        public Task<long> Add(string userId, string group, string name, long amount, CancellationToken cancellation = default) =>
            Add(new PlayerDataSlot(userId, group, name), amount, cancellation);

        public Task<long?> TryAdd(string userId, string group, string name, long amount, long atLeast = 0, CancellationToken cancellation = default) =>
            TryAdd(new PlayerDataSlot(userId, group, name), amount, atLeast, cancellation);

        public Task Change(IEnumerable<PlayerDataSlot> slots, Action<PlayerDataItems> change, CancellationToken cancellation = default)
        {
            Require(change);
            return ChangeSlots(
                Distinct(slots),
                items =>
                {
                    change(items);
                    return true;
                },
                cancellation);
        }

        [Obsolete(NothingToWaitFor, true)]
        [EditorBrowsable(EditorBrowsableState.Never)]
        public Task Change(IEnumerable<PlayerDataSlot> slots, Func<PlayerDataItems, Task> change, CancellationToken cancellation = default) =>
            throw new NotSupportedException();

        public async Task<bool> TryChange(IEnumerable<PlayerDataSlot> slots, Func<PlayerDataItems, bool> change, CancellationToken cancellation = default)
        {
            Require(change);
            return await ChangeSlots(Distinct(slots), change, cancellation) != null;
        }

        public void Dispose() => site.Dispose();

        internal async Task<PlayerDataItem> WriteOne(PlayerDataBatch batch, CancellationToken cancellation) =>
            (await Commit(batch, cancellation))[0]!;

        internal Task DeleteSpace(string spaceId, CancellationToken cancellation) =>
            Asked(site.Delete(PlayerDataPath.Space(spaceId)), cancellation);

        internal async Task<PlayerDataItem?> Change(PlayerDataSlot slot, Func<byte[]?, byte[]?> change, CancellationToken cancellation)
        {
            Require(change);
            IReadOnlyList<PlayerDataItem?>? saved = await ChangeSlots(
                new[] { slot },
                items =>
                {
                    byte[]? value = change(items.Read(slot));
                    if (value == null)
                    {
                        items.Delete(slot);
                    }
                    else
                    {
                        items.Write(slot, value);
                    }

                    return true;
                },
                cancellation);
            return saved!.SingleOrDefault();
        }

        internal async Task<T> Change<T>(PlayerDataSlot slot, Action<T> change, CancellationToken cancellation)
            where T : class, new()
        {
            Require(change);
            T value = null!;
            await Change(new[] { slot }, items => { value = items.Change(slot, change); }, cancellation);
            return value;
        }

        internal Task<bool> TryChange<T>(PlayerDataSlot slot, Func<T, bool> change, CancellationToken cancellation)
            where T : class, new()
        {
            Require(change);
            return TryChange(
                new[] { slot },
                items =>
                {
                    bool isWanted = false;
                    items.Change<T>(slot, value => { isWanted = change(value); });
                    return isWanted;
                },
                cancellation);
        }

        internal async Task<long> Add(PlayerDataSlot slot, long amount, CancellationToken cancellation) =>
            (await TryAdd(slot, amount, long.MinValue, cancellation))!.Value;

        internal async Task<long?> TryAdd(PlayerDataSlot slot, long amount, long atLeast, CancellationToken cancellation)
        {
            long? sum = null;
            await TryChange(new[] { slot }, items => (sum = items.TryAdd(slot, amount, atLeast)) != null, cancellation);
            return sum;
        }

        internal async Task<PlayerDataItem?> Read(PlayerDataSlot slot, CancellationToken cancellation)
        {
            Answer answer;
            try
            {
                answer = await Asked(site.Get(PlayerDataPath.Item(slot)), cancellation);
            }
            catch (PlayerDataException missing) when (missing.IsNoItem)
            {
                return null;
            }

            string tag = answer.Tag?.Trim('"') ?? "";
            return long.TryParse(tag, NumberStyles.None, CultureInfo.InvariantCulture, out long version)
                ? new PlayerDataItem(slot, version, Opened(slot, answer.Body), format)
                : throw Answer.Unreadable();
        }

        internal async Task<IReadOnlyList<PlayerDataItem>> ReadPages(Func<string, string, PlayerDataSlot> slotOf, string root, string? wanted, CancellationToken cancellation)
        {
            string path = wanted == null ? $"{root}?values=true" : $"{root}?values=true&group={Uri.EscapeDataString(wanted)}";
            var items = new List<PlayerDataItem>();
            string? next = null;
            do
            {
                string address = next == null ? path : $"{path}&after={Uri.EscapeDataString(next)}";
                Answer answer = await Asked(site.Get(address), cancellation);
                Dictionary<string, object?> page = answer.Fields();
                try
                {
                    foreach (object? listed in (List<object?>)page["items"]!)
                    {
                        var item = (Dictionary<string, object?>)listed!;
                        PlayerDataSlot slot = slotOf((string)item["group"]!, (string)item["item"]!);
                        byte[] value = Opened(slot, Convert.FromBase64String((string)item["value"]!));
                        items.Add(new PlayerDataItem(slot, (long)item["version"]!, value, format));
                    }

                    next = (string?)page["next"];
                }
                catch (Exception odd) when (odd is KeyNotFoundException or InvalidCastException or NullReferenceException or FormatException)
                {
                    throw Answer.Unreadable(odd);
                }
            }
            while (next != null);
            return items;
        }

        private static void Require(Delegate change)
        {
            if (change == null)
            {
                throw new ArgumentNullException(nameof(change));
            }
        }

        private static PlayerDataSlot[] Distinct(IEnumerable<PlayerDataSlot> slots)
        {
            PlayerDataSlot[] distinct = (slots ?? throw new ArgumentNullException(nameof(slots))).Distinct().ToArray();
            return distinct.Length is > 0 and <= SlotsAtMost && !distinct.Contains(null!)
                ? distinct
                : throw new ArgumentException($"a change is for 1 to {SlotsAtMost} items, and none of them is null", nameof(slots));
        }

        private async Task<IReadOnlyList<PlayerDataItem?>?> ChangeSlots(PlayerDataSlot[] slots, Func<PlayerDataItems, bool> change, CancellationToken cancellation)
        {
            for (int turn = 1; ; turn++)
            {
                var items = new PlayerDataItems(slots, await ReadSlots(slots, cancellation), format);
                if (!change(items))
                {
                    return null;
                }

                PlayerDataBatch edited = items.Edited();
                if (edited.Writes.Count == 0)
                {
                    return Array.Empty<PlayerDataItem?>();
                }

                try
                {
                    return await Commit(edited, cancellation);
                }
                catch (PlayerDataException changed) when (changed.Code == PlayerDataErrorCode.Changed && turn < ChangesAtMost)
                {
                    await wait(Scatter(turn), cancellation);
                }
            }
        }

        private async Task<PlayerDataItem?[]> ReadSlots(PlayerDataSlot[] slots, CancellationToken cancellation)
        {
            var read = new List<PlayerDataItem?>();
            while (read.Count < slots.Length)
            {
                read.AddRange(await Task.WhenAll(slots
                    .Skip(read.Count)
                    .Take(ReadsAtOnce)
                    .Select(slot => Read(slot, cancellation))));
            }

            return read.ToArray();
        }

        private async Task<IReadOnlyList<PlayerDataItem?>> Write(PlayerDataWrite[] writes, CancellationToken cancellation)
        {
            string body = Body(writes);
            return Saved(writes, await Asked(site.Post("player-data/batch", body), cancellation));
        }

        private async Task<Answer> Asked(Func<HttpRequestMessage> request, CancellationToken cancellation)
        {
            var clock = Stopwatch.StartNew();
            for (int failures = 0; ; failures++)
            {
                TimeSpan pause;
                try
                {
                    return await site.Call(request, cancellation);
                }
                catch (PlayerDataException failed) when (failed.MayPass && clock.Elapsed + (pause = Pause(failures, failed.RetryAfter)) <= patience)
                {
                }

                await wait(pause, cancellation);
            }
        }

        private TimeSpan Scatter(int turn)
        {
            lock (jitter)
            {
                return TimeSpan.FromMilliseconds(50 * turn * (1 + jitter.NextDouble()));
            }
        }

        private TimeSpan Pause(int failures, TimeSpan? retryAfter)
        {
            lock (jitter)
            {
                return EdgeRetry.Delay(failures, jitter.NextDouble(), retryAfter);
            }
        }

        private byte[] Opened(PlayerDataSlot slot, byte[] value)
        {
            if (!encrypted.TryGetValue(slot.Group, out (PlayerDataKeys Keys, bool ReadsPlain) held))
            {
                return value;
            }

            if (PlayerDataCipher.TryOpen(held.Keys, appId, slot, value, out byte[] plain))
            {
                return plain;
            }

            return held.ReadsPlain && !PlayerDataCipher.IsSealed(value)
                ? value
                : throw new PlayerDataException(PlayerDataErrorCode.Undecryptable, $"no key of the group {slot.Group} opens the item {slot.Name} of {slot.Owner}");
        }

        private byte[] Sealed(PlayerDataWrite write) => encrypted.TryGetValue(write.Slot.Group, out (PlayerDataKeys Keys, bool ReadsPlain) held)
            ? PlayerDataCipher.Seal(held.Keys, appId, write.Slot, write.Value!)
            : write.Value!;

        private string Body(PlayerDataWrite[] writes)
        {
            var body = new StringBuilder("{\"batchId\":").Text(Guid.NewGuid().ToString("N")).Append(",\"writes\":[");
            for (int index = 0; index < writes.Length; index++)
            {
                PlayerDataWrite write = writes[index];
                PlayerDataSlot slot = write.Slot;
                body.Append(index == 0 ? "{" : ",{").Append(slot.SpaceId == null ? "\"userId\":" : "\"spaceId\":").Text(slot.SpaceId ?? slot.UserId!);
                body.Append(",\"group\":").Text(slot.Group);
                body.Append(",\"item\":").Text(slot.Name);
                body.Append(write.Value == null ? ",\"delete\":true" : $",\"value\":\"{Convert.ToBase64String(Sealed(write))}\"");
                if (write.MustBeAbsent)
                {
                    body.Append(",\"ifAbsent\":true");
                }
                else if (write.Version != null)
                {
                    body.Append(",\"ifVersion\":").Append(write.Version.Value.ToString(CultureInfo.InvariantCulture));
                }

                body.Append('}');
            }

            return body.Append("]}").ToString();
        }

        private IReadOnlyList<PlayerDataItem?> Saved(PlayerDataWrite[] writes, Answer answer)
        {
            if (!answer.Fields().TryGetValue("versions", out object? told) || !(told is List<object?> versions) || versions.Count != writes.Length)
            {
                throw Answer.Unreadable();
            }

            var items = new PlayerDataItem?[writes.Length];
            for (int index = 0; index < writes.Length; index++)
            {
                PlayerDataWrite write = writes[index];
                if (write.Value != null)
                {
                    long version = versions[index] is long given ? given : throw Answer.Unreadable();
                    items[index] = new PlayerDataItem(write.Slot, version, write.Value, format);
                }
            }

            return items;
        }
    }
}
