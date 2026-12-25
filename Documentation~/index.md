# Getting started

Fomoxa Relay connects the players of your game without a server of your own. One player hosts the room, the others join it by a short code, and every connection goes out to the relay, so nobody has to open a port on a router.

It is a transport for `com.fomoxa.networking`. Spawning, synchronised values and remote calls stay exactly as you know them from that package.

## What you need

- Unity 6000.5 or newer.
- An account on the [Fomoxa Relay dashboard](https://relay.fomoxa.example).

## 1. Install the package

1. Open **Edit > Project Settings > Package Manager** and add a scoped registry:

| Field | Value |
|---|---|
| Name | `Fomoxa` |
| URL | `https://packages.fomoxa.example` |
| Scope | `com.fomoxa` |

2. Open **Window > Package Manager**, choose **My Registries**, and install **Fomoxa Relay**. Unity brings `com.fomoxa.networking` and `com.fomoxa.rpc` along.

## 2. Create an app

On the dashboard, create an app. Its **Setup** tab gives you two values:

- The **AppId** says which game is calling. It is not a secret.
- A **room token** lets a build open rooms, and the players in those rooms count towards your plan. Anyone who has the build can read the token in it. If one is misused, delete it on the dashboard and ship a new one.

## 3. Set up the scene

1. Choose **Assets > Create > Fomoxa > Relay Settings**. Paste the AppId and the room token into the new asset. Leave everything else as it is.
2. Add **Fomoxa Relay Transport** to the object that holds your `NetworkManager`, and give it the settings.
3. Choose that transport in the **Transport** field of the `NetworkManager`.

## 4. Play

The quickest way to a first game is the sample menu. In the Package Manager, open **Fomoxa Relay > Samples**, import **Room Screen**, and drag `RoomScreen.prefab` into the scene. Enter Play Mode, click **Create room**, and enter the code in a second copy of the game.

To use a menu of your own, call `FomoxaRelay`:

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

    public void Leave() => FomoxaRelay.LeaveRoom();
}
```

These calls start and stop the server and the client of the `NetworkManager` for you. Remove your own calls to `StartConnection`.

## Where to go next

- [Rooms](rooms.md): options, properties and what happens when a room ends.
- [Room list and quick join](lobby.md): let players find a room without a code.
- [Matchmaking](matchmaking.md): let waiting players find each other.
- [Removing and banning players](players.md)
- [Saving player data](data.md): coins, items and progress, written by your own machines.
- [Errors](errors.md): every code, and what to do about it.
- [Browsers, blocked networks and direct play](platforms.md)
- [Limits](limits.md)
- [Calling the API from your backend](backend.md)
