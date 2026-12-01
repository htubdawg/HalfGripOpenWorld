"""The generic parts of the truck's build: a flat-faced mesh builder, a texture atlas of pixel-art skins, the game's pixel font (read
from OpenWorld/src/Lettering.cs so the truck's lettering is the signs'), and a small software renderer for the previews.

Model frame as the deer's: metres, Y up, facing +Z, the vehicle's left (the driver's side) = +X, right-handed. Triangles wind
counter-clockwise seen from outside. Needs only numpy and Pillow."""
import math, os, re
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, '..', '..'))


def rgb(h):
	"""0xRRGGBB or '#rrggbb' to an (r, g, b) tuple."""
	if isinstance(h, str):
		h = int(h.lstrip('#'), 16)
	return ((h >> 16) & 255, (h >> 8) & 255, h & 255)


# ---------------------------------------------------------------- the pixel font

def load_font():
	"""The glyphs of Lettering.cs: char -> list of rows ('#' set), top first, 7 rows to the baseline."""
	src = open(os.path.join(REPO, 'OpenWorld', 'src', 'Lettering.cs'), encoding='utf-8').read()
	glyphs = {}
	for m in re.finditer(r"\('(\\'|\\u[0-9A-Fa-f]{4}|.)', \"([.#|]+)\"\)", src):
		c = m.group(1)
		if c == "\\'":
			c = "'"
		elif c.startswith('\\u'):
			c = chr(int(c[2:], 16))
		glyphs[c] = m.group(2).split('|')
	return glyphs


FONT = load_font()


def text_size(s, scale=1, gap=1, space=3):
	w = 0
	for i, c in enumerate(s):
		g = FONT.get(c)
		w += (space if g is None else len(g[0])) * scale
		if i < len(s) - 1:
			w += gap * scale
	return w, 7 * scale


# ---------------------------------------------------------------- skins and the atlas

class Canvas:
	"""A skin's pixels while it is painted: rows top first, (r, g, b). Helpers draw in pixels; to_px maps the skin's own physical
	coordinates (metres, s right and t up) to pixels."""

	def __init__(self, w, h, ppm, fill):
		self.w, self.h, self.ppm = w, h, ppm
		self.a = np.zeros((h, w, 3), np.uint8)
		self.a[:, :] = rgb(fill)

	def px(self, s, t):
		"""Metres from the skin's bottom left to a pixel (column, row)."""
		return int(math.floor(s * self.ppm)), int(math.floor(self.h - t * self.ppm))

	def rect(self, x0, y0, x1, y1, c):
		"""Pixels x0..x1-1, y0..y1-1 (rows from the top)."""
		x0, x1 = max(0, min(x0, x1)), min(self.w, max(x0, x1))
		y0, y1 = max(0, min(y0, y1)), min(self.h, max(y0, y1))
		if x1 > x0 and y1 > y0:
			self.a[y0:y1, x0:x1] = rgb(c)

	def mrect(self, s0, t0, s1, t1, c):
		"""A rectangle in metres (s right, t up from the bottom left)."""
		x0, y1 = self.px(s0, t0)
		x1, y0 = self.px(s1, t1)
		self.rect(x0, y0, x1, y1, c)

	def dot(self, x, y, c):
		if 0 <= x < self.w and 0 <= y < self.h:
			self.a[y, x] = rgb(c)

	def hline(self, x0, x1, y, c):
		self.rect(x0, y, x1, y + 1, c)

	def vline(self, x, y0, y1, c):
		self.rect(x, y0, x + 1, y1, c)

	def frame(self, x0, y0, x1, y1, c):
		self.hline(x0, x1, y0, c)
		self.hline(x0, x1, y1 - 1, c)
		self.vline(x0, y0, y1, c)
		self.vline(x1 - 1, y0, y1, c)

	def poly(self, pts, c):
		"""A filled polygon in pixel coordinates (centres sampled)."""
		ys = np.arange(self.h)[:, None] + 0.5
		xs = np.arange(self.w)[None, :] + 0.5
		inside = np.zeros((self.h, self.w), bool)
		n = len(pts)
		for i in range(n):
			(x0, y0), (x1, y1) = pts[i], pts[(i + 1) % n]
			if y0 == y1:
				continue
			cond = (ys >= min(y0, y1)) & (ys < max(y0, y1))
			xi = x0 + (ys - y0) * (x1 - x0) / (y1 - y0)
			inside ^= cond & (xs < xi)
		self.a[inside] = rgb(c)

	def text(self, s, x, y, c, scale=1, italic=0, shadow=None):
		"""Text with its top left at pixel (x, y); italic leans each row right by one pixel every <italic> rows from the baseline."""
		if shadow is not None:
			self.text(s, x + 1, y + 1, shadow, scale, italic)
		cx = x
		for i, ch in enumerate(s):
			g = FONT.get(ch)
			if g is None:
				cx += 3 * scale + scale
				continue
			for r, row in enumerate(g):
				# Italic leans a glyph row at a time, so each stays a clean run of pixels.
				ln = ((6 - r) * scale) // italic if italic else 0
				for k, bit in enumerate(row):
					if bit == '#':
						self.rect(cx + k * scale + ln, y + r * scale, cx + (k + 1) * scale + ln, y + (r + 1) * scale, c)
			cx += len(g[0]) * scale + scale

	def text_centred(self, s, cx, y, c, scale=1, italic=0, shadow=None):
		w, _ = text_size(s, scale)
		self.text(s, int(round(cx - w / 2)), y, c, scale, italic, shadow)

	def noise(self, amount, seed, mask=None):
		"""A little texel-to-texel variation, as the world's own textures have (fixed seed, so builds repeat)."""
		r = np.random.default_rng(seed).integers(-amount, amount + 1, (self.h, self.w, 1))
		v = np.clip(self.a.astype(int) + r, 0, 255).astype(np.uint8)
		if mask is None:
			self.a = v
		else:
			self.a[mask] = v[mask]


