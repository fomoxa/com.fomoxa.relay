# Errors

A call that fails throws `RelayException`. Once you are in a room, trouble arrives through `OnError` of the transport instead.

```csharp
public async Task TryToJoin(string code)
{
    try
    {
        await FomoxaRelay.JoinRoom(code);
    }
    catch (RelayException refused) when (refused.Error.Code == RelayErrorCode.Banned)
    {
        Debug.Log($"{refused.Error.Message} (until {refused.Error.Until?.ToLocalTime()})");
    }
    catch (RelayException refused)
    {
        Debug.Log(refused.Error.Message);
        Debug.LogWarning(refused.Error.Detail);
    }
}
```

- `Message` is a sentence for the player.
- `Detail` is for you: it often names the exact reason.
- `RetryAfter` and `Until` are set when the cloud knows them.

The SDK already tries again for up to 30 seconds when trying again can help. When you see one of these codes, that time is over.

## Tell the player

| Code | What happened |
|---|---|
| `RoomNotFound` | No open room has this code, or no room matched |
| `RoomFull` | Every place is taken |
| `RoomClosed` | The room does not take new players, or it has ended |
| `HostChanging` | The host left, and the room is moving to another player's machine |
| `Kicked` | The player was removed from the room |
| `Banned` | The player is banned from the room or from the app |
| `NoMatchFound` | The longest wait of the queue is over |
| `PartyNotFound` | The party has ended, or the player was away too long and lost the place in it |
| `PartyFull` | The party already has eight players |
| `PartySearchStopped` | The party stopped looking for a match, for example because a friend left |
| `PartyTooLarge` | The party has more players than a match of this queue takes |
| `Unreachable` | The machine has no connection, or its network blocks the relay |
| `Disconnected` | The connection was lost |
| `RegionFull` | The region has no free place right now |
| `ServiceUnavailable` | The cloud is briefly unavailable |
| `RateLimited` | Too many calls; see [Limits](limits.md) |
| `HostQuotaExceeded` | The player hosts as many rooms as you [allowed](players.md), used up the traffic or hours you gave them, or their time to host has ended |
| `IdentityTaken` | The account the player wants to link belongs to another player; see [Players](players.md) |
| `LoginRefused` | The provider did not confirm the ticket or the token. Get a new one and try again; `Detail` names the reason |
| `LoginRequired` | You allow only players with a linked account; ask the player to sign in with one, see [Players](players.md) |
| `SignedOut` | The player who was signed in does not exist any more. Call `Players.SignIn()` again; it makes a new player |

## Fix in your project

| Code | What to check |
|---|---|
| `InvalidApp` | The AppId in the settings, and whether the app still exists |
| `InvalidToken` | The room token is missing, deleted, or belongs to another app, and the player was not [allowed to host](players.md) |
| `InvalidRequest` | An option breaks a limit; `Message` names it |
| `UnsupportedSdk` | Update the package and ship a new build |
| `Incompatible` | The same: this build and the cloud no longer speak one language |
| `TlsRejected` | The clock of the machine is wrong, or something between it and the relay opens encrypted connections |

## See to on the dashboard

| Code | What happened |
|---|---|
| `QuotaExceeded` | The app reached the player limit of its plan. Choose a larger plan, or allow players above the limit |
| `AppLocked` | The app used up its time or its balance above the limit; the dashboard says which |

Nobody who is already playing is ever cut off because of a plan. Only new players are refused.

`TicketNotFound` is kept for the SDK; your game does not receive it.
