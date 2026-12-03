using System;
using System.Collections.Generic;
using UnityEngine;

namespace HalfGripOpenWorld
{
	/// <summary>Tracks run from painted bays into their driving aisles and out to the road frontage.</summary>
	internal sealed class ParkingSnow
	{
		internal const double PileLength = 2.5 * Traffic.CarLength;
		internal const double PileWidth = 12;
		internal const double PileHeight = 11.25; // 2.5 times the car's roughly 4.5-unit height.
		private static readonly TerrainGrid Terrain = new TerrainGrid(0, 0, 0, null);
		private static readonly double[] EdgeOffsets = { 0, -5, 5, -10, 10, -15, 15 };
		private static readonly (double length, double width)[] PileSizes =
		{
			(PileLength, PileWidth), (24.5, PileWidth), (20, 10), (17, 8)
		};
		private readonly double ox, oz;
		private readonly List<Vector3> vertices = new List<Vector3>();
		private readonly List<Vector3> normals = new List<Vector3>();
		private readonly List<Vector2> uv = new List<Vector2>();
		private readonly List<int> triangles = new List<int>();
		private readonly List<Vector3> pileVertices = new List<Vector3>();
		private readonly List<float> pileGround = new List<float>();
		private readonly List<int> pileFaces = new List<int>();

		internal ParkingSnow(double ox, double oz)
		{
			this.ox = ox;
			this.oz = oz;
		}

		internal void Add(Town.Lot lot)
		{
			foreach (var site in PileSites(lot))
				AddPile(lot, site.u, site.v, site.along, site.across);
			var rng = new Rng(Noise.Mix(lot.Hash ^ 426UL));
			switch (lot.Kind)
			{
				case LotKind.CarPark: CarParkTracks(lot, rng); break;
				case LotKind.Shop:
				case LotKind.Retail: ShopTracks(lot, rng); break;
				case LotKind.Shoopz: ShoopzTracks(lot, rng); break;
			}
		}

		private void CarParkTracks(Town.Lot lot, Rng rng)
		{
			Town.CarParkRows(lot, out int aisles, out int per);
			for (int k = 0; k < aisles; k++)
			{
				double aisle = Town.CarParkAisleU(lot, k) + Town.CarParkUnit * 0.5;
				double bay = (Town.CarParkAisle + Town.CarParkBayLength) * 0.5;
				for (int i = 0; i < per; i++)
				{
					double v = Town.CarParkFront + Town.CarParkBay * (i + 0.5);
					foreach (int side in new[] { -1, 1 })
					{
						if (rng.Next() < 0.22) continue;
						double line = aisle + rng.Range(-2.8, 2.8);
						Path(lot, rng, (aisle + side * (bay + 3), v + rng.Range(-0.8, 0.8)),
							(line, v), (line, v - rng.Range(6.5, 12)));
					}
				}
				double exit = aisle * 0.65 + rng.Range(-4, 4);
				Path(lot, rng, (aisle, Town.CarParkFront + Town.CarParkBay * (per - 0.5)),
					(aisle, Town.CarParkFront - 2), (exit, 6), Mouth(lot, exit));
				if (rng.Next() < 0.4)
				{
					double cut = aisle + (k == 0 ? 1 : -1) * rng.Range(10, 14);
					Path(lot, rng, (aisle, Town.CarParkFront + 4), (aisle, Town.CarParkFront - 3), (cut, 3));
				}
			}
		}

		private void ShopTracks(Town.Lot lot, Rng rng)
		{
			bool retail = lot.Kind == LotKind.Retail;
			var bays = new List<(double u, double v, double nu, double nv)>();
			TrafficParking.Spaces(lot, bays);
			double half = lot.W * 0.5;
			foreach (var bay in bays)
			{
				if (rng.Next() < 0.2) continue;
				double aisle = (retail ? bay.v < 30 ? 7 : bay.v < 85 ? 55 : 103 : 4) + rng.Range(-1.2, 1.2);
				double side = bay.u < 0 ? -1 : 1;
				double turn = retail ? side : -side;
				Path(lot, rng, (bay.u + rng.Range(-0.7, 0.7), bay.v + bay.nv * 3),
					(bay.u, aisle), (bay.u + turn * rng.Range(6, 10), aisle));
			}
			if (!retail)
			{
				Path(lot, rng, (-half + 5, 4), (half - 5, 4 + rng.Range(-1.5, 1.5)));
				double exit = rng.Range(-4, 4);
				Path(lot, rng, (exit - 8, 5), (exit, 4), Mouth(lot, exit));
				return;
			}
			foreach (int side in new[] { -1, 1 })
			{
				double exit = side * (half - rng.Range(6.5, 8.5));
				foreach (double aisle in new[] { 7.0, 55.0, 107.0 })
				{
					double line = aisle + rng.Range(-1.8, 1.8);
					Path(lot, rng, (side * 6, line), (exit, line), (exit, line - 7));
				}
				Path(lot, rng, (exit, 107), (exit, 8), Mouth(lot, exit));
			}
			double cut = rng.Range(72, 92);
			Path(lot, rng, (-cut, 112), (cut, 119));
		}

