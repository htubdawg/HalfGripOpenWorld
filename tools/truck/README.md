# Tractor trailer model

A day-cab tractor (set-forward front axle, tandem drive axles, roof fairing and cab extenders, fuel tanks, west coast mirrors) and a
53-foot dry van (landing gear, sliding tandem, rear impact guard, swing doors), box-modelled low poly in Python and painted as pixel-art
skins on one atlas layout, point filtered like the world's own textures. Four liveries, each a parody as Shoopz is (`LIVERIES` in
`truck.py`, the game's order in `TruckMesh.Liveries`): **WARP Trucking** ("SHIP THE WARP WAY!", `truck.png`), **Shoopz** (the station's red,
the trailer an artist's mural with the banner, a crew member and a recruitment line on the doors, `truck_shoopz.png`), **Flowers By
Irene** (black, white lettering and flowers, `truck_fbi.png`) and **New Dominion Freight Line** (white over green, the ND badge, the
divisions' band, `truck_ndfl.png`). Every livery paints the same skins at the same places, so the one mesh wears any atlas; a livery is a
dict of paint and painters (door, fairing, van side, rear doors).

Needs Python 3 with numpy and Pillow. A build takes under a second, the previews a few.

```bash
python3 truck.py                                    # writes truck.json and OpenWorld/textures/truck*.png (an atlas per livery)
python3 export_cs.py                                # writes OpenWorld/src/TruckModel.cs from truck.json
python3 render.py preview.png                       # three quarter, side, front, rear
python3 render.py out.png cab,turn,right,top,rear   # any of the views in render.py's VIEWS
TRUCK_LIVERY=truck_shoopz.png python3 render.py out.png   # another livery
```

- `kit.py`: the generic parts. A mesh builder (every face its own vertices and flat normal; cylinders smooth round), primitives (boxes,
  side profiles lofted across x with chamfered edges, cylinders), the atlas (skins with a physical size and pixels a metre, packed on
  shelves, each padded with its own edge pixels so mipmaps keep to it), the game's pixel font read from `OpenWorld/src/Lettering.cs`,
  and a small software renderer for the previews (nearest texel, as point filtering draws it).
- `truck.py`: the dimensions (real ones in metres: 102 inches wide, 13 ft 6 in high, a 4.6 m wheelbase to the tandem's middle, 11R22.5
  tyres, the kingpin 36 inches back from the van's front), the skins and how each is painted, and the three meshes.
- `export_cs.py`: `TruckModel.cs`, a plain copy of `truck.json` (the mod ships only source); `TruckMesh` in the game turns it into
  Unity's frame (x mirrored, winding reversed) and game units (3.3 a metre).

Model frame as the deer's: metres, Y up, facing +Z, the left (the driver's side) = +X. Three meshes: the tractor (origin on the ground
under its drive tandem's middle, what it turns about), the trailer (origin on the ground under its kingpin; coupled it sits at the
tractor's `KINGPIN`) and one wheel (a tyre and white steel disc wheel, axle along X, centred), placed at each of `TRACTOR_WHEELS` (the
front two steer) and `TRAILER_WHEELS`, so they can turn, steer and bounce on their own. Tractor 784 triangles, trailer 282, a wheel 60
(18 wheels: about 2,150 triangles for the whole rig).

`preview.png` and `preview_detail.png` are the current build (WARP); `liveries.png` all four, three quarter and rear.
