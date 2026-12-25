# Fomoxa Relay for Unity

`com.fomoxa.relay` connects the players of a Unity game over the internet without a server of your own. One player hosts a room, the others join it with a short code, from a room list or through matchmaking. Every player connects out to the relay, so nobody opens a port on a router.

The package is a transport for [`com.fomoxa.networking`](https://github.com/fomoxa/com.fomoxa.networking). Spawning, state, RPCs and prediction work as they do in that package.

| | |
|---|---|
| Version | 0.1.0 |
| Needs | `com.fomoxa.networking` 0.12.1 and `com.fomoxa.rpc` 0.1.18 |
| Unity | 6000.5 or later |
| Platforms | Those of `com.fomoxa.networking`. A WebGL build can join rooms but cannot host them |
| License | Source-available, for use with the Fomoxa Relay cloud only |

The Fomoxa Relay cloud is not open to the public yet. You can read and compile the package today, but a game needs an AppId from the dashboard to create or join rooms.

## Installation

Unity does not install the dependencies of a package that comes from a Git URL, so add all three packages to the `dependencies` of `Packages/manifest.json`:

```json
"com.fomoxa.networking": "https://github.com/fomoxa/com.fomoxa.networking.git#0.12.1",
"com.fomoxa.rpc": "https://github.com/fomoxa/com.fomoxa.rpc.git#0.1.18",
"com.fomoxa.relay": "https://github.com/fomoxa/com.fomoxa.relay.git"
```

Unity needs Git on your machine to download them.

## Creating and joining a room

Add **Fomoxa Relay Transport** to the object that holds your `NetworkManager`, give it a **Relay Settings** asset with your AppId and room token, and choose it in the **Transport** field. Then call `FomoxaRelay` from your menu:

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

These calls start and stop the server and the client of the `NetworkManager`, so remove your own calls to `StartConnection`.

For a menu without code, import the **Room Screen** sample in the Package Manager and drop its prefab into the scene.

## Documentation

- [Getting started](Documentation~/index.md)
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
