# Room Screen

A menu for a game that has none yet. It creates a room, joins one by its code, joins quickly, finds a match with other waiting players, lists the open rooms and tells the player why something failed. Inside a room it shrinks to a small bar with the room code, **Copy** and **Leave**. When the room is lost, the menu returns with the reason.

| File | Contents |
|---|---|
| `RoomScreen.prefab` | The screen: a `UIDocument` and `RoomScreen` |
| `RoomScreen.cs` | The behaviour. It only calls `FomoxaRelay` |
| `RoomScreen.uxml`, `RoomScreen.uss` | The layout, and the colours and sizes |
| `RoomScreenPanel.asset`, `RoomScreenTheme.tss` | The panel that scales the screen, and Unity's default runtime theme |

The files are yours after the import: change the texts, the style or the behaviour as you like.

## Use it

1. The scene needs a `NetworkManager` whose transport is a `FomoxaRelayTransport` with its settings assigned.
2. Drag `RoomScreen.prefab` into the scene and enter Play Mode.
3. Click **Create room**, give the code to a second player and let them click **Join**.

**Quick join** takes the fullest room with a free place and creates one when there is none. A created room uses the options in the Inspector of `FomoxaRelayTransport`; the screen only sets its name.

**Find match** waits for other players in the queue `default`, shows how long, and enters the room of the match by itself. The queue starts a match from two players. At least one of them must run a build that can host: the settings hold a room token and the game does not run in a browser.

## Good to know

- Remove or hide your own buttons that call `StartConnection`. A room is not opened while a connection runs.
- The list is read when the screen appears and when the player clicks **Refresh**, not all the time.
- A browser cannot host a room, so a WebGL build hides **Create room**, and **Quick join** only looks for a room. Create the room in a build for another platform. **Find match** works in a browser, but never makes it the host.
- A browser does not let Unity write to its clipboard, so a WebGL build hides **Copy**.
- With two `FomoxaRelayTransport` in the scene, assign the one to use to `FomoxaRelay.Transport`.
