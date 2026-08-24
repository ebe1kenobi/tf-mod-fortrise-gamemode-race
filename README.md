# Race

**Race** game mode: the level is thrown away and replaced by a track — one lane per
archer, side by side, all with exactly the same obstacles, ten screens long by
default. First to the finish line takes the round.

Nobody can touch anybody. Every lane is a sealed corridor, so the whole of TowerFall's
combat disappears and only the movement is left: jumping, wall-jumping, dodging at the
right moment. Those are the things you learn without ever measuring them, because
they are always buried in a fight.

A mod for **FortRise 5** (>= 5.3.3).

## Installation

1. Install FortRise 5 and start the game through `FortRise.exe`.
2. Copy `release/Ebe1.Race` into `<TowerFall>/FortRise/Mods/`.

Settings are under **Options > Mods > Race**.

## Usage

Pick the **Race** mode on the versus screen (left/right on the mode button), then start
the match as usual. Any tower works — the mode never reads its levels, it only borrows
its name.

Archers are placed top to bottom in controller order, and they keep the same lane from
round to round. One archer is enough: on your own the mode is a time trial.

The bar at the top of the screen is the whole track. Each archer is a token of their
own colour, stacked in lane order, and the tokens' order is the race's order. A dimmed
token is somebody who did not make it.

## The chasing wall

The camera cannot show the leader and the last runner at once when three screens
separate them. It either zooms out until the archers are dots, or it drops the last one
off-screen, and then they are playing blind.

With the **chasing wall** on (the default), the camera stays as far back as it can — it
sits on the last runner and is only pushed forward when the leader would fall off the
right edge. A red wall follows the left edge of the screen: it shoves anyone it catches
back into the race, and only kills them if the corridor's own stone leaves nowhere to
be shoved. So the wall does not punish running slowly. It punishes being a full screen
behind.

With it off, the camera frames everybody instead and zooms out as the group spreads,
down to a floor. Nobody is ever pushed; the archers just get smaller.

## The track

The lanes are **identical**. A random layout per lane would give one runner a
three-tile wall where another has flat ground, and the winner would be whoever got
lucky. The layout is rolled once, then copied.

Four obstacles, all built around what an archer can actually do — a plain jump clears
seventeen pixels, so anything taller than one tile needs the wall:

| Shape | How it plays |
|-------|--------------|
| Block | One tile most of the time, two or three now and then. The tall ones cost a wall-jump. |
| Overhang | Stone hanging from the ceiling, two rows left at floor level. Run under it — do not jump. |
| Gate | A wall with a two-row opening sitting just above a low step. Time the jump. |
| Stairs | Two or three one-tile steps. Free height, if you keep your speed. |

Lane height follows the number of runners: ten rows for one or two archers, down to
five for five and more. The screen is always 240 pixels tall, and comfortable lanes for
eight of them would mean zooming out until nobody can see themselves.

## Settings

| Setting | Default | Effect |
|---------|---------|--------|
| track length (screens) | 10 | Track length, in 32-tile screens. |
| obstacle density | 5 | 0 is a flat sprint, 10 is cluttered. |
| identical lanes | on | Off gives every lane its own layout. Chaotic, and not a fair race. |
| chasing wall | on | See above. Off swaps the camera for a zoom-to-fit. |

## Notes

The generated level is far larger than the 32x24 room the game knows how to load, so
the mod unlocks the loader's hard-coded dimensions and the tile canvas for the duration
of a race, and switches off screen wrapping — which is wired to 320 by 240 pixels in
absolute coordinates and would fire from the second screen onward. All of it is scoped
to the mode: outside a race, this mod does not exist.
