using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HalfGripOpenWorld
{
	/// <summary>Seasonal texture overrides for the game's original pine materials.</summary>
	internal sealed class PineSnow
	{
		private readonly string folder;
		private readonly Dictionary<Material, Material> materials = new Dictionary<Material, Material>();
		private readonly Dictionary<Texture2D, Texture2D> textures = new Dictionary<Texture2D, Texture2D>();

		internal PineSnow(string modFolder)
		{
			folder = Path.Combine(modFolder, "textures", "winter-pines");
		}

		internal Material WinterMaterial(Material source)
		{
			if (source == null) return null;
			if (materials.TryGetValue(source, out Material winter)) return winter ?? source;

			foreach (int property in source.GetTexturePropertyNameIDs())
			{
				if (!(source.GetTexture(property) is Texture2D original)) continue;
				if (!textures.TryGetValue(original, out Texture2D replacement))
				{
					replacement = Load(original);
					textures.Add(original, replacement);
				}
				if (replacement == null) continue;
				winter ??= new Material(source)
				{
					name = source.name + " (winter)", enableInstancing = source.enableInstancing,
					hideFlags = HideFlags.HideAndDontSave
				};
				winter.SetTexture(property, replacement);
			}
			materials.Add(source, winter);
			return winter ?? source;
		}

		internal void Report()
		{
			int count = 0;
			var names = new SortedSet<string>(StringComparer.Ordinal);
			foreach (var pair in textures)
			{
				if (pair.Value != null) count++;
				names.Add($"{pair.Key.name} ({pair.Key.width}x{pair.Key.height})");
			}
			Mod.Log.LogInfo($"Pine snow loaded {count} winter textures. Source textures: {string.Join(", ", names)}");
		}

		private Texture2D Load(Texture2D source)
		{
			string name = source.name;
			if (string.IsNullOrEmpty(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
			string path = Path.Combine(folder, name + ".winter.png");
			if (!File.Exists(path)) return null;

			Texture2D winter = null;
			try
			{
				winter = new Texture2D(2, 2, TextureFormat.RGBA32, source.mipmapCount > 1)
				{
					name = name + " (winter)", filterMode = source.filterMode, anisoLevel = source.anisoLevel,
					mipMapBias = source.mipMapBias, wrapModeU = source.wrapModeU, wrapModeV = source.wrapModeV,
					hideFlags = HideFlags.HideAndDontSave
				};
				if (ImageConversion.LoadImage(winter, File.ReadAllBytes(path), true) &&
					winter.width == source.width && winter.height == source.height)
					return winter;

				Mod.Log.LogWarning($"Pine snow expected a {source.width}x{source.height} PNG at {path}.");
			}
			catch (Exception e)
			{
				Mod.Log.LogWarning($"Pine snow could not load {path}: {e.Message}");
			}
			if (winter != null) Object.Destroy(winter);
			return null;
		}

		internal void Free()
		{
			foreach (Material material in materials.Values)
				if (material != null) Object.Destroy(material);
			foreach (Texture2D texture in textures.Values)
				if (texture != null) Object.Destroy(texture);
		}
	}
}
