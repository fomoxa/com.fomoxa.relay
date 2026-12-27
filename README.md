# Fomoxa Relay for Unity

`com.fomoxa.relay` connects the players of a Unity game over the internet without a server of your own. One player hosts a room, and the others join it with a short code, from a room list or through matchmaking. Every player connects out to the relay, so nobody has to open a port on a router.

The package is a transport for [`com.fomoxa.networking`](https://github.com/fomoxa/com.fomoxa.networking). Spawning, state, RPCs and prediction work as they do in that package.

| | |
|---|---|
| Version | 0.1.1 |
| Needs | `com.fomoxa.networking` 0.12.2 and `com.fomoxa.rpc` 0.1.19 |
| Unity | 6000.5 or later |
| Platforms | The same as `com.fomoxa.networking`, except that a WebGL build cannot host rooms, only join them |
| License | Source-available, for use with the Fomoxa Relay cloud only |

The Fomoxa Relay cloud is not open to the public yet. The package compiles without it, but a game can only create or join rooms with an AppId from the relay's dashboard, which opens together with the cloud.

## Installation

The relay depends on two packages that are not in Unity's own registry, and Unity cannot find them by itself. Add all three to the `dependencies` of `Packages/manifest.json`:

```json
"com.fomoxa.networking": "https://github.com/fomoxa/com.fomoxa.networking.git#0.12.2",
"com.fomoxa.rpc": "https://github.com/fomoxa/com.fomoxa.rpc.git#0.1.19",
"com.fomoxa.relay": "https://github.com/fomoxa/com.fomoxa.relay.git#0.1.1"
```

Git must be installed on your machine.

## Creating and joining a room

Add **Fomoxa Relay Transport** to the object that holds your `NetworkManager`, and choose it in the **Transport** field of the `NetworkManager`. Create its settings with **Assets > Create > Fomoxa > Relay Settings**, enter the AppId and the room token from the dashboard, and assign the asset to the transport. After that, call `FomoxaRelay` from your menu:

```csharp
using Fomoxa.Relay;
using Fomoxa.Relay.Transports;
using UnityEngine;

public sealed class Menu : MonoBehaviour
{
    public async void Host()
    {
        try
        {
            RelayRoom room = await FomoxaRelay.CreateRoom();
            Debug.Log($"Give this code to your friends: {room.RoomCode}");
        }
        catch (RelayException refused)
        {
            Debug.Log(refused.Error.Message);
        }
    }

    public async void Join(string code)
    {
        try
        {
            await FomoxaRelay.JoinRoom(code);
        }
        catch (RelayException refused)
        {
            Debug.Log(refused.Error.Message);
        }
    }
}
```

These calls start the server and the client of the `NetworkManager`, so remove your own calls to `StartConnection`. `FomoxaRelay.LeaveRoom()` stops them.

For a menu without code, import the **Room Screen** sample in the Package Manager and drop its prefab into the scene.

## Documentation

- [Getting started](Documentation~/index.md). Its first step installs from a registry that is not online yet; use the Git URLs above.
- [Rooms](Documentation~/rooms.md)
- [Room list and quick join](Documentation~/lobby.md)
- [Matchmaking](Documentation~/matchmaking.md)
- [Signing players in, removing and banning them](Documentation~/players.md)
- [Saving player data](Documentation~/data.md)
- [Browsers, blocked networks and direct play](Documentation~/platforms.md)
- [Errors](Documentation~/errors.md) and [limits](Documentation~/limits.md)
- [Calling the API from your backend](Documentation~/backend.md)

## License

The source is public so that you can read and debug it, but it is not open source. You may use the package, changed or not, only to connect your games to the Fomoxa Relay cloud, and you may not redistribute it. [LICENSE.md](LICENSE.md) has the full terms. `com.fomoxa.networking` and `com.fomoxa.rpc` are licensed separately under Apache-2.0.

Fomoxa is not sponsored by or affiliated with Unity Technologies or its affiliates. Unity is a trademark or registered trademark of Unity Technologies or its affiliates in the U.S. and elsewhere.
