# Handoff

The one handoff: **overwrite it** at the end of each session with where things stand and what is next. Don't append history or dated
session notes; git keeps them (`git log -p docs/HANDOFF.md`). Standing decisions go in `docs/PLAN.md`, open in-game tests in
`docs/TESTING.md`, finished research in `docs/research/`.

## Christmas review progress

In [Claude's review](CHRISTMAS_REVIEW.md), items 1, 3, 4, 6, 7, 8, 10 and 11 are addressed. The README matches `mod.json` at 0.43.7.
The deer room clears a pending impact when the host confirms an already known impact and restores the settled pose and kill count.
Street lamps, their trim and Christmas firs load and unload with their tiles. Firs use a point-sampled palette for their opaque
geometry and one emissive submesh for the bulbs and star. Fixed seasonal footprints keep pine indices and trunk positions independent
of local season settings and the host date's arrival. The room mesh check matched 10,250 pine strikes and 221 prop breaks across
161 tiles. The tree-strike message version is 2 to keep earlier builds from interpreting the new indices.

The traffic follow-up for item 2 includes checking the bridge parking exclusion. The handoff retains the connector's actual
exit lane while a vehicle still straddles it, spaces vehicles by their full length, and keeps vehicles on their approach when a
short link has no space. Through traffic keeps its lane when handing off into short highway links, so both lanes can feed the
next signal. A car waiting through two signal cycles can accept a gap only if the approaching traffic has room to stop before its
line and has not committed. Traffic protocol 5 requires the same build on all room participants.

The room check now compares stand-ins with the sender's independent pose history at the playback timestamp. It still checks for
large differences from the live simulation. The old seed 3 result included roughly a quarter-second of intentional playback and
network delay. The check measures checkpoints even during catch-up and puts one receiver near the host so sparse traffic seeds
exercise playback and damage delivery.

Item 5 has code review and passing `water`, `pondice` and `lakeice` checks. The car reset thresholds are below the ice. The deer and
traffic water checks still keep those actors off water, and Auto guests wait for the host's date before adding ice. The ice, lamp and
fir changes need live verification in [items 98, 101 and 102](TESTING.md).

For review items 9 and 12–15, benches and mailboxes share one mesh per prop type. Box colliders match their parts, and prop
shadows follow the configured tree-shadow reach. The tile worker prepares the three parking-pile shapes, normals and bounds. The game swaps
meshes at the existing stage thresholds and attaches pile collision within two tiles of the car. The building shadow pass caches the shader check. Tile workers share vertices within the shadow mesh where both position and
URP's bias normal match, using 16-bit indices where the compact mesh fits. Across 27 split-roof tiles, the facade check measured
834,108 bytes of shadow geometry, down from 1,091,436, and matched every triangle and bias normal. The shadow mesh uses its own
index buffer for its single shadow draw. Storm cells use a bounded slot cache that regenerates earlier weather after a clock rewind. Santa's fixed harness fittings follow the deer bones in two batches, and the trail reuses each
spark's birth pose in world coordinates. For item 16, inactive flurries skip the player proximity calculation. Snowmen still use
individual impact objects. The mod compiles cleanly. The storm, deer, snow, prop underside and room object checks pass.
The live pile, prop and flyover checks are in [items 99, 101 and 103](TESTING.md).

## Gameplay fixes on `gpt-christmas-branch`

0.43.5 makes off-road threats and gunfire trigger a prompt flight. The herd uses the refuge farthest from the threat on its side of the road.
Deer hit below 20 mph get up from where they landed and run to the herd. Knockdowns and deaths share the room's impact messages, so room
participants need the same build. Kerb parking clears bridge decks and abutments. Physics trucks have lower centres of mass, a longer curve
speed preview and a corrected kingpin velocity adjustment. Breakable benches and mailboxes have underside faces.

In the owner's 0.43.5 playtest, physics trucks still nearly flipped and slowed too much. In 0.43.6 the speed preview measures sustained
curves on the lane path before steering offsets. Wheel forces use the contacted surface normals and point velocity for damping. Anti-roll
bars transfer load between paired tyres, and the tyres give sooner in abrupt lateral slip. Steering interpolates its target between samples.
Live checks are in [items 103 and 104](TESTING.md), including the east highway curve in both directions.

## Next Christmas work on `gpt-christmas-branch`

All five park ponds now freeze in December through February or ForceWinter. The ice shares its visible surface with a low-grip
collider, and Auto guests pick up the host's date. The lot checks found 74 ploughed piles, including 40 that extend onto clear
grass and 32 compact mounds on tight lots. The mod compiles against the game assemblies and the pond, snow and water checks
pass. Ice handling and the new pile shapes still need an in-game drive. See [items 101 and 102](TESTING.md).

The [Christmas performance pass](CHRISTMAS.md#performance-pass) reads original pixels once per source texture. Workers prepare each
requested stage and its complete mip chain. A tile keeps its original or last applied material until the current stage is ready.
The race holds up to 12 preparations and uploads up to two shared materials per frame. The circuit changes every loaded section
together once its materials are available. Tile building proceeds without the old completed-tile snapshot, sort or one-frame wait.
The original-material diagnostic tracks new snowy stages and restores the latest available stage when it ends. The mod compile,
snow mesh check and deferred material harness pass. Live checks cover the brief transitions and distant texture appearance.

Road accumulation now reuses rainfall from full 45-second intervals at each active tile centre, including the first sample
taken during tile preparation. The cache keeps at most 20 intervals from the current 900-second window. Clipped intervals
and age weights are recalculated each time. Grip and `WeatherView` still use the car's exact position.

The same-scene winter driving comparison against `8b30468` and the 144 FPS target are still open.

Known gap from the code audit (2026-12-04), left as is for now: on a guest, `DeerRoom.Claim(Kill)` refuses any new claim on a deer
while its own earlier claim waits in `myKills` for the host's answer (`DeerRoom.cs`, the `myKills.ContainsKey(key)` test). A shot
at a deer within one round trip of knocking it down does nothing. To fix it, let a fatal claim replace a pending knockdown in
`myKills` (as `CanApply` already does for settled kills) and send it to the host as well; add a `tools/deersim` case for it.

Snowmen to fix (same audit, the owner: fix it): a break is local to the machine and only the local player's car can make one
(`Snowman.OnCollisionEnter` in `Snowmen.cs` tests `hit.rigidbody != player`). A snowman one player broke still stands on everyone
else's screen, and traffic cars bounce off it. Do as the mailboxes and benches do in `Streamer.cs`: keep a tile's snowmen by index
(as `breakableProps`), break on any body `CanBreakProp` accepts, send the break to the room with its own tag (as `PropBreakRoom`,
0xC3), and apply a received break only to a tile that is loaded (`ReceivePropBreak`). The respawn after the player leaves and returns stays local.

## Christmas plan items on `gpt-christmas-branch`

0.43.0 completes the four remaining implementation items in [the Christmas plan](CHRISTMAS.md). The fixed map has 16 village firs on suitable church greens. 0.43.4 uses the game's existing snow-dusted needle art. All four Forest pines select the same green tile in the 648×670 `uv map foliage` atlas. The snow-dusted tile has the same alpha byte for byte. The race makes one alternate atlas with a pair of GPU texture copies and uses it on the four foliage meshes with the game's white winter tint. The trunks keep their summer materials. See the private HalfGripRefs assets at `89ada8a` for the source.

Snowmen at homes, on park lawns and at Shoopz share the pines' solid collision layer and impact flurry. Parking lots have one edge pile each, with the existing three height stages and a maximum height of about 2.5 car heights. Tyre tracks vary by bay and include diagonal cuts across open paving. Shoopz has two paved connections to the road with direction arrows and frontage islands.

[In-game checklist item 101](TESTING.md) covers the winter props, their collisions, the Shoopz access in both seasons and the multiplayer date arrival. Live driving performance measurements are still open.

## House decorations on `gpt-christmas-branch`

The generated map dresses 1,329 of 1,670 houses, cottages and farmhouses (79.6%) with warm-white eaves lights and a wreath on the front door. The building generator batches the trim by streamed tile and shares the town decorations' materials. The lights glow from 17:00 to 07:00. The mod compiles against the game DLLs, and the generated decoration meshes passed the geometry check. In-game checks are in [item 100](TESTING.md).

## Santa's nighttime flyover on `gpt-christmas-branch`

The nighttime flyover is implemented. It uses the [reviewed assets](../tools/santa/README.md) and the Christmas decorations setting. Five winter bucks pull the sleigh with animated reins and traces, an emissive lead nose and halo, runner sparks, and recorded spatial bells. The sleigh uses the reviewed empty seat.

The route starts at 18:36 and ends at 05:24 on the shared race clock. The rounded 112.9 km loop passes within 71.9 m horizontally of all 1,806 measured home sites. The first pass is about 12 seconds into the flight, within 5 m horizontally of the Shoopz pumps. Solo weather skipping advances the flight for testing.

The mod compiles against the game DLLs. The [in-game checks](TESTING.md) remain open for visibility and bell volume from the Shoopz driver's seat during snowfall, and for timing across room clients.

## Christmas performance on `gpt-christmas-branch`

0.41.7 removes the automatic frame-limit override introduced in 0.41.6. The owner wants to control the cap through their own game settings. A 144 FPS minimum performance goal does not authorize changing that setting. Normal Open World play now uses the game's chosen target. The opt-in diagnostic retains its temporary, restored override.

The completed 0.41.5 comparison measured 126.1 FPS at target 144, normal uncapped averages between 192.5 and 200.6 FPS, original materials 200.2 FPS, and 125.3 FPS after restoring target 144. Both precipitation values were zero. This establishes a frame-limit effect in that parked view, but it does not resolve the owner's Christmas performance regression or establish driving performance. Further work remains within Christmas scope. Keep the earlier traffic changes as requested.


The target remains at least 144 FPS. Scope is behavior introduced by Christmas compared with 008ce30. Keep the traffic changes already pushed. Version 0.41.3's log confirms it loaded and the weather API warning is gone, but the latest drive falls from 117 to about 100 FPS. Rendering rises from 1.60 to 2.71 ms and LateUpdate from 2.33 to about 2.9 ms. The prior changes have not established a solution. Snow's own update timer excludes rendering cost.

The 0.41.4 comparison log loads the correct version. Normal before materials averages 8.00 ms / 124.9 FPS, original surface materials 8.00 ms / 125.0 FPS, normal after materials 7.99 ms / 125.2 FPS, hidden falling snow 8.00 ms / 125.0 FPS, and normal afterward 8.00 ms / 125.0 FPS. Both precipitation values are zero. The log ends during the decorations phase, with no decoration result or completion. Surface material changes show no measured benefit under the current frame cap. Falling-snow cost has not been tested during snowfall. Do not infer a decoration result or rule out changes retained during the test.

All completed phases sit at about 8 ms with roughly 1.9 ms in presentation wait, despite target 144 and vSync 0. That raises a frame-pacing hypothesis. Version 0.41.5 revises the opt-in Debug.ChristmasPerformanceTest so the first sample runs with the existing cap, seven middle samples run temporarily uncapped, and the final sample restores the cap. Middle samples are normal, original surface materials with parking ribbons hidden, normal, falling snow hidden, normal, decorations hidden, normal. Each phase lasts ten seconds and discards the first two seconds. Park for the 20-second settling wait, then hold the camera and car still for 90 seconds (110 seconds total). The log reports mean frame time, FPS, worst frame, precipitation, target and vSync alongside the last second's Unity timings.

The frame-limit change exists only inside the opted-in diagnostic. Completion, disabling the setting, camera or car movement, pause, unavailable player car and component disable restore it. An externally changed limit aborts the test and preserves that external value. Ground and horizon snow colours remain painted. Weather simulation and grip continue.

Original materials and current snowy materials are retained for each loaded surface, including settled roofs after their sampling slots have been pruned. Tile removal drops these references. Decorations retain only their own renderers. The diagnostics default off.

Validation passed against the game assemblies with zero compiler warnings or errors. A harness using the actual ChristmasPerf class checked all nine phases and frame-limit restoration, including external limit changes,, completion, cancellation, pause, camera movement, disable and restart. A second harness using the actual TileSnow class checked compacted source slots, settled roof restoration, accumulation updates during the original-material phase, and current parking-track visibility. These harnesses use Unity substitutes and run in work/. Existing Christmas and snow mesh checks pass. Live rendering and the 144 FPS target remain unverified because this computer contains game reference DLLs without a runnable game.

Earlier changes retained on this branch include shared snow stages and worker sampling, hidden-grass generation skipped in deep snow, occupied mesh slots, terrain queries cached for parked cars, and restored WeatherView v1 compatibility. The compatibility check binds the real publisher through Slap Pack's actual delegate binder and passes 10,000 allocation-free reads.

## Where things stand

- **README and checklist** (2026-12-01, `claude/elegant-lamport-1pckup`, docs only). The README's features split into sections, the
  version-history notes taken out, the settings table brought in line with `Mod.cs`. The owner passed checklist items 42-47, 58-62,
  69, 77, 79-84 and 88-91 (archived with 73-76, 78 and 87); only 85 (the traffic and the deer) and 86 (broken guard rail in a room)
  are still open.

- **The Show truck key is gone** (2026-12-01, 0.38.1). The owner didn't want a debug key parking a truck in front of the car: `TruckShow.cs`
  and its key (Insert, "Show truck (Open World)") are removed, with their lines in the README, the ShowCoords description and the
  checklist. Look at the trucks in traffic, or at the liveries with `tools/truck/render.py` (`TRUCK_LIVERY=`). 0.38.0 (the liveries) was
  released with it; 0.38.1 is the release without it.

- **Truck liveries** (2026-12-01, `small-polish-branch`, 0.38.0, in-game test item 91). The owner: three new liveries for the tractor
  trailers, parodies: Shoopz's own trucks (after Sheetz's: an artist's mural on the van, the banner at the front, a crew member and a
  deal or recruitment line on the rear doors; the owner rejected a first mural that copied a real one's lettering, keep the art
  original), Flowers By Irene (black, white lettering) and New Dominion Freight Line (after Old Dominion's). WARP Trucking stays: four.
  - `tools/truck/truck.py`: a livery is a dict of paint (body, upper over a beltline for two-tone, van, rails) and painters (door,
    fairing, van side, rear doors); every livery paints the same skins at the same places, one atlas each (`LIVERIES`:
    `textures/truck.png`, `truck_shoopz.png`, `truck_fbi.png`, `truck_ndfl.png`). The layout gained solid skins (`body`, `b_dark`,
    `upper`, `u_dark`), so `TruckModel.cs` was regenerated (UVs only). `render.py` takes `TRUCK_LIVERY=`.
  - Game: `TruckMesh.Liveries`, `LiveryOf(car)` (an integer hash of the car's number: the same on every machine, so no message);
    `TrafficTrucks` makes each livery's material when first worn and repaints a pooled rig for its next truck, physics trucks and
    stand-ins painted as made (`Paint`).
  - check.sh compiles with no warnings. Not seen in game.

- **Trucks take the game's weapons; shootable tyres** (2026-12-01, `small-polish-branch`, 0.37.2, in-game test item 90). The owner:
  "obviously we need gun damage. The trailer will take no damage, the cab will have double HP as a regular car. Include the engine smoking
  from damage too", then (rightly) why not the one damage path the traffic's cars use, and "dont forget the shootable wheels".
  - Damage: every weapon calls `EnemyController.TakeDamage` on what it hits, which `TrafficDamagePatch` already takes over for the cars (they
    are the enemy car). The cab now carries an `EnemyController` (added after its `TruckPart`, switched off; `TruckEnemyAwakePatch` skips its
    `Awake`, which reads the enemy car's controller), so guns, rockets, blasts, ram, spike and the player's crashes all reach it and the same
    patch hands them to `TruckBody.Damage`. The trailer has none: no damage. Checked in the decompile that nothing breaks on a bare one
    (the debug tools listing enemies read its name, `alive`; `TimeRewinder` its `canMove`; `LapShield` finds it on no leaderboard; the race's
    enemy lists never hold it). `alive` set false on a wreck (the spike lets go, the tyres stop being tested). A first try with a patch per
    weapon was replaced by this.
  - Health: `CabHealths` 2 times the enemy car's `carStats.health`; other hits (traffic cars, walls) by impulse reckoned in a car's health;
    `TruckBody.Hit` skips the player's car (the game's crash damage comes through the component). Engine smoke on the hood top from the first
    hit, thicker as health drops (`EngineSmoke`). Health in states as a share (they carry 0 to 100).
  - Tyres: the game's guns test the enemy cars' tyres first (`CarTireDamage.Seen`); `TruckTyrePatch` tests the trucks' eighteen after it (the
    enemy car's ellipsoid; up to 1.5 units past the hit, as the tyres sit inside the cab's box and under the trailer's), bursts the nearest
    (`TruckBody.ShootTyre`: the enemy car's puff and sound, the wheel hidden for `TyreDead` 45 s, the traffic cars' `CarTireDamage.deadTime` set the same (the owner: the game's 6 s
    came back "within seconds", but not forever); its contact's spring and grip
    scaled by the share of its wheels left, so duals keep half) and `TruckShotPatch` stops that shot damaging what is behind. In a room the
    shooter sends it to everybody (`TrafficRoom.Tyre`, Msg 8, reliable) and each machine bursts it on its body or stand-in.
  - The traffic's physics cars already had shootable tyres alone (they are the enemy car: the game's `CarTireDamage`, its wheel's grip and
    spring off while burst, in `CarControllerNew` for any car; their layer is one the guns hit, as item 78's shooting proved). In a room a
    burst was only on the shooter's screen: now `TrafficTyrePatch` (after `CarTireDamage.Burst`) sends it with the same message and each
    machine bursts it on its body or stand-in of that car (`BurstFromRoom`, by reflection, not sent again).
  - check.sh compiles with no warnings; meshcheck and jview leave `TruckDamage.cs` out. Not seen in game.

- **Tractor trailers in a room** (2026-12-01, `small-polish-branch`, 0.37.1, in-game test item 89). The owner: "finish hooking the new
  tractor trailers up to multiplayer". Done as the car stand-ins are (`TrafficStandIns`), in `TrafficTrucks`' room part and `TruckBody`:
  - Physics trucks in a room: only the machine whose player is nearest takes one (`NearestHere`, as before); the driver hands it to a
    player clearly nearer (`HandTo`/`HandBody`, the cars' rule). Its body turns into a stand-in in place there (`TruckBody.ToRemote`), and
    the stand-in on the new driver's machine drives on from where it is (`FromRemote`), or, with none, bodies are made where its rig is drawn
    (`AdoptTruck`). A take lost to another machine's in the same step turns into a stand-in too.
  - States: two per truck, the tractor's and the trailer's (`TrafficRoom.FlagTrailer`; `Version` 4), with the cars' states (15 a second,
    unreliable, only near another player), loose trucks too (out of their day: `TruckBody.Loosen` keeps its car now, sent while
    `LooseBy` is this machine).
  - Stand-ins (`TruckCame`, `TruckStandIns`): a `TruckBody` made from the first tractor state (at most 6, within 500), both bodies kinematic
    (speculative contacts, the joint unbreakable), each played back from its own states (`Play`, `PlayTrailer`; the trailer hung on the
    kingpin until its states come), smoke and wreck from the flags, wheels turned by its speed; the rig hidden meanwhile. Dropped stale or
    far (back to the rig from where it was), a wreck or a torn-apart one left lying until the player is past sight. Hits on a stand-in go to
    the machine with the bodies (`TruckBody.Damage` → `RemoteHit`; the `Damaged` call-back finds the truck by `OwnTruck`). The deer see a
    stand-in's halves with the states' velocities. The overlay: `trucks ... n stand-ins` and the room part's `and n trucks`.
  - Checks: `check.sh` compiles with no warnings; trafficsim `TRAFFICSIM_ROOM=only` seeds 1 and 2 pass. The stand-ins are Unity code
    (nothing headless drives them): not seen in game. Nothing of the trucks' physics has run anywhere yet either (item 88).

- **Tractor trailers on the highway** (2026-12-01, `small-polish-branch`, 0.37.0, in-game test item 88). The owner: set the truck up to
  drive the highway; "you will do full physics, i wanted to know how we would attach the truck and trailer"; masses "whatever is
  realistic ... if you drive into a truck at 100mph, its going to absolutely destroy it"; the trailer may tear loose; jackknife and
  rollover "something trucks can do". Built in three steps (rooms are the fourth, not done):
  - **The simulation.** `Schedules`: each through car a truck by the race's seed at `TruckShare` 0.25 (18 to 28 of 100 a race), placed
    clear of junctions by its length. `Traffic.TruckLength` 68.5 (the model nose to tail), `TruckWide` 8.5. `Meso`: `LengthOf`, `Extra`,
    `Slots` (a truck 5 cars' room), `Used`/`Full` (an empty lane always takes one: the trunk has lanes shorter than a truck between close
    junctions, and with a 5-slot truck never fitting they deadlocked; its tail then hangs back into the box, as a real one's would),
    `ExitAt` (the stop line clear for the next only once its tail is over), its tail in conflict passes. `Micro`: every fixed car length
    that meant another car's now that car's (`Len`, `Overlap` for alongside in lane changes and placing), a truck's extra length on its
    areas' far ends (`Clear`, `Siblings`), `RoomPast` (its tail clear of the box; onto a lane shorter than it, it goes if a car would),
    `MesoTail` by tails, trucks start in the outer lane and pass only much slower cars (`Pass`'s bias). `Trail`: a point back along a
    car's way (lane, the connector it came by, the lane before; straight on back past a lane's start with none known). `Conflicts`: the
    trunk's straight-on connectors swept at a truck's width (`HalfWidthOf`; a truck in the inner lane at node 10 met a car on the tight
    right turn from the outer lane, which had no area for car widths). trafficsim's overlap check takes a truck's whole length (boxes
    along `Trail`).
  - **Fixed after the owner's first drive: no trucks to be seen.** Every truck mesh was on the Enemy layer, which the cameras don't
    draw (the drawn rigs were invisible walls). The car traffic had solved this already: its copies keep the meshes on Default and
    only the collider root on Enemy (the owner: "we already solved this exact same problem with our car traffic"). Now the same (`Holder`
    for the boxes, `Part` meshes on Default). **Before building anything drawn, copy how the car traffic does it.** Also: a fault drawing
    trucks is logged and leaves the rest of the traffic running; the overlay's traffic line counts the trucks drawn; the log notes the
    first truck drawn.
  - **Fixed after the owner's second drive (a screenshot in a room): the drawn trailer's tandem floating** feet over the road. Its tilt
    had the wrong sign: on any grade it tipped nose down instead of up, lifting the tandem by twice the drop over its length. Both tilts
    are `TruckRig.Tilt` now; trafficsim's `TiltCheck` (in `TruckDay`) puts the trailer's tandem and the tractor's steer axle on the
    ground on grades against Unity's rotation written out on its own.
  - **Drawn.** `TrafficTrucks` (part of `TrafficCars`): trucks never get the enemy car's copy (they are not in `drawn`, so no physics car
    or contact car code ever takes one); a rig of `TruckMesh`'s tractor, trailer and 18 wheels hangs off the sim's pose point by
    `TruckRig` (the tractrix: drive tandem trailing the pose point, trailer tandem trailing the kingpin), stood on the ground, front
    wheels steered, wheels spun, a headlight; two kinematic boxes. The deer see both halves (`Mover.HalfLong`/`HalfWide`, Deer's
    traffic hit box per mover). trafficsim's `TruckDay` (also `TRAFFICSIM_TRUCKS=only`): the player along the trunk's longest road, every
    truck in the micro drawn by `TruckRig`: the trailer's tandem no more than 4 off its line past the steady off-tracking of the sharpest
    bend under it. Seeds 1 to 8: at most 3.6 (node 524's straight-on connectors, where the trunk turns at the junction, and the drawn pose
    a step behind cuts that corner too). Off-tracking is real: a trailer cuts about (11.7² + 42.9²) / 2R inside a bend.
  - **Physics.** `TruckBody` (see its summary: the joint, ten raycast contacts, friction circle, real gravity `G` with the scene's
    shortfall added since the game's gravity isn't known here, pure pursuit, bends at 0.2 g, damage by impulse, the enemy car's smoke and
    fire copied on, a wreck explodes after 8 s and stays). Real masses (8,000 and 27,000 kg) in the game car's scale: the player's car's
    rigidbody mass is taken as 1,400 kg (`CarKg`); the log's physics car line gives the real numbers to check against. Up to 4 at once
    (`MostTrucks`), alone only (`room == null`): in a room trucks stay drawn walls. The game's own crash damage on the player's car uses
    the reduced mass, so a heavy truck hurts it fully. Not seen in game: nothing of the physics has run anywhere yet (no Unity here).
  - Checks: trafficsim seeds 1 to 5 (seed 1 with the game part and every junction micro) all pass; seed 5 run first fails `micro box` and
    `micro overlap` once (car 1939 at node 30, cars only): the same on the commit before this work, so not the trucks'. meshcheck all
    pass (11,560 conflict areas, was 11,543). `check.sh` compiles with no warnings. meshcheck and jview leave out `TrafficTrucks`,
    `TruckBody`, `TruckShow` and `TruckMesh` (the model commit had broken both builds: `TruckShow` reads the mod's keys).
  - To tune from the owner's tests: the masses (`TruckBody.TractorKg`, `TrailerKg`, `TrafficTrucks.CarKg`), damage (`HitFrom`, a full
    hit at 18 m/s), the joint's break (`BreakG` 6), grip `Mu`, springs `Sag`/`Damping`, bend speed `BendG`. Wreck fire placement
    (copied particle systems, scale 2) is a guess.

- **The tractor trailer's model** (2026-12-01, `claude/wonderful-brown-8z68z4`, 0.36.6, in-game test item 87). The owner: "I'd like to
  add tractor trailers to the highway. just to start off, can you model the truck and trailer in the Half Grip style?", with a photo of a
  green Mack day cab pulling a white 53-foot dry van ("WARD", "SHIP THE WARD WAY!"). Built in `tools/truck` (Python, numpy and Pillow;
  see its README), the deer's way: box-modelled low poly (side profiles lofted across with chamfered edges, boxes, cylinders) and painted
  as pixel-art skins on one 1024 x 512 atlas (`OpenWorld/textures/truck.png`, point filtered), lettering in the signs' pixel font. Real
  dimensions (102 in wide, 13 ft 6 in high, 4.6 m wheelbase, kingpin 36 in back, 11R22.5 tyres); about 68 units nose to tail. Livery a
  parody as Shoopz is: **WARP Trucking**, "SHIP THE WARP WAY!" (`FLEET`, `SLOGAN` in `truck.py`). Three meshes: tractor (784 triangles,
  origin under the drive tandem), trailer (282, origin under the kingpin), one wheel (60) placed 18 times so wheels can spin and steer.
  `export_cs.py` writes `TruckModel.cs`; `TruckMesh` makes Unity's meshes and material; `TruckShow` parks one broadside ahead of the car
  on the Show truck key (Insert, with ShowCoords on), with box colliders. No world, traffic or determinism change. check.sh compiles with
  no warnings. Not seen in game: the previews (`tools/truck/preview.png`, `preview_detail.png`) are a software render of the same atlas.
  - Next, to agree with the owner: how the trucks drive. Our traffic's cars are the game's enemy car; a truck in the lane graph needs
    its length in `Micro` (following, the boxes kept clear, lane changes, turns: the trailer's off-tracking), probably trunk-only
    through trucks first (like the 100 circling cars), drawn kinematic from `Micro.Pose` with the trailer trailing on its kingpin, and a
    physics body near the player later. Also more liveries (cab colours, plain white vans) and a sleeper cab.

- **Broken guard rail in a room** (2026-12-01, `small-polish-branch`, 0.36.5, in-game test item 86). The owner: "need broken guard
  rails to be replicated in multiplayer". `RailRoom` (no Unity types, tag 0x5A, the race's seed in every message): a panel only goes
  from whole to broken, so the room's state is the set of broken `GuardRails.Pieces` indices and nothing needs settling. The machine
  whose physics breaks a panel (its car, or a physics traffic car it drives) sends it to everybody with the debris' velocity; the host
  passes on every break new to it (else a player saying Hello while a break was on its way to the host missed it: railsim found it)
  and answers a late joiner's Hello (sent once its rail is laid out) with them all. `GuardRailView` reads the messages every frame
  (even before its layout, so the host never misses one) and tears a shown panel loose with that velocity (`GuardRailPiece.Tear`), or
  just removes one not shown. Dents short of a break, the splice knocks to the neighbours and the debris' flights stay each machine's
  own (a neighbour broken by a knock is a break of its own and sent). `tools/railsim`: 8 machines, 20 seeds a run, all agree (seeds 1
  to 80 run). check.sh compiles with no warnings. Not seen in game.
- **The traffic and the deer** (2026-12-01, `small-polish-branch`, 0.36.4, in-game test item 85). The owner: "the traffic has to
  interact with deer when players are nearby"; "it's cool if the traffic hits deer sometimes"; "can have the traffic swerve too".
  - Drivers stop for deer: `Deer.RoadBodies` (called from `TrafficPhysics.ReadBodies`) gives every live deer within 1,100 of this
    player that is on its road at its crossing, now or at 0.8 to 4 s ahead (`Micro.DeerAhead`), to `TrafficLive.OtherBodies` as
    `Micro.DeerBody` (half 3.3 long, 2.5 wide; the future ones standing). They go to the host in this machine's inputs, so the lockstep
    holds whatever deer reactions a machine has heard of. With 2.4 s ahead cars at highway speed couldn't stop (trafficsim hit); 4 s is
    enough on the trunk.
  - Deer bolt from traffic: `Deer.TrafficReact`, a deer at its crossing with a moving car (`TrafficCars.MovingNear`: drawn poses, a
    physics car's body) under 2.2 s from it and within 9 of its way, or within 18: a flee claimed as for the player's car.
  - Traffic hits deer: `Deer.TrafficHits`, an everyday car's box at its pose and a frame back against the drawn deer's shapes; killed
    and thrown (claimed of the host), a physics car driven here slowed by an impulse. No damage to the traffic car.
  - Swerve: `TrafficCars.Dodge` (drawing only): a moving car within 35 short of a deer on the road (and 12 past), the deer within 7 of
    its way, moved up to 3 sideways behind the deer and turned with the curve; drawn cars' poses (`Place`, and `MovingNear` so a swerve
    can miss), physics cars' way ahead (`TrafficPhysics.DodgeWay`, pure pursuit steers round). The simulation's cars stay on their lines.
  - trafficsim `DeerDay` (in the game part, `TRAFFICSIM_DEER=only`): a deer trotting over the trunk's longest stretch 8 times beside the
    player: seeds 1 to 3, 4 to 6 cars slowed to half speed or less, no car in the deer. Fails on a car in it not braking. The swerve and
    the hits are only in game. Not seen in game.
- **Deer on the highway** (2026-12-01, `small-polish-branch`, 0.36.3, in-game test item 84). The owner asked whether deer can jump the
  new guard rails and K-rails; they never came near (sites were lanes and secondary roads only, every leg kept off every other road),
  and the owner: "we should absolutely have deer on the highway". Now:
  - `DeerSites` takes the trunk too: 400 from its ends (the tunnels), 200 from its junctions, 150 from its median openings and bays
    (`TrunkLanes.Zones`); the no-other-road test near the crossing capped at 25 (it compared against the road's own half, 46 on the
    trunk, and rejected everything). 772 sites (was 752): 20 on the trunk, 3 to 6 groups a race of 160, all crossing.
  - `Herds.Clear` waives the big roads' extra 6 within 15 of the group's own verge points (`VergeReach`): the verge points are 5 off
    the paving, so a crossing over a secondary road or the trunk always failed its leg test (secondary groups never crossed). Lanes
    are unchanged. Over the trunk a calm group always trots.
  - `DeerHops` (drawing only, no Unity types): a deer's hooves lifted 4.2 over a guard-rail panel or K-rail line, falling to nothing 3
    off it, with the extend pose (`Deer.Draw`); positions stay `Herds`' pure function. Dead deer's bodies stop against a rail when low
    enough to meet it (`DeerKills.Body.At`'s `rail`, given `DeerHops.Nearest`); the rail is this machine's layout, built on the main
    thread once `GuardRailView` has, so a body thrown before that on one machine could end elsewhere than on another (cosmetic).
  - meshcheck's `deer`: groups at highway crossings each race, every deer near a rail only at its own trunk crossing and over it
    (hooves above 3.2 within a unit of the line: 4 and 62 bounds counted over the calm days and flights), no dead deer's body through a
    rail (40 extra throws at the trunk crossings' verges, 18 reaching a rail). All pass; `check.sh` compiles. Not seen in game.
  - Not done, to offer: more groups on the highway (it gets its share of the race's draw), traffic doesn't see deer (it never did
    on the lanes either; on the highway it drives through them).
- **The highway's median drives like grass** (2026-12-01, `small-polish-branch`, 0.36.2, in-game test item 83). The owner: the grass
  median had the road's properties. It was the trunk's texture on the road's mesh, whose collider has tarmac's handling. `RoadMesh.Strip`
  now lays the trunk in three quads, the median (±`TrunkLanes.MedianHalf`) into a mesh of its own (`RoadMesh.Build`'s `median`, the
  trunk's material and texture columns); `Streamer` makes it the tile part "Median" with the ground's `HandlingModifier` (`GroundGrip`
  0.85, `GroundDrag` 1.6) and counts it driven for resets. The junctions' paved openings are laid over it 0.03 up in the road's part, so
  crossing there is tarmac. meshcheck's `median` checks it (`MedianGrass`: 858 points along the centre line all on the median part, none
  with the road's part at the grass's level); `clip`, `poke`, `float`, `faces` and `holes` unchanged; jview draws it as before (2 pixels
  of K-rail foot now meet the median's surface). Not seen in game: the grip numbers are the fields', to tune if it feels wrong.
- **Fixed: a micro car left standing in a junction's box** (2026-12-01, `small-polish-branch`, 0.36.1). trafficsim's `micro box`
  at node 433 (-12,661, -7,091), a trunk junction whose stretch of trunk on to the lit node 18 is only 28.6 box to box since the
  wider shoulder (room for two cars). `Micro.RoomPast` said "room" whenever the lane out was empty, without counting the cars
  already in the box going onto it: three cars went in behind each other as node 18 went red, the third stood in 433's box. An
  empty lane out now has to hold the cars going onto it, the first up to its stop line (`roomEmpty`); a lane too short to stand on
  at all (`OneBox`) is left to `Through` as before (without that, every such pair deadlocked). Not seen in game.
- **Shoopz, the start** (2026-12-01, `small-polish-branch`, 0.36.0, in-game test item 82). The owner: a garage and parking lot off
  the road at the spawn, the spawn points in its bays, no start lights or grid decals at the spawn (the events keep their lights). Asked
  for a Sheetz parody named Shoopz in Sheetz's red and white with a brick store, nose-in bays, 20 for a full room, a garage at a pump,
  traffic kept out, kept simple for now (PLAN's standing decisions). Built:
  - `Town.PlaceShoopz` (first of the lots): beside the Kingsbridge link at the spawn `SpawnOnLink` chose (it is unchanged), the nearest
    spot along it where `Fit` passes, west side first; its frontage may stand back 14 from a bend (6 for other lots), cut and fill 9.
    It went at (-3,115, -5,836), right at the spawn, west side, level. It moves the spawn into bay 0 facing the store and sets
    `Network.Lift` from that bay. Layout constants in `Town` (`Shoopz*`, `SpawnBayLocal`): canopy 124 x 30 at v 30 over six islands
    (u -45 to 45, 18 apart), the garage circle at u -58 beside the left one (facing the road), rows of ten 9 x 16 bays at v 66 and 104,
    store 100 x 50 from v 126. Not a traffic destination (`Traffic`'s switch skips it; no residents' bays).
  - `Buildings.Shoopz`: surfaces, islands with pumps and posts, red canopy, brick store with a shopfront and a red band, SHOOPZ panels
    (`Builder.Panel`, texture `ShoopzLettering` from the pixel font; materials `ShoopzRed`, `ShoopzSign` on the end).
  - `WorldScene.PlaceGrid`: the scene's slots in bays 0 to 7 at their bay's height + 0.5, their `GridPosition` sprites off; the
    semaphore put away (`StartLights`, inactive before any Start, so the game's countdown finds none and the car goes at once).
    `EventRace` shows it in `LightsToStart` and hides it in `EndLocal`.
  - `MultiplayerLink.HookGrid`: prefixes on the Multiplayer mod's `RaceSync.ExtraSpot` (players 7 to 20 into bays 6 to 19; it used to
    walk back along the racing line, the unseen loop round the spawn) and `GridPoint` (the slot's own height, not 1: the lot follows
    its road's grade in general, though this one is level).
  - The respawn's free-slot search covers the 20 bays; the garage at the pump is a respawn choice like any.
  - meshcheck `spawn` (new) and `garages` (the islands and pylon as obstacles) pass. Seen only in a flat-colour render so far
    (scratch); to tune from the owner's screenshots: sizes, the sign's size, the store's look (plain for now on purpose).
- **The highway's outer shoulder widened** (0.35.1, item 81): `TrunkLanes.OuterShoulder` 10 (was 4), the trunk 92 across (`TrunkLanes.Half`,
  `Width`, `Shift`: the texture's columns moved by `Shift`). Streets, tracks, paths and drives walked by `Network.Walk` stop short of
  running alongside the trunk (one village street, Carrow's, ran on to its new edge and took its height in steps). Not run since:
  trafficsim (the lanes are unchanged, the road geometry wider), preview.
- **The highway's guard rail, and the K-rail moved** (2026-12-01, `small-polish-branch`, 0.35.0, in-game test item 81). The owner: breakable
  guard rails on the highway only, "try not to make them too fragile"; the K-rail was in the middle of the median, not along the road side
  (keep the K-rail). The K-rail now runs along both median edges on its stretches (`RoadMesh.KRailMid`, 10.7 off the centre; layout
  unchanged). `GuardRails` (pure) lays W-beam on the trunk's outer edges by real warrants: a fill over 5.5 units 16 past the edge (the
  trunk's fills are low: about 0.8 km from that alone), woods 8 past the edge (most of it: the trunk runs through forest), a Signal
  Ahead pole in the clear zone (the rail now runs in front of it), water within 30, a bridge's approaches (the trunk has no bridges
  now); 60 carried on upstream, 20 down, ends turned down. 69 runs, 9.5 km real (about half the edges), 2,487 panels. `GuardRailView`
  draws panels within 700 of the car, each its own box collider; `GuardRailPiece` breaks them: speed square into the rail past 20 units/s
  (6 m/s) adds (v - 20)² times the body's mass over the player car's, the beam dents back up to 0.6, at 1,600 it tears loose (one hit at
  18 m/s square on: 65 km/h straight in or 30° at 130 km/h; a 100 km/h 25° hit only dents it, four or five break it), the car keeping
  75% of its way; a quarter of the blow to the panels either side; debris gone after 60 s. Breaks are local, not sent to a room.
  First in-game look: the whole rail glowed white (the double-sided beam's back-to-back faces shared vertices, `RecalculateNormals` gave
  zero normals, NaN through the bloom, as the median once did): `GuardRailMesh` now builds every face with its own vertices and normals.
  meshcheck `guardrails` checks it (and every panel's faces). To tune from the owner's play: `GuardRailPiece.Free`/`Breaks`, `GuardRails.WoodsNear` (how much rail),
  whether the car snags on a panel's end or the collider (2.6 deep behind the face) feels right, the frame rate along railed stretches.
- **The highway's crests and dips rounded** (2026-12-01, `small-polish-branch`, 0.34.1, in-game test item 80). The owner: numerous spots
  sharply drop or rise like a ramp; the grades themselves are fine, it is the lack of a transition. Measured: every height step on the
  trunk (`Hold`, `Dry`'s embankments over water, the ways into the tunnels, the trunk spawn's level stretch) left a plain corner, the
  grade going 0 to 5% between two samples 8 apart: 17 such corners of 4 to 6%. `Network.Round` now fits the trunk's heights afresh
  right after its build (least squares on heights plus a stiffness on second differences, a banded solve; the outer 700 of each end
  and bridge decks held, never under the water floor), before any other road joins it: the grade now changes at most 0.21% a sample,
  the steepest piece 2.8% (was 5%), heights moved under a unit over most of it; the coastal dip at (7,777, -8,929) filled by up to 5
  (it went 4.6 under the sea between embankments). The trunk was levelled for a spawn grid nobody used (the spawn moves to the main
  town's link road, `SpawnOnLink`): it is levelled now only if that road is missing (`LevelGrid`). meshcheck `profile` checks it.
  Not done: the other road classes have the same kind of corners (lower speeds); `RoundStiffness` (40,000) and `RoundKeepEnds` to tune.
- **The highway's Signal Ahead signs** (2026-12-01, `small-polish-branch`, 0.34.0 (now 0.34.1), in-game test item 79). The owner's spec: like
  Pennsylvania's active Signal Ahead (photos in the session): a yellow SIGNAL AHEAD diamond on a mast arm, a yellow beacon each side
  flashing in turn **all the time**, a RED panel set into the diamond's top above SIGNAL (the owner corrected the first try, which had it over the diamond) lit (steady) **just before yellow** (we use 3 s, `SignalAhead.Lead`) through the
  amber and red, dark on green; **on the highway only**. `SignalAhead.cs` lays them out (each trunk way into a lit junction, 8 s at the limit
  back, short of the lit junction behind, clear of side roads' mouths, no bridges over or under); `SignalHeads`/`SignalMesh` draw and light
  them; meshcheck `ahead` checks them (18 of 18 placed, 161 to 209 m real before the line). `AHEAD_PPM=<file>` draws one head-on. Not
  seen in game yet: the RED's glow by day and night and the RED's size (made bigger at the owner's word; SIGNAL AHEAD as it was on a 54 in sign so AHEAD clears the border; the beacons stand in front of the arm, which went through one) are guesses to tune from the owner's screenshots.
- meshcheck didn't build (`TrafficStandIns.cs` wasn't excluded from it): now excluded.
- **The traffic rework goes to `main` as 0.33.0** (2026-11-29: the pull request from `traffic-rework-branch`'s work, `main` merged in
  keeping the rework's tree; `main`'s only other work was the old traffic, which the rework replaces). The traffic is rebuilt from
  scratch: **read `docs/TRAFFIC_REWORK.md` first**. The old traffic is on `traffic-test-branch` (kept, not to be worked on, but **read
  it for what it already solved**). `traffic-rework-vanish` holds a tried-and-dropped kerb reroute; it can go.
- Phases 0 to 5 built; phase 6 (rooms): `TrafficState`, the inputs queued, `TrafficRoom` (lockstep), and now **physics cars in a room**.
- Rooms have passed a real two-machine test (item 78). Everything room-only is off alone
  (`room` is null unless `EventLink.InRoom`); keep it that way so item 77 alone stays the guard.
- **Physics cars in a room** (the session before) (the old room's rules, `traffic-test-branch`'s `TrafficRoom.cs` and `TrafficShared.cs`).
  - `TrafficInputs` (pure, part of the simulation): `Input.Hand` (the driver hands a body to machine `Who`: applied only if it still
    drives it and `Who` has a player in the step; `HandBody`, `Handing`); `Giving` (a give-back pending); `NearestMachine`,
    `NearestHere` (from the applied bundle's players: the same on every machine), `HandTo` (another player within 300 when this one is
    past it, or under half as far when this one is over 120 away), `AnyPlayerWithin`, `PlayerIn`; `LooseBy` (a car out of its day: the
    machine whose body it was, `bodyBy` set by the change that lost it), `HasBodyOf` (drives, holds or has it loose).
  - `TrafficRoom`: `Version` 2. `State` (car, x/y/z, turn in 2 bytes a part, velocity, health, flags alive/hurt/loose/dark), `States`
    messages unreliably to all (`ILink.ToAllFast`, `EventLink.TrafficToAllFast`; 26 a message), `Playback` (the old room's; a jump of
    over 60 between two states is stepped, not glided), `Damage` to one machine; `BodyCame`, `Damaged` call-backs.
  - Game (`TrafficStandIns.cs`, new): states of this machine's bodies (driven, standing contact cars, loose; not ways) 15 a second;
    stand-ins (`TrafficBody.Remote`: kinematic, `StandIn` plays back, smoke/lamps/wreck from flags, `Wreck(own)`) made from states of
    a machine that has the body (at most 16, within 500), dropped when it no longer has it, the player is 1,500 away, or states stop
    for 2 s (a loose car's kept); a car handed here becomes a physics car from its stand-in (`FromRemote`) or, with none, from its drawn
    copy (`Adopt`), or is let go to the micro; a body whose take lost or that was handed on becomes a stand-in in place (`ToRemote`).
    `TakeNearest` takes only cars nearest this player; `Bodies` hands a car on (`HandTo`); loose cars kept and given to the drivers
    while any player is within 1,500. Hits on a stand-in go to the machine with the body (`TrafficBody.Damage` → `RemoteHit`).
  - trafficsim `TRAFFICSIM_ROOM=only`: `PlaybackCheck` (the old one: path, jumps, lag, holding, a loose car never moved on, the states'
    message size) and in `RoomDay` the machines hand cars over by `HandTo`, take up cars handed to them, send states over a lossy channel
    (one in ten lost, any order) and play them back, send hits on stand-ins: checks hand-overs happen and are taken up, hits reach the
    machine with the body, stand-ins within 15 of each machine's own simulation 95% of the time and 60 at worst (just after the stall,
    the join and the debug skip left out).
- Not done for rooms yet: on a client the contact sweep looking 0.5 s ahead (for the round trip); two machines both making a standing
  contact car of one parked car (the first `Freeze` holds it; the second machine's body stays too); a car driving its way in or out of
  a spot taken as a body by two machines (`TakeOnWay` now only if nearest, but both may `WindBack` its clock); a client's readings are
  stamped with its own clock; the first `Hand` and the new messages are untested in game.

## Next

- **Tractor trailers**: the owner's in-game tests of items 88 and 89 (the physics above all: nothing of it has run yet; then two machines
  by one truck). Also offered: more liveries, a sleeper cab; trucks off the highway (deliveries) would need turning radii and parking.

0. **Player cars choppy to the other player in a room** (the owner, 2026-11-29, after the two-machine test; driving felt fine on each
   machine). Not settled whether it was our traffic's network load (estimated 50 to 70 KB/s each way with 60 physics cars a machine) or
   the Multiplayer mod's own smoothing. The owner isn't testing now. **The cuts are made** (this session, nothing visible should change):
   - Stand-in states only for bodies within `TrafficRoom.StatesNear` (600) of another machine's player (`TrafficLive.OtherPlayerWithin`):
     stand-ins are only made within 500 anyway, so most states went to nobody.
   - A machine's physics cars' readings go once a bundle come from the host (`TrafficRoom.readsDue`), or with any change (a give-back
     keeps its last reading); the player's place still goes twice a step.
   - Readings packed (`WritePacked`): the car as a varint, its place as 1/64-unit offsets from its machine's player (floats past 512),
     heading and velocity in shorts, time from the message's first: about 19 bytes from 37. `Version` 3.
   - Estimate with 60 physics cars: inputs about 5 KB/s (was about 18), the bundles' readings likewise; states only where players meet.
   - trafficsim: `readings packed`/`repack`/`size` checks (61 readings in 1,192 bytes, off by under 0.01 units); the room run prints bytes a
     second by kind each way (its pretend players drive few bodies: about 230 B/s inputs, 750 B/s bundles); `room hits` now allows for
     fewer stand-ins (3 hits at least, 1 + a tenth astray).
   - **The test for the owner, when they want it:** the room again. Still choppy: the Multiplayer mod's smoothing (then with `ShowTraffic`
     off to be sure). Not yet done: trafficsim driving many bodies a machine to measure the real load.

1. Item 78 passed in a real two-machine test (the owner, 2026-11-29).
2. The rest of rooms from the list above if item 78 shows them (the contact sweep ahead on a client first).
3. Phase 7 (density and polish) per `docs/TRAFFIC_REWORK.md`.
4. Later: the last 24 cars without room at home; visitors to a car park household aren't counted in its public bays by the meso;
   drop the contact physics' handling of cars pulling in or out and `Brake` if nothing needs them; `TrafficLive.Advance` on a worker if
   the frame time shows it; seeds 65 to 96 now and then; right on red when it shows; the hole at (11145, -10111) and four end kinks;
   `tools/jview` doesn't build (10 errors, `TrafficCars.cs` needs `Weather`/`Sky`: was so before).

## Working with the owner

- The owner doesn't know the map's place or street names and hasn't memorised the map: never ask them to decide about a place by its
  name or node number. Make the call yourself, and when you do need them, show a picture.
- **Check the old branch first.** Much of what phase 5 needs was solved on `traffic-test-branch`; the owner was angry at being offered
  designs from scratch for a solved problem. Keep answers short and do the work.
- The cars steer with the front wheels (the owner asked); say "the path is the rear axle's line" plainly if it comes up.
- Homes: the owner's words, "they literally just park in the grass outside the house". Every car is drawn somewhere.

## Checks

- Trucks in a room (this session): check.sh compiles with no warnings; trafficsim `TRAFFICSIM_ROOM=only` seeds 1 and 2: all checks pass
  (the room's messages with `Version` 4 and the trailer flag). The stand-ins themselves are Unity code: only the in-game test shows them.
- `tools/check.sh` (HalfGripRefs' game, the stub HalfGripTools built from `tools/halfgriptools-stub`): compiles with no warnings.
- The stub HalfGripTools: `dotnet build tools/halfgriptools-stub/HalfGripTools.csproj -c Release -p:GameDir=<game> -o <dir>`.
- Tools look for `../halfgriprefs/game`; with the repo cloned as `HalfGripRefs`, a symlink `halfgriprefs -> HalfGripRefs` does it.
- This session (the median's grip): check.sh compiles with no warnings; meshcheck `median faces clip poke float holes` pass.
- The micro box fix: check.sh compiles with no warnings; the full trafficsim on seeds 1 to 32 (with the game and every-junction
  passes on seed 1): all checks pass.
- The session before (Signal Ahead): check.sh compiles with no warnings; the full meshcheck passes. trafficsim not rerun (no traffic change:
  only `TrafficSignals.TrunkArrows` made internal).
- Before that: check.sh compiles with no warnings; trafficsim `TRAFFICSIM_ROOM=only` seeds 1 to 10, `TRAFFICSIM_STATE=only` 1 to 2 and
  `TRAFFICSIM_GAME=only` seed 1: all checks pass. The full trafficsim on 1 to 32 wasn't rerun (its phases 2 to 4 don't use `TrafficLive`).
