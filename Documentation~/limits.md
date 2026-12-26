# Limits

## Rooms

| What | Limit |
|---|---|
| Players in a room | 2 to 256, with the host |
| Room name | 64 bytes of UTF-8 |
| Properties | 16 |
| Name of a property | 1 to 32 letters, digits or `_` |
| Text of a property | 128 bytes of UTF-8 |
| Filtered keys | 8 |
| All of it together, encoded | 512 bytes |
| Filter or rule | 256 bytes |
| State saved for the next host | 65,536 bytes |

## Traffic

Each player may send up to 2000 packets and 2 MiB in a second. What goes beyond that is dropped, as on a busy network. The host counts as one player here, and it sends to everyone, so its traffic is the first to reach the limit in a large room.

## Calls

The SDK slows down and tries again by itself when it meets one of these limits.

| Where | Limit |
|---|---|
| One IP address, over all games | 20 calls in a second, 40 at once |
| One game on one machine | 10 points in a second, 20 at once |
| Your app | Half its player limit in points a second, at least 50 and at most 2000 |

`ListRooms` and `QuickJoin` cost 4 points, `CreateRoom`, `Enqueue` and taking over a room cost 2, and every other call costs 1.

## Players

Your plan sets how many players can be connected through the relay at the same moment, over all your apps. The host counts, and so does every client. Looking at the room list or waiting for a match does not count.

When the limit is reached, new players receive `QuotaExceeded`. On the dashboard you can allow players above the limit instead; they are paid from your balance by the hour and by the gigabyte.