		private void ShoopzTracks(Town.Lot lot, Rng rng)
		{
			for (int i = 0; i < Town.SpawnBays; i++)
			{
				if (rng.Next() < 0.18) continue;
				Town.SpawnBayLocal(i, out double u, out double v);
				double aisle = v - Town.ShoopzBayLength * 0.5 - rng.Range(6, 9);
				double side = u < 0 ? -1 : 1;
				Path(lot, rng, (u + rng.Range(-0.7, 0.7), v + 3), (u, aisle), (u + side * rng.Range(6, 10), aisle));
			}
			foreach (int side in new[] { -1, 1 })
			{
				double bypass = side * rng.Range(51, 54), exit = side * Town.ShoopzAccessU;
				foreach (double row in new[] { Town.ShoopzRowA, Town.ShoopzRowB })
				{
					double aisle = row - rng.Range(6, 9);
					Path(lot, rng, (side * 4, aisle), (bypass, aisle), (bypass, aisle - 8));
				}
				Path(lot, rng, (bypass, Town.ShoopzRowB - 9), (bypass, 11), (exit, 7), (exit, 0));
			}
			Path(lot, rng, (-43, 52), (39, 59));
		}

		internal static IEnumerable<(double u, double v, double along, double across)> PileSites(Town.Lot lot)
		{
			bool sideEdge = lot.Kind == LotKind.Shop;
			double preferred = lot.Kind switch
			{
				LotKind.CarPark or LotKind.Shoopz => 0,
				LotKind.Retail => -lot.W * 0.27,
				LotKind.Shop => 30.5,
				_ => double.NaN
			};
			if (double.IsNaN(preferred)) yield break;

			// Hold the inner toe in the unused strip and put the extra width beyond the paving.
			const double onPaving = 5.0;
			double half = lot.W * 0.5;
			foreach (var (length, width) in PileSizes)
			{
				foreach (double offset in EdgeOffsets)
				{
					double centre = preferred + offset, longRadius = length * 0.5, shortRadius = width * 0.5;
					if (sideEdge)
					{
						if (centre - longRadius < 11 || centre + longRadius > lot.D) continue;
						double sideU = half + shortRadius - onPaving;
						foreach (int side in new[] { -1, 1 })
						{
							if (!ClearSpill(lot, side * sideU, centre, shortRadius, longRadius)) continue;
							yield return (side * sideU, centre, shortRadius, longRadius);
							yield break;
						}
					}
					else
					{
						if (Math.Abs(centre) + longRadius > half - 0.5) continue;
						double rearV = lot.D + shortRadius - onPaving;
						if (!ClearSpill(lot, centre, rearV, longRadius, shortRadius)) continue;
						yield return (centre, rearV, longRadius, shortRadius);
						yield break;
					}
				}
			}

			// Larger lots have room beside the building past the parking. Tight lots get a proportionally smaller mound.
			if (lot.Kind == LotKind.Retail || lot.Kind == LotKind.Shoopz)
			{
				Town.Building(lot.Kind, out double buildingWidth, out double front, out double depth);
				double centre = front + depth * 0.5, length = PileLength;
				if (lot.Kind == LotKind.Shoopz)
				{
					// The fir and snowman stand by the front corners of the store.
					centre = front + depth * 0.75;
					length = 24.5;
				}
				yield return ((half + buildingWidth * 0.5) * 0.5, centre, PileWidth * 0.5, length * 0.5);
			}
			else if (sideEdge)
				yield return (-half + 2.8, 36.0, 2.5, 7.0);
			else
				yield return (0, lot.D - 2.8, 7.0, 2.5);
		}

		// Check the spill band across the whole footprint, including space between the mesh's outline vertices.
		internal static bool ClearSpill(Town.Lot lot, double u, double v, double along, double across)
		{
			int nu = (int)Math.Ceiling(along), nv = (int)Math.Ceiling(across);
			for (int i = 0; i <= nu; i++)
			{
				double a = u + along * (2.0 * i / nu - 1);
				for (int j = 0; j <= nv; j++)
				{
					double b = v + across * (2.0 * j / nv - 1);
					if (Math.Abs(a) <= lot.W * 0.5 && b <= lot.D) continue;
					Town.World(lot, a, b, out double x, out double z);
					if (!WorldGen.Inside(x, z) || !Network.Clear(x, z, -1, Network.Verge + 2) ||
						Town.Taken(x, z, 1, lot) || Parks.At(x, z) || Signs.Near(x, z, 2))
						return false;
					double y = Terrain.At(x, z) - Network.Lift;
					double water = Rivers.DrawnWater(x, z);
					if (!double.IsNaN(water) && y < water + 0.5) return false;
					double slope = Math.Abs(y - (Terrain.At(x + lot.Dz * 2, z - lot.Dx * 2) - Network.Lift)) * 0.5;
					Cover cover = LandUse.Classify(x, z, y, slope, out _);
					if (cover != Cover.Garden && cover != Cover.Grass && cover != Cover.Meadow && cover != Cover.Pasture)
						return false;
				}
			}
			return true;
		}

