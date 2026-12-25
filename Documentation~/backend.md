# Calling the API from your backend

You only need this when you run a backend of your own. A game that has none can skip this page.

Create a **secret key** on the **Setup** tab of your app and send it with every request:

```text
GET https://relay.fomoxa.example/api/v1/apps/app_…/live
Authorization: Bearer sk_…
```

**Never put a secret key into a game.** Whoever holds it can remove and ban your players, delete their accounts, change what you saved about them and change your matchmaking. When a key has leaked, delete it on the dashboard; it stops working within five seconds. On the **Bans** tab you can then find every ban the key made, by the first ten characters of the key.

A secret key belongs to one app. These requests take it, all below `/api/v1/apps/{app}`:

| Request | What it does |
|---|---|
| `GET /live` | How many players are connected now |
| `GET /sessions` | Who is connected; `room`, `userId`, `deviceId` and `ip` narrow it down |
| `DELETE /sessions/{session}` | Removes a player |
| `GET /players/{userId}` | One player: the linked accounts and the bans in force |
| `GET /players?provider=steam&subject=…` | The same, by the id the player has at a login provider |
| `DELETE /players/{userId}` | Deletes the account of a player for good |
| `/players/{userId}/data` and `/player-data/batch` | Saves and reads data of your players; see [Saving player data](data.md) |
| `GET /bans` | The bans, newest first; `target` and `bannedBy` narrow it down |
| `POST /bans` | Bans a player, a device or an address, and removes them if they are playing |
| `PUT /bans/{ban}` and `DELETE /bans/{ban}` | Changes or lifts a ban |
| `GET /host-grants` | The players you let host, newest first, and what they used this month |
| `GET /host-grants/{userId}` | The same for one player |
| `PUT /host-grants/{userId}` | Lets a player open rooms without a room token, or changes the limits |
| `DELETE /host-grants/{userId}` | Takes hosting back; add `?rooms=close` to close the open rooms at once |
| `GET /host-offers` | The Steam DLC that let their owners host |
| `PUT /host-offers/{provider}/{steamAppId}` | Lets the owners of a DLC host, or changes their limits |
| `DELETE /host-offers/{provider}/{steamAppId}` | Takes hosting back from everybody who has it through that DLC |
| `GET /usage` | Players and traffic over time |
| `GET /player-days` | Per day: players who signed in, new players, and how many came back after 1, 7 and 30 days |
| `GET /queues` | The queues of matchmaking |
| `PUT /queues/{queue}` and `DELETE /queues/{queue}` | Change or remove a queue |
| `GET /providers` | The login providers and how many players linked each |
| `PUT /login-required` | Lets only players with a linked account join, or everyone |
| `PUT /providers/{provider}` and `DELETE /providers/{provider}` | Change or remove a login provider |

Keys, plans and deleting an app need a person who is logged in to the dashboard.

## Banning a cheater

When your anti-cheat is sure, let it ban by `userId`:

```text
POST https://relay.fomoxa.example/api/v1/apps/app_…/bans
Authorization: Bearer sk_…
Content-Type: application/json

{ "kind": "user", "target": "usr_…", "note": "aimbot", "playerMessage": "Banned for cheating", "untilUnixMs": null }
```

`kind` is `user`, `device` or `ip`. Leave `untilUnixMs` out, or set it to `null`, for a ban without end. The player reads `playerMessage`. `note` is only for you.

## Letting a buyer host

When a player buys the right to host, let them:

```text
PUT https://relay.fomoxa.example/api/v1/apps/app_…/host-grants/usr_…
Authorization: Bearer sk_…
Content-Type: application/json

{ "maxRooms": 1, "maxPlayers": 8, "maxBytes": 50000000000, "maxCcuHours": 200, "untilUnixMs": null, "note": "Host pack" }
```

Every field may be left out: one room at a time, and no other limit. The request replaces all limits, so send the ones you want to keep. The player must have signed in once, or the answer is `playerNotFound`. What a player used in the month stays counted when you take hosting back and give it again. See [Players](players.md) for the side of the game.

A refused request answers with a JSON body whose `code` names the reason and whose `message` explains it.
