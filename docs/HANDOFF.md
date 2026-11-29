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
- **This session: the inputs queued** (the plan's next step for rooms). `TrafficInputs.cs` (part of `TrafficLive`): every change the game
  makes to the traffic goes through one queue applied at the start of the next step, in the order made: `TakeBody`, `GiveBody`,
  `LoseMicro` (was `Mi.LoseCar` from outside), `LoseCar`, `Freeze`, `LetGoByBody`, `TookBody`, `WindBack`, `SkipAhead`, and the
  readings (`Read`, the last before a step). `TrafficLive`'s old methods of those names are now private `Do...`; the game and trafficsim
  never call `Micro`'s `TakeBody`/`GiveBody`/`LoseCar`/`Read` themselves. The queue is `[NonSerialized]` (this machine's own until
  `TrafficRoom` sends it), so `TrafficState` is unchanged.
  - A take's result comes at its step: `Taking(c)` is true meanwhile, and `TrafficPhysics` (and trafficsim's stand-ins) drive the body as
    if taken; if the car left the micro first, the body is let go as one whose car parked. `TakeNearest` skips a car being taken.
  - Between a change and its step the game's questions see it as made: `Losing(c)` (the car drawn nowhere, so the drawn copy doesn't
    show beside its loose body), a held car drawn where it was held (`Pose` clamped to the hold's time), `Frozen`, `DueOut` (a let-go
    pending isn't due again), `WayOf` (wound back), `SkipAsked` (what `TrafficCars` compares the sky's skip with).
  - Players' places and bodies and `OtherBodies` stay fields read at the step (`Mi.Move`): already the latest before the step; `TrafficRoom`
    will set them from the bundle.
  - trafficsim: the same calls as the game (queued), its loops treat `Taking` as taken and a wreck being lost as gone; the lost cars'
    "came back" check skips a car whose loss waits for the step. Results the same as before on seeds 1 to 3 but seed 2 took 129 bodies
    (was 131) and seed 3 179 (was 180), and seed 3's held car "moved 0.12" (was 0.00, limit 0.6): the small settle a car on its way has
    as it is held, which the test used to measure as the jump at the hold and now sees a step later.
  - In game: `docs/TESTING.md` item 77 (nothing should look different).
- Still open: item 77 in game; `TrafficRoom` (below).

## Next

1. Done: the owner passed items 74, 75 and 76 in game (2026-11-29). The log: 123 to 138 fps, the traffic 0.6 to 1.4 ms a frame, the
   worst frame (25.5 ms) an origin shift with tiles loading.
2. Done: the inputs queued (this session). In game: item 77.
3. **Next: `TrafficRoom`** (pure, modelled on `DeerRoom` and the old `TrafficRoom.cs` on `traffic-test-branch`): each machine sends its
   queue (`TrafficInputs`' `Change`s and readings) and its player's place and body stamped with the step; the host closes each step's
   bundle and sends it; every machine applies a bundle at its step (`ApplyInputs` from the bundle instead of the local queue) and steps
   only on bundles; who drives a physics car settled in the bundle (first take in a step wins); the state hash every few seconds; a late
   joiner given `TrafficState`. A trafficsim room check on pretend machines (every machine's state byte for byte the host's). Then
   `EventLink` carries its messages and `TrafficCars` draws stand-ins.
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
- This session: check.sh compiles (the same one warning); `TRAFFICSIM_GAME=only` seeds 1 to 10 and `TRAFFICSIM_STATE=only` seeds 1 to
  10: all checks pass; meshcheck builds. The full trafficsim on 1 to 32 wasn't rerun (its phases 2 to 4 don't use `TrafficLive`).
- In game: items 74, 75 and 76 passed (2026-11-29).
