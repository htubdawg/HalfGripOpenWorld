# HalfGripOpenWorld

A Half Grip (Steam app 4163270, Unity, Windows) mod: Open World, free roam in a square of country 32,000 units (about 9.7 km) across generated from a fixed seed the
way real country comes about (rivers, settlements, a road hierarchy, land use), built in the Tokyo scene, streamed in tiles, with a
floating origin. Current release: see `OpenWorld/mod.json`.

## How the mod runs

- It is a **source mod** for [HalfGripTools](https://github.com/4l3x4nd3r0/HalfGripTools) (BepInEx 5). At game start the loader compiles
  `OpenWorld/src/*.cs` with Roslyn (**C# 10**, netstandard2.1) against the game's `Assembly-CSharp.dll`, the Unity DLLs, BepInEx,
  0Harmony and HalfGripTools. What ships is the `OpenWorld/` folder, installed to `<game>\BepInEx\HalfGripMods\OpenWorld\`.
- The entry point is `Mod : HalfGripMod` in `src/Mod.cs`. `ctx.PatchAll()` applies the `[HarmonyPatch]` classes in `src/Patches.cs`.
  The Multiplayer mod is patched by hand in `src/MultiplayerLink.cs` at the first scene load, by name, because its classes are internal.
- The loader API is in HalfGripTools' `docs/WRITING_MODS.md`; what is known about the game is in its `docs/GAME_NOTES.md`. The Highway mod
  in [HalfGripMods](https://github.com/4l3x4nd3r0/HalfGripMods) is the model for building a map inside the Stadium scene.
- Game DLLs and scene dumps are in the private `htubdawg/HalfGripRefs` repo (clone it next to this one; `tools/meshcheck` looks for
  `../halfgriprefs/game` by default). Decompile with
  `ilspycmd -p -o <dir> <HalfGripRefs>/game/HalfGrip_Data/Managed/Assembly-CSharp.dll` (set `DOTNET_ROLL_FORWARD=Major` on a newer .NET).

## Layout of OpenWorld/src/

| File | Role |
|---|---|
| `Mod.cs` | Config, scene-load hook |
| `MapEntry.cs` | Adds the OpenWorld map to `RunConfig.maps` as a copy of TokyoNeon with its own track index (30) |
| `Patches.cs` | Harmony: track index, TestMode and weather draw, kept out of run map draws, no laps, no solo AI, reset in place, fell-under-ground |
| `WorldScene.cs` | Builds the world in the Tokyo scene: hides Tokyo's arena and city, grid on the trunk road, tunnel mouths (the trunk's open, see `Wrap`), token track loop |
| `WorldAssets.cs` | Frees the materials and textures made for a race when the world goes (they are HideAndDontSave, so nothing else would) |
| `WorldGen.cs`, `Noise.cs`, `Rng.cs`, `Heap.cs` | The land's height function (layers) and the deterministic randomness and ordering under it |
| `Rivers.cs` | Drainage (priority flood), rivers and lakes, and their cut into the land |
| `Places.cs` | Settlement scores and placement in tiers; softening the land under places; farmland reach |
| `Network.cs` | The road hierarchy: routing, sharing, junctions, profiles, bridges, grown streets and tracks, the back roads joined up (links where the way by road is a long detour, through ways from dead ends), drives and their homes, the ground's road beds |
| `TownPlan.cs` | The towns' streets ring by ring (seafront, old roads, back lanes, ring roads, terrace patches, crescents and closes), streets meeting square, ground kept for the retail park and market place (part of `Network`) |
| `TrunkLanes.cs` | The trunk's cross-section (a grass median 24 wide, flush, two lanes each way, narrow shoulders) and what is laid in its median, worked out once from the layout (built at the end of `Network.Build`): at each side road the median opening and a left-turn bay for the carriageway turning left there (no shoulder lanes, no median lanes to merge from: the owner, "the median is not meant to be used as a lane"), and K-rail on a few stretches clear of junctions. Paint and rails: `RoadMesh` draws them (`TrunkPaint`, `KRail`), the traffic will drive the bays. No Unity types |
| `TurnBays.cs` | Left-turn bays off the trunk, at the T's of main roads listed in `Sites` (Kingsbridge's node 6): `Network.Bays` lays each out before the junctions are cut and widens its road by a lane (`Road.Wide`, `Network.WideAt`, `Network.Widened`: the through lanes half a lane out each, a painted median between them that becomes the bay); `RoadMesh` draws and paints it (`WideStrip`, `BayPaint`: yellow lines, the bay's white line, a turn arrow), `TrafficSignals` gives it a flashing yellow arrow, `SignalPoles` hangs the arrow head. No Unity types |
| `LandUse.cs` | What the ground is at a point (fields, woods, meadow, town...), as a colour |
| `RoadMesh.cs`, `WaterMesh.cs` | Per-tile road, verge, sidewalk, track, drive and footpath, and water meshes and their pixel-art textures; covered bridges on the lanes; the trunk's junction paint (`TrunkPaint`: openings and bays paved at the texture's scale, the edge line broken at side roads, bay lines dotted where cars move in) |
| `Destinations.cs` | The key places the debug teleport goes round |
| `Buildings.cs` | Per-tile houses, high-street shops, the main town's towers, village churches, farm buildings, roadside houses and mailboxes on the drives, and the lots' buildings and surfaces (one mesh, one collider), their materials; houses' walls drawn a storey at a time from wall atlases, roofs as thick slabs |
| `Town.cs` | Lots: the towns' market places, the retail park and businesses on the main roads, and the car parks (every town and village: aisles back from the road with bays either side, sized to what its high street, offices and church bring, kept 45 along the road from a junction), laid out with the roads; the levelled ground under them; nothing parks at the kerb across a lot's front (`Fronting`) |
| `Parks.cs` | Parks (town blocks and a riverside, ponds dug in), their paths, trails round the lakes, benches; laid out after the road index |
| `Circuit.cs`, `CircuitMesh.cs`, `Rally.cs`, `HillClimb.cs` | The race courses: the circuit, the rally stage, the hill climb (sited and laid out in `Places.Build`; the stage's and the climb's roads made first in `Network.Build`) |
| `Herds.cs` | The deer: where they could live (`DeerSites`, fixed with the map: crossings on quiet roads where woods meet fields) and each race's groups from the race's seed (who is a buck, the rare fawn), their spots, legs tested for water and drops, and what each deer does as a pure function of the race clock (`Herds.At`). No Unity types |
| `Deer.cs` | The deer in the game: the skinned mesh in Unity's frame (`DeerMesh`; a buck's with the antlers as a second submesh and material, a fawn the doe's drawn small), and each deer near the car posed in code from `Herds.At`; hits by this machine's car and shots by its guns (tested in code, no colliders), the car's damage, dead bodies drawn |
| `Reactions.cs` | Part of `Herds`: the deer's reactions (alert, flee away, across or after freezing) played from a reaction alone, along the tested legs; the calm day going on from the refuge. No Unity types |
| `DeerRoom.cs` | The deer in a room: each group's reactions in order and the kills, claimed by the machine that saw them and settled by the room's host (first claim wins), Hello for late joiners; the deer's messages. No Unity types (`tools/deersim` drives it) |
| `DeerKills.cs` | The deer killed in a race: each body's flight, landing and slide (or fall when shot) on fixed steps, from the kill (its message read and written here, sent by `DeerRoom`). No Unity types |
| `DeerModel.cs` | **Generated** by `tools/deer/export_cs.py` from `tools/deer/deer.json` (frozen: the painted coat is on its UVs) and `tools/deer/antlers.json` (`antlers.py`): the deer's mesh, bones and poses, and the buck's antlers. Never edit by hand |
| `Plots.cs` | The house plots along the towns' and villages' roads and the footprint test (`Plots.Along`, `Plots.Fits`): what `Buildings` draws and `Traffic` counts as households. No Unity types |
| `Traffic.cs` | The traffic's map, fixed with the world: the driving graph (drives in, no junction where a road passes over another), speed limits and lanes (right-hand), households and their cars (a household keeps only the cars it has a space for at home, `TrafficParking.Homes`), the places that draw trips and their parking (every place parks on a lot, as many as its bays drawn: a high street's, the offices' and a church's draw goes to their place's car parks), routes. Kept from the old traffic as the base of the rework's population (`docs/TRAFFIC_REWORK.md`, phase 2). No Unity types |
| `Schedules.cs` | Each race's plans for every car (the rework's phase 2), from the race seed under `Network`'s rules: a household's car's day as a chain of stops (home, work, a shop or errand on the way back, home, a visit...), each with the time its driver wants to leave and the least it stays (`Leave`: a late car's next stops shift; plans, not a timetable); tours from the NHTS rates and hours, places by gravity (the roads out but the wrap's tunnels), routed on the lane graph as the meso drives (`Meso.PlanRoute`: through the wrap, no turn the lanes don't have), thinned to the survey's share of the day spent driving and given to the household's cars (each home by 02:30 with half its day's driving again to spare, for being held up); legs timed as a car drives them (`Meso.LegTime`); 100 through cars circling the trunk; `At`, where the plans have a car at an hour on empty roads (what the simulation starts from); each later day's seed (`DaySeed`) and a day moved on (`Shifted`) for a race running past 03:00. Day seconds from 03:00. No Unity types (`tools/trafficsim` checks it) |
| `Meso.cs` | The traffic rework's mesoscopic simulation (phase 3): every car's day live on the lane graph from its plans (`Schedules.At` at the start hour); each lane a queue (free time, a 2 s headway, storage so queues spill back), junctions admitting a car on its light and the `Conflicts` areas (cars already through, cars it gives way to coming; a standoff goes to the one held longer), routes on the lanes' live delays (through the wrap), parking with capacity (a full lot sends a car on); free times, turns and conflict timing from `Driver.Run`, micro's gap when merging, cars given way to looked for back through the junctions before while the lanes between are short (to 600), a queue still pulling away at amber judged as a micro driver does (consistency with the micro); routes settled lane by lane (`Settle`: each connector the one landing where the next turn leaves from, in the fewest lane changes with `ChangeRoom` for each), so the micro can drive them; each car's plans its own (`Day`), the next day's begun as it is home for the night (`NextDay`). Not deterministic by need, but is. No Unity types (`tools/trafficsim` runs it); the game runs it through `TrafficLive` |
| `Micro.cs` | The traffic rework's microscopic level (phase 4): round each player, the meso's cars driven as lane agents by `Driver` (following, bends, lights, giving way at the conflict areas by gap acceptance, boxes kept clear, lane changes, chosen ahead through junctions close together (`Pick`, `CanFollow`: the lane a turn a few junctions on needs, got into early), easing off to drop in behind a car alongside, pulling out and turning in (into a left-turn bay beside the house; on a drive, one car wide, not while a car comes the other way; one waiting long waved out, the cars coming stopping `PullRoom` and a car short of it, for 45 s at most while its way stays blocked)); junction groups micro within 1,900 of a player (and the far end of the wrap near its tunnels), meso again past 2,200; the boundary both ways (a car keeps its queue and identity; placed where the meso has it, or into the meso's queue where it is); the player's car as a body (`MicroBodies`); `Pose` for drawing. No Unity types (`tools/trafficsim` runs it round pretend players) |
| `MicroBodies.cs` | Part of `Micro`: bodies the micro's drivers see that aren't theirs (the player's car): laid each step onto the lanes and connectors their footprint covers; a driver treats one on its way as the car ahead at its speed along the lane, and keeps out of a junction box it blocks or whose way out it blocks. Lane changes count them (`BodiesLetChange`). The physics cars gone from their day (wrecks) are bodies too. No Unity types (`tools/trafficsim`'s block and wreck checks) |
| `MicroPhysics.cs` | Part of `Micro`: physics cars. A micro car driven by a body (`TakeBody`, `Read`, `GiveBody`) keeps deciding as the others do, but its place and speed are read back from the body each step (its middle projected onto its lane or connector, back as well as on but never into the car behind, held at its line if it hasn't decided to go); `WayAhead`, the line it steers along; a body knocked off its line (14 off it or turned over 60° from it for a second) is astray and finds its way back at a crawl, keeping its place and its day (`RejoinAim`: onto its line at a slant, full lock or backing round if it faces away, backing off what it nosed into, not off what its driver holds it behind); one on its side 4 s, stuck off its line 30 s getting no nearer, or wrecked leaves the day (`LoseCar`, `Meso.Mode.Gone`: its household goes without it). No Unity types (`tools/trafficsim` drives stand-in bodies) |
| `TrafficLive.cs` | The traffic of a race, live (phase 5): the plans, `Meso` and `Micro` built on a worker at the race's start hour (the first step run round the spawn, so the junctions there turn micro before any car is drawn), stepped a meso step at a time on the race clock (at most 5 s caught up a frame), every car's pose after each step kept with the one before so it is drawn smoothly a step behind; parked cars' spots (`TrafficParking`); the follow-car text. At 03:00 on into the next day (`NextDay`: its plans made on a worker 5 minutes of the race ahead; every car home by 02:30 begins it); follows the weather's debug skip forward (`SkipAhead`); cars driving out of their spots and into them (`Manoeuvre`; a way starts only when no micro car coming along its way couldn't stop short of it, a car still driving in pulls out once in); a car held still or knocked out of its day for the contact physics (`Freeze`, `LoseCar`; the meso holds a frozen car's departure, `Meso.Held`). No Unity types (`tools/trafficsim` runs it frame by frame) |
| `Manoeuvre.cs`, `ReedsShepp.cs` | A car's way between its spot and the lane: Reeds–Shepp paths of the rear axle (`ReedsShepp`: the shortest ways for a car turning no tighter than a radius, forwards and in reverse, each word checked by driving it) at four radii, the quickest as driven clear of the parked cars, the houses and the water (a long or full-lock way in reverse reckoned slower); hemmed in, through the lane beside the spot, backed up a little first, or turned in the road in as many moves as it takes (`Shuffled`); joining the lane no further back than the caller allows; `Hemmed` if nothing is clear; at most 800 words built a plan (`Costs` for trafficsim); timed from standing; a physics car driving it (`Follow`: pure pursuit for the rear axle on each leg, the speed for where the clock has it, `OffWay`). No Unity types |
| `TrafficState.cs` | The whole state of a race's traffic (`TrafficLive` and all it holds) as bytes and back, by reflection field by field (shared references kept, `[NonSerialized]` for this machine's own timings, dictionaries and sets written in key order): what a room gives a player joining mid-race (phase 6, lockstep; `docs/TRAFFIC_REWORK.md` §4 Rooms). Loading fills a fresh build in place, so its call-backs stay wired. No Unity types (`tools/trafficsim`'s `TRAFFICSIM_STATE=only` checks it byte for byte) |
| `TrafficParking.cs` | Where each parked car stands: its own space at home, fixed with the world (`Homes`: on the grass by a house in its garden, by a cottage's drive, farmyard; else at the kerb near its door, a terrace's on a main road or a lane too; a dead end parked one side only), a lot's bays then the kerb at a place, the kerb at a visit (else on the host's own ground); every car drawn somewhere (the meso asks, `Meso.Room`); at the kerb on the side the car comes along (a home's kerb space moves there; at the race's start, facing the way its next drive leaves); spaces given out as the meso parks cars and given back as they leave (the spots' arithmetic from the old traffic). No Unity types |
| `TrafficPhysics.cs` | Part of `TrafficCars`: the physics cars. The nearest drawn micro cars (`World.TrafficPhysics`, 60, within 300 units: every moving car near the player, cars driving out of their spot or into it too; let go past 400) become the enemy car woken without AI or guns (the warm pool, skin, lamps and tyre-mark guards from the old traffic), steered by pure pursuit along `Micro.WayAhead` and pedalled from the driver's acceleration; read into the micro each frame before it steps. A body knocked off its line drives back to it (`TrafficBody.Rejoin`, from `Micro.RejoinAim`). A car driving its way out of its spot or into it (or pulled up to drive in) is a body the micro doesn't read yet (`Ways`, `TrafficBody.WayDrive`): it follows the way on its clock (`Manoeuvre.Follow`), the clock held back while it is behind (`TrafficLive.WindBack`); a way out ends with the micro taking the body on the lane, a way in with the drawn parked car; knocked off its way (`Manoeuvre.OffWay`), it is a knocked contact car. A wreck (no kill: `TrafficDamagePatch`), or a body on its side or stuck off its line, is gone from its day and lies as a loose car the drivers see as a body in the road until the player is past sight (1,500 away; a wreck burns and explodes). The contact physics (the old traffic's, `World.TrafficLoose`, 6): any other drawn car the player's car, swept along its velocity, is about to touch becomes the enemy car on its brakes a moment before; a parked car or one pulling in or out stands in for its car, held still (`TrafficLive.Freeze`: its way, its hold in the lane and its departure wait); untouched it is drawn again once the player is 60 away; knocked, it does its trips while watched (the owner): when its departure comes (at once if it was pulling out), with the player within 300, it is let go (`TrafficLive.DueOut`, `LetGoByBody`: onto the lane with no drawn way) and its body taken as a physics car's astray from its line (`TakeByBody`, `Micro.TakeBody` from aside), finding its way back; further off it lies where it ended up until the player is past sight, then its car carries on from its space; a moving one knocked drives on as a physics car (`TrafficBody.Drive`); wrecked, or on its side when due, it is gone from its day (`TrafficLive.LoseCar`) |
| `TrafficCars.cs` | The traffic in the game: the enemy car's bodies copied as meshes and painted (pooled, the nearest 240: moving to about 450 m, parked about 230 m; no shadows past 75 m), posed from `TrafficLive` and stood on the ground by raycasts, lamps lit driving, the nearest six headlights at night; a kinematic box on the Enemy layer each (a wall to hit; the nearest moving ones are physics cars, `TrafficPhysics`); a car pulling out of or into its spot slid between the two poses; the player's car given to the micro as a body; the overlay line, the follow-car key and the map overlay |
| `Driver.cs` | The one driver model of every micro car: IDM following and stopping, braking for bends, the soonest and latest a car is somewhere, MOBIL's lane-change figures; a lone car's run over a stretch (`Run`, `RunAt`), which the meso and the plans take as a free road's time so a car takes as long watched as not. Pure, no Unity types |
| `Junctions.cs` | The traffic map's junctions as a driver reads them: each arm's way out, the main line (the through road), left turns; builds `TrafficSignals` once worked out. Taken out of the old day of traffic so the lights stand without it. No Unity types |
| `Lanes.cs` | The traffic rework's lane graph (phase 1): a lane each way on every stretch of the traffic's map (two each way on the trunk, the bays off it and Kingsbridge's), each ending at its junction's box (the stop line); connectors through each junction as the path of a car's middle (from 7 behind the stop line): a fillet round each corner (along the lanes, one arc tangent to both; a right turn's cutting no more than 1.5 inside the lanes' corner), else a plain curve, else one arc joining the lane out further on, with a swing the other way first for a hairpin; no turns over 150°; a turn onto a stretch too short to change lanes on (two junctions close together) into each of its through lanes; the wrap joining the trunk's lanes. No Unity types |
| `Conflicts.cs` | The lane graph's conflict areas from geometry: every pair of connectors through a junction (or two whose boxes touch) swept as car bodies along their lines, from four cars' lengths back on the lane in to the tail leaving; kind (crossing, merging, diverging, head on along a drive), who gives way (the lights' phases, PA 3321/3322, first come), and each lane's hold (how far back a car waits clear of what it gives way to, or of the cars crossing on the other green). No Unity types |
| `TrafficSignals.cs` | Traffic lights: which junctions have one (a primary road or the trunk meeting a secondary or bigger), their phases (main line, the trunk's protected left arrows, side arms; Kingsbridge's bay a permissive flashing yellow arrow) and, until the rework's lights (phase 4), a fixed-time plan from the race clock with each light's own offset (`State`, `Protected`), so every machine shows the same light with no messages. No Unity types |
| `SignalPoles.cs` | Where the traffic lights stand, American style: a mast arm for each paved way into a junction with a light, always across the junction from its drivers: on the far right corner where a road carries on, else (a T's stem) on the far verge of the road crossed in line with the lanes (the left if the right isn't clear; two arms may share a pole), at the stop line only as a last resort; over a wide road (the trunk) a span to a second pole on the far verge instead of the arm (`Span`); a head for each lane and one on the pole; each way in's stop line (`StopLine`: at the box's edge, on the trunk across the bay too); each mast's green board (`Board`). No Unity types (meshcheck's `lights` checks them: two heads seen from the stop line, a stop line for each, the signs' lit junctions the same as the lights') |
| `SignalHeads.cs`, `SignalMesh.cs` | The traffic lights in the game: galvanized mast arms or truss spans, yellow three-light heads on black backplates (arrow lenses over the trunk's left-turn bays), each lamp lit from `TrafficSignals.State` at the race clock, each way in's stop line and its green board (`Signs.Overhead`) drawn with its mast; laid out on a worker at the start (`Junctions.Ensure`). `SignalMesh` builds the meshes apart from Unity's objects |
| `Foliage.cs` | The Forest's pines (captured from the main menu), grass tufts, per-tile scatter, instanced drawing |
| `Names.cs` | Every name the world shows (towns, villages, courses): change them here and the signs follow |
| `Signs.cs`, `Lettering.cs` | Road signs: the junction graph and shortest ways, name signs and fingerposts, the lettering atlas; the pixel font. At a junction with lights (`Lit`, the lights' rule on the road classes) the fingerpost is laid out but not drawn (`Hidden`: its ground kept, so houses and traffic don't move) and its places go on green Pennsylvania-style boards with arrows for each way in (`Overheads`), hung on the mast arms |
| `GarageSites.cs` | Where the garages are (filling stations, workshops, the circuit's pits, the rally service area, the hill climb paddock), read from the layout |
| `Garage.cs`, `GarageUi.cs`, `GarageRefit.cs` | The garages in a race: circles, opening on stop in neutral, god mode; the window; the live refit (gun copies) |
| `ShifterHand.cs` | The frame the hand lets go of the active shifter in neutral (what opens a garage and signs on to an event) |
| `GameMode.cs` | The Open World's game mode: a wreck respawns the car at the spawn (in an event, at its last gate), no AI (solo; in a room, the room's race set so) |
| `Courses.cs` | The events' courses read from the layout: centre line, start box off the course, grid spot and a room race's grid slots, waiting spots, checkpoint gates, time limit (pure arithmetic: the preview lists them, meshcheck checks them) |
| `EventRoom.cs` | The events in a room: lobbies, one race per course, standings, cut-off and time limit, results, the weapon rules, and their messages; held by the room's host (the arbiter), on its clock (each machine's real time and the offset to it, synced once a race on the grid, before green is dealt). No Unity types (`tools/eventsim` drives it) |
| `EventRace.cs` | The events in the game: the start boxes and gates drawn, the course's panel, following the local player's lobby (waiting spot, grid slot, start lights to the lobby's start time, timing through the gates, gates sent to the arbiter), respawn at the last gate, the board's text, best times in the config |
| `EventLink.cs` | `EventRoom`'s messages over HalfGripTools' `ctx.Net` (the room's host the arbiter; alone, this machine); holds those that come before the world is built; watches the room for a change; the events' own clock |
| `EventUi.cs` | Part of `GarageUi`: the course's panel (lobbies, Join, Create with the rules), the lobby strip under the board (Start, Leave, pressed with the hand) and the open lobbies panel at the top left |
| `EventBoard.cs` | The cockpit's leaderboard and lap counter: the event on them, tucked into the screen's edge out of one, brought out by the hand |
| `Weather.cs` | Draws a day look and a night look from the game's weathers for each race (room seed), with their rain, snow and grip taken out |
| `Storms.cs` | The weather over the world: rain cells born, drifting with the wind and dying, as a pure function of room seed, position and race time; wetness looking back; the snow line |
| `Sky.cs` | Every frame in a race: the time of day (sun, moon, light, sky, ambient probe, fog, headlights) and the storms at the car (rain, snow, sound, wet roads, grip) |
| `StormField.cs` | The storms round the car on a coarse grid for the painted sky (`Storms.Fill` fills it on a worker). No Unity types |
| `SkyPaint.cs` | The sky painted in code into a panoramic texture: the gradient, the sun's glow and disc, the moon, the stars turning, drifting cloud, the land past the far view lit and fogged; where the sun and moon are at an hour. No Unity types (`tools/skyview` draws it) |
| `Skyline.cs`, `SkylineBuild.cs` | The land past the far view's drawn edge as the painted sky shows it: per sky texel round the horizon, the land a ray meets, its distance, colour and slope (the data; and its build, rays marched over `FarGrid` on a worker). No Unity types (`tools/farview` checks it) |
| `Streamer.cs` | Tile streaming, the per-frame origin check, the highway's wrap (the far end's ground loaded ahead, the jump), debug teleport and overlay; each tile's map picture |
| `WeatherView.cs` | **Public API** for other mods (Slap Pack reads it by reflection): rain, snow, wind, cloud, wetness and the hour at the car, set by `Sky`. See README |
| `MapView.cs` | **Public API** for other mods (MiniMap reads it by reflection): loaded tiles' map pictures and the origin. See README |
| `FarGrid.cs` | The far view's low-detail world: heights every 50 (the tiles' vertices; water lifted, woods' canopy), a picture every 25, the skirts' depths along tile edges. Pure, built after the layout |
| `FarView.cs` | The far view: chunk meshes past the loaded tiles (holes where tiles are, skirts), the sea to the horizon, the cameras' reach |
| `Origin.cs` | The floating origin: moves the scene, particles and trails |
| `Wrap.cs` | The highway wraps round: the trunk's two tunnels joined (a car into one comes out of the other); pure, `Streamer` does the jump as an origin shift that keeps the car and its cameras in place, `WorldScene` builds the open tunnels |
| `FramePerf.cs` | Where the whole frame goes, with ShowCoords only: markers after every step of Unity's player loop, the mod's own systems timed, the renderer's counts and the GPU's time; on the overlay and logged as `Frame timings` |
| `GameCaches.cs` | World positions the game keeps in fields, moved on each shift |
| `MultiplayerLink.cs` | Positions over the network in world coordinates; stand-in cars moved on each shift |

## Rules that matter

- **Determinism.** Every player in a room must get the identical ground and roads. `WorldGen`, `Rivers`, `Places` and `Network` use
  only `Rng`, integer hashing, `+ - * /`, `Math.Floor`, `Math.Sqrt`, `Math.Abs`, `DetMath.Sin`/`Cos` and `Network.Atan2`, and break
  every tie (heaps, sorts) by index. Never `System.Random`, `UnityEngine.Random`,
  `Math.Sin`/`Cos`/`Exp`/`Pow`, or a config value. A change to it changes the world, so everyone in a room needs the same version (the Multiplayer mod enforces that).
  `Storms` and `Herds` (the deer) follow the same rules (from the room's seed and the race clock); `Sky` and `Deer` only draw what
  they say, so they may use floats.
  The traffic's simulation (`Schedules`, `Meso`, `Micro*`, `Driver`, `TrafficLive`, `TrafficParking`, `Manoeuvre`, `ReedsShepp`) must give
  the same result on every machine from the same state and inputs (rooms run it in lockstep): no C library maths there either
  (`DetMath.Sin`, `Cos`, `Atan2`, `Asin`, `Acos`; doubles are fine), no wall-clock time in its decisions, no walking a dictionary or set.
- **Origin.** Anything that keeps a world position outside a transform must be moved on `Origin.Shifted` (or listed in `GameCaches`).
  Positions sent over the network are world coordinates. Only x and z shift; heights never change.
- Bump `version` in `mod.json` with each release and keep `README.md` in step (its `Version **x.y.z**` and `Loaded Open World x.y.z`
  lines).
- **Releases.** When the owner asks for a release, the agent makes it: bump `version` in `mod.json` and the README in the pull
  request (if not already), and once the owner has merged it to `main`, start `.github/workflows/release.yml` with the GitHub tool
  (`actions_run_trigger`, method `run_workflow`, workflow `release.yml`, ref `main`), then check the run finished and the release is
  there. It tags `v<version>` and makes the release "Version <version>" with `OpenWorld.zip`; it fails if that version is already
  tagged or the README's differs. It never runs by itself. It does not compile the mod (no game DLLs there): run `tools/check.sh`
  before the pull request.
- C# 10 and netstandard2.1 APIs only.
- Units: game units, about 3.3 to a real metre (a car is about 14 long, a lane 11). Size things at real scale through that.
  Text a player reads (README, `mod.json`, config descriptions, log lines, the overlay) gives real distances (units / 3.3) or
  says "units": never units called metres. The world is 32,000 units, about 9.7 km, across; until 0.26.1 it was called 32 km.
- Heights: `WorldGen.Height` is a scene height (includes `Network.Lift`); road `Y`, river `W` and place `Y` are from sea level (add
  `Network.Lift` for the scene). Mixing the two sank every building once.
- Match the style: tabs, `///` summaries that explain *why*, `Mod.Info(...)` for verbose logging, `Mod.Log.LogWarning` and a try/catch
  around risky scene work.
- **Keys.** Every key the mod reads (debug ones too) goes through HalfGripTools' `ctx.Keys.Add(key, label, section, shown)` in
  `Mod.Load`, so it is listed in the game's Settings > Controls and can be rebound there; read it with `ModKey.Down`/`Held`. Never a
  `ConfigEntry<KeyCode>` or a raw `Input`/`GameInput` read of a fixed key. Pick a default the game does not use: its keys include F1,
  F3, F4, F6, **F8 (bug report)**, F9, F10 and F12 (see `Controls.cs`, `DevBinds.cs`, `ReportBugKey.cs` in the decompile). `Add`
  returns null if the key is taken, so check for null.
- Do not invent an `ObjectiveKind` (a saved run with one is deleted).
- `HalfGripOpenWorld.MapView` is a public API that other mods (MiniMap) read by reflection: never rename it or change its members'
  names or signatures. It is left out of `tools/meshcheck` (it needs `Streamer`).
- `HalfGripOpenWorld.WeatherView` is the same kind of public API (Slap Pack reads it): the weather at the car, written by `Sky` each
  frame. Never rename it or its members; if a member's meaning changes, bump its `ApiVersion`. See the README's Weather API.

## Checking changes

- `tools/check.sh <game folder> <HalfGripTools.dll>` compiles the mod (see README). Run it before every push.
- `dotnet run -c Release --project tools/preview -- out.ppm [pixels] [x z span]` checks the generator (layout, road density at real
  scale, junctions, grades, ground meets roads, repeatability, tile time, the back roads' detours and the farmland's reach to a road)
  and draws a map; look at it after any generator change.
- `dotnet run -c Release --project tools/meshcheck [-p:GameDir=<game folder>]` runs the world against Unity's types: road surfaces under
  the terrain (clip), roads poking through the roads drawn over them (poke), roads floating (float), grades, bridges clear of the
  water, river water meeting its banks (water), verges meeting the ground, farm track beds, building bases (bases), mesh faces
  (faces), lots, track and path ribbons over the ground (ribbons), sidewalk kerbs, roads under drawn water (flooded), plants in
  the water (plants), ponds, lawns and benches (parks), the events' gates and start boxes (events), paving showing ground or a
  verge at junctions (holes), roads carrying on end to end (joints), dead ends rounded off (deadends), tracks under paved roads
  (tucked), places where three or more roads end drawn as one plate (hubs), the far view meeting the tiles with no gap (farview),
  house walls reading whole storeys and roofs with undersides (facades), drives' houses and mailboxes clear of the roads and water
  (homes), houses, towers and churches off the roads, sidewalks and tracks (clear), few country lane dead ends, no through way hooking round and no main road dead end (backroads), no paved road laid along another (alongside), no lane running in beside the road it ends on, no sliver lane, no buried road driven, no paved road hooking back into its end, no road ends 1 to 8 apart, no lane more than 30° off square, no two roads alone at a place unjoined, no routed road's end kinked at one sample (beside), the deer's mesh and their spots, legs and
  positions never in deep water, over a drop or on a road but at their crossing, the buck's antlers clear of the body and the ground in every pose, fawns few and only in families, dead deer's bodies coming to rest on the ground, fleeing deer never in deep water, on another road or jumping (deer), the highway's wrap: the trunk's tunnels paired, every lane landing in its lane, the tunnel floors clear of the ground (wrap), the
  sea's ring of water kept off the foot of the trunk's cutting at 7,548, -9,002 (seastrip), the trunk's median no lane: every junction
  lane a left-turn bay ending at a junction where its carriageway turns left, K-rail on a few stretches clear of junctions and bays
  (median), a left-turn bay off the trunk at each site, its road a lane wider all along it and no other road meeting the widened stretch
  (bays), the traffic lights' masts: one for every way in, poles off the paving, two heads seen from the stop line, a stop line
  for each, no fingerpost at a lit junction and none missing elsewhere (lights), the lane graph: every lane with a way on and reached,
  every connector and a car's half width either side on the paving, every pair of crossing lines given a conflict area, node 6's
  Pinewick-road pair (2>0 against 0>1) given an area or kept 2 apart, holds within two car lengths, lit lanes ending on the drawn
  stop line, the graph the same built twice, most turns fillets (lanes; `LANES_WHY=1` sorts what is off the paving by kind, `LANES_WHY=all` lists it);
  exits 1 on a failure, naming the failing checks on its last line. It reads the drawn
  surface from `Network.Point` and `Network.Spans`, as `RoadMesh` does. Add a check for every bug fixed.
- `dotnet run -c Release --project tools/jview -- at out.ppm <x> <z> [span]` draws the tiles' road meshes from above round a point,
  marking ground in a mouth (cyan), surfaces poking through (magenta), paving under the ground (yellow) and steps; other modes draw a
  list of points, random junctions or dead ends, list hubs, places or the roads near a point (see the top of its `Program.cs`);
  `lanes out.ppm <x> <z> [span] [connectors...]` draws the lane graph over the meshes (connectors by turn, stop points), or the
  connectors named with their conflict areas in red and the areas listed;
  `JVIEW_TEX=1` draws the trunk and the main roads with their markings (median, bays, lines; a bay off the trunk); `bays` lists the
  bays off the trunk.
  Look at the junctions an owner reports with it, and before and after any change to junctions, cuts or `RoadMesh`.
- `dotnet run -c Release --project tools/eventsim -- [seed]` drives `EventRoom` on pretend machines over a pretend network with
  delays (joins, leaves, the Host leaving, creates and Starts at once, cut-off, time limit, leaving mid-race, a late joiner, the
  rules, twenty players at random, clocks 30 s apart and machines stalling, worlds built late) and checks every machine agrees with
  the arbiter, syncs its clock on the grid and sees green with it; run it after any change to `EventRoom`.
- `dotnet run -c Release --project tools/deersim -- [seed]` drives `DeerRoom` on pretend machines over a pretend network (claims of
  one group's reaction and kills of one deer from several machines at once, a late joiner, twenty players, stale messages, alone)
  and checks every machine ends with the host's reactions and kills; run it after any change to `DeerRoom`.
- `dotnet run -c Release --project tools/trafficsim -- [first seed] [seeds]` is the traffic rework's headless test, grown phase by phase
  (`docs/TRAFFIC_REWORK.md`, section 5). Phase 2: each race's plans over 32 seeds (repeatable, every household's car once, days from home
  to home with stops in order and routes joined up, home by the day's end, through cars on the trunk, the survey's driving share, 2 seeds
  in 7 a weekend) and, for the first seed, the demand against the surveys (trips and cars moving by hour, purposes, trip lengths, a day's
  count by road class, parking, the state at the race's start). Phase 3: `Meso` over each seed's whole day from 03:00 (and the first
  seed's from its race's start hour): every car in one place every 10 s (conservation), no car held over 300 s at a lane's end
  (deadlock), every leg routed, every trip made and every car home by the day's end, repeatable; the simulated day against the surveys,
  delays per trip and the worst queues. Phase 4: the same day with `Micro` round three pretend players (one standing at node 6, two
  driving the lane graph at random) on all 32 seeds, every visible fault failing it: two micro cars' bodies overlapping, two cars in one
  crossing, merging or head-on area past their lines together, a car standing in a box, standing over 10 s with nothing holding it (its
  driver's reasons followed car to car) or round a loop, held past 300 s, changing level in sight, moving further in a step than its speed
  takes it, a car missing its lane (and going the long way round), and conservation across both levels every 10 s; and, for the first seed, the day with every junction micro against the meso
  alone (consistency: the same trips' times paired, and the time lost by lane; `TRAFFICSIM_EVERYWHERE=0` skips it). Phase 5, for the first seed: the game's own path (`TrafficLive`, `TrafficParking`) built as the
  game builds it and run at 60 frames a second for 10 minutes round a pretend player: every drawn pose a number, no drawn car jumping in
  sight, no two parked cars in one another nor one on another road, in a house or the water, the simulation keeping up with the clock, the
  build under 6 s, and its cost a second of the race (and the same from 01:30 over the day's end: the next day begun by every car home, cars setting off and arriving in it, the through cars circling on); then the player's car blocking the busiest lane into node 6 for two minutes (put down once the spot is clear): no car
  drives into it, a queue forms behind it, and it has cleared two minutes after; then physics cars (`PhysicsDay.cs`): cars driving their way out of a spot or into one (anywhere in the micro round the player, for coverage) driven by stand-ins through `Manoeuvre.Follow`: none off its way, stuck behind its clock or in a car; the nearest 24 micro
  cars round the pretend player driven by stand-in bodies (their acceleration a fifth of a second late, drag, pure pursuit along
  `WayAhead`; `TRAFFICSIM_PHYS=lag,drag` for others) through `MicroPhysics` for 10 minutes: no body in another car, none straying off its
  line, none standing a minute for nothing, conservation; one body shoved off the road and turned across it finds its way back onto its line (or to its stop) within 45 s, one put on its side leaves the day; one wrecked in its lane slides to a
  stop and no car drives into it; then the contact physics' part at node 6 (`ContactDay`): cars held still don't move and let go don't jump, a held parked car waits and sets off once let go, cars knocked out of their day stay gone with the queues whole (`TRAFFICSIM_GAME=0` skips it, `TRAFFICSIM_GAME=only` runs
  only it, over every seed given; `TRAFFICSIM_GAME_TRACE=<car>` prints a car frame by frame). `TRAFFICSIM_STATE=only` saves each seed's traffic mid-race and just before the day's end (`TrafficState`), loads it into a fresh one and runs both on for minutes: the loaded state byte for byte the saved one, the two never parting, the save under 2 MB. `TRAFFICSIM_FAULTS=<file>` writes every fault, `TRAFFICSIM_TRACE=<cars>` with
  `TRAFFICSIM_TRACE_AT=<from>,<to>` (day seconds from 03:00, a day 2,400 of them, 100 to the hour) prints those cars each micro step (meso ones too), `TRAFFICSIM_WORST=1` lists the lanes and trips micro
  loses or gains most on against the meso, `TRAFFICSIM_WHY=<lane>` prints what holds the micro cars standing on a lane; `TRAFFICSIM_GEOM=1` with `TRAFFICSIM_LANE=<lane>`, `TRAFFICSIM_NODE=<node>` or `TRAFFICSIM_PATH=<connectors>` lists a carriageway's lanes, a junction's arms, connectors and conflict areas, or a route's connectors. Run it after any change to `Traffic`, `Schedules`,
  `Meso`, `Micro`, `MicroBodies`, `Driver`, `Lanes`, `Conflicts`, `TrafficLive`, `TrafficParking` or the lights. The old `tools/trafficview` went with the old traffic.
- `dotnet run -c Release --project tools/stormview -- out.ppm [room seed] [minutes]` checks the storms (rain cover over 20 seeds,
  repeatability, cost) and draws the world at six times; look at it after any change to `Storms`.
- `dotnet run -c Release --project tools/skyview -- out.ppm [room seed]` checks the painted sky (the sun's disc where its light comes
  from, the horizon the fog's colour, storms seen toward them and nowhere else, repeatability, cost) and draws it at ten times and
  weathers; look at it after any change to `SkyPaint` or the sun's and moon's places.
- `dotnet run -c Release --project tools/farview -- out.ppm [drawn]` builds the far view's low-detail world (time, memory,
  repeatability) and the land painted past it into the sky (it stands where the far view drawn to the fog's end would, a storm's rain
  in front of it, cost), and draws its picture and three views over the country, each to the fog's end and as the game shows it; look
  at it after any change to `FarGrid`, `Skyline`, the land use or how the far view is lit.
- In game: see the test checklist in `docs/TESTING.md`. The owner tests in game and reports with screenshots and `LogOutput.log`.

## What is next

`docs/HANDOFF.md` says where things stand and what is next: read it first, and overwrite it when you stop. `docs/PLAN.md` holds the
long-term goals and the owner's standing decisions (don't reopen them); keep both current. Finished research is in `docs/research/`.

## Working with the owner

- The owner merges pull requests; work on a branch and open a PR.
- If you lack access to something (a repo, a host, a tool, game files), ask the owner for it. Do not try workarounds.
