# Rooms

A room lives on the machine of the player who created it: the host. The host runs the game for everyone, and the other players are clients.

The calls are in `Fomoxa.Relay`. `RelayRoom` is in `Fomoxa.Relay.Transports`, and `RoomOptions` and `RoomProperty` are in `Fomoxa.Relay.Edge`.

## Create a room

`CreateRoom` returns when the room is open. The host also plays, unless you pass `asPlayer: false`.

```csharp
public async Task<string> OpenRoom()
{
    RelayRoom room = await FomoxaRelay.CreateRoom(new RoomOptions
    {
        Name = "Friday night",
        MaxPlayers = 8,
        Visible = false,
    });
    return room.RoomCode;
}
```

| Option | Default | Meaning |
|---|---|---|
| `Name` | empty | Shown in the room list |
| `MaxPlayers` | 16 | From 2 to 256, with the host |
| `Visible` | `true` | Whether the room list and quick join can find it. The code always works |
| `Open` | `true` | Whether new players may enter |
| `Properties` | none | Your own values, such as the map or the mode |
| `FilteredKeys` | none | The properties that the room list shows and filters by |
| `EmptyRoomMs` | 600000 | How long the room stays open while only the host is in it; `0` means as long as the host stays |

A build needs a room token to create rooms. A build without one can still join them.

## Join by code

```csharp
public async Task EnterRoom(string code)
{
    RelayRoom room = await FomoxaRelay.JoinRoom(code);
    Debug.Log($"In room {room.RoomCode}, as {(room.IsHost ? "the host" : "a client")}");
}
```

A code has six characters. Players may type it in lower case, with spaces or dashes, and may take `O` for `0` or `I` for `1`.

## Invite a friend

`InvitationTo` makes a text that a player can send to a friend. Anyone who has it can enter the room while it is open and has a free place.

```csharp
public void Share(RelayRoom room) => GUIUtility.systemCopyBuffer = FomoxaRelay.InvitationTo(room);
```

| Where the game runs | What the text is |
|---|---|
| The settings have an **Invite Page** | A link to that page with the invitation, such as `https://example.com/play?fomoxa_join=room_…` |
| A browser, without an **Invite Page** | A link to the page that the game runs on, without its query |
| Anywhere else | Only the invitation, `fomoxa_join=room_…` |

`JoinInvitation` takes the whole text, also with words around it, and enters the room. A text without an invitation is refused with `InvalidRequest`.

A game that is opened through a link in a browser, or started with the invitation as an argument, receives it in `InvitationReceived`. The event waits until somebody listens and a `FomoxaRelayTransport` is in the scene, so listen when your menu is ready:

```csharp
private void OnEnable() => FomoxaRelay.InvitationReceived += Accept;

private void OnDisable() => FomoxaRelay.InvitationReceived -= Accept;

private async void Accept(RelayInvitation invitation)
{
    try
    {
        if (invitation.IsToParty)
        {
            await FomoxaRelay.Party.Join(invitation.Text);
        }
        else
        {
            await FomoxaRelay.JoinInvitation(invitation.Text);
        }
    }
    catch (RelayException refused)
    {
        Debug.Log(refused.Error.Message);
    }
}
```

The same event brings invitations to a [party](matchmaking.md), which `JoinInvitation` refuses. An invitation can also arrive while the player is in another room. Ask before you call `LeaveRoom`. When another program hands your game an invitation, pass its text to `ReceiveInvitation`, and it takes the same way.

## Change a room

Only the host can do this. The call replaces the name, `Visible`, `Open`, the properties and the filtered keys all at once, so pass the ones you want to keep. `MaxPlayers` and `EmptyRoomMs` cannot change.

```csharp
public Task CloseTheDoor(RoomOptions current)
{
    current.Open = false;
    return FomoxaRelay.SetRoomProperties(current);
}
```

## Leave, and notice the end

`LeaveRoom` stops the connection. When the host leaves, the room ends for everyone, unless you let it move to another player as shown below.

Once you are in a room, trouble arrives through the event of the transport. `IsFinal` means that the connection has been stopped, so show your menu again:

```csharp
private void OnEnable() => FomoxaRelay.Transport.OnError += Tell;

private void OnDisable() => FomoxaRelay.Transport.OnError -= Tell;

private void Tell(RelayTransportError trouble)
{
    if (trouble.IsFinal)
    {
        Debug.Log($"The room is over: {trouble.Error.Message}");
    }
}
```

## Let the room outlive its host

Tick **Keep Room When Host Leaves** on the transport and set two functions before the player enters a room. `Save` turns the match into at most 65,536 bytes, and `Restore` builds it from them on the machine of another player:

```csharp
private void Awake()
{
    FomoxaRelay.HostChange.Save = () => System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(this));
    FomoxaRelay.HostChange.Restore = state => JsonUtility.FromJsonOverwrite(System.Text.Encoding.UTF8.GetString(state), this);
}
```

When the host leaves or crashes, one of the other players becomes the host and the rest come back by themselves. The room keeps its code. `HostChange.HostLost` and `HostChange.Returned` tell you when to show and hide a message. Peer ids change, so find players again with `HostChange.IdentityOf(peerId)`.

With this option, `LeaveRoom` on the host hands the room over, and `CloseRoom` ends it for everyone.

## Keep the server when the room is lost

When a relay server is replaced or the network fails, the host loses its room and the SDK stops the server. Set `FomoxaRelay.Transport.ReopenLostRoom = true`, or tick **Reopen Lost Room** on the transport, to keep it running: every player leaves, the SDK opens a new room with the same options and the latest `SetRoomProperties`, and `OnRoomOpened` gives you the new code. `OnError` reports the loss with `IsFinal` set to `false`.

The players have to find the new room. Give it a property that never changes and let them call `QuickJoin` with a filter for it. It cannot be combined with **Keep Room When Host Leaves**. A room from matchmaking, a room that was empty for too long and a host you removed in the dashboard are not opened again.

## Cancel

Every call takes a `CancellationToken`. `LeaveRoom` also cancels a call that is still waiting. While you are in a room, or on the way into one, another call throws `InvalidOperationException`.
