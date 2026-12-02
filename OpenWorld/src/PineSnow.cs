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

		private readonly List<Object> assets = new List<Object>();
		private readonly Dictionary<(Material source, bool foliageOnly), Material> snowyMaterials = new Dictionary<(Material, bool), Material>();

		internal void Free()
		{
			foreach (Object asset in assets) Object.Destroy(asset);
		}

		// A null entry keeps the original draw.
		internal Draw[][] Build()
		{
			var draws = new List<Draw[]>();
			foreach (Trees.Model model in Trees.Models)
				foreach (Trees.Part part in model.Parts)
					AddDraws(model, part, draws);
			return draws.ToArray();
		}

		private void AddDraws(Trees.Model model, Trees.Part part, List<Draw[]> draws)
		{
			int subs = Math.Min(part.Mesh.subMeshCount, part.Materials.Length);
			if (subs == 0) return;
			bool readable = part.Mesh.isReadable;
			Vector3[] points = readable ? part.Mesh.vertices : Array.Empty<Vector3>();
			for (int i = 0; i < points.Length; i++) points[i] = part.Local.MultiplyPoint3x4(points[i]);
			Mesh winter = null;
			for (int sub = 0; sub < subs; sub++)
			{
				Material source = part.Materials[sub];
				if (source == null || Named(source.name, "bark", "trunk") ||
					(readable && part.Mesh.GetTopology(sub) != MeshTopology.Triangles))
				{
					draws.Add(null);
					continue;
				}
				if (!readable)
				{
					// Imported meshes can be GPU-only. Keep the very same mesh and use its foliage colours.
					Material tint = SnowMaterial(source, foliageOnly: true);
					draws.Add(tint == null ? null : new[] { new Draw(part.Mesh, sub, tint) });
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
				Material snow = SnowMaterial(source, foliageOnly: false);
				if (bare.Count == 0)
				{
					draws.Add(new[] { new Draw(part.Mesh, sub, snow) });
					continue;
				}
				if (winter == null)
				{
					// Keep all of the source geometry and UVs. Only group its original faces by finish.
					winter = Object.Instantiate(part.Mesh);
					winter.name = part.Mesh.name + " winter materials";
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

		private static bool Named(string name, params string[] words)
		{
			foreach (string word in words)
				if (name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) return true;
			return false;
		}

		internal static bool NeedleColour(Color colour)
		{
			return colour.g > colour.r * 1.08f && colour.g > colour.b * 1.06f;
		}

		private Material SnowMaterial(Material source, bool foliageOnly)
		{
			var key = (source, foliageOnly);
			if (snowyMaterials.TryGetValue(key, out Material material)) return material;
			bool needleMaterial = foliageOnly && Named(source.name, "needle", "foliage", "leaves", "leaf");
			Color sourceColour = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor")
				: source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white;
			var snow = new Color(0.85f, 0.91f, 0.95f, sourceColour.a);
			Texture2D copy = source.mainTexture is Texture2D texture
				? SnowTexture(texture, snow, foliageOnly, needleMaterial)
				: null;
			if (foliageOnly && copy == null && !needleMaterial &&
				(source.mainTexture != null || !NeedleColour(sourceColour)))
			{
				snowyMaterials.Add(key, null);
				return null;
			}

			material = new Material(source) { name = source.name + " bough snow", hideFlags = HideFlags.HideAndDontSave };
			assets.Add(material);
			snowyMaterials.Add(key, material);
			if (copy != null)
			{
				material.mainTexture = copy;
				if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", copy);
				if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", copy);
				if (foliageOnly && !needleMaterial) return material;
				snow = new Color(1, 1, 1, sourceColour.a);
			}
			if (foliageOnly && copy == null) snow = Color.Lerp(sourceColour, snow, 0.55f);
			if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", snow);
			if (material.HasProperty("_Color")) material.SetColor("_Color", snow);
			return material;
		}

		private Texture2D SnowTexture(Texture2D texture, Color snow, bool foliageOnly, bool needleMaterial)
		{
			// Read compressed textures through a blit and keep the source alpha and UV layout.
			int width = foliageOnly ? texture.width : Math.Min(texture.width, 256);
			int height = foliageOnly ? texture.height : Math.Min(texture.height, 256);
			RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
			RenderTexture previous = RenderTexture.active;
			var copy = new Texture2D(width, height, TextureFormat.RGBA32, true)
			{
				name = texture.name + " bough snow", filterMode = texture.filterMode, anisoLevel = texture.anisoLevel,
				wrapModeU = texture.wrapModeU, wrapModeV = texture.wrapModeV, hideFlags = HideFlags.HideAndDontSave
			};
			bool keep = false;
			try
			{
				Graphics.Blit(texture, rt);
				RenderTexture.active = rt;
				copy.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
				Color32[] pixels = copy.GetPixels32();
				bool tinted = false;
				for (int i = 0; i < pixels.Length; i++)
				{
					Color32 old = pixels[i];
					if (foliageOnly && !needleMaterial && !NeedleColour(old)) continue;
					float light = Mathf.Max(old.r, Mathf.Max(old.g, old.b)) / 255f;
					float shade = foliageOnly ? 0.37f + 0.26f * light : 0.67f + 0.23f * light;
					Color32 pale = Color.Lerp(old, snow, shade);
					pale.a = old.a;
					pixels[i] = pale;
					tinted = true;
				}
				if (!tinted) return null;
				copy.SetPixels32(pixels);
				copy.Apply(true, true);
				assets.Add(copy);
				keep = true;
				return copy;
			}
			finally
			{
				RenderTexture.active = previous;
				RenderTexture.ReleaseTemporary(rt);
				if (!keep) Object.Destroy(copy);
			}
		}
	}
}
