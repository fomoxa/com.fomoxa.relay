# Saving player data

Fomoxa keeps data of your players for you: coins, items, progress. You only need this when you run a machine of your own, for example a backend or a dedicated server.

**Only your own machines read and write this data.** They send a secret key of your app, as on [the backend page](backend.md). The game on the machine of a player never holds that key, so a player cannot give themselves coins. Players ask your machine, and your machine checks the rules of your game before it saves.

A game where players host their own rooms, and nothing else runs, cannot use this safely.

## How the data is laid out

Every player has **items**. An item sits in a **group**, has a name, and holds bytes. Fomoxa does not look into them: put JSON, MessagePack or anything else there.

| What | At most |
|---|---|
| The name of a group or an item | 64 letters, digits, dots, hyphens and underscores, but not `.` or `..` |
| One item | 256 KiB |
| All items of one player, or of one shared space | 2,000 items and 5 MiB together |
| Calls of one app | 3,000 a minute; each 64 KiB written counts as one, and a page with values as sixteen |

The size of an item is its bytes, its two names, and 100 bytes more.

The player must have [signed in](players.md) once.

Data of a whole group, such as an island or the chest of a guild, goes into a shared space instead; see "Data of a whole group" below.

Your plan comes with some storage for all your apps together, counted in GB of 1,000,000,000 bytes. You see how much is used, and buy more by the GB, on **Plan and balance** in the dashboard. Reading and writing cost nothing. What you store is added up once a minute, so a full account can go a little over, and more storage works within seconds of buying it.

## When a player or a game goes

- A player who [deletes the account](players.md), or whom you delete, loses all data within a few minutes. Guests who stay away for 12 months go the same way.
- A shared space stays until your game deletes it, also when a player deletes the account.
- Deleting an app deletes the data of all its players and shared spaces.
- Our backups keep deleted data for up to 35 days more.

You can download everything an app stores: press **Download all** on **Plan and balance**, or call the API with a secret key.

```text
GET https://relay.fomoxa.example/api/v1/apps/app_…/player-data/export
Authorization: Bearer sk_…
```

The file has one JSON object a line. Every player comes with the ids at the login providers they linked, so that you know them elsewhere too:

```text
{"player":"usr_A","createdUnixMs":1798000000000,"identities":[{"provider":"steam","subject":"76561198000000001"}]}
{"player":"usr_A","group":"bag","item":"coins","version":91,"changedUnixMs":1798000000000,"value":"MjUw"}
{"space":"island_42","group":"stock","item":"wood","version":92,"changedUnixMs":1798000000000,"value":"NjA="}
{"end":true,"players":1,"spaces":1,"items":2}
```

A file without the last line is not complete; download it again. Encrypted values are encrypted in the file too.

**If your account stays unpaid,** we write to you first. Seven days later your games can only read. After 30 more days they cannot read either, and you can still download. After 90 days we delete the data.

## If the store of Fomoxa is lost

Fomoxa copies all player data once a day, sealed and away from the machine. The copy is for a disaster only: up to a day of writes can be missing after one, and it cannot bring back one player or one game that was deleted by mistake. To go back to an older state on purpose, save that state yourself, for example as another item of the player.

## From C#

A server built with Unity, an Editor tool or any .NET program uses `PlayerDataStore`. Give it the address of the dashboard, the AppId and a secret key from outside the build, for example from an environment variable:

```csharp
private PlayerDataStore data;

public void Awake()
{
    string key = Environment.GetEnvironmentVariable("FOMOXA_SECRET_KEY");
    data = new PlayerDataStore("https://relay.fomoxa.example", "app_…", key);
}

public void OnDestroy() => data.Dispose();

public Task<long> AddCoins(string userId, int coins) => data.Add(userId, "bag", "coins", coins);

public async Task<bool> Pay(string userId, int price) => await data.TryAdd(userId, "bag", "coins", -price) != null;
```

`Add` returns the new number, and starts from 0 when there is no such item yet. `TryAdd` saves nothing and returns `null` when the result would be below 0. The number is saved as text, so you can read it on the dashboard.

`Change` does the same for an object of yours:

