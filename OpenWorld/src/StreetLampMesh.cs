using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfGripOpenWorld
{
	/// <summary>The high streets' year-round lanterns and their Christmas wreaths, ribbon and light strings.</summary>
	internal static class StreetLampMesh
	{
		private const double Spacing = 66.0, KerbOffset = 1.2;
		internal const float BaseRadius = 0.62f, PostHeight = 15.8f;

		internal static readonly Color[] Palette =
		{
			new Color32(42, 48, 46, 255), new Color32(91, 75, 48, 255),
			new Color32(21, 76, 42, 255), new Color32(45, 113, 58, 255),
			new Color32(191, 32, 47, 255), new Color32(135, 25, 39, 255),
		};
		internal const int Iron = 0, Pine = 2, Tips = 3, Red = 4;
		private const int Brass = 1, Fold = 5;

		internal sealed class Site
		{
			public double X, Z;
			public float Y;
			public Vector3 TowardRoad;
			public int Road, Piece, Side;

			// The sidewalk faces are owned by the tile containing the road piece's midpoint.
			internal (int x, int z) Tile(float size)
			{
				Network.Road road = Network.Roads[Road];
				return ((int)Math.Floor((road.X[Piece] + road.X[Piece + 1]) * 0.5 / size),
					(int)Math.Floor((road.Z[Piece] + road.Z[Piece + 1]) * 0.5 / size));
			}
		}

		/// <summary>Each lamp's foot, along the kerb on alternating sides, clear of crossings and entrances.</summary>
		internal static IEnumerable<Site> Sites()
		{
			var spans = new List<(double t0, double t1)>();
			var terrain = new TerrainGrid(0, 0, 0, null);
			var pavement = new RoadMesh.Mesher(0, 0, 1);
			for (int r = 0; r < Network.Roads.Count; r++)
			{
				Network.Road road = Network.Roads[r];
				if (road.Kind != RoadKind.Primary && road.Kind != RoadKind.Secondary) continue;
				double end = road.S[road.Count - 1];
				for (double s = Spacing * 0.5; s <= end - 10; s += Spacing * 0.5)
				{
					Network.Locate(road, s, out int piece, out double t);
					if (road.Bridge[piece] || road.Bridge[piece + 1]) continue;
					double mx = (road.X[piece] + road.X[piece + 1]) * 0.5, mz = (road.Z[piece] + road.Z[piece + 1]) * 0.5;
					Places.Place place = Places.At(mx, mz);
					if (place == null || !Plots.HighStreet(road.Kind, place, Distance(mx, mz, place.X, place.Z) / place.Radius)) continue;

					int side = s % Spacing == 0 ? 1 : -1;
					if (!RoadMesh.Sidewalk(road, piece, side)) continue;
					Network.EdgeSpans(road, piece, side, spans);
					if (!spans.Exists(span => t >= span.t0 && t <= span.t1)) continue;
					Network.Point(road, piece, t, side, KerbOffset, out double x, out double z, out _);
					if (Network.NearOther(x, z, r, 6) || Town.Fronting(x, z, 0, 2) || Town.Taken(x, z, 2)
						|| Signs.Near(x, z, 5, true) || SignalAhead.NearPole(x, z)) continue;

					RoadMesh.PavementSection(pavement, road, piece, t, side, terrain, out Vector3 inner, out Vector3 back, out _, out _, out _);
					float height = Mathf.Lerp(inner.y, back.y, (float)(KerbOffset / Network.Verge));
					yield return new Site
					{
						X = x, Z = z, Y = height, Road = r, Piece = piece, Side = side,
						TowardRoad = new Vector3(inner.x - back.x, 0, inner.z - back.z).normalized,
					};
				}
			}
		}

		private static double Distance(double x, double z, double otherX, double otherZ)
		{
			double dx = x - otherX, dz = z - otherZ;
			return Math.Sqrt(dx * dx + dz * dz);
		}

		internal static (SignalMesh.Builder body, SignalMesh.Builder lamps) Build(bool decorated)
		{
			var body = new SignalMesh.Builder();
			var lamps = new SignalMesh.Builder();
			if (decorated)
			{
				Wreath(body);
				// Local +Z points across the road. Turn the wreath toward traffic approaching along this kerb.
				for (int i = 0; i < body.V.Count; i++)
				{
					Vector3 vertex = body.V[i], normal = body.N[i];
					body.V[i] = new Vector3(-vertex.z, vertex.y, vertex.x);
					body.N[i] = new Vector3(-normal.z, normal.y, normal.x);
				}
				Spiral(body, lamps);
			}
			else
			{
				body.Tube(Vector3.down * 0.35f, Vector3.up * 0.45f, BaseRadius, BaseRadius, Uv(Iron));
				body.Tube(Vector3.zero, Vector3.up * 2.1f, 0.50f, 0.33f, Uv(Iron));
				body.Tube(Vector3.up * 2.1f, Vector3.up * 13.4f, 0.32f, 0.24f, Uv(Iron));
				body.Tube(Vector3.up * 12.9f, Vector3.up * 13.6f, 0.25f, 0.57f, Uv(Brass));
				lamps.Tube(Vector3.up * 13.56f, Vector3.up * 15.15f, 0.52f, 0.78f, Vector2.zero);
				body.Tube(Vector3.up * 15.1f, Vector3.up * 15.3f, 0.91f, 0.91f, Uv(Iron));
				body.Tube(Vector3.up * 15.29f, Vector3.up * PostHeight, 0.89f, 0.13f, Uv(Iron));
			}
			return (body, lamps);
		}

		internal static Vector2 Uv(int colour)
		{
			return new Vector2((colour + 0.5f) / Palette.Length, 0.5f);
		}

		private static void Wreath(SignalMesh.Builder body)
		{
			Vector3 centre = new Vector3(0, 11.4f, 0.50f);
			const int segments = 20, sides = 6;
			for (int i = 0; i < segments; i++)
			{
				float a = i * 2 * Mathf.PI / segments, b = (i + 1) * 2 * Mathf.PI / segments;
				for (int j = 0; j < sides; j++)
				{
					float c = j * 2 * Mathf.PI / sides, d = (j + 1) * 2 * Mathf.PI / sides;
					int next = (i + 1) % segments;
					Vector3 p = Branch(centre, a, c, i), q = Branch(centre, b, c, next);
					Vector3 r = Branch(centre, b, d, next), s = Branch(centre, a, d, i);
					float mid = (c + d) * 0.5f, around = (a + b) * 0.5f;
					Vector3 normal = new Vector3(Mathf.Cos(around) * Mathf.Cos(mid), Mathf.Sin(around) * Mathf.Cos(mid), Mathf.Sin(mid));
					body.Quad(p, q, r, s, normal, Uv((i + j) % 3 == 0 ? Tips : Pine));
				}
			}

			Vector3 knot = centre + new Vector3(0, 1.16f, 0.47f);
			for (int side = -1; side <= 1; side += 2)
			{
				Vector3 upper = knot + new Vector3(side * 0.62f, 0.36f, 0.04f);
				Vector3 lower = knot + new Vector3(side * 0.65f, -0.19f, 0.04f);
				Vector3 crease = knot + new Vector3(side * 0.35f, 0.06f, 0.22f);
				body.Tri(knot, upper, crease, Vector3.forward, Uv(Red));
				body.Tri(upper, lower, crease, Vector3.forward, Uv(Fold));
				body.Tri(lower, knot, crease, Vector3.forward, Uv(Red));
				body.Tri(knot, lower, upper, Vector3.back, Uv(Fold));
				Vector3 tail = knot + new Vector3(side * 0.12f, -0.17f, 0.03f);
				body.Quad(tail, tail + new Vector3(side * 0.20f, 0, 0),
					tail + new Vector3(side * 0.32f, -0.57f, 0.08f), tail + new Vector3(side * 0.08f, -0.63f, 0.09f), Vector3.forward, Uv(Red));
			}
			body.Box(knot, Vector3.right, Vector3.up, Vector3.forward, 0.16f, 0.14f, 0.1f, Uv(Red));
		}

		private static Vector3 Branch(Vector3 centre, float angle, float around, int index)
		{
			float radius = 0.99f + (0.24f + 0.045f * (index % 3)) * Mathf.Cos(around);
			return centre + new Vector3(radius * Mathf.Cos(angle), radius * Mathf.Sin(angle), 0.36f * Mathf.Sin(around));
		}

		private static void Spiral(SignalMesh.Builder body, SignalMesh.Builder lamps)
		{
			const int steps = 60;
			for (int i = 0; i < steps; i++)
			{
				Vector3 a = Wrap(i, steps, 0, 0.045f), b = Wrap(i + 1, steps, 0, 0.045f);
				Vector3 n = new Vector3(a.x + b.x, 0, a.z + b.z).normalized;
				Vector3 band = Vector3.up * 0.15f;
				body.Quad(a - band, b - band, b + band, a + band, n, Uv(i % 12 < 3 ? Fold : Red));

				Vector3 c = Wrap(i, steps, Mathf.PI, 0.037f), d = Wrap(i + 1, steps, Mathf.PI, 0.037f);
				n = new Vector3(c.x + d.x, 0, c.z + d.z).normalized;
				Vector3 wire = Vector3.up * 0.026f;
				body.Quad(c - wire, d - wire, d + wire, c + wire, n, Uv(Pine));
				if (i % 2 == 0)
				{
					Vector3 bulb = c + n * 0.045f;
					lamps.Box(bulb, Vector3.Cross(Vector3.up, n), Vector3.up, n, 0.086f, 0.11f, 0.08f, Vector2.zero);
				}
			}
		}

		private static Vector3 Wrap(int step, int steps, float phase, float offset)
		{
			float t = step / (float)steps, angle = t * 10 * Mathf.PI + phase;
			float radius = Mathf.Lerp(0.32f, 0.25f, t) + offset;
			return new Vector3(Mathf.Cos(angle) * radius, Mathf.Lerp(2.2f, 12.65f, t), Mathf.Sin(angle) * radius);
		}

		/// <summary>Two submeshes per tile, one for coloured surfaces and one for the shared emissive bulbs.</summary>
		internal static Mesh Batch(List<Site> sites, double x, double z, SignalMesh.Builder body, SignalMesh.Builder lamps, string name)
		{
			var vertices = new List<Vector3>();
			var normals = new List<Vector3>();
			var uv = new List<Vector2>();
			var bodyFaces = new List<int>();
			var lampFaces = new List<int>();
			foreach (Site site in sites)
			{
				var position = new Vector3((float)(site.X - x), site.Y, (float)(site.Z - z));
				Quaternion rotation = Quaternion.LookRotation(site.TowardRoad);
				Append(body, position, rotation, bodyFaces);
				Append(lamps, position, rotation, lampFaces);
			}

			Mesh mesh = new Mesh { name = name };
			if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
			mesh.SetVertices(vertices);
			mesh.SetNormals(normals);
			mesh.SetUVs(0, uv);
			mesh.subMeshCount = 2;
			mesh.SetTriangles(bodyFaces, 0);
			mesh.SetTriangles(lampFaces, 1);
			return mesh;

			void Append(SignalMesh.Builder part, Vector3 position, Quaternion rotation, List<int> faces)
			{
				int first = vertices.Count;
				foreach (int index in part.T) faces.Add(first + index);
				for (int i = 0; i < part.V.Count; i++)
				{
					vertices.Add(position + rotation * part.V[i]);
					normals.Add(rotation * part.N[i]);
				}
				uv.AddRange(part.Uv);
			}
		}
	}
}
