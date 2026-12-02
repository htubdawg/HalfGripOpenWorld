using System;
using UnityEngine;

namespace HalfGripOpenWorld
{
	internal enum HouseLights { None, White, Multicolour }

	/// <summary>One tile's eaves lights and door wreaths, drawn separately from its solid building faces.</summary>
	internal sealed class HouseDecorationMesh
	{
		internal static readonly Color[] BulbPalette =
		{
			ChristmasMesh.Colours[ChristmasMesh.Lamps],
			new Color32(255, 40, 55, 255), new Color32(45, 235, 75, 255),
			new Color32(45, 115, 255, 255), new Color32(255, 170, 30, 255),
		};

		private readonly SignalMesh.Builder trim = new SignalMesh.Builder();
		private readonly SignalMesh.Builder bulbs = new SignalMesh.Builder();

		internal void Eaves(Vector3 start, Vector3 end, Vector3 outward, HouseLights lights)
		{
			Vector3 edge = end - start;
			float length = edge.magnitude;
			Vector3 along = edge / length;
			Vector3 up = Vector3.up;
			Vector3 offset = outward * 0.04f;
			trim.Quad(start + offset, end + offset, end + offset - up * 0.07f, start + offset - up * 0.07f,
				outward, StreetLampMesh.Uv(StreetLampMesh.Iron));

			// Stop short of each corner so strings on adjacent sides have no overlapping bulbs.
			int count = Math.Max(1, Mathf.RoundToInt(length / 1.45f));
			for (int i = 0; i < count; i++)
			{
				Vector3 top = start + edge * ((i + 0.5f) / count) + offset;
				Vector3 half = along * 0.15f;
				Vector3 bottom = top - up * 0.33f;
				Vector3 face = bottom + outward * 0.18f;
				int colour = lights == HouseLights.Multicolour ? 1 + i % (BulbPalette.Length - 1) : 0;
				Vector2 uv = new Vector2((colour + 0.5f) / BulbPalette.Length, 0.5f);
				bulbs.Quad(top - half, top + half, face + half, face - half,
					(outward * 0.33f + up * 0.18f).normalized, uv);
				bulbs.Quad(bottom - half, face - half, face + half, bottom + half, Vector3.down, uv);
			}
		}

		internal void Wreath(Vector3 centre, Vector3 along, Vector3 outward)
		{
			centre += outward * 0.08f;
			const int segments = 12;
			Vector3 Ring(int i)
			{
				double angle = i * (2 * DetMath.Pi / segments);
				return along * (float)DetMath.Cos(angle) + Vector3.up * (float)DetMath.Sin(angle);
			}
			Vector3 first = Ring(0);
			for (int i = 0; i < segments; i++)
			{
				Vector3 second = Ring(i + 1);
				trim.Quad(centre + first * 0.84f, centre + second * 0.84f, centre + second * 0.49f, centre + first * 0.49f,
					outward, StreetLampMesh.Uv(i % 3 == 0 ? StreetLampMesh.Tips : StreetLampMesh.Pine));
				first = second;
			}

			Vector3 bow = centre + Vector3.up * 0.71f + outward * 0.02f;
			Vector2 red = StreetLampMesh.Uv(StreetLampMesh.Red);
			for (int side = -1; side <= 1; side += 2)
			{
				Vector3 wing = along * (side * 0.38f);
				trim.Tri(bow, bow + wing + Vector3.up * 0.20f, bow + wing - Vector3.up * 0.15f, outward, red);
				trim.Tri(bow, bow + wing * 0.64f - Vector3.up * 0.37f,
					bow + wing * 0.22f - Vector3.up * 0.30f, outward, red);
			}
		}

		internal RoadMeshData Mesh()
		{
			if (trim.V.Count == 0) return null;
			var mesh = new RoadMeshData
			{
				Vertices = new Vector3[trim.V.Count + bulbs.V.Count],
				Normals = new Vector3[trim.V.Count + bulbs.V.Count],
				Uv = new Vector2[trim.V.Count + bulbs.V.Count],
				Triangles = new[] { trim.T.ToArray(), bulbs.T.ToArray() },
			};
			trim.V.CopyTo(mesh.Vertices);
			bulbs.V.CopyTo(mesh.Vertices, trim.V.Count);
			trim.N.CopyTo(mesh.Normals);
			bulbs.N.CopyTo(mesh.Normals, trim.V.Count);
			trim.Uv.CopyTo(mesh.Uv);
			bulbs.Uv.CopyTo(mesh.Uv, trim.V.Count);
			for (int i = 0; i < mesh.Triangles[1].Length; i++)
				mesh.Triangles[1][i] += trim.V.Count;
			return mesh;
		}
	}
}