```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fomoxa.Relay;

public static class Bags
{
    [Serializable]
    public sealed class Bag
    {
        public int slots = 20;
        public List<string> things = new List<string>();
    }

    public static Task<Bag> Enlarge(PlayerDataStore data, string userId) =>
        data.Change<Bag>(userId, "bag", "main", bag => bag.slots += 10);

    public static Task<bool> PutIn(PlayerDataStore data, string userId, string thing) =>
        data.TryChange<Bag>(userId, "bag", "main", bag =>
        {
            if (bag.things.Count >= bag.slots)
            {
                return false;
            }

            bag.things.Add(thing);
            return true;
        });
}
```

It reads the item, or makes a new object, lets you edit it, and saves it only if nobody wrote in between. If somebody did, it reads again and runs your function again, so edit only that object and do nothing else in there. When `TryChange` gets `false`, or your function throws, nothing is saved.

Objects are saved as JSON by the `JsonUtility` of Unity. Mark your classes `[Serializable]`; only fields are saved, and a `Dictionary` is left out without an error. A program without Unity gives the store its own `IPlayerDataFormat` once, with `Format`.

A trade touches several items. Name them first, then change them together:

```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fomoxa.Relay;

public static class Market
{
    [Serializable]
    public sealed class Offer
    {
        public string thing;
        public int price;
    }

    [Serializable]
    public sealed class Bag
    {
        public List<string> things = new List<string>();
    }

    public static Task<bool> Buy(PlayerDataStore data, string seller, string buyer, string offerName)
    {
        var offer = new PlayerDataSlot(seller, "market", offerName);
        var earned = new PlayerDataSlot(seller, "bag", "coins");
        var paid = new PlayerDataSlot(buyer, "bag", "coins");
        var bag = new PlayerDataSlot(buyer, "bag", "main");

        return data.TryChange(new[] { offer, earned, paid, bag }, items =>
        {
            Offer found = items.Read<Offer>(offer);
            if (found == null || items.TryAdd(paid, -found.price) == null)
            {
                return false;
            }

            items.Add(earned, found.price);
            items.Change<Bag>(bag, held => held.things.Add(found.thing));
            items.Delete(offer);
            return true;
        });
    }
}
```

Everything is saved in one step or not at all, and your function runs again when somebody else changed one of the items. You may name up to 20 items of any players. An item that you only read is checked too, unless it does not exist.

- `Create` writes only when there is no such item, `Save` and `Delete` only when the item is still as you read it. `Overwrite` replaces whatever is there.
- `Commit` writes a `PlayerDataBatch` of items that you have read already in one step, and does not try again.
- `Read<T>` returns the object of an item, or `null`. `ReadNumber` returns a number, or 0.
- `ReadAll` returns every item of a player, or of one group. `As<T>()` and `AsNumber()` tell what is in an item.
- Every call also takes a `byte[]`, for data with its own format. `Change` then gets the bytes from before and returns the new ones, or `null` to delete the item.
- An item that holds something else than you ask for throws `WrongFormat` and stays as it is.
- When the network drops, the store tries again for up to 30 seconds and never writes twice. If no answer came in that time it throws `Unreachable`; the write may have arrived, so read the item before you do it again.
- On WebGL the constructor throws, because a page cannot keep a secret key.

### Data of a whole group

An island that friends build together belongs to none of them. Put it into a shared space, which has groups and items like a player. Your game chooses the id, and the first write makes the space:

```csharp
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Fomoxa.Relay;

public static class Islands
{
    [Serializable]
    public sealed class Map
    {
        public List<string> buildings = new List<string>();
    }

    public static Task<Map> Build(PlayerDataStore data, string islandId, string building) =>
        data.Shared(islandId).Change<Map>("map", "main", map => map.buildings.Add(building));

    public static Task<bool> GiveWood(PlayerDataStore data, string userId, string islandId, int amount)
    {
        var bag = new PlayerDataSlot(userId, "bag", "wood");
        PlayerDataSlot stock = PlayerDataSlot.Shared(islandId, "stock", "wood");
        return data.TryChange(new[] { bag, stock }, items =>
        {
            if (items.TryAdd(bag, -amount) == null)
            {
                return false;
            }

            items.Add(stock, amount);
            return true;
        });
    }
}
```