class Skin:
	"""A rectangle of the atlas: its physical size (w_m by h_m metres at ppm pixels a metre) and where it went."""

	def __init__(self, name, w_m, h_m, ppm, painter, solid=None):
		self.name, self.w_m, self.h_m, self.ppm, self.painter, self.solid = name, w_m, h_m, ppm, painter, solid
		self.w = max(1, int(math.ceil(w_m * ppm)))
		self.h = max(1, int(math.ceil(h_m * ppm)))
		self.x = self.y = 0

	def uv(self, s, t, atlas):
		"""s, t in 0..1 over the skin (t up) to the atlas's UV (v up, as Unity's), kept half a texel inside its edge."""
		if self.solid is not None:
			s, t = 0.5, 0.5
		s = min(max(s, 0.0), 1.0)
		t = min(max(t, 0.0), 1.0)
		x = self.x + 0.5 + s * (self.w - 1)
		y = self.y + 0.5 + (1 - t) * (self.h - 1)
		return (x / atlas.W, 1 - y / atlas.H)


class Atlas:
	PAD = 2

	def __init__(self):
		self.skins = {}
		self.W = self.H = 0

	def add(self, name, w_m, h_m, painter, ppm=20):
		self.skins[name] = Skin(name, w_m, h_m, ppm, painter)
		return self.skins[name]

	def solid(self, name, colour):
		s = Skin(name, 0.2, 0.2, 20, None, solid=colour)
		s.w = s.h = 4
		self.skins[name] = s
		return s

	def __getitem__(self, name):
		return self.skins[name]

	def pack(self, width):
		"""Shelves, tallest first; the height rounded up to a power of two."""
		order = sorted(self.skins.values(), key=lambda k: (-k.h, -k.w, k.name))
		x = y = shelf = 0
		P = self.PAD
		for k in order:
			if x + k.w + 2 * P > width:
				x, y, shelf = 0, y + shelf, 0
			k.x, k.y = x + P, y + P
			x += k.w + 2 * P
			shelf = max(shelf, k.h + 2 * P)
		h = y + shelf
		H = 1
		while H < h:
			H *= 2
		self.W, self.H = width, H

	def paint(self):
		img = np.zeros((self.H, self.W, 3), np.uint8)
		# Unused texels a neutral grey: far off, the mipmaps average across a skin's padding into them.
		img[:, :] = (128, 130, 132)
		P = self.PAD
		for k in self.skins.values():
			if k.solid is not None:
				c = Canvas(k.w, k.h, k.ppm, k.solid)
			else:
				c = Canvas(k.w, k.h, k.ppm, 0x808080)
				k.painter(c)
			# The skin with its edge pixels carried out into the padding, so mipmaps and filtering never reach a neighbour.
			block = np.pad(c.a, ((P, P), (P, P), (0, 0)), mode='edge')
			img[k.y - P:k.y + k.h + P, k.x - P:k.x + k.w + P] = block
		self.image = img
		return img


