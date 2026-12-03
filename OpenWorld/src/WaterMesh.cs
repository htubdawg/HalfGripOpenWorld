using System;
using System.Collections.Generic;
using UnityEngine;

namespace HalfGripOpenWorld
{
	/// <summary>
	/// One tile's water, worked out on a worker thread: the river channels that fall in the tile as ribbons, and the lake and sea
	/// surfaces as flat squares on their 100-unit cells (and one cell round them, under the shore, so no edge shows), clipped to the tile.
	/// </summary>
	internal static class WaterMesh
	{
		private static Dictionary<long, List<long>> pieces;
		private static readonly object gate = new object();

		internal static RoadMeshData Build(int tx, int tz, float tileSize, out RoadMeshData lakes)
		{
			Network.Ensure();
			double ox = tx * (double)tileSize, oz = tz * (double)tileSize;
			float lift = (float)Network.Lift;
			List<UnityEngine.Vector3> v = new List<UnityEngine.Vector3>();
			List<int> tris = new List<int>();

			List<long> mine;
			lock (gate)
			{
				if (pieces == null)
				{
					pieces = new Dictionary<long, List<long>>();
					for (int r = 0; r < Rivers.All.Count; r++)
					{
						Rivers.River river = Rivers.All[r];
						for (int i = 0; i + 1 < river.Count; i++)
						{
							long key = ((long)(int)Math.Floor((river.X[i] + river.X[i + 1]) * 0.5 / tileSize) << 32) | (uint)(int)Math.Floor((river.Z[i] + river.Z[i + 1]) * 0.5 / tileSize);
							if (!pieces.TryGetValue(key, out List<long> list))
							{
								list = new List<long>();
								pieces[key] = list;
							}
							list.Add(((long)r << 32) | (uint)i);
						}
					}
				}
				pieces.TryGetValue(((long)tx << 32) | (uint)tz, out mine);
			}
			if (mine != null)
			{
				foreach (long piece in mine)
				{
					Rivers.River river = Rivers.All[(int)(piece >> 32)];
					int i = (int)(uint)piece;
					int b = v.Count;
					for (int end = 0; end < 2; end++)
					{
						int k = i + end;
						int a0 = Math.Max(0, k - 1), a1 = Math.Min(river.Count - 1, k + 1);
						double dx = river.X[a1] - river.X[a0], dz = river.Z[a1] - river.Z[a0];
						double len = Math.Sqrt(dx * dx + dz * dz);
						double sx = len > 0.0 ? -dz / len : 1.0, sz = len > 0.0 ? dx / len : 0.0;
						double half = Rivers.Edge(river.Half[k]);
						float y = (float)river.W[k] + lift;
						v.Add(new UnityEngine.Vector3((float)(river.X[k] + sx * half - ox), y, (float)(river.Z[k] + sz * half - oz)));
						v.Add(new UnityEngine.Vector3((float)(river.X[k] - sx * half - ox), y, (float)(river.Z[k] - sz * half - oz)));
					}
					Up(tris, v, b, b + 2, b + 1);
					Up(tris, v, b + 1, b + 2, b + 3);
				}
			}

			// Preserve the drawn shoreline, splitting the inland quads from the rivers and sea so only they can freeze.
			List<Vector3> lakeVertices = null;
			List<int> lakeTris = null;
			double size = Rivers.GridSize;
			int i0 = (int)Math.Floor((ox - Rivers.GridMin) / size), i1 = (int)Math.Floor((ox + tileSize - Rivers.GridMin) / size);
			int j0 = (int)Math.Floor((oz - Rivers.GridMin) / size), j1 = (int)Math.Floor((oz + tileSize - Rivers.GridMin) / size);
			for (int j = j0; j <= j1; j++)
			{
				for (int i = i0; i <= i1; i++)
				{
					double level = double.NaN;
					for (int dj = -1; dj <= 1; dj++)
					{
						for (int di = -1; di <= 1; di++)
						{
							double s = Surface(i + di, j + dj);
							if (!double.IsNaN(s) && (double.IsNaN(level) || s > level))
							{
								level = s;
							}
						}
					}
					if (double.IsNaN(level))
					{
						continue;
					}
					double x0 = Math.Max(ox, Rivers.GridMin + i * size), x1 = Math.Min(ox + tileSize, Rivers.GridMin + (i + 1) * size);
					double z0 = Math.Max(oz, Rivers.GridMin + j * size), z1 = Math.Min(Math.Min(oz + tileSize, Rivers.GridMin + (j + 1) * size), North(i, j));
					if (x1 <= x0 || z1 <= z0)
					{
						continue;
					}
					float y = (float)level + lift;
					// The extra shoreline ring can extend over a lower river outlet; keep those quads liquid.
					bool lake = level > WorldGen.SeaLevel && (Surface(i, j) > WorldGen.SeaLevel ||
						!Rivers.RiverUnder(Rivers.GridMin + i * size, Rivers.GridMin + j * size, size, level));
					List<Vector3> vertices = lake ? (lakeVertices ??= new List<Vector3>()) : v;
					List<int> faces = lake ? (lakeTris ??= new List<int>()) : tris;
					int b = vertices.Count;
					vertices.Add(new Vector3((float)(x0 - ox), y, (float)(z0 - oz)));
					vertices.Add(new Vector3((float)(x0 - ox), y, (float)(z1 - oz)));
					vertices.Add(new Vector3((float)(x1 - ox), y, (float)(z0 - oz)));
					vertices.Add(new Vector3((float)(x1 - ox), y, (float)(z1 - oz)));
					Up(faces, vertices, b, b + 1, b + 2);
					Up(faces, vertices, b + 2, b + 1, b + 3);
				}
			}
			lakes = SurfaceMesh(lakeVertices, lakeTris, ox: ox, oz: oz, scale: 256.0);
			return SurfaceMesh(v, tris);
		}

