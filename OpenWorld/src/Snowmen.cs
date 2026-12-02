using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfGripOpenWorld
{
	internal static class Snowmen
	{
		internal const double Cover = 0.25;
		internal const float Radius = 2.1f;
		internal const float LeaveDistance = 160f, ReturnDistance = 90f;
		internal static readonly Color[] Colours =
		{
			new Color32(234, 242, 249, 255), new Color32(31, 34, 41, 255),
			new Color32(187, 36, 47, 255), new Color32(231, 119, 43, 255)
		};

		private static readonly Lazy<Site[]> sites = new Lazy<Site[]>(FindSites);
		private static readonly TerrainGrid terrain = new TerrainGrid(0, 0, 0, null);
		/// <summary>The public sites. Residential sites are placed as each tile builds its houses.</summary>
		internal static IReadOnlyList<Site> Sites => sites.Value;

		internal readonly struct Site
		{
			internal readonly double X, Z;
			internal readonly float Y, Yaw;
			internal readonly Parks.Park Park;

			internal Site(double x, float y, double z, float yaw, Parks.Park park = null)
			{
				X = x;
				Y = y;
				Z = z;
				Yaw = yaw;
				Park = park;
			}
		}

		private static Site[] FindSites()
		{
			var result = new List<Site>();
			Town.Lot shop = Town.Shoopz;
			if (shop != null)
			{
				double u = -(Town.ShoopzStoreW + shop.W) * 0.25;
				Town.World(shop, u, Town.ShoopzStoreV + 8, out double x, out double z);
				result.Add(new Site(x, (float)(Town.Surface(shop, u) + Network.Lift), z,
					Mathf.Atan2((float)shop.Dz, (float)-shop.Dx) * Mathf.Rad2Deg));
			}
			foreach (Parks.Park park in Parks.All)
			{
				var rng = new Rng(Noise.Mix(WorldGen.Seed + 841 + (ulong)(long)park.X * 0x9E3779B97F4A7C15UL + (ulong)(long)park.Z));
				int target = 1 + (int)(rng.NextU64() % 3);
				var cells = new List<int>(park.Cells);
				for (int i = 0; i < park.Mask.Length; i++)
					if (park.Mask[i]) cells.Add(i);
				// Try lawn cells in a stable random order so parks with long or irregular lawns get a spread of sites.
				for (int i = 0; i < cells.Count && target > 0; i++)
				{
					int j = i + (int)(rng.NextU64() % (ulong)(cells.Count - i));
					(cells[i], cells[j]) = (cells[j], cells[i]);
					int cell = cells[i];
					double x = park.Ox + (cell % park.W + 0.5) * Parks.CellSize;
					double z = park.Oz + (cell / park.W + 0.5) * Parks.CellSize;
					if (park.ChristmasTree is (double tx, double tz) && ChristmasMesh.Near(x, z, tx, tz, 17)) continue;
					if (Parks.Pond(x, z, 10, out _) || !Network.Claims(x, z, -1, 0, Network.Verge + Radius) ||
						Town.Taken(x, z, 4) || !Parks.Fits(x, z, park) || !ChristmasMesh.LevelLawn(x, z, Radius) ||
						result.Exists(site => ChristmasMesh.Near(x, z, site.X, site.Z, 30))) continue;
					result.Add(new Site(x, (float)terrain.At(x, z), z, (float)rng.Range(0, 360), park));
					target--;
				}
			}
			return result.ToArray();
		}

		internal static Site? AtHome(ulong hash, double cx, double cz, double dx, double dz, double width, double depth, Buildings.Data buildings)
		{
			double side = Plots.Unit(hash, 22) < 0.5 ? -1 : 1;
			// Try each side of the front door first. Terraces built against the sidewalk can use their back gardens.
			for (int k = 0; k < 4; k++)
			{
				double u = width * 0.28 * (k % 2 == 0 ? side : -side);
				double v = (depth * 0.5 + 4.5) * (k < 2 ? -1 : 1);
				double x = cx + dx * u - dz * v, z = cz + dz * u + dx * v;
				if (!WorldGen.Inside(x, z) || !Network.Claims(x, z, -1, 0, Network.Verge + Radius) ||
					Town.Taken(x, z, Radius) || Parks.At(x, z) || Signs.Near(x, z, Radius) ||
					buildings.Boxes.Exists(box => Overlaps(x, z, box)) ||
					buildings.Snowmen?.Exists(site => ChristmasMesh.Near(x, z, site.X, site.Z, 2 * Radius)) == true ||
					!ChristmasMesh.LevelLawn(x, z, Radius)) continue;
				double y = terrain.At(x, z), water = Rivers.DrawnWater(x, z);
				if (!double.IsNaN(water) && y - Network.Lift <= water + 0.5) continue;
				return new Site(x, (float)y, z, Mathf.Atan2((float)dz, (float)-dx) * Mathf.Rad2Deg);
			}
			return null;
		}

		private static bool Overlaps(double x, double z, (double x, double z, double dx, double dz, double w, double d) box)
		{
			double rx = x - box.x, rz = z - box.z;
			return Math.Abs(rx * box.dx + rz * box.dz) < box.w * 0.5 + Radius &&
				Math.Abs(rz * box.dx - rx * box.dz) < box.d * 0.5 + Radius;
		}

		internal static RoadMeshData Build(bool fragments = false)
		{
			var vertices = new List<Vector3>();
			var uv = new List<Vector2>();
			var normals = new List<Vector3>();
			var faces = new List<int>();
			void Face(int colour, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
			{
				Vector3 n = Vector3.Cross(b - a, c - a);
				if (n.sqrMagnitude < 0.000001f) return;
				if (Vector3.Dot(n, outward) < 0)
				{
					(b, c) = (c, b);
					n = -n;
				}
				n.Normalize();
				Vector2 swatch = new Vector2((colour + 0.5f) / Colours.Length, 0.5f);
				int first = vertices.Count;
				faces.Add(first);
				faces.Add(first + 1);
				faces.Add(first + 2);
				vertices.Add(a);
				vertices.Add(b);
				vertices.Add(c);
				for (int i = 0; i < 3; i++)
				{
					normals.Add(n);
					uv.Add(swatch);
				}
			}

			void Ball(int colour, Vector3 centre, Vector3 radii, int sides, int rings)
			{
				Vector3 Point(int i, int j)
				{
					float a = i * (2 * Mathf.PI / sides), b = j * (Mathf.PI / rings);
					return centre + Vector3.Scale(radii, new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b)));
				}
				for (int j = 0; j < rings; j++)
				{
					for (int i = 0; i < sides; i++)
					{
						Vector3 a = Point(i, j), b = Point(i + 1, j), c = Point(i, j + 1), d = Point(i + 1, j + 1);
						Vector3 outward = (a + b + c + d) * 0.25f - centre;
						Face(colour, a, b, c, outward);
						Face(colour, c, b, d, outward);
					}
				}
			}

			void HatBand(float low, float high, float radius, int colour)
			{
				for (int i = 0; i < 12; i++)
				{
					float a = i * Mathf.PI / 6, b = (i + 1) * Mathf.PI / 6;
					var p = new Vector3(radius * Mathf.Cos(a), 0, radius * Mathf.Sin(a));
					var q = new Vector3(radius * Mathf.Cos(b), 0, radius * Mathf.Sin(b));
					Vector3 pl = p + Vector3.up * low, ql = q + Vector3.up * low;
					Vector3 ph = p + Vector3.up * high, qh = q + Vector3.up * high;
					Face(colour, pl, ql, ph, p + q);
					Face(colour, ph, ql, qh, p + q);
					Face(colour, Vector3.up * high, ph, qh, Vector3.up);
					Face(colour, Vector3.up * low, pl, ql, Vector3.down);
				}
			}

			if (fragments)
				Ball(0, Vector3.zero, new Vector3(0.45f, 0.36f, 0.41f), 6, 3);
			else
			{
				Ball(0, Vector3.up * 1.55f, new Vector3(2.1f, 1.8f, 2.1f), 12, 7);
				Ball(0, Vector3.up * 3.8f, new Vector3(1.56f, 1.59f, 1.56f), 12, 7);
				Ball(0, Vector3.up * 5.8f, Vector3.one * 1.2f, 12, 7);
				Ball(2, Vector3.up * 4.99f, new Vector3(1.13f, 0.28f, 1.12f), 12, 4);
				Ball(2, new Vector3(0.55f, 4.5f, 1.01f), new Vector3(0.29f, 0.69f, 0.25f), 8, 5);
				foreach (float x in new[] { -0.44f, 0.44f })
					Ball(1, new Vector3(x, 6.12f, 1.08f), Vector3.one * 0.17f, 6, 4);
				Vector3 nose = new Vector3(0, 5.79f, 1.95f);
				for (int i = 0; i < 8; i++)
				{
					float a = i * Mathf.PI / 4, b = (i + 1) * Mathf.PI / 4;
					Vector3 p = new Vector3(0.23f * Mathf.Cos(a), 5.87f + 0.23f * Mathf.Sin(a), 1.09f);
					Vector3 q = new Vector3(0.23f * Mathf.Cos(b), 5.87f + 0.23f * Mathf.Sin(b), 1.09f);
					Face(3, p, q, nose, p + q - new Vector3(0, 11.74f, 2.18f));
				}
				foreach (float y in new[] { 3.35f, 3.95f, 4.5f })
					Ball(1, new Vector3(0, y, y > 4.4f ? 1.38f : 1.52f), Vector3.one * 0.15f, 6, 4);
				HatBand(6.61f, 6.83f, 1.36f, 1);
				HatBand(6.83f, 7.08f, 0.93f, 2);
				HatBand(7.08f, 7.85f, 0.93f, 1);
			}
			return new RoadMeshData { Vertices = vertices.ToArray(), Uv = uv.ToArray(),
				Normals = normals.ToArray(), Triangles = new[] { faces.ToArray() } };
		}
	}

	/// <summary>A car drives through the snow. A broken prop resets only after the local player leaves and returns.</summary>
	internal sealed class Snowman : MonoBehaviour
	{
		private Rigidbody player;
		private Renderer model;
		private Collider trigger;
		private Mesh fragment;
		private ParticleSystem burst;
		private bool left;

		internal void Setup(Rigidbody car, Mesh debris)
		{
			player = car;
			model = GetComponent<MeshRenderer>();
			fragment = debris;
			var shape = gameObject.AddComponent<CapsuleCollider>();
			shape.center = Vector3.up * 3.4f;
			shape.height = 7.2f;
			shape.radius = Snowmen.Radius;
			shape.isTrigger = true;
			trigger = shape;
			enabled = false; // Unity still sends physics events to disabled behaviours.
		}

		private void OnTriggerEnter(Collider other) => Hit(other);
		private void OnTriggerStay(Collider other) => Hit(other);

		private void Hit(Collider other)
		{
			if (enabled || player == null || other.attachedRigidbody != player || player.linearVelocity.sqrMagnitude < 36f) return;
			trigger.enabled = false;
			model.enabled = false;
			left = false;
			enabled = true;
			if (burst == null) burst = CreateBurst();
			burst.Play();
			var rng = new Rng(Noise.Mix((ulong)Time.frameCount));
			Vector3 motion = transform.InverseTransformDirection(player.linearVelocity);
			Vector3 forward = motion.normalized;
			Vector3 carry = forward * Mathf.Min(motion.magnitude * 0.3f, 24f);
			for (int i = 0; i < 20; i++)
			{
				var p = new ParticleSystem.EmitParams
				{
					position = Vector3.up * (1.2f + 0.26f * i),
					velocity = carry + new Vector3((float)rng.Range(-6, 6), (float)rng.Range(1, 9), (float)rng.Range(-6, 6)),
					startSize = (float)rng.Range(0.5, 1.7),
					startLifetime = (float)rng.Range(0.4, 0.95),
					rotation3D = new Vector3((float)rng.Range(0, 360), (float)rng.Range(0, 360), (float)rng.Range(0, 360))
				};
				burst.Emit(p, 1);
			}
		}

		private ParticleSystem CreateBurst()
		{
			var debris = new GameObject("Snow chunks");
			debris.transform.SetParent(transform, false);
			debris.SetActive(false);
			var particles = debris.AddComponent<ParticleSystem>();
			var main = particles.main;
			main.loop = false;
			main.playOnAwake = false;
			main.gravityModifier = 2f;
			main.simulationSpace = ParticleSystemSimulationSpace.Local;
			main.maxParticles = 20;
			var emission = particles.emission;
			emission.enabled = false;
			var shape = particles.shape;
			shape.enabled = false;
			var renderer = debris.GetComponent<ParticleSystemRenderer>();
			renderer.renderMode = ParticleSystemRenderMode.Mesh;
			renderer.mesh = fragment;
			renderer.sharedMaterial = model.sharedMaterial;
			renderer.shadowCastingMode = ShadowCastingMode.Off;
			debris.SetActive(true);
			return particles;
		}

		private void Update()
		{
			if (player == null) return;
			Vector3 delta = player.position - transform.position;
			float distance = delta.x * delta.x + delta.z * delta.z;
			if (distance > Snowmen.LeaveDistance * Snowmen.LeaveDistance) left = true;
			if (!left || distance > Snowmen.ReturnDistance * Snowmen.ReturnDistance) return;
			model.enabled = true;
			trigger.enabled = true;
			enabled = false;
		}
	}
}
