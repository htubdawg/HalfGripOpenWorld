# Santa flyover assets

The branch's [flyover handoff](../../docs/HANDOFF.md#santas-nighttime-flyover-on-gpt-christmas-branch) covers the route, race clock and in-game checks.

- `sleigh.glb` is the reviewed sleigh, with embedded point-filtered paint textures, aged brass runners, seat, gifts, lanterns and two rein hooks. The seat is empty. The GLB is the source asset. Run `python3 tools/santa/export_sleigh.py` from the repository root to regenerate the runtime mesh and copy the effects into `OpenWorld/santa`. The export keeps both point-filtered textures and both named rein attachment points.
- `runner-spark.png` and `nose-halo.png` are white alpha sprites. Tint them in the game and use additive blending with depth testing.
- `sleigh-bells.wav` is a seven-second, 24 kHz mono PCM loop made from two recordings of shaken sleigh bells. Spatialize it from the sleigh, and tune volume and range against engines and snowfall. Source recordings `sleighbell1_shake1.wav` and `sleighbell2_shake1.wav` are from the [Versilian Community Sample Library](https://github.com/sgossner/VCSL/tree/c1ea7bcc3c7309650ab0da9d15c9cd1fbc4a4c7e/Idiophones/Struck%20Idiophones/Sleigh%20Bells) under [CC0](https://creativecommons.org/publicdomain/zero/1.0/).

## Formation and animation

The preview used metres, Y up, +Z forward, with the sleigh model's origin at runner height. These are the preview's right-handed coordinates. Convert to Unity using the same X reflection and scale of 3.3 units per metre as `DeerMesh`. If an importer has already changed handedness, check its result before applying a reflection. Sizes and offsets below are before conversion.

| Deer | X relative to sleigh | Y relative to sleigh | Z relative to sleigh | Gallop phase (rad) | Scale |
| --- | ---: | ---: | ---: | ---: | ---: |
| Rear pair | -0.80 | 0.02 | 3.25 | 0.32 | 1.06 |
| Rear pair | 0.80 | 0.03 | 3.34 | 2.71 | 1.06 |
| Front pair | -0.81 | 0.14 | 5.80 | 4.58 | 1.06 |
| Front pair | 0.81 | 0.19 | 5.90 | 1.33 | 1.06 |
| Lead | 0 | 0.35 | 8.51 | 3.82 | 1.12 |

Reuse the painted winter buck setup in [Deer.cs](../../OpenWorld/src/Deer.cs) and the existing `deer.png` and `antlers.png` textures. Its 26-bone skeleton, bind poses and shared buck mesh are already available through `DeerMesh`. Use the painted coat's winter tint `(0.84, 0.88, 0.93)`. Call `DeerMesh.Get(bool painted)` for the coat UV mode before `DeerMesh.Buck(bool paintedAntlers)` for the two-submesh mesh. Keep the flyover animals outside the wildlife herd simulation.

Slerp each bone between `DeerMesh.Pose("gather")` and `DeerMesh.Pose("extend")` using `0.5 - 0.5*cos(phase)`. The preview used 1.74 strides per second, the offsets above, and an upward hips bob of `0.115 * max(0, sin(phase - 0.6))` metres. Derive age and phase from flight time on the shared race clock.

## Reins and effects

- Run two animated driving reins from the sleigh's `Rein hook eye` nodes (centres at `(±0.37, 1.56, 1.40)` in sleigh space) to the two lead bit rings. Starting from each hook, the preview's intermediate control points in sleigh space were `(±0.39, 1.63, 1.60)`, `(±0.46, 1.51, 1.98)`, `(±0.52, 1.00, 2.96)`, `(±0.44, 0.96, 4.85)`, and `(±0.40, 1.09, 6.68)`. Keep the arch over the dash. Use roughly 0.021 m radius and a small wave that goes to zero at each end. Split off to the two rear and two front bridles. Brown traces run forward from the sleigh to the rear pair's collars, then from each pair's harness to the deer ahead. Recompute endpoints after posing each frame.
- The bit-ring centres are `(±0.077, -0.021, 0.178)` in head-bone space, and the collar trace-ring centres are `(±0.162, -0.087, 0.02)` in chest-bone space. The head and chest are bones 5 and 2 respectively. These local offsets follow each deer and receive its scale.
- The lead nose sits at `(0, -0.031, 0.265)` in head-bone space, with ellipsoid radii `(0.045, 0.034, 0.032)` m. Give it a red emissive core and a soft, steady red halo. The preview used two billboards of 0.70 and 0.24 m diameter about 0.05 m ahead of the nose.
- Emit warm-white sparkles from the rear of both runners, around `(±0.76, 0.18, -1.63)` in sleigh space. Keep emitted particles in world space so they form a trail. The preview used a 1.6 s lifetime, downward drift of about 0.53 m over that lifetime and alpha proportional to `(1 - normalizedAge)^1.45`. Raise the emission or brightness slightly during banks and climbs.
- Audible order at Shoopz should be approaching bells, the lead's nose, the team and sleigh, then the fading runner trail. Check snowfall and multiplayer timing as described in the handoff.
