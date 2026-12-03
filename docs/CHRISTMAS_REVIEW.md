# Christmas branch review

A review of `gpt-christmas-branch` (deaca22, 0.43.6) against main (008ce30)

Checks I ran: deersim passed (1582 checks), stormview passed, meshcheck passed ("all checks pass").
Not run: tools/check.sh (no HalfGripTools.dll here) and trafficsim. TrafficParking changed, so run trafficsim before the PR.

## Must fix

1. README is out of step with mod.json. mod.json says 0.43.6, but README still says "Version **0.43.4**" and
   "Loaded Open World 0.43.4". release.yml fails when they differ. Update both README lines.


2. Run trafficsim (all phases, plus TRAFFICSIM_STATE=only and TRAFFICSIM_ROOM=only). TrafficParking.NearBridge
   changes the home kerb spaces, which feed the lockstep traffic and every household's parking. The
   TruckBody and TruckRig changes also need the full TruckDay run, not just the new unit checks.

## Should fix (correctness)

3. DeerRoom (hardening, low risk): in the Msg.Kill handler, the `known` early return comes before
   `myKills.Remove(key)`. With in-order delivery I couldn't build a sequence that leaves a claim stuck,
   because the first copy of the host's answer always clears it. But if one ever stays (a dropped message, a
   future rule change), that deer shows this machine's pose for good, Claim refuses every later hit on it,
   and Pending never reaches zero.
   Fix: clear myKills[key] whenever any host Kill for that key arrives, before the early return. Add a deersim
   case: the host's answer to a rejected claim arrives after the broadcast of the same kill.

4. Street lamps (with colliders) and Christmas firs are built for the whole map, not streamed.
   TownDecorations.BuildLamps makes a GameObject and renderer for every lamp tile in the world, plus a
   CapsuleCollider for every lamp post. BuildTrees makes every fir with a collider. All of these sit under
   the world root, so every origin shift moves every one of these static colliders. That is the pattern
   0.21.1 removed for trunks (see the comment above Streamer.Trunks). They are also never culled by tile
   radius.
   Fix: attach lamp and fir renderers and colliders to the streamed tile they fall in (Streamer.Make already
   has the per-tile hook), or at least enable colliders only within TrunkReach of the car.

5. Ice uses the visible water mesh as a MeshCollider (Streamer.FreezeWater). Check that the "underwater"
   and fell-under-ground logic, the deer leg and water tests, and Manoeuvre's water test don't treat a car
   on the ice as in the water. Also, nothing removes the collider or ice if the season turns out not frozen
   after a guest's early freeze. Today that can't happen, because pendingIce waits for the date, but keep it
   that way.

6. The Rivers.Water(inland) flag is `level > SeaLevel` from SurfaceAt. Confirm SurfaceAt only covers lakes
   (not river channels above sea level), or rivers will report inland, which matters to anything that
   freezes or grips by it.

7. Tree and prop indices sent over the network can point at different objects on different machines.
   `TreeSnowRoom` and `PropBreakRoom` address a pine or prop by `(tile, index)`. In `Streamer.Compute`,
   `Reserve` adds footprints for village firs and snowmen based on two flags.

   - `buildTrim = HouseDecorationSeason != false`
   - `buildSnowmen = !snow.HasValue || snow > Snowmen.Cover`

   The flags depend on the local Season config and whether the host's date arrived before the tile was built.
   A guest building a tile before the date arrives sees null and reserves all the sites. `Foliage.Scatter`
   excludes pines at the reserved footprints, so pine indices and trunk collider placement can differ.
   A strike can then shed snow from the wrong tree on another machine.

   Make the pine set independent of season state. One option is to always reserve the fixed fir and snowman
   sites. A tree's world position or a stable hash can also identify strikes, with a separate check that trunk
   collider placement agrees. Verify that `Buildings.Props` keeps the same ordered list with each flag enabled
   and disabled. Compare tile builds with different local Season settings and before and after the host date
   arrives, and check that tree strikes and prop breaks still reach the same objects.

## Performance

