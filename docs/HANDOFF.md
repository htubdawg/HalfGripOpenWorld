# Handoff

The one handoff: **overwrite it** at the end of each session with where things stand and what is next. Don't append history or dated
session notes; git keeps them (`git log -p docs/HANDOFF.md`). Standing decisions go in `docs/PLAN.md`, open in-game tests in
`docs/TESTING.md`, finished research in `docs/research/`.

Last written 2026-11-29.

## Where things stand

- **Branch: `traffic-rework-branch`** (the owner: stay on it). The traffic is being rebuilt from scratch: **read
  `docs/TRAFFIC_REWORK.md` first**. The old traffic is on `traffic-test-branch` (kept, not to be worked on, but **read it for what it
  already solved**). `traffic-rework-vanish` holds a tried-and-dropped kerb reroute; what was worth keeping is on this branch; it can go.
- Phases 0 to 5 built; phase 6 (rooms): `TrafficState`, the inputs queued, and now **`TrafficRoom`** (lockstep) built and run in game.
- **This session: `TrafficRoom`** (`OpenWorld/src/TrafficRoom.cs`, pure).
  - `TrafficInputs`: each step applies a `Bundle` of every machine's `Inputs` (player place and body, loose bodies, changes, readings).
    Alone, `Advance` makes it from this machine's queue (`TakeOutgoing`) at each step: results identical to before (trafficsim's game
    day for seed 1 the same line for line). In a room, `Source` gives the host's bundle for step `Steps` (null: wait); the host
    `Leads` (paced by its clock), another machine steps on every bundle come, whatever its clock.
  - Who drives a body is state: `bodyBy` per car, `DriverOf(i)`, `DrivenHere(i)` (`Taking` or driven by `Local`). A take of a car
    another machine drives is dropped (first in a step wins); only the driver's readings, give-back and wreck count. `frozenBy`,
    `HolderOf`. `Input.Left` (from the host): the leaver's bodies given back at their last reading (`Micro.BodyReading`), its holds let go.
  - `PlayerX/Z`, `HasPlayer`, `PlayerBody`, `HasBody`, `OtherBodies` are now `[NonSerialized]` (each machine's own; set every frame).
    The micro's players and bodies come from the applied bundle (`stepIn`, state). trafficsim's `StateDay` now sets `HasPlayer` each step.
  - `TrafficRoom`: inputs to the host (at once on a change, else every half step); the host closes each bundle as the step is due
    (a machine not heard from held as last heard), sends it and applies it read back from the bytes (floats as sent); a hash every 20
    steps (`TrafficLive.Hash`: poses, drivers, holders); Hello with the step a machine is at (bundles since resent if kept, 240 steps,
    else `TrafficState`); out of step asks for the state again; pieces over 3,800 bytes; `PlayerLeft`/`PlayerJoined`.
  - Game: `EventLink` routes tag 0x7B and sends (`TrafficToHost/All/One`), passes players joining and leaving; `TrafficCars` makes a room
    when the traffic is built in a room, attaches it, loads a sent state on a worker (physics cars let go, then attached), stands still
    while waiting, sends inputs after reading its physics cars, and on another machine draws behind its clock as far as the bundles are
    (`drawBehind`, eased back). `TrafficPhysics` lets a body go when its take lost (`DrivenHere`).
  - trafficsim `TRAFFICSIM_ROOM=only` (`RoomDay.cs`): five pretend machines, seeds 1 to 10 pass (every machine's state byte for byte the
    host's at every 240 steps, none out of step, lag 0.25 s, about 70 of 415 takes lost to another's in the same step, 1 state and 40
    bundles resent, the largest message 3,800 bytes). Checked it fails if the host applies its own unrounded bundle.
  - In game: `docs/TESTING.md` items 77 (alone) and 78 (a room, two machines).
- Not done for rooms yet: handing a physics car on to a clearly nearer player; stand-ins (a car another machine drives is drawn from the
  simulation, so a car on its side or burning looks so only on its driver's machine; the old room's `Playback` and `Damage`); another
  machine's loose bodies (wrecks) aren't drawn here (the drivers see them); a client's readings are stamped with its own clock.

## Next

1. In game: items 77 and 78 (the owner).
2. **Next: physics cars in a room** (the old `TrafficRoom.cs` on `traffic-test-branch` for the rules): the nearest player's machine takes
   a car, hands it to a player clearly nearer (120 from its driver, under half as far), stand-ins drawn from unreliable states about 15 a
   second played a little behind (`Playback`), hits on a stand-in sent to its driver (`Damage`), loose cars' bodies drawn everywhere;
   on a client the contact sweep looks 0.5 s ahead. Extend `RoomDay` with hand-overs.
3. Later: the last 24 cars without room at home; visitors to a car park household aren't counted in its public bays by the meso;
   drop the contact physics' handling of cars pulling in or out and `Brake` if nothing needs them; `TrafficLive.Advance` on a worker if
   the frame time shows it; seeds 65 to 96 now and then; right on red when it shows; the hole at (11145, -10111) and four end kinks;
   `tools/jview` doesn't build (10 errors, `TrafficCars.cs` needs `Weather`/`Sky`: was so before this session).

## Working with the owner

- The owner doesn't know the map's place or street names and hasn't memorised the map: never ask them to decide about a place by its
  name or node number. Make the call yourself, and when you do need them, show a picture.
- **Check the old branch first.** Much of what phase 5 needs was solved on `traffic-test-branch`; the owner was angry at being offered
  designs from scratch for a solved problem. Keep answers short and do the work.
- The cars steer with the front wheels (the owner asked); say "the path is the rear axle's line" plainly if it comes up.
- Homes: the owner's words, "they literally just park in the grass outside the house". Every car is drawn somewhere.

## Checks

- `tools/check.sh` (HalfGripRefs' game, the stub HalfGripTools built from `tools/halfgriptools-stub`): compiles with no warnings.
- The stub HalfGripTools: `dotnet build tools/halfgriptools-stub/HalfGripTools.csproj -c Release -p:GameDir=<game> -o <dir>`.
- Tools look for `../halfgriprefs/game`; with the repo cloned as `HalfGripRefs`, a symlink `halfgriprefs -> HalfGripRefs` does it.
- This session: check.sh compiles with no warnings; trafficsim `TRAFFICSIM_GAME=only` seeds 1 to 10, `TRAFFICSIM_STATE=only` 1 to 10
  and `TRAFFICSIM_ROOM=only` 1 to 10: all checks pass. meshcheck, preview, eventsim, deersim and farview build. The full trafficsim on
  1 to 32 wasn't rerun (its phases 2 to 4 don't use `TrafficLive`). In game: items 74 to 76 passed (2026-11-29).
