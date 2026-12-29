# Void Thrashing co-op: 33 SCVs trained, one entry in the S2GS

In one EU co-op game on 29 December 2026 (replay build 98745), the replay
recorded **33 newly trained SCVs**. The matching game summary contained
**one SCV sample**. Its timing fits the 33rd SCV. This supports
[Talv's explanation of what happens after 32 samples of one event type](https://github.com/sc2-arcade-watcher/sc2-file-format-docs/issues/7#issuecomment-7730376028).
The replay and summary alone cannot establish where the earlier samples
were lost.

## Game files

These are unchanged copies of the saved replay and its matching summary
from the local Battle.net cache. Both contain player identifiers. The replay
also contains four in-game chat messages.

| File | Bytes | SHA-256 |
| --- | ---: | --- |
| [Void Thrashing.SC2Replay](../samples/void-thrashing/Void%20Thrashing.SC2Replay) | 101,175 | `1916c3dd09eb6fb4b05bf49a4e4d3d57bc60e3926211a2c2c5d54fc6dc37007d` |
| [Game summary (.s2gs)](../samples/void-thrashing/0d955f5c431ea100ca6c48254fb142f210d51ba179db39d9f4a47d746c6fa81f.s2gs) | 32,248 | `0d955f5c431ea100ca6c48254fb142f210d51ba179db39d9f4a47d746c6fa81f` |

You can check the SCV count and timing directly from these two files using
the handle below. The English labels in our comparison used separate enUS
S2ML tables from the local cache.

## What the two files contain

We paired the replay with the cached S2GS by matching the random seed and
both human players' Battle.net handles in their original slots. The map,
races and results also agreed. Both players won.

| Slot | Commander in replay | Commander code in S2GS | Stored build-order entries |
| --- | --- | --- | ---: |
| 0 | Nova | `Nova` | 24 |
| 1 | Kerrigan | `Kerr` | 64 |

For slot 0, we excluded the 12 starting SCVs at loop zero. All 33 later
SCV births had tracker event type `SUnitBornEvent` and creator ability
`CommandCenterTrain`.

The S2GS contains the SCV handle `{999, 16777284}` once, at zero-based
root 3, instance 9. Its only sample has sequence 117, supply 62/130 and
raw `m_time` 2,977,536. All 143 statistic instances have distinct handles.
The only empty instance list is the final root, index 18.

**There is no second chunk to join.** A repeated-handle check would flag
nothing here, and stopping at the first empty list preserves all 88 entries.

## Which SCV survived?

The replay has `UseScaledTime = false`. In this game, dividing the raw
build-order clock by 256 gives the replay loop. We checked that conversion
against 26 structure and add-on starts and 49 Zerg egg morphs. All 75
matched the replay on the exact loop. The other 13 entries, including the
SCV, have later candidate tracker events.

The stored SCV time converts to **loop 11,631**. In a separate Lockdown LE
match, 36 SCV births followed their corresponding build-order times by
271–272 loops. Applying that observed range to the last two births here
distinguishes them.

| SCV trained | Replay birth loop | Estimated start loop | Fits the stored time? |
| ---: | ---: | ---: | --- |
| 32nd | 11,900 | 11,628–11,629 | No |
| 33rd | 11,903 | 11,631–11,632 | Yes |

Across both players, the 88 distinct sequence numbers leave **33 gaps**
in the inclusive range 0–120. The first 32 SCV birth times fit 32 gaps
in order under the same timing assumption. **One gap remains unexplained.**
The timing permits either 115 or 116 to be that gap.

<details>
<summary>Replay birth loops and missing sequence numbers</summary>

SCV birth loops in replay order, excluding starting workers

```text
324, 595, 866, 1219, 1490, 1761, 2032, 2735, 3006, 3277, 3548,
3835, 4106, 4377, 5953, 6733, 6736, 7660, 7664, 8046, 8087, 8603,
8607, 9122, 9126, 9485, 9490, 10563, 10566, 11260, 11264, 11900, 11903
```

Missing game-wide sequence numbers

```text
0, 2, 8, 12, 14, 18, 21, 25, 27, 29, 31, 37, 43, 51, 66, 72, 73,
74, 76, 85, 86, 97, 98, 105, 106, 107, 108, 109, 110, 111, 112, 115, 116
```

For each birth we subtracted 272 and 271 loops to estimate a start window.
We checked whether that window overlapped the interval between the nearest
stored entries on either side of a gap, allowing loop zero as the lower
bound for sequence 0. We tested each possible extra gap by skipping it and
matching the other 32 gaps to the first 32 births in order.

</details>

## Verification

We decoded the replay with [s2protocol.NET](https://github.com/ipax77/s2protocol.NET)
and read the [build orders](LOCALIZATION_AND_VIEWS.md#build-orders) with
Sc2Depot. A separate check using the [pinned sc2reader binary decoder](../tools/reference/sc2reader/decoders.py)
and Python's ElementTree agreed on all 88 stored samples, their source
positions, values, clocks and English labels. No inferred rows were added.
