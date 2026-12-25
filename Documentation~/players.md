# Players

## Knowing who a player is

Signing in is optional. A game that never signs in works as before. Sign the player in from your menu when you want to know them again next time:

```csharp
public async Task<string> SignIn()
{
    RelayPlayer player = await FomoxaRelay.Players.SignIn();
    return player.UserId;
}
```

- The player types nothing. The first call makes a new player, and later calls on the same machine return the same one.
- `UserId` is confirmed by the cloud. A changed game cannot claim the id of somebody else.
- `FomoxaRelay.Players.Current` is the player who is signed in, also after you load another scene. It is `null` before the first call and after signing out.
- Wait for `SignIn` before you create or join a room, or the room does not know the player.
- The SDK keeps a secret key for the player on the machine. If the files of the game are deleted, the player is gone, unless they linked an account; see the next section.
- A guest who has not signed in for 12 months is deleted, together with the right to host if you gave them one. A player who linked an account is kept.

`FomoxaRelay.Players.SignOut()` signs the player out; the next `SignIn` brings the same player back. `SignOut(forgetPlayer: true)` also deletes the key, so the next `SignIn` makes a new player. **Nobody can bring the old one back after that,** unless they linked an account.

## Letting players keep their account

A player who links a Steam, Google or other account can reach the same `UserId` from any machine. First add the provider on the **Sign-in** tab of your app. The name you give it there is the one your code uses.

```csharp
public async Task<string> KeepMyAccount(byte[] steamTicket)
{
    try
    {
        await FomoxaRelay.Players.Link(PlayerProof.SteamTicket(steamTicket));
        return "Your account is safe.";
    }
    catch (RelayException refused) when (refused.Error.Code == RelayErrorCode.IdentityTaken)
    {
        return "You already have an account. Do you want to change to it?";
    }
}

public Task<RelayPlayer> ChangeToMyAccount(byte[] steamTicket) =>
    FomoxaRelay.Players.SignInWith(PlayerProof.SteamTicket(steamTicket));
```

- `Link` adds the account to the player who is signed in. They keep their `UserId`.
- `SignInWith` signs in the player who owns the account. If nobody owns it yet, that is a new player.
- **`SignInWith` leaves the guest who was signed in on this machine.** A guest who linked nothing cannot be reached again, so call `Link` first and ask the player when you get `IdentityTaken`.
- Later starts need only `SignIn()`. The machine remembers the player.
- `Current.Providers` lists what the player has linked, and `Current.IsGuest` is true when that is nothing. `Unlink("steam")` removes one.

### Leaving

A player can sign out on every machine at once, for example after losing one, or delete the account:

```csharp
public async Task<string> SignOutEverywhere()
{
    if (FomoxaRelay.Players.Current.IsGuest)
    {
        return "Link an account first, or you cannot come back.";
    }

    await FomoxaRelay.Players.SignOutEverywhere();
    return "You are signed out on every machine.";
}

public Task DeleteMyAccount() => FomoxaRelay.Players.DeleteAccount();
```

- `SignOutEverywhere` includes the machine that asks. A guest is refused with `InvalidRequest`, because a guest can only come back with the key on the machine.
- **`DeleteAccount` cannot be undone.** Ask the player before you call it.
- After both, `Current` is `null`. A machine that is playing keeps playing until the player leaves the room, and can make calls for up to an hour.
- Data that your own game keeps about the `UserId` is yours to delete.

### What the stores require

If players can have an account in your game, both stores want them to be able to delete it.