		/// <summary>Each park pond belongs to the tile containing its centre, even where its shore crosses a tile edge.</summary>
		internal static RoadMeshData BuildPonds(int tx, int tz, float tileSize)
		{
			Network.Ensure();
			double ox = tx * (double)tileSize, oz = tz * (double)tileSize;
			List<UnityEngine.Vector3> v = null;
			List<int> tris = null;
			List<Vector2> uv = null;
			foreach (Parks.Park park in Parks.All)
			{
				if (!park.HasPond || Math.Floor(park.PondX / tileSize) != tx || Math.Floor(park.PondZ / tileSize) != tz)
				{
					continue;
				}
				v ??= new List<UnityEngine.Vector3>();
				tris ??= new List<int>();
				uv ??= new List<Vector2>();
				float y = (float)park.PondLevel + (float)Network.Lift;
				double r = park.PondR + Parks.PondDrawn;
				int b = v.Count;
				v.Add(new UnityEngine.Vector3((float)(park.PondX - ox), y, (float)(park.PondZ - oz)));
				uv.Add(new Vector2(0.5f, 0.5f));
				for (int k = 0; k < 32; k++)
				{
					double a = k * DetMath.Pi / 16.0;
					double dx = DetMath.Cos(a), dz = DetMath.Sin(a);
					v.Add(new UnityEngine.Vector3((float)(park.PondX + dx * r - ox), y, (float)(park.PondZ + dz * r - oz)));
					uv.Add(new Vector2(Mathf.Clamp01((float)(0.5 + dx * 0.5)), Mathf.Clamp01((float)(0.5 + dz * 0.5))));
				}
				for (int k = 0; k < 32; k++)
				{
					Up(tris, v, b, b + 1 + k, b + 1 + (k + 1) % 32);
				}
			}
			return SurfaceMesh(v, tris, uv?.ToArray());
		}

