# Test checklist

Things only the game can show, still waiting for the owner's report. Turn on `TestMode`, `ShowCoords`, `Teleport` and `VerboseLog`,
then run the open items below. Numbers carry on from the archive: tests reported on or superseded move to
`docs/archive/TESTING_DONE.md` (same numbers). Add each new test at the end with the next number, and move a test there once the
owner has reported on it.
42. Deer (0.28.0; calm deer only, no reaction to cars yet). With `ShowCoords` on, the overlay's `deer:` line gives the nearest
   group's crossing place, how far and which way (N is up on the map); drive there on the lanes. The log has `Deer: ... groups, ...
   deer drawn from the race's seed (... places they could live), ... ms` a second or two after the race loads. At a group: deer
   standing on the ground (hooves on it, not floating or sunk, on slopes too), the right way up and facing the way they walk,
   in the painted coat (fur, the face's eyes and white muzzle band, white throat, belly and tail underside, dark hooves; a little
   greyer on a cold race), not flat colours (the log warns if `textures\deer.png` could not be read). They graze head down, lift their heads to
   look about, take a step now and then, and every minute or two the group walks to another spot in single file; a group whose spots
   are either side of the lane crosses it one deer at a time, a second or more apart (now and then at a trot, now and then one
   turns back halfway and crosses last). Never in a river or lake, never down a steep bank, never on a road except crossing at their
   one place. Earlier and later in the day (teleport and wait, or a race that starts near dusk) more groups are out on the verges;
   at midday more are back in the woods. In a room, both players see the same deer in the same places doing the same thing at the
   same moment (compare screenshots at one spot). Turning `Deer` off in the config hides them. Send a screenshot or two close up and
   `LogOutput.log`, with the frame rate near a group if it drops.
43. Hitting and shooting deer (0.29.0; from 0.30.0 they also run, item 44). Find a group as in 42.
   - Drive into a deer slowly (under 10 on the speedometer): it dies and is pushed over but the car takes no damage; the log has
     `Deer: hit at ... on the speedometer (the car at ...): 0.0 damage`. The first hit logs `Deer: the car's box for hitting deer is ...`
     (or that a fallback box was used): send that line.
   - At about 55: the health bar drops by about 13 (of 100), the screen kicks, the game's wall crash and car crunch together (louder the
     harder), the car
     loses some speed and its nose jolts, and the deer is thrown over the bonnet and down the road, low, tumbling, lands (a small bounce
     only if it came down hard), slides and lies on its side on the ground (not sunk, not floating, on slopes too). Faster (75 or more)
     about 22 at most; a buck a little more. With god mode at a garage: no damage. A deer only ever
     hit once; driving over the body does nothing.
   - The deer is hit when the car touches it, not before or after: a deer just off the side mirror is missed, one grazing in the path
     is hit, head-on and from the side, and at high speed it is not passed through. Say if hits feel early, late or missed.
   - Shoot a deer (any gun, a shotgun too): the tracer stops at the deer, there is the gun's hit puff in red (0.30.3; was yellow sparks), and the deer falls over sideways
     away from the shot and lies there. Log: `Deer: shot at ... m`. Deer can be shot out to about 150 m (only drawn ones). Shots past or
     over a deer do not kill it.
   - The rest of a hit or shot deer's group bolts (0.30.0).
   - In a room: A hits a deer and B, near it, sees the same deer thrown and lying in the same place; the same for a shot deer. B
     cannot then hit that deer again. A player who joins after sees the bodies where they lie.
   - `DeerAmount` alone: 0 gives no deer (log `Deer: 0 groups`), 2 more groups (about 215) than 1 (160), from the next race; in a room
     the log says the standard amount is used. Say what amount feels right to drive through.
   Send `LogOutput.log` and screenshots of a thrown deer lying and of a hit's damage.
