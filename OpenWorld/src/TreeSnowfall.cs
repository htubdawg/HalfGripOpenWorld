using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfGripOpenWorld
{
	/// <summary>Snow shaken loose by an impact. The flakes and precipitation stay at the impact site across origin shifts.</summary>
	internal sealed class TreeSnowfall : MonoBehaviour
	{
		private const float Duration = 2.8f;
		private readonly (Vector3 centre, float at, float radius)[] flurries = new (Vector3, float, float)[16];
		private int next;
		private float latest = float.NegativeInfinity;
		private Shader shader;
		private ParticleSystem particles;
		private ParticleSystemRenderer flakes;
		private Mesh mesh;
		private Material material;
		private bool visible = true, visualFailed;

		internal void Setup(Shader lit) => shader = lit;

		internal void Drop(Vector3 foot, float height, float radius)
		{
			Vector3 centre = transform.InverseTransformPoint(foot);
			latest = Time.time;
			flurries[next] = (centre, latest, Mathf.Clamp(radius * 2f, 22f, 38f));
			next = (next + 1) % flurries.Length;
			if (!visible || visualFailed) return;
			try
			{
				if (particles == null) CreateParticles();
				particles.Play();
				Vector3 drift = WeatherView.Wind * 0.45f;
				var rng = new Rng(Noise.Mix((ulong)Time.frameCount * 16UL + (ulong)next));
				for (int i = 0; i < 96; i++)
				{
					float turn = (float)rng.Range(0, 2 * Mathf.PI);
					Vector3 outward = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn));
					float y = (float)rng.Range(0.27, 0.92);
					float spread = radius * (1f - y) * (float)rng.Range(0.2, 1.3);
					bool clump = i < 16;
					var flake = new ParticleSystem.EmitParams
					{
						position = centre + outward * spread + Vector3.up * (y * height),
						velocity = drift + outward * (float)rng.Range(0.6, 3.6) - Vector3.up * (float)rng.Range(1.6, 4.5),
						startSize = clump ? (float)rng.Range(0.45, 0.85) : (float)rng.Range(0.13, 0.36),
						startLifetime = (float)rng.Range(1.15, Duration),
						rotation3D = new Vector3((float)rng.Range(0, 360), (float)rng.Range(0, 360), (float)rng.Range(0, 360))
					};
					particles.Emit(flake, 1);
				}
			}
			catch (Exception e)
			{
				visualFailed = true;
				Mod.Log.LogWarning("Could not draw an impact snow flurry: " + e.Message);
			}
		}

		internal float At(Vector3 car)
		{
			float now = Time.time;
			if (now - latest >= Duration) return 0f;
			Vector3 local = transform.InverseTransformPoint(car);
			float snow = 0f;
			foreach (var (centre, at, radius) in flurries)
			{
				float age = now - at;
				if (radius <= 0f || age >= Duration) continue;
				Vector3 delta = local - centre;
				float proximity = 1f - Mathf.Clamp01(delta.magnitude / radius);
				float remaining = 1f - age / Duration;
				snow = Mathf.Max(snow, Mathf.SmoothStep(0f, 1f, proximity) * remaining);
			}
			return snow;
		}

		internal void SetVisible(bool show)
		{
			if (visible == show) return;
			visible = show;
			if (flakes != null) flakes.enabled = show;
		}

		private void CreateParticles()
		{
			RoadMeshData model = Snowmen.Build(true);
			mesh = new Mesh { name = "OpenWorld Impact Snow Flake", vertices = model.Vertices, normals = model.Normals,
				triangles = model.Triangles[0] };
			material = Foliage.Plain(shader, new Color(0.91f, 0.95f, 1f));

			var go = new GameObject("Impact snow flurries");
			go.SetActive(false);
			go.transform.SetParent(transform, false);
			particles = go.AddComponent<ParticleSystem>();
			var main = particles.main;
			main.loop = false;
			main.playOnAwake = false;
			main.maxParticles = 768;
			main.gravityModifier = 0.12f;
			main.simulationSpace = ParticleSystemSimulationSpace.Local;
			main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
			var emission = particles.emission;
			emission.enabled = false;
			var shape = particles.shape;
			shape.enabled = false;
			var size = particles.sizeOverLifetime;
			size.enabled = true;
			size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
				new Keyframe(0f, 1f), new Keyframe(0.65f, 1f), new Keyframe(1f, 0f)));
			flakes = go.GetComponent<ParticleSystemRenderer>();
			flakes.renderMode = ParticleSystemRenderMode.Mesh;
			flakes.mesh = mesh;
			flakes.sharedMaterial = material;
			flakes.shadowCastingMode = ShadowCastingMode.Off;
			go.SetActive(true);
		}

		private void OnDestroy()
		{
			if (mesh != null) Destroy(mesh);
			if (material != null) Destroy(material);
		}
	}
}
