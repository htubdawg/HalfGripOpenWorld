# Christmas and snow cover

The plan for the season, snow lying on the ground and the roads, and Christmas decorations in the towns, worked out with the owner
on 2026-12-01 for `gpt-christmas-branch`. The owner's decisions are also in `docs/PLAN.md`'s
standing decisions.

## Snow cover

0.41.0 adds settled snow on the ground and roofs, five road texture stages, accumulation from storm snowfall and faster clearing on main roads. The local grip and WeatherView.SnowCover follow snow at the car. Each race owns its seasonal far-view picture, shared by the horizon painter. December always has lying snow and showers fall as snow down to sea level. Other months use the rough climate odds below. The NOAA data endpoint returned HTTP 403 during implementation, so the climate calibration remains approximate.

## On the branch

The race calendar, seasonal snow line, winter deer coat, and decorated trees at Shoopz, in every park and in the market squares are implemented. The bulbs and stars glow from 17:00 until 07:00 on the sky clock. The picture below is a model preview rendered from the game mesh. In 0.42.0, high-street lamp posts stand year-round and carry a wreath with a red bow, spiral ribbon and warm-white lights during the decoration season. The street lanterns and Christmas bulbs glow from 17:00 to 07:00. About 80% of houses, cottages and farmhouses have eaves lights and a wreath on the front door in season.

0.43.0 adds firs on suitable village church greens, breakable snowmen and ploughed parking-lot piles. The village firs follow the decoration window. Pine snow and snowmen follow settled snow. Pile heights follow the local parking surface's snow cover.

When snow is lying, the four Forest pines draw from a second atlas that uses the game's own snow-dusted needle tile.
The green and snowy tiles share the same alpha mask. The original UVs, trunk materials, wind shader and instancing carry over.
A custom `OpenWorld/textures/winter-pines/<original texture name>.winter.png` can override the stock winter atlas if it uses the original dimensions and UV layout.
Car impacts over 10 mph shake snow off the struck pine and leave its needles winter-tinted. Nearby players in a room see the same
tree change and the falling flurry. Cars close to the flurry get a short pulse of snowfall through `WeatherView` for Slap Pack's wipers.
A tree gets its snow back when its tile streams back in.

![Christmas fir by day and at night](christmas-fir.png)

## The owner's decisions

- The season comes from the **real calendar**, with **central PA** (State College area) as the climate.
- **A white Christmas for sure**: December always has snow lying.
- **Hook into the existing weather, no bloat**: the season and the snow live in `Storms` and go through `Sky`'s existing paths, not a
  system beside them.
- **A config override that works in any case**, in a room too. Machines may then differ in what they draw and their own grip, and the
  Christmas trees' colliders; the owner calls that a non-issue.
- **Roads covered by degree** with how much snow is falling, not just darkened.
- **Street lamps on the high streets only**, a permanent feature, dressed in season.
- **A Christmas tree in each park**; in villages too where space can be found.
- Lights along the eaves and wreaths on the doors of about 80% of homes, and a lit tree at Shoopz.

## The season