44. Deer reacting (0.30.0). Find a group as in 42 (`ShowCoords`: the overlay's `deer:` line also counts the groups near reacting).
   - Drive toward a group along its lane at a steady speed: a few seconds out (further the faster) they stop grazing and watch the car,
     heads up; nearer (about 40% of that) they bolt, the nearest deer first and the others a moment after each other, at a gallop with
     their white tails up: into the woods or the far field on their side; or, about half the time (more if one was standing in the
     road; 0.30.3), over the road at their crossing, timed so the first deer is in the road about 1.4 s before the car would get
     there and the rest follow as it arrives: a hazard (brake hard or swerve); log `... flees Across ... (the car ... s from the
     crossing, the first deer on the road in ... s)`; now and then (more at night) they freeze, staring, for
     a few seconds before running. The log: `Deer: group ... flees Away|Across|Freeze from the car at ... m (noticed at ... m)`.
   - Fled deer stand watching where they got to with their tails up, then settle and graze; a minute or two later they go about their
     day from there (no jump back to where they were).
   - Running deer never go into a river or lake, down a steep bank, or along another road; they cross only at their crossing place.
   - A car stopped near a group: they watch it but only run if it is very close (about 4 m).
   - A shot within about 75 m of a group sends it off (away, never across); so does one of them being hit or shot.
   - In a room: A drives at a group and B, watching from nearby, sees the same deer run the same way at the same time (compare
     screenshots or video); if A and B come at one group together, both see the same run. A player who joins later sees groups
     where their runs left them.
   Send `LogOutput.log` and a clip or screenshots of a group bolting, and say whether they feel too jumpy or too calm.
45. Bucks and fawns (0.31.0; in a room everyone needs 0.31.0). The log's `Deer: ... groups, ... deer (... bucks, ... fawns) drawn
   from the race's seed` counts them (about 95 bucks and 3 fawns a race at the standard amount).
   - Bucks (in the groups of two to four bucks, and some lone deer) carry antlers: one set, eight points, pale at the tips and dark
     at the base, the painted texture (`textures\antlers.png`: grain along the tines, a rough burr; without the file, a plain
     gradient, and with `VerboseLog` on the log says `The antlers' texture ... is not there`), the beams sweeping out over the ears and forward. They stay on the head in every pose: grazing (the antlers low in
     front of the forelegs, not through them or the ground), alert, walking, galloping, lying dead. They are not cut off at the edge
     of the screen when the deer's body is off it (the drawn box is bigger now), and they do not flicker.
   - Fawns are rare: now and then a family has a small deer at its tail, about 0.6 of the doe's size (no spots: the doe's coat).
     Hitting one does far less damage than a doe (about a quarter); a buck a little more than a doe.
   - Nothing else about the deer moved: the same groups in the same places as 0.30.3 for the same race seed.
   Send screenshots of a buck close up (standing and grazing) and of a fawn if you meet one, and say whether the antlers look right.
46. A road pass (0.31.1; in a room everyone needs 0.31.1: the roads changed a little).
   - No house, barn, church or tower stands on a road, a sidewalk or a track anywhere (the barn by the road at about (2465, -2964)
     with `ShowCoords` is clear of it now); terraces on bends stand behind the sidewalk.
   - Northcote's middle: the main roads meet on one plate of tarmac, no square road end across the other and no short street lying
     along the road to Oakhurst.
   - Roads that used to end side by side and overlap now run on into each other as one road round the bend: at Oakhurst where the
     Brookfield and Northcote roads meet, Farm 92's lane at about (9896, 13158), Millbrook's street and Farm 17's lane at about
     (-6847, 3797).
   - Say where a junction still looks badly joined (`ShowCoords` and a screenshot), and send `LogOutput.log`.
47. The highway wraps round, and Westhaven joined up (0.32.0; in a room everyone needs the same
   build: the roads changed a little).
   - Drive west along the trunk road to the end of the world: the tunnel mouth is open now, a dark tunnel with a floor, walls and a
     roof. Drive in at speed: a moment after the dark closes round you, you come out of the east edge's tunnel at the same speed, in
     the same lane, still heading west, the ground already there (no fall, no bump, no long freeze). The log says `The highway
     wrapped round: from the west edge's tunnel to the east's, ...`. Do it the other way too, and at full speed, and in the chase
     camera (no sweep across the map, no streak of tyre marks). The road north's tunnel is still shut.
   - Stop in a tunnel short of the dark and reverse out: nothing happens. Go in slowly: the same jump at walking pace.
   - In a room, with another player watching from near the far end's tunnel: they see you come out of it (not slide across the map).
   - Westhaven (teleport to it): its main road now runs north out of the town to a T-junction on the trunk road (before, it stopped in
     the fields). Millbrook's main road north now reaches the road from Northcote, about (-2885, 5832) with `ShowCoords`.
   - Send `LogOutput.log` and say how the jump feels.
58. `traffic-test-branch` after 0.33.0 (not released; everyone in a room needs the same build: four farm lanes changed). The
   highway's own items (57's first point) wait for the highway rework (`docs/HANDOFF.md`).
   - No small white glowing patches in the trunk's median (they were at (-2643, -9813) and all along it).
   - Traffic lights are drawn, American style, at the 16 junctions where a primary road or the trunk meets a secondary or bigger
     road: a grey steel mast arm for each way in, across the junction from it, with a yellow head for each lane and one on the pole
     (from a side road at a T, across the road you meet). Stopped at the line, the lights are ahead of you, not overhead. The lamp lit is the one the cars obey: red, amber, green as the cars stop and go; it glows at night. Say if
     a pole stands in a building, a tree or the road, if a head faces the wrong way, or if a car goes on a red. The log says
     `Traffic lights: 16 junctions, 48 mast arms`. The junctions where a primary road or the trunk meets a secondary or bigger road take
     turns: side-road cars wait, then several go together while the main road stops. Say if a main road seems to stop for nothing.
   - No physics car stands for minutes behind a drawn car that is stopped for no visible reason.
   - No country lane is laid on top of another (Farm lanes near (7796, -10404) and (-5751, 12853)): one road, not two in one.
