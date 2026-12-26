# Room Screen

A menu for a game that has none yet. It creates a room, joins one by its code or an invitation, joins quickly, finds a match with other waiting players, gathers friends in a party, lists the open rooms and tells the player why something failed. Inside a room it shrinks to a small bar with the room code, **Copy**, **Invite** and **Leave**. When the room is lost, the menu returns with the reason. When your game lets a room outlive its host, the bar stays and says that the room is moving to another player.

| File | Contents |
|---|---|
| `RoomScreen.prefab` | The screen: a `UIDocument` and `RoomScreen` |
| `RoomScreen.cs` | The behaviour. It only calls `FomoxaRelay` |
| `RoomScreen.uxml`, `RoomScreen.uss` | The layout, and the colours and sizes |
| `RoomScreenCopy.jslib` | Copies a text in a WebGL build, where Unity cannot reach the clipboard |
| `RoomScreenPanel.asset`, `RoomScreenTheme.tss` | The panel that scales the screen, and Unity's default runtime theme |

The files are yours after the import: change the texts, the style or the behaviour as you like.

## Use it

1. The scene needs a `NetworkManager` whose transport is a `FomoxaRelayTransport` with its settings assigned.
2. Drag `RoomScreen.prefab` into the scene and enter Play Mode.
3. Click **Create room**, give the code to a second player and let them click **Join**.

**Quick join** takes the fullest room with a free place and creates one when there is none. A created room uses the options in the Inspector of `FomoxaRelayTransport`; the screen only sets its name.

**Find match** waits for other players in the queue `default`, shows how long, and enters the room of the match by itself. The queue starts a match from two players. At least one of them must run a build that can host: the settings hold a room token and the game does not run in a browser.

**Create party** starts a party with the name in the field next to it. **Copy party invitation** gives the text for the friends, who paste it into the field for the room code. The leader clicks **Find match**, and everybody in the party enters the same match. The party stays together until its players leave it.

**Invite** copies an invitation: a link when the settings have an **Invite Page** or the game runs in a browser, and a short text otherwise. A friend opens the link, or pastes the text into the field for the room code. A player who receives an invitation inside another room is asked before the screen leaves that room.

## Good to know

- Remove or hide your own buttons that call `StartConnection`. A room is not opened while a connection runs.
- The list is read when the screen appears and when the player clicks **Refresh**, not all the time.
- A browser cannot host a room, so a WebGL build hides **Create room**, and **Quick join** only looks for a room. Create the room in a build for another platform. **Find match** works in a browser, but never makes it the host.
- A browser may refuse to copy, for example on a page without `https`. The screen then shows the text in a box of the browser, ready to be copied by hand.
- With two `FomoxaRelayTransport` in the scene, assign the one to use to `FomoxaRelay.Transport`.
