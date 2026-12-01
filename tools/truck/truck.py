"""The tractor trailer: a day-cab tractor (set-forward front axle, tandem drive axles, roof fairing) and a 53-foot dry van, box-modelled
low poly and painted as pixel-art skins on one atlas, the way the world's own textures are (point filtered, a texel about 2.5 to 5 cm).

python3 truck.py      writes truck.json (the meshes, the wheels' places) and OpenWorld/textures/truck.png (the atlas)

Model frame as the deer's: metres, Y up, facing +Z, the vehicle's left (the driver's side) = +X. The tractor's origin is on the ground
under the middle of its drive tandem (where it turns about); the trailer's on the ground under its kingpin. Coupled, the trailer's
origin sits at the tractor's KINGPIN. The wheels are one mesh (a tyre and its rim, its axle along X, centred on its origin) placed at
each of TRACTOR_WHEELS and TRAILER_WHEELS, so they can turn and steer.

The fleet's name is a parody, as Shoopz is (FLEET, SLOGAN, HOME)."""
import json, math, os, sys
import numpy as np
from PIL import Image
import kit
from kit import Atlas, Mesh, box, extrude_x, cylinder, rgb

FLEET = 'WARP'
SLOGAN = ('SHIP THE', 'WARP', 'WAY!')
HOME = 'TRUCKING'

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