59. The highway reworked (`traffic-test-branch`, not released; the world changed, everyone in a room needs the same build).
   - The highway has a grass median about 7 m wide, flush with the road: drive across it anywhere into the oncoming carriageway (it
     drives like the road). The shoulders are narrow; there are no long on/off lanes beside the carriageways any more.
   - At every side road the median is paved for the opening, and the carriageway that turns left there has a left-turn lane cut into
     the median before it (solid white line beside it, yellow on its median side, opening out over a taper). Cars turning left move
     into it and wait there, never in a through lane and never in the median elsewhere. Cars coming out of a side road wait at their
     line and cross or join in one go. Say if a car stands in the median outside a left-turn lane, or across a carriageway.
   - K-rail (a grey concrete barrier) runs down the middle of the median on five stretches, e.g. round (12229, -8922) and (4393,
     -10413). It is solid. Say if you would like more, fewer or longer ones.
   - At the junctions with lights on the highway, the left-turn lane has its own head on the mast arm with red, amber and green
     arrows. Left turns go only on the green arrow (both left-turn lanes together, every through lane red), and the arrow only comes
     up when a car waits in a left-turn lane. Say if a car turns left on a red arrow, or the arrow never comes.
   - The highway event's grid and start box are in the moved lanes (the carriageway's middle is further out now).
60. The owner's report on the highway (2026-11-25, `traffic-test-branch`, not released).
   - The paved median at the junction openings and in the left-turn lanes has the same fine asphalt grain as the lanes beside it (it
     was drawn as coarse stripes across the road).
   - Every way into a junction with lights has a white stop line across its side of the road, where the cars stop (on the highway
     across the left-turn lane too). Say if one is missing, under the road, floating, or where cars stop well past or short of it.
   - The highway's white edge line is broken across each side road's mouth. A left-turn lane's white line is dotted over its taper
     and its first stretch (where you move into it), then solid up to the junction.
   - Traffic is drawn out to about 450 m (moving) and 230 m (parked), against 270 m and 140 m before: cars should no longer pop in
     close. `ShowCoords` on: say the frame time and the traffic line's numbers on the highway and in Kingsbridge's centre.
61. The owner's report on the traffic lights (2026-11-25, `traffic-test-branch`, not released).
   - No fingerpost stands at a junction with lights any more. Instead each way in's mast arm carries a green board (white letters
     and border, as Pennsylvania's) with the places the fingerpost gave: an arrow for each (left, ahead, right as you come in), the
     name and the miles. Stopped at the line, read it: say if an arrow points the wrong way, a place is missing, or a board hangs in
     front of a head. The log's `Road signs:` line says `green boards for the lights at 16 junctions`.
   - On the highway, the lights hang from a steel truss spanning the whole road on two poles (9 of them) instead of a single mast
     arm. Say if a pole stands in a building or the road, or the truss looks wrong.
   - The left-turn lane's head shows bold left arrows (red, amber, green), not round lamps.
   - The red lamp is a deep red, not orange; it glows a little less than the amber and green.
62. Kingsbridge's left-turn lane (2026-11-25, `traffic-test-branch`, not released; the world changed: everyone in a room needs the
   same build). Teleport to Kingsbridge and drive south down the town's link road towards the trunk, past the lane on the right, to
   the lights where the road to Pinewick goes off left (about (-2388, -4337)).
   - The road widens by a lane over the last stretch before those lights (from just before the lane junction), the two lanes moving
     out; between them two yellow lines, and up to the lights a left-turn lane in the middle: white line dotted where you move in,
     then solid, a white left arrow painted near the stop line, a stop line across the turn lane and your lane. South of the lights
     the road narrows back. Say if the paving, the verges, a sidewalk or the lines look wrong, or a building or pole stands on it.
   - The cars turning left for Pinewick move into the turn lane and wait there; the cars going on pass them.
   - The mast over your way in has a third head over the turn lane with arrows: a flashing yellow arrow while the main road is green
     (turn when there is a gap), a green arrow when a car has waited there a while, red otherwise.
   - Drive up from the trunk in the morning (around 8:00 game time): say if the queue into Kingsbridge on the link is long.
