using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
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

		private readonly Shader lit;
		private int coatedDraws;
		private readonly List<Object> assets = new List<Object>();
		private readonly Dictionary<(Material source, bool foliageOnly), Material> snowyMaterials = new Dictionary<(Material, bool), Material>();

		internal PineSnow(Shader lit) => this.lit = lit;

		internal void Free()
		{
			foreach (Object asset in assets) Object.Destroy(asset);
		}

		// A null entry keeps the original draw.
		internal Draw[][] Build()
		{
			var draws = new List<Draw[]>();
			foreach (Trees.Model model in Trees.Models)
			{
				int count = coatedDraws;
				foreach (Trees.Part part in model.Parts) AddDraws(model, part, draws);
				if (count == coatedDraws)
					Mod.Log.LogWarning("Pine snow found no foliage in " + model.Name);
			}
			Mod.Log.LogInfo($"Pine snow coated {coatedDraws} of {draws.Count} tree material slots.");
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
				var bare = new List<int>();
				var snowy = new List<int>();
				if (readable)
				{
					int[] faces = part.Mesh.GetTriangles(sub);
					for (int i = 0; i < faces.Length; i += 3)
					{
						Vector3 a = points[faces[i]], b = points[faces[i + 1]], c = points[faces[i + 2]];
						List<int> to = CatchesSnow(a, b, c, model.Height) ? snowy : bare;
						to.Add(faces[i]);
						to.Add(faces[i + 1]);
						to.Add(faces[i + 2]);
					}
				}
				// Tree cards may be steep or GPU-only. Paint the foliage in their atlas in that case.
				bool foliageOnly = snowy.Count == 0;
				Material snow = null;
				try
				{
					snow = SnowMaterial(source, foliageOnly);
				}
				catch (Exception e)
				{
					Mod.Log.LogWarning($"Pine snow skipped {source.name} ({source.shader.name}): {e.Message}");
				}
				if (snow == null)
				{
					draws.Add(null);
					continue;
				}
				coatedDraws++;
				if (foliageOnly)
				{
					draws.Add(new[] { new Draw(part.Mesh, sub, snow) });
					continue;
				}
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

		private static (Texture2D texture, string property) Albedo(Material source)
		{
			foreach (string name in new[] { "_BaseMap", "_MainTex", "_BaseColorMap", "_AlbedoMap", "_Albedo", "_DiffuseMap", "_ColorMap" })
				if (source.HasProperty(name) && source.GetTexture(name) is Texture2D texture)
				{
					if (texture != Texture2D.whiteTexture && texture != Texture2D.grayTexture)
						return (texture, name);
				}

			Texture2D candidate = null;
			string property = null;
			foreach (int id in source.GetTexturePropertyNameIDs())
			{
				if (!(source.GetTexture(id) is Texture2D texture) || texture == Texture2D.whiteTexture || texture == Texture2D.grayTexture) continue;
				if (Named(texture.name, "normal", "bump", "mask", "metal", "roughness", "noise", "wind", "occlusion", "detail")) continue;
				for (int i = 0; i < source.shader.GetPropertyCount(); i++)
				{
					if (source.shader.GetPropertyNameId(i) != id) continue;
					string name = source.shader.GetPropertyName(i);
					if (Named(name, "normal", "bump", "mask", "metal", "roughness", "noise", "wind", "occlusion", "detail")) break;
					if (texture == source.mainTexture || Named(name, "albedo", "diffuse", "basemap", "basecolor") ||
						Named(texture.name, "albedo", "diffuse", "leaf", "needles", "foliage"))
						return (texture, name);
					if (candidate == null)
					{
						candidate = texture;
						property = name;
					}
					break;
				}
			}
			return (candidate, property);
		}

		private Material SnowMaterial(Material source, bool foliageOnly)
		{
			var key = (source, foliageOnly);
			if (snowyMaterials.TryGetValue(key, out Material material)) return material;
			bool needleMaterial = Named(source.name, "needle", "foliage", "leaves", "leaf");
			Color sourceColour = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor")
				: source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white;
			var (texture, property) = Albedo(source);
			bool cutout = false;
			Texture2D painted = texture != null ? SnowTexture(texture, foliageOnly, needleMaterial, out cutout) : null;
			if (foliageOnly && painted == null && (texture != null || (!needleMaterial && !NeedleColour(sourceColour))))
			{
				snowyMaterials.Add(key, null);
				return null;
			}

			// Bind the painted atlas to the same URP Lit shader the world uses, including its cutout in colour and shadow passes.
			Color finish = painted != null ? Color.white : new Color(0.92f, 0.95f, 0.98f);
			material = source.shader == lit
				? new Material(source) { enableInstancing = true, hideFlags = HideFlags.HideAndDontSave }
				: Foliage.Plain(lit, finish);
			if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", finish);
			if (material.HasProperty("_Color")) material.SetColor("_Color", finish);
			material.name = source.name + " bough snow";
			assets.Add(material);
			snowyMaterials.Add(key, material);
			if (painted != null)
			{
				material.mainTexture = painted;
				if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", painted);
				material.mainTextureScale = source.GetTextureScale(property);
				material.mainTextureOffset = source.GetTextureOffset(property);
			}
			if (cutout && material.HasProperty("_AlphaClip"))
			{
				material.SetFloat("_AlphaClip", 1);
				material.SetFloat("_Cutoff", source.HasProperty("_Cutoff") ? Mathf.Clamp(source.GetFloat("_Cutoff"), 0.2f, 0.7f) : 0.45f);
				material.SetFloat("_Cull", source.HasProperty("_Cull") ? source.GetFloat("_Cull") : (float)CullMode.Off);
				material.EnableKeyword("_ALPHATEST_ON");
				material.SetOverrideTag("RenderType", "TransparentCutout");
				material.renderQueue = (int)RenderQueue.AlphaTest;
			}
			return material;
		}

		internal static Color32 SnowPixel(Color32 old, bool foliageOnly, bool needleMaterial, bool cutoutEdge, bool drift)
		{
			if (old.a == 0 || (foliageOnly && !needleMaterial && !cutoutEdge && !NeedleColour(old))) return old;
			var snow = new Color32(232, 241, 249, old.a);
			// Bright clumps and darker gaps keep snow legible from the road and retain the shape of the needles.
			return Color32.Lerp(old, snow, drift ? 0.96f : 0.30f);
		}

		private Texture2D SnowTexture(Texture2D texture, bool foliageOnly, bool needleMaterial, out bool cutout)
		{
			int width = Math.Min(texture.width, 1024), height = Math.Min(texture.height, 1024);
			RenderTexture previous = RenderTexture.active;
			RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
			var copy = new Texture2D(width, height, TextureFormat.RGBA32, true)
			{
				name = texture.name + " bough snow", filterMode = texture.filterMode, anisoLevel = texture.anisoLevel,
				wrapModeU = texture.wrapModeU, wrapModeV = texture.wrapModeV, hideFlags = HideFlags.HideAndDontSave
			};
			bool keep = false;
			cutout = false;
			try
			{
				Graphics.Blit(texture, rt);
				RenderTexture.active = rt;
				copy.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
				Color32[] pixels = copy.GetPixels32();
				int transparent = 0;
				foreach (Color32 pixel in pixels)
					if (pixel.a < 100) transparent++;
				cutout = transparent > pixels.Length / 100;
				bool tinted = false;
				const int patchSize = 64;
				var drifts = new bool[patchSize * patchSize];
				for (int j = 0; j < patchSize; j++)
					for (int i = 0; i < patchSize; i++)
						drifts[j * patchSize + i] = Noise.Gradient(0x5E017UL, i * 2, j * 2, 7) > -0.20;
				int dx = Math.Max(1, width / 32), dy = Math.Max(1, height / 32);
				for (int y = 0; y < height; y++)
				{
					for (int x = 0; x < width; x++)
					{
						int i = y * width + x;
						Color32 old = pixels[i];
						// Identify cutout branch cards even when a grey atlas is coloured by the original shader.
						// Fully opaque areas of a shared atlas can still contain bark.
						bool edge = cutout && (pixels[y * width + Math.Max(0, x - dx)].a < 100 ||
							pixels[y * width + Math.Min(width - 1, x + dx)].a < 100 ||
							pixels[Math.Max(0, y - dy) * width + x].a < 100 ||
							pixels[Math.Min(height - 1, y + dy) * width + x].a < 100);
						bool drift = drifts[(y * patchSize / height) * patchSize + x * patchSize / width];
						Color32 pale = SnowPixel(old, foliageOnly, needleMaterial, edge, drift);
						if (pale.r == old.r && pale.g == old.g && pale.b == old.b) continue;
						pixels[i] = pale;
						tinted = true;
					}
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
