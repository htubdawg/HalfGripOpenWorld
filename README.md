# HalfGripOpenWorld

A [Half Grip](https://store.steampowered.com/app/4163270/) mod: **Open World**, free roam in a square of country about 9.7 km (6 miles) across (32,000 game units at about 3.3 to the metre),
generated from a fixed seed (the same for every player) the way real country comes about.

### The country

- **Land and water:** a coastal plain and the sea to the south, uplands and mountains to the north; rivers that drain the land to
  the sea, with floodplains, banks and lakes.
- **Places:** two towns (Kingsbridge, the market town, and Westhaven by the sea), villages and about a hundred farms and hamlets,
  each where people would settle. The towns grew ring by ring as English market towns did: a market place on the high street, the
  old town's back lanes, patches of terraced streets each at its own angle, a ring road, crescents and closes past it, and
  Westhaven's seafront.
- **Roads:** a dual-carriageway highway along the coast, main roads between neighbouring places, a mountain pass, town streets,
  country lanes joined up into a web with hardly a dead end (over streams on covered timber bridges), farms and roadside houses on
  gravel drives with a mailbox at the road, farm tracks and footpaths. The highway wraps round: drive into its tunnel at one edge
  and you come out of the other's.
- **Buildings:** houses along every street (brick, stone, whitewash and coloured render; slate, tile and thatched roofs), high-street
  shops, a market place with its cross and stalls in each town, glass towers in Kingsbridge's centre, village churches, farms, a
  retail park, car parks, and filling stations and workshops along the main roads.
- **Parks and trails:** town parks with ponds, paths and benches, a riverside walk, and trails round the lakes.
- **Road signs:** name signs into every town and village, fingerposts at junctions with the miles to the nearest places by road,
  and green overhead boards at the traffic lights.
- **Trees and grass:** the Forest map's pines in the woods and hedges, grass and wheat near the car.
- **Far view:** past the loaded ground the whole country is drawn at low detail, and past that the land is painted into the sky,
  so on the clearest days you see across the whole world.

### Things to do

- **Shoopz:** the start. A red and white filling station off the road into Kingsbridge, every player's car nosed into a bay in
  front of the store (20 bays, a full room's). One of its pumps is a garage.
- **Garages:** where the car can be refitted, repaired and refilled mid-race, and made the respawn point (see [Garages](#garages)).
- **Race courses:** a 2.9 km tarmac circuit with kerbs, gravel traps, pits and grandstands; a 5 km gravel rally stage through the
  upland forest; a 1.5 km hill climb up a mountain valley; and the highway, a 10 km checkpoint race along it from the west edge to
  the east. Each has a timed event, solo or against the room (see [Events](#events)).

### The highway

- Two lanes each way, a grass median (it drives like grass), a wide shoulder (about 3 m) to pull over on, a paved opening and a
  left-turn lane at every side road.
- Traffic lights where the busy roads meet it, and about 200 m before each a SIGNAL AHEAD sign with beacons flashing in turn: its
  RED lights a few seconds before the light ahead turns amber and stays lit until green, so pass it lit and you will meet red.
- Steel guard rail along its edges where a real one would be (woods by the road, high banks, a pole near the edge), and K-rail along
  the median on a few stretches. A scrape only dents it; a hard hit (about 65 km/h square on, or a few hard knocks in one place)
  tears a panel loose and you go through. Broken rail stays broken for the race, for everyone in a room.

### Traffic

- Every household's car has a day planned from the race's seed (work, the shops, friends, home), and cars passing through circle
  the highway. Every car is simulated all race long wherever it is: in detail round you (following, lane changes, giving way, the
  lights), as queues further off, so a queue you leave behind is still there when you come back. Between trips they park on drives,
  at the kerb and in the car parks, pulling in and out themselves.
- The moving cars near you (about 90 m) are real cars with physics: push one, shoot it or wreck it. A wreck is gone from its day
  for the rest of the race (it is not a kill: no heal, ammo or combo); one knocked off the road finds its way back. Any other car you
  are about to touch, parked ones too, turns real just before you hit it, and carries on with its day if you leave it whole.
- **Tractor trailers:** about a quarter of the through traffic, day cabs pulling 53-foot vans in four liveries (WARP Trucking,
  Shoopz, Flowers By Irene and New Dominion Freight Line). Near you (up to 4) one is a real tractor and trailer coupled at the
  kingpin, at real masses (8 t and 27 t): a hard hit or hard braking can jackknife it, too much sideways tips it over, a big enough
  hit tears the trailer off, and hitting one at speed wrecks your car. Only the cab takes damage (twice a car's health); its tyres
  can be shot out and its engine smokes thicker the more it is hurt.
- **Traffic lights,** American style where two busy roads meet: a steel mast arm for each way in, across the junction, a head for
  each lane (left-turn arrows on the highway, a flashing yellow arrow at Kingsbridge's turn lane), on a fixed plan from the race clock.
- In a room everybody sees the same traffic, the same lights, and the same cars knocked about, burning or wrecked.

### Deer

- White-tailed deer in small groups where woods meet fields, by the country lanes and the highway: does with their young, lone deer,
  bucks with eight-point antlers, now and then a bigger herd, and rarely a fawn. Most are out at dawn and dusk.
- They graze, walk between their spots in single file and now and then cross the road one at a time (over the highway at a trot,
  bounding the guard rail and K-rail). A car coming makes them look up, then bolt: away into cover, frozen in the headlights first
  (more at night), or about half the time darting over the road in front of it. Gunfire and a car approaching across a field make the herd run promptly.
- Hitting one damages the car like a crash, more the faster (about 13 at 55 on the speedometer, where a wall does 24; never more
  than about 22), and throws the deer down the road. Deer struck below 20 mph get up and flee, and deer can be shot. The traffic
  brakes, stops and swerves for deer, and now and then hits one.
- They are somewhere else every race, and in a room everyone has the same deer doing the same thing, the dead lying in the same
  place, also for a player who joins later.

![Map of the world: the trunk road orange, main roads yellow, minor roads cream, lanes white, tracks brown, bridges red; the circuit in the north-west, the rally stage (orange) in the north-east, the hill climb (pink) in the mountains north of the middle](docs/world.png)

![The same map with the garages (cyan discs) and the events' start boxes (chequered discs) marked as on the in-game map, and the towns, villages, race courses (the highway along the trunk road) and the start named](docs/world-labels.png)

It streams in tiles 250 units (about 75 m) square around the car, and a floating origin keeps the physics as precise at the world's edge as at the spawn. It is a source
mod for [HalfGripTools](https://github.com/4l3x4nd3r0/HalfGripTools). Version **0.43.4**, made for game version 0.419 and HalfGripTools 1.0.6 or newer.

**Work in progress:** what is planned is in [docs/PLAN.md](docs/PLAN.md).

## Install

You need Windows and the game on Steam. The mod launcher from [HalfGripMods](https://github.com/4l3x4nd3r0/HalfGripMods) does
everything: it installs BepInEx and HalfGripTools, and adds this mod from its GitHub link.

1. Download `HalfGrip-Mods-Installer.exe` from the [HalfGripMods releases](https://github.com/4l3x4nd3r0/HalfGripMods/releases)
   (the newest release called "installer") and double-click it. If Windows says "Windows protected your PC", press **More info**,
   then **Run anyway**.
2. Close the game, then press **INSTALL ALL** (BepInEx, HalfGripTools and the official mods). To leave out the official mods,
   press **INSTALL** on just the BepInEx and HalfGripTools cards.
3. Press **+ ADD**, paste `https://github.com/htubdawg/HalfGripOpenWorld` and press **ADD**. Then press **INSTALL** on the Open
   World card.
4. Start the game from Steam.

To update, open the launcher again: Open World gets an **UPDATE** button when a new version is out (everyone in a Multiplayer room
needs the same version). To stop playing it, switch it off in the game's mod manager.

If something does not work, `BepInEx\LogOutput.log` in the game folder should have `Loaded Open World 0.43.4` and
`Open World map made from TokyoNeon`.

## Playing it

- **Solo:** set `TestMode = true` in `BepInEx\config\halfgrip.openworld.cfg` and start a run. Every race is then in the Open World.
  The Open World is never dealt on a normal run map, because a free-roam race has no finish line and would end the run.
- **Multiplayer:** with the [Multiplayer mod](https://github.com/4l3x4nd3r0/HalfGripMods), the host picks **OpenWorld** in the room's
  map list. Everyone needs this mod at the same version. The host ends the race from the pause menu. Use Multiplayer 1.1.0 or
  newer: it puts a player who respawns back on the leaderboard (older versions leave them off it, and the log warns).
- You start at Shoopz, the filling station on the road into Kingsbridge, the main town, nosed into a parking bay in front of the
  store (in a room, each player in a bay of their own). No start lights or grid marks: just drive off.
- **Reset** (hold R) puts the car back on its wheels, not back at the spawn: on the nearest road if there is one within about 75 m
  (in the right-hand lane, facing the way you were going); further out, on the nearest clear, flat, dry spot round the car, clear of
  trees and buildings (where it is, if that is clear), never to a road far off: deep in the woods it stays in the woods. On a road, a
  farm track, the circuit or the rally stage it stays where it is; in an event's race it is never moved onto another road. A car that
  ends up in a river, a lake or the sea is put back on dry land the same way.
- **Wrecked:** the drive goes on. After a few seconds the car is back at the start, repaired (in the first free bay at Shoopz, so
  players respawning together do not land on each other), or at the garage you made the respawn point (see [Garages](#garages)). In a Multiplayer room the room's respawn time counts, and an Open World
  race is always played with respawns (a Demolition is played as a race, and "out, watch" as respawn), since it has no finish.
- **No AI rivals**, solo or in a room: the room's AI RIVALS setting is ignored in the Open World.
- **Day and night.** The race starts at an hour of its own (mostly in the day) and the clock goes round: a whole day and night
  takes 40 minutes. The sky is painted in code: the sun's disc rises in the east and sets in the west, where its light comes from,
  the sky goes gold and red round it and the light with it, then the moon comes up opposite, the stars come out and turn about the
  pole, and the headlights go on. Clouds drift over with the storms' wind, more on a wet day, the whole sky under a storm. The
  colours of the light and a little haze in the sky are drawn from the game's weathers each race.
- **Weather.** Storms drift across the country with the wind: it rains in one place and not another, a shower can be seen coming
  (its dark cloud on the horizon with grey rain hanging under it, then overhead, the fog closing in before the rain) and driven out of, and above the snow line it snows. Roads stay wet for a
  while after a shower, darker and shinier, and grip a little less; they dry over about 10 minutes. Some days are dry, some wet.
  Everything comes from the room's seed and the race clock, so everyone in a room has the same sky and the same storms in the same
  places.
- **How far you see** is the weather's: far on a clear day (some days are hazier than others), less at night and under cloud, and
  only a few hundred metres in a downpour.

## Garages

A glowing cyan circle marks a garage on the forecourt of every filling station, in every workshop's yard, in the circuit's pit lane,
the rally service area and the hill climb paddock (20 in all); each shows as a cyan dot on MiniMap's map. Stop in a circle, shift
into neutral and let go of the shifter to open it:

- Every item the game offers by normal means (locked ones and the gun mods' too) can be fitted. Drag an item onto a slot or
  right-click it to fit it; drag it off its slot or right-click it again to take it off. In a Multiplayer room, the items the
  Multiplayer mod bans are not offered.
- **Repair** fills the health, **Refill** the ammo and nitro. Nothing can hurt the car while the garage is open.
- **Respawn here** makes the garage your respawn point: after a wreck the car comes back in its circle, facing out, instead of at
  the start (at the start after all if another car is standing in the circle). Press it again (**Respawn at start**) to go back to
  the start. The bottom right of the window says where a wreck goes. It lasts for that race only: every race starts at the start,
  and it is never saved. In an event a wreck still goes back to the last checkpoint.
- Close it with Close or Esc. Changes last for that race only: nothing is saved, and the next race starts with the loadout picked
  in the menu or the room. Mouse only.

## Events

Each course has a timed event: 3 laps of the circuit from pole, once round the rally stage, the hill climb from its foot to the
finish below the col, and the **highway**: one way along the trunk road, from just inside the west edge's tunnel to just short of the
east edge's, 10 km and 33 checkpoints. A glowing orange box beside each course marks where to sign on: in the circuit's pit lane past
the garages, in the rally service area and in the hill climb paddock, next to the garage's circle; for the highway, on the westbound
carriageway at the west end, between the start line and the tunnel (drive west along the trunk road to the end of the world and
stop in it; you are put on the grid on the eastbound side, facing east). "EVENT" floats over each box when you are near, and each
one has a chequered disc on the map.

- Drive into the box: a line shows the event, its length, laps, checkpoints and your best time, and what is on there
  ("RACE ON", or how many lobbies are waiting; "EVENT" over the box says the same).
- Stop in it, shift into neutral and let go of the shifter: the course's **panel** opens (the cursor is freed, as in a garage). It
  lists the course's lobbies (Host, entrants, weapon rules, state) with **Join**, and **Create** a lobby with its rules: **Guns**
  on or off, **Melee** on or off (the rules are enforced in a later version). Alone (no Multiplayer room) the button is **Start**:
  a lobby of one is a solo run, and it starts at once.
- Joining or creating moves the car just clear of the box to a waiting spot (one for every grid slot: 12 at the circuit and the highway, 8 at the rally stage and the hill climb), so the box is
  free for the next player; if every spot is taken (several lobbies waiting at once) the car stays where it is.
- **Open lobbies:** every lobby waiting in the room is listed on a panel at the top left of the screen (course, Host, entrants and
  grid), there while it waits and gone when its race starts or it closes; a course with a lobby waiting has its start box drawn
  white instead of orange. The panel's button, pressed with the hand, slides it into the left edge leaving a tab with the number of
  open lobbies; the tab brings it back (it stays minimised until the game is closed). It is hidden on the grid and in a race.
  Until a player has heard the room's host (a moment after their world is built) the panel's Join and Create wait ("Linking to
  the host...").
- While in a lobby a **strip** under the cockpit's board shows the course, the Host, the entrants, the rules and
  the state, with **Start** (the Host's) and **Leave**: point the hand at a button and grab, as with the cockpit's levers (the hand is drawn
  over the strip). The board
  lists the lobby's entrants.
- **One race per course at a time:** the first Start takes the course; another lobby's Start reads "Race on" until its results are
  done. Races on different courses run at the same time, and the rest of the room roams.
- On the Start every entrant's car is put on its own grid slot (in the order they joined: two abreast on the circuit and the highway,
  single file on the rally stage and the hill climb) and held there. Once every car is on the grid and its machine has finished
  building the ground round it (and the host's has too), each machine sets its clock to the host's (a second or two; the board reads
  `Grid 1/2` while it waits for the others), then the start lights over
  the line count down to the same moment for everybody (red, amber, both, green; 3, 2, 1, GO). Put it in gear and rev while you
  wait: it goes on the green. The events keep their own clock, real time, so a long frame on one machine (a teleport, tiles
  building, a refit) never holds that player on the grid after the others have gone. A machine that never answers holds the grid
  15 s at most.
- Your clock runs on your own game time from green, so a long frame on your machine stops it as it stops your car, and a slow motion
  (the Multiplayer mod shares one across the room from 1.1.0) slows it as it slows every car: someone pulling a slow-motion lever
  elsewhere does not add to anybody's time.
- The clock runs from your own green through the checkpoints: an orange gate across the road, lit only while you race (the next one
  and the one after; the finish line's is white). The board shows the time, your place among the entrants, the checkpoints passed and
  the time left (your best, alone); the lap counter beside it the lap (on the circuit) or the checkpoint. A missed gate is called
  out and the clock runs on, but that run sets no best time and ranks after the clean finishes.
- A wreck puts the car back just past the last gate passed (on the highway, on the eastbound carriageway), and the clock runs on.
  Driving more than about 150 m from the course for 10 seconds (or teleporting) puts you out of the race and out of the lobby:
  if you were its Host, the next player in takes it over; if nobody is left, it closes and the course is free.
- The race ends when everybody has finished or is out, 45 seconds after the first finisher, or at the course's time limit (circuit
  13:00, rally stage 7:30, hill climb 2:30, highway 15:30); those still running are out (DNF). The results stand on the board for 15
  seconds, then the course is free and the lobby waits again. The strip is hidden from the Start until then, so only the board
  is on the screen while you race.
- Your best time for each course is kept in `halfgrip.openworld.cfg` under `[Best times]` (never in the game's save); set one to 0
  to start again. A course a new version lays out differently starts with no best time.
- Out of a lobby the board is tucked into the right edge of the screen. Put the hand over the sliver that shows and it slides out
  with the list of cars in the race (in a Multiplayer room, the players).

## Settings

All settings only change your own game. Nothing that shapes the world is a setting, because every player in a room has to drive on
the same ground.

| Section | Key | Default | What it does |
|---|---|---|---|
| Map | `TestMode` | false | Every race you start is in the Open World. |
| Map | `RespawnSeconds` | 3 | Solo: seconds after a wreck before the car is back at the start or the respawn garage (1 to 30). |
| World | `TileRadius` | 5 | Tiles kept loaded around the car (5 is about 420 m; past them the far view). |
| World | `GrassReach` | 2 | Tiles round the car whose grass is drawn (0 turns grass off). |
| World | `TreeShadowReach` | 2 | Tiles round the car whose trees cast shadows (less costs less frame time in the woods). |
| World | `FarView` | true | Draws the whole world at low detail past the loaded tiles. Off, the fog ends where the tiles end. |
| World | `FarViewDistance` | 14000 | How far the low-detail world is drawn, in game units (4000 to 20000; the world is 32000 across). Less costs less frame time. |
| World | `FarSkyline` | true | Paints the land past `FarViewDistance` into the sky, so on a clear day you see across the whole world. |
| World | `Deer` | true | Draws the deer (the nearest 40 within about 150 m). Off, none are drawn, hit or shot; where they are does not change. |
| World | `DeerAmount` | 1 | How many deer groups: 1 is 160 groups (about 540 deer), 0 none, 2 about 215. Alone only (a room always uses 1); from the next race. |
| World | `ShiftDistance` | 1000 | Game units (about 300 m) from the scene's origin before the scene is moved back. |
| World | `Traffic` | true | Draws the traffic (moving cars to about 450 m, parked ones to about 230 m). Off, none are drawn; they are still simulated. |
| World | `TrafficPhysics` | 60 | At most how many moving traffic cars near you (within about 90 m) are real cars with physics; let go again past about 120 m. 0: none. More costs more frame time. |
| World | `TrafficLoose` | 6 | At most how many other traffic cars (parked, pulling in or out) turn real just before you hit them, instead of being walls. |
| Debug | `ChristmasPerformanceTest` | false | In a snowy race, wait parked for 20 seconds, then keep the car and camera still for a 90-second comparison of original surface materials, falling snow and decorations. Temporarily removes the frame limit for the middle phases, then restores it. Writes `Christmas comparison` results to the log and restores rendering automatically. Movement or pausing cancels it. Turn off and on to repeat. |
| Debug | `SantaFlyoverTest` | false | Repeat a low sleigh pass across the view in front of your car every 20 seconds, at any hour or season. Park on open ground and look ahead. Only visible to you. |
| Debug | `ShowCoords` | false | The overlay: the world position, origin and tiles; the sky; the deer; the traffic; and where the frame time goes (also logged every 10 s as `Frame timings`). The Follow traffic car key (F11) picks the nearest moving car and shows its day (again: the next nearest; Shift+F11: none). |
| Debug | `TrafficMap` | false | With `ShowCoords` on, every traffic car in the world on a map at the top right: moving green, queued red, those simulated in detail round you white, you a yellow cross. |
| Debug | `Teleport` | false | The Teleport key (F7) jumps the car to the next key place (the towns, the courses' starts, the villages...), Shift+F7 to the one before; the place's name shows at the top of the screen. |
| World | `Season` | Auto | Calendar for the next race. Auto uses the host’s start date in rooms. Off disables seasonal effects. ForceWinter selects winter climate and ForceDecorations enables the decoration window year-round. The window normally runs December 1 through January 6. In season, decorated firs stand beside the Shoopz store, in the parks, on the market squares and on suitable village church greens. High-street lamp posts carry wreaths with red bows, spiral ribbons and strings of warm-white bulbs. About 80% of houses, cottages and farmhouses have eaves lights and a front-door wreath. The firs and light strings glow from 17:00 to 07:00. Street lanterns glow at the same hours year-round. Winter brings a lower snow line and grey-brown deer coats. Snow lies on fields and home roofs, with five road-cover stages and lower grip on snowy roads. Pines show the game’s snow-dusted needles when snow is lying. One ploughed pile grows along an edge of each snowy parking lot. Snowmen at homes, at Shoopz and in parks break in a flurry and rebuild after you leave and return. Every December race starts with snow lying, and showers fall as snow. |
| Debug | `WeatherSkip` | false | The Weather skip key (F5) moves your own sky 5 minutes on (Shift: back); the Weather fast key (F2) runs it 10x. The traffic follows it forward. Only your view: in a room you are out of step until the next race. |
| Debug | `VerboseLog` | false | Logs every origin shift and tile timings. |

Every key can be rebound in the game's Settings > Controls.

## Names

Every name the world shows (towns, villages, the race courses) is in one list, `OpenWorld/src/Names.cs`. Change a name there (the
mod is compiled when the game starts, so editing the installed file is enough) and its signs, the labelled map, the teleport's list
and the log all follow: each sign's lettering is drawn from the list when the world is built, and its board is sized to fit. A name
never moves the land or the roads (the first village name simply goes to the best village site), though a longer name makes longer
boards, and a house beside one may move, so everyone in a Multiplayer room still needs the same files. Keep the number of names in
each list as it is (it decides how many villages there are). The lettering has A to Z, a to z, 0 to 9, space and `. , ' - & ( ) / :
! ?`; accented letters are drawn without their accents.

## Map API for other mods

`HalfGripOpenWorld.MapView` (`MapView.cs`) is a public API other mods rely on (the MiniMap mod reads it by reflection, by type and
member name). **Do not rename it or change its members' names or signatures.** All its members are static properties or methods:

| Member | |
|---|---|
| `bool Active` | True while an Open World race is loaded. |
| `double OriginX`, `double OriginZ` | World coordinates of the scene's 0,0: add them to a scene position for a world position. |
| `float TileSize` | 250. Tile (tx, tz) covers world x from `tx * TileSize` to `(tx + 1) * TileSize`, and z the same. |
| `int TilePixels` | 64, the side of a tile's map picture. |
| `bool TryGetTile(int tx, int tz, Color32[] into)` | Copies a loaded tile's map picture into `into` (`TilePixels` squared, rows from the south edge, x running east); false if the tile isn't loaded. Main thread only. |
| `int Version` | Goes up whenever a tile's map picture is added or removed. |

A tile's map picture is its land use with water and roads painted in, in the colours of `docs/world.png` (roads at least 2 pixels
wide), car parks and the circuit in greys, and each garage (or group of garages within 250 units) a cyan disc in a dark ring about
100 units across, over everything. It is made on a worker thread and kept only while the tile is loaded. Display only.

## Weather API for other mods

`HalfGripOpenWorld.WeatherView` (`WeatherView.cs`, since 0.24.0; asked for by the Slap Pack mod's windscreen) is the weather at the
player's car, read by reflection the same way as `MapView`. **Do not rename it or change its members' names or signatures**; if a
member's meaning ever changes, `ApiVersion` goes up. All static, all main thread, nothing worked out or allocated on a read:

| Member | |
|---|---|
| `int ApiVersion` | 1. |
| `bool Active` | True while an Open World race is loaded and its sky is running. False before the sky starts, on a scene change, after it stopped on an error, and outside the Open World; then every value reads 0. |
| `float Rain`, `float Snow` | What falls at the car, 0 to 1 each, with `Rain + Snow` at most 1. Ambient precipitation is eased, cut off below a minimum, and split by height around the day's snow line. `Snow` also includes brief flurries from struck pines. Both values are independent of the particles' graphics budget. |
| `Vector3 Wind` | The wind the storms drift on, in world units a second, the way the air moves: x east, z north, y 0. About 4 to 11 (a car is about 14 long), fixed for a race. The floating origin moves only positions, so it is the same in scene coordinates. |
| `float Cloud` | Cloud over the car, 0 to 1 (comes before a storm and stays after it). |
| `float SnowCover` | Lying snow at the car, 0 to 1, including in dry weather. |
| `float Wetness` | How wet the road is at the car, 0 to 1 (stays wet after a shower, then dries). |
| `float Hour` | Time of day, 0 to 24. |
| `bool TryGetLocalWeather(out float rain, out float snow, out Vector3 wind)` | `Rain`, `Snow` and `Wind` in one call; false and all 0 when not `Active`. Plain parameter types, so it can be bound to a delegate of the reader's own and polled each frame. |

## Checking a change

Compile against the game without starting it (Linux or macOS, or WSL; the game folder can be the HalfGripRefs repo's `game/`):

```
dotnet build <HalfGripTools>/HalfGripTools/HalfGripTools.csproj -c Release -p:GameDir=<game folder>
tools/check.sh <game folder> <HalfGripTools>/dist/BepInEx/plugins/HalfGripTools/HalfGripTools.dll
```

On Windows, HalfGripTools' own `tools\check-mods.ps1 -ModsPath <this repo> -Mod OpenWorld -GameDir <game folder>` does the same.

The headless checks (each exits 1 on a failure):

| Tool | Checks |
|---|---|
| `tools/preview` | The world generator; draws the map (`docs/world.png`, `docs/world-labels.png`). |
| `tools/meshcheck` | The world built against Unity's own types: roads, bridges, water, buildings, courses, signs, lights, rails, deer, the far view. Name checks after `--` to run only those. |
| `tools/jview` | Draws the road meshes round a point, junctions or dead ends, with faults marked (modes at the top of its `Program.cs`). |
| `tools/trafficsim` | The traffic: plans, the simulation over whole days, the game's path, physics cars, trucks, rooms. |
| `tools/eventsim`, `tools/deersim`, `tools/railsim` | The events, the deer and the broken guard rail in a room, on pretend machines over a pretend network. |
| `tools/stormview`, `tools/skyview`, `tools/farview` | The storms, the painted sky and the far view; each draws pictures to look at. |

```
dotnet run -c Release --project tools/preview -- world.ppm 1024
dotnet run -c Release --project tools/meshcheck -p:GameDir=<game folder>
dotnet run -c Release --project tools/trafficsim
```

The in-game test checklist is in [docs/TESTING.md](docs/TESTING.md); how the generator and the code work, in [docs/DESIGN.md](docs/DESIGN.md).