69. Phase 0 of the traffic rework (`traffic-rework-branch`, not released; the world is `traffic-test-branch`'s, the traffic is gone).
   - No traffic cars anywhere, parked or moving; no `Traffic:` lines in the log and no `traffic:` line on the overlay. The config's
     `Traffic`, `TrafficPhysics`, `TrafficLoose` and `TrafficInstanced` are no longer read (an old config file keeps them, harmless).
   - The traffic lights still stand at their 16 junctions with their green boards and stop lines. The log says `Traffic lights: 16
     junctions, ... mast arms ...` a second or so after the start (laid out on a worker: no hitch).
   - Each light cycles on its own: the main road green about 30 s, amber, a moment of all red, the side road green about 18 s; at the
     trunk's lights a green left arrow (about 10 s) between them; Kingsbridge's bay a flashing yellow arrow on the main road's green.
     Neighbouring lights are not in step. In a room both players see each light the same (within a second or so).
   - The highway as before: grass median, left-turn bays, K-rail, the wrap; Kingsbridge's widened road and its bay.
73. **Not to be tested (the owner, 2026-11-28: not needed; trafficsim's day's-end checks stand for it).** The traffic's day's end (`traffic-rework-branch`, not released; alone only). A day is 40 minutes of the race (100 seconds an hour),
   so a race started in the evening reached 03:00 within minutes and the traffic stopped there: the cars on the highway stood still.
   Now the traffic goes on into the next day. Turn on `WeatherSkip` (Debug) as well as `ShowCoords`; the traffic now follows the Weather
   skip key forward (F5 unless rebound: 5 minutes on, about two hours of the clock; Shift+F5 moves only the sky back, the traffic stays
   ahead until the sky catches up).
   - Press F5 a few times: the cars run on quickly for about a second each time (a fast-forward, nothing else), then drive normally; the
     lights still match the cars (none drive through a red, none wait at a green).
   - Skip to just before 03:00 (the overlay's `traffic:` line gives the traffic's clock) and drive on the highway: past 03:00 the through
     cars keep going, the line says `(day 2)` and the log has `Traffic: the day's end; day 2 begins, ...` (send it). No hitch at 03:00.
   - Skip on to the morning (05:00 to 08:00 of day 2): cars set off from homes, the roads fill as they did on day 1, and cars you saw
     parked at home are the same ones that drive away (the follow-car key, F11, shows a car's day: its stops now day 2's).
   Send `LogOutput.log`, and say if anything stands still, jumps or hitches.
74. **Passed (the owner, 2026-11-29).** Hitting the traffic's parked cars and cars pulling in or out (`traffic-rework-branch`, not released; alone only). Keep `TrafficLoose`
   at 6 (World) and turn on `ShowCoords`: the overlay's `traffic:` line ends with `contact n/6 (made, back, knocked)`.
   - Drive slowly past a row of cars parked at the kerb, close but not touching: nothing happens to them (no jolt, no drop, no bounce).
   - Nudge a parked car gently, then hit another hard: the nudged one moves a little, the hard-hit one is shoved and spins. Neither is a
     wall any more. Park next to one without touching it, then drive 20 m away: it is drawn again as before, in its place.
   - Hit a parked car and stay near it (within about 90 m): when its trip is due it drives off from where it ended up, finding its way
     back onto its lane at a crawl (backing round if it must), and goes on its way (the owner: a knocked car does its trips while you
     watch). The log has `Traffic: contact car ... sets off from where it was knocked to`. One you rolled onto its side is gone from its
     day instead. A car knocked into the road is driven round or queued behind while it lies there.
   - Hit one and drive well away (out of sight), then come back: it is back in its space, and later in the day drives off as the others do.
   - Hit a car while it pulls out of its space: it is shoved like a parked one, then drives off from there at once, finding its way back
     to its lane. Hit one pulling into its space: drive away, come back, and it has parked. A moving car you hit that wasn't a physics car
     brakes to a stop; knocked, it drives on as a physics car (back to its lane if pushed off it), gone from its day only if wrecked, on
     its side or stuck.
   - Cars pulling out of a space or into one near you (within about 90 m) are real cars now, driving the way out or in themselves:
     watch a few at the kerb and in car parks. They should pull out and back in smoothly, forwards and in reverse, stopping where they
     change gear, with no jump when they start or when they join the lane, and no drop or bounce when one parks and turns back into a
     drawn car. Stop in front of one pulling out: it waits behind you, then carries on. Shove one pulling out: it finds its way back to
     its lane and drives on (log: `knocked off its way out of its spot`). Shove one pulling in: drive out of sight and back, and it has parked.
   - The ways themselves: a car whose trip goes back the way it faces turns round in the street (a three-point turn, more moves where
     cars are parked both sides) rather than swinging through parked cars; cars arriving park on their own side of the road. Say if a car
     backs a long way, crosses a parked car or a house, or a queue stands still to let a car out that never comes.
   - `TrafficPhysics` is now 60 by default (every moving car near you a physics car): say if the frame rate drops in busy traffic.
   - Wreck a parked car with the guns: it burns and explodes as the moving ones do, and is gone from its day.
   Send `LogOutput.log` (it has a `Traffic: car ... a contact car` line for each) and say if any car jumps, drops or bounces when it turns
   real, or if a car you never touched is shoved.
75. **Passed (the owner, 2026-11-29).** Parking that exists (`traffic-rework-branch`, not released; the world changed: car parks in every town and village took some house
   plots, so everyone in a room needs the same build; alone only).
   - Every town and village has a car park (two to six in Kingsbridge): tarmac with aisles running back from the road and painted bays
     either side, a kerb round it. Say if one looks wrong, floats, sinks or cuts into a road, a house or a field edge.
   - Watch cars come into one and leave: they turn off the road into an aisle, drive down it and swing forwards into a bay; leaving,
     they back out on one arc to face the road, drive up the aisle and turn onto the road. Say if one backs a long way, drives through a
     parked car, or a queue on the road stands still while a car waits to turn in.
   - Houses in their gardens have their cars on the grass beside or in front of the house; terraces have theirs at the kerb (on back
     lanes up on the sidewalk), never on a main road, within about 10 m of a junction nor across a car park's or shop's entrance; a
     dead-end street is parked down one side only. Terraces whose cars don't fit at the door (main roads, full streets) keep them in
     the nearest car park: the town car parks are fuller at night than by day. Say if a car stands in a house, a hedge, the road or
     another car.
   - The car that vanished in front of you at a junction (0.33.0) should not happen: stand near a high street, the offices in
     Kingsbridge's middle and a village church for a few minutes of race, and say if any car disappears or appears from nothing.
   - The log's `traffic's map` line now says how many cars were not kept for want of room at home (about 25) and how many households
     live in car parks' residents' bays (about 190): send `LogOutput.log`.
76. **Passed (the owner, 2026-11-29; the log: worked out 0.097 over the ground, measured 0.10 on both models).** Parked cars on their springs (`traffic-rework-branch`, not released; alone only). The old traffic's fix (0.32.1) brought over: a
   parked car is drawn sitting on its springs as the game's suspension has it at rest (not with its wheels hanging at full length), and
   a physics car put in its place takes the same pose with its springs and wheels at rest.
   - Look at parked cars close up: the wheels sit in the arches as a stopped physics car's do, the car level on the road, a touch lower on
     grass, verges and tracks.
   - Nudge parked cars and cars waiting in a queue so they turn into physics cars: nothing should drop, rise, bounce or have its wheels
     slide in or out at the swap.
   - Send `LogOutput.log`: the line `Traffic: the cars at rest on their springs (...)` early in the race gives the numbers (no warning
     beside it), and with `VerboseLog` `Traffic: body model N stands ... (worked out: ...)` compares the measured height with the
     worked-out one (on tarmac they should agree to about a hundredth).
77. The traffic's changes from the game queued (`traffic-rework-branch`, not released; alone only). Nothing should look different: every
   change the game makes to the traffic (a car made a physics car or let go, knocked out of its day, held still, let go by its body, a
   way's clock held back, the debug skip) now waits for the simulation's next step, at most a quarter of a second, as a room will need.
   - Drive through busy traffic: the nearest cars still become physics cars and go back to being drawn with no flicker, no car drawn
     twice, none vanishing at the swap.
   - Hit parked cars, cars pulling in or out and moving cars (as items 74 and 75): a knocked parked car still drives off when its day
     says, a wreck still lies in the road with the cars stopping behind it.
   - The weather's debug skip forward: the traffic still follows it.
   - Send `LogOutput.log` (no `The traffic stopped` warning).
78. **Passed (the owner, 2026-11-29: a real two-machine test, everything worked).** The traffic in a room (`traffic-rework-branch`, not released). Needs two machines in a Multiplayer room, both on this build (the owner
   has only one for now: item 77 alone covers what this build changes alone, which should be nothing). Every machine runs the same
   traffic from the room's host's bundles of each step's inputs (lockstep); the player nearest a car drives it as a physics car and hands
   it to another player once they are clearly nearer; the other machines draw it as a stand-in from its driver's states.
   - Alone first: drive through traffic, hit cars, use the debug skip. Nothing should look different from item 77.
   - Host and one other in a room, from the race's start: both should see the same cars in the same places (stand side by side at a
     light and compare who goes when). On the other machine the cars should move smoothly, no stutter every quarter second.
   - Drive towards each other's cars: a car near both players becomes a physics car on one machine only (the nearer player's); on the
     other it moves smoothly about a fifth of a second behind. Knock one about on one machine: on the other it is knocked about too, on
     its side if it is, smoking or burning if it is; shoot or ram a car the other machine drives: it smokes and wrecks on both.
   - Drive away from a car the other player is near: it should carry on smoothly on both machines as it is handed over (the log says
     `handed to ...` on one and `handed here by ...` on the other), never jump or vanish.
   - A wreck or a car knocked out of its day on one machine lies where it is on the other too, until both players are well away.
   - Join a room mid-race (the other machine starts the race a minute or more after the host): the log says
     `Traffic: the room's host's traffic came (... KB, step ...)` then `loaded at step ...`; after a second or two its cars match the host's.
   - The player leaving: the cars it drove carry on, a car it held still sets off.
   - With ShowCoords the overlay's `room:` part counts the stand-ins, the states come, cars handed in and out and hits sent and taken.
   - Send both machines' `LogOutput.log` (`Traffic: in a room, the host: ...` on the host, `run from the host's bundles` on the other; no
     `The traffic stopped` warning).