- **The date.** In a room the host's date at the race's start is sent with the race (as the room seed and the events' clock travel),
  so a month's end across time zones doesn't split the room. Alone, this machine's clock.
- **Config `Season`**: Auto (the date) / Off / Force winter / Force decorations; honoured everywhere, room or not. Nothing in the
  world's layout, the traffic's lockstep simulation or the deer's rooms reads it.
- From the date:
  - **Decorations window**: December 1 through January 6, inclusive.
  - **Winter climate**: the snow line, the chance and depth of snow lying, storms more often snow.
- **Central PA, roughly** (check against NOAA normals for State College when building): snow lying on November's odd day; December always snowy by the owner’s decision; January the most; February close behind; March now and then; none April to October. **All December always white.**

## Into the existing weather

- **`Storms`** (built once a race from the room seed, `new Storms(Weather.Seed)` in `Sky`) takes the date too. From it:
  - **`SnowLine` from the season**, replacing today's draw of 330 to 480 from sea level. Today it can snow on the high ground in July;
    summer puts it out of reach, winter down to the valleys.
  - **`SnowCover`**: the depth lying on the ground this race, from the month's odds and the seed (December always).
  - **Snow on the roads at a point and time**, worked out the way `Wetness` looks back over a spot's rain: building with the storms'
    snowfall where they pass (a heavy fall covers fast, a light one dusts), cleared at a rate by road class (the trunk and main roads
    ploughed and salted, fast; streets slower; lanes, farm tracks and drives hardly), starting from `SnowCover` (a white Christmas starts
    with snowy lanes and a ploughed trunk). One number: how covered the road is there.
  - Storms are snow more often in winter (the snow line low), so falling snow and wetness are the same cells as now.
  - Same rules as the rest of `Storms`: `Rng`, `DetMath`, no C library maths, from the seed, the date and the race clock.
- **`Sky`**: its grip term for snow lying (`live.gripExponent`/`gripMultiplier`, now `wet * (... + ... * snowShare)`) reads the road's
  cover at the car instead, so the grip is what's drawn: a white lane grips like one, a ploughed trunk with bare ruts almost normally.
  The wet-road darkening stays for melting and bare wet roads.
- **`Deer.cs`** already guesses winter as `new Storms(seed).SnowLine < 390`: it reads the real season instead, one rule everywhere.
- **`WeatherView`** (Slap Pack's public API) gains `SnowCover` (the road's cover at the car, 0 to 1).
  The public contract remains version 1 because existing public members retain their meaning and signatures. The original
  Christmas implementation advertised version 2 and caused Slap Pack to reject the publisher and use vanilla precipitation.
  Version 0.41.3 restores compatibility and passes Slap Pack's delegate-binding and allocation checks.

## Drawing snow

**Limits**: no shader can be compiled at run time (as `Sky.cs` says of the painted sky), and each road class has one material for the
whole map (`RoadMesh.Materials`). So no smooth blend on the graphics card; the pixel-art textures are made in code instead.

- **Roads in five stages per road class** (trunk, main, minor, street, lane; sidewalks, verges, tracks and drives too):
  1. bare (wet-dark when melting)
  2. a dusting: snow in the joints, the edges and the gutters, the lines showing
  3. covered between two dark tyre tracks per lane, the lines half gone
  4. mostly white, the ruts faint, the lines gone
  5. fully covered
- **Each tile's roads take the stage for the snow at that tile** (a material per snowy tile and class, with a margin between stages so
  they don't flicker). Storms are kilometres across, so tile to tile changes gradually and driving into a storm the snow deepens.
- **Cost**: a texture swap only when a stage changes, nothing a frame; a few small textures; no more draw calls.
- **Ground**: snow blended in where `LandUse` gives each tile's picture its colour (fields white with stubble rows showing, the woods'
  floor patchier, steep banks through). `FarGrid`'s picture and the land painted into the sky (`Skyline`) read the same colour, so one
  change covers the near ground, the far view and the horizon. Set once a race from `SnowCover`.
- **Roofs** white, **pines** tinted white on their upward faces, **grass tufts** not scattered with snow lying: in the per-race material
  and colour setup `Buildings` and `Foliage` already do.
- **Later, not first**: frozen ponds; the traffic slower in snow (it touches the lockstep simulation and its checks).

## Snowmen and ploughed snow

- **Snowmen** appear when snow is lying. About one in five homes has one, each park has one to three on its lawns, and one stands beside the Shoopz store. They scatter snow chunks when hit by the local player. A broken snowman respawns when the player travels more than 160 game units away and comes back within 90 units.
- **Parking-lot snow piles** sit behind row ends in public car parks and along unused edges at Shoopz, shops and retail. Three heights follow the existing street-cover sample. The pile footprints leave the bays, aisles and entrances usable.

### Parking and snowman playtest follow-ups

- **Snowman collisions.** Match the snow flurry from a car hitting a snow-covered pine when a snowman breaks. At least one placed snowman had no collision and could not be broken. Check placements at homes, in parks and at Shoopz for working collisions and breakage.
- **Ploughed snow piles.** Replace the three small piles in a parking lot with one large pile, about 2.5 times a car's height and 2.5 times its length. Keep bays, drive aisles and entrances clear.
- **Parking-lot tyre marks.** Vary the routes and spacing of the tracks and add occasional diagonal cuts across the lot to reflect drivers taking shortcuts.
- **Shoopz road access.** Give the parking lot a proper entrance and exit connecting it to the road. The lot currently sits directly against the gravel shoulder.

## Decorations

- **Light strings everywhere share one emissive material**, on at night by the hour `Sky` already has (maybe a twinkle by swapping
  materials). No real lights but a few nearest the car, as the headlights do.
- **Christmas trees**: laid out in `Parks.Furnish` beside the benches, on an open lawn clear of paths, ponds and benches; a pine about 10
  to 12 m (35 to 40 units), baubles, a star, lights at night; a collider. The main town's market place gets the biggest. **Villages**
  where an open patch passes the footprint test (a church green, the market place); none forced. **Shoopz** gets one by the store.
- **Street lamps** (year round): placed with the high streets' shops in `Buildings`, on the sidewalk by the kerb, clear of drives, signs,
  the traffic lights' poles and lots' fronts; lamp heads glowing at night.
- **On each lamp in season**: a wreath with a red bow at the top, a red ribbon spiralled down the pole, a string of small lights wound
  round it.
- **Houses**: a stable selection of about 80% of houses, cottages and farmhouses gets warm-white eaves lights and a front-door wreath with a red bow. The building generator places the trim on the actual eave edges and door bays. Each streamed tile batches the trim in one visual mesh.
- The lamps' and decorations' geometry is built apart from the scene objects that draw it.

## Checks

- `stormview`: the snow line by month, `SnowCover`'s odds (every December seed white), snow on the roads building under storms and
  clearing by road class.
