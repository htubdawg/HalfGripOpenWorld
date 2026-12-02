using System;
using System.Collections.Generic;
using UnityEngine;

namespace HalfGripOpenWorld
{
	/// <summary>Tracks run from painted bays into their driving aisles and out to the road frontage.</summary>
	internal sealed class ParkingSnow
	{
		private readonly double ox, oz;
		private readonly List<Vector3> vertices = new List<Vector3>();
		private readonly List<Vector3> normals = new List<Vector3>();
		private readonly List<Vector2> uv = new List<Vector2>();
		private readonly List<int> triangles = new List<int>();

		internal ParkingSnow(double ox, double oz)
		{
			this.ox = ox;
			this.oz = oz;
		}

		internal void Add(Town.Lot lot)
		{
			if (lot.Kind == LotKind.CarPark)
			{
				Town.CarParkRows(lot, out int aisles, out int per);
				for (int k = 0; k < aisles; k++)
				{
					double aisle = Town.CarParkAisleU(lot, k) + Town.CarParkUnit * 0.5;
					for (int i = 0; i < per; i++)
					{
						double v = Town.CarParkFront + Town.CarParkBay * (i + 0.5);
						double turn = 8.0 + 2 * Town.Unit(lot.Hash, i + k * per);
						double bay = (Town.CarParkAisle + Town.CarParkBayLength) * 0.5;
						Path(lot, (aisle - bay - 3, v), (aisle, v), (aisle, v - turn));
						Path(lot, (aisle + bay + 3, v), (aisle, v), (aisle, v - turn));
					}
					double exit = aisle * 0.55;
					Path(lot, (aisle, Town.CarParkFront + Town.CarParkBay * (per - 0.5)),
						(aisle, Town.CarParkFront * 0.55), (exit, 5), Mouth(lot, exit));
				}
			}
			else if (lot.Kind == LotKind.Shop || lot.Kind == LotKind.Retail)
			{
				var bays = new List<(double u, double v, double nu, double nv)>();
				TrafficParking.Spaces(lot, bays);
				double half = lot.W * 0.5;
				foreach (var bay in bays)
				{
					double aisle = lot.Kind == LotKind.Shop ? 4 : bay.v < 30 ? 7 : bay.v < 85 ? 55 : 103;
					double side = bay.u < 0 ? -1 : 1;
					double turn = lot.Kind == LotKind.Shop ? -side : side;
					Path(lot, (bay.u, bay.v + bay.nv * 3), (bay.u, aisle), (bay.u + turn * 8, aisle));
				}
				if (lot.Kind == LotKind.Shop)
				{
					Path(lot, (-half + 5, 4), (half - 5, 4));
					Path(lot, (-7, 4), (0, 4), Mouth(lot, 0));
				}
				else
				{
					foreach (double side in new[] { -1.0, 1.0 })
					{
						double exit = side * (half - 7);
						foreach (double aisle in new[] { 7.0, 55.0, 103.0 })
							Path(lot, (side * 6, aisle), (exit, aisle), (exit, aisle - 7));
						Path(lot, (exit, 100), (exit, 8), Mouth(lot, exit));
					}
				}
			}
			else if (lot.Kind == LotKind.Shoopz)
			{
				for (int i = 0; i < Town.SpawnBays; i++)
				{
					Town.SpawnBayLocal(i, out double u, out double v);
					double aisle = v - Town.ShoopzBayLength * 0.5 - 7;
					double side = u < 0 ? -1 : 1;
					Path(lot, (u, v + 3), (u, aisle), (u + side * 8, aisle));
				}
				foreach (double side in new[] { -1.0, 1.0 })
				{
					double bypass = side * 52, exit = side * 38;
					foreach (double row in new[] { Town.ShoopzRowA, Town.ShoopzRowB })
						Path(lot, (side * 4, row - 7), (bypass, row - 7), (bypass, row - 15));
					Path(lot, (bypass, Town.ShoopzRowB - 9), (bypass, 15), (exit, 7), Mouth(lot, exit));
				}
			}
		}

		private static (double u, double v) Mouth(Town.Lot lot, double u)
		{
			// Stop inside the apron where it meets the verge. A pair of tyres spans about five units across its lip.
			double edge = Math.Max(Town.Foot(lot, u), Math.Max(Town.Foot(lot, u - 3), Town.Foot(lot, u + 3)));
			return (u, Math.Min(0, edge + 0.8));
		}

		private void Path(Town.Lot lot, params (double u, double v)[] route)
		{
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
					float width = i == 0 || i == curve.Count - 1 ? 0.03f : 0.62f;
					for (int side = -1; side <= 1; side += 2)
					{
						Vector2 edge = p + across * (2.0f * wheel + width * side);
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