8. Snow material misses still run synchronously on the main thread. TileSnow.Settle and Show call
   Streamer.SnowMaterial, which on a miss does RoadMesh.SnowPixels over the whole texture, then SnowTexture
   with Apply(mipmaps), all on the main thread. On the first snowy tiles of a race there can be dozens of
   (material, stage, kind, surface) keys: road classes, verges, sidewalks, tracks, parking, every roof slot.
   That is the likely streaming spike.
   Ideas:
   - At race start, once SettledSnow is known, prepare the settled stage for every registered source on
     workers before the first BuildAround.
   - Raise SnowPreparations above 12 when the queue holds only settled (non-dynamic) stages.
   - Have Make fall back to the source or nearest prepared stage, and swap in the exact one when it's
     uploaded, instead of computing inline.
   - Don't generate mips on the CPU per stage. Use mipChain false where the source was point-filtered, or
     `Graphics.CopyTexture` from a worker-filled mip chain.

9. Breakable mailboxes and benches: each prop is its own Mesh (Part builds a new Mesh per prop from
   prop.Done()), its own non-convex MeshCollider, and casts shadows. Before, they were merged into the tile's
   building mesh. That adds a draw call, a shadow draw and a mesh per prop.
   Fix: build one shared mailbox mesh and one shared bench mesh, place them by transform, use
   Box/CapsuleColliders, and turn shadows off past the usual shadow reach.

10. Christmas fir: 5 submeshes and 5 materials per tree, so 5 draw calls each (plus shadow passes). This is
    already plan step 3: use one point-sampled palette material for the opaque parts and one emissive submesh
    for the bulbs and star.

11. Streamer.UpdateTiles: while snow is set and `done` isn't empty, it does `done.ToArray()` plus Array.Sort
    with a lambda every frame (allocation and GC). Keep a reusable list, sort only when the queue changes,
    and skip entries that already have SnowPreparedFrame >= 0 before sorting.

12. Parking piles: TileSnow.ShowPiles rewrites vertices, RecalculateNormals, RecalculateBounds and re-cooks
    the MeshCollider on the main thread at each stage change (plan step 4). Prepare the three stage meshes on
    the tile worker and swap sharedMesh. Re-cook the collider only for piles within reach of the car.

13. Part(): `materials[Buildings.Stone].shader.name` allocates a string for every building part. Cache
    whether the shader is URP Lit once. BuildingShadows duplicates the buildings' vertices and normals in a
    second mesh (memory). OK if measured, but drop the normals (shadow casters don't need them) and share the
    index buffer where you can.

14. Storms.cells (ConcurrentDictionary) keeps every time slot ever asked for the race's lifetime, and the
    sky, forecast and debug skip query many. Prune slots older than the longest cell lifetime behind the
    earliest time still asked for (wetness and cover look back at most 900 s), or cap it.

15. Santa: DrawEffects rebuilds the whole spark trail every frame (~26 FlightPose calls plus SetParticles),
    and SleighHarness rebuilds the nosebands, collars and rings every frame though they're fixed to bones.
    This is plan step 5: build the fixed pieces once as children of their bones, and keep only the reins and
    traces dynamic. Low priority (night only, one rig).

16. Minor: Snowman objects are each a GameObject with a CapsuleCollider and renderer per instance (~1 in 5
    homes). That's acceptable, but they could share the PineTrunks pattern (one object per tile, indexed
    colliders) to cut GameObject count. TreeSnowfall.At can return early when no flurry is younger than
    Duration (plan step 6).

## Checked and OK
- Storms.TileSnowSamples ring cache: indices map to distinct slots within the 900 s window, and backward
  clock moves are safe.
- TruckBody: anti-roll sign and clamps, point-velocity damping, WheelGround ignoring rigidbodies, and the
  `jump && n < 16` handoff. WayAhead stops at the jump, so n counts the points before it.
- RaceSeason date request and reply (host only, matched by seed), WeatherView stays ApiVersion 1 with
  SnowCover added.
- NearBridge's index range (Locate caps i at n-2).
- Deterministic generator files (WorldGen, Network.SnowRoad, Rivers, Plots, Town) use only allowed maths.
