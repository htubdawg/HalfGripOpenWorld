using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfGripOpenWorld
{
	/// <summary>Reins, bridles and traces are batched into a few small meshes. Their ends stay on the galloping bones.</summary>
	internal sealed class SleighHarness
	{
		private const int Sides = 5;
		private readonly Vector3[] controls = new Vector3[7], samples = new Vector3[25];
		private readonly Rope reins, leather, brass;

		internal SleighHarness(Transform rig, Shader lit, WorldAssets assets, List<UnityEngine.Object> owned)
		{
			reins = new Rope(rig, SleighAssets.Lit(lit, assets, "Red driving reins", new Color(0.53f, 0.11f, 0.13f), 0.25f), owned);
			leather = new Rope(rig, SleighAssets.Lit(lit, assets, "Leather harness", new Color(0.29f, 0.15f, 0.078f), 0.21f), owned);
			brass = new Rope(rig, SleighAssets.Lit(lit, assets, "Brass harness rings", new Color(0.55f, 0.35f, 0.14f), 0.37f), owned);
		}

		internal void Draw(Transform rig, Vector3[] hooks, Transform[][] deer, float flight)
		{
			reins.Begin();
			leather.Begin();
			brass.Begin();
			for (int side = -1; side <= 1; side += 2)
			{
				controls[0] = hooks[(side + 1) / 2];
				controls[1] = P(-side * 0.39f, 1.63f, 1.60f);
				controls[2] = P(-side * 0.46f, 1.51f, 1.98f);
				controls[3] = P(-side * 0.52f, 1f, 2.96f);
				controls[4] = P(-side * 0.44f, 0.96f, 4.85f);
				controls[5] = P(-side * 0.40f, 1.09f, 6.68f);
				controls[6] = Bit(rig, deer[4], side);
				for (int i = 0; i < samples.Length; i++)
				{
					int segment = Mathf.Min(i / 4, 5);
					float t = i * 0.25f - segment;
					Vector3 a = controls[Mathf.Max(0, segment - 1)], b = controls[segment];
					Vector3 c = controls[segment + 1], d = controls[Mathf.Min(6, segment + 2)];
					samples[i] = b + 0.5f * t * (c - a + t * (2f * a - 5f * b + 4f * c - d + t * (3f * b - a - 3f * c + d)));
					float u = i / 24f;
					samples[i].y += 0.11f * Mathf.Sin(flight * 5.5f - 11f * u + side) * Mathf.Sin(Mathf.PI * u);
				}
				reins.Add(samples, 25, 0.0693f);
				int rear = (1 - side) / 2, front = rear + 2;
				Vector3 rearSplit = samples[12], frontSplit = samples[18];
				Link(reins, rearSplit, Bit(rig, deer[rear], -side), 0.13f, 0.052f);
				Link(reins, frontSplit, Bit(rig, deer[front], -side), 0.13f, 0.052f);
				Link(leather, P(-side * 0.72f, 0.48f, 1.03f), Collar(rig, deer[rear], side), 0.13f, 0.074f);
				Link(leather, Collar(rig, deer[rear], side), Collar(rig, deer[front], side), 0.17f, 0.074f);
				Link(leather, Collar(rig, deer[front], -side), Collar(rig, deer[4], side), 0.17f, 0.074f);
			}
			foreach (Transform[] bones in deer)
			{
				// Small leather nose band and breast collar, shaped in each animal's posed frame.
				for (int i = 0; i <= 12; i++)
				{
					float a = i * Mathf.PI / 6f;
					float c = Mathf.Cos(a), s = Mathf.Sin(a);
					samples[i] = Local(rig, bones[5], P(c * 0.082f, s * 0.083f - 0.021f, 0.178f + s * 0.027f));
				}
				leather.Add(samples, 13, 0.048f);
				for (int i = 0; i <= 12; i++)
				{
					float a = i * Mathf.PI / 6f;
					float c = Mathf.Cos(a), s = Mathf.Sin(a);
					samples[i] = Local(rig, bones[2], P(c * 0.166f, s * 0.29f - 0.087f, 0.02f - s * 0.09f));
				}
				leather.Add(samples, 13, 0.065f);
				for (int side = -1; side <= 1; side += 2)
				{
					Ring(rig, bones[5], BitPoint(side), 0.027f);
					Ring(rig, bones[2], CollarPoint(side), 0.035f);
				}
			}
			reins.Upload();
			leather.Upload();
			brass.Upload();
		}

		private void Ring(Transform rig, Transform bone, Vector3 centre, float radius)
		{
			for (int i = 0; i <= 8; i++)
			{
				float angle = i * Mathf.PI / 4f;
				samples[i] = Local(rig, bone, centre + P(0f, radius * Mathf.Cos(angle), radius * Mathf.Sin(angle)));
			}
			brass.Add(samples, 9, 0.021f);
		}

		private void Link(Rope rope, Vector3 a, Vector3 b, float sag, float radius)
		{
			for (int i = 0; i <= 6; i++)
			{
				float u = i / 6f;
				samples[i] = Vector3.Lerp(a, b, u) - Vector3.up * (4f * u * (1f - u) * sag);
			}
			rope.Add(samples, 7, radius);
		}

		private static Vector3 P(float x, float y, float z) => SantaFlyover.ModelPoint(x, y, z);
		private static Vector3 Local(Transform rig, Transform bone, Vector3 point) => rig.InverseTransformPoint(bone.TransformPoint(point));
		private static Vector3 BitPoint(int side) => P(-side * 0.077f, -0.021f, 0.178f);
		private static Vector3 CollarPoint(int side) => P(-side * 0.162f, -0.087f, 0.02f);
		private static Vector3 Bit(Transform rig, Transform[] bones, int side) => Local(rig, bones[5], BitPoint(side));
		private static Vector3 Collar(Transform rig, Transform[] bones, int side) => Local(rig, bones[2], CollarPoint(side));

		private sealed class Rope
		{
			private static readonly Vector2[] Ring = { new Vector2(1f, 0f), new Vector2(0.309f, 0.951f),
				new Vector2(-0.809f, 0.588f), new Vector2(-0.809f, -0.588f), new Vector2(0.309f, -0.951f) };
			private readonly Mesh mesh;
			private readonly List<int> triangles = new List<int>();
			private readonly List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
			private bool topologyReady;

			internal Rope(Transform parent, Material material, List<UnityEngine.Object> owned)
			{
				GameObject go = SantaFlyover.Child(material.name, parent);
				mesh = new Mesh { name = material.name };
				mesh.MarkDynamic();
				owned.Add(mesh);
				go.AddComponent<MeshFilter>().sharedMesh = mesh;
				MeshRenderer renderer = go.AddComponent<MeshRenderer>();
				renderer.sharedMaterial = material;
				renderer.shadowCastingMode = ShadowCastingMode.Off;
			}

			internal void Begin()
			{
				vertices.Clear();
				normals.Clear();
			}

			internal void Add(Vector3[] path, int count, float radius)
			{
				int first = vertices.Count;
				for (int i = 0; i < count; i++)
				{
					Vector3 axis = (path[Mathf.Min(i + 1, count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
					Vector3 a = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.95f ? Vector3.right : Vector3.up).normalized;
					Vector3 b = Vector3.Cross(axis, a);
					for (int k = 0; k < Sides; k++)
					{
						Vector3 n = a * Ring[k].x + b * Ring[k].y;
						normals.Add(n);
						vertices.Add(path[i] + n * radius);
						if (topologyReady || i == count - 1) continue;
						int v = first + i * Sides + k, next = first + i * Sides + (k + 1) % Sides;
						triangles.Add(v);
						triangles.Add(next);
						triangles.Add(v + Sides);
						triangles.Add(next);
						triangles.Add(next + Sides);
						triangles.Add(v + Sides);
					}
				}
			}

			internal void Upload()
			{
				mesh.SetVertices(vertices);
				mesh.SetNormals(normals);
				if (!topologyReady)
				{
					mesh.SetTriangles(triangles, 0, false);
					triangles.Clear();
					topologyReady = true;
				}
				mesh.RecalculateBounds();
			}
		}
	}
}
