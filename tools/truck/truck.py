"""The tractor trailer: a day-cab tractor (set-forward front axle, tandem drive axles, roof fairing) and a 53-foot dry van, box-modelled
low poly and painted as pixel-art skins on one atlas, the way the world's own textures are (point filtered, a texel about 2.5 to 5 cm).

python3 truck.py      writes truck.json (the meshes, the wheels' places) and OpenWorld/textures/truck.png (the atlas)

Model frame as the deer's: metres, Y up, facing +Z, the vehicle's left (the driver's side) = +X. The tractor's origin is on the ground
under the middle of its drive tandem (where it turns about); the trailer's on the ground under its kingpin. Coupled, the trailer's
origin sits at the tractor's KINGPIN. The wheels are one mesh (a tyre and its rim, its axle along X, centred on its origin) placed at
each of TRACTOR_WHEELS and TRAILER_WHEELS, so they can turn and steer.

Four liveries, each a parody as Shoopz is (LIVERIES): WARP Trucking, Shoopz's own trucks, Flowers By Irene and New Dominion Freight
Line. Every livery paints the same skins at the same places, so one mesh (one set of UVs) wears any of their atlases."""
import json, math, os, sys
import numpy as np
from PIL import Image
import kit
from kit import Atlas, Mesh, box, extrude_x, cylinder, rgb

# ---------------------------------------------------------------- dimensions (metres)

TYRE_R, TYRE_W = 0.515, 0.27          # 11R22.5
RIM_R = 0.29
FRONT_AXLE = 4.60                      # wheelbase to the tandem's middle
DRIVE_SPREAD = 0.66                    # each drive axle from the tandem's middle
KINGPIN = (0.0, 1.22, 0.15)            # the fifth wheel's pin, just ahead of the tandem's middle
FRONT_X, INNER_X, OUTER_X = 1.07, 0.79, 1.13
HALF_W = 1.295                         # 102 inches wide
VAN_LEN, VAN_TOP, VAN_FLOOR = 16.15, 4.11, 1.27   # 53 feet, 13 ft 6 in
VAN_FRONT = 0.91                       # kingpin set back 36 inches from the van's front
TRAILER_AXLES = (-12.38, -13.60)

TRACTOR_WHEELS = [(FRONT_X, FRONT_AXLE, True), (-FRONT_X, FRONT_AXLE, True)]
for z in (DRIVE_SPREAD, -DRIVE_SPREAD):
	for x in (OUTER_X, INNER_X, -INNER_X, -OUTER_X):
		TRACTOR_WHEELS.append((x, z, False))
TRAILER_WHEELS = [(x, z, False) for z in TRAILER_AXLES for x in (OUTER_X, INNER_X, -INNER_X, -OUTER_X)]

# ---------------------------------------------------------------- colours

GREEN, G_DARK, G_LIGHT, G_SHADE = 0x169B7B, 0x0E6E58, 0x3FC3A0, 0x12856A
WHITE, VAN, VAN_SEAM, VAN_RAIL = 0xF4F4F0, 0xE9EBEA, 0xC9CDCD, 0xB4BABD
CHROME, CHROME_D, STEEL, FRAME = 0xD3D8DD, 0x8D949B, 0x6C7277, 0x2A2C2F
BLACK, RUBBER, RUBBER_L = 0x141516, 0x1E1F21, 0x2F3033
GLASS, GLASS_L, GLASS_D = 0x2C3D4E, 0x5F7890, 0x1A2530
AMBER, AMBER_L, RED, RED_L = 0xE58A12, 0xFFC247, 0xB3171B, 0xF0484A
YELLOW, TEXT_D = 0xF2C81E, 0x2A2A2A
SLOGAN_G = 0x15805F

atlas = Atlas()


def solid(name, c):
	return atlas.solid(name, c)


# The livery's paint (body, b_dark, upper, u_dark) is set on these for each livery's atlas (LIVERIES).
for n, c in (('body', GREEN), ('b_dark', G_DARK), ('upper', GREEN), ('u_dark', G_DARK), ('under', 0x1F2022), ('liner', BLACK), ('chrome', CHROME), ('steel', STEEL),
		('frame', FRAME), ('flap', 0x111213), ('fifth', 0x17181A), ('glass', 0x9DBBD2), ('van_under', 0x3A3D40), ('van_seam', VAN_RAIL),
		('rubber', RUBBER), ('deck', 0x55595D)):
	solid(n, c)


def skin(name, w, h, ppm=20):
	def deco(f):
		atlas.add(name, w, h, f, ppm)
		return f
	return deco


# ---------------------------------------------------------------- the cab

CAB_Z0, CAB_Z1, CAB_Y0, CAB_ROOF = 1.75, 4.05, 1.05, 2.98
CAB = [(CAB_Z0, CAB_Y0), (CAB_Z0, 2.95), (3.45, CAB_ROOF), (3.65, 2.80), (CAB_Z1, 1.92), (CAB_Z1, CAB_Y0)]
CAB_HALF = 1.22