79. The highway's Signal Ahead signs (`small-polish-branch`, 0.34.0, not released; nothing else changes, the world is the same).
   - Drive the highway towards a junction with lights: about 160 to 210 m before it, a yellow SIGNAL AHEAD diamond hangs from a grey mast
     arm over the two through lanes (the pole on the right verge), a yellow beacon either side flashing in turn all the time, a small
     black panel set into the diamond's top above SIGNAL.
   - The panel's RED lights red about 3 seconds before your lights ahead turn amber, stays lit through the amber and the red, and goes dark
     when they turn green. Sit near a sign and watch a full cycle against the lights ahead. It follows your way in's lights only (the
     left-turn arrow doesn't light it).
   - Say if a sign stands in a side road's mouth, on a bridge or under one, in a tree or a house, floats or sinks, or can't be read (the
     legend mirrored, the RED too dim by day or too bright at night).
   - The log says `Traffic lights: ... 18 Signal Ahead signs on the highway (0 ways in with no clear spot)`.

80. The highway's crests and dips rounded (`small-polish-branch`, 0.34.1, not released; the world changed: the trunk's heights, and the
   roads meeting it with them, so everyone in a room needs this build).
   - Drive the whole highway at speed both ways. Where it used to tip from level onto a slope (or back) at one point, like a ramp, the
     slope should now come in and go out over about a hundred metres: no throw at a crest, no slam at a dip. Worst before: by the coast
     east of the main town (about x 6,900 to 8,300 on the overlay), the lake beyond it (x 9,400 to 10,000), the east tunnel's run-in.
   - The coast there: the road no longer dips into a cutting below the sea between the stretches on embankment; say if water shows
     over the road or at the foot of a bank, or the ground pokes through the road's edge anywhere along the highway.
   - Side roads meeting the highway should still meet it flush (no step at a mouth), the lights and signs standing right.

