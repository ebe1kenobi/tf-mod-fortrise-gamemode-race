# Race

**Race** game mode: the level is thrown away and replaced by a **circuit** — a ring
several screens wide, shared by every runner. The bow becomes a **grappling hook**, the
camera moves forward on its own, and the first to complete their laps takes the round.

Nobody can touch anybody: no arrows, no stomping. The whole of TowerFall's combat
disappears and only the movement is left — running, wall-jumping, swinging, dodging at the
right moment. Those are the things you learn without ever measuring them, because they are
always buried in a fight.

A mod for **FortRise 5** (>= 5.3.3).

## Installation

1. Install FortRise 5 and start the game through `FortRise.exe`.
2. Copy `release/Ebe1.Race` into `<TowerFall>/FortRise/Mods/`.

Settings are under **Options > Mods > Race**. Log lines go to
`<TowerFall>/FortRise/Logs/`.

## Usage

Pick the **Race** mode on the versus screen (left/right on the mode button), then start
the match as usual. Any tower works — the mode never reads its levels, it only borrows its
look.

One archer is enough: on your own the mode is a time trial against the camera.

## The circuit

A closed ring: a straight along the bottom, a climb up the right side, a straight along
the top, a drop down the left side, and round again. Everyone runs the same track — there
are no lanes any more, so overtaking means taking a route the other did not.

- **The direction** — a ring looks the same both ways, so three chevrons slide toward the
  right at the start and fade once everyone is running.
- **The finish line** — a black and white checkerboard across the bottom straight, with a
  pulsing glow so you see it from afar. It only counts **one way**, and a lap only counts
  if you passed the discreet **checkpoint** on the top straight since your last crossing:
  stepping back and forth over the line earns nothing. The start, just before the line,
  is not a lap.
- **The climbs** — the two ends of the ring narrow into **shafts four tiles wide**: forty
  pixels is a wall-jump from one side to the other, so a shaft is climbed by the gesture,
  not by precision. When the lane is too thin to narrow, slabs alternate left and right as
  a slow but sure ladder.
- **The straights** — islands at mid-height (go under or over, your call) and one-tile
  steps on the floor: an archer jumps seventeen pixels, so a two-tile step would be a wall.
  Nothing ever blocks the full height of the corridor.
- **The traps**, on the floor of the straights only: **mud** slows you down, **hot
  coals** burn and make you hop, and rare **spike balls** sweep the corridor. A death is
  not the end: you go back to the start line with your laps kept — the time lost walking
  back is the price.

## The grappling hook

The shoot button no longer fires arrows: it throws a hook, the **Worms** way.

| Input | Effect |
|-------|--------|
| Shoot | throw the hook at the **exact** angle of the stick (no eight-way snapping) |
| Release | the hook stays attached — you swing |
| Up | shorten the rope |
| Down | lengthen it |
| Shoot again | let go, keeping your speed |

**Shortening the rope speeds you up**, and not by a flat bonus: a pendulum whose rope gets
shorter keeps its angular momentum, so its speed grows as the radius shrinks. Pull at the
bottom of the swing, when you are fastest, and you gain a lot; pull at any time and you
gain little. The gain is capped so a rope pulled to nothing does not fling you across the
map. Reach is 190 pixels.

Holding the button to reel in was tried first: it tied the rope to the press, so you
could not swing for long without reeling, nor throw and aim freely. Two separate axes —
the button to grab and let go, the stick for the length — leave both free.

The bow, the aimer and the arrow counter are hidden during a race.

## The camera, and the edge that crushes

The track never fits on one screen, so the camera follows the middle line of the ring at
a **constant speed**, in the direction of the race, starting again at each lap. It waits
for nobody — not even the leader. A camera that followed the leader let the leader set the
pace: slowing down was enough to release the pressure. Moving on its own, it is the same
clock for everyone, and that is what you race.

The edge of the screen is a wall. It pushes whoever falls behind — left, right, up or down
depending on where you are on the ring — and a runner **pinned against it** for more than
a few seconds (3 by default) is **crushed** and out of the race.

## End of the round

The first to complete their laps takes the round. The others get fifteen more seconds,
then a ranking shows finishing order and times, with those who did not finish listed too.
Nobody finishing within six minutes ends the round without a winner.

The bar at the top of the screen is the whole race, laps included: each archer is a token
of their colour, stacked so two runners side by side remain two tokens, with tick marks
for the laps and a small checkerboard at the end.

## Settings

| Setting | Default | Effect |
|---------|---------|--------|
| ring width (screens) | 4 | width of the circuit, in 32-tile screens (2 to 12) |
| ring height (rows of 10px) | 30 | height of the circuit (20 to 144). Low gives a flat ring where the sides are a step; tall turns it into a climb |
| lane thickness (cells) | 14 | thickness of the corridor (6 to 24) |
| obstacle density | 5 | 0 is a bare ring, 10 is cluttered (islands, steps and traps) |
| laps | 1 | laps to complete (1 to 20) |
| camera speed (tenths of px/frame) | 10 | **the difficulty knob**: 10 is one pixel a frame, a bit slower than a running archer |
| seconds pinned before crushed | 3 | how long you can resist the edge (1 to 15) |
| start on the top straight (test) | off | diagnostic switch; leave it off to play |

## Notes

The generated level is far larger than the 32x24 room the game knows how to load, so the
mod unlocks the loader's hard-coded dimensions and the tile canvas for the duration of a
race, and switches off screen wrapping, which is wired to 320 by 240 pixels. The game's
"spawned inside a solid" rescue is also switched off: on a generated circuit the whole
level is one solid whose top is zero, and the rescue sent every runner to the top of the
world. The start area is cleared instead, and the log says if the rescue would have acted.
There is no miasma: the race has its own clock. All of it is scoped to the mode — outside
a race, this mod does not exist.

## Build / deployment

From PowerShell only (building also deploys under the project name; see the note on double
deployment):

```
dotnet build VSCode
cmd /c 'set "NoDefaultCurrentDirectoryInExePath=" && cd /d D:\__dev\code\tf-mod-fortrise-gamemode-race\script && .\release_deploy.bat'
```