		private static RoadMeshData SurfaceMesh(List<UnityEngine.Vector3> v, List<int> tris, Vector2[] uv = null,
			double ox = 0, double oz = 0, double scale = 40.0)
		{
			if (v == null || v.Count == 0)
			{
				return null;
			}
			UnityEngine.Vector3[] normals = new UnityEngine.Vector3[v.Count];
			for (int k = 0; k < v.Count; k++)
				normals[k] = UnityEngine.Vector3.up;
			if (uv == null)
			{
				uv = new Vector2[v.Count];
				for (int k = 0; k < v.Count; k++)
					uv[k] = new Vector2((float)((v[k].x + ox) / scale), (float)((v[k].z + oz) / scale));
			}
			return new RoadMeshData { Vertices = v.ToArray(), Normals = normals, Uv = uv, Triangles = new[] { tris.ToArray() } };
		}

		internal static Material IceMaterial(Shader shader, bool lake)
		{
			const int size = 64;
			var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
			{
				name = lake ? "OpenWorld Lake Ice" : "OpenWorld Pond Ice",
				filterMode = FilterMode.Point,
				wrapMode = lake ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
				hideFlags = HideFlags.HideAndDontSave
			};
			var pixels = new Color32[size * size];
			var clearIce = new Color32(126, 173, 196, 255);
			var frost = new Color32(225, 237, 242, 255);
			for (int z = 0; z < size; z++)
			{
				for (int x = 0; x < size; x++)
				{
					double u = (x + 0.5) / size - 0.5, v = (z + 0.5) / size - 0.5;
					double shore = lake ? 0.0 : Noise.Step(0.22, 0.43, Math.Sqrt(u * u + v * v));
					double cloud = lake ? LakeFrost(x + 0.5f, z + 0.5f, size) : Noise.Fbm(623UL, x, z, 22.0, 3, 0.5);
					float amount = (float)Noise.Step(-0.42, 0.52, cloud + shore * 0.46);
					pixels[z * size + x] = Color32.Lerp(clearIce, frost, amount);
				}
			}
			texture.SetPixels32(pixels);
			texture.Apply(true, true);
			var material = new Material(shader) { name = texture.name, hideFlags = HideFlags.HideAndDontSave };
			material.mainTexture = texture;
			if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.66f);
			return material;
		}

		/// <summary>Blend shifted samples at the repeat boundary so the lake's surface reads continuously across tiles.</summary>
		private static float LakeFrost(float x, float z, int size)
		{
			float Sample(float a, float b) => (float)Noise.Fbm(623UL, a, b, 17.0, 3, 0.5);
			float u = (float)Noise.Fade(x / size), v = (float)Noise.Fade(z / size);
			return Mathf.Lerp(Mathf.Lerp(Sample(x, z), Sample(x - size, z), u),
				Mathf.Lerp(Sample(x, z - size), Sample(x - size, z - size), u), v);
		}

		/// <summary>
		/// The north edge (largest z) a ring cell's water is cut back to, by hand where the ground falls below the water's level before the
		/// ring's straight edge, so the water stood there as a strip with a wall at that edge; elsewhere no cut. (235, 69) and (236, 69),
		/// world 7,500 to 7,700 by -9,100 to -9,000: the sea's level showed along the foot of the trunk's cutting, between -9,000 and
		/// -9,004 (owner's report, 2026-11-24). At -9,008 the ground is above the sea all along, so the cut edge is under it.
		/// </summary>
		private static double North(int i, int j)
		{
			return j == 69 && (i == 235 || i == 236) && double.IsNaN(Surface(i, j)) ? -9008.0 : double.MaxValue;
		}

		private static double Surface(int i, int j)
		{
			return i < 0 || j < 0 || i >= Rivers.GridN || j >= Rivers.GridN ? double.NaN : Rivers.Surface[j * Rivers.GridN + i];
		}

		/// <summary>A triangle facing up.</summary>
		private static void Up(List<int> tris, List<UnityEngine.Vector3> v, int a, int b, int c)
		{
			UnityEngine.Vector3 n = UnityEngine.Vector3.Cross(v[b] - v[a], v[c] - v[a]);
			tris.Add(a);
			if (n.y >= 0f)
			{
				tris.Add(b);
				tris.Add(c);
			}
			else
			{
				tris.Add(c);
				tris.Add(b);
			}
		}
	}
}