`Shared` returns the same calls as the store, without the `userId`. `PlayerDataSlot.Shared` lets one change touch players and spaces together, so no wood is lost or doubled.

- Fomoxa does not know who is in a group. Save the id of the space with each player, and let your server check who may change what.
- A misspelt id is no error: reading finds nothing, and writing makes another space.
- `DeleteAll` deletes a space. One whose last item you delete is gone too.
- Store only the `UserId` of a player there, and no names or messages: when that player deletes the account, the space stays as it is.
- On the **Players** tab of your app, **Look into a shared space** opens one by its id.

### Whose data it is

A server learns the `UserId` of each player before it lets them in. Put this component next to the `NetworkManager` and drag it into its **Authenticator** field:

```csharp
using System.Collections.Generic;
using Fomoxa.Networking;
using Fomoxa.Relay.Transports;

public sealed class WhoPlays : NetworkAuthenticator
{
    public Dictionary<ulong, string> UserIds { get; } = new Dictionary<ulong, string>();

    public override void OnServerAuthenticating(ServerAuthenticationContext context)
    {
        if (RelayPeerIdentity.TryRead(context.ConnectionData, out RelayPeerIdentity player))
        {
            UserIds[context.PeerId] = player.UserId;
        }

        context.Accept();
    }
}
```

The cloud confirmed this `UserId`; a changed game cannot send another one. It is empty for a player who did not [sign in](players.md).

### Encrypting the values

You can encrypt the values on your own machine before they are sent. Fomoxa then stores bytes that nobody without your key can read, not even we:

```csharp
private static PlayerDataStore OpenEncrypted(string address, string appId, string secretKey)
{
    byte[] rootKey = Convert.FromBase64String(Environment.GetEnvironmentVariable("PLAYER_DATA_KEY"));
    return new PlayerDataStore(address, appId, secretKey)
        .Encrypt("chat", new PlayerDataKeys(1, rootKey));
}
```

Every group you name in `Encrypt` is encrypted when it is written and decrypted when it is read. The rest of your code stays the same.

Make the root key once, with `Convert.ToBase64String(PlayerDataKeys.NewRootKey())`, and keep it where you keep the secret key, plus a copy somewhere safe.

**If you lose the root key, the data is lost.** We never see the key, so we cannot give it back.

- We still see the ids of the players, the names of groups and items, the sizes, and when something was written. Put nothing private in a name.
- An encrypted value is 36 bytes longer, so it holds at most 262,108 bytes of yours.
- A value that no key opens, or that somebody moved to another player, shared space or item, throws `Undecryptable`. It is never handed to you as if it were fine.
- An older value of the same item still opens. Encryption does not show that somebody put yesterday's value back.
- **To encrypt a group that already has data**, pass `readsPlain: true`. Values that are still plain are read as they are, and encrypted the next time you save them. Take it away when all are done: until then somebody who can write to the storage could put a plain value in place of yours.
- **To change the key**, give the new one the next number and keep the old one for reading: `new PlayerDataKeys(2, newKey).AlsoReads(1, oldKey)`. Everything you save from then on uses key 2.
- `keys.KeyOf(appId, userId, group)` gives the key of one group of one player, and `keys.SharedKeyOf(appId, spaceId, group)` that of a shared space. It opens nothing else.

### Looking at the data of one player

On the **Players** tab of your app, find the player and press **See the stored data**. The page lists the items and shows each value as JSON, as text or as bytes. You can only look: writing takes a secret key.

For encrypted values, paste the root key there. The page decrypts in your browser, and the key is not sent and not saved. To let somebody help one player without the root key, give them `keys.KeyOf(appId, userId, group)` instead, in base64.

The rest of this page is for programs in other languages.

## Reading and writing one item

```text
PUT https://relay.fomoxa.example/api/v1/apps/app_…/players/usr_…/data/bag/coins
Authorization: Bearer sk_…

250
```

The body is the value itself. The answer is `{ "version": 91 }`. Every write gets a version that no item ever had before.

```text
GET https://relay.fomoxa.example/api/v1/apps/app_…/players/usr_…/data/bag/coins
Authorization: Bearer sk_…
```

The answer is the value, and the header `ETag: "91"` carries its version. `DELETE` on the same address removes the item.

