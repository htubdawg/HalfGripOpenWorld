"""Renders the truck as the game would draw it (the atlas nearest-texel, as point filtering does), from truck.json and the atlas.

[TRUCK_LIVERY=truck_fbi.png] python3 render.py out.png [views]     views: a comma list of three_quarter, side, front, rear, top, right, turn (default: all of the
                                      first four in a grid)"""
import json, math, os, sys
import numpy as np
from PIL import Image
import kit

D = json.load(open(os.path.join(kit.HERE, 'truck.json')))
# The livery's atlas: TRUCK_LIVERY=truck_shoopz.png (any of OpenWorld/textures' truck*.png) to draw another.
TEX = np.array(Image.open(os.path.join(kit.REPO, 'OpenWorld', 'textures', os.environ.get('TRUCK_LIVERY', 'truck.png'))).convert('RGB'))


def arr(m):
	return (np.array(m['pos']).reshape(-1, 3), np.array(m['nrm']).reshape(-1, 3), np.array(m['uv']).reshape(-1, 2), np.array(m['idx']))


def place(m, yaw=0.0, at=(0, 0, 0), spin=0.0):
	"""Turned about Y by yaw (radians, +Z toward +X), spun about its own X by spin, then moved."""
	P, N, UV, T = m
	cs, sn = math.cos(spin), math.sin(spin)
	Rx = np.array([[1, 0, 0], [0, cs, -sn], [0, sn, cs]])
	c, s = math.cos(yaw), math.sin(yaw)
	Ry = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
	R = Ry @ Rx
	return (P @ R.T + np.asarray(at, float), N @ R.T, UV, T)


def truck(hitch=0.0, steer=0.0):
	"""The tractor at the origin facing +Z, the trailer on its kingpin turned by hitch (radians), the front wheels by steer."""
	items = []
	wheel = arr(D['wheel'])
	tractor = arr(D['tractor'])
	items.append(tractor)
	r = D['tyre_r']
	for (x, z, steers) in D['tractor_wheels']:
		items.append(place(wheel, steer if steers else 0.0, (x, r, z)))
	kp = np.array(D['kingpin'])
	trailer = arr(D['trailer'])
	items.append(place(trailer, hitch, (kp[0], 0, kp[2])))
	c, s = math.cos(hitch), math.sin(hitch)
	for (x, z, _) in D['trailer_wheels']:
		px, pz = x * c + z * s, -x * s + z * c
		items.append(place(wheel, hitch, (kp[0] + px, r, kp[2] + pz)))
	return items


VIEWS = {
	'three_quarter': dict(eye=(13, 5.5, 15), target=(0, 1.8, -3), fov=40),
	'side': dict(eye=(34, 2.6, -5), target=(0, 2.0, -5), fov=38),
	'front': dict(eye=(6.5, 2.4, 14), target=(0, 1.7, 3), fov=34),
	'rear': dict(eye=(-8, 4.0, -26), target=(0, 1.9, -12), fov=40),
	'right': dict(eye=(-14, 4.5, 12), target=(0, 1.8, -3), fov=40),
	'top': dict(eye=(16, 30, -2), target=(0, 0, -5), fov=40),
	'turn': dict(eye=(16, 9, 12), target=(0, 1.5, -5), fov=42, hitch=0.5, steer=0.35),
	'cab': dict(eye=(5.2, 3.0, 9.5), target=(0, 1.9, 2.8), fov=34),
}


def view(name, w=900, h=520):
	v = VIEWS[name]
	cam = kit.Camera(v['eye'], v['target'], v['fov'], w, h)
	return kit.render(truck(v.get('hitch', 0.0), v.get('steer', 0.0)), TEX, cam)


if __name__ == '__main__':
	out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(kit.HERE, 'preview.png')
	names = sys.argv[2].split(',') if len(sys.argv) > 2 else ['three_quarter', 'side', 'front', 'rear']
	imgs = [view(n) for n in names]
	cols = 2 if len(imgs) > 1 else 1
	rows = (len(imgs) + cols - 1) // cols
	h, w = imgs[0].shape[:2]
	sheet = np.zeros((rows * h, cols * w, 3), np.uint8)
	for i, im in enumerate(imgs):
		r, c = divmod(i, cols)
		sheet[r * h:(r + 1) * h, c * w:(c + 1) * w] = im
	kit.save(sheet, out)
	print(out)