# ---------------------------------------------------------------- the mesh

def _norm(v):
	n = np.linalg.norm(v)
	return v / n if n > 1e-12 else v


class Mesh:
	"""Every face its own vertices (flat normals) unless given smooth ones; one atlas."""

	def __init__(self, atlas):
		self.atlas = atlas
		self.P, self.N, self.UV, self.T = [], [], [], []

	def tri(self, a, b, c, uva, uvb, uvc, normals=None):
		a, b, c = np.asarray(a, float), np.asarray(b, float), np.asarray(c, float)
		n = _norm(np.cross(b - a, c - a))
		i = len(self.P)
		for p, uv, k in ((a, uva, 0), (b, uvb, 1), (c, uvc, 2)):
			self.P.append(p)
			self.N.append(n if normals is None else _norm(np.asarray(normals[k], float)))
			self.UV.append(uv)
		self.T += [i, i + 1, i + 2]

	def face(self, pts, uvs, out=None, normals=None):
		"""A convex or concave polygon in one plane, wound so its normal faces <out> (a direction) if given."""
		pts = [np.asarray(p, float) for p in pts]
		n = np.zeros(3)
		for i in range(len(pts)):
			n += np.cross(pts[i], pts[(i + 1) % len(pts)])
		if out is not None and np.dot(n, out) < 0:
			pts, uvs = pts[::-1], uvs[::-1]
			if normals is not None:
				normals = normals[::-1]
			n = -n
		for (i, j, k) in ear_clip(pts, n):
			self.tri(pts[i], pts[j], pts[k], uvs[i], uvs[j], uvs[k], None if normals is None else (normals[i], normals[j], normals[k]))

	def quad(self, a, b, c, d, skin, out=None, rect=(0, 0, 1, 1)):
		"""Corners bottom left, bottom right, top right, top left as seen from outside; the skin (or part of it, s0 t0 s1 t1) on it."""
		s0, t0, s1, t1 = rect
		A = self.atlas
		self.face([a, b, c, d], [skin.uv(s0, t0, A), skin.uv(s1, t0, A), skin.uv(s1, t1, A), skin.uv(s0, t1, A)], out)

	def merge(self, other):
		base = len(self.P)
		self.P += other.P
		self.N += other.N
		self.UV += other.UV
		self.T += [t + base for t in other.T]

	def arrays(self):
		return (np.array(self.P, float), np.array(self.N, float), np.array(self.UV, float), np.array(self.T, int))


def ear_clip(pts, n):
	"""Triangles (index triples) of a simple polygon whose winding gives normal n."""
	m = len(pts)
	if m == 3:
		return [(0, 1, 2)]
	n = _norm(n)
	# 2D frame in the polygon's plane.
	ax = _norm(np.cross(n, [0, 1, 0] if abs(n[1]) < 0.9 else [1, 0, 0]))
	ay = np.cross(n, ax)
	P2 = [(float(np.dot(p, ax)), float(np.dot(p, ay))) for p in pts]

	def cross(o, a, b):
		return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])

	idx = list(range(m))
	out = []
	guard = 0
	while len(idx) > 3 and guard < 10000:
		guard += 1
		found = False
		for k in range(len(idx)):
			i0, i1, i2 = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
			a, b, c = P2[i0], P2[i1], P2[i2]
			if cross(a, b, c) <= 1e-12:
				continue
			ok = True
			for j in idx:
				if j in (i0, i1, i2):
					continue
				p = P2[j]
				if cross(a, b, p) >= -1e-12 and cross(b, c, p) >= -1e-12 and cross(c, a, p) >= -1e-12:
					ok = False
					break
			if ok:
				out.append((i0, i1, i2))
				idx.pop(k)
				found = True
				break
		if not found:
			break
	if len(idx) == 3:
		out.append(tuple(idx))
	return out


