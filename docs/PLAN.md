# Plan

Long-term goals and the owner's standing decisions. What is being worked on now, and the next step, is in `docs/HANDOFF.md`. Finished
work is in git history (this file held it until the 2026-11-25 cleanup), and finished research is in `docs/research/`. Each PR runs
`tools/check.sh`, `tools/preview` and `tools/meshcheck` before it goes up, and adds checks for what it fixes. Keep this file to goals:
when one is done, delete it here.

## Standing decisions (don't reopen)

**General**
- Copy or call no code from the Multiplayer mod or anyone else's (`RemoteCar`, its smoothing, ...): our own, written from the idea, so
  the mod is free of any licence. Its source may be read (`github.com/4l3x4nd3r0/halfgripmods`, `mods/Multiplayer/src`).
- The mod's messages go over HalfGripTools' `ctx.Net`, never the Multiplayer mod's AI sync.
- Sounds reuse the game's own clips; never synthesize a sound.
- The room's host settles anything shared (events, deer, traffic); the host never changes (the room ends when it leaves).

**Shoopz, the start** (the owner, 2026-12-01)
- The spawn is Shoopz, a Sheetz parody filling station off the road where the spawn was: Sheetz's red and white (and brick store) kept,
  only the name changed ("a parody would not change the color scheme"). Every player nosed into a bay facing the store; 20 bays for a
  full room. A garage at a pump. Traffic kept out of it. No start lights or grid marks at the spawn; the events keep theirs.
- Keep it simple for now; characterizing it (stone tower, awnings, patio, menu boards) comes later, and so does whether the other
  filling stations become Shoopz. No drive-thru.

**Traffic** (being rebuilt from scratch on `traffic-rework-branch`: `docs/TRAFFIC_REWORK.md`)
- Cars are NPCs on schedules, perceived and measurable as carrying on outside any player's view (the owner, 2026-11-26: ambient
  traffic round the players with no schedules is "unacceptable"). Traffic must be realistic and interactive. Cars out of view may be
  culled from drawing (they carry on in the simulation).
- Follow the PA Driver's Manual (PUB 95; `docs/research/TRAFFIC_RULES.md`). Drive on the right (Pennsylvania).
- No roundabouts, ever.
- Following distance 2 s at most (1.5 s in the old traffic).
- Right of way, not first come first served: main roads (and the obvious through road among equals) never stop for side roads. No
  stop signs needed; painted lines or signs later, as looks only.
- Every moving car near the player stays a physics car, oncoming ones included. Never propose limiting physics cars by direction or
  by whether the player is closing on them (refused twice).
