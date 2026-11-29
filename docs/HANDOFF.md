# Handoff

The one handoff: **overwrite it** at the end of each session with where things stand and what is next. Don't append history or dated
session notes; git keeps them (`git log -p docs/HANDOFF.md`). Standing decisions go in `docs/PLAN.md`, open in-game tests in
`docs/TESTING.md`, finished research in `docs/research/`.

Last written 2026-11-29.

## Where things stand

- **Branch: `traffic-rework-branch`** (the owner: stay on it). The traffic is being rebuilt from scratch: **read
  `docs/TRAFFIC_REWORK.md` first**. The old traffic is on `traffic-test-branch` (kept, not to be worked on, but **read it for what it
  already solved**). `traffic-rework-vanish` holds the last session's tried-and-dropped kerb reroute; what was worth keeping from it is
  now on this branch (the vanish check, the parking count, a car sent on from a full lot keeping its place); the branch can go.
- Phases 0 to 5 built; phase 6 (rooms) begun (`TrafficState`, done); see the plan's next steps below.
- **This session: parked cars on their springs** (the owner: the old traffic branch's suspension fix brought in; a parked car's springs
  were at full length and a physics car taking its place bounced onto them). Ported from `bea2e17` and `3e48373` (on `main` since
  0.32.1): `TrafficRest.cs` as it was; in `TrafficCars` the shared `Rest`, `LearnRestFrom` (from the first warm body, once its
  controller's `Start` has run), `ApplyRest`, `Stand` at the rest height and pitch with the surface's suspension offset (`Ground` reads
  the `HandlingModifier`); in `TrafficPhysics` `WarmPool` learns it, `PlaceAsDrawn` (all three places a body takes a drawn car's place:
  moving, on its way, contact) and `TrafficBody.Settle` (springs' `lastLength`, wheels at rest). No deferred settle (`settleLater`) is
  needed here: the rework only ever uses woken bodies from the pool. The solver's check (from the old `trafficview`) is now the first
  thing `trafficsim` runs. In game: `docs/TESTING.md` item 76.
- **Last session: parking that exists** (the owner: the cars vanishing at their stop are fixed by building the parking, not routing round
  it). The world changed (car parks took house plots): everyone in a room needs the same build. In game: `docs/TESTING.md` item 75.
  - **Car parks** (`Town.CarParks`, `LotKind.CarPark`): every town and village, sized to what its high street, offices and church bring
    at once (1.5 a tower, 0.7 a high-street shop, 2 a church, worked out from the plans over 29 seeds; half as many again, 12 at least)
    plus its residents' bays (from its terrace plots, `ResidentsOf`); nearest its middle, each kept 45 along its road from a junction,
    out of the water; up to 12 a place (Kingsbridge and Westhaven have 12, a village one or two). Layout: aisles running back from the
    road, open to it, a column of 90° bays either side (a first layout with rows along the road left the back row's cars no way out but
    round the rows' ends, which the way planner can't drive). `Buildings` paints them (`SurfaceTurned`), `TrafficParking.Spaces` lists
    them. A high street's, the offices' and a church's draw goes to their place's car parks by their bays (`Traffic.Draws`). Every lot's
    capacity in the meso is its drawn bays (`TrafficParking.Usable`), less its residents' bays.
  - **Home spaces** (`TrafficParking.Homes`, fixed with the world, worked out in `Traffic.Ensure`): every car of a house in its garden on
    the grass beside it or in front; every terrace car at the kerb near its door (on a lane too, up on the sidewalk; never on a main road,
    within 10 m of a junction, across a lot's front, nor on both sides of a dead end); a household whose cars still don't fit lives in the
    nearest car park's residents' bays within about 150 m (`Household.Lot`, 189 households); one with no room even so keeps fewer cars
    (24 cars of 3,362). Visitors at the kerb by the door, else on the host's ground, else (a car park household) a public bay.
  - **No vanishing:** the meso asks the game whether an arriving car has a space it is drawn in (`Meso.Room`), and a full place sends it
    on from where it stands (`SendOn`, `Resend` for a micro car; the old way re-entered it from the next place's road: a jump).
  - **Ways in and out:** a car park bay by its set way (`Manoeuvre.Bay`: off the lane into the aisle, down it, one arc into the bay; out,
    one arc backing out to face the road, up the aisle, onto the lane; the planner if that isn't clear; 98% are the set way). Kerb
    spaces 22 apart (6.7 m; at 19 a car between two parked ones took seven moves and touched them). A car leaving or coming home to a
    space at the kerb is routed to set off and arrive the way it faces (`Meso.Facing`, `ArriveFacing`, turning round reckoned 60 s).
    A micro car slows from the stretch before for a stop just past a junction (`Micro.SoonStop`; it used to learn of it on the stretch
    itself, too late, and overshoot by 90).
  - Household count: 1,904 before, 1,775 now (the car parks took plots). Each town and village's car parks and bays:
    `TRAFFICSIM_PARKING=1`.
- **trafficsim changes** (said plainly, as the owner asked about tests being cheated before):
  - New: the vanish check in the game day (a drawn car going to nothing or coming from nothing within 400 units of the player fails;
    every vanish anywhere tallied by cause). Before this session it was never checked.
  - `PhysicsDay`'s stand-in body, rejoining its line, braked at a frame's worth of what its driver asked (−26 asked gave −0.65): a shoved
    body ran into the standing car it was told to stop behind. It now brakes as the game's `TrafficBody.Rejoin` does. A test bug, not the
    game's.
  - The block check asked for a queue of two wherever cars had come through in the minute before; it now asks for two, or as many as
    came up behind the block at least 10 s before it went (on seeds 4, 5 and 9 one car or none came). The contact check's "the day
    stopped" asked for a departure in a five-minute window that now falls at night; it now asks only if a car was due to leave in it.
  - Two faults the new traffic patterns brought out, fixed in the simulation: a junction group turning micro placed two of the meso's
    cars in one another at two junctions whose boxes touch (`Micro.PassingOverlap`: it waits up to 2 s more); a shoved body counted
    back on its line right beside a car on a merging connector, which ran into it (`MicroPhysics.ClearOfCars`).
  - meshcheck didn't compile on this branch (it still built `TrafficCars.cs` and `TrafficPhysics.cs`, which need Unity): they are now left
    out of it, and it passes.
- Still open from before: the item 74 in-game test; the inputs as bundles and `TrafficRoom` (below).

## Next

1. Done: the owner passed items 74, 75 and 76 in game (2026-11-29). The log: 123 to 138 fps, the traffic 0.6 to 1.4 ms a frame, the
   worst frame (25.5 ms) an origin shift with tiles loading.
2. **Next: the inputs as bundles** (not started; a fresh session). Found so far, the changes the game makes from outside
   (`TrafficCars.cs`, `TrafficPhysics.cs`): `live.PlayerX`/`PlayerZ`/`HasPlayer`/`PlayerBody`/`HasBody` and `live.OtherBodies` (set every
   frame, read in `Mi.Move` at the step: already "the latest before the step"); `live.Mi.Read` (every frame before `Advance`, the last one
   counts); `live.SkipAhead` (`TrafficCars` ~741); and the ones applied at once mid-frame, which are the real work: `Mi.TakeBody` (4
   calls, its bool used at once: lines ~349, 460, 784, 916), `Mi.GiveBody` (2), `Mi.LoseCar` (2), `live.LoseCar` (4), `live.Freeze` (3),
   `live.LetGoByBody` (2), `live.TookBody` (2), `live.WindBack` (1). Some are followed in the same frame by queries on what they changed
   (`Frozen`, `ByBody`, `TookBody` then `Freeze(false)`, `LetGoByBody` then `TakeBody(.., true)`): read those call sites first. `TrafficLive` takes every change from outside
   through one queue applied at the start of a step (`Mi.Read`, `TakeBody`, `GiveBody`, `LoseCar`, `Freeze`, `LetGoByBody`,
   `TookBody`, `WindBack`, `SkipAhead`, the players' places and bodies, `OtherBodies`); a change's result (`TakeBody`'s bool) is known
   only after that step, so `TrafficPhysics` waits for it. The micro's `PX`/`PZ` then take every player. trafficsim's physics checks must
   still pass.
3. Then `TrafficRoom` (pure, modelled on `DeerRoom` and the old `TrafficRoom.cs` on `traffic-test-branch`) and a trafficsim room check;
   then `EventLink` carries its messages and `TrafficCars` draws stand-ins.
4. Later: the last 24 cars without room at home (more residents' bays where a town's 12 car parks are full); visitors to a car park
   household aren't counted in its public bays by the meso (rare: about two visits at once in the whole map); drop the contact
   physics' handling of cars pulling in or out and `Brake` if nothing needs them; `TrafficLive.Advance` on a worker if the frame time
   shows it; seeds 65 to 96 now and then; right on red when it shows; the hole at (11145, -10111) and four end kinks.

## Working with the owner

- The owner doesn't know the map's place or street names and hasn't memorised the map: never ask them to decide about a place by its
  name or node number. Make the call yourself, and when you do need them, show a picture.
- **Check the old branch first.** Much of what phase 5 needs was solved on `traffic-test-branch`; the owner was angry at being offered
  designs from scratch for a solved problem. Keep answers short and do the work.
- The cars steer with the front wheels (the owner asked); say "the path is the rear axle's line" plainly if it comes up.
- Homes: the owner's words, "they literally just park in the grass outside the house". Every car is drawn somewhere.

## Checks

- `tools/check.sh` (HalfGripRefs' game, the stub HalfGripTools built from `tools/halfgriptools-stub`): compiles (one unused-field
  warning).
- `trafficsim` `TRAFFICSIM_GAME=only` seeds 1 to 10: all checks pass.
- The full trafficsim on 1 to 32: all checks pass (its game day for seed 1 rerun after the last physics change: passes).
- `TRAFFICSIM_STATE=only` seeds 1 to 10: all checks pass.
- meshcheck: all checks pass. preview: passes (52 car parks, 1,392 bays); farview passes.
- The stub HalfGripTools: `dotnet build tools/halfgriptools-stub/HalfGripTools.csproj -c Release -p:GameDir=<game> -o <dir>`.
- Tools look for `../halfgriprefs/game`; with the repo cloned as `HalfGripRefs`, a symlink `halfgriprefs -> HalfGripRefs` does it.
- This session: check.sh compiles (the same one warning); trafficsim's rest check passes (24 cases, worst 0.00000). The traffic's
  simulation wasn't touched, so its day checks weren't rerun.
- In game: items 74, 75 and 76 passed (2026-11-29).