def cab_side(c, front_left):
	"""The cab's side, mapped flat over the profile's box: front at the left on the driver's side (seen from outside)."""
	P = c.ppm

	def at(z, y):
		col = (CAB_Z1 - z) * P if front_left else (z - CAB_Z0) * P
		return int(round(col)), int(round((CAB_ROOF - y) * P))

	def rect(z0, y0, z1, y1, col):
		(a, b), (e, d) = at(z0, y1), at(z1, y0)
		c.rect(min(a, e), b, max(a, e), d, col)

	c.a[:, :] = rgb(L['upper'])
	if L['belt'] is not None:
		rect(CAB_Z0, CAB_Y0, CAB_Z1, L['belt'], L['body'])
		rect(CAB_Z0, L['belt'] - 0.025, CAB_Z1, L['belt'], L['b_light'])
	c.noise(3, 11)
	# A highlight along the roof's edge, a shade along the bottom.
	rect(CAB_Z0, 2.90, 3.45, 2.95, L['u_light'])
	rect(CAB_Z0, CAB_Y0, CAB_Z1, 1.10, L['b_dark'])
	# The door: its seam, the window with the front corner cut, the handle.
	dz0, dz1, dy0, dy1 = 2.28, 3.56, 1.12, 2.86
	(x0, y0), (x1, y1) = at(dz0, dy1), at(dz1, dy0)
	c.frame(min(x0, x1), y0, max(x0, x1) + 1, y1 + 1, L['seam'])
	w = [at(2.42, 2.12), at(3.48, 2.12), at(3.48, 2.58), at(3.30, 2.78), at(2.42, 2.78)]
	c.poly([(p[0], p[1]) for p in w], BLACK)
	w2 = [at(2.45, 2.15), at(3.45, 2.15), at(3.45, 2.57), at(3.29, 2.75), at(2.45, 2.75)]
	c.poly([(p[0], p[1]) for p in w2], GLASS)
	# Reflections: two bright diagonals.
	for k, (zz, yy) in enumerate(((2.70, 2.70), (3.05, 2.70))):
		for i in range(10):
			x, y = at(zz + (0.03 * i if front_left else 0.03 * i), yy - 0.05 * i)
			x2, _ = at(zz + 0.03 * i, yy)
			c.dot(x + (i if front_left else -i) // 3, y, GLASS_L)
			c.dot(x + (i if front_left else -i) // 3 + (1 if front_left else -1), y, GLASS_L)
	rect(2.47, 1.95, 2.62, 1.99, CHROME)
	rect(2.47, 1.94, 2.62, 1.95, L['seam'])
	# The fleet's name on the door, and the trade under it.
	cx = at((dz0 + dz1) / 2, 0)[0]
	L['door'](c, at, cx)
	# The cowl's small print (registration numbers), suggested.
	for i, ln in enumerate((7, 9, 8)):
		zf = 3.95 if True else 0
		yy = 1.78 - 0.07 * i
		for k in range(ln):
			if (k * 7 + i * 3) % 5 != 0:
				x, y = at(3.92 - 0.025 * k, yy)
				c.dot(x, y, L['print'])
	# A grab handle behind the door.
	rect(1.90, 1.35, 1.93, 2.45, CHROME)
	# The door's lower step seam.
	rect(2.28, 1.20, 3.56, 1.215, L['seam'])


skin('cab_L', CAB_Z1 - CAB_Z0, CAB_ROOF - CAB_Y0, 40)(lambda c: cab_side(c, True))
skin('cab_R', CAB_Z1 - CAB_Z0, CAB_ROOF - CAB_Y0, 40)(lambda c: cab_side(c, False))


@skin('windshield', 2.44, math.hypot(0.40, 0.88), 40)
def windshield(c):
	c.a[:, :] = rgb(GLASS)
	h, w = c.h, c.w
	# The sky in it, lighter toward the top.
	for y in range(h):
		f = 1 - y / h
		col = np.array(rgb(GLASS)) * (1 - 0.45 * (1 - f)) + np.array(rgb(GLASS_L)) * 0.45 * (1 - f)
		c.a[y, :] = col.astype(np.uint8)
	for i in range(h):
		for x0 in (18, 22, 60, 63):
			c.dot(x0 + i // 2, i, GLASS_L if i % 4 else 0x7E97AE)
	c.frame(0, 0, w, h, BLACK)
	c.frame(1, 1, w - 1, h - 1, BLACK)
	c.rect(w // 2 - 1, 0, w // 2 + 1, h, BLACK)
	# Wipers parked along the bottom.
	for k in range(26):
		c.dot(8 + k, h - 4 - k // 9, BLACK)
		c.dot(w // 2 + 6 + k, h - 4 - k // 9, BLACK)


@skin('cab_header', 2.44, math.hypot(0.20, 0.18), 40)
def cab_header(c):
	c.a[:, :] = rgb(L['u_dark'])
	c.rect(0, 0, c.w, 2, L['upper'])
	for k in range(5):
		x = c.w // 2 + (k - 2) * 8
		c.rect(x - 1, 4, x + 2, 7, AMBER)
		c.dot(x, 4, AMBER_L)


@skin('cab_roof', 2.44, 1.70, 10)
def cab_roof(c):
	c.a[:, :] = rgb(L['upper'])
	c.noise(3, 5)


@skin('cab_back', 2.44, 1.90, 10)
def cab_back(c):
	c.a[:, :] = rgb(L['u_dark'])
	# The back window.
	c.rect(9, 3, 15, 7, GLASS_D)
	c.noise(2, 6)


# ---------------------------------------------------------------- the hood, grille and fenders

HOOD = [(CAB_Z1, 0.78), (CAB_Z1, 1.86), (4.25, 1.86), (5.28, 1.64), (5.40, 0.78)]
HOOD_HALF = 0.64


@skin('hood_top', 2 * HOOD_HALF, math.hypot(1.03, 0.22), 30)
def hood_top(c):
	c.a[:, :] = rgb(L['body'])
	c.noise(3, 7)
	# The hood's crease lines either side of its crown.
	for x in (5, c.w - 6):
		c.vline(x, 0, c.h, L['b_shade'])
	c.rect(c.w // 2 - 1, 0, c.w // 2 + 1, c.h, L['b_light'])
	# A small chrome ornament at the nose.
	c.rect(c.w // 2 - 1, c.h - 3, c.w // 2 + 1, c.h, CHROME)


@skin('grille', 2 * HOOD_HALF, math.hypot(0.12, 0.86), 40)
def grille(c):
	w, h = c.w, c.h
	c.a[:, :] = rgb(CHROME)
	# Slats: dark gaps between chrome bars, wider at the top, a frame round them.
	for y in range(3, h - 3):
		col = 0x1B1D20 if (y % 3) == 0 else (0xAEB4BA if (y % 3) == 1 else 0x7F868D)
		c.hline(4, w - 4, y, col)
	for x in range(4, w - 4):
		if (x - w // 2) % 9 == 0:
			c.vline(x, 3, h - 3, 0x9AA1A8)
	c.frame(0, 0, w, h, CHROME_D)
	c.frame(2, 2, w - 2, h - 2, 0xE9EDF0)
	c.rect(2, 0, w - 2, 2, 0xF2F4F6)
	# The maker's badge: a chrome plate low in the middle, no name.
	c.rect(w // 2 - 7, h - 10, w // 2 + 7, h - 5, 0xEEF1F4)
	c.frame(w // 2 - 7, h - 10, w // 2 + 7, h - 5, CHROME_D)
	c.rect(w // 2 - 5, h - 8, w // 2 + 5, h - 7, 0x3A3F44)
	# A bulldog-free crown emblem at the top.
	c.rect(w // 2 - 2, 3, w // 2 + 2, 6, 0xF8F8F8)


ARCH_C, ARCH_R = (FRONT_AXLE, TYRE_R), 0.62
FENDER = [(3.98, 0.80), (3.98, 1.40), (4.90, 1.44), (5.28, 1.30), (5.40, 0.90), (5.42, 0.66), (5.22, 0.66)]
for a in (10, 35, 60, 90, 120, 145, 170):
	t = math.radians(a)
	FENDER.append((ARCH_C[0] + ARCH_R * math.cos(t), ARCH_C[1] + ARCH_R * math.sin(t)))
FENDER_BOX = (3.98, 0.62, 5.42, 1.44)


def fender_side(c, front_left):
	P = c.ppm
	z0, y0, z1, y1 = FENDER_BOX
	c.a[:, :] = rgb(L['body'])
	c.noise(3, 9 if front_left else 10)
	for row in range(c.h):
		for col in range(c.w):
			z = (z1 - (col + 0.5) / P) if front_left else (z0 + (col + 0.5) / P)
			y = y1 - (row + 0.5) / P
			d = math.hypot(z - ARCH_C[0], y - ARCH_C[1])
			if d < ARCH_R + 0.06:
				c.a[row, col] = rgb(BLACK)
			elif y > 1.37:
				c.a[row, col] = rgb(L['b_light'])

	def at(z, y):
		col = (z1 - z) * P if front_left else (z - z0) * P
		return int(col), int((y1 - y) * P)

	x, y = at(5.30, 1.06)
	c.rect(x - 2, y - 1, x + 2, y + 1, AMBER)


skin('fender_L', FENDER_BOX[2] - FENDER_BOX[0], FENDER_BOX[3] - FENDER_BOX[1], 30)(lambda c: fender_side(c, True))
skin('fender_R', FENDER_BOX[2] - FENDER_BOX[0], FENDER_BOX[3] - FENDER_BOX[1], 30)(lambda c: fender_side(c, False))


def headlamp(c, outer_right):
	w, h = c.w, c.h
	c.a[:, :] = rgb(L['body'])
	x0, x1 = 3, w - 3
	y0, y1 = 3, h - 3
	c.rect(x0 - 1, y0 - 1, x1 + 1, y1 + 1, CHROME_D)
	c.rect(x0, y0, x1, y1, CHROME)
	c.rect(x0 + 1, y0 + 1, x1 - 1, y1 - 1, 0xDDE3E8)
	# Two round-ish lamps in the housing, the turn signal at the outer end.
	for cx in ((x0 + x1) // 2 - 4, (x0 + x1) // 2 + 3):
		c.rect(cx - 2, y0 + 2, cx + 3, y1 - 2, 0xFFF6D8)
		c.rect(cx - 1, y0 + 3, cx + 2, y1 - 3, WHITE)
	if outer_right:
		c.rect(x1 - 4, y0 + 1, x1 - 1, y1 - 1, AMBER)
	else:
		c.rect(x0 + 1, y0 + 1, x0 + 4, y1 - 1, AMBER)


skin('headlamp_L', 0.64, math.hypot(0.12, 0.40), 40)(lambda c: headlamp(c, True))
skin('headlamp_R', 0.64, math.hypot(0.12, 0.40), 40)(lambda c: headlamp(c, False))


@skin('fender_low', 0.64, 0.25, 40)
def fender_low(c):
	c.a[:, :] = rgb(0x24262A)
	c.rect(c.w // 2 - 3, 3, c.w // 2 + 3, 6, AMBER)


# ---------------------------------------------------------------- the bumper, fairing, tanks, lights

BUMPER = [(5.40, 0.40), (5.40, 0.80), (5.60, 0.80), (5.66, 0.72), (5.66, 0.48), (5.60, 0.40)]


@skin('bumper', 2.48, 0.24, 40)
def bumper(c):
	w, h = c.w, c.h
	c.a[:, :] = rgb(CHROME)
	c.hline(0, w, 1, 0xF4F6F8)
	c.hline(0, w, h // 2, 0xEEF1F4)
	c.hline(0, w, h - 2, CHROME_D)
	# The plate, on the driver's side of the middle (the right as seen from the front).
	px = int(w * 0.63)
	c.rect(px - 6, 1, px + 6, h - 2, 0xEDEBE0)
	c.rect(px - 6, 1, px + 6, 3, 0x2A4E9A)
	c.frame(px - 6, 1, px + 6, h - 2, 0x2A2A2A)
	for k in range(-4, 5):
		if k % 3:
			c.vline(px + k, 4, h - 4, 0x23345E)
	c.rect(px - 6, h - 4, px + 6, h - 2, YELLOW)


FAIRING = [(3.38, 2.97), (2.60, 3.86), (1.74, 3.92), (1.74, 2.95)]


@skin('fairing_front', 2.40, math.hypot(0.78, 0.89), 40)
def fairing_front(c):
	c.a[:, :] = rgb(L['upper'])
	c.noise(3, 21)
	L['fairing'](c)
	# A row of amber clearance lights along its foot.
	for k in range(5):
		x = c.w // 2 + (k - 2) * 7
		c.rect(x - 1, c.h - 7, x + 2, c.h - 5, AMBER)
		c.dot(x, c.h - 7, AMBER_L)
	c.hline(0, c.w, 0, L['u_light'])


@skin('fairing_side', 0.86 + 0.78, 0.97, 20)
def fairing_side(c):
	c.a[:, :] = rgb(L['upper'])
	c.noise(3, 23)
	c.hline(0, c.w, 0, L['u_light'])


TANK_R, TANK_LEN, TANK_Z = 0.33, 1.40, 2.78


@skin('tank', 2 * math.pi * TANK_R, TANK_LEN, 24)
def tank(c):
	w, h = c.w, c.h
	for x in range(w):
		f = 0.5 + 0.5 * math.cos(2 * math.pi * x / w * 3)
		col = np.array(rgb(0xB9C0C6)) * (1 - 0.25 * f) + np.array(rgb(0xF0F3F5)) * 0.25 * f
		c.a[:, x] = col.astype(np.uint8)
	for t in (0.14, 0.86):
		y = int(h * (1 - t))
		c.rect(0, y - 1, w, y + 2, 0x2B2D30)
		c.hline(0, w, y - 1, 0x55585C)


@skin('tank_cap', 2 * TANK_R, 2 * TANK_R, 40)
def tank_cap(c):
	w, h = c.w, c.h
	c.a[:, :] = rgb(0xC4CACF)
	for y in range(h):
		for x in range(w):
			d = math.hypot(x + 0.5 - w / 2, y + 0.5 - h / 2) / (w / 2)
			if d > 0.88:
				c.a[y, x] = rgb(0x8E959B)
			elif d < 0.22:
				c.a[y, x] = rgb(0x2A2C2E)
			elif d < 0.30:
				c.a[y, x] = rgb(0xE6EAED)


@skin('tread', 2 * math.pi * TYRE_R, TYRE_W, 40)
def tread(c):
	w, h = c.w, c.h
	c.a[:, :] = rgb(RUBBER)
	for x in range(w):
		for y in range(h):
			if (x % 4) in (1, 2) and y not in (0, h - 1) and (y != h // 2 or x % 8 < 4):
				c.a[y, x] = rgb(RUBBER_L)
	c.hline(0, w, 0, 0x151617)
	c.hline(0, w, h - 1, 0x151617)


@skin('wheel_face', 2 * TYRE_R, 2 * TYRE_R, 48)
def wheel_face(c):
	"""A white steel disc wheel on its tyre: hand holes, ten studs on their circle, the hub."""
	w, h = c.w, c.h
	R = w / 2
	for y in range(h):
		for x in range(w):
			dx, dy = x + 0.5 - R, y + 0.5 - R
			d = math.hypot(dx, dy) / R * TYRE_R
			ang = math.atan2(dy, dx)
			if d > RIM_R + 0.012:
				col = RUBBER if d < TYRE_R - 0.03 else 0x262729
				if 0.36 < d < 0.44 and int((ang + math.pi) * 18) % 5 == 0:
					col = 0x2A2B2E
			elif d > RIM_R - 0.015:
				col = 0xCFCFCB
			elif d > 0.20:
				col = 0xEDEDE8
				holes = (ang * 5 / (2 * math.pi)) % 1
				if 0.225 < d < 0.262 and 0.3 < holes < 0.7:
					col = 0x3A3C3F
			elif d > 0.075:
				col = 0xE2E2DC
				studs = (ang * 10 / (2 * math.pi)) % 1
				if 0.115 < d < 0.15 and 0.35 < studs < 0.65:
					col = 0xB8BEC4
			else:
				col = 0x9EA4AA if d > 0.045 else 0x5B6066
			c.a[y, x] = rgb(col)


@skin('tail_bar', 1.24, 0.20, 40)
def tail_bar(c):
	c.a[:, :] = rgb(0x26282B)
	for x in (4, 12, c.w - 16, c.w - 8):
		c.rect(x, 2, x + 4, c.h - 2, RED)
		c.rect(x + 1, 3, x + 3, 4, RED_L)


@skin('mirror', 0.18, 0.50, 40)
def mirror(c):
	c.a[:, :] = rgb(0x8FAFC8)
	c.frame(0, 0, c.w, c.h, BLACK)
	c.rect(2, 2, 4, c.h - 2, 0xC2D6E6)


# ---------------------------------------------------------------- the van

def van_side(c, front_left):
	"""The van's side: white panels between logistic posts, the top rail, the bottom rail with its red and white tape, marker
	lamps, and the slogan at the rear."""
	P = c.ppm
	w, h = c.w, c.h
	c.a[:, :] = rgb(L['van'])
	c.noise(2, 31 if front_left else 32)
	rail, seam = L['van_rail'], L['van_seam']

	def col(z):
		"""z along the van from its front (0) to its rear (VAN_LEN)."""
		return int(round(z * P)) if front_left else int(round((VAN_LEN - z) * P))

	# Posts every 1.22 metres (4 feet), a rivet column each.
	n = int(VAN_LEN / 1.22)
	for i in range(1, n + 1):
		x = col(i * VAN_LEN / (n + 1))
		c.vline(x, 4, h - 9, seam)
		for y in range(6, h - 10, 3):
			c.dot(x + 1, y, L['rivet'])
	yt, yb = int(0.12 * P), h - int(0.30 * P)
	# The livery's graphic on the panels between the rails.
	L['van_side'](c, col, yt + 1, yb, front_left)
	# Rails: top 0.12, bottom 0.30.
	c.rect(0, 0, w, yt, rail)
	c.hline(0, w, yt, L['rail_edge'])
	c.rect(0, yb, w, h, rail)
	c.hline(0, w, yb, L['rail_edge'])
	c.hline(0, w, h - 1, L['rail_low'])
	# Conspicuity tape: red and white, 0.30 metre each, along the bottom rail.
	ty = yb + int(0.11 * P)
	for k in range(int(VAN_LEN / 0.6) + 1):
		x0 = col(k * 0.6)
		x1 = col(k * 0.6 + 0.3)
		x2 = col(k * 0.6 + 0.6)
		c.rect(min(x0, x1), ty, max(x0, x1), ty + 3, RED)
		c.rect(min(x1, x2), ty, max(x1, x2), ty + 3, WHITE)
	# Corner posts.
	c.rect(0, 0, 3, h, rail)
	c.rect(w - 3, 0, w, h, rail)
	# Marker lamps: amber at the front and middle, red at the rear.
	for z, cl in ((0.15, AMBER), (VAN_LEN / 2, AMBER), (VAN_LEN - 0.15, RED)):
		x = col(z)
		c.rect(x - 1, yb - 4, x + 2, yb - 1, cl)
		c.rect(x - 1, 4, x + 2, 6, cl)


SIDE_H = VAN_TOP - VAN_FLOOR
skin('van_L', VAN_LEN, SIDE_H, 30)(lambda c: van_side(c, True))
skin('van_R', VAN_LEN, SIDE_H, 30)(lambda c: van_side(c, False))


def placard(c, x, y, w, h, bg=YELLOW, lines=3):
	"""A warning sticker: its colour, a border and lines that read as small print."""
	c.rect(x, y, x + w, y + h, bg)
	c.frame(x, y, x + w, y + h, TEXT_D)
	for k in range(lines):
		yy = y + 2 + k * max(2, (h - 3) // lines)
		if yy < y + h - 1:
			c.hline(x + 2, x + w - 2, yy, TEXT_D)


@skin('van_front', 2 * HALF_W, SIDE_H, 40)
def van_front(c):
	w, h = c.w, c.h
	c.a[:, :] = rgb(L['van'])
	c.noise(2, 41)
	rail = L['van_rail']
	c.rect(0, 0, w, 5, rail)
	c.rect(0, h - 10, w, h, rail)
	c.rect(0, 0, 4, h, rail)
	c.rect(w - 4, 0, w, h, rail)
	# The height and width warnings, upright and stacked, on the kerb side (the left as seen from the front).
	placard(c, 26, 12, 6, 22, YELLOW, 6)
	placard(c, 23, 36, 12, 6, YELLOW, 2)
	# Glad hands and the electrical socket low in the middle.
	c.rect(w // 2 - 6, h - 16, w // 2 - 2, h - 12, 0x1E5AA8)
	c.rect(w // 2 + 2, h - 16, w // 2 + 6, h - 12, RED)
	c.rect(w // 2 - 1, h - 17, w // 2 + 1, h - 12, 0x333333)
	# Clearance lamps at the top corners.
	for x in (5, w - 8):
		c.rect(x, 1, x + 3, 3, AMBER)


@skin('van_rear', 2 * HALF_W, SIDE_H, 40)
def van_rear(c):
	"""Swing doors in their frame: lock rods and cams, hinges, the header's ID lamps, tail lamps in the sill, tape."""
	w, h = c.w, c.h
	c.a[:, :] = rgb(L['door_c'])
	c.noise(2, 43)
	top, sill, post = 6, 12, 5
	rail = L['van_rail']
	c.rect(0, 0, w, top, rail)
	c.rect(0, h - sill, w, h, rail)
	c.rect(0, 0, post, h, rail)
	c.rect(w - post, 0, w, h, rail)
	c.vline(w // 2, top, h - sill, L['rail_edge'])
	# Lock rods, two to a door, with their handles.
	for x in (post + 9, w // 2 - 10, w // 2 + 10, w - post - 10):
		c.vline(x, top + 1, h - sill - 1, 0x8C9398)
		c.vline(x + 1, top + 1, h - sill - 1, 0xB3B9BD)
		c.rect(x - 1, h - sill - 30, x + 3, h - sill - 28, 0x6E757A)
		c.rect(x - 1, top + 2, x + 3, top + 4, 0x6E757A)
		c.rect(x - 1, h - sill - 4, x + 3, h - sill - 2, 0x6E757A)
	# Hinges on the outer edges.
	for y in (top + 8, h // 2 - 2, h - sill - 12):
		c.rect(post, y, post + 5, y + 4, 0x7B8287)
		c.rect(w - post - 5, y, w - post, y + 4, 0x7B8287)
	# Header: three red ID lamps in the middle, clearance lamps at the corners.
	for k in (-4, 0, 4):
		c.rect(w // 2 + k - 1, 2, w // 2 + k + 2, 4, RED)
	for x in (1, w - 4):
		c.rect(x, 1, x + 3, 4, RED)
	# Tape: red and white along the sill and up the top corners.
	for x in range(0, w, 8):
		c.rect(x, h - sill + 2, x + 4, h - sill + 5, RED)
		c.rect(x + 4, h - sill + 2, x + 8, h - sill + 5, WHITE)
	for x0, x1 in ((post, post + 10), (w - post - 10, w - post)):
		c.rect(x0, top + 1, x1, top + 3, WHITE)
		c.rect(x0, top + 1, x0 + 3 if x0 == post else x1, top + 3, RED)
	# Tail lamps in the sill, two each side, and the plate.
	for x in (post + 2, post + 8, w - post - 12, w - post - 6):
		c.rect(x, h - sill + 6, x + 4, h - 2, RED)
		c.rect(x + 1, h - sill + 7, x + 3, h - sill + 8, RED_L)
	c.rect(w // 2 + 16, h - sill + 6, w // 2 + 26, h - 2, 0xEDEBE0)
	c.rect(w // 2 + 16, h - sill + 6, w // 2 + 26, h - sill + 7, 0x2A4E9A)
	# The "how's my driving" placard and the width warning on the doors.
	placard(c, w // 2 - 36, h // 2 - 10, 18, 8, WHITE, 3)
	placard(c, w // 2 + 20, 20, 12, 6, YELLOW, 2)
	# The livery's art on the doors, last.
	L['rear'](c, top, sill, post)


@skin('van_top', 2 * HALF_W, VAN_LEN, 10)
def van_top(c):
	c.a[:, :] = rgb(L['roof'])
	c.noise(2, 45)
	for y in range(0, c.h, 6):
		c.hline(0, c.w, y, L['roof_rib'])
	c.rect(0, 0, 1, c.h, L['van_rail'])
	c.rect(c.w - 1, 0, c.w, c.h, L['van_rail'])


@skin('icc', 2.24, 0.16, 40)
def icc(c):
	c.a[:, :] = rgb(0x3A3D40)
	for x in range(0, c.w, 8):
		c.rect(x, 1, x + 4, c.h - 1, RED)
		c.rect(x + 4, 1, x + 8, c.h - 1, WHITE)


# ---------------------------------------------------------------- the liveries

def disc(c, cx, cy, r, col):
	"""A filled circle of pixels about (cx, cy), centres sampled."""
	for y in range(int(cy - r) - 1, int(cy + r) + 2):
		for x in range(int(cx - r) - 1, int(cx + r) + 2):
			if (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2 <= r * r:
				c.dot(x, y, col)


def ring(c, cx, cy, r0, r1, col):
	for y in range(int(cy - r1) - 1, int(cy + r1) + 2):
		for x in range(int(cx - r1) - 1, int(cx + r1) + 2):
			d = math.hypot(x + 0.5 - cx, y + 0.5 - cy)
			if r0 <= d <= r1:
				c.dot(x, y, col)


def no_rear(c, top, sill, post):
	pass


# WARP Trucking: the first livery, green cab, white van, SHIP THE WARP WAY! at the rear.

def warp_door(c, at, cx):
	c.text_centred('WARP', cx, at(0, 1.86)[1], WHITE, 2, italic=3, shadow=G_DARK)
	c.text_centred('TRUCKING', cx, at(0, 1.43)[1], WHITE, 1)


def warp_fairing(c):
	c.text_centred('WARP', c.w // 2, 10, WHITE, 3, italic=3, shadow=G_DARK)


def warp_van(c, col, y0, y1, front_left):
	cx = col(VAN_LEN - 3.1)
	y = 9
	for line, sc, cl in (('SHIP THE', 2, SLOGAN_G), ('WARP', 4, GREEN), ('WAY!', 2, SLOGAN_G)):
		c.text_centred(line, cx, y, cl, sc, italic=3, shadow=0x0B4D3A if sc > 2 else None)
		y += 7 * sc + 4
	c.text_centred('WARP', col(1.1), 10, GREEN, 1)


WHITE_VAN = dict(van=VAN, van_rail=VAN_RAIL, van_seam=VAN_SEAM, rivet=0xD8DBDB, rail_edge=0x9CA3A7, rail_low=0x80878C, door_c=0xE4E6E5,
	roof=0xD4D7D6, roof_rib=0xBDC1C1)

WARP = dict(name='warp', file='truck.png', body=GREEN, b_dark=G_DARK, b_light=G_LIGHT, b_shade=G_SHADE, upper=GREEN, u_dark=G_DARK,
	u_light=G_LIGHT, belt=None, seam=G_DARK, print=WHITE, door=warp_door, fairing=warp_fairing, van_side=warp_van, rear=no_rear, **WHITE_VAN)


# Shoopz: the filling station's own trucks (its red, as the canopy's), the van wrapped in a mural of what the store sells, the red
# SHOOPZ banner in its middle on a burst of gold rays, FRESH FOOD over it and MADE TO ORDER under.

S_RED, S_RED_D, S_RED_L, S_RED_S = 0xCC1217, 0x8E0C10, 0xE8454A, 0xA80F13
GOLD, GOLD_L, GOLD_D = 0xF2B21B, 0xFFDA5C, 0xB87A0A


def shoopz_badge(c, cx, cy, w, h):
	"""The banner: SHOOPZ's red, a gold edge and a dark line round it."""
	c.rect(cx - w // 2 - 2, cy - h // 2 - 2, cx + w // 2 + 2, cy + h // 2 + 2, 0x4A0507)
	c.rect(cx - w // 2 - 1, cy - h // 2 - 1, cx + w // 2 + 1, cy + h // 2 + 1, GOLD)
	c.rect(cx - w // 2 + 1, cy - h // 2 + 1, cx + w // 2 - 1, cy + h // 2 - 1, S_RED)
	c.hline(cx - w // 2 + 1, cx + w // 2 - 1, cy - h // 2 + 1, S_RED_L)


def shoopz_door(c, at, cx):
	y = at(0, 1.86)[1]
	shoopz_badge(c, cx, y + 4, 41, 13)
	c.text_centred('SHOOPZ', cx, y + 1, WHITE, 1, shadow=0x4A0507)
	c.text_centred('FRESH FOOD', cx, at(0, 1.45)[1], WHITE, 1)


def shoopz_fairing(c):
	shoopz_badge(c, c.w // 2, 17, 80, 22)
	c.text_centred('SHOOPZ', c.w // 2, 10, WHITE, 2, shadow=0x4A0507)


def burger(c, x, y):
	c.rect(x + 2, y, x + 12, y + 1, 0xD9973E)
	c.rect(x + 1, y + 1, x + 13, y + 4, 0xE0A445)
	for k in (3, 6, 9, 11):
		c.dot(x + k, y + 2 + k % 2, 0xFFF1C9)
	c.rect(x, y + 4, x + 14, y + 5, 0x55B82E)
	c.rect(x + 1, y + 5, x + 13, y + 6, 0xF5C518)
	c.rect(x + 1, y + 6, x + 13, y + 8, 0x6B3A1E)
	c.rect(x + 1, y + 8, x + 13, y + 10, 0xD9973E)


def fries(c, x, y):
	for k in range(6):
		c.rect(x + 2 + k * 2, y + (k * 3) % 4, x + 3 + k * 2, y + 6, 0xFFD23F)
	c.poly([(x + 1, y + 5), (x + 14, y + 5), (x + 12, y + 14), (x + 3, y + 14)], S_RED)
	c.rect(x + 5, y + 8, x + 10, y + 11, GOLD)


def cup(c, x, y):
	c.rect(x + 7, y, x + 8, y + 4, 0xF04E8A)
	c.rect(x + 2, y + 3, x + 12, y + 5, 0xEDEDED)
	c.poly([(x + 2, y + 5), (x + 12, y + 5), (x + 11, y + 15), (x + 3, y + 15)], 0xF8F8F4)
	c.rect(x + 3, y + 8, x + 12, y + 11, S_RED)
	c.dot(x + 6, y + 9, WHITE)
	c.dot(x + 7, y + 9, WHITE)


def hotdog(c, x, y):
	c.rect(x, y + 3, x + 16, y + 7, 0xE3A956)
	c.rect(x - 1, y + 2, x + 17, y + 4, 0xB4402A)
	for k in range(0, 16, 3):
		c.dot(x + k, y + 2 + (k // 3) % 2, 0xFFD400)
	c.hline(x + 1, x + 15, y + 7, 0xC08436)


def tomato(c, x, y):
	disc(c, x + 5, y + 6, 5, 0xE2262B)
	c.dot(x + 3, y + 4, 0xFF8C8C)
	c.rect(x + 4, y, x + 7, y + 2, 0x2E8B2E)
	c.dot(x + 3, y + 1, 0x2E8B2E)
	c.dot(x + 7, y + 1, 0x2E8B2E)


def coffee(c, x, y):
	c.rect(x + 2, y, x + 12, y + 3, 0x3B2414)
	c.poly([(x + 2, y + 3), (x + 12, y + 3), (x + 11, y + 14), (x + 3, y + 14)], 0xF2EEE6)
	c.rect(x + 3, y + 6, x + 12, y + 10, 0x8A5A32)
	for k in range(3):
		c.dot(x + 5 + k * 2, y - 2 - k % 2, 0xE8E8E8)


def donut(c, x, y):
	ring(c, x + 6, y + 6, 2, 6, 0xD49A52)
	ring(c, x + 6, y + 6, 2.5, 5.2, 0xF27AB0)
	for k in range(6):
		a = k * 1.05
		c.dot(int(x + 6 + 4 * math.cos(a)), int(y + 6 + 4 * math.sin(a)), (0xFFF27A, 0x6EE7F0, WHITE)[k % 3])


def pepper(c, x, y):
	c.poly([(x + 1, y + 4), (x + 10, y + 2), (x + 15, y + 6), (x + 9, y + 10), (x + 2, y + 8)], 0x2F9E3A)
	c.hline(x + 3, x + 9, y + 4, 0x7CD66A)
	c.rect(x, y + 3, x + 2, y + 5, 0x1C5E22)


def pizza(c, x, y):
	c.poly([(x, y), (x + 14, y), (x + 7, y + 13)], 0xF6C445)
	c.rect(x, y, x + 14, y + 2, 0xC07A2C)
	for (dx, dy) in ((4, 4), (9, 4), (7, 8)):
		disc(c, x + dx, y + dy, 1.4, 0xC0262B)


FOODS = (burger, fries, cup, hotdog, tomato, coffee, donut, pepper, pizza)


def pine(c, x, base, h, col, trunk):
	"""A pine's silhouette: stacked tiers narrowing to the tip."""
	c.rect(x - 1, base - 3, x + 1, base, trunk)
	for y in range(base - h, base - 2):
		t = (y - (base - h)) / max(1, h - 2)
		hw = int(1 + t * h * 0.32) - (((y - base) % 4) == 0)
		c.rect(x - hw, y, x + hw + 1, y + 1, col)


def shoopz_van(c, col, y0, y1, front_left):
	"""The mural, the station's own: a sunset over the country it serves (a striped sun, rolling hills, a road winding down to the
	front, pines, a soda cup drifting over as a hot-air balloon), and the red SHOOPZ banner on its gold rays in the front third (FRESH FOOD
	over, MADE TO ORDER under)."""
	w = c.w
	H = y1 - y0
	# The sky in the station's colours: bands from deep red at the top through Shoopz red and orange to gold at the hills.
	sky = (0x7A0A0E, 0xA80F13, 0xCC1217, 0xE2361A, 0xF0641A, 0xF59A1B, 0xFFC52E)
	for y in range(y0, y1):
		t = (y - y0) / H
		k = min(len(sky) - 1, int(t * 1.25 * len(sky)))
		c.rect(0, y, w, y + 1, sky[k])
	rng = np.random.default_rng(79 if front_left else 80)
	# Gold sparks high in the red.
	for _ in range(30):
		x, y = int(rng.integers(0, w)), int(rng.integers(y0, y0 + H // 3))
		c.dot(x, y, GOLD_L)
	# The sun, striped as the old posters' are, low over the hills behind the middle.
	sx, sy, sr = col(10.0), y0 + int(H * 0.62), 30
	for y in range(sy - sr, sy + 1):
		if y < y0 or (y > sy - 14 and (y - sy) % 5 in (0, 1)):
			continue
		hw = int(math.sqrt(max(0, sr * sr - (y - sy) ** 2)))
		t = (sy - y) / sr
		c.rect(sx - hw, y, sx + hw, y + 1, 0xFFF27A if t > 0.5 else 0xFFD21F)
	# The hills: three ridges, far to near, each a sum of slow waves.
	ridges = ((0.60, 0x6A0A0D, 5, 0.021, 1.7), (0.70, 0x1E6A2C, 6, 0.033, 0.4), (0.82, 0x2B8A36, 5, 0.047, 2.9))
	for (frac, cl, amp, f, ph) in ridges:
		base = y0 + H * frac
		for x in range(w):
			top = int(base - amp * (math.sin(x * f + ph) + 0.5 * math.sin(x * f * 2.3 + ph * 2)))
			c.rect(x, max(y0, top), x + 1, y1, cl)
	# Fields on the near ridge: lighter strips.
	for x in range(0, w, 23):
		c.rect(x, y1 - 7, x + 11, y1 - 5, 0xE0B21E)
	# The road: from a point by the sun winding down and widening to the front edge, a yellow line down its middle.
	for y in range(y0 + int(H * 0.68), y1):
		t = (y - (y0 + H * 0.68)) / (H * 0.32)
		cx = sx + int((col(7.4) - sx) * t) + int(12 * math.sin(t * 5.5))
		hw = int(1 + 16 * t)
		c.rect(cx - hw, y, cx + hw + 1, y + 1, 0x4A4A55)
		c.dot(cx - hw, y, 0x6B6B78)
		c.dot(cx + hw, y, 0x6B6B78)
		if int(t * 14) % 2 == 0:
			c.rect(cx, y, cx + 1 + int(t * 1.5), y + 1, 0xFFD23F)
	# Pines in clumps on the near ridges.
	for k in range(22):
		x = int(rng.integers(0, w))
		if abs(x - sx) < 14:
			continue
		near = k % 2
		base = y1 - (3 if near else int(H * 0.22))
		pine(c, x, base, (14 if near else 9) + int(rng.integers(0, 4)), 0x14502B if near else 0x1F6B3A, 0x3A2416)
	# The balloon: a soda cup upside down for its envelope, a basket under it.
	bx, by = col(13.3), y0 + 14
	c.poly([(bx - 8, by - 9), (bx + 8, by - 9), (bx + 5, by + 7), (bx - 5, by + 7)], 0xF8F8F4)
	c.rect(bx - 7, by - 4, bx + 7, by + 1, S_RED)
	c.rect(bx - 9, by - 11, bx + 9, by - 8, 0xEDEDED)
	c.rect(bx - 1, by - 17, bx + 1, by - 11, 0xF04E8A)
	for dx in (-4, 4):
		c.vline(bx + dx, by + 7, by + 12, 0x3A2416)
	c.rect(bx - 4, by + 12, bx + 5, by + 16, 0x9C6B3A)
	# Gold rays behind the banner, and the banner.
	bx, cy = col(3.4), (y0 + y1) // 2
	rx, ry = 120, (y1 - y0) / 2 + 2
	for y in range(y0, y1):
		for x in range(max(0, bx - rx), min(w, bx + rx)):
			dx, dy = (x + 0.5 - bx) / rx, (y + 0.5 - cy) / ry
			if dx * dx + dy * dy <= 1:
				a = math.atan2(y + 0.5 - cy, x + 0.5 - bx)
				c.a[y, x] = rgb(GOLD if int((a + math.pi) / (2 * math.pi) * 36) % 2 == 0 else GOLD_L)
	shoopz_badge(c, bx, cy, 172, 56)
	c.text_centred('FRESH FOOD', bx, cy - 24, GOLD_L, 1)
	c.text_centred('SHOOPZ', bx + 1, cy - 13, 0x4A0507, 4)
	c.text_centred('SHOOPZ', bx, cy - 14, WHITE, 4)
	c.text_centred('MADE TO ORDER', bx, cy + 17, GOLD_L, 1)


def employee(c, x0, y0, w, h):
	"""A crew member's photo: teal backdrop, the red Shoopz shirt and cap (the gold badge on it), a name tag, a smile, a thumb up."""
	c.rect(x0, y0, x0 + w, y0 + h, 0x7FD3D0)
	for k in range(0, w + h, 4):
		for t in range(h):
			x = x0 + k - t
			if x0 <= x < x0 + w:
				c.dot(x, y0 + t, 0x92DCD9)
	cx = x0 + w // 2
	skin, skin_d = 0xD9A27A, 0xB57E58
	# Shoulders and shirt.
	c.poly([(x0 + 2, y0 + h), (x0 + 4, y0 + h - 12), (cx - 4, y0 + h - 15), (cx + 4, y0 + h - 15), (x0 + w - 4, y0 + h - 12), (x0 + w - 2, y0 + h)], S_RED)
	c.rect(cx - 2, y0 + h - 15, cx + 2, y0 + h - 12, skin_d)
	c.rect(cx + 3, y0 + h - 9, cx + 9, y0 + h - 6, WHITE)
	c.hline(cx + 4, cx + 8, y0 + h - 8, 0x555555)
	# The head.
	hy = y0 + h - 25
	for y in range(-9, 10):
		hw = int(round(7 * math.sqrt(max(0.0, 1 - (y / 9.5) ** 2))))
		c.rect(cx - hw, hy + y, cx + hw + 1, hy + y + 1, skin)
	c.rect(cx - 8, hy - 1, cx - 6, hy + 3, skin_d)
	c.rect(cx + 7, hy - 1, cx + 9, hy + 3, skin_d)
	c.dot(cx - 3, hy, 0x222222)
	c.dot(cx + 3, hy, 0x222222)
	c.hline(cx - 3, cx + 4, hy + 5, 0x8C2F2A)
	c.dot(cx - 4, hy + 4, 0x8C2F2A)
	c.dot(cx + 4, hy + 4, 0x8C2F2A)
	# The cap and its brim, the badge.
	c.rect(cx - 8, hy - 10, cx + 9, hy - 4, S_RED)
	c.rect(cx - 7, hy - 11, cx + 8, hy - 10, S_RED)
	c.rect(cx - 10, hy - 4, cx + 7, hy - 2, S_RED_D)
	c.rect(cx - 2, hy - 9, cx + 3, hy - 6, GOLD)
	# A thumb up, at the left.
	tx, ty = x0 + 5, y0 + h - 16
	c.rect(tx, ty, tx + 5, ty + 5, skin)
	c.rect(tx + 1, ty - 4, tx + 3, ty, skin)
	c.rect(tx, ty + 5, tx + 5, ty + 9, S_RED)


def shoopz_rear(c, top, sill, post):
	"""The doors wrapped too: GET THE APP / SNACKZ / REWARDZ on yellow tags, a crew member's photo, and a small recruitment line."""
	w, h = c.w, c.h
	x0, x1, y0, y1 = post, w - post, top, h - sill
	c.rect(x0, y0, x1, y1, S_RED)
	for k in range(-h, w, 9):
		for t in range(y1 - y0):
			x = x0 + k + t // 2
			if x0 <= x < x1 and (k // 9) % 2 == 0:
				c.dot(x, y1 - 1 - t, 0xD92A2E)
	mid = w // 2
	# The left door: the tags.
	lx = (x0 + mid) // 2
	c.text_centred('GET THE', lx, y0 + 5, WHITE, 1)
	for k, t in enumerate(('APP', 'SNACKZ', 'REWARDZ')):
		tw = kit.text_size(t, 1)[0] + 4
		y = y0 + 15 + 11 * k
		c.rect(lx - tw // 2, y, lx - tw // 2 + tw, y + 10, 0xFFE14A)
		c.text_centred(t, lx, y + 2, 0x6A0A0D, 1)
	burger(c, lx - 7, y0 + 52)
	cup(c, lx - 7, y0 + 65)
	# The right door: the photo in its white frame, and HIRING under it.
	rx = (mid + x1) // 2
	pw, ph = 34, 40
	c.rect(rx - pw // 2 - 2, y0 + 3, rx + pw // 2 + 2, y0 + 6 + ph + 10, 0xF8F8F2)
	employee(c, rx - pw // 2, y0 + 6, pw, ph)
	c.text_centred('Mia', rx, y0 + ph + 8, 0x333333, 1)
	c.text_centred('HIRING!', rx, y0 + 60, 0xFFE14A, 1)
	c.text_centred('JOIN US', rx, y0 + 70, WHITE, 1)
	c.text_centred('JOBS.SHOOPZ', mid, y1 - 11, WHITE, 1, shadow=0x6A0A0D)
	# What shows of the doors through the wrap: the seam, the outer lock rods, the handles.
	c.vline(mid, y0, y1, 0x7E0A0E)
	for x in (x0 + 2, x1 - 3):
		c.vline(x, y0 + 1, y1 - 1, 0xB3B9BD)
		c.rect(x - 1, y1 - 30, x + 3, y1 - 28, 0x6E757A)


SHOOPZ = dict(name='shoopz', file='truck_shoopz.png', body=S_RED, b_dark=S_RED_D, b_light=S_RED_L, b_shade=S_RED_S, upper=S_RED,
	u_dark=S_RED_D, u_light=S_RED_L, belt=None, seam=S_RED_D, print=WHITE, door=shoopz_door, fairing=shoopz_fairing, van_side=shoopz_van,
	rear=shoopz_rear, **WHITE_VAN)


# Flowers By Irene: black all over, white lettering and line-drawn flowers, a white pinstripe round the van's panel.

INK, INK_D, INK_L, INK_S = 0x18181A, 0x0B0B0C, 0x3E3E43, 0x29292D


def daisy(c, cx, cy, r, col, eye=None):
	"""A line-drawn daisy: petals as a ring of dots, an eye."""
	n = 6 if r < 5 else 8
	for k in range(n):
		a = 2 * math.pi * (k + 0.5) / n
		px, py = cx + r * 0.62 * math.cos(a), cy + r * 0.62 * math.sin(a)
		disc(c, px, py, max(1.0, r * 0.36), col)
	disc(c, cx, cy, max(1.0, r * 0.32), INK if eye is None else eye)
	if r >= 5:
		disc(c, cx, cy, r * 0.16, col)


def bouquet(c, cx, cy, col, flip=1):
	"""Three daisies on stems tied low, leaves either side."""
	base = (cx, cy + 22)
	for (dx, dy, r) in ((-11, -1, 7), (10, 3, 6), (0, -9, 8)):
		fx, fy = cx + dx * flip, cy + dy
		for t in range(16):
			x = int(round(base[0] + (fx - base[0]) * t / 16))
			y = int(round(base[1] + (fy - base[1]) * t / 16))
			c.dot(x, y, col)
		daisy(c, fx, fy, r, col)
	for s in (-1, 1):
		for t in range(6):
			c.dot(base[0] + s * (3 + t), base[1] - 6 - t // 2, col)
			c.dot(base[0] + s * (3 + t), base[1] - 5 - t // 3, col)
	c.rect(base[0] - 3, base[1] - 3, base[0] + 4, base[1] - 1, col)


def fbi_door(c, at, cx):
	y = at(0, 1.92)[1]
	daisy(c, cx, y - 3, 3, WHITE)
	c.text_centred('FLOWERS', cx, y + 3, WHITE, 1)
	c.text_centred('BY IRENE', cx, y + 12, WHITE, 1)
	c.hline(cx - 22, cx + 22, y + 21, WHITE)


def fbi_fairing(c):
	c.text_centred('FLOWERS', c.w // 2, 6, WHITE, 2)
	c.text_centred('BY IRENE', c.w // 2, 23, WHITE, 1)
	for dx in (-30, 30):
		daisy(c, c.w // 2 + dx, 26, 3, WHITE)


def fbi_van(c, col, y0, y1, front_left):
	w = c.w
	# The pinstripe round the panel, rounded at the corners.
	for (a, b) in ((y0 + 3, y1 - 4),):
		c.hline(10, w - 10, a, WHITE)
		c.hline(10, w - 10, b, WHITE)
		c.vline(7, a + 3, b - 2, WHITE)
		c.vline(w - 8, a + 3, b - 2, WHITE)
		for k in range(3):
			for (x, y) in ((7 + k, a + 2 - k), (w - 8 - k, a + 2 - k), (7 + k, b - 2 + k), (w - 8 - k, b - 2 + k)):
				c.dot(x, y, WHITE)
	cx = col(VAN_LEN * 0.5)
	c.text_centred('FLOWERS', cx, y0 + 8, WHITE, 5)
	c.text_centred('BY IRENE', cx, y0 + 47, WHITE, 3)
	c.hline(cx - 95, cx - 70, y0 + 57, WHITE)
	c.hline(cx + 70, cx + 95, y0 + 57, WHITE)
	for s in (-1, 1):
		bouquet(c, cx + s * 150, y0 + 22, WHITE, s)
	# The small print at the front: deliveries, a phone number nobody answers.
	fx = col(1.6)
	c.text_centred('WEDDINGS', fx, y0 + 18, WHITE, 1)
	c.text_centred('FUNERALS', fx, y0 + 28, WHITE, 1)
	c.text_centred('ALL OCCASIONS', fx, y0 + 38, WHITE, 1)
	c.text_centred('555-0199', col(VAN_LEN - 1.6), y0 + 28, WHITE, 1)
	c.text_centred('WE DELIVER', col(VAN_LEN - 1.6), y0 + 38, WHITE, 1)


def fbi_rear(c, top, sill, post):
	c.text_centred('FLOWERS', c.w // 2, c.h // 2 + 4, WHITE, 2)
	c.text_centred('BY IRENE', c.w // 2, c.h // 2 + 22, WHITE, 1)


BLACK_VAN = dict(van=0x1B1B1D, van_rail=0x2E2F32, van_seam=0x242427, rivet=0x2B2B2E, rail_edge=0x47494D, rail_low=0x101011, door_c=0x1D1D1F,
	roof=0x2A2A2C, roof_rib=0x222224)

FBI = dict(name='fbi', file='truck_fbi.png', body=INK, b_dark=INK_D, b_light=INK_L, b_shade=INK_S, upper=INK, u_dark=INK_D, u_light=INK_L,
	belt=None, seam=0x050505, print=0xBFBFBF, door=fbi_door, fairing=fbi_fairing, van_side=fbi_van, rear=fbi_rear, **BLACK_VAN)


# New Dominion Freight Line: white over green on the cab, the round ND badge (green, a gold ring), the silver van with its badge and
# slogan and the band of its divisions low along the side.

N_GREEN, N_DARK, N_LIGHT, N_SHADE = 0x0F6B47, 0x0A4D33, 0x2E8C63, 0x0C5A3C
N_WHITE, N_WHITE_D, N_GOLD = 0xF2F3F1, 0xC6CACA, 0xC9A227


def nd_badge(c, cx, cy, r, scale):
	"""The badge: a gold ring, white inside it, a green disc with ND in white, a gold ring round the letters."""
	disc(c, cx, cy, r, N_GOLD)
	disc(c, cx, cy, r - 1, WHITE)
	disc(c, cx, cy, r - 2.2, N_GREEN)
	ring(c, cx, cy, r * 0.62, r * 0.62 + 0.9, N_GOLD)
	c.text_centred('ND', cx + 1, int(cy - 3.5 * scale), WHITE, scale)


def nd_door(c, at, cx):
	y = at(0, L['belt'])[1] + 3
	for k, (t, cl) in enumerate((('NEW', WHITE), ('DOMINION', WHITE), ('FREIGHT', N_WHITE_D), ('LINE INC.', N_WHITE_D))):
		c.text_centred(t, cx, y + 8 * k, cl, 1)


def nd_fairing(c):
	nd_badge(c, c.w // 2, 21, 16, 1)


def nd_van(c, col, y0, y1, front_left):
	w = c.w
	bx = col(VAN_LEN - 5.2)
	cy = (y0 + y1) // 2 - 6
	nd_badge(c, bx, cy, 27, 2)
	# The slogan beside the badge, toward the rear, leaning.
	sx = col(VAN_LEN - 2.4)
	c.text_centred('Helping the world', sx, cy - 14, 0x3A3F44, 1, italic=3)
	c.text_centred('keep its word.', sx, cy - 3, 0x3A3F44, 1, italic=3)
	# The divisions' band low along the side.
	segs = (('ND.DOMESTIC', N_GREEN), ('ND.EXPEDITED', 0xC0272D), ('ND.PEOPLE', 0xD8333A), ('ND.GLOBAL', 0x23336B), ('ND.TECHNOLOGY', 0xC9A227))
	widths = [kit.text_size(t, 1)[0] + 8 for t, _ in segs]
	# Ending a metre short of the rear on either side, read left to right.
	x = col(VAN_LEN - 1.0) - sum(widths) if front_left else col(VAN_LEN - 1.0)
	y = y1 - 15
	for (t, cl), wd in zip(segs, widths):
		c.rect(x, y, x + wd, y + 11, cl)
		c.text(t, x + 4, y + 2, WHITE, 1)
		x += wd
	c.hline(x - sum(widths), x, y - 1, 0x9EA5AA)
	# The name small at the front, high.
	c.text_centred('NEW DOMINION', col(1.6), y0 + 6, N_GREEN, 1)
	c.text_centred('FREIGHT LINE', col(1.6), y0 + 15, N_GREEN, 1)


def nd_rear(c, top, sill, post):
	nd_badge(c, c.w // 2 - 22, top + 18, 11, 1)


SILVER_VAN = dict(van=0xE3E6E6, van_rail=0xB0B7BB, van_seam=0xC4C9CB, rivet=0xD5D9DA, rail_edge=0x98A0A5, rail_low=0x7C8489, door_c=0xDCE0E0,
	roof=0xD0D4D4, roof_rib=0xBABFC0)

NDFL = dict(name='ndfl', file='truck_ndfl.png', body=N_GREEN, b_dark=N_DARK, b_light=N_LIGHT, b_shade=N_SHADE, upper=N_WHITE,
	u_dark=N_WHITE_D, u_light=0xFFFFFF, belt=2.02, seam=0x7E8A86, print=WHITE, door=nd_door, fairing=nd_fairing, van_side=nd_van, rear=nd_rear,
	**SILVER_VAN)

# The order is the game's (TruckMesh.Liveries): a truck's livery is its index there.
LIVERIES = (WARP, SHOOPZ, FBI, NDFL)
L = WARP


def set_livery(lv):
	"""Makes lv the livery the painters read, and its paint the solid skins'."""
	global L
	L = lv
	for k in ('body', 'b_dark', 'upper', 'u_dark'):
		atlas.skins[k].solid = lv[k]


# ---------------------------------------------------------------- building the meshes

def mirror_x(f, *a):
	"""Calls f once for the left side and once mirrored for the right: f(sign)."""
	for s in (1, -1):
		f(s, *a)


def xs(s, a, b):
	"""x0, x1 of a span a..b on the side s (+1 left, -1 right)."""
	return (a, b) if s > 0 else (-b, -a)


def build_tractor():
	m = Mesh(atlas)
	S = atlas.skins
	# The cab.
	extrude_x(m, CAB, [(-CAB_HALF, 0.06), (-CAB_HALF + 0.06, 0), (CAB_HALF - 0.06, 0), (CAB_HALF, 0.06)],
		[S['cab_back'], S['cab_roof'], S['cab_header'], S['windshield'], S['body'], S['under']],
		S['cab_L'], S['cab_R'], fixed={5})
	# The hood and grille.
	extrude_x(m, HOOD, [(-HOOD_HALF, 0.07), (-HOOD_HALF + 0.07, 0), (HOOD_HALF - 0.07, 0), (HOOD_HALF, 0.07)],
		[None, S['body'], S['hood_top'], S['grille'], S['under']], S['body'], S['body'], fixed={0, 4})
	# The fenders round the front wheels.
	n = len(FENDER)
	for s in (1, -1):
		edges = [S['b_dark'], S['body'], S['body'], S['headlamp_L' if s > 0 else 'headlamp_R'], S['fender_low'], S['under']]
		edges += [S['liner']] * (n - 7) + [S['b_dark']]
		if s > 0:
			st = [(0.60, 0), (1.18, 0), (1.24, 0.06)]
			extrude_x(m, FENDER, st, edges, S['fender_L'], S['b_dark'], cap_rect=FENDER_BOX)
		else:
			st = [(-1.24, 0.06), (-1.18, 0), (-0.60, 0)]
			extrude_x(m, FENDER, st, edges, S['b_dark'], S['fender_R'], cap_rect=FENDER_BOX)
	# The bumper.
	extrude_x(m, BUMPER, [(-1.24, 0.05), (-1.18, 0), (1.18, 0), (1.24, 0.05)],
		[S['steel'], S['chrome'], S['chrome'], S['bumper'], S['chrome'], S['steel']], S['chrome'], S['chrome'])
	# The roof fairing and the cab extenders.
	extrude_x(m, FAIRING, [(-1.20, 0.18), (-1.04, 0), (1.04, 0), (1.20, 0.18)],
		[S['fairing_front'], S['upper'], S['u_dark'], None], S['fairing_side'], S['fairing_side'], fixed={2, 3})
	for s in (1, -1):
		x0, x1 = xs(s, 1.17, 1.23)
		box(m, x0, x1, 1.22, 3.86, 1.28, CAB_Z0, S['upper'])
	# Fuel tanks, steps.
	for s in (1, -1):
		cylinder(m, (s * 0.93, 0.74, TANK_Z), 'z', TANK_R, TANK_LEN, 12, S['tank'], S['tank_cap'], S['tank_cap'])
		x0, x1 = xs(s, 0.90, 1.22)
		box(m, x0, x1, 0.50, 0.56, 3.50, 3.94, S['deck'])
		box(m, x0, x1, 0.86, 0.92, 3.50, 3.94, S['deck'])
		x0, x1 = xs(s, 0.86, 0.90)
		box(m, x0, x1, 0.46, 1.05, 3.48, 3.96, S['frame'])
	# The frame, deck plate and fifth wheel.
	for s in (1, -1):
		x0, x1 = xs(s, 0.43, 0.53)
		box(m, x0, x1, 0.78, 1.08, -1.45, 5.30, S['frame'])
	box(m, -0.53, 0.53, 1.06, 1.10, 0.95, CAB_Z0, S['deck'])
	box(m, -0.55, 0.55, 1.00, 1.08, -0.45, 0.85, S['frame'])
	box(m, -0.62, 0.62, 1.08, 1.20, -0.45, 0.85, S['fifth'])
	# Axles: the front beam, the drive axles and their differentials.
	box(m, -0.95, 0.95, 0.45, 0.58, FRONT_AXLE - 0.05, FRONT_AXLE + 0.05, S['frame'])
	for z in (DRIVE_SPREAD, -DRIVE_SPREAD):
		box(m, -0.85, 0.85, 0.44, 0.60, z - 0.08, z + 0.08, S['frame'])
		box(m, -0.22, 0.22, 0.34, 0.70, z - 0.18, z + 0.18, S['frame'])
	# Mudflaps behind the tandem on their brackets, and the tail lamps' bar.
	for s in (1, -1):
		x0, x1 = xs(s, 0.66, 1.26)
		box(m, x0, x1, 0.20, 1.00, -1.22, -1.19, S['flap'])
		x0, x1 = xs(s, 0.53, 1.26)
		box(m, x0, x1, 1.00, 1.06, -1.25, -1.17, S['steel'])
	box(m, -0.62, 0.62, 0.80, 1.00, -1.47, -1.40, {'-z': S['tail_bar'], '+z': S['frame'], '+y': S['frame'], '-y': S['frame'], '+x': S['frame'], '-x': S['frame']})
	# Mirrors: west coast mirrors on their arms by the doors, convex ones on the fenders.
	for s in (1, -1):
		x0, x1 = xs(s, 1.40, 1.50)
		box(m, x0, x1, 2.05, 2.55, 3.60, 3.70, {'-z': S['mirror'], '+z': S['chrome'], '+x': S['chrome'], '-x': S['chrome'], '+y': S['chrome'], '-y': S['chrome']})
		for y in (2.08, 2.50):
			x0, x1 = xs(s, CAB_HALF, 1.42)
			box(m, x0, x1, y, y + 0.03, 3.63, 3.67, S['chrome'])
		x0, x1 = xs(s, 1.06, 1.20)
		box(m, x0, x1, 1.70, 1.86, 5.00, 5.07, {'+z': S['chrome'], '-z': S['mirror'], '+x': S['chrome'], '-x': S['chrome'], '+y': S['chrome'], '-y': S['chrome']})
		x0, x1 = xs(s, 1.12, 1.14)
		box(m, x0, x1, 1.42, 1.70, 5.02, 5.04, S['chrome'])
	return m


def build_trailer():
	m = Mesh(atlas)
	S = atlas.skins
	z0, z1 = VAN_FRONT - VAN_LEN, VAN_FRONT
	box(m, -HALF_W, HALF_W, VAN_FLOOR, VAN_TOP, z0, z1,
		{'+x': S['van_L'], '-x': S['van_R'], '+z': S['van_front'], '-z': S['van_rear'], '+y': S['van_top'], '-y': S['van_under']})
	# The floor's beams, the upper coupler.
	for s in (1, -1):
		x0, x1 = xs(s, 0.45, 0.55)
		box(m, x0, x1, 1.02, VAN_FLOOR, z0 + 0.25, z1 - 0.40, {k: S['frame'] for k in ('+x', '-x', '+z', '-z', '-y')})
	box(m, -0.9, 0.9, 1.20, VAN_FLOOR, -1.2, z1 - 0.05, {k: S['fifth'] for k in ('+x', '-x', '+z', '-z', '-y')})
	# Landing gear: two legs, their feet, the brace and the crank on the kerb side.
	for s in (1, -1):
		x0, x1 = xs(s, 0.80, 0.90)
		box(m, x0, x1, 0.22, 1.10, -2.10, -2.00, S['frame'])
		x0, x1 = xs(s, 0.74, 0.96)
		box(m, x0, x1, 0.12, 0.22, -2.18, -1.92, S['frame'])
	box(m, -0.80, 0.80, 0.55, 0.60, -2.08, -2.02, S['frame'])
	box(m, -1.08, -0.90, 0.95, 0.98, -2.07, -2.03, S['steel'])
	# The sliding tandem: its box, the axles.
	box(m, -0.55, 0.55, 0.92, 1.02, -14.25, -11.70, S['frame'])
	for z in TRAILER_AXLES:
		box(m, -0.85, 0.85, 0.45, 0.58, z - 0.06, z + 0.06, S['frame'])
		for s in (1, -1):
			x0, x1 = xs(s, 0.40, 0.55)
			box(m, x0, x1, 0.55, 0.95, z - 0.25, z + 0.25, S['frame'])
	# Mudflaps behind the rear axle; the rear impact guard and its posts.
	for s in (1, -1):
		x0, x1 = xs(s, 0.66, 1.26)
		box(m, x0, x1, 0.22, 1.00, -14.26, -14.23, S['flap'])
		x0, x1 = xs(s, 0.55, 1.26)
		box(m, x0, x1, 1.00, 1.05, -14.28, -14.21, S['steel'])
		x0, x1 = xs(s, 0.70, 0.78)
		box(m, x0, x1, 0.58, VAN_FLOOR, z0 + 0.10, z0 + 0.20, S['steel'])
	box(m, -1.12, 1.12, 0.42, 0.58, z0 + 0.02, z0 + 0.16, {'-z': S['icc'], '+z': S['steel'], '+y': S['steel'], '-y': S['steel'], '+x': S['steel'], '-x': S['steel']})
	return m


def build_wheel():
	m = Mesh(atlas)
	S = atlas.skins
	cylinder(m, (0, 0, 0), 'x', TYRE_R, TYRE_W, 16, S['tread'], S['wheel_face'], S['wheel_face'], phase=math.pi / 16)
	return m


def build():
	atlas.pack(1024)
	imgs = []
	for lv in LIVERIES:
		set_livery(lv)
		imgs.append(atlas.paint().copy())
	set_livery(WARP)
	return build_tractor(), build_trailer(), build_wheel(), imgs


def stats(name, m):
	P, N, UV, T = m.arrays()
	return '%s: %d vertices, %d triangles' % (name, len(P), len(T) // 3)


if __name__ == '__main__':
	tractor, trailer, wheel, imgs = build()
	for lv, img in zip(LIVERIES, imgs):
		tex_path = os.path.join(kit.REPO, 'OpenWorld', 'textures', lv['file'])
		Image.fromarray(img).save(tex_path)

	def pack(m):
		P, N, UV, T = m.arrays()
		r = lambda a: [round(float(v), 4) for v in a.ravel()]
		return {'pos': r(P), 'nrm': r(N), 'uv': [round(float(v), 5) for v in UV.ravel()], 'idx': [int(t) for t in T]}

	out = {
		'note': 'Written by tools/truck/truck.py. Metres, Y up, facing +Z, left = +X.',
		'tractor': pack(tractor), 'trailer': pack(trailer), 'wheel': pack(wheel),
		'tractor_wheels': TRACTOR_WHEELS, 'trailer_wheels': TRAILER_WHEELS,
		'kingpin': KINGPIN, 'tyre_r': TYRE_R, 'tyre_w': TYRE_W, 'half_w': HALF_W,
		'tractor_len': [-1.47, 5.66], 'trailer_len': [VAN_FRONT - VAN_LEN, VAN_FRONT], 'height': VAN_TOP,
		'atlas': [atlas.W, atlas.H],
	}
	json.dump(out, open(os.path.join(kit.HERE, 'truck.json'), 'w'), separators=(',', ':'))
	print(stats('tractor', tractor))
	print(stats('trailer', trailer))
	print(stats('wheel', wheel))
	print('atlas %d x %d, %d liveries -> OpenWorld/textures' % (atlas.W, atlas.H, len(LIVERIES)))
