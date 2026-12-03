using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfGripOpenWorld
{
	/// <summary>The Christmas flyover is scenery, posed directly from the shared clock even when a race begins after dark.</summary>
	internal sealed class SantaFlyover : MonoBehaviour
	{
		private const float Units = 3.3f, TrailLife = 1.6f;
		private const int SparksPerSecond = 16;
		private const int TrailSamples = 1 + (int)(SparksPerSecond * TrailLife);
		private const double PreviewDuration = 10.0, PreviewInterval = 20.0;
		private static Task<SantaRoute> planning;
		private static readonly (float x, float y, float z, float phase, float scale)[] Formation =
		{
			(-0.80f, 0.02f, 3.25f, 0.32f, 1.06f), (0.80f, 0.03f, 3.34f, 2.71f, 1.06f),
			(-0.81f, 0.14f, 5.80f, 4.58f, 1.06f), (0.81f, 0.19f, 5.90f, 1.33f, 1.06f),
			(0f, 0.35f, 8.51f, 3.82f, 1.12f),
		};

		private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
		private readonly Transform[][] team = new Transform[Formation.Length][];
		private readonly ParticleSystem.Particle[] sparkParticles = new ParticleSystem.Particle[2 * TrailSamples];
		private readonly (int sample, double x, float y, double z, Quaternion rotation, float effort)[] trail =
			new (int, double, float, double, Quaternion, float)[TrailSamples];
		private readonly ParticleSystem.Particle[] haloParticles = new ParticleSystem.Particle[2];
		private WorldAssets assets;
		private Deer deer;
		private Shader lit;
		private TrackManager track;
		private Transform rig, nose;
		private Vector3[] hooks;
		private SleighHarness harness;
		private ParticleSystem sparkles, halos;
		private AudioSource bells;
		private Quaternion[] gather, extend;
		private SantaRoute route;
		private double startHour, previousFlight;
		private bool solo, preview;
		private double previewStarted, previewX, previewZ;
		private float previewY;
		private Vector3 previewDirection;
		private Quaternion previewRotation;

		internal void Setup(TrackManager tm, Shader shader, WorldAssets owner, Deer wildlife)
		{
			track = tm;
			lit = shader;
			assets = owner;
			deer = wildlife;
			startHour = Sky.StartHourOf(Weather.Seed);
			solo = !EventLink.InRoom;
		}

		private void LateUpdate()
		{
			try
			{
				Step();
			}
			catch (Exception e)
			{
				if (rig != null) rig.gameObject.SetActive(false);
				enabled = false;
				Mod.Log.LogWarning("Santa's flyover could not run: " + e);
			}
		}

		private void Step()
		{
			if (track == null || track.playerCarController == null) return;
			Transform car = track.playerCarController.transform;
			if (Mod.SantaFlyoverTest.Value)
			{
				double now = Time.timeAsDouble;
				if (!preview || now - previewStarted >= PreviewInterval)
				{
					if (!preview) Mod.Log.LogInfo("Santa flyover test enabled. The sleigh will cross in front of the car every 20 seconds.");
					BeginPreview(car, now);
				}
				ShowFlight(now - previewStarted, PreviewDuration, car.position);
				return;
			}

			if (preview) ResetTrail();
			preview = false;
			RaceSeason season = Weather.Season;
			if (season?.Date == null || !season.Decorations)
			{
				Hide();
				return;
			}
			if (route == null)
			{
				planning ??= Task.Run(() => new SantaRoute());
				if (!planning.IsCompleted) return;
				route = planning.GetAwaiter().GetResult();
				Mod.Info($"Santa flyover: {route.Homes} homes within {route.FarthestHome / Units:0.0} m, {route.Length / 3300.0:0.0} km in {SantaRoute.Duration / 60.0:0} min");
			}

			double clock = track.TimeSinceRaceStart + (solo ? (double)Sky.Skipped : 0.0);
			double flight = SantaRoute.FlightTime(startHour, clock, Sky.DaySeconds);
			ShowFlight(flight, SantaRoute.Duration, car.position);
		}

		private void BeginPreview(Transform car, double now)
		{
			ResetTrail();
			Vector3 forward = Vector3.ProjectOnPlane(car.forward, Vector3.up).normalized;
			if (forward == Vector3.zero) forward = Vector3.forward;
			Vector3 crossing = car.position + forward * (42f * Units);
			Origin.World(crossing, out previewX, out previewZ);
			previewY = Mathf.Max(car.position.y, (float)WorldGen.Height(previewX, previewZ)) + 10f * Units;
			previewDirection = Vector3.Cross(forward, Vector3.up);
			previewRotation = Quaternion.LookRotation(previewDirection);
			previewStarted = now;
			preview = true;
		}

		private void Hide()
		{
			if (rig != null && rig.gameObject.activeSelf) rig.gameObject.SetActive(false);
		}

		private void ShowFlight(double flight, double duration, Vector3 car)
		{
			if (flight >= duration)
			{
				Hide();
				return;
			}
			Quaternion rotation = FlightPose(flight, out Vector3 position, out _);
			if ((position - car).sqrMagnitude > 4100f * 4100f)
			{
				Hide();
				return;
			}
			if (rig == null) Build();

			rig.SetPositionAndRotation(position, rotation);
			PoseTeam(flight);
			harness.Draw(rig, hooks, team, (float)flight);

			bool starting = !rig.gameObject.activeSelf;
			if (starting)
			{
				rig.gameObject.SetActive(true);
				sparkles?.Play(false);
				halos?.Play(false);
			}
			if (starting || !bells.isPlaying || Math.Abs(flight - previousFlight) > 0.3)
			{
				bells.timeSamples = (int)(flight * bells.clip.frequency) % bells.clip.samples;
				bells.Play();
			}
			previousFlight = flight;
			bells.volume = 0.72f * Mathf.Clamp01((float)flight / 1.25f) * Mathf.Clamp01((float)(duration - flight) / 1.25f);
			DrawEffects(flight, duration);
		}

		private void Build()
		{
			rig = Child("Santa's flying sleigh", transform).transform;
			rig.gameObject.SetActive(false);
			Mesh sleigh = SleighAssets.Model(lit, assets, owned, out Material[] sleighMaterials, out hooks);
			rig.gameObject.AddComponent<MeshFilter>().sharedMesh = sleigh;
			rig.gameObject.AddComponent<MeshRenderer>().sharedMaterials = sleighMaterials;

			if (!deer.FlyoverBuck(assets, out Mesh buck, out Material[] buckMaterials))
			{
				throw new InvalidOperationException("The shared winter buck mesh is unavailable");
			}
			gather = DeerMesh.Poses[DeerMesh.Pose("gather")];
			extend = DeerMesh.Poses[DeerMesh.Pose("extend")];
			for (int i = 0; i < team.Length; i++)
			{
				var member = Formation[i];
				GameObject go = Child(i == team.Length - 1 ? "Lead deer" : "Flying buck", rig);
				go.transform.localPosition = ModelPoint(member.x, member.y, member.z);
				go.transform.localScale = Vector3.one * member.scale;
				Deer.MakeRig(go, buck, buckMaterials, out team[i]).shadowCastingMode = ShadowCastingMode.Off;
			}
			nose = Child("Lead deer's red nose", team[4][5]).transform;
			nose.localPosition = ModelPoint(0f, -0.031f, 0.265f);
			nose.localScale = 2f * Units * new Vector3(0.045f, 0.034f, 0.032f);
			GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
			Collider collider = sphere.GetComponent<Collider>();
			collider.enabled = false;
			Destroy(collider);
			sphere.transform.SetParent(nose, false);
			MeshRenderer core = sphere.GetComponent<MeshRenderer>();
			core.shadowCastingMode = ShadowCastingMode.Off;
			Material red = SleighAssets.Lit(lit, assets, "Glowing red nose", new Color(0.85f, 0.024f, 0.014f), 0.24f);
			SleighAssets.Emit(red, new Color(3.8f, 0.065f, 0.015f));
			core.sharedMaterial = red;

			harness = new SleighHarness(rig, team, lit, assets, owned);
			sparkles = Particles("Runner sparkles", "runner-spark.png", sparkParticles.Length);
			halos = Particles("Lead nose halo", "nose-halo.png", haloParticles.Length);
			if (sparkles == null || halos == null) Mod.Log.LogWarning("Santa's particle shader is unavailable");

			bells = rig.gameObject.AddComponent<AudioSource>();
			bells.clip = SleighAssets.Bells(owned);
			bells.playOnAwake = false;
			bells.loop = true;
			bells.spatialBlend = 1f;
			bells.outputAudioMixerGroup = SoundController.AmbientGroup;
			bells.dopplerLevel = 0f;
			bells.minDistance = 15f * Units;
			bells.maxDistance = 420f * Units;
			bells.rolloffMode = AudioRolloffMode.Custom;
			bells.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(
				new Keyframe(0f, 1f), new Keyframe(0.15f, 0.8f), new Keyframe(0.42f, 0.32f),
				new Keyframe(0.74f, 0.07f), new Keyframe(1f, 0f)));
			if (preview) Mod.Log.LogInfo("Santa flyover test: sleigh, five deer and bell recording loaded.");
		}

		internal static GameObject Child(string name, Transform parent)
		{
			GameObject child = new GameObject(name) { layer = parent.gameObject.layer };
			child.transform.SetParent(parent, false);
			return child;
		}

		internal static Vector3 ModelPoint(float x, float y, float z) => new Vector3(-x, y, z) * Units;

		private void PoseTeam(double flight)
		{
			float stride = (float)(flight * 1.74 % 1.0) * 2f * Mathf.PI;
			for (int i = 0; i < team.Length; i++)
			{
				float phase = stride + Formation[i].phase;
				float amount = 0.5f - 0.5f * Mathf.Cos(phase);
				Transform[] bones = team[i];
				for (int b = 0; b < bones.Length; b++)
				{
					bones[b].localRotation = Quaternion.Slerp(gather[b], extend[b], amount);
				}
				float bob = 0.115f * Units * Mathf.Max(0f, Mathf.Sin(phase - 0.6f));
				bones[0].localPosition = DeerMesh.Offsets[0] + Vector3.up * bob;
			}
		}

		private Quaternion FlightPose(double flight, out Vector3 position, out float effort)
		{
			if (preview)
			{
				float distance = (float)(flight - PreviewDuration * 0.5) * (14f * Units);
				position = Origin.Local(previewX, previewY, previewZ) + previewDirection * distance;
				effort = 0f;
				return previewRotation;
			}
			route.At(flight, out SantaRoute.Point point, out double height);
			position = Origin.Local(point.X, (float)height, point.Z);
			route.Attitude(flight, out double yaw, out double climb, out double turnRate);
			float roll = Mathf.Clamp((float)turnRate * Mathf.Rad2Deg * 0.68f, -26f, 26f);
			effort = Mathf.Clamp01(Mathf.Abs(roll) / 26f + Mathf.Max(0f, (float)climb) * 3f);
			return Quaternion.Euler(0f, (float)yaw * Mathf.Rad2Deg, 0f) *
				Quaternion.Euler(-(float)climb * Mathf.Rad2Deg, 0f, -roll);
		}

		private ParticleSystem Particles(string name, string texture, int count)
		{
			Material material = SleighAssets.Sprite(assets, texture);
			if (material == null) return null;
			GameObject go = Child(name, rig);
			ParticleSystem ps = go.AddComponent<ParticleSystem>();
			var main = ps.main;
			main.playOnAwake = false;
			main.maxParticles = count;
			main.simulationSpace = ParticleSystemSimulationSpace.Local;
			main.scalingMode = ParticleSystemScalingMode.Local;
			var emission = ps.emission;
			emission.enabled = false;
			var shape = ps.shape;
			shape.enabled = false;
			ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
			renderer.sharedMaterial = material;
			renderer.renderMode = ParticleSystemRenderMode.Billboard;
			renderer.alignment = ParticleSystemRenderSpace.View;
			renderer.shadowCastingMode = ShadowCastingMode.Off;
			renderer.receiveShadows = false;
			return ps;
		}

		private void DrawEffects(double flight, double duration)
		{
			if (halos != null)
			{
				// Two steady billboards just in front of the red core, following the posed head.
				Vector3 point = rig.InverseTransformPoint(nose.position + nose.forward * (0.05f * Units));
				haloParticles[0] = Particle(point, 0.70f * Units, new Color(1f, 0.08f, 0.034f, 0.56f));
				haloParticles[1] = Particle(point, 0.24f * Units, new Color(1f, 0.12f, 0.055f, 0.85f));
				halos.SetParticles(haloParticles, 2);
			}
			if (sparkles == null) return;

			// Cache each birth in world coordinates. A clock jump just fills the missing part of the trail.
			int count = 0;
			float fadeOut = Mathf.Clamp01((float)(duration - flight) / TrailLife);
			int last = (int)(flight * SparksPerSecond);
			for (int index = last; index >= 0; index--)
			{
				double birth = (double)index / SparksPerSecond;
				float age = (float)((flight - birth) / TrailLife);
				if (age >= 1f) break;
				ref var spark = ref trail[index % TrailSamples];
				// Zero marks an empty slot, including after switching out of the preview route.
				if (spark.sample != index + 1)
				{
					Quaternion rotation = FlightPose(birth, out Vector3 position, out float effort);
					Origin.World(position, out double x, out double z);
					spark = (index + 1, x, position.y, z, rotation, effort);
				}
				Vector3 centre = Origin.Local(spark.x, spark.y, spark.z);
				for (int side = -1; side <= 1; side += 2)
				{
					uint hash = (uint)Noise.Mix((ulong)(index * 2 + (side + 1) / 2));
					float jitter = (hash & 255) / 255f - 0.5f;
					Vector3 point = centre + spark.rotation * ModelPoint(side * (0.76f + jitter * age * 0.4f), 0.18f, -1.63f);
					point.y -= age * 0.53f * Units;
					float alpha = fadeOut * Mathf.Pow(1f - age, 1.45f) * (0.65f + 0.27f * spark.effort);
					float size = (0.12f + ((hash >> 8) & 255) * (0.16f / 255f)) * Units;
					sparkParticles[count++] = Particle(rig.InverseTransformPoint(point), size, new Color(1f, 0.88f, 0.62f, alpha));
				}
			}
			sparkles.SetParticles(sparkParticles, count);
		}

		private void ResetTrail() => Array.Clear(trail, 0, trail.Length);

		private static ParticleSystem.Particle Particle(Vector3 point, float size, Color tint)
		{
			return new ParticleSystem.Particle { position = point, startSize = size, startColor = tint, startLifetime = 1f, remainingLifetime = 1f };
		}

		private void OnDestroy()
		{
			foreach (UnityEngine.Object item in owned) Destroy(item);
		}
	}
}