		internal sealed class PileMesh
		{
			internal (Vector3[] vertices, Vector3[] normals, Bounds bounds)[] Stages;
			internal int[] Faces;
		}

		internal PileMesh Piles()
		{
			if (pileFaces.Count == 0) return null;
			var stages = new (Vector3[], Vector3[], Bounds)[3];
			int[] faces = pileFaces.ToArray();
			for (int stage = 0; stage < stages.Length; stage++)
			{
				float scale = stage == 0 ? 0.42f : stage == 1 ? 0.70f : 1f;
				Vector3[] points = pileVertices.ToArray();
				var facing = new Vector3[points.Length];
				var bounds = new Bounds(points[0], Vector3.zero);
				for (int i = 0; i < points.Length; i++)
				{
					points[i].y = Mathf.Lerp(pileGround[i], points[i].y, scale);
					bounds.Encapsulate(points[i]);
				}
				for (int i = 0; i < faces.Length; i += 3)
				{
					int a = faces[i], b = faces[i + 1], c = faces[i + 2];
					Vector3 normal = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
					facing[a] += normal;
					facing[b] += normal;
					facing[c] += normal;
				}
				for (int i = 0; i < facing.Length; i++) facing[i].Normalize();
				stages[stage] = (points, facing, bounds);
			}
			return new PileMesh { Stages = stages, Faces = faces };
		}

		internal static int PileStage(double cover, int previous)
		{
			// A little overlap keeps the mesh and its collider from changing back and forth during a light shower.
			if (cover >= (previous == 3 ? 0.60 : 0.65)) return 3;
			if (cover >= (previous >= 2 ? 0.34 : 0.39)) return 2;
			return cover >= (previous >= 1 ? 0.14 : 0.18) ? 1 : 0;
		}

		private void AddPile(Town.Lot lot, double u, double v, double along, double across)
		{
			const int sides = 12;
			int start = pileVertices.Count;
			var rng = new Rng(Noise.Mix(lot.Hash ^ (ulong)(long)(u * 103 + v * 211)));
			double height = PileHeight * Math.Min(1, 2 * Math.Min(along, across) / PileWidth);
			void Point(double x, double z, double rise)
			{
				Town.World(lot, x, z, out double px, out double pz);
				bool onPaving = Math.Abs(x) <= lot.W * 0.5 && z <= lot.D;
				double ground = onPaving ? Town.Surface(lot, x) + Network.Lift : Terrain.At(px, pz);
				float floor = (float)(ground - 0.18);
				pileGround.Add(floor);
				pileVertices.Add(new Vector3((float)(px - ox), floor + (float)rise, (float)(pz - oz)));
			}
			for (int i = 0; i < sides; i++)
			{
				double a = i * (2 * DetMath.Pi / sides);
				double edge = i % 3 == 0 ? 1 : rng.Range(0.82, 1.0);
				double x = DetMath.Cos(a) * along * edge, z = DetMath.Sin(a) * across * edge;
				Point(u + x, v + z, 0);
				Point(u + x * 0.55, v + z * 0.55, height * rng.Range(0.40, 0.66));
			}
			int top = pileVertices.Count;
			Point(u + along * 0.13, v - across * 0.05, height);
			for (int i = 0; i < sides; i++)
			{
				int a = start + i * 2, b = start + (i + 1) % sides * 2;
				pileFaces.Add(a);
				pileFaces.Add(a + 1);
				pileFaces.Add(b);
				pileFaces.Add(b);
				pileFaces.Add(a + 1);
				pileFaces.Add(b + 1);
				pileFaces.Add(a + 1);
				pileFaces.Add(top);
				pileFaces.Add(b + 1);
			}
		}

		private static (double u, double v) Mouth(Town.Lot lot, double u)
		{
			// Stop inside the apron where it meets the verge. A pair of tyres spans about five units across its lip.
			double edge = Math.Max(Town.Foot(lot, u), Math.Max(Town.Foot(lot, u - 3), Town.Foot(lot, u + 3)));
			return (u, Math.Min(0, edge + 0.8));
		}

