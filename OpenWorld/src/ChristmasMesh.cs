using System;
using System.Collections.Generic;
using UnityEngine;

namespace HalfGripOpenWorld
{
	/// <summary>A fir for town squares, parks and the filling station. All trees share the same geometry and lamp material.</summary>
	internal sealed class ChristmasMesh
	{
		internal readonly List<Vector3> Vertices = new List<Vector3>();
		internal readonly List<int>[] Faces = { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };
		internal static readonly Color[] Colours = { new Color32(93, 58, 39, 255), new Color32(19, 81, 59, 255),
			new Color32(38, 111, 76, 255), new Color32(195, 37, 43, 255), new Color32(255, 204, 92, 255) };
		internal const int Lamps = 4;

		internal static IEnumerable<(string name, double x, float y, double z, float scale)> Sites()
		{
			foreach (Parks.Park park in Parks.All)
			{
				if (park.ChristmasTree is (double x, double z))
				{
					yield return (park.Name, x, (float)WorldGen.Height(x, z), z, 0.92f);
				}
			}
			foreach (Town.Lot lot in Town.Lots)
			{
				double u, v;
				float scale;
				if (lot.Kind == LotKind.Shoopz)
				{
					// Half-way along the clear strip between the store's right wall and the lot edge.
					u = (Town.ShoopzStoreW + lot.W) * 0.25;
					v = Town.ShoopzStoreV + 8;
					scale = 0.92f;
				}
				else if (lot.Kind == LotKind.Market)
				{
					// Front of the square, towards the left, clear of the cross and both rows of stalls.
					u = -lot.W * 0.25;
					v = 14;
					scale = lot.Place == Places.All[0].Name ? 1.18f : 1f;
				}
				else
				{
					continue;
				}
				Town.World(lot, u, v, out double x, out double z);
				yield return (lot.Place, x, (float)(Town.Surface(lot, u) + Network.Lift), z, scale);
			}
		}

		private void Face(int material, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
		{
			int first = Vertices.Count;
			Vertices.Add(a);
			Vertices.Add(b);
			Vertices.Add(c);
			bool reverse = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0;
			Faces[material].Add(first);
			Faces[material].Add(first + (reverse ? 2 : 1));
			Faces[material].Add(first + (reverse ? 1 : 2));
		}

		private static Vector3 Ring(double angle, float radius, float y)
		{
			return new Vector3((float)Math.Cos(angle) * radius, y, (float)Math.Sin(angle) * radius);
		}

		private void Bauble(Vector3 centre, float radius, int material)
		{
			for (int side = 0; side < 6; side++)
			{
				Vector3 a = Ring(side * Math.PI / 3, radius, 0), b = Ring((side + 1) * Math.PI / 3, radius, 0);
				Face(material, centre + a, centre + b, centre + Vector3.up * radius, a + b);
				Face(material, centre + a, centre + b, centre - Vector3.up * radius, a + b);
			}
		}

		internal ChristmasMesh()
		{
			for (int side = 0; side < 8; side++)
			{
				Vector3 a = Ring(side * Math.PI / 4, 1.5f, -0.5f), b = Ring((side + 1) * Math.PI / 4, 1.5f, -0.5f);
				Vector3 up = Vector3.up * 9;
				Face(0, a, b, a + up, a + b);
				Face(0, b, b + up, a + up, a + b);
			}
			for (int tier = 0; tier < 6; tier++)
			{
				float radius = 9 - 1.23f * tier, y = 4 + tier * 4.7f;
				for (int k = 0; k < 24; k++)
				{
					double angle = k * Math.PI / 12 + tier * 0.29;
					bool tip = k % 2 == 0;
					Vector3 a = Ring(angle, radius * (tip ? 1 : 0.83f), y + (tip ? 0 : 1));
					Vector3 b = Ring(angle + Math.PI / 12, radius * (tip ? 0.83f : 1), y + (tip ? 1 : 0));
					Face(k % 4 < 2 ? 1 : 2, a, b, Vector3.up * (y + 7.5f), a + b - Vector3.up * (2 * y));
					Face(1, a, b, Vector3.up * (y + 1.5f), Vector3.down);
					if (tip)
					{
						Bauble(a, k % 4 == 0 ? 0.64f : 0.48f, k % 4 == 0 ? 3 : Lamps);
					}
				}
			}
			// Five-point star, faceted on both sides so it catches the light from across the square.
			Vector3 centre = Vector3.up * 35.3f;
			for (int k = 0; k < 10; k++)
			{
				Vector3 tip = StarPoint(k), next = StarPoint(k + 1);
				Face(Lamps, centre + tip, centre + next, centre + Vector3.forward * 0.9f, Vector3.forward);
				Face(Lamps, centre + tip, centre + next, centre + Vector3.back * 0.9f, Vector3.back);
			}
		}

		private static Vector3 StarPoint(int k)
		{
			double a = k * Math.PI / 5;
			float r = k % 2 == 0 ? 2.8f : 1.2f;
			return new Vector3((float)Math.Sin(a) * r, (float)Math.Cos(a) * r, 0);
		}
	}
}