# ---------------------------------------------------------------- primitives

def box(mesh, x0, x1, y0, y1, z0, z1, skins, rects=None):
	"""An axis-aligned box. skins: one skin, or a dict over '+x -x +y -y +z -z' (missing faces left out, e.g. hidden ones)."""
	if not isinstance(skins, dict):
		skins = {k: skins for k in ('+x', '-x', '+y', '-y', '+z', '-z')}
	rects = rects or {}
	F = {
		'+x': ((x1, y0, z1), (x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (1, 0, 0)),
		'-x': ((x0, y0, z0), (x0, y0, z1), (x0, y1, z1), (x0, y1, z0), (-1, 0, 0)),
		'+z': ((x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1), (0, 0, 1)),
		'-z': ((x1, y0, z0), (x0, y0, z0), (x0, y1, z0), (x1, y1, z0), (0, 0, -1)),
		'+y': ((x1, y1, z0), (x0, y1, z0), (x0, y1, z1), (x1, y1, z1), (0, 1, 0)),
		'-y': ((x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1), (0, -1, 0)),
	}
	for k, sk in skins.items():
		if sk is None:
			continue
		a, b, c, d, o = F[k]
		mesh.quad(a, b, c, d, sk, o, rects.get(k, (0, 0, 1, 1)))


def _offset(profile, ds):
	"""Each edge i (profile[i] to profile[i+1]) moved inward by ds[i]; the corners where the moved lines meet. The profile is
	counter-clockwise in (u, v)."""
	m = len(profile)
	lines = []
	for i in range(m):
		a, b = np.array(profile[i], float), np.array(profile[(i + 1) % m], float)
		d = _norm(b - a)
		inward = np.array([-d[1], d[0]])
		lines.append((a + inward * ds[i], d))
	out = []
	for i in range(m):
		(p0, d0), (p1, d1) = lines[i - 1], lines[i]
		den = d0[0] * d1[1] - d0[1] * d1[0]
		if abs(den) < 1e-9:
			out.append(p1)
		else:
			t = ((p1[0] - p0[0]) * d1[1] - (p1[1] - p0[1]) * d1[0]) / den
			out.append(p0 + d0 * t)
	return out


def extrude_x(mesh, profile, stations, edge_skins, cap_l, cap_r, fixed=(), cap_rect=None):
	"""A side profile (z, y) lofted across x through <stations> [(x, inset)...] (x rising): each edge's loft gets edge_skins[i]
	(None hides it), s across the whole width (left to right as seen from the face's front or, facing backwards, from behind) and t
	along the edge (bottom to top; a level edge front to back). Edges in <fixed> keep their place at an inset (a base that must stay
	on what it stands on). The two ends are the profile at the outer stations, the left (+x) with cap_l, the right with cap_r, mapped
	flat over the profile's box (cap_rect: (z0, y0, z1, y1) to map over instead)."""
	pr = [np.array(p, float) for p in profile]
	# Counter-clockwise in (u, v) = (z, y) means its normal is -x ... use (u, v) = (-z, y) seen from +x: make that CCW.
	area = 0
	for i in range(len(pr)):
		a, b = pr[i], pr[(i + 1) % len(pr)]
		area += (-a[0]) * b[1] - (-b[0]) * a[1]
	if area < 0:
		pr = pr[::-1]
		m = len(pr)
		# Edge i of the reversed list is edge (m - 2 - i) of the original.
		edge_skins = [edge_skins[(m - 2 - i) % m] for i in range(m)]
		fixed = {(m - 2 - f) % m for f in fixed}
	m = len(pr)
	fixed = set(fixed)
	uv2 = [np.array([-p[0], p[1]]) for p in pr]
	rings = []
	for (x, d) in stations:
		ds = [0 if i in fixed else d for i in range(m)]
		off = _offset(uv2, ds) if d > 0 else uv2
		rings.append([(x, float(o[1]), float(-o[0])) for o in off])
	xa, xb = stations[0][0], stations[-1][0]
	A = mesh.atlas
	cen = np.mean(np.array(pr), axis=0)
	for i in range(m):
		sk = edge_skins[i]
		if sk is None:
			continue
		p0, p1 = pr[i], pr[(i + 1) % m]
		# Edge direction for t: bottom to top; level: front (+z) to back.
		lo, hi = (p0, p1)
		if abs(p1[1] - p0[1]) < 1e-6:
			if p1[0] > p0[0]:
				lo, hi = p1, p0
		elif p1[1] < p0[1]:
			lo, hi = p1, p0
		ev = hi - lo
		L2 = float(np.dot(ev, ev))
		# Outward normal of the edge in (z, y).
		mid = (p0 + p1) / 2
		dd = _norm(p1 - p0)
		nrm = np.array([dd[1], -dd[0]])
		if np.dot(nrm, mid - cen) < 0:
			nrm = -nrm
		backwards = nrm[0] < -0.3

		def uv(pt):
			x, y, z = pt
			s = (x - xa) / (xb - xa)
			if backwards:
				s = 1 - s
			t = float(np.dot(np.array([z, y]) - lo, ev)) / L2 if L2 > 0 else 0
			return sk.uv(s, t, A)

		out = np.array([0.0, nrm[1], nrm[0]])
		for k in range(len(rings) - 1):
			a, b = rings[k][i], rings[k][(i + 1) % m]
			c, d = rings[k + 1][(i + 1) % m], rings[k + 1][i]
			# Outward includes the sideways lean at a chamfer.
			o = out.copy()
			if stations[k][1] != stations[k + 1][1]:
				o = o + np.array([(-1 if stations[k][1] > stations[k + 1][1] else 1), 0, 0]) * 0.5
			mesh.tri(*_wind([a, b, c], [uv(a), uv(b), uv(c)], o))
			mesh.tri(*_wind([a, c, d], [uv(a), uv(c), uv(d)], o))
	z0, y0, z1, y1 = cap_rect or (min(p[0] for p in pr), min(p[1] for p in pr), max(p[0] for p in pr), max(p[1] for p in pr))
	for ring, sk, side in ((rings[-1], cap_l, 1), (rings[0], cap_r, -1)):
		if sk is None:
			continue
		uvs = []
		for (x, y, z) in ring:
			s = (z1 - z) / (z1 - z0) if side > 0 else (z - z0) / (z1 - z0)
			uvs.append(sk.uv(s, (y - y0) / (y1 - y0), A))
		mesh.face(ring, uvs, (side, 0, 0))
	return rings


def _wind(pts, uvs, out):
	a, b, c = [np.asarray(p, float) for p in pts]
	n = np.cross(b - a, c - a)
	if np.dot(n, out) < 0:
		return (a, c, b, uvs[0], uvs[2], uvs[1])
	return (a, b, c, uvs[0], uvs[1], uvs[2])


def cylinder(mesh, centre, axis, r, length, segs, band, cap_a, cap_b, phase=0.0, band_turns=1.0, cap_r=None):
	"""A cylinder about <axis> ('x' or 'z') through <centre>, smooth round its side: the band skin round it (s round, band_turns
	times), t along the axis; the caps (the end at +axis is cap_a) mapped flat over a square of side 2 cap_r (default r)."""
	cx, cy, cz = centre
	A = mesh.atlas
	cap_r = cap_r or r

	def at(ang, h):
		c, s = math.cos(ang), math.sin(ang)
		if axis == 'x':
			return np.array([cx + h, cy + r * s, cz + r * c]), np.array([0, s, c])
		return np.array([cx + r * c, cy + r * s, cz + h]), np.array([c, s, 0])

	h0, h1 = -length / 2, length / 2
	for k in range(segs):
		a0 = phase + 2 * math.pi * k / segs
		a1 = phase + 2 * math.pi * (k + 1) / segs
		p00, n0 = at(a0, h0)
		p01, _ = at(a0, h1)
		p10, n1 = at(a1, h0)
		p11, _ = at(a1, h1)
		s0, s1 = band_turns * k / segs, band_turns * (k + 1) / segs
		s0, s1 = s0 - math.floor(s0), s1 - math.floor(s0)
		uvs = [band.uv(s0, 0, A), band.uv(s1, 0, A), band.uv(s1, 1, A), band.uv(s0, 1, A)]
		out = (n0 + n1) / 2
		quad = [p00, p10, p11, p01]
		nr = [n0, n1, n1, n0]
		a, b, c = quad[0], quad[1], quad[2]
		if np.dot(np.cross(b - a, c - a), out) < 0:
			quad, uvs, nr = quad[::-1], uvs[::-1], nr[::-1]
		mesh.tri(quad[0], quad[1], quad[2], uvs[0], uvs[1], uvs[2], (nr[0], nr[1], nr[2]))
		mesh.tri(quad[0], quad[2], quad[3], uvs[0], uvs[2], uvs[3], (nr[0], nr[2], nr[3]))
	for h, sk, sign in ((h1, cap_a, 1), (h0, cap_b, -1)):
		if sk is None:
			continue
		ring, uvs = [], []
		for k in range(segs):
			a = phase + 2 * math.pi * k / segs
			p, _ = at(a, h)
			ring.append(p)
			c, s = math.cos(a), math.sin(a)
			# Seen from outside the cap: for +x, right is -z; for -x, +z; for +z, +x; for -z, -x.
			if axis == 'x':
				u = -c * sign
			else:
				u = c * sign
			uvs.append(sk.uv(0.5 + 0.5 * u * r / cap_r, 0.5 + 0.5 * s * r / cap_r, A))
		o = (sign, 0, 0) if axis == 'x' else (0, 0, sign)
		mesh.face(ring, uvs, o)


# ---------------------------------------------------------------- the preview renderer

class Camera:
	def __init__(self, eye, target, fov=35, w=800, h=500):
		self.eye = np.asarray(eye, float)
		f = _norm(np.asarray(target, float) - self.eye)
		r = _norm(np.cross(f, [0, 1, 0]))
		u = np.cross(r, f)
		self.f, self.r, self.u = f, r, u
		self.w, self.h = w, h
		self.k = (h / 2) / math.tan(math.radians(fov) / 2)

	def project(self, P):
		d = P - self.eye
		z = d @ self.f
		x = d @ self.r
		y = d @ self.u
		return np.stack([self.w / 2 + self.k * x / z, self.h / 2 - self.k * y / z, z], axis=1)


def render(items, tex, cam, light=(-0.45, 0.8, 0.35), sky=(150, 185, 215), ground=(118, 124, 110), ss=2, cull=True):
	"""items: (P, N, UV, T) arrays already placed. Nearest texel, Lambert with an ambient, a z-buffer; ground plane at y = 0 shaded
	flat, with the vehicles' shadows dropped straight down along the light."""
	W, H = cam.w * ss, cam.h * ss
	cam = _scaled(cam, ss)
	img = np.zeros((H, W, 3), float)
	img[:, :] = sky
	zbuf = np.full((H, W), np.inf)
	L = _norm(np.asarray(light, float))
	th, tw = tex.shape[:2]
	# Ground: every pixel below the horizon whose ray meets y = 0.
	ys, xs = np.mgrid[0:H, 0:W]
	dx = (xs + 0.5 - W / 2) / cam.k
	dy = -(ys + 0.5 - H / 2) / cam.k
	D = cam.f[None, None, :] + dx[..., None] * cam.r[None, None, :] + dy[..., None] * cam.u[None, None, :]
	with np.errstate(divide='ignore', invalid='ignore'):
		tg = -cam.eye[1] / D[..., 1]
	hit = (tg > 0) & np.isfinite(tg)
	gp = cam.eye[None, None, :] + D * tg[..., None]
	img[hit] = ground
	zbuf[hit] = (D[hit] @ cam.f) * tg[hit]
	shadow_mask = np.zeros((H, W), bool)
	tris = list(items)
	# Shadows: each triangle's vertices dropped along -L onto y = 0, rasterized into the mask.
	for (P, N, UV, T) in tris:
		Ps = P - L[None, :] * (P[:, 1] / L[1])[:, None]
		S = cam.project(Ps)
		for t in range(0, len(T), 3):
			i, j, k = T[t], T[t + 1], T[t + 2]
			_fill_mask(shadow_mask, S[i], S[j], S[k])
	img[shadow_mask & hit] *= 0.62
	for (P, N, UV, T) in tris:
		S = cam.project(P)
		for t in range(0, len(T), 3):
			i, j, k = T[t], T[t + 1], T[t + 2]
			a, b, c = S[i], S[j], S[k]
			if min(a[2], b[2], c[2]) <= 0.05:
				continue
			area = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
			if cull and area >= 0:
				continue
			if area == 0:
				continue
			x0 = max(int(math.floor(min(a[0], b[0], c[0]))), 0)
			x1 = min(int(math.ceil(max(a[0], b[0], c[0]))), W - 1)
			y0 = max(int(math.floor(min(a[1], b[1], c[1]))), 0)
			y1 = min(int(math.ceil(max(a[1], b[1], c[1]))), H - 1)
			if x1 < x0 or y1 < y0:
				continue
			gy, gx = np.mgrid[y0:y1 + 1, x0:x1 + 1]
			px, py = gx + 0.5, gy + 0.5
			w0 = ((b[0] - px) * (c[1] - py) - (b[1] - py) * (c[0] - px)) / area
			w1 = ((c[0] - px) * (a[1] - py) - (c[1] - py) * (a[0] - px)) / area
			w2 = 1 - w0 - w1
			m = (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6)
			if not m.any():
				continue
			# Perspective-correct attributes.
			iz = w0 / a[2] + w1 / b[2] + w2 / c[2]
			z = 1 / iz
			sub = zbuf[y0:y1 + 1, x0:x1 + 1]
			m &= z < sub
			if not m.any():
				continue
			q0, q1, q2 = w0 / a[2] * z, w1 / b[2] * z, w2 / c[2] * z
			uv = q0[..., None] * UV[i] + q1[..., None] * UV[j] + q2[..., None] * UV[k]
			n = q0[..., None] * N[i] + q1[..., None] * N[j] + q2[..., None] * N[k]
			n /= np.linalg.norm(n, axis=-1, keepdims=True) + 1e-12
			tx = np.clip((uv[..., 0] * tw).astype(int), 0, tw - 1)
			ty = np.clip(((1 - uv[..., 1]) * th).astype(int), 0, th - 1)
			col = tex[ty, tx].astype(float)
			lam = np.clip(n @ L, 0, 1)
			shade = 0.42 + 0.20 * (0.5 + 0.5 * n[..., 1]) + 0.55 * lam
			col = col * shade[..., None]
			sub[m] = z[m]
			img[y0:y1 + 1, x0:x1 + 1][m] = col[m]
	img = np.clip(img, 0, 255)
	img = img.reshape(H // ss, ss, W // ss, ss, 3).mean(axis=(1, 3))
	return img.astype(np.uint8)


def _scaled(cam, ss):
	c = Camera.__new__(Camera)
	c.eye, c.f, c.r, c.u = cam.eye, cam.f, cam.r, cam.u
	c.w, c.h, c.k = cam.w * ss, cam.h * ss, cam.k * ss
	return c


def _fill_mask(mask, a, b, c):
	if min(a[2], b[2], c[2]) <= 0.05:
		return
	H, W = mask.shape
	area = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
	if area == 0:
		return
	x0 = max(int(math.floor(min(a[0], b[0], c[0]))), 0)
	x1 = min(int(math.ceil(max(a[0], b[0], c[0]))), W - 1)
	y0 = max(int(math.floor(min(a[1], b[1], c[1]))), 0)
	y1 = min(int(math.ceil(max(a[1], b[1], c[1]))), H - 1)
	if x1 < x0 or y1 < y0:
		return
	gy, gx = np.mgrid[y0:y1 + 1, x0:x1 + 1]
	px, py = gx + 0.5, gy + 0.5
	w0 = ((b[0] - px) * (c[1] - py) - (b[1] - py) * (c[0] - px)) / area
	w1 = ((c[0] - px) * (a[1] - py) - (c[1] - py) * (a[0] - px)) / area
	w2 = 1 - w0 - w1
	m = (w0 >= 0) & (w1 >= 0) & (w2 >= 0)
	mask[y0:y1 + 1, x0:x1 + 1] |= m


def save(img, path):
	Image.fromarray(img).save(path)
