using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HalfGripOpenWorld
{
	/// <summary>Winter draw variants keep the same trees, instance matrices and trunk colliders.</summary>
	internal sealed class PineSnow
	{
		internal readonly struct Draw
		{
			internal readonly Mesh Mesh;
			internal readonly int Sub;
			internal readonly Material Material;

			internal Draw(Mesh mesh, int sub, Material material)
			{
				Mesh = mesh;
				Sub = sub;
				Material = material;
			}
		}

		private readonly Shader shader;
		private readonly List<Object> assets = new List<Object>();
		private readonly Dictionary<Material, Material> snowyMaterials = new Dictionary<Material, Material>();
		private Material fallbackMaterial;

		internal PineSnow(Shader shader) => this.shader = shader;

		internal void Free()
		{
			foreach (Object asset in assets) Object.Destroy(asset);
		}

		// A null entry uses the original draw. An empty entry is suppressed by a combined replacement mesh.
		internal Draw[][] Build()
		{
			var draws = new List<Draw[]>();
			foreach (Trees.Model model in Trees.Models)
			{
				if (model.Procedural || model.Parts.Exists(p => !p.Mesh.isReadable))
				{
					Fallback(model, draws);
					continue;
				}
				int start = draws.Count;
				foreach (Trees.Part part in model.Parts)
					Split(model, part, draws);
				if (draws.FindIndex(start, draw => draw != null) < 0)
				{
					draws.RemoveRange(start, draws.Count - start);
					Fallback(model, draws);
				}
			}
			return draws.ToArray();
		}

		private void Split(Trees.Model model, Trees.Part part, List<Draw[]> draws)
		{
			int subs = Math.Min(part.Mesh.subMeshCount, part.Materials.Length);
			if (subs == 0) return;
			Vector3[] points = part.Mesh.vertices;
			for (int i = 0; i < points.Length; i++) points[i] = part.Local.MultiplyPoint3x4(points[i]);
			Mesh winter = null;
			for (int sub = 0; sub < subs; sub++)
			{
				Material source = part.Materials[sub];
				if (source == null || part.Mesh.GetTopology(sub) != MeshTopology.Triangles ||
					source.name.IndexOf("bark", StringComparison.OrdinalIgnoreCase) >= 0 ||
					source.name.IndexOf("trunk", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					draws.Add(null);
					continue;
				}
				int[] faces = part.Mesh.GetTriangles(sub);
				var bare = new List<int>();
				var snowy = new List<int>();
				for (int i = 0; i < faces.Length; i += 3)
				{
					Vector3 a = points[faces[i]], b = points[faces[i + 1]], c = points[faces[i + 2]];
					List<int> to = CatchesSnow(a, b, c, model.Height) ? snowy : bare;
					to.Add(faces[i]);
					to.Add(faces[i + 1]);
					to.Add(faces[i + 2]);
				}
				if (snowy.Count == 0)
				{
					draws.Add(null);
					continue;
				}
				Material snow = SnowMaterial(source);
				if (bare.Count == 0)
				{
					draws.Add(new[] { new Draw(part.Mesh, sub, snow) });
					continue;
				}
				if (winter == null)
				{
					winter = Object.Instantiate(part.Mesh);
					winter.name = part.Mesh.name + " winter boughs";
					winter.subMeshCount = subs * 2;
					assets.Add(winter);
				}
				winter.SetTriangles(bare, sub, false);
				winter.SetTriangles(snowy, subs + sub, false);
				draws.Add(new[] { new Draw(winter, sub, source), new Draw(winter, subs + sub, snow) });
			}
		}

		internal static bool CatchesSnow(Vector3 a, Vector3 b, Vector3 c, float height)
		{
			// Work in the normalized model frame. Bark at the foot and downward or vertical faces stay bare.
			Vector3 normal = Vector3.Cross(b - a, c - a);
			return a.y + b.y + c.y > height * 0.72f && normal.y > 0 &&
				normal.y * normal.y > normal.sqrMagnitude * 0.08f;
		}

		private Material SnowMaterial(Material source)
		{
			if (snowyMaterials.TryGetValue(source, out Material material)) return material;
			material = new Material(source) { name = source.name + " bough snow", hideFlags = HideFlags.HideAndDontSave };
			assets.Add(material);
			snowyMaterials.Add(source, material);
			var snow = new Color(0.85f, 0.91f, 0.95f);
			if (source.mainTexture is Texture2D texture)
			{
				// Keep the original cutout alpha, shader and UV animation. Read back compressed or non-readable textures through a blit.
				int width = Math.Min(texture.width, 256), height = Math.Min(texture.height, 256);
				RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
				RenderTexture previous = RenderTexture.active;
				var copy = new Texture2D(width, height, TextureFormat.RGBA32, true)
				{
					name = texture.name + " bough snow", filterMode = texture.filterMode, anisoLevel = texture.anisoLevel,
					wrapModeU = texture.wrapModeU, wrapModeV = texture.wrapModeV, hideFlags = HideFlags.HideAndDontSave
				};
				assets.Add(copy);
				try
				{
					Graphics.Blit(texture, rt);
					RenderTexture.active = rt;
					copy.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
					Color32[] pixels = copy.GetPixels32();
					for (int i = 0; i < pixels.Length; i++)
					{
						Color32 old = pixels[i];
						float shade = 0.67f + 0.23f * Mathf.Max(old.r, Mathf.Max(old.g, old.b)) / 255f;
						Color32 pale = Color.Lerp(old, snow, shade);
						pale.a = old.a;
						pixels[i] = pale;
					}
					copy.SetPixels32(pixels);
					copy.Apply(true, true);
					material.mainTexture = copy;
					if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", copy);
					if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", copy);
					snow = Color.white;
				}
				finally
				{
					RenderTexture.active = previous;
					RenderTexture.ReleaseTemporary(rt);
				}
			}
			if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", snow);
			if (material.HasProperty("_Color")) material.SetColor("_Color", snow);
			return material;
		}

		// Keep the original height and crown bounds for trees that need procedural snow caps.
		private void Fallback(Trees.Model model, List<Draw[]> draws)
		{
			bool replaced = false;
			foreach (Trees.Part part in model.Parts)
			{
				int subs = Math.Min(part.Mesh.subMeshCount, part.Materials.Length);
				for (int sub = 0; sub < subs; sub++)
				{
					if (replaced)
					{
						draws.Add(Array.Empty<Draw>());
						continue;
					}
					Mesh mesh = CappedPine(model.Height, model.Radius, part.Local.inverse);
					assets.Add(mesh);
					draws.Add(new[] { new Draw(mesh, 0, FallbackMaterial()) });
					replaced = true;
				}
			}
		}

		private Material FallbackMaterial()
		{
			if (fallbackMaterial != null) return fallbackMaterial;
			fallbackMaterial = Foliage.Plain(shader, Color.white);
			var palette = new Texture2D(4, 1, TextureFormat.RGBA32, false)
			{
				filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
			};
			palette.SetPixels32(new[]
			{
				new Color32(79, 64, 49, 255), new Color32(43, 79, 55, 255),
				new Color32(188, 207, 216, 255), new Color32(226, 237, 242, 255)
			});
			palette.Apply(false, true);
			fallbackMaterial.mainTexture = palette;
			if (fallbackMaterial.HasProperty("_BaseMap")) fallbackMaterial.SetTexture("_BaseMap", palette);
			if (fallbackMaterial.HasProperty("_MainTex")) fallbackMaterial.SetTexture("_MainTex", palette);
			assets.Add(fallbackMaterial);
			assets.Add(palette);
			return fallbackMaterial;
		}

		private static Mesh CappedPine(float height, float radius, Matrix4x4 toPart)
		{
			var vertices = new List<Vector3>();
			var uv = new List<Vector2>();
			var faces = new List<int>();
			const int sides = 9;
			void Face(Vector3 a, Vector3 b, Vector3 c, int colour, Vector3 outward)
			{
				if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0) (b, c) = (c, b);
				foreach (Vector3 p in new[] { a, b, c })
				{
					faces.Add(vertices.Count);
					vertices.Add(toPart.MultiplyPoint3x4(p));
					uv.Add(new Vector2((colour + 0.5f) / 4, 0.5f));
				}
			}
			Vector3 Edge(int i, float y, float r, float offset)
			{
				float a = i * (2 * Mathf.PI / sides) + offset;
				return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
			}
			for (int i = 0; i < sides; i++)
			{
				Vector3 a = Edge(i, 0, height * 0.035f, 0), b = Edge(i + 1, 0, height * 0.035f, 0);
				Vector3 up = Vector3.up * (height * 0.43f);
				Face(a, b, a + up, 0, a + b);
				Face(b, b + up, a + up, 0, a + b);
			}
			for (int tier = 0; tier < 5; tier++)
			{
				float bottom = height * (0.23f + 0.135f * tier);
				float width = radius * (0.90f - 0.15f * tier);
				Vector3 peak = Vector3.up * Mathf.Min(height, bottom + height * (tier == 4 ? 0.27f : 0.29f));
				for (int i = 0; i < sides; i++)
				{
					Vector3 a = Edge(i, bottom, width * (i % 2 == 0 ? 1f : 0.85f), 0.28f * tier);
					int next = (i + 1) % sides;
					Vector3 b = Edge(next, bottom, width * (next % 2 == 0 ? 1f : 0.85f), 0.28f * tier);
					Vector3 c = Vector3.Lerp(a, peak, i % 3 == 0 ? 0.20f : 0.32f);
					Vector3 d = Vector3.Lerp(b, peak, next % 3 == 0 ? 0.20f : 0.32f);
					Vector3 outward = new Vector3(a.x + b.x, 0, a.z + b.z);
					Face(a, b, c, 1, outward);
					Face(b, d, c, 1, outward);
					Face(c, d, peak, i % 3 == 0 ? 2 : 3, outward);
					Face(a, b, Vector3.up * bottom, 1, Vector3.down);
				}
			}
			var mesh = new Mesh { name = "OpenWorld Snow-Capped Pine" };
			mesh.SetVertices(vertices);
			mesh.SetUVs(0, uv);
			mesh.SetTriangles(faces, 0);
			mesh.RecalculateNormals();
			return mesh;
		}
	}
}