## Two machines that write at once

Say which version you read, and nobody's change gets lost:

```text
PUT https://relay.fomoxa.example/api/v1/apps/app_…/players/usr_…/data/bag/coins
Authorization: Bearer sk_…
If-Match: "91"

240
```

If somebody wrote in between, the answer is `412` with the code `playerDataChanged`, and nothing is saved. Read again, work out the new value, and send it again.

Send `If-None-Match: *` to write only when there is no such item yet. Without one of the two headers, your value replaces whatever is there.

## Several items at once

A trade takes a sword from one player and gives it to another. Send both in one batch: either all of it happens, or none of it.

```text
POST https://relay.fomoxa.example/api/v1/apps/app_…/player-data/batch
Authorization: Bearer sk_…
Content-Type: application/json

{ "batchId": "trade-7f3a90", "writes": [
  { "userId": "usr_A", "group": "bag", "item": "sword", "delete": true, "ifVersion": 88 },
  { "userId": "usr_B", "group": "bag", "item": "sword", "value": "c3RlZWw=", "ifAbsent": true }
] }
```

A batch has at most 20 writes and 1 MiB of values. The values are in base64. The answer lists the new versions in the order of the writes. When the answer is `playerDataChanged`, `changed` names the writes that did not find what they expected, and the version that is there now.

`batchId` makes it safe to send a batch again when no answer came. Choose a new one for each batch, with 1 to 64 letters, digits, dots, hyphens and underscores, and send the same batch with the same one. If the first call arrived after all, you get its answer and nothing is written a second time. Fomoxa remembers a batch for 10 minutes. You may leave `batchId` out, but then a batch that you repeat can be done twice.

## Reading encrypted values

This is how `PlayerDataStore` encrypts, for a program that is not written in C#. The names are joined with one zero byte between them, in UTF-8.

| Bytes | What |
|---|---|
| 0–3 | The letters `FPD1` |
| 4–7 | The number of the root key, little-endian |
| 8–19 | A random nonce, new for every write |
| 20 to 16 before the end | The encrypted value |
| The last 16 | The tag |

- **Cipher:** ChaCha20-Poly1305 of RFC 8439.
- **Key:** 32 bytes of HKDF-SHA256 from the root key, without a salt. The info is `fomoxa player data key 1`, the AppId, the UserId and the group, joined.
- **Associated data:** bytes 0–7, then the AppId, the UserId, the group and the item, joined.

In a shared space, the info is `fomoxa shared data key 1`, the AppId, the id of the space and the group. The associated data is bytes 0–7, then the word `shared`, the AppId, the id of the space, the group and the item.

## Everything of a player

`GET /players/{userId}/data` lists the items, 100 at a time. Add `?group=bag` for one group, and `?values=true` to get the values in base64 as well; a page then holds at most 1 MiB. When `next` is not `null`, send it as `after` to get the following page.

## Shared spaces

A shared space has the same calls under `/spaces/{spaceId}/data` in place of `/players/{userId}/data`. `DELETE /spaces/{spaceId}/data` deletes all of it. In a batch, a write names a `spaceId` or a `userId`, never both, and one batch may mix them.

## When a call is refused

| Code | What to do |
|---|---|
| `playerDataChanged` | Read again and decide again |
| `playerDataFull` | This player has as much data as one player may have. Deleting and shrinking still work |
| `sharedDataFull` | This shared space has as much data as one space may have. Deleting and shrinking still work |
| `playerDataInvalid` | A name, a condition, the base64 or a size is wrong; the message says which |
| `playerDataNotFound` | There is no such item. A new player has none, so start from nothing |
| `storageFull` | All games of your account together use their storage. Reading, deleting and saving smaller values go on; buy more on **Plan and balance** |
| `accountUnpaid` | Pay the open invoices. Until then your games can only read, and later not even that; see above |
| `playerNotFound` | The player never signed in, or deleted the account |
| `tooManyCalls` | Wait `retryAfterSeconds` |
| `secretKeyNeeded` | You are logged in to the dashboard. There you can read, not write |
| `unavailable` | Try again. If you do not know whether a write arrived, read the version first |
| `playerDataNotOffered` | This server keeps no player data |
