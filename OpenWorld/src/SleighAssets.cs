using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfGripOpenWorld
{
	/// <summary>Loads the reviewed sleigh and effects from the mod's shipped files.</summary>
	internal static class SleighAssets
	{
		private static string PathTo(string file) => Path.Combine(Mod.Ctx.Folder, "santa", file);
		private static Vector3 Vector(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

		internal static Mesh Model(Shader shader, WorldAssets assets, List<UnityEngine.Object> owned, out Material[] materials, out Vector3[] hooks)
		{
			using BinaryReader r = new BinaryReader(File.OpenRead(PathTo("sleigh.mesh")));
			if (r.ReadUInt32() != 0x31474c53) throw new InvalidDataException("Unknown sleigh mesh format");
			hooks = new[] { Vector(r), Vector(r) };
			Texture2D[] textures = new Texture2D[r.ReadInt32()];
			for (int i = 0; i < textures.Length; i++)
			{
				textures[i] = Texture("Sleigh paint " + i, r.ReadBytes(r.ReadInt32()), true);
				owned.Add(textures[i]);
			}
			Vector3[] vertices = new Vector3[r.ReadInt32()], normals = new Vector3[vertices.Length];
			Vector2[] uv = new Vector2[vertices.Length];
			for (int i = 0; i < vertices.Length; i++)
			{
				vertices[i] = Vector(r);
				normals[i] = Vector(r);
				uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
			}
			Mesh mesh = new Mesh { name = "Santa's sleigh" };
			owned.Add(mesh);
			mesh.vertices = vertices;
			mesh.normals = normals;
			mesh.uv = uv;
			materials = new Material[r.ReadInt32()];
			mesh.subMeshCount = materials.Length;
			for (int i = 0; i < materials.Length; i++)
			{
				string name = r.ReadString();
				Color colour = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
				Vector3 glow = Vector(r);
				float metallic = r.ReadSingle(), smoothness = r.ReadSingle();
				int texture = r.ReadInt32();
				bool doubleSided = r.ReadBoolean();
				Material mat = materials[i] = Lit(shader, assets, name, colour.gamma, smoothness);
				if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
				if (doubleSided && mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
				if (glow.sqrMagnitude > 0) Emit(mat, new Color(glow.x, glow.y, glow.z).gamma);
				if (texture >= 0) SetTexture(mat, textures[texture]);
				int[] triangles = new int[r.ReadInt32()];
				for (int j = 0; j < triangles.Length; j++) triangles[j] = r.ReadUInt16();
				mesh.SetTriangles(triangles, i, false);
			}
			mesh.RecalculateBounds();
			mesh.UploadMeshData(true);
			return mesh;
		}

		internal static Material Lit(Shader shader, WorldAssets assets, string name, Color colour, float smoothness)
		{
			Material mat = new Material(shader) { name = name, hideFlags = HideFlags.HideAndDontSave };
			assets.Add(mat);
			if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", colour);
			if (mat.HasProperty("_Color")) mat.SetColor("_Color", colour);
			if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
			return mat;
		}

		internal static void Emit(Material mat, Color colour)
		{
			if (!mat.HasProperty("_EmissionColor")) return;
			mat.EnableKeyword("_EMISSION");
			mat.SetColor("_EmissionColor", colour);
		}

		internal static Material Sprite(WorldAssets assets, string file)
		{
			Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
			if (shader == null) shader = Shader.Find("Particles/Additive");
			if (shader == null) return null;
			Material mat = new Material(shader) { name = file, hideFlags = HideFlags.HideAndDontSave };
			assets.Add(mat);
			mat.SetOverrideTag("RenderType", "Transparent");
			mat.renderQueue = (int)RenderQueue.Transparent;
			if (mat.HasProperty("_Surface"))
			{
				mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
				mat.SetFloat("_Surface", 1);
				mat.SetFloat("_Blend", 2);
				mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
				mat.SetFloat("_DstBlend", (float)BlendMode.One);
				mat.SetFloat("_ZWrite", 0);
				if (mat.HasProperty("_ZTest")) mat.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
			}
			Texture2D texture = Texture(file, File.ReadAllBytes(PathTo(file)), false);
			texture.hideFlags = HideFlags.HideAndDontSave;
			SetTexture(mat, texture);
			return mat;
		}

		private static void SetTexture(Material mat, Texture2D texture)
		{
			if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
			if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", texture);
		}

		private static Texture2D Texture(string name, byte[] png, bool point)
		{
			Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, point)
			{
				name = name, filterMode = point ? FilterMode.Point : FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
			};
			if (ImageConversion.LoadImage(texture, png, true)) return texture;
			UnityEngine.Object.Destroy(texture);
			throw new InvalidDataException("Could not load " + name);
		}

		internal static AudioClip Bells(List<UnityEngine.Object> owned)
		{
			using BinaryReader r = new BinaryReader(File.OpenRead(PathTo("sleigh-bells.wav")), Encoding.ASCII);
			if (r.ReadUInt32() != 0x46464952) throw new InvalidDataException("Expected a RIFF recording");
			r.ReadInt32();
			if (r.ReadUInt32() != 0x45564157) throw new InvalidDataException("Expected a WAVE recording");
			int rate = 0;
			while (r.BaseStream.Position + 8 <= r.BaseStream.Length)
			{
				uint tag = r.ReadUInt32();
				int size = r.ReadInt32();
				long next = r.BaseStream.Position + size + (size & 1);
				if (size < 0 || next > r.BaseStream.Length) break;
				if (tag == 0x20746d66 && size >= 16)
				{
					if (r.ReadUInt16() != 1 || r.ReadUInt16() != 1) break;
					rate = r.ReadInt32();
					r.ReadInt32();
					r.ReadUInt16();
					if (r.ReadUInt16() != 16) break;
				}
				if (tag == 0x61746164 && rate > 0)
				{
					float[] samples = new float[size / 2];
					for (int i = 0; i < samples.Length; i++) samples[i] = r.ReadInt16() / 32768f;
					AudioClip clip = AudioClip.Create("Santa's sleigh bells", samples.Length, 1, rate, false);
					owned.Add(clip);
					clip.SetData(samples, 0);
					return clip;
				}
				r.BaseStream.Position = next;
			}
			throw new InvalidDataException("Expected a mono, 16-bit PCM sleigh bell loop");
		}
	}
}