		private void Path(Town.Lot lot, Rng rng, params (double u, double v)[] route)
		{
			float spacing = (float)rng.Range(1.72, 2.2), tread = (float)rng.Range(0.45, 0.72);
			Vector2[] points = Array.ConvertAll(route, p => new Vector2((float)p.u, (float)p.v));
			var curve = new List<Vector2> { points[0] };
			for (int i = 1; i < points.Length - 1; i++)
			{
				Vector2 corner = points[i], before = points[i - 1] - corner, after = points[i + 1] - corner;
				float trim = i == 1 && i == points.Length - 2 ? 0.85f : 0.5f;
				float round = Math.Min(7f, Math.Min(before.magnitude, after.magnitude) * trim);
				Vector2 a = corner + before.normalized * round, b = corner + after.normalized * round;
				for (int k = 0; k <= 4; k++)
				{
					float t = k / 4f;
					curve.Add(Vector2.Lerp(Vector2.Lerp(a, corner, t), Vector2.Lerp(corner, b, t), t));
				}
			}
			curve.Add(points[points.Length - 1]);
			Taper(curve, 0, 1);
			Taper(curve, curve.Count - 1, -1);

			Vector3 facing = new Vector3((float)(-lot.Dx * lot.Grade), 1, (float)(-lot.Dz * lot.Grade)).normalized;
			for (int wheel = -1; wheel <= 1; wheel += 2)
			{
				int start = vertices.Count;
				float distance = 0;
				for (int i = 0; i < curve.Count; i++)
				{
					Vector2 p = curve[i];
					int before = Math.Max(0, i - 1), after = Math.Min(curve.Count - 1, i + 1);
					Vector2 forward = ((curve[after] - p).normalized + (p - curve[before]).normalized).normalized;
					Vector2 across = new Vector2(-forward.y, forward.x);
					if (i > 0) distance += Vector2.Distance(p, curve[before]);
					// Narrow at the bay and where the branch joins the aisle so the ends blend into the snow.
					float width = i == 0 || i == curve.Count - 1 ? 0.03f : tread;
					for (int side = -1; side <= 1; side += 2)
					{
						Vector2 edge = p + across * (spacing * wheel + width * side);
						Town.World(lot, edge.x, edge.y, out double x, out double z);
						vertices.Add(new Vector3((float)(x - ox), (float)(Town.Surface(lot, edge.x) + Network.Lift + 0.035), (float)(z - oz)));
						normals.Add(facing);
						uv.Add(new Vector2(side < 0 ? 0 : 1, distance / 9f));
					}
					if (i == 0) continue;
					int a = start + i * 2;
					triangles.Add(a - 2);
					triangles.Add(a - 1);
					triangles.Add(a);
					triangles.Add(a);
					triangles.Add(a - 1);
					triangles.Add(a + 1);
				}
			}
		}

		private static void Taper(List<Vector2> points, int end, int step)
		{
			Vector2 inward = points[end + step] - points[end];
			if (inward.sqrMagnitude > 1f)
				points.Insert(step > 0 ? end + 1 : end, points[end] + inward.normalized * 0.8f);
		}

		internal RoadMeshData Mesh() => triangles.Count == 0 ? null : new RoadMeshData
		{
			Vertices = vertices.ToArray(),
			Normals = normals.ToArray(),
			Uv = uv.ToArray(),
			Triangles = new[] { triangles.ToArray() }
		};

		internal static Material Material(Shader shader)
		{
			Texture2D texture = new Texture2D(16, 32, TextureFormat.RGBA32, true)
			{
				name = "OpenWorld Parking Tyre Tracks",
				wrapModeU = TextureWrapMode.Clamp,
				wrapModeV = TextureWrapMode.Repeat,
				filterMode = FilterMode.Bilinear,
				hideFlags = HideFlags.HideAndDontSave
			};
			Color32[] pixels = new Color32[texture.width * texture.height];
			for (int y = 0; y < texture.height; y++)
			{
				for (int x = 0; x < texture.width; x++)
				{
					double edge = Math.Abs((x + 0.5) / texture.width * 2 - 1);
					double grain = (Noise.Mix((ulong)(x + y * texture.width + 9)) >> 56) / 255.0;
					byte alpha = (byte)(150 * (0.55 + grain * 0.45) * (1 - Noise.Step(0.28, 0.96, edge)));
					pixels[x + y * texture.width] = new Color32(73, 75, 80, alpha);
				}
			}
			texture.SetPixels32(pixels);
			texture.Apply(true, true);

			var material = new Material(shader) { name = texture.name, hideFlags = HideFlags.HideAndDontSave };
			material.mainTexture = texture;
			if (material.HasProperty("_Surface"))
			{
				material.SetFloat("_Surface", 1);
				material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
				material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
				material.SetFloat("_ZWrite", 0);
				material.SetFloat("_Smoothness", 0);
				material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
				material.SetOverrideTag("RenderType", "Transparent");
			}
			material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
			material.SetShaderPassEnabled("ShadowCaster", false);
			return material;
		}
	}
}
