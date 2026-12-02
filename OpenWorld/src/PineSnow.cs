using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HalfGripOpenWorld
{
	/// <summary>Seasonal texture overrides for the game's original pine materials.</summary>
	internal sealed class PineSnow
	{
		private const string StockAtlas = "uv map foliage";
		private const int AtlasWidth = 648, AtlasHeight = 670;
		private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
		private readonly string folder;
		private readonly Dictionary<(Material source, bool stockFoliage), Material> materials = new Dictionary<(Material, bool), Material>();
		private readonly Dictionary<Texture2D, Texture2D> textures = new Dictionary<Texture2D, Texture2D>();
		private readonly Dictionary<Texture2D, Texture2D> stockTextures = new Dictionary<Texture2D, Texture2D>();

		internal PineSnow(string modFolder)
		{
			folder = Path.Combine(modFolder, "textures", "winter-pines");
		}

		internal Material WinterMaterial(Mesh mesh, Material source)
		{
			if (source == null) return null;
			// The four original Forest canopies share the atlas with separate, opaque trunk meshes.
			bool stockFoliage = mesh.name is "Cube.036" or "Cube.002" or "Cube.004" or "Cube.005";
			var key = (source, stockFoliage);
			if (materials.TryGetValue(key, out Material winter)) return winter ?? source;

			foreach (int property in source.GetTexturePropertyNameIDs())
			{
				if (!(source.GetTexture(property) is Texture2D original)) continue;
				if (!textures.TryGetValue(original, out Texture2D replacement))
				{
					replacement = Load(original);
					textures.Add(original, replacement);
				}
				bool useStockSnow = replacement == null && stockFoliage && property == BaseMap &&
					original.name == StockAtlas && original.width == AtlasWidth && original.height == AtlasHeight;
				if (useStockSnow) replacement = StockTexture(original);
				if (replacement == null) continue;
				winter ??= new Material(source)
				{
					name = source.name + " (winter)", enableInstancing = source.enableInstancing,
					hideFlags = HideFlags.HideAndDontSave
				};
				winter.SetTexture(property, replacement);
				// The stock winter material uses white. The summer green tint would tint the snow too.
				if (useStockSnow && winter.HasProperty("_BaseColor")) winter.SetColor("_BaseColor", Color.white);
			}
			materials.Add(key, winter);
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
			foreach (Texture2D texture in stockTextures.Values)
				if (texture != null) count++;
			Mod.Log.LogInfo($"Pine snow prepared {count} winter textures. Source textures: {string.Join(", ", names)}");
		}

		private Texture2D StockTexture(Texture2D source)
		{
			if (stockTextures.TryGetValue(source, out Texture2D winter)) return winter;
			try
			{
				if ((SystemInfo.copyTextureSupport & CopyTextureSupport.Basic) == 0 || source.mipmapCount != 1)
					throw new NotSupportedException("The stock pine atlas requires a single-mip GPU texture copy.");

				winter = new Texture2D(AtlasWidth, AtlasHeight, source.graphicsFormat, TextureCreationFlags.None)
				{
					name = StockAtlas + " (stock snow)", filterMode = source.filterMode,
					anisoLevel = source.anisoLevel, mipMapBias = source.mipMapBias,
					wrapModeU = source.wrapModeU, wrapModeV = source.wrapModeV, hideFlags = HideFlags.HideAndDontSave
				};
				winter.Apply(false, true);
				Graphics.CopyTexture(source, 0, 0, winter, 0, 0);
				// Atlas coordinates start at bottom left. The dusted and green islands have identical alpha.
				// Keep the same UVs by copying the stock dusted island over the green island.
				Graphics.CopyTexture(source, 0, 0, 187, 19, 226, 214, winter, 0, 0, 410, 238);
			}
			catch (Exception e)
			{
				if (winter != null) Object.Destroy(winter);
				winter = null;
				Mod.Log.LogWarning("Pine snow could not copy the stock winter atlas: " + e.Message);
			}
			stockTextures.Add(source, winter);
			return winter;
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
			foreach (Texture2D texture in stockTextures.Values)
				if (texture != null) Object.Destroy(texture);
		}
	}
}