- Traffic lights: their logic is built and they are drawn, American style (mast arms, yellow heads; the owner asked on 2026-11-25). Ask before adding lights anywhere new.
- A wreck is not a kill (no `EnemyKilled`, combo, lifesteal); traffic cars never get modded items or bodies.
- **No car is ever hidden** (the owner, 2026-11-26: "The cars cannot get hidden that is unacceptable"; it overturns the rule of
  2026-11-23 that hid a late car overlapping another). A drawn car with something in its way the day doesn't know of (a physics car, a
  late car) slows and waits behind it as a driver would, and runs late. Only a wreck goes (it burns and explodes, as the game's do).
- **No allowances in the traffic tests** (the owner, 2026-11-26: "we need to get serious and you need to stop cheating the traffic
  tests"). A check fails on any visible fault (two cars in each other, a crossing in a box, a car standing for minutes, a car drawn
  through another), never "at most N"; a test never skips the cases that would fail or excuses a fault because the day does it too;
  and trafficview drives the game's own rules (no rule only in the game, none only in the test). Report the failures as they are.
- The highway (the owner, 2026-11-25): no overpasses or underpasses anywhere (no interchanges); at-grade junctions, traffic lights
  where needed are fine. "The median is not meant to be used as a lane": no median lanes to merge from, no cars standing in the
  median; dedicated left-turn lanes, with left-turn arrows where there is a light. The median stays mostly open so players can cross
  into the oncoming traffic at will; K-rails here and there; a wide grass median. Keep the general route (it may change a little)
  and the wrap.
- Kingsbridge's node 6 (the owner, 2026-11-25: "install the actual turn lane"): a real left-turn lane, the road widened and painted,
  with a left arrow at its light (since 2026-11-26 a flashing yellow arrow only: a green arrow made the average trip stand 38 s
  against 31.5 s; the owner, 2026-11-26: keep the flashing yellow only). Turn lanes go "everywhere it makes sense to have one" (the owner, 2026-11-26): decided by the
  engineering and the numbers, not asked about one by one. "There is no possible way that having uncontrolled intersections is
  optimal" (the owner, 2026-11-26): more turn lanes and control; four-way stops are fine (a stop sign model later).
  Shown that the US rules (MUTCD) warrant no new light or four-way stop at the game's counts, the owner chose "both, Kingsbridge
  first": fix Kingsbridge's queues first, then try lights and four-way stops at more junctions, keeping each that doesn't make the
  per-trip waiting worse.
- No centre turn lanes (two-way left-turn lanes): "those are extremely dangerous and hard to read" (the owner, 2026-11-26). Turn
  lanes are separate bays at each junction, never running back through the junction behind. Next: turn lanes on the ways into
  Kingsbridge's light (a right-turn lane for the cars coming up from the trunk turning to Pinewick; the Pinewick road split left and
  right at the light), then left-turn bays at the link's other junctions where the gap allows, each kept only if it helps.
  A turn lane may run back through the junction before it, marked as a through lane there ("we can have the left lane extend beyond
  a junction if its marked as a left/straight lane at the first one", the owner, 2026-11-26). "I just want the traffic to work and
  the roads to feel realistic": the engineering is ours. Signs (stop signs, lane-use signs and arrows) to be modelled later: keep a
  list of what each change needs (docs/HANDOFF.md).
- Act on the whole network, not junction by junction (the owner, 2026-11-26, late night: "Do we just need to act on a wider area
  instead of addressing each junction individually?"). Routes take the waiting into account: the day may be built twice (or more),
  drivers re-routing round the first pass's queues ("the load-time is already very short"). The Kingsbridge link (the main town's
  road down to the trunk) gets two lanes each way ("we can just go ahead and add another lane as well"). The junction-by-junction
  turn-lane plan above is superseded by these; the southbound left lane through the junction before the light was tried and made
  the waiting worse (docs/HANDOFF.md). (The old traffic built its day twice for this; the rework's drivers choose routes on the live link times.) The second lane each way was put to the owner again (the waiting moved to side lanes); they chose four-way stops or
  lights where they help. Both paused for the owner's report of cars standing still for no reason (docs/HANDOFF.md): fix that first.
- Judge traffic changes by how the waiting is shared (the owner, 2026-11-26): waiting spread fairly over everyone is fine; the same
  total moved onto other drivers who now wait longer is not. Report averages per trip, in plain words.
- Right on red (the owner, 2026-11-25: "keep right on red when it helps"): on only where it helps. Measured over 16 seeds it did not
  help, so it was off in the old traffic; measure again in the rework.

**Deer** (all in 0.28.0 to 0.31.0)
- Where deer live is drawn fresh each race, like the weather (from `Weather.Seed`, salted), not fixed with the map.
- The machine whose car, gun or kill startles a group decides the reaction and claims it; the host keeps the first claim. Each machine
  tests hits only for its own car and shots only for its own gun.
- Deer never go into water deeper than their belly (about 2 units), off drops, or along other roads. They flee only along tested
  legs and cross only at their crossing place.
- Deer cross the highway too (the owner, 2026-12-01: "we should absolutely have deer on the highway"), bounding over the guard rail
  and K-rail where they are in the way; dead deer stop against a rail.
- The traffic interacts with deer near players (the owner, 2026-12-01): it brakes and stops for them, swerves round them, and may
  hit one now and then ("it's cool if the traffic hits deer sometimes"); deer on the road bolt from a car coming at them.
- A hit damages the car; deer can be shot. Ask if the damage feels like too much.
- `tools/deer/deer.json` is frozen: the owner's painted coat (`OpenWorld/textures/deer.png`) is on its UVs. Don't reshape it.
- One set of antlers for every buck (a classic eight-pointer, not procedural). A fawn is the doe shrunk, and rare (no model of its
  own, no spots).
- No debug key to stand a deer in front of the car. A teleport to just short of a crossing place may be added later.

**Christmas and snow** (the owner, 2026-12-01; the plan in `docs/CHRISTMAS.md`)
- Auto guarantees lying snow all December, with precipitation falling as snow down to sea level.
- Decorations go up December 1 and stay through January 6.
- The season from the real calendar, central PA's climate; a white Christmas for sure (December always has snow lying).
- Hooked into the existing weather (`Storms`, `Sky`), no system beside it.
- The config's season override works in any case, in a room too (differing grip and trees' colliders between machines: a non-issue).
- Roads covered by degree with how much snow falls, not just darkened.
- Street lamps on the high streets only (permanent), dressed in season; a tree in each park, in villages where there's space; lights
  on the eaves and wreaths on the doors of about 80% of homes, and a tree at Shoopz.

**Performance**
- The goal: about 130 to 140 fps (the owner's cap) on a 265K and a 3060, with ten times the highway traffic or more.
- The [Christmas performance pass](CHRISTMAS.md#performance-pass) covers the seasonal features on `gpt-christmas-branch`.

## Goals

**The highway (next; see `docs/HANDOFF.md`)**
- Rework the trunk road's layout completely.
- Then more circling cars, in measured steps (100 now; 300 chokes the side roads' joins today).
- Tractor trailers on the highway (the owner, 2026-12-01): the model (`tools/truck`, WARP Trucking); a quarter of the through traffic;
  driven by the simulation as one long car; full physics near the player (the owner: "you will do full physics"): two rigidbodies joined
  at the kingpin by a joint, realistic masses ("make it whatever is realistic ... if you drive into a truck at 100mph, its going to
  absolutely destroy it"), jackknife, rollover and the trailer tearing loose all allowed ("that is something trucks can do"). In a room
  as the cars: physics on the nearest player's machine, stand-ins elsewhere (0.37.1). Damage (the owner): the trailer takes none, the cab
  twice a car's health, every weapon as on a car (the cab carries the enemy car's component, so the one damage path takes it), the engine smoking from
  damage, shootable tyres (0.37.2).

**Traffic**
- Turn lanes on the towns' roads (agreed 2026-11-24, not started).
- **The rework** (`docs/TRAFFIC_REWORK.md`, phases 0 to 7): NPC cars on schedules, one live simulation at two levels (mesoscopic over
  the whole map, microscopic near players, the nearest physics cars), junction conflicts from the drawn geometry. Phases 0 to 3 done
  (the lane graph, conflict areas, each race's plans, the meso running every car's day headless); phase 4 done (the micro level round
  pretend players, the boundary, every visible fault check passing on 64 seeds, trips taking the same time in micro as in meso to 1%);
  phase 5 built (the live traffic drawn in the game alone, parked cars, the player's car seen by the drivers, the nearest moving
  cars physics cars, ways out of spots and into them; the owner has tested up to the physics cars); phase 6 (rooms) begun: every
  machine runs the same simulation in lockstep on the host's bundles of each step's inputs, a late joiner given the whole state
  (`TrafficState`, done).
- **Parking that exists (the owner, 2026-11-28):** every parked car stands in a drawn space; the fix for cars vanishing at their stop is
  parking built for them (car parks at the high streets, offices and churches sized to what they need, spaces at home), not cars
  rerouted round it. Done on `traffic-rework-branch` (car parks, home spaces, the vanish check); still to do: residents' bays for the
  cars on full terrace streets, which are not kept for now (see `docs/HANDOFF.md`).
- Eight short town streets (three in Kingsbridge, five in Westhaven, about 110 houses) are joined to nothing but footpaths, so traffic
  leaves their houses out (the old trafficview listed them). Join each to the nearest road in `TownPlan`, or don't lay it; add a meshcheck
  check.

**Roads and towns**
- A few lanes meet another at a shallow angle, leaving a sliver of ground or verge in the narrow corner: (9301, 9211), (-6569,
  -9954), (-7272, 1156); preview's `square` lists two. Offer to move their ends, with the owner's screenshots.
- Towns' PR C (if wanted): schools and pubs, back alleys, a village green for the bigger villages.
- Street furniture: street lamps (Tokyo's), guardrails on the trunk road.

**Events**
- A ghost of the best run, and split times against the best at each gate.
- AI rivals, including for a lobby of one.
- Ghosting players outside an event who are near it; a kick for the host if needed.
- The map marks' states (the marks are painted into the tiles' map pictures, which MiniMap reads; a change would repaint those
  tiles). To agree with the owner.

**Sky and far view**
- The moon's phases (it is always full: it sits opposite the sun).
- Towns and towers as shapes in the far view (only their colours now), lit windows at night, far water that shines.
- Far view costs left from the 0.20.1 review: the tile edges' dips from the tiles' own heights, a chunk's vertices kept when only its
  holes change, the picture freed once uploaded, `Follow`'s per-frame tile lookups, the finest detail's reach following
  `TileRadius`, detail hysteresis.
- Collider baking off the main thread (`Physics.BakeMesh`) if tile building shows in the frame time.

**Deer (ideas: offer them, don't build them unasked)**
- Reactions to other players' cars are decided on those players' machines (fine while everyone runs the mod).
- Deer walk through trees in the woods (trees are per tile, not in the generator's functions).
- Fawns' spots or proportions, lying down, antlers by season or age, a buck's tucked tail or heavier neck, fawns keeping close to the
  doe when they run.
- The antlers as a target for shots (a shot through them misses now).
- A picture of a group's escape routes in `preview`.

**MiniMap**
- Streets are drawn grey and bridges in their road's colour (world.png draws them red). Change `Streamer.MapRoads` if the owner asks.