for n, c in (('green', GREEN), ('g_dark', G_DARK), ('under', 0x1F2022), ('liner', BLACK), ('chrome', CHROME), ('steel', STEEL),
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

	c.a[:, :] = rgb(GREEN)
	c.noise(3, 11)
	# A highlight along the roof's edge, a shade along the bottom.
	rect(CAB_Z0, 2.90, 3.45, 2.95, G_LIGHT)
	rect(CAB_Z0, CAB_Y0, CAB_Z1, 1.10, G_DARK)
	# The door: its seam, the window with the front corner cut, the handle.
	dz0, dz1, dy0, dy1 = 2.28, 3.56, 1.12, 2.86
	(x0, y0), (x1, y1) = at(dz0, dy1), at(dz1, dy0)
	c.frame(min(x0, x1), y0, max(x0, x1) + 1, y1 + 1, G_DARK)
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
	rect(2.47, 1.94, 2.62, 1.95, G_DARK)
	# The fleet's name on the door, white, and the trade under it.
	cx = at((dz0 + dz1) / 2, 0)[0]
	c.text_centred(FLEET, cx, at(0, 1.86)[1], WHITE, 2, italic=3, shadow=G_DARK)
	c.text_centred(HOME, cx, at(0, 1.43)[1], WHITE, 1)
	# The cowl's small print (registration numbers), suggested.
	for i, ln in enumerate((7, 9, 8)):
		zf = 3.95 if True else 0
		yy = 1.78 - 0.07 * i
		for k in range(ln):
			if (k * 7 + i * 3) % 5 != 0:
				x, y = at(3.92 - 0.025 * k, yy)
				c.dot(x, y, WHITE)
	# A grab handle behind the door.
	rect(1.90, 1.35, 1.93, 2.45, CHROME)
	# The door's lower step seam.
	rect(2.28, 1.20, 3.56, 1.215, G_DARK)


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
	c.a[:, :] = rgb(G_DARK)
	c.rect(0, 0, c.w, 2, GREEN)
	for k in range(5):
		x = c.w // 2 + (k - 2) * 8
		c.rect(x - 1, 4, x + 2, 7, AMBER)
		c.dot(x, 4, AMBER_L)


@skin('cab_roof', 2.44, 1.70, 10)
def cab_roof(c):
	c.a[:, :] = rgb(GREEN)
	c.noise(3, 5)


@skin('cab_back', 2.44, 1.90, 10)
def cab_back(c):
	c.a[:, :] = rgb(G_DARK)
	# The back window.
	c.rect(9, 3, 15, 7, GLASS_D)
	c.noise(2, 6)


# ---------------------------------------------------------------- the hood, grille and fenders

HOOD = [(CAB_Z1, 0.78), (CAB_Z1, 1.86), (4.25, 1.86), (5.28, 1.64), (5.40, 0.78)]
HOOD_HALF = 0.64


@skin('hood_top', 2 * HOOD_HALF, math.hypot(1.03, 0.22), 30)
def hood_top(c):
	c.a[:, :] = rgb(GREEN)
	c.noise(3, 7)
	# The hood's crease lines either side of its crown.
	for x in (5, c.w - 6):
		c.vline(x, 0, c.h, G_SHADE)
	c.rect(c.w // 2 - 1, 0, c.w // 2 + 1, c.h, G_LIGHT)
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
	c.a[:, :] = rgb(GREEN)
	c.noise(3, 9 if front_left else 10)
	for row in range(c.h):
		for col in range(c.w):
			z = (z1 - (col + 0.5) / P) if front_left else (z0 + (col + 0.5) / P)
			y = y1 - (row + 0.5) / P
			d = math.hypot(z - ARCH_C[0], y - ARCH_C[1])
			if d < ARCH_R + 0.06:
				c.a[row, col] = rgb(BLACK)
			elif y > 1.37:
				c.a[row, col] = rgb(G_LIGHT)

	def at(z, y):
		col = (z1 - z) * P if front_left else (z - z0) * P
		return int(col), int((y1 - y) * P)

	x, y = at(5.30, 1.06)
	c.rect(x - 2, y - 1, x + 2, y + 1, AMBER)


skin('fender_L', FENDER_BOX[2] - FENDER_BOX[0], FENDER_BOX[3] - FENDER_BOX[1], 30)(lambda c: fender_side(c, True))
skin('fender_R', FENDER_BOX[2] - FENDER_BOX[0], FENDER_BOX[3] - FENDER_BOX[1], 30)(lambda c: fender_side(c, False))


def headlamp(c, outer_right):
	w, h = c.w, c.h
	c.a[:, :] = rgb(GREEN)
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
	c.a[:, :] = rgb(GREEN)
	c.noise(3, 21)
	c.text_centred(FLEET, c.w // 2, 10, WHITE, 3, italic=3, shadow=G_DARK)
	# A row of amber clearance lights along its foot.
	for k in range(5):
		x = c.w // 2 + (k - 2) * 7
		c.rect(x - 1, c.h - 7, x + 2, c.h - 5, AMBER)
		c.dot(x, c.h - 7, AMBER_L)
	c.hline(0, c.w, 0, G_LIGHT)


@skin('fairing_side', 0.86 + 0.78, 0.97, 20)
def fairing_side(c):
	c.a[:, :] = rgb(GREEN)
	c.noise(3, 23)
	c.hline(0, c.w, 0, G_LIGHT)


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
	c.a[:, :] = rgb(VAN)
	c.noise(2, 31 if front_left else 32)

	def col(z):
		"""z along the van from its front (0) to its rear (VAN_LEN)."""
		return int(round(z * P)) if front_left else int(round((VAN_LEN - z) * P))

	# Posts every 1.22 metres (4 feet), a rivet column each.
	n = int(VAN_LEN / 1.22)
	for i in range(1, n + 1):
		x = col(i * VAN_LEN / (n + 1))
		c.vline(x, 4, h - 9, VAN_SEAM)
		for y in range(6, h - 10, 3):
			c.dot(x + 1, y, 0xD8DBDB)
	# Rails: top 0.12, bottom 0.30.
	c.rect(0, 0, w, int(0.12 * P), VAN_RAIL)
	c.hline(0, w, int(0.12 * P), 0x9CA3A7)
	yb = h - int(0.30 * P)
	c.rect(0, yb, w, h, VAN_RAIL)
	c.hline(0, w, yb, 0x9CA3A7)
	c.hline(0, w, h - 1, 0x80878C)
	# Conspicuity tape: red and white, 0.30 metre each, along the bottom rail.
	ty = yb + int(0.11 * P)
	for k in range(int(VAN_LEN / 0.6) + 1):
		x0 = col(k * 0.6)
		x1 = col(k * 0.6 + 0.3)
		x2 = col(k * 0.6 + 0.6)
		c.rect(min(x0, x1), ty, max(x0, x1), ty + 3, RED)
		c.rect(min(x1, x2), ty, max(x1, x2), ty + 3, WHITE)
	# Corner posts.
	c.rect(0, 0, 3, h, VAN_RAIL)
	c.rect(w - 3, 0, w, h, VAN_RAIL)
	# Marker lamps: amber at the front and middle, red at the rear.
	for z, cl in ((0.15, AMBER), (VAN_LEN / 2, AMBER), (VAN_LEN - 0.15, RED)):
		x = col(z)
		c.rect(x - 1, yb - 4, x + 2, yb - 1, cl)
		c.rect(x - 1, 4, x + 2, 6, cl)
	# The slogan, near the rear: SHIP THE / WARP / WAY!, leaning forward.
	cx = col(VAN_LEN - 3.1)
	y = 9
	for line, sc, cl in ((SLOGAN[0], 2, SLOGAN_G), (SLOGAN[1], 4, GREEN), (SLOGAN[2], 2, SLOGAN_G)):
		c.text_centred(line, cx, y, cl, sc, italic=3, shadow=0x0B4D3A if sc > 2 else None)
		y += 7 * sc + 4
	# The fleet's mark at the front top corner, small.
	c.text_centred(FLEET, col(1.1), 10, GREEN, 1)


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
	c.a[:, :] = rgb(VAN)
	c.noise(2, 41)
	c.rect(0, 0, w, 5, VAN_RAIL)
	c.rect(0, h - 10, w, h, VAN_RAIL)
	c.rect(0, 0, 4, h, VAN_RAIL)
	c.rect(w - 4, 0, w, h, VAN_RAIL)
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
	c.a[:, :] = rgb(0xE4E6E5)
	c.noise(2, 43)
	top, sill, post = 6, 12, 5
	c.rect(0, 0, w, top, VAN_RAIL)
	c.rect(0, h - sill, w, h, VAN_RAIL)
	c.rect(0, 0, post, h, VAN_RAIL)
	c.rect(w - post, 0, w, h, VAN_RAIL)
	c.vline(w // 2, top, h - sill, 0x9EA5AA)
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


@skin('van_top', 2 * HALF_W, VAN_LEN, 10)
def van_top(c):
	c.a[:, :] = rgb(0xD4D7D6)
	c.noise(2, 45)
	for y in range(0, c.h, 6):
		c.hline(0, c.w, y, 0xBDC1C1)
	c.rect(0, 0, 1, c.h, VAN_RAIL)
	c.rect(c.w - 1, 0, c.w, c.h, VAN_RAIL)


@skin('icc', 2.24, 0.16, 40)
def icc(c):
	c.a[:, :] = rgb(0x3A3D40)
	for x in range(0, c.w, 8):
		c.rect(x, 1, x + 4, c.h - 1, RED)
		c.rect(x + 4, 1, x + 8, c.h - 1, WHITE)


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
		[S['cab_back'], S['cab_roof'], S['cab_header'], S['windshield'], S['green'], S['under']],
		S['cab_L'], S['cab_R'], fixed={5})
	# The hood and grille.
	extrude_x(m, HOOD, [(-HOOD_HALF, 0.07), (-HOOD_HALF + 0.07, 0), (HOOD_HALF - 0.07, 0), (HOOD_HALF, 0.07)],
		[None, S['green'], S['hood_top'], S['grille'], S['under']], S['green'], S['green'], fixed={0, 4})
	# The fenders round the front wheels.
	n = len(FENDER)
	for s in (1, -1):
		edges = [S['g_dark'], S['green'], S['green'], S['headlamp_L' if s > 0 else 'headlamp_R'], S['fender_low'], S['under']]
		edges += [S['liner']] * (n - 7) + [S['g_dark']]
		if s > 0:
			st = [(0.60, 0), (1.18, 0), (1.24, 0.06)]
			extrude_x(m, FENDER, st, edges, S['fender_L'], S['g_dark'], cap_rect=FENDER_BOX)
		else:
			st = [(-1.24, 0.06), (-1.18, 0), (-0.60, 0)]
			extrude_x(m, FENDER, st, edges, S['g_dark'], S['fender_R'], cap_rect=FENDER_BOX)
	# The bumper.
	extrude_x(m, BUMPER, [(-1.24, 0.05), (-1.18, 0), (1.18, 0), (1.24, 0.05)],
		[S['steel'], S['chrome'], S['chrome'], S['bumper'], S['chrome'], S['steel']], S['chrome'], S['chrome'])
	# The roof fairing and the cab extenders.
	extrude_x(m, FAIRING, [(-1.20, 0.18), (-1.04, 0), (1.04, 0), (1.20, 0.18)],
		[S['fairing_front'], S['green'], S['g_dark'], None], S['fairing_side'], S['fairing_side'], fixed={2, 3})
	for s in (1, -1):
		x0, x1 = xs(s, 1.17, 1.23)
		box(m, x0, x1, 1.22, 3.86, 1.28, CAB_Z0, S['green'])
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
	img = atlas.paint()
	return build_tractor(), build_trailer(), build_wheel(), img


def stats(name, m):
	P, N, UV, T = m.arrays()
	return '%s: %d vertices, %d triangles' % (name, len(P), len(T) // 3)


if __name__ == '__main__':
	tractor, trailer, wheel, img = build()
	tex_path = os.path.join(kit.REPO, 'OpenWorld', 'textures', 'truck.png')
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
	print('atlas %d x %d -> %s' % (atlas.W, atlas.H, tex_path))