81. The highway's guard rail and the K-rail moved (`small-polish-branch`, 0.35.0, not released; the ground and roads are the same, only
   the rail is new).
   - 0.35.1: the highway's outer shoulder is now about 3 m wide (was 1.2 m): park on it clear of the outer lane. The world changed (the
     trunk is wider; a village street and footpath by it near x -12,100 stop short of it), so everyone in a room needs this build.
   - The rail should be dull galvanized grey, never glowing white (the first build's did).
   - The K-rail now stands along both edges of the median (one each side, facing its traffic) on its stretches, not down the middle.
   - Galvanized W-beam guard rail on posts along the highway's outer edges by the woods, over the higher banks and in front of the Signal
     Ahead poles, ends turned down into the ground; none in a side road's mouth, on a drive, in the water or through a sign.
   - Scrape along it and hit it at a shallow angle at speed: it should hold and send you back along the road, the panel dented back a
     little. Hit it square at about 65 km/h or more (or knock the same panel hard a few times): the panel tears loose and flies, and you
     carry on through with most of your speed. Say if it is too weak or too strong, and if the car bounces off oddly or snags on it.
   - Broken panels stay gone for the race; the pieces vanish after a minute. Traffic cars that run off the road can break it too.
   - The log says `Guard rail: N runs on the highway, ... km, N panels`. Say if the frame rate drops along railed stretches.

82. Shoopz, the start (`small-polish-branch`, 0.36.0, not released; the world changed: the lot, the spawn and the world's height
   with it, so everyone in a room needs this build).
   - You start nosed into a parking bay in front of Shoopz's store (red and white, brick, SHOOPZ over the door), beside the road into
     Kingsbridge on its west side (overlay about x -3,115, z -5,836). No start lights over the road and no grid marks; the car can
     drive off at once (no countdown). Say if the car drops or bounces when the race starts, or sits in the ground.
   - Back out, drive round the canopy (six pump islands, SHOOPZ on its front and back, the price pylon by the road at the right-hand
     corner) and out onto the road. Say if anything blocks the way, the kerb catches, or the lot meets the road with a step.
   - The pump on the left-hand end of the canopy has a garage circle beside it: stop in it in neutral and the garage opens.
   - Wreck the car: it comes back in the first free bay (or at the garage you chose).
   - In a room with several players: each in a bay of their own, side by side from the middle of the row by the store outwards, then
     the second row; players 7 to 20 too (the Multiplayer mod's own extra spots are moved into the bays: the log says `Multiplayer mod's
     grid: every player starts in a bay at Shoopz`, and `Shoopz (the start): at ...`). Say if anyone starts out in the field or on the road.
   - Events: the start lights still hang over each course's start line for its race (they are put away again after it), and nowhere else.
   - No traffic parks at Shoopz or drives into it.

83. The highway's median drives like grass (`small-polish-branch`, 0.36.2, not released; the ground and roads are the same: the
   median is a part of its own with the ground's grip, 0.85 of tarmac's, and its rolling drag, 1.6 times).
   - Drive onto the grass median between the carriageways: the car should slow and slide as on the fields beside the road, not hold
     as on the tarmac. It looks the same as before.
   - Cross at a junction's opening (the paved gap in the median): that is tarmac, as before.
   - (0.36.1, traffic: no car left standing in the middle of a junction when the short stretch beyond it is full. Nothing to look for
     unless you see one.)

84. Deer on the highway (`small-polish-branch`, 0.36.3, not released; the deer changed for everyone in a room, the ground and roads
   did not). Groups now live at crossings of the highway as on the lanes (3 to 6 a race of 160), crossing it at a trot or galloping.
   - With `ShowCoords`, the deer line names the nearest group's crossing; drive the highway until one is near (or wait by one at dawn
     or dusk, when they move most). They should walk out of the woods, trot over all four lanes and the median and go on.
   - Where a guard rail runs along the verge, or the median has K-rail, they bound over it: in the air, legs stretched, the hooves
     well over the rail, down on the far side. Nowhere else near a rail.
   - Startle a group by the highway: some flee over it in front of the car, as on the lanes.
   - Hit one on the highway: the body flies and slides, and stops against a guard rail or K-rail rather than through it.
   - (Groups on secondary roads now cross them too: they never could before, their crossing's verge was kept off the road.)

85. The traffic and the deer (`small-polish-branch`, 0.36.4, not released; the traffic's simulation is the same, the deer near each
   player go to it as bodies in the road through the room's inputs).
   - By a deer crossing on the highway or a lane, with traffic: cars slow and stop for deer stepping into the road (they see a deer up
     to about 4 s before it is in their lane), queue behind them and go on once they are over.
   - A car passing a deer in or at the edge of its way swerves round it (about a metre over, behind the deer) and back into line.
   - Now and then a car hits a deer that steps out too close: the deer is thrown and lies dead, the rest of the group bolts. The
     overlay's deer line counts them (`by the traffic here`).
   - Deer standing in the road bolt (over the road or back) when a traffic car comes at them; at night some freeze in the lights and
     the cars stop for them.
   - In a room: every player sees the same cars stop at the same places.

86. Broken guard rail in a room (`small-polish-branch`, 0.36.5, not released; everyone in the room needs 0.36.5).
   - Two players in a room, both on the highway by a stretch of guard rail. One hits it hard enough to tear a panel loose: the other
     sees the same panel fly off (thrown the way it went for the breaker) and the gap where it was; it can drive through the gap.
   - The other player away from it (out of sight): driving there later, the panel is gone, no debris.
   - A third player joins the room after a few panels are broken: those panels are gone for them too.
   - A scrape that only dents the rail stays a dent on that machine only (expected).
   - A traffic car (a physics car near a player) breaking a panel: broken for everyone too.

87. The tractor trailer's model (`claude/wonderful-brown-8z68z4`, 0.36.6, not released; nothing in the world changes).
   - With `ShowCoords` on, press Insert (Settings > Controls: "Show truck (Open World)"): a green WARP Trucking day cab and a white
     53-foot van stand broadside ahead of the car, wheels on the ground, the front wheels turned a little. Again: it moves there.
   - Walk round it: lettering crisp (point filtered, not blurred), no faces missing or seen from inside, nothing glowing white, the
     wheels round, the van's slogan reading the right way on both sides, the doors and tape at the back.
   - Its size against the car and a lane (about 68 units long, 8.5 wide, 13.5 high).
   - Drive into it: the tractor and the van are walls.
   - At night: lit by the headlights like the houses (the lamps aren't lit yet).


88. Tractor trailers on the highway (`small-polish-branch`, 0.37.0, not released; everyone in a room needs 0.37.0: the traffic's plans change).
   - Seen at all (the first build drew them on a layer the cameras skip): the overlay's traffic line `drawn N moving (M trucks)`, and
     `Traffic: the first truck drawn` in the log.
   - On the highway: WARP trucks among the through traffic (18 to 28 of the 100 a race), mostly in the right lane, the van following the
     cab, cutting a little inside the bends; the wheels turning, the front ones steered into a bend; headlights at night.
   - Cars behind a truck keep their distance from its tail (not its cab); at the lights a queue behind a truck starts back a truck length;
     no car drives into the trailer, none changes lanes into its side.
   - Near you (within about 90 m, up to 4 at once, the overlay's `trucks n/4`): the truck becomes physics (log: `Traffic: truck N made a
     physics truck`). It should not jump, drop or bounce as it changes; it drives on at the same speed and lane, slower in tight bends.
   - Push it, shunt the trailer from the side at speed, cut in and brake: does it jackknife or roll over believably? Does the trailer stay
     on the pin (no gap opening between van and cab, no shaking)? A hard enough hit at the hitch tears the van off.
   - Hit it at 100 mph: your car is wrecked (the game's crash damage on a heavy body); the truck takes damage, smokes, and enough of it
     wrecks it (flames, a blast after 8 s; log `Traffic: truck N wrecked`), and it lies in the road with the cars queuing behind it.
   - Drive away: the truck goes back to being drawn where it is, no jump. A wreck stays until you are about 450 m off.
   - `LogOutput.log`: the physics car bodies line (`mass ...`): tell me the game car's mass and the gravity printed, the trucks' masses
     are scaled from it.
   - In a room: the trucks drive the same for everyone (physics in a room: item 89).

89. Tractor trailers in a room (`small-polish-branch`, 0.37.1, not released; everyone in a room needs 0.37.1: the traffic's messages change).
   Two machines, both on the highway near the same truck.
   - The truck near you is physics on your machine (`trucks n/4` on your overlay, log `Traffic: truck N made a physics truck`); the other
     player sees it as a stand-in (their overlay's `room:` part `stand-ins a and b trucks`, log `Traffic: truck N's bodies are <you>'s: a
     stand-in here`), moving smoothly, the van following the cab, no jump when it changes.
   - Knock it about, jackknife it, tear the van off, wreck it: the other player sees the same (the van at its angle, smoke, flames, a blast),
     and the wreck lies in the road for both, the cars queuing behind it on both machines.
   - The other player hits the truck you drive: the hit counts on your machine (it smokes, enough of it wrecks it; their overlay's `hits
     sent`, yours `taken`).
   - Drive off and let the other player stay by it: it is handed to them (log `Traffic: truck N handed to ...` on yours, `handed here by`
     on theirs) and drives on from where it was, no jump or drop on either screen.

90. Shooting trucks (`small-polish-branch`, 0.37.2, not released). Get within about 90 m of a truck so it is physics (`trucks n/4`).
   - Shoot the cab: the engine smokes from the first hits (over the hood, ahead of the windscreen), thicker as you keep on; enough shots
     wreck it (flames, a blast after 8 s, log `Traffic: truck N wrecked`). It should take about twice what a traffic car takes.
   - Shoot the trailer: nothing happens to the truck.
   - Rockets or a barrel's blast near the cab, the ram or the spike into the cab, crashing into the cab: each hurts it as it would a car.
     Crashing into the van: no damage to the truck.
   - Shoot a tyre (cab or trailer): a puff and a bang, the wheel gone, that corner sagging (one of a pair of duals: a little), back after
     45 s (a traffic car's shot-out tyre too); the shot does no damage. Shoot out the steer tyres at speed: it pulls and drags.
   - No kill counted for a truck (no heal, ammo, combo or "WRECKED"), as with the traffic's cars.
   - In a room: the other player shoots the truck you drive: it smokes and wrecks on both screens; a tyre they shoot out is gone on both,
     and your truck sags on it. The same for a traffic car near you both: a tyre either of you shoots out is gone on both screens.

91. Truck liveries (`small-polish-branch`, 0.38.0, not released). With ShowCoords on, press Show truck (Insert) four times: WARP
   Trucking, Shoopz (red cab, the trailer a mural: the SHOOPZ banner on gold rays at the front, a sunset over hills, a road and pines, a soda-cup balloon;
   the rear doors a crew member's photo, GET THE APP / SNACKZ / REWARDZ and HIRING!), Flowers By Irene (black, white lettering and
   flowers) and New Dominion Freight Line (white over green cab, the ND badge, silver van with the divisions' band). Each reads right
   way round on both sides, nothing grey or smeared.
   - On the highway all four turn up among the trucks (about a quarter each); a truck keeps its livery as it turns physics (drive within
     90 m), when wrecked, and in a room the other player sees the same livery on the same truck (and on its stand-in).