- **App Store:** offer it inside the game, for guests too. Switching an account off is not enough. A game that uses Sign in with Apple should also revoke the token of the player with Apple. Read [Apple's page](https://developer.apple.com/support/offering-account-deletion-in-your-app/).
- **Google Play:** offer it inside the game, and also on a web page that you name in the Data safety form. That page can call `DELETE /players/{userId}` from [your backend](backend.md). Read [Google's page](https://support.google.com/googleplay/android-developer/answer/13327111).

A button that calls `DeleteAccount` covers the part inside the game. What Fomoxa keeps about the player is deleted at once, the [data you store](data.md) within a few minutes, and all of it is gone from backups within 35 days. Tell your players what you keep yourself, and for how long.

### Steam

Ask Steam for the ticket with `GetAuthTicketForWebApi`, and pass `PlayerProof.SteamIdentity` as the identity. Wait for the answer of Steam before you send the ticket. Every other identity is refused.

### Google, Apple, Epic Games and others

Every provider that follows OpenID Connect works. Get an **ID token** from the SDK of the provider, not an access token:

```csharp
public Task<RelayPlayer> LinkGoogle(string idToken, string nonce) =>
    FomoxaRelay.Players.Link(PlayerProof.IdToken("google", idToken, nonce));
```

If you gave the provider a nonce, pass the same one here. If you gave none, leave it out.

## Letting chosen players host

A build with a room token lets everyone open rooms. Leave the room token out of the settings, and only the players you choose can: those who bought a DLC, for example. Everyone else can still join.

1. The player signs in with `FomoxaRelay.Players.SignIn()`. You can only choose a player who has signed in once.
2. Let them host on the **Hosting** tab of your app, or from [your backend](backend.md).
3. The game calls `CreateRoom`, `QuickJoin` and `FindMatch` as always. It works within five seconds, without a new build.

```csharp
public async Task<string> OpenMyRoom()
{
    try
    {
        RelayRoom room = await FomoxaRelay.CreateRoom(new RoomOptions { Name = "My room" });
        return room.RoomCode;
    }
    catch (RelayException refused) when (refused.Error.Code == RelayErrorCode.InvalidToken)
    {
        return "Buy the host pack to open rooms.";
    }
    catch (RelayException refused) when (refused.Error.Code == RelayErrorCode.HostQuotaExceeded)
    {
        return "Close your other room first.";
    }
}
```

- A player hosts one room at a time unless you allow more. You can also limit the players in a room, the traffic and CCU-hours of a month, and how long the player may host. Months start on the first day at 00:00 UTC.
- If your limit on players is lower than the `MaxPlayers` of the game, the room is that much smaller.
- A limit that is reached stops new rooms only. A room that is open plays on.
- When you take hosting back, open rooms play on but nobody else joins; the next player gets `RoomClosed`. You can also close them at once.
- These rooms count against your plan like all others.
- A build with a room token uses the token, whether or not the player may host.
- When the machine of a host is switched off, the room counts as open until the relay notices, which takes up to half a minute.
- A game in a browser never hosts.

### Selling hosting as a Steam DLC

You need no backend for this. Add Steam on the **Sign-in** tab, then add the Steam AppID of the DLC on the **Hosting** tab. Every player who linked Steam and owns the DLC can host.

- Steam is asked when a player signs in or links with a Steam ticket, and again once a day when they play. To let somebody host right after they bought the DLC, ask Steam for a new ticket and call `SignInWith` again: the player stays the same.
- A DLC shared through Steam Families counts. A refunded one does not.
- Unlinking Steam takes hosting back, so one DLC serves one player at a time.
- What you allow or take back by hand on the **Hosting** tab comes first, whatever the player owns.
- When Steam does not answer, the player signs in all the same and keeps what they had.

## Removing players from the game

The host decides who stays in its room. `peerId` is the id that `ServerManager` uses for the player.

```csharp
[SerializeField] private NetworkManager networkManager;

public void Kick(ulong peerId) => networkManager.ServerManager.Kick(peerId);

public void Ban(ulong peerId) => FomoxaRelay.Ban(peerId);
```

- **Kick** ends the connection. The player can join again with a new call.
- **Ban** also keeps the player's device out of this room until the room closes. `Ban` returns `false` when nobody in the room has that id.

## Removing players from the dashboard

- **Players** shows who is connected, and can remove a player. It also finds one player by `UserId`, or by the id the player has at a login provider, and can delete the account.
- **Bans** keeps a player, a device, an IP address or a range of addresses out of every room of the app, for a time or for good. You can write a message for the player. The game receives it with the error `Banned`, and the end of the ban in `Until`.

## What a ban can do

A device is known by an id that the game stores on it. A player who clears the data of the game gets a new one, and an IP address can belong to a whole household or to thousands of phones. These bans stop the casual troublemaker.

A ban of a player is stronger. It follows the player to every machine, and it remembers the logins the player linked: deleting the account and signing in with the same Steam account again does not help. A banned player can still sign in, so that they can delete the account.

A player can still come back as a new guest. When a ban must hold, turn on **Only players who linked a login provider may join** on the **Sign-in** tab. Guests and players who are not signed in then get `LoginRequired` from `JoinRoom`, `QuickJoin` and `FindMatch`. Creating a room with a room token still works, so your own servers need no account.