- `farview`: the horizon white when the tiles are.
- `jview`: the five road stages side by side.
- `meshcheck`: trees on the ground clear of paths, ponds and benches; lamps on the sidewalk clear of drives, signs, poles and lots' fronts;
  eaves lights on the walls.
- In game: an item in `docs/TESTING.md` for each step.

## Order

1. The season and the date (the host's sent with the race; the config override).
2. The snow line from the season (and the deer's winter).
3. Snow on the roads and the ground (the stages, the ground's colour, the far view, the grip, `WeatherView`).
4. The parks' trees (villages, Shoopz).
5. The high streets' lamps.
6. Their decorations, the houses' lights and wreaths.

Each a release of its own with its checks.

## Performance pass

Keep the Christmas update's appearance and gameplay while reducing the work needed to produce them. Work on
`gpt-christmas-branch`. The implementation review used `fff4d5a` (0.43.4). Keep the player's frame-limit setting and the
existing traffic behavior.

1. **Snow textures and material updates.** Start with [`Streamer.SnowMaterial`](../OpenWorld/src/Streamer.cs#L70) and
   [`RoadMesh.SnowTexture`](../OpenWorld/src/RoadMesh.cs#L1700). A shared stage still does a source pixel read, a CPU pixel loop,
   and a texture upload on first use. Read each source once on the main thread and run the existing `SnowPixel` calculation on
   workers. Queue a bounded set of likely stages for main-thread upload ahead of use, with priority for tiles about to come into
   view. Preserve texture sampling, mipmaps and all 24 snow stages, including tyre ruts, road markings and visible kerbs. Track
   the applied stage per surface and skip repeated material lookups. Keep the original-material diagnostic and restore the
   current snow stage when it ends.
2. **Road accumulation.** In [`Storms.CoverAt`](../OpenWorld/src/Storms.cs#L169), reuse the rainfall samples at fixed tile
   positions for full 45-second intervals. Bound the cache to the race, active tiles, and the current 900-second window. Recompute
   clipped intervals at both ends and apply the existing age weights in the same order. A cache miss, a clock skip, and a late
   join should yield the same cover as the direct calculation. Keep the exact-position query for grip and `WeatherView`.
3. **Firs and other trim.** [`TownDecorations.BuildTrees`](../OpenWorld/src/WorldScene.cs#L661) shares the fir mesh but uses a
   submesh per colour. Use a point-sampled palette for the opaque colours and one emissive submesh for the bulbs and star.
   Preserve the silhouette, colours, glow, shadows and trunk collider. Houses and lamp trim already batch into two materials
   per tile. If building that geometry costs enough to matter, reuse bulb and wreath templates with the same eave and door
   transforms. Keep the deterministic selection of homes and the 17:00–07:00 glow.
4. **Ploughed piles and snowmen.** [`TileSnow.ShowPiles`](../OpenWorld/src/Streamer.cs#L1937) rewrites mesh vertices, recalculates
   normals and bounds, and reassigns the collider when a pile changes stage. Prepare the three shapes on the tile worker and
   swap matching render and collision meshes. Reuse prepared collision meshes for nearby lots where repeated transitions
   justify the memory and setup cost. Preserve the stage thresholds, footprints and driveable shape. Pool the snowman chunk
   emitters and keep the same impact trigger, burst and local respawn rules.
5. **Santa's flyover.** In [`SleighHarness`](../OpenWorld/src/SleighHarness.cs), build the fixed nosebands, collars and rings once
   and attach them to the same bones. Batch the fixed pieces where practical. Update the flexible reins and traces with fixed
   topology and conservative mesh bounds. In [`SantaFlyover.DrawEffects`](../OpenWorld/src/SantaFlyover.cs#L285), cache spark
   birth positions in world coordinates at the existing 16 Hz cadence. Refill the trail on first visibility or a clock jump
   and convert to the current origin when drawing. Keep the five animated deer, moving reins, spark spacing and fade, bells,
   and shared flight timing.
6. **Snowfall and existing seasonal assets.** In [`Sky.Fall`](../OpenWorld/src/Sky.cs#L1073), skip repeated emission writes
   only when the effective rate after the game's graphics budget is unchanged. Let
   [`TreeSnowfall`](../OpenWorld/src/TreeSnowfall.cs) skip the proximity calculation when no flurries are active. Preserve
   particle appearance and the precipitation reported to other mods. Keep the existing shared winter pine atlas and instancing,
   season-driven deer coats, and worker-built distant winter textures unless a measured cost warrants further work.

Start with steps 1 and 2, then check the fir batching, piles, and flyover in that order. The expected gains are hypotheses.
For each change, compare against the pre-pass build in the same scene. Check winter tile streaming for frame spikes, firs and
snowfall for render cost, and the flyover for per-frame mesh work. Use the existing checks in [`TESTING.md`](TESTING.md), including
the dry and snowy drive, season changes, origin shifts, and room late joins. Keep the existing 144 FPS Christmas driving target
and report frame time separately from presentation wait.
