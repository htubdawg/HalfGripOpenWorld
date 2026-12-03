using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace HalfGripOpenWorld
{
	/// <summary>
	/// Keeps the ground loaded around the player car: square tiles of TileSize units (about 75 m), each a mesh with a collider, built from
	/// <see cref="WorldGen.Height"/>, with the road surfaces that fall in the tile as a second mesh (<see cref="RoadMesh"/>). Both are
	/// worked out on worker threads (pure arithmetic, no Unity calls); the meshes and colliders are made on the main thread, a few tiles
	/// a frame, nearest first. Tiles beyond the radius are destroyed.
	///
	/// It also runs the floating origin once a frame (<see cref="Origin.Follow"/>), the debug teleport and the debug overlay.
	/// </summary>
	internal sealed class Streamer : MonoBehaviour
	{
		/// <summary>Side of one tile in game units (about 75 m). The origin shifts by whole tiles.</summary>
		internal const float TileSize = WorldGen.TileSize;

		/// <summary>Quads along a tile's side: 5 units apart, fine enough for the car on ground whose smallest bumps are 70 units across.</summary>
		private const int Quads = 50;

		/// <summary>Tiles whose heights are being worked out at once.</summary>
		private const int Workers = 4;

		/// <summary>Finished tiles turned into meshes per frame (a mesh and its collider take a few milliseconds).</summary>
		private const int BuildsPerFrame = 2;

		/// <summary>Grip and rolling resistance of the ground, 1 being tarmac: loose grass and dirt.</summary>
		private const float GroundGrip = 0.85f;
		private const float GroundDrag = 1.6f;

		internal static Streamer Instance;

		/// <summary>Pixels along a side of a tile's land use (and its map picture): about 4 units each, the game's own chunky pixel-art scale.</summary>
		internal const int Pixels = 64;

		/// <summary>Grip and rolling resistance of the farm tracks and footpaths (loose dirt and gravel), as on the Highway mod's dirt roads.</summary>
		internal const float TrackGrip = 0.8f;
		internal const float TrackDrag = 1.6f;

		/// <summary>Grip and rolling resistance of the gravel verges: a little less than tarmac's.</summary>
		private const float VergeGrip = 0.9f;
		private const float VergeDrag = 1.3f;

		/// <summary>The circuit's gravel traps: they slow a car that runs wide, as real ones do.</summary>
		private const float GravelGrip = 0.55f;
		private const float GravelDrag = 3.5f;

		private CarControllerNew player;
		private Material material;
		private Material[] roadMaterials;
		private Material vergeMaterial;
		private Material sidewalkMaterial;
		private Material[] trackMaterials;
		private Material waterMaterial;
		private Material lakeIceMaterial, pondIceMaterial;
		private Material[] buildingMaterials, propMaterials;
		private bool buildingShadowPass;
		private Mesh benchMesh, mailboxMesh;
		private int detailX = int.MinValue, detailZ = int.MinValue, propShadowReach = -1;
		private Material[] circuitMaterials;
		private Material gravelMaterial;
		private Material[] parkingTracksMaterial;
		private Material pileMaterial, snowmanMaterial;
		private Mesh snowmanMesh;
		private TreeSnowfall snowFlurries;
		private Foliage foliage;
		private int layer;
		private int roadLayer;
		private Material[] accessMaterials;
		private MaterialPropertyBlock block;
		private const int SnowPreparations = 12;
		private const int SnowUploadsPerFrame = 2;

		private sealed class SnowPreparation
		{
			internal (Material source, int stage, RoadKind wheels, RoadMesh.SnowSurface surface) Key;
			internal Texture2D Texture;
			internal Task<Color32[][]> Pixels;
		}

		private readonly Dictionary<(Material, int, RoadKind, RoadMesh.SnowSurface), Material> snowMaterials = new Dictionary<(Material, int, RoadKind, RoadMesh.SnowSurface), Material>();
		private readonly Dictionary<Texture2D, Color32[]> snowSourcePixels = new Dictionary<Texture2D, Color32[]>();
		private readonly List<SnowPreparation> preparedSnow = new List<SnowPreparation>();
		private readonly HashSet<(Material, int, RoadKind, RoadMesh.SnowSurface)> failedSnow = new HashSet<(Material, int, RoadKind, RoadMesh.SnowSurface)>();
		private readonly Queue<TileSnow> awaitingSnowMaterials = new Queue<TileSnow>();

		internal static Texture2D SnowSource(Material material) =>
			material.GetTexture(material.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex") as Texture2D;

		private Color32[] ReadSnowSource(Texture2D source)
		{
			if (!snowSourcePixels.TryGetValue(source, out Color32[] pixels))
			{
				pixels = source.GetPixels32();
				snowSourcePixels.Add(source, pixels);
			}
			return pixels;
		}

		private static (Material source, int stage, RoadKind wheels, RoadMesh.SnowSurface surface) SnowKey(
			Material source, int stage, RoadKind wheels, RoadMesh.SnowSurface surface) =>
			(source, stage, surface == RoadMesh.SnowSurface.Road ? wheels : RoadKind.Street, surface);

		/// <summary>Returns the shared material or queues its pixels and returns null until a frame uploads them.</summary>
		internal Material SnowMaterial(Material source, int stage, RoadKind wheels, RoadMesh.SnowSurface surface)
		{
			if (stage == 0) return source;
			var key = SnowKey(source, stage, wheels, surface);
			if (snowMaterials.TryGetValue(key, out Material material)) return material;

			if (failedSnow.Contains(key)) return source;
			foreach (SnowPreparation entry in preparedSnow)
				if (entry.Key == key) return null;
			if (preparedSnow.Count >= SnowPreparations) return null;
			Texture2D texture = SnowSource(source);
			if (texture == null || !texture.isReadable) return source;
			Color32[] pixels = ReadSnowSource(texture);
			int width = texture.width, height = texture.height, mipCount = texture.mipmapCount;
			// The worker captures only pixels and scalars. Unity textures and materials stay on the main thread.
			RoadKind layout = key.wheels;
			preparedSnow.Add(new SnowPreparation { Key = key, Texture = texture,
				Pixels = Task.Run(() => RoadMesh.SnowMipChain(pixels, width, height, mipCount, stage, layout, surface)) });
			return null;
		}

		private void UploadSnowMaterial((Material source, int stage, RoadKind wheels, RoadMesh.SnowSurface surface) key,
			Texture2D sourceTexture, Color32[][] pixels)
		{
			Texture2D texture = RoadMesh.SnowTexture(sourceTexture, pixels, key.stage);
			var material = new Material(key.source) { name = key.source.name + " snow " + key.stage, hideFlags = HideFlags.HideAndDontSave };
			if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
			if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
			snowMaterials.Add(key, material);
		}

		private void UploadPreparedSnow()
		{
			int uploaded = 0;
			for (int i = 0; i < preparedSnow.Count;)
			{
				SnowPreparation entry = preparedSnow[i];
				if (!entry.Pixels.IsCompleted)
				{
					i++;
					continue;
				}
				if (entry.Pixels.Status == TaskStatus.RanToCompletion)
				{
					if (uploaded == SnowUploadsPerFrame) break;
					UploadSnowMaterial(entry.Key, entry.Texture, entry.Pixels.Result);
					uploaded++;
				}
				else
				{
					failedSnow.Add(entry.Key);
					Mod.Log.LogWarning("Snow texture preparation failed: " + entry.Pixels.Exception?.GetBaseException().Message);
				}
				preparedSnow.RemoveAt(i);
			}
		}

		internal void AwaitSnowMaterials(TileSnow tile)
		{
			if (tile.WaitingForMaterials) return;
			tile.WaitingForMaterials = true;
			awaitingSnowMaterials.Enqueue(tile);
		}

		private void UpdateSnowMaterials()
		{
			UploadPreparedSnow();
			// Visit each waiting tile at most once per frame, including tiles with only settled roof slots.
			int attempts = Math.Min(awaitingSnowMaterials.Count, 32);
			for (int i = 0; i < attempts; i++)
			{
				TileSnow tile = awaitingSnowMaterials.Dequeue();
				tile.WaitingForMaterials = false;
				if (!tile.Removed) tile.ApplyPendingMaterials();
			}
		}

		private float underwater;

		private readonly Dictionary<long, TileSnow> surfaceTiles = new Dictionary<long, TileSnow>();
		private bool bareSnowMaterials;
		private readonly Dictionary<long, TileSnow> snowTiles = new Dictionary<long, TileSnow>();
		private readonly Queue<TileSnow> pendingSnow = new Queue<TileSnow>();
		private Task<(TileSnow tile, Storms.RoadSnow road)[]> snowSampling;
		private (TileSnow tile, Storms.RoadSnow road)[] snowSamples;
		private int snowSampleIndex;
		private float nextSnowSample;
		private readonly Dictionary<long, TileSnow> circuitSnowTiles = new Dictionary<long, TileSnow>();
		private Storms.TileSnowSamples circuitSnowSamples;
		private int circuitSnowStage, circuitSnowTarget;
		private float nextCircuitSnowSample;

		// A client may stream some tiles before receiving the race's calendar.
		private static double? SettledSnow => Weather.Season != null && !Weather.Season.Date.HasValue
			? null : Weather.Storms?.SnowCover ?? 0;
		private readonly Dictionary<long, GameObject> tiles = new Dictionary<long, GameObject>();
		private readonly Dictionary<long, BreakableProp[]> breakableProps = new Dictionary<long, BreakableProp[]>();

		/// <summary>Each loaded tile's trees, for their trunk colliders, which only the tiles round the car get (<see cref="Trunks(int, int)"/>).</summary>
		private readonly Dictionary<long, Plant[]> treesOf = new Dictionary<long, Plant[]>();
		/// <summary>The trunk colliders' object of each tile that has them (a child of the tile, destroyed with it).</summary>
		private readonly Dictionary<long, GameObject> trunks = new Dictionary<long, GameObject>();

		/// <summary>Tiles this many round the car's (in each direction) have trunk colliders: the car is always a whole tile from one without.</summary>
		private const int TrunkReach = 1;
		private readonly HashSet<long> working = new HashSet<long>();
		private readonly ConcurrentQueue<Heights> done = new ConcurrentQueue<Heights>();
		private readonly List<long> wanted = new List<long>();

		/// <summary>The map picture of each loaded tile, for <see cref="MapView"/>: added and dropped with the tile.</summary>
		private readonly Dictionary<long, Color32[]> maps = new Dictionary<long, Color32[]>();

		internal TownDecorations Decorations;
		private readonly Dictionary<long, MeshRenderer> houseDecorations = new Dictionary<long, MeshRenderer>();
		private bool showHouseDecorations;
		private readonly Dictionary<long, (MeshRenderer lake, MeshRenderer pond)> pendingIce =
			new Dictionary<long, (MeshRenderer lake, MeshRenderer pond)>();
		// Prepare trim for room guests while the host's date is pending, then reveal it only in season.
		private static bool? HouseDecorationSeason => Weather.Season?.Date.HasValue == true ? Weather.Season.Decorations : (bool?)null;
		private static bool ShowHouseDecorations => HouseDecorationSeason == true && !ChristmasPerf.HideDecorations;

		private float buildMs;
		private int built;

		/// <summary>One tile's heights, with a one-sample border all round so the normals match across tile edges.</summary>
		private sealed class Heights
		{
			internal int Tx;
			internal int Tz;
			internal float[] H;
			internal Color32[] Ground;
			internal byte[] SnowMask;
			internal double Elevation;
			internal Storms.RoadSnow? RoadCover;
			internal Storms.TileSnowSamples RoadSamples;
			internal TileSnow Surfaces;
			/// <summary>The map picture, for <see cref="MapView"/>.</summary>
			internal Color32[] Map;
			internal Buildings.Data Buildings;
			internal Buildings.ShadowGeometry BuildingShadowGeometry;
			internal Plant[] Trees;
			internal Plant[] Grass;
			internal RoadMeshData Road;
			/// <summary>The trunk's grass median: the trunk's material, the ground's grip.</summary>
			internal RoadMeshData Median;
			internal RoadMeshData Verges;
			internal RoadMeshData Sidewalks;
			internal RoadMeshData Tracks;
			internal RoadMeshData ShoopzAccess;
			internal RoadMeshData Water;
			internal RoadMeshData Lakes;
			internal RoadMeshData Ponds;
			internal RoadMeshData CircuitTrack;
			internal RoadMeshData Gravel;
			internal string Error;
		}

		internal void Setup(CarControllerNew car, Material ground, int groundLayer, Material[] roads, Material verges, Material sidewalks, Material[] tracks, Material water, int roadsLayer, Material[] buildings, Material[] circuit, Material gravel, Foliage plants)
		{
			circuitMaterials = circuit;
			gravelMaterial = gravel;
			sidewalkMaterial = sidewalks;
			trackMaterials = tracks;
			buildingMaterials = buildings;
			buildingShadowPass = buildings[Buildings.Stone].shader.name == "Universal Render Pipeline/Lit";
			propMaterials = new[] { buildings[Buildings.Wood], buildings[Buildings.Metal] };
			foliage = plants;
			Instance = this;
			player = car;
			material = ground;
			layer = groundLayer;
			roadMaterials = roads;
			vergeMaterial = verges;
			accessMaterials = new[] { buildings[Buildings.Asphalt] };
			waterMaterial = water;
			roadLayer = roadsLayer;
			block = new MaterialPropertyBlock();
		}

		internal int Loaded => tiles.Count;

		/// <summary>The far view, which leaves out the loaded tiles; null if there is none.</summary>
		internal FarView Far;

		/// <summary>True if tile (tx, tz) is built and in the scene.</summary>
		internal bool IsLoaded(int tx, int tz)
		{
			return tiles.ContainsKey(Key(tx, tz));
		}

		/// <summary>True if the tile under world point (x, z) is built and in the scene.</summary>
		internal bool IsLoadedAt(double x, double z)
		{
			return IsLoaded(TileOf(x), TileOf(z));
		}

		/// <summary>
		/// True when every tile in reach of the car is built and none is being worked out or waiting to be made: after a teleport the
		/// ring round the new place is made a few tiles a frame, each a long frame, and this is when that is over (the events' grid
		/// waits for it before syncing the clock).
		/// </summary>
		internal bool Settled
		{
			get
			{
				if (player == null || working.Count > 0 || !done.IsEmpty)
				{
					return false;
				}
				Origin.World(player.transform.position, out double x, out double z);
				int cx = TileOf(x), cz = TileOf(z), radius = Mod.TileRadius.Value;
				float reach = (radius + 0.5f) * (radius + 0.5f);
				for (int dz = -radius; dz <= radius; dz++)
				{
					for (int dx = -radius; dx <= radius; dx++)
					{
						if (dx * dx + dz * dz <= reach && InWorld(cx + dx, cz + dz) && !tiles.ContainsKey(Key(cx + dx, cz + dz)))
						{
							return false;
						}
					}
				}
				return true;
			}
		}

		/// <summary>Builds the tiles within <paramref name="radius"/> tiles of world (x, z) now, on this thread (the spawn, a teleport).</summary>
		internal void BuildAround(double x, double z, int radius)
		{
			int cx = TileOf(x);
			int cz = TileOf(z);
			UpdateTileDetail(cx, cz);
			for (int dz = -radius; dz <= radius; dz++)
			{
				for (int dx = -radius; dx <= radius; dx++)
				{
					int tx = cx + dx;
					int tz = cz + dz;
					long key = Key(tx, tz);
					if (!tiles.ContainsKey(key) && InWorld(tx, tz))
					{
						Make(Compute(tx, tz));
					}
				}
			}
		}

		private void UpdateSnow()
		{
			UpdateSnowMaterials();
			if (bareSnowMaterials != ChristmasPerf.BareMaterials)
			{
				bareSnowMaterials = ChristmasPerf.BareMaterials;
				foliage?.ComparePines(bareSnowMaterials);
				foreach (TileSnow tile in surfaceTiles.Values) tile.CompareMaterials(bareSnowMaterials);
			}
			Storms storms = Weather.Storms;
			double? settled = SettledSnow;
			if (storms == null || !settled.HasValue) return;
			if (foliage != null) foliage.SnowLying = settled.Value > 0.25;
			UpdateCircuitSnow(storms);

			const int updatesPerFrame = 4;
			for (int i = 0; i < updatesPerFrame && pendingSnow.Count > 0; i++)
			{
				TileSnow tile = pendingSnow.Dequeue();
				if (tile.Removed) continue;
				tile.Settle(settled.Value);
				if (!tile.Samples(storms.SnowLine)) snowTiles.Remove(tile.Key);
			}

			if (snowSampling != null && snowSampling.IsCompleted)
			{
				if (snowSampling.Status == TaskStatus.RanToCompletion)
				{
					snowSamples = snowSampling.Result;
					snowSampleIndex = 0;
				}
				else Mod.Log.LogWarning("Snow sampling failed: " + snowSampling.Exception?.GetBaseException().Message);
				snowSampling = null;
			}
			if (snowSamples != null)
			{
				int end = Math.Min(snowSamples.Length, snowSampleIndex + updatesPerFrame);
				for (; snowSampleIndex < end; snowSampleIndex++)
				{
					var (tile, road) = snowSamples[snowSampleIndex];
					if (!tile.Removed) tile.ShowRoad(road);
				}
				if (snowSampleIndex == snowSamples.Length) snowSamples = null;
			}

			double time = Sky.SnowClock;
			if (snowSampling != null || snowSamples != null || snowTiles.Count == 0 || time <= 0 || Time.unscaledTime < nextSnowSample) return;
			nextSnowSample = Time.unscaledTime + 5f;
			double snowLine = storms.SnowLine;
			List<TileSnow> active = new List<TileSnow>();
			foreach (TileSnow tile in snowTiles.Values)
			{
				if (tile.Samples(snowLine)) active.Add(tile);
			}
			if (active.Count == 0) return;
			// One sample time and one worker for the loaded roads, even after crossing a tile boundary or skipping the clock.
			snowSampling = Task.Run(() =>
			{
				var result = new (TileSnow, Storms.RoadSnow)[active.Count];
				for (int i = 0; i < active.Count; i++)
					result[i] = (active[i], active[i].Sample(storms, time));
				return result;
			});
		}

		private void UpdateCircuitSnow(Storms storms)
		{
			if (circuitSnowTiles.Count == 0) return;
			if (Time.unscaledTime >= nextCircuitSnowSample)
			{
				nextCircuitSnowSample = Time.unscaledTime + 5f;
				circuitSnowSamples ??= new Storms.TileSnowSamples(Circuit.Cx, Circuit.Cz, Circuit.P0);
				circuitSnowTarget = RoadMesh.SnowStage(circuitSnowSamples.CoverAt(storms, Sky.SnowClock).At(RoadKind.Street));
			}
			if (circuitSnowTarget == circuitSnowStage) return;
			// Keep every piece on the previous stage until the whole circuit can change together.
			bool ready = CircuitMaterial(gravelMaterial);
			foreach (Material source in circuitMaterials) ready &= CircuitMaterial(source);
			if (!ready) return;
			circuitSnowStage = circuitSnowTarget;
			foreach (TileSnow tile in circuitSnowTiles.Values) tile.ShowCircuit(circuitSnowStage);

			bool CircuitMaterial(Material source) => SnowMaterial(source, circuitSnowTarget, RoadKind.Street, RoadMesh.SnowSurface.Circuit) != null;
		}

		private void Update()
		{
			// Install frame markers while the overlay or the Christmas comparison needs them.
			FramePerf.Want((Mod.ShowCoords.Value || Mod.ChristmasPerformanceTest.Value) && player != null);
			if (player == null)
			{
				return;
			}
			bool showTrim = ShowHouseDecorations;
			if (showTrim != showHouseDecorations)
			{
				showHouseDecorations = showTrim;
				foreach (MeshRenderer renderer in houseDecorations.Values) renderer.forceRenderingOff = !showTrim;
			}
			if (pendingIce.Count > 0 && Weather.Season?.Date.HasValue == true)
			{
				if (Weather.Season.FrozenInlandWater)
					foreach (var (lake, pond) in pendingIce.Values) FreezeInlandWater(lake, pond);
				pendingIce.Clear();
			}
			long snowStarted = FramePerf.Now;
			UpdateSnow();
			FramePerf.Add(FramePerf.Part.Snow, snowStarted);
			if (FramePerf.LogDue())
			{
				Mod.Log.LogInfo("Frame timings: " + FramePerf.Text()?.Replace("\n", "; ") + "\nFrame timings, every step of Unity's frame: " + FramePerf.AllSteps()
					+ "\nTraffic timings (ms per frame): " + FramePerf.TrafficDetails()
					+ "\nFrame pacing: target " + Application.targetFrameRate + ", vSync " + QualitySettings.vSyncCount + ", display " + Screen.currentResolution.refreshRateRatio);
			}
			if (Mod.Teleport.Value && Mod.TeleportKey != null && Mod.TeleportKey.Down)
			{
				bool back = GameInput.GetKey(KeyCode.LeftShift) || GameInput.GetKey(KeyCode.RightShift);
				TeleportNext(back ? -1 : 1);
			}
			// An open garage holds god mode itself and leaves it on when it closes if it was on as it opened: then this lets go after.
			if (teleportGodUntil >= 0f && Time.time >= teleportGodUntil && (Garage.Instance == null || Garage.Instance.OpenAt == null))
			{
				teleportGodUntil = -1f;
				CarLink.godMode = false;
			}
			// A car that has gone into a river, a lake or the sea is put back on dry land after a moment (nothing here floats): see Recover.
			Origin.World(player.transform.position, out double wx, out double wz);
			if (Rivers.Water(wx, wz, out double level) && player.transform.position.y < level + Network.Lift - 1.0)
			{
				underwater += Time.deltaTime;
				if (underwater > 1.5f)
				{
					underwater = 0f;
					Mod.Info("In the water: " + Recover(wx, wz, player.transform.forward));
					TextController.EnqueueRandomText(1f, "Reset.");
				}
			}
			else
			{
				underwater = 0f;
			}
		}

		/// <summary>A reset puts the car on the nearest paved road if one is this close (a tile: about 75 m, 18 car lengths).</summary>
		private const double RoadReach = 250.0;

		/// <summary>Further from a road than <see cref="RoadReach"/>, a reset looks this far round the car for a clear spot.</summary>
		private const double OpenReach = 60.0;

		/// <summary>The rings the clear spot is looked for on are this far apart (about half a car's length).</summary>
		private const double OpenStep = 6.0;

		/// <summary>Half a car's footprint, along and across, with room to spare: the car is about 14 long and 5.4 wide.</summary>
		private const double SpotAlong = 9.0;
		private const double SpotAcross = 4.5;

		/// <summary>The most the ground may rise across the footprint (a 1 in 6 slope along the car): steeper, the car would roll off.</summary>
		private const double SpotRise = 3.0;

		/// <summary>Anything solid more than this above the ground in the footprint (a wall, a roof, a car) blocks it; lot paving and kerbs do not.</summary>
		private const float SpotHeadroom = 2.0f;

		private readonly RaycastHit[] spotHits = new RaycastHit[16];

		/// <summary>
		/// Puts the car back on its wheels somewhere it can drive off from, after a reset or a dunking, near world (x, z), facing as near
		/// <paramref name="heading"/> as the place allows. On an event's grid or in its race, see below. Otherwise: where it is if that is
		/// a road, track, course or car park with room; on the nearest paved road if there is one within <see cref="RoadReach"/>; else
		/// the nearest clear spot round it (dry, flat enough, no tree, building or car on it), which is where it is if that is clear; else
		/// where it is: never to a road far off, which in the woods would throw the driver out of where they chose to drive (only out of
		/// the water, with no dry land near, does it go to the nearest road however far). Returns what it chose, for the log.
		/// </summary>
		internal string Recover(double x, double z, Vector3 heading)
		{
			heading.y = 0f;
			if (heading.sqrMagnitude < 1e-4f)
			{
				heading = Vector3.forward;
			}
			heading.Normalize();
			double hx = heading.x, hz = heading.z;
			BuildAround(x, z, 1);
			bool driveable = Driveable(x, z);
			// On the grid or in an event's race the car stays on the course and off the other roads (no short cuts, and a move off the
			// grid is out of the race): where it is if that is driven on, else the nearest clear spot, else where it is unless that is
			// in the water (then on to the nearest road, below, or it would be dunked again and again).
			if (EventRace.Racing)
			{
				if (driveable)
				{
					Place(x, z, Quaternion.LookRotation(heading, Vector3.up));
					return "in a race, in place";
				}
				if (OpenSpot(x, z, hx, hz, out double ex, out double ez))
				{
					Place(ex, ez, Quaternion.LookRotation(heading, Vector3.up));
					return "in a race, clear spot " + Math.Sqrt((ex - x) * (ex - x) + (ez - z) * (ez - z)).ToString("0") + " away";
				}
				if (!Wet(x, z))
				{
					Place(x, z, Quaternion.LookRotation(heading, Vector3.up));
					return "in a race, in place";
				}
			}
			// Already on something driven on (a road, a farm track, the circuit, the rally stage, a car park) with room: stay there.
			// The circuit and the rally stage are not paved roads of the network, so the nearest road would carry the car off them.
			if (driveable && Clear(x, z, hx, hz))
			{
				Place(x, z, Quaternion.LookRotation(heading, Vector3.up));
				return "in place, on a road";
			}
			bool road = Network.NearestRoad(x, z, TileSize, out double rx, out double rz, out double dx, out double dz, out Network.Road found);
			double away = road ? Math.Sqrt((rx - x) * (rx - x) + (rz - z) * (rz - z)) : double.MaxValue;
			if (road && away <= RoadReach)
			{
				OnRoad(rx, rz, dx, dz, found, hx, hz);
				return "road " + away.ToString("0") + " away";
			}
			if (OpenSpot(x, z, hx, hz, out double ox, out double oz))
			{
				BuildAround(ox, oz, 1);
				Place(ox, oz, Quaternion.LookRotation(heading, Vector3.up));
				double moved = Math.Sqrt((ox - x) * (ox - x) + (oz - z) * (oz - z));
				return moved < 0.5 ? "in place" : "clear spot " + moved.ToString("0") + " away";
			}
			// Only out of the water does a reset go to a road far off: in the woods the driver wants to stay in the woods.
			if (road && Wet(x, z))
			{
				OnRoad(rx, rz, dx, dz, found, hx, hz);
				return "in the water, no dry spot near, road " + away.ToString("0") + " away";
			}
			Place(x, z, Quaternion.LookRotation(heading, Vector3.up));
			return "nothing clear near, in place";
		}

		/// <summary>
		/// Puts the car on a road at (rx, rz), whose direction there is (dx, dz): turned to whichever way along it is nearer the way the
		/// car was facing, in the right-hand lane for that way (traffic keeps right; on the trunk road the carriageway's middle, not the
		/// median), and a little along the road if another car is on the spot.
		/// </summary>
		private void OnRoad(double rx, double rz, double dx, double dz, Network.Road road, double hx, double hz)
		{
			if (dx * hx + dz * hz < 0.0)
			{
				dx = -dx;
				dz = -dz;
			}
			// Right of the way the car faces is (dz, -dx); a lane is about 11 wide. Lanes and the hill climb are a single track.
			double keep = road == null ? 0.0 : road.Kind == RoadKind.Trunk ? Courses.Carriageway : road.Half >= 10.0 ? 4.0 : 0.0;
			double x = rx + dz * keep, z = rz - dx * keep;
			Quaternion rotation = Quaternion.LookRotation(new Vector3((float)dx, 0f, (float)dz), Vector3.up);
			double[] along = { 0.0, 16.0, -16.0, 32.0, -32.0 };
			foreach (double a in along)
			{
				double px = x + dx * a, pz = z + dz * a;
				if (!Blocked(px, pz, WorldGen.Height(px, pz)))
				{
					BuildAround(px, pz, 1);
					Place(px, pz, rotation);
					return;
				}
			}
			Place(x, z, rotation);
		}

		/// <summary>
		/// The nearest clear spot to world (x, z), for a car facing (hx, hz): where it is first, then on rings <see cref="OpenStep"/>
		/// apart out to <see cref="OpenReach"/>, each starting ahead of the car. Only the loaded tiles count (their trees and colliders
		/// are what is checked), which the car's own tile and those round it always are.
		/// </summary>
		private bool OpenSpot(double x, double z, double hx, double hz, out double ox, out double oz)
		{
			// Thick woods may have no gap a whole footprint wide: then one only the car's width clear of trunks (it can drive out of it).
			return OpenSpot(x, z, hx, hz, SpotAlong, out ox, out oz) || OpenSpot(x, z, hx, hz, SpotAcross, out ox, out oz);
		}

		private bool OpenSpot(double x, double z, double hx, double hz, double trees, out double ox, out double oz)
		{
			double start = Math.Atan2(hz, hx);
			for (double r = 0.0; r <= OpenReach; r += OpenStep)
			{
				int n = r == 0.0 ? 1 : Math.Max(8, (int)Math.Ceiling(2.0 * Math.PI * r / OpenStep));
				for (int k = 0; k < n; k++)
				{
					// Ahead, then alternately to either side of ahead, round to behind.
					int side = (k + 1) / 2 * (k % 2 == 0 ? 1 : -1);
					double angle = start + side * 2.0 * Math.PI / n;
					ox = x + Math.Cos(angle) * r;
					oz = z + Math.Sin(angle) * r;
					WorldGen.ClampInside(ref ox, ref oz, 50.0);
					if (Clear(ox, oz, hx, hz, trees))
					{
						return true;
					}
				}
			}
			ox = oz = 0.0;
			return false;
		}

		/// <summary>True if a car facing (hx, hz) can stand at world (x, z): loaded ground, dry, flat enough, no tree trunk near, nothing standing on it.</summary>
		private bool Clear(double x, double z, double hx, double hz, double trees = SpotAlong)
		{
			if (!IsLoaded(TileOf(x), TileOf(z)))
			{
				return false;
			}
			if (Wet(x, z))
			{
				return false;
			}
			// The centre and the footprint's four corners: (along, across), across being to the right, (hz, -hx).
			double lo = double.MaxValue, hi = double.MinValue;
			for (int i = 0; i < 5; i++)
			{
				double a = i == 0 ? 0.0 : (i < 3 ? SpotAlong : -SpotAlong);
				double b = i == 0 ? 0.0 : (i % 2 == 1 ? SpotAcross : -SpotAcross);
				double g = WorldGen.Height(x + hx * a + hz * b, z + hz * a - hx * b);
				lo = Math.Min(lo, g);
				hi = Math.Max(hi, g);
			}
			if (hi - lo > SpotRise || TreeNear(x, z, trees))
			{
				return false;
			}
			for (int i = 0; i < 5; i++)
			{
				double a = i == 0 ? 0.0 : (i < 3 ? SpotAlong : -SpotAlong);
				double b = i == 0 ? 0.0 : (i % 2 == 1 ? SpotAcross : -SpotAcross);
				double px = x + hx * a + hz * b, pz = z + hz * a - hx * b;
				if (Blocked(px, pz, WorldGen.Height(px, pz)))
				{
					return false;
				}
			}
			return true;
		}

		/// <summary>True if world (x, z) is under a river's, a lake's or the sea's water.</summary>
		private static bool Wet(double x, double z)
		{
			return Rivers.Water(x, z, out double level) && WorldGen.Height(x, z) - Network.Lift < level + 0.5;
		}

		/// <summary>The tile parts a car drives on (see <see cref="Make"/>): a reset on one leaves the car there.</summary>
		private static readonly HashSet<string> driven = new HashSet<string> { "Roads", "Median", "Sidewalks", "Tracks", "Circuit", "Gravel", "Buildings" };

		/// <summary>True if one of the tiles' driven surfaces is at ground level at world (x, z) (a bridge's deck high over the ground is not: the car is moved off it).</summary>
		private bool Driveable(double x, double z)
		{
			const float above = 4f;
			double ground = WorldGen.Height(x, z);
			Vector3 top = Origin.Local(x, (float)ground + above, z);
			int count = Physics.RaycastNonAlloc(top, Vector3.down, spotHits, above + 3f, ~0, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < count; i++)
			{
				Collider c = spotHits[i].collider;
				if (c != null && driven.Contains(c.gameObject.name) && c.transform.parent != null && c.transform.parent.parent == transform)
				{
					return true;
				}
			}
			return false;
		}

		/// <summary>True if a loaded tile's tree trunk stands within <paramref name="reach"/> of world (x, z) (from the trees' data, not their colliders, which only the tiles nearest the car have).</summary>
		private bool TreeNear(double x, double z, double reach)
		{
			int cx = TileOf(x), cz = TileOf(z);
			for (int j = cz - 1; j <= cz + 1; j++)
			{
				for (int i = cx - 1; i <= cx + 1; i++)
				{
					if (!treesOf.TryGetValue(Key(i, j), out Plant[] trees))
					{
						continue;
					}
					double bx = i * (double)TileSize - x, bz = j * (double)TileSize - z;
					foreach (Plant p in trees)
					{
						double ox = bx + p.Pos.x, oz = bz + p.Pos.z;
						double r = reach + 0.9 + 0.4 * p.Scale;
						if (ox * ox + oz * oz < r * r)
						{
							return true;
						}
					}
				}
			}
			return false;
		}

		/// <summary>
		/// True if something solid (a building, a wall, a bridge deck, another car) is more than <see cref="SpotHeadroom"/> above the
		/// ground <paramref name="ground"/> at world (x, z): a ray down from well above, stopping short of the ground, hits it. The car's own colliders do not count.
		/// </summary>
		private bool Blocked(double x, double z, double ground)
		{
			const float above = 60f;
			Vector3 top = Origin.Local(x, (float)ground + above, z);
			int count = Physics.RaycastNonAlloc(top, Vector3.down, spotHits, above - SpotHeadroom, ~0, QueryTriggerInteraction.Ignore);
			for (int i = 0; i < count; i++)
			{
				Collider c = spotHits[i].collider;
				if (c == null || (player != null && (c.attachedRigidbody == player.rb || c.transform.IsChildOf(player.transform))))
				{
					continue;
				}
				return true;
			}
			return false;
		}

		private void LateUpdate()
		{
			if (player == null)
			{
				return;
			}
			long timed = FramePerf.Now;
			try
			{
				WrapRound();
			}
			catch (Exception e)
			{
				Mod.Log.LogError("The highway's wrap failed: " + e);
			}
			FramePerf.Add(FramePerf.Part.Wrap, timed);
			timed = FramePerf.Now;
			try
			{
				Origin.Follow(player.transform.position, Mod.ShiftDistance.Value, TileSize);
			}
			catch (Exception e)
			{
				Mod.Log.LogError("Origin shift failed: " + e);
			}
			FramePerf.Add(FramePerf.Part.Origin, timed);
			timed = FramePerf.Now;
			try
			{
				Stream();
			}
			catch (Exception e)
			{
				Mod.Log.LogError("Tile streaming failed: " + e);
			}
			// Streaming's time includes the tiles made in it (shown on their own as well).
			FramePerf.Add(FramePerf.Part.Stream, timed);
			if (Far != null)
			{
				timed = FramePerf.Now;
				try
				{
					// After the tiles came and went this frame, so the far view's holes follow them with no frame between.
					Origin.World(player.transform.position, out double x, out double z);
					Far.Follow(x, z, this);
				}
				catch (Exception e)
				{
					Mod.Log.LogWarning("Far view failed: " + e);
				}
	FramePerf.Add(FramePerf.Part.FarView, timed);
			}
		}

		private void Stream()
		{
			Origin.World(player.transform.position, out double x, out double z);
			int cx = TileOf(x);
			int cz = TileOf(z);
			int radius = Mod.TileRadius.Value;
			foliage?.Follow(cx, cz);

			// Near a tunnel the highway wraps through, the ground round the other end's mouth is wanted too (see Wrap).
			bool far = WrapTarget(x, z, out int fx, out int fz);
			UpdateTileDetail(cx, cz);
			float farKeep = (WrapRadius + 1.5f) * (WrapRadius + 1.5f);

			// Far tiles go (with some slack, so a car driving along a tile edge does not make and drop the same row over and over).
			float keep = (radius + 1.5f) * (radius + 1.5f);
			List<long> drop = null;
			foreach (KeyValuePair<long, GameObject> pair in tiles)
			{
				Unkey(pair.Key, out int tx, out int tz);
				if ((tx - cx) * (tx - cx) + (tz - cz) * (tz - cz) > keep && !(far && (tx - fx) * (tx - fx) + (tz - fz) * (tz - fz) <= farKeep))
				{
					(drop ??= new List<long>()).Add(pair.Key);
				}
			}
			if (drop != null)
			{
				foreach (long key in drop)
				{
					Unkey(key, out int tx, out int tz);
					Decorations?.RemoveTile(tx, tz);
					Destroy(tiles[key]);
					tiles.Remove(key);
					breakableProps.Remove(key);
					houseDecorations.Remove(key);
					pendingIce.Remove(key);
					if (surfaceTiles.TryGetValue(key, out TileSnow old)) old.Removed = true;
					snowTiles.Remove(key);
					circuitSnowTiles.Remove(key);
					surfaceTiles.Remove(key);
					if (maps.Remove(key))
					{
						MapView.Changed();
					}
					foliage?.Remove(key);
					treesOf.Remove(key);
					trunks.Remove(key);
				}
			}

			// The tile under the car cannot wait (if a worker has it too, its result is dropped when it comes).
			if (InWorld(cx, cz) && !tiles.ContainsKey(Key(cx, cz)))
			{
				Make(Compute(cx, cz));
			}

			// Finished heights become tiles, a few a frame; one that is no longer wanted is dropped.
			float reach = (radius + 0.5f) * (radius + 0.5f);
			bool Near(Heights h) => (h.Tx - cx) * (h.Tx - cx) + (h.Tz - cz) * (h.Tz - cz) <= keep
				|| (far && (h.Tx - fx) * (h.Tx - fx) + (h.Tz - fz) * (h.Tz - fz) <= farKeep);
			for (int i = 0; i < BuildsPerFrame && done.TryDequeue(out Heights h); i++)
			{
				working.Remove(Key(h.Tx, h.Tz));
				if (h.Error != null)
				{
					Mod.Log.LogWarning("Tile " + h.Tx + "," + h.Tz + " could not be worked out: " + h.Error);
					continue;
				}
				if (Near(h) && !tiles.ContainsKey(Key(h.Tx, h.Tz)))
				{
					Make(h);
				}
			}

			Trunks(cx, cz);

			// New work, nearest first.
			if (working.Count >= Workers)
			{
				return;
			}
			wanted.Clear();
			for (int dz = -radius; dz <= radius; dz++)
			{
				for (int dx = -radius; dx <= radius; dx++)
				{
					int tx = cx + dx;
					int tz = cz + dz;
					long key = Key(tx, tz);
					if (dx * dx + dz * dz <= reach && InWorld(tx, tz) && !tiles.ContainsKey(key) && !working.Contains(key))
					{
						wanted.Add(key);
					}
				}
			}
			wanted.Sort((a, b) => Distance(a, cx, cz).CompareTo(Distance(b, cx, cz)));
			if (far)
			{
				// After the car's own, nearest the other mouth first.
				int first = wanted.Count;
				for (int dz = -WrapRadius; dz <= WrapRadius; dz++)
				{
					for (int dx = -WrapRadius; dx <= WrapRadius; dx++)
					{
						long key = Key(fx + dx, fz + dz);
						if (dx * dx + dz * dz <= (WrapRadius + 0.5f) * (WrapRadius + 0.5f) && InWorld(fx + dx, fz + dz) && !tiles.ContainsKey(key) && !working.Contains(key) && !wanted.Contains(key))
						{
							wanted.Add(key);
						}
					}
				}
				wanted.Sort(first, wanted.Count - first, Comparer<long>.Create((a, b) => Distance(a, fx, fz).CompareTo(Distance(b, fx, fz))));
			}
			double? snow = SettledSnow;
			for (int i = 0; i < wanted.Count && working.Count < Workers; i++)
			{
				long key = wanted[i];
				Unkey(key, out int tx, out int tz);
				working.Add(key);
				Storms storms = Weather.Storms;
				double snowTime = Sky.SnowClock;
				bool buildTrim = HouseDecorationSeason != false;
				bool prepareShadows = buildingShadowPass;
				Task.Run(() =>
				{
					Heights result;
					try
					{
						result = Compute(tx, tz, snow, storms, snowTime, buildTrim, prepareShadows);
					}
					catch (Exception e)
					{
						result = new Heights { Tx = tx, Tz = tz, Error = e.Message };
					}
					done.Enqueue(result);
				});
			}
		}

		private Heights Compute(int tx, int tz)
		{
			return Compute(tx, tz, SettledSnow, Weather.Storms, Sky.SnowClock, HouseDecorationSeason != false, buildingShadowPass);
		}

		/// <summary>The heights of one tile: (Quads + 3) squared samples, from one before its first edge to one past its last.</summary>
		private static Heights Compute(int tx, int tz, double? snow, Storms storms, double snowTime, bool buildTrim, bool prepareShadows)
		{
			int side = Quads + 3;
			double step = TileSize / Quads;
			double x0 = tx * (double)TileSize - step;
			double z0 = tz * (double)TileSize - step;
			float[] h = new float[side * side];
			for (int j = 0; j < side; j++)
			{
				for (int i = 0; i < side; i++)
				{
					h[j * side + i] = (float)WorldGen.Height(x0 + i * step, z0 + j * step);
				}
			}
			Color32[] colours = Colours(tx, tz, h, snow, out Cover[] covers, out Color32[] map, out float[] ground, out byte[] snowMask);
			MapPicture(tx, tz, map, ground);
			double elevation = h[(side / 2) * side + side / 2] - Network.Lift;
			bool roadSnow = snow.HasValue && storms != null && storms.SnowLine < elevation + 50;
			bool parkingSnow = !snow.HasValue || snow > 0.25 || roadSnow;
			Buildings.Data buildings = HalfGripOpenWorld.Buildings.BuildTile(tx, tz, TileSize, parkingSnow, buildTrim);
			Buildings.ShadowGeometry shadows = null;
			if (prepareShadows && (!snow.HasValue || RoadMesh.SnowStage(snow.Value) != 0) &&
				buildings.Mesh != null && Buildings.HasSplitRoofFinish(buildings.Mesh.Triangles))
				shadows = Buildings.BuildShadowGeometry(buildings.Mesh);
			Foliage.Scatter(tx, tz, TileSize, Pixels, covers, Network.Clearance(tx, tz, TileSize, Pixels), h, side, (float)step, buildings.Footprints, out Plant[] trees, out Plant[] grass, includeGrass: !(snow > 0.25));
			RoadMeshData circuit = CircuitMesh.Build(tx, tz, TileSize, out RoadMeshData gravel);
			RoadMeshData road = RoadMesh.Build(tx, tz, TileSize, new TerrainGrid(x0, z0, side, h), out RoadMeshData verges, out RoadMeshData sidewalks, out RoadMeshData tracks, out RoadMeshData median, out RoadMeshData access);
			// A tile entering view during a storm should start at the current cover instead of waiting for the next sweep.
			Storms.RoadSnow? roadCover = null;
			Storms.TileSnowSamples roadSamples = null;
			if (roadSnow && snowTime > 0 && (road != null || tracks != null || buildings.ParkingTracks != null))
			{
				roadSamples = new Storms.TileSnowSamples((tx + 0.5) * TileSize, (tz + 0.5) * TileSize, elevation);
				roadCover = roadSamples.CoverAt(storms, snowTime);
			}
			return new Heights
			{
				Tx = tx,
				Tz = tz,
				H = h,
				Ground = colours,
				SnowMask = snowMask,
				Elevation = elevation,
				RoadCover = roadCover,
				RoadSamples = roadSamples,
				Map = map,
				Buildings = buildings,
				BuildingShadowGeometry = shadows,
				Trees = trees,
				Grass = grass,
				Road = road,
				Median = median,
				Verges = verges,
				ShoopzAccess = access,
				Sidewalks = sidewalks,
				Tracks = tracks,
				Water = WaterMesh.Build(tx, tz, TileSize, out RoadMeshData lakes),
				Lakes = lakes,
				Ponds = WaterMesh.BuildPonds(tx, tz, TileSize),
				CircuitTrack = circuit,
				Gravel = gravel,
			};
		}

		/// <summary>
		/// The tile's ground texture: each land-use pixel's colour from <see cref="LandUse"/>, at the pixel's centre, with the height and
		/// slope taken from the tile's own height samples (so the colours follow exactly the ground that is drawn). Nothing is painted
		/// over it (tracks and paths are meshes of their own: at 4 units a pixel they were blocks). The land use is also given in
		/// <paramref name="map"/>, with each pixel's ground height from sea level in <paramref name="ground"/>, to start the tile's map
		/// picture from.
		/// </summary>
		private static Color32[] Colours(int tx, int tz, float[] h, double? snow, out Cover[] covers, out Color32[] map, out float[] ground, out byte[] snowMask)
		{
			snowMask = snow.HasValue ? null : new byte[Pixels * Pixels];
			covers = new Cover[Pixels * Pixels];
			map = new Color32[Pixels * Pixels];
			ground = new float[Pixels * Pixels];
			int side = Quads + 3;
			float step = TileSize / Quads;
			float pixel = TileSize / Pixels;
			double lift = Network.Lift;
			Color32[] colours = new Color32[Pixels * Pixels];
			for (int pj = 0; pj < Pixels; pj++)
			{
				for (int pi = 0; pi < Pixels; pi++)
				{
					float lx = (pi + 0.5f) * pixel, lz = (pj + 0.5f) * pixel;
					// Sample grid index (the grid starts one step before the tile).
					float gx = lx / step + 1f, gz = lz / step + 1f;
					int i = Math.Min(side - 2, (int)gx), j = Math.Min(side - 2, (int)gz);
					float fx = gx - i, fz = gz - j;
					float a = h[j * side + i], b = h[j * side + i + 1], c = h[(j + 1) * side + i], d = h[(j + 1) * side + i + 1];
					float height = (a + (b - a) * fx) + ((c + (d - c) * fx) - (a + (b - a) * fx)) * fz;
					float sx = ((b - a) + (d - c)) * 0.5f / step, sz = ((c - a) + (d - b)) * 0.5f / step;
					double wx = tx * (double)TileSize + lx, wz = tz * (double)TileSize + lz;
					double slope = Math.Sqrt(sx * sx + sz * sz);
					Cover cover = LandUse.Classify(wx, wz, height - lift, slope, out int crop);
					LandUse.Rgb rgb = LandUse.Colour(cover, crop, wx, wz);
					int index = pj * Pixels + pi;
					covers[index] = cover;
					map[index] = new Color32(rgb.R, rgb.G, rgb.B, 255);
					ground[index] = height - (float)lift;
					if (snowMask != null) snowMask[index] = LandUse.SnowMask(cover, slope, rgb);
					else if (snow > 0) rgb = LandUse.UnderSnow(rgb, snow.Value * LandUse.SnowMask(cover, slope, rgb) / 255);
					colours[index] = new Color32(rgb.R, rgb.G, rgb.B, 255);
				}
			}
			return colours;
		}

		/// <summary>Map colours of water, lots and their buildings, and of the roads by class (<see cref="RoadKind"/>), those of the preview's map (docs/world.png).</summary>
		private static readonly Color32 MapWater = new Color32(46, 82, 128, 255);
		private static readonly Color32 MapLot = new Color32(150, 150, 155, 255);
		private static readonly Color32 MapBuilding = new Color32(95, 90, 100, 255);
		/// <summary>The circuit by its surfaces (<see cref="CircuitSurface"/>): track, kerb, gravel, pit apron; its buildings as the lots'.</summary>
		private static readonly Color32[] MapCircuit =
		{
			new Color32(0, 0, 0, 0),
			new Color32(60, 60, 64, 255),
			new Color32(200, 50, 50, 255),
			new Color32(205, 190, 150, 255),
			new Color32(120, 120, 126, 255),
		};
		private static readonly Color32[] MapRoads =
		{
			new Color32(225, 110, 40, 255),   // trunk
			new Color32(235, 190, 60, 255),   // primary
			new Color32(240, 225, 130, 255),  // secondary
			new Color32(70, 70, 74, 255),     // street
			new Color32(238, 236, 228, 255),  // lane
			new Color32(205, 195, 170, 255),  // drive
			new Color32(150, 110, 70, 255),   // track
			new Color32(196, 180, 150, 255),  // footpath
			new Color32(200, 120, 50, 255),   // rally stage
			new Color32(200, 70, 150, 255),   // hill climb
		};

		/// <summary>
		/// Paints the water and the roads onto a tile's land use (<paramref name="map"/>, from <see cref="Colours"/>), making its map
		/// picture for <see cref="MapView"/>. Only looks, for other mods' maps: nothing in the world or its ground texture depends on it.
		/// Every road is at least a pixel either side of its line, so it is still there when a minimap shrinks the picture; the bigger
		/// classes are painted last, over the smaller ones they meet.
		/// </summary>
		private static void MapPicture(int tx, int tz, Color32[] map, float[] ground)
		{
			double ox = tx * (double)TileSize, oz = tz * (double)TileSize;
			double pixel = TileSize / (double)Pixels;
			for (int k = 0; k < map.Length; k++)
			{
				double x = ox + (k % Pixels + 0.5) * pixel, z = oz + (k / Pixels + 0.5) * pixel;
				if (Rivers.Water(x, z, out double level) && level > ground[k])
				{
					map[k] = MapWater;
				}
				// Car parks, yards and forecourts, and their buildings.
				Town.Lot lot = Town.At(x, z, out bool building);
				if (lot != null)
				{
					map[k] = building ? MapBuilding : MapLot;
				}
				CircuitSurface surface = Circuit.SurfaceAt(x, z);
				if (surface != CircuitSurface.None)
				{
					map[k] = MapCircuit[(int)surface];
				}
				if (Circuit.Building(x, z))
				{
					map[k] = MapBuilding;
				}
			}
			// Pieces are listed by the tile their middle is in, so a road from a neighbouring tile may reach into this one.
			List<long> pieces = new List<long>();
			for (int j = tz - 1; j <= tz + 1; j++)
			{
				for (int i = tx - 1; i <= tx + 1; i++)
				{
					List<long> list = Network.PiecesIn(i, j, TileSize);
					if (list != null)
					{
						pieces.AddRange(list);
					}
				}
			}
			for (int kind = MapRoads.Length - 1; kind >= 0; kind--)
			{
				foreach (long piece in pieces)
				{
					Network.Road road = Network.Roads[(int)(piece >> 32)];
					if ((int)road.Kind != kind)
					{
						continue;
					}
					int k = (int)(uint)piece;
					double reach = Math.Max(road.Half, pixel);
					int p0 = Math.Max(0, (int)Math.Floor((Math.Min(road.X[k], road.X[k + 1]) - reach - ox) / pixel));
					int p1 = Math.Min(Pixels - 1, (int)Math.Floor((Math.Max(road.X[k], road.X[k + 1]) + reach - ox) / pixel));
					int q0 = Math.Max(0, (int)Math.Floor((Math.Min(road.Z[k], road.Z[k + 1]) - reach - oz) / pixel));
					int q1 = Math.Min(Pixels - 1, (int)Math.Floor((Math.Max(road.Z[k], road.Z[k + 1]) + reach - oz) / pixel));
					for (int q = q0; q <= q1; q++)
					{
						for (int p = p0; p <= p1; p++)
						{
							Lines.Project(road.X, road.Z, k, ox + (p + 0.5) * pixel, oz + (q + 0.5) * pixel, out double _, out double d);
							if (d <= reach)
							{
								map[q * Pixels + p] = MapRoads[kind];
							}
						}
					}
				}
			}
			MapGarages(ox, oz, pixel, map);
			MapEvents(ox, oz, pixel, map);
		}

		/// <summary>A garage's mark: a filled disc, a colour nothing else on the map has, in a dark ring.</summary>
		private static readonly Color32 MapGarage = new Color32(40, 220, 255, 255);
		private static readonly Color32 MapGarageRing = new Color32(16, 36, 52, 255);

		/// <summary>
		/// Marks the garages on the map picture over everything else (MiniMap draws these pictures as they are, so a mark here is a mark
		/// on its map). One mark for each group of garages near each other (<see cref="GarageSites.Marks"/>). The disc is 11 pixels
		/// round and the ring 2 more, 26 pixels (about 100 units) across, wider than the trunk road, so it still shows plainly when a
		/// minimap shrinks the picture, at the cost of hiding what is under it.
		/// </summary>
		private static void MapGarages(double ox, double oz, double pixel, Color32[] map)
		{
			const double disc = 11.0, ring = 13.0;
			foreach (GarageSites.Mark mark in GarageSites.Marks)
			{
				double cp = (mark.X - ox) / pixel, cq = (mark.Z - oz) / pixel;
				if (cp < -ring || cq < -ring || cp > Pixels + ring || cq > Pixels + ring)
				{
					continue;
				}
				for (int q = Math.Max(0, (int)Math.Floor(cq - ring)); q <= Math.Min(Pixels - 1, (int)Math.Floor(cq + ring)); q++)
				{
					for (int p = Math.Max(0, (int)Math.Floor(cp - ring)); p <= Math.Min(Pixels - 1, (int)Math.Floor(cp + ring)); p++)
					{
						double dp = p + 0.5 - cp, dq = q + 0.5 - cq, d = Math.Sqrt(dp * dp + dq * dq);
						if (d <= disc)
						{
							map[q * Pixels + p] = MapGarage;
						}
						else if (d <= ring)
						{
							map[q * Pixels + p] = MapGarageRing;
						}
					}
				}
			}
		}

		/// <summary>An event's mark: the dark outline, the events' orange ring, the squares' white and black.</summary>
		private static readonly Color32[] MapMarkColours =
		{
			default,
			new Color32(18, 18, 22, 255),
			new Color32(255, 140, 26, 255),
			new Color32(245, 245, 245, 255),
			new Color32(30, 30, 34, 255),
		};

		/// <summary>
		/// Marks each event's start box on the map picture with a chequered disc (<see cref="Courses.MapMark"/>), over the garages' marks
		/// (a box is often beside a garage). A disc near a tile's edge reaches into the next tile, which draws its own part of it.
		/// </summary>
		private static void MapEvents(double ox, double oz, double pixel, Color32[] map)
		{
			double reach = Courses.MarkReach;
			foreach (Courses.Course c in Courses.All)
			{
				double cp = (c.BoxX - ox) / pixel, cq = (c.BoxZ - oz) / pixel;
				if (cp < -reach || cq < -reach || cp > Pixels + reach || cq > Pixels + reach)
				{
					continue;
				}
				for (int q = Math.Max(0, (int)Math.Floor(cq - reach)); q <= Math.Min(Pixels - 1, (int)Math.Floor(cq + reach)); q++)
				{
					for (int p = Math.Max(0, (int)Math.Floor(cp - reach)); p <= Math.Min(Pixels - 1, (int)Math.Floor(cp + reach)); p++)
					{
						int part = Courses.MapMark(p + 0.5 - cp, q + 0.5 - cq);
						if (part != Courses.MarkNone)
						{
							map[q * Pixels + p] = MapMarkColours[part];
						}
					}
				}
			}
		}

		/// <summary>Copies a loaded tile's map picture into <paramref name="into"/>; false if the tile is not loaded. Main thread only.</summary>
		internal bool TryGetMap(int tx, int tz, Color32[] into)
		{
			if (into == null || into.Length < Pixels * Pixels || !maps.TryGetValue(Key(tx, tz), out Color32[] map))
			{
				return false;
			}
			Array.Copy(map, into, map.Length);
			return true;
		}

		/// <summary>A tile made from its worked-out heights (timed for the frame timings: its meshes and colliders are made here, on the main thread).</summary>
		private void Make(Heights data)
		{
			long timed = FramePerf.Now;
			try
			{
				MakeTile(data);
			}
			finally
			{
				FramePerf.Add(FramePerf.Part.Tiles, timed);
				FramePerf.TileMade();
			}
		}

		internal void AddTownDecorations(bool lamps, bool trees, bool trim)
		{
			foreach (var pair in tiles)
			{
				Unkey(pair.Key, out int tx, out int tz);
				Decorations.AddTile(pair.Value.transform, tx, tz, lamps, trees, trim);
			}
		}

		private void MakeTile(Heights data)
		{
			float started = Time.realtimeSinceStartup;
			int side = Quads + 3;
			int n = Quads + 1;
			float step = TileSize / Quads;
			Vector3[] vertices = new Vector3[n * n];
			Vector3[] normals = new Vector3[n * n];
			Vector2[] uv = new Vector2[n * n];
			for (int j = 0; j < n; j++)
			{
				for (int i = 0; i < n; i++)
				{
					int s = (j + 1) * side + (i + 1);
					int v = j * n + i;
					vertices[v] = new Vector3(i * step, data.H[s], j * step);
					normals[v] = new Vector3(data.H[s - 1] - data.H[s + 1], 2f * step, data.H[s - side] - data.H[s + side]).normalized;
					// The tile's own ground texture covers it once.
					uv[v] = new Vector2(i / (float)Quads, j / (float)Quads);
				}
			}
			int[] triangles = new int[Quads * Quads * 6];
			int t = 0;
			for (int j = 0; j < Quads; j++)
			{
				for (int i = 0; i < Quads; i++)
				{
					int a = j * n + i;
					triangles[t++] = a;
					triangles[t++] = a + n;
					triangles[t++] = a + 1;
					triangles[t++] = a + 1;
					triangles[t++] = a + n;
					triangles[t++] = a + n + 1;
				}
			}
			Mesh mesh = new Mesh { name = "OpenWorld Tile " + data.Tx + "," + data.Tz };
			mesh.vertices = vertices;
			mesh.normals = normals;
			mesh.uv = uv;
			mesh.triangles = triangles;
			mesh.RecalculateBounds();

			GameObject go = new GameObject("Tile " + data.Tx + "," + data.Tz) { layer = layer };
			go.transform.SetParent(transform, false);
			go.transform.position = Origin.Local(data.Tx * (double)TileSize, 0f, data.Tz * (double)TileSize);
			Texture2D texture = new Texture2D(Pixels, Pixels, TextureFormat.RGBA32, false)
			{
				filterMode = FilterMode.Point,
				wrapMode = TextureWrapMode.Clamp,
				name = "OpenWorld Ground " + data.Tx + "," + data.Tz,
			};
			texture.SetPixels32(data.Ground);
			texture.Apply(false, data.SnowMask == null);
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer renderer = go.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = material;
			// The ground casts shadows (hills on the land behind them at a low sun). 0.32.5 turned them off with the flat surfaces' below;
			// the owner's frame timings then showed the gain had come from the overlay (laid out on every OnGUI call, inside Unity's
			// rendering step), not the shadows, so 0.32.6 put them back. Only tiles within the shadow distance are drawn into the map.
			block.Clear();
			block.SetTexture("_BaseMap", texture);
			block.SetTexture("_MainTex", texture);
			renderer.SetPropertyBlock(block);
			go.AddComponent<MeshCollider>().sharedMesh = mesh;
			HandlingModifier handling = go.AddComponent<HandlingModifier>();
			handling.gripModifier = GroundGrip;
			handling.resistanceModifier = GroundDrag;
			handling.background = true;
			TileMesh owned = go.AddComponent<TileMesh>();
			owned.Mesh = mesh;
			owned.Texture = texture;
			double? snow = SettledSnow;
			double snowLine = Weather.Storms?.SnowLine ?? Storms.NoSnowLine;
			long key = Key(data.Tx, data.Tz);
			bool circuitCanSnow = (data.CircuitTrack != null || data.Gravel != null) && snowLine < Circuit.P0 + 50;
			if (data.SnowMask != null || snow > 0 || snowLine < data.Elevation + 50 || circuitCanSnow)
			{
				data.Surfaces = new TileSnow(this, key, data.Tx, data.Tz, data.Elevation, texture, data.Ground, data.SnowMask, data.RoadSamples);
				surfaceTiles[key] = data.Surfaces;
			}
			Part(go.transform, "Roads", data, data.Road, roadMaterials, true, 1f, 1f);
			Part(go.transform, "Median", data, data.Median, roadMaterials, true, GroundGrip, GroundDrag);
			Part(go.transform, "Verges", data, data.Verges, new[] { vergeMaterial }, true, VergeGrip, VergeDrag);
			Part(go.transform, "Shoopz Access", data, data.ShoopzAccess, accessMaterials, true, 1f, 1f);
			Part(go.transform, "Sidewalks", data, data.Sidewalks, new[] { sidewalkMaterial }, true, 1f, 1f);
			Part(go.transform, "Tracks", data, data.Tracks, trackMaterials, true, TrackGrip, TrackDrag);
			Part(go.transform, "Circuit", data, data.CircuitTrack, circuitMaterials, true, 1f, 1f);
			Part(go.transform, "Gravel", data, data.Gravel, new[] { gravelMaterial }, true, GravelGrip, GravelDrag);
			if (data.Water != null || data.Lakes != null || data.Ponds != null)
			{
				Material[] water = { waterMaterial };
				Part(go.transform, "Water", data, data.Water, water, false, 1f, 1f);
				MeshRenderer lake = Part(go.transform, "Lakes", data, data.Lakes, water, false, 1f, 1f)?.GetComponent<MeshRenderer>();
				MeshRenderer pond = Part(go.transform, "Park Ponds", data, data.Ponds, water, false, 1f, 1f)?.GetComponent<MeshRenderer>();
				if (Weather.Season?.FrozenInlandWater == true) FreezeInlandWater(lake, pond);
				else if ((lake != null || pond != null) && Weather.Season != null && !Weather.Season.Date.HasValue && Weather.Season.Mode != SeasonMode.Off)
					pendingIce.Add(key, (lake, pond));
			}
			RoadMeshData buildings = data.Buildings?.Mesh;
			if (buildings != null && snow.HasValue && RoadMesh.SnowStage(snow.Value) == 0)
				Buildings.MergeBareRoofs(buildings.Triangles);
			Part(go.transform, "Buildings", data, buildings, buildingMaterials, true, 1f, 1f);
			MakeBreakableProps(go.transform, data, key);
			if (data.Buildings?.HouseDecorations != null && HouseDecorationSeason != false)
			{
				GameObject trim = Part(go.transform, "Christmas house trim", data, data.Buildings.HouseDecorations,
					Decorations.HouseTrimMaterials(), false, 1f, 1f);
				MeshRenderer trimRenderer = trim.GetComponent<MeshRenderer>();
				trimRenderer.forceRenderingOff = !ShowHouseDecorations;
				houseDecorations.Add(key, trimRenderer);
			}
			if (data.Surfaces != null)
			{
				if (data.Surfaces.HasCircuit)
				{
					if (circuitSnowTiles.Count == 0) nextCircuitSnowSample = 0;
					circuitSnowTiles.Add(key, data.Surfaces);
					if (snow.HasValue && Weather.Storms != null) UpdateCircuitSnow(Weather.Storms);
					data.Surfaces.ShowCircuit(circuitSnowStage);
				}
				if (data.Buildings?.ParkingTracks != null && (!snow.HasValue || snow > 0.25 || snowLine < data.Elevation + 50))
				{
					parkingTracksMaterial ??= new[] { ParkingSnow.Material(material.shader) };
					data.Surfaces.ParkingTracks = Part(go.transform, "Parking Tyre Tracks", data, data.Buildings.ParkingTracks, parkingTracksMaterial, false, 1f, 1f);
					data.Surfaces.ParkingTracks.SetActive(false);
				}
				if (data.Buildings?.ParkingPiles != null)
					MakeParkingPiles(go.transform, data);
				if (data.Buildings?.Snowmen != null && (!snow.HasValue || snow > Snowmen.Cover))
					data.Surfaces.SnowmanGroup = MakeSnowmen(go.transform, data);
				if (!snow.HasValue) pendingSnow.Enqueue(data.Surfaces);
				else data.Surfaces.Settle(snow.Value, data.RoadCover);
				if (!snow.HasValue || data.Surfaces.Samples(snowLine)) snowTiles[key] = data.Surfaces;
			}
			if (data.Trees != null && data.Trees.Length > 0)
			{
				treesOf[Key(data.Tx, data.Tz)] = data.Trees;
			}
			tiles[Key(data.Tx, data.Tz)] = go;
			Decorations?.AddTile(go.transform, data.Tx, data.Tz);
			if (data.Map != null)
			{
				maps[Key(data.Tx, data.Tz)] = data.Map;
				MapView.Changed();
			}
			foliage?.Add(Key(data.Tx, data.Tz), go.transform, data.Tx, data.Tz, data.Trees, data.Grass);

			buildMs += (Time.realtimeSinceStartup - started) * 1000f;
			built++;
			if (built % 50 == 0)
			{
				Mod.Info("Tiles: " + built + " built, " + (buildMs / built).ToString("0.0") + " ms each on the main thread, " + tiles.Count + " loaded");
			}
		}

		private void FreezeInlandWater(MeshRenderer lake, MeshRenderer pond)
		{
			if (lake != null) FreezeWater(lake, lakeIceMaterial ??= WaterMesh.IceMaterial(waterMaterial.shader, true));
			if (pond != null) FreezeWater(pond, pondIceMaterial ??= WaterMesh.IceMaterial(waterMaterial.shader, false));
		}

		private static void FreezeWater(MeshRenderer water, Material ice)
		{
			water.sharedMaterial = ice;
			water.gameObject.AddComponent<MeshCollider>().sharedMesh = water.GetComponent<MeshFilter>().sharedMesh;
			HandlingModifier handling = water.gameObject.AddComponent<HandlingModifier>();
			handling.gripModifier = 0.30f;
			handling.resistanceModifier = 1f;
			handling.background = true;
		}

		private void MakeParkingPiles(Transform tile, Heights data)
		{
			var go = new GameObject("Ploughed Parking Snow") { layer = roadLayer };
			go.SetActive(false);
			go.transform.SetParent(tile, false);
			pileMaterial ??= Foliage.Plain(material.shader, new Color(0.84f, 0.89f, 0.93f));
			ParkingSnow.PileMesh piles = data.Buildings.ParkingPiles;
			Mesh[] stages = new Mesh[piles.Stages.Length];
			for (int i = 0; i < stages.Length; i++)
			{
				var (vertices, normals, bounds) = piles.Stages[i];
				var mesh = new Mesh { name = "OpenWorld Parking Snow Piles", vertices = vertices, normals = normals };
				mesh.SetTriangles(piles.Faces, 0, false);
				mesh.bounds = bounds;
				go.AddComponent<TileMesh>().Mesh = stages[i] = mesh;
			}
			var filter = go.AddComponent<MeshFilter>();
			var renderer = go.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = pileMaterial;
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			var collider = go.AddComponent<MeshCollider>();
			data.Surfaces.SetPiles(collider, renderer, filter, stages);
			data.Surfaces.SetPileCollision(WithinTileReach(data.Surfaces.Key, TrunkReach + 1));
		}

		private GameObject MakeSnowmen(Transform tile, Heights data)
		{
			var group = new GameObject("Winter Snowmen");
			group.SetActive(false);
			group.transform.SetParent(tile, false);
			if (snowmanMaterial == null)
			{
				snowmanMaterial = Foliage.Plain(material.shader, Color.white);
				var palette = new Texture2D(Snowmen.Colours.Length, 1, TextureFormat.RGBA32, false)
				{
					filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
				};
				palette.SetPixels(Snowmen.Colours);
				palette.Apply(false, true);
				snowmanMaterial.mainTexture = palette;
				if (snowmanMaterial.HasProperty("_BaseMap")) snowmanMaterial.SetTexture("_BaseMap", palette);
				if (snowmanMaterial.HasProperty("_MainTex")) snowmanMaterial.SetTexture("_MainTex", palette);
				snowmanMesh = SnowmanModel("OpenWorld Snowman", Snowmen.Build());
				snowFlurries = GetComponent<TreeSnowfall>();
			}
			foreach (var site in data.Buildings.Snowmen)
			{
				var go = new GameObject("Snowman") { layer = layer };
				go.transform.SetParent(group.transform, false);
				go.transform.localPosition = new Vector3((float)(site.X - data.Tx * (double)TileSize),
					site.Y, (float)(site.Z - data.Tz * (double)TileSize));
				go.transform.localRotation = Quaternion.Euler(0, site.Yaw, 0);
				go.AddComponent<MeshFilter>().sharedMesh = snowmanMesh;
				var renderer = go.AddComponent<MeshRenderer>();
				renderer.sharedMaterial = snowmanMaterial;
				renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
				go.AddComponent<Snowman>().Setup(player.rb, snowFlurries);
			}
			return group;
		}

		private static Mesh SnowmanModel(string name, RoadMeshData data)
		{
			return new Mesh { name = name, vertices = data.Vertices, normals = data.Normals, uv = data.Uv,
				triangles = data.Triangles[0] };
		}

		/// <summary>
		/// Trunk colliders on the tiles round the car's tile (<see cref="TrunkReach"/>), taken off a tile once it is two further off.
		/// Every loaded tile had them before 0.21.1: up to 36 000 colliders near the rally stage, each tile's hundreds made on the main
		/// thread as it came and all of them moved on every origin shift. The car's own tile gets its colliders at once, the others
		/// one tile a frame.
		/// </summary>
		private void Trunks(int cx, int cz)
		{
			List<long> drop = null;
			foreach (long key in trunks.Keys)
			{
				Unkey(key, out int tx, out int tz);
				if (Math.Max(Math.Abs(tx - cx), Math.Abs(tz - cz)) > TrunkReach + 1)
				{
					(drop ??= new List<long>()).Add(key);
				}
			}
			if (drop != null)
			{
				foreach (long key in drop)
				{
					if (trunks[key] != null)
					{
						Destroy(trunks[key]);
					}
					trunks.Remove(key);
				}
			}
			long own = Key(cx, cz);
			if (!trunks.ContainsKey(own))
			{
				Trunks(own);
			}
			for (int dz = -TrunkReach; dz <= TrunkReach; dz++)
			{
				for (int dx = -TrunkReach; dx <= TrunkReach; dx++)
				{
					long key = Key(cx + dx, cz + dz);
					if (!trunks.ContainsKey(key) && treesOf.ContainsKey(key))
					{
						Trunks(key);
						return;
					}
				}
			}
		}

		/// <summary>A collider round each tree's trunk on one loaded tile (the trees themselves are drawn instanced, with no objects of their own).</summary>
		private void Trunks(long key)
		{
			if (!tiles.TryGetValue(key, out GameObject tile) || !treesOf.TryGetValue(key, out Plant[] trees))
			{
				return;
			}
			GameObject go = new GameObject("Trunks") { layer = layer };
			go.transform.SetParent(tile.transform, false);
			var colliders = new CapsuleCollider[trees.Length];
			for (int i = 0; i < trees.Length; i++)
			{
				Plant p = trees[i];
				float tall = Foliage.Tall(p);
				CapsuleCollider c = go.AddComponent<CapsuleCollider>();
				c.center = p.Pos + Vector3.up * (tall * 0.3f);
				c.radius = 0.9f + 0.4f * p.Scale;
				c.height = tall * 0.6f;
				colliders[i] = c;
			}
			go.AddComponent<PineTrunks>().Setup(this, key, colliders);
			trunks[key] = go;
		}

		internal bool CanStrikePine(Rigidbody body) => foliage != null && foliage.CanShedSnow && body != null && !body.isKinematic &&
			(player != null && body == player.rb || body.TryGetComponent<TrafficBody>(out _));

		internal void StrikePine(long tile, int tree)
		{
			if (foliage.ShedSnow(tile, tree)) EventLink.TreeSnowToAll(tile, tree);
		}

		internal void ReceiveTreeSnow(long tile, int tree) => foliage?.ShedSnow(tile, tree);

		private void MakeBreakableProps(Transform tile, Heights data, long key)
		{
			List<Buildings.Prop> props = data.Buildings?.Props;
			if (props == null) return;
			// The building generator visits the same homes and benches in order on every machine.
			var loaded = new BreakableProp[props.Count];
			for (int i = 0; i < props.Count; i++)
			{
				Buildings.Prop prop = props[i];
				var go = new GameObject(prop.IsBench ? "Park Bench" : "Mailbox") { layer = roadLayer };
				go.transform.SetParent(tile, false);
				go.transform.localPosition = prop.Position;
				go.transform.localRotation = Quaternion.LookRotation(prop.Forward);
				go.AddComponent<MeshFilter>().sharedMesh = prop.IsBench
					? (benchMesh ??= SharedPropMesh(true)) : (mailboxMesh ??= SharedPropMesh(false));
				var renderer = go.AddComponent<MeshRenderer>();
				renderer.sharedMaterials = propMaterials;
				foreach (var (centre, size, _) in prop.IsBench ? Buildings.BenchParts : Buildings.MailboxParts)
				{
					var box = go.AddComponent<BoxCollider>();
					box.center = centre;
					box.size = size;
				}
				loaded[i] = go.AddComponent<BreakableProp>();
				loaded[i].Setup(this, key, i, prop.IsBench, renderer);
				loaded[i].SetShadows(WithinTileReach(key, propShadowReach));
			}
			breakableProps[key] = loaded;
		}

		private static Mesh SharedPropMesh(bool bench)
		{
			RoadMeshData data = Buildings.PropMesh(bench);
			var mesh = new Mesh { name = bench ? "OpenWorld Park Bench" : "OpenWorld Mailbox",
				vertices = data.Vertices, normals = data.Normals, uv = data.Uv, subMeshCount = 2 };
			mesh.SetTriangles(data.Triangles[Buildings.Wood], 0, false);
			mesh.SetTriangles(data.Triangles[Buildings.Metal], 1, true);
			mesh.UploadMeshData(true);
			return mesh;
		}

		private bool WithinTileReach(long key, int reach)
		{
			Unkey(key, out int x, out int z);
			return Math.Abs((long)x - detailX) <= reach && Math.Abs((long)z - detailZ) <= reach;
		}

		private void UpdateTileDetail(int x, int z)
		{
			int reach = Mod.TreeShadowReach.Value;
			if (detailX == x && detailZ == z && propShadowReach == reach) return;
			detailX = x;
			detailZ = z;
			propShadowReach = reach;
			foreach (var pair in breakableProps)
			{
				bool shadows = WithinTileReach(pair.Key, reach);
				foreach (BreakableProp prop in pair.Value)
					if (prop != null) prop.SetShadows(shadows);
			}
			foreach (TileSnow tile in surfaceTiles.Values)
				tile.SetPileCollision(WithinTileReach(tile.Key, TrunkReach + 1));
		}

		internal bool CanBreakProp(Rigidbody body) => body != null && !body.isKinematic &&
			(player != null && body == player.rb || body.TryGetComponent(out TrafficBody car) && !car.Remote ||
			body.TryGetComponent(out TruckPart part) && part.Truck != null && !part.Truck.Remote);

		internal void ReceivePropBreak(long tile, int index, Vector3 velocity)
		{
			// Each tile load starts with intact props. Only live breaks on tiles already present are applied.
			if (breakableProps.TryGetValue(tile, out BreakableProp[] props) && (uint)index < (uint)props.Length && props[index] != null)
				props[index].Break(velocity);
		}

		/// <summary>
		/// One of the tile's parts (its roads, verges or water): a mesh with a submesh per material, a collider if it is driven on,
		/// and its own grip if that is not tarmac's.
		/// </summary>
		private GameObject Part(Transform tile, string name, Heights data, RoadMeshData r, Material[] materials, bool solid, float grip, float drag)
		{
			if (r == null)
			{
				return null;
			}
			Mesh mesh = new Mesh { name = "OpenWorld " + name + " " + data.Tx + "," + data.Tz };
			if (r.Vertices.Length > 65000)
			{
				mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
			}
			mesh.vertices = r.Vertices;
			mesh.normals = r.Normals;
			mesh.uv = r.Uv;
			// Only upload occupied submeshes. Buildings have 37 possible finishes but most tiles use few.
			int used = 0;
			foreach (int[] faces in r.Triangles)
				if (faces.Length != 0) used++;
			mesh.subMeshCount = used;
			bool compact = used != materials.Length || used != r.Triangles.Length;
			Material[] drawn = compact ? new Material[used] : materials;
			int[] sourceSlots = compact && data.Surfaces != null ? new int[used] : null;
			int index = 0;
			for (int slot = 0; slot < r.Triangles.Length; slot++)
			{
				if (r.Triangles[slot].Length == 0) continue;
				mesh.SetTriangles(r.Triangles[slot], index, false);
				if (compact) drawn[index] = materials[slot];
				if (sourceSlots != null) sourceSlots[index] = slot;
				index++;
			}
			mesh.RecalculateBounds();
			GameObject go = new GameObject(name) { layer = roadLayer };
			go.transform.SetParent(tile, false);
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer partRenderer = go.AddComponent<MeshRenderer>();
			partRenderer.sharedMaterials = drawn;
			data.Surfaces?.Register(name, partRenderer, drawn, sourceSlots);
			// Flat paving receives terrain shadows. Bridges and raised median barriers also cast them.
			bool raisedRoad = name == "Roads" && (r.Triangles[RoadMesh.Concrete].Length != 0 || r.Triangles[RoadMesh.Boards].Length != 0);
			bool building = name == "Buildings";
			if (building && buildingShadowPass && Buildings.HasSplitRoofFinish(r.Triangles))
			{
				BuildingShadows(go.transform, mesh, data.BuildingShadowGeometry ?? Buildings.BuildShadowGeometry(r),
					materials[Buildings.Stone]);
				partRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			}
			else if (!building && !raisedRoad)
			{
				partRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			}
			if (solid)
			{
				go.AddComponent<MeshCollider>().sharedMesh = mesh;
				if (grip != 1f || drag != 1f)
				{
					HandlingModifier handling = go.AddComponent<HandlingModifier>();
					handling.gripModifier = grip;
					handling.resistanceModifier = drag;
					handling.background = true;
				}
			}
			go.AddComponent<TileMesh>().Mesh = mesh;
			return go;
		}

		/// <summary>The opaque building faces share one draw in each shadow pass even when roof tops need different textures.</summary>
		private static void BuildingShadows(Transform parent, Mesh visible, Buildings.ShadowGeometry geometry, Material opaque)
		{
			// Separate Unity meshes own their buffers. Pick the index width of the welded shadow vertices.
			Mesh mesh = new Mesh { name = visible.name + " Shadows" };
			if (geometry.Positions.Length > 65000)
				mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
			mesh.vertices = geometry.Positions;
			mesh.normals = geometry.Normals;
			mesh.SetTriangles(geometry.Indices, 0, false);
			mesh.bounds = visible.bounds;
			mesh.UploadMeshData(true);

			GameObject go = new GameObject("Building Shadows") { layer = parent.gameObject.layer };
			go.transform.SetParent(parent, false);
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer renderer = go.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = opaque;
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
			renderer.receiveShadows = false;
			go.AddComponent<TileMesh>().Mesh = mesh;
		}

		/// <summary>How many tiles round the other end's mouth are loaded ahead of a wrap (2: 500 units, past the fog in the tunnel's dark).</summary>
		private const int WrapRadius = 2;

		/// <summary>
		/// True when world (x, z) is within <see cref="Wrap.Preload"/> of one of the highway's open tunnels: then the tile round the
		/// other end's mouth (a little into the world from it), whose ground is loaded too so the car lands on it.
		/// </summary>
		private static bool WrapTarget(double x, double z, out int tx, out int tz)
		{
			tx = tz = 0;
			for (int i = 0; i < Network.Portals.Count; i++)
			{
				if (!Wrap.Open(i))
				{
					continue;
				}
				Wrap.Into(i, x, z, out double along, out double across);
				if (along > -Wrap.Preload && along < Wrap.Length + 50.0 && Math.Abs(across) < Wrap.Preload)
				{
					Network.Portal q = Network.Portals[Wrap.Other(i)];
					tx = TileOf(q.X - q.DirX * 150.0);
					tz = TileOf(q.Z - q.DirZ * 150.0);
					return true;
				}
			}
			return false;
		}

		/// <summary>
		/// The highway's wrap (<see cref="Wrap"/>): a car past the glue plane in one of the trunk's tunnels, going out, is put in the
		/// other. Done as an origin shift that leaves the car, its cockpit and the cameras following it where they are in the scene, so
		/// the world swaps round them and nothing is seen sweeping across the map; the leftover (less than half a tile across, and the
		/// difference in the two roads' heights) moves the car and its cameras. Its speed and heading carry on as they were: the two
		/// tunnels face opposite ways, so going west at one end is going west at the other.
		/// </summary>
		private void WrapRound()
		{
			if (Wrap.A < 0)
			{
				return;
			}
			Origin.World(player.transform.position, out double x, out double z);
			Vector3 velocity = player.rb != null ? player.rb.linearVelocity : Vector3.zero;
			for (int i = 0; i < Network.Portals.Count; i++)
			{
				Network.Portal p = Network.Portals[i];
				if (!Wrap.Open(i) || !Wrap.Past(i, x, z) || velocity.x * p.DirX + velocity.z * p.DirZ <= 0.0)
				{
					continue;
				}
				Wrap.Move(i, out double dx, out double dz, out double dy);
				// Ground under the other end now, if the preload has not finished it.
				BuildAround(x + dx, z + dz, 1);
				Transform car = player.transform.root;
				HashSet<Transform> keep = new HashSet<Transform> { car };
				foreach (Camera camera in FindObjectsByType<Camera>(FindObjectsSortMode.None))
				{
					Transform top = camera.transform.root;
					if ((camera.name == "Main Camera" || camera.name == "OutsideCamera" || camera.name == "RearViewCamera") && top != transform.root)
					{
						keep.Add(top);
					}
				}
				float sx = Mathf.Round((float)(dx / TileSize)) * TileSize, sz = Mathf.Round((float)(dz / TileSize)) * TileSize;
				Origin.Shift(sx, sz, keep);
				Origin.MoveKept(keep, new Vector3((float)(dx - sx), (float)dy, (float)(dz - sz)));
				if (player.rb != null)
				{
					player.rb.position = player.transform.position;
				}
				// Tyre marks would draw a streak from where the car was.
				foreach (TrailRenderer trail in car.GetComponentsInChildren<TrailRenderer>())
				{
					trail.Clear();
				}
				Origin.World(player.transform.position, out double nx, out double nz);
				Mod.Log.LogInfo("The highway wrapped round: from the " + (p.DirX < 0 ? "west" : "east") + " edge's tunnel to the " + (p.DirX < 0 ? "east" : "west")
					+ "'s, world (" + x.ToString("0") + ", " + z.ToString("0") + ") to (" + nx.ToString("0") + ", " + nz.ToString("0") + "), at " + (velocity.magnitude / 3.3f * 3.6f).ToString("0") + " km/h");
				return;
			}
		}

		/// <summary>The key place the teleport went to last (-1: none yet, so the first press goes to the first).</summary>
		private int destination = -1;
		private string destinationName;
		private float destinationShown;

		/// <summary>
		/// Moves the car to the next key place (debug; <paramref name="step"/> -1 for the one before), on the road there and facing along
		/// it, building the ground there first so it lands on something.
		/// </summary>
		private void TeleportNext(int step)
		{
			List<Destinations.Place> places = Destinations.All;
			if (places.Count == 0)
			{
				return;
			}
			destination = ((destination < 0 && step < 0 ? 0 : destination + step) % places.Count + places.Count) % places.Count;
			Destinations.Place place = places[destination];
			double len = Math.Sqrt(place.Dx * place.Dx + place.Dz * place.Dz);
			double ux = len > 1e-6 ? place.Dx / len : 0.0, uz = len > 1e-6 ? place.Dz / len : 1.0;
			// Another player may be standing on the place (the spawn, a grid): the first spot along the road, then beside it, with no car.
			double x = place.X, z = place.Z;
			string offset = "";
			for (int i = 0; i < TeleportOffsets.Length; i++)
			{
				double along = TeleportOffsets[i].along, across = TeleportOffsets[i].across;
				double tx = place.X + ux * along - uz * across, tz = place.Z + uz * along + ux * across;
				WorldGen.ClampInside(ref tx, ref tz, 50.0);
				if (!GameMode.CarNear(Origin.Local(tx, 0f, tz)))
				{
					x = tx;
					z = tz;
					offset = i == 0 ? "" : ", another car there so " + along.ToString("0") + " along and " + across.ToString("0") + " across";
					break;
				}
				if (i == TeleportOffsets.Length - 1)
				{
					offset = ", cars on every spot tried so on the place itself";
				}
			}
			BuildAround(x, z, 1);
			Place(x, z, Quaternion.LookRotation(new Vector3((float)ux, 0f, (float)uz), Vector3.up));
			// A moment of god mode, so landing against a car or a wall does not hurt; released only if this set it (as the garage does).
			if (!CarLink.godMode)
			{
				CarLink.godMode = true;
				teleportGodUntil = Time.time + TeleportGod;
			}
			else if (teleportGodUntil >= 0f)
			{
				teleportGodUntil = Time.time + TeleportGod;
			}
			destinationName = (destination + 1) + "/" + places.Count + "  " + place.Name;
			destinationShown = Time.realtimeSinceStartup;
			Mod.Log.LogInfo("Teleported to " + place.Name + ": world (" + x.ToString("0") + ", " + z.ToString("0") + "), ground " + WorldGen.Height(x, z).ToString("0") + " units" + offset);
		}

		/// <summary>The spots a teleport tries in turn, along the road and across it from the place, in units (a car is about 14 long).</summary>
		private static readonly (double along, double across)[] TeleportOffsets = { (0, 0), (30, 0), (-30, 0), (60, 0), (-60, 0), (0, 15), (0, -15) };

		/// <summary>Seconds of god mode after a teleport.</summary>
		private const float TeleportGod = 2f;

		/// <summary>Game time the teleport's god mode ends; below zero when the teleport did not set it.</summary>
		private float teleportGodUntil = -1f;

		/// <summary>Puts the player car upright on the ground at world (x, z), stopped. Used by the teleport and by a reset.</summary>
		internal void Place(double x, double z, Quaternion rotation)
		{
			Vector3 at = Origin.Local(x, (float)WorldGen.Height(x, z) + 2f, z);
			player.transform.SetPositionAndRotation(at, rotation);
			player.noAirtimeUntil = Time.time + 2f;
			if (player.rb != null)
			{
				player.rb.position = at;
				player.rb.rotation = rotation;
				player.rb.linearVelocity = Vector3.zero;
				player.rb.angularVelocity = Vector3.zero;
			}
			Physics.SyncTransforms();
		}

		private GUIContent overlay;
		private float overlayAt, overlayWidth, overlayHeight;

		private void OnGUI()
		{
			// The place just teleported to, for a few seconds, mid-screen at the top.
			if (destinationName != null && Time.realtimeSinceStartup - destinationShown < 4f)
			{
				GUI.Label(new Rect(Screen.width * 0.5f - 300f, 40f, 600f, 30f), destinationName, new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 22 });
			}
			if (!Mod.ShowCoords.Value || player == null)
			{
				return;
			}
			// The text and its height made four times a second, not on every OnGUI call (several a frame): laying out the long overlay
			// cost the frame time it was there to measure.
			float width = Mathf.Min(900f, Screen.width - 24f);
			if (overlay == null || Time.unscaledTime >= overlayAt || width != overlayWidth)
			{
				overlayAt = Time.unscaledTime + 0.25f;
				overlayWidth = width;
				Origin.World(player.transform.position, out double x, out double z);
				string text = "world " + (x / 1000.0).ToString("0.000") + ", " + (z / 1000.0).ToString("0.000") + " thousand units   height " + ((player.transform.position.y - Network.Lift) / 3.3).ToString("0") + " m above the sea\n"
					+ "scene " + player.transform.position.x.ToString("0") + ", " + player.transform.position.z.ToString("0") + "   origin " + Origin.X.ToString("0") + ", " + Origin.Z.ToString("0") + "   shifts " + Origin.Shifts + "\n"
					+ "tiles " + tiles.Count + " loaded, " + working.Count + " in work"
					+ (Sky.Status != null ? "\n" + Sky.Status : "")
					+ (Deer.Status != null ? "\n" + Deer.Status : "")
					+ (TrafficCars.Status != null ? "\n" + TrafficCars.Status : "")
					+ (FarView.Showing && FarView.Status != null ? "\n" + FarView.Status : "")
					+ (FramePerf.Text() is string frame ? "\n" + frame : "");
				// As tall as the text is (the deer's and the traffic's lines wrap), so nothing is cut off at the bottom.
				overlay = new GUIContent(text);
				overlayHeight = GUI.skin.label.CalcHeight(overlay, width) + 4f;
			}
			GUI.Label(new Rect(12f, 12f, width, overlayHeight), overlay);
		}

		private void OnDestroy()
		{
			WorldAssets.Free(snowMaterials.Values);
			if (parkingTracksMaterial != null) WorldAssets.Free(parkingTracksMaterial);
			WorldAssets.Free(new[] { pileMaterial, snowmanMaterial, lakeIceMaterial, pondIceMaterial });
			if (snowmanMesh != null) Destroy(snowmanMesh);
			if (benchMesh != null) Destroy(benchMesh);
			if (mailboxMesh != null) Destroy(mailboxMesh);
			snowMaterials.Clear();
			snowSourcePixels.Clear();
			preparedSnow.Clear();
			failedSnow.Clear();
			awaitingSnowMaterials.Clear();
			FramePerf.Remove();
			if (Instance == this)
			{
				Instance = null;
			}
			tiles.Clear();
			breakableProps.Clear();
			if (maps.Count > 0)
			{
				maps.Clear();
				MapView.Changed();
			}
		}

		private static bool InWorld(int tx, int tz)
		{
			// A tile is built if any of it is inside the world square, so the edge wall is whole.
			double min = -WorldGen.Half - TileSize;
			return tx * (double)TileSize > min && tz * (double)TileSize > min && tx * (double)TileSize < WorldGen.Half && tz * (double)TileSize < WorldGen.Half;
		}

		private static int TileOf(double v)
		{
			return (int)Math.Floor(v / TileSize);
		}

		private static long Key(int tx, int tz)
		{
			return ((long)tx << 32) | (uint)tz;
		}

		private static void Unkey(long key, out int tx, out int tz)
		{
			tx = (int)(key >> 32);
			tz = (int)(uint)key;
		}

		private static int Distance(long key, int cx, int cz)
		{
			Unkey(key, out int tx, out int tz);
			return (tx - cx) * (tx - cx) + (tz - cz) * (tz - cz);
		}
	}

	/// <summary>Updates the existing renderers with shared materials. Ground and other settled surfaces change once per race.</summary>
	internal sealed class TileSnow
	{
		private sealed class Surface
		{
			internal MeshRenderer Renderer;
			internal Material[] Sources, Shown;
			// Keep tracking the snowy materials while the original-material diagnostic is showing the sources.
			internal byte[] SnowStages, TargetStages;
			internal List<(int index, RoadKind kind, RoadMesh.SnowSurface finish, bool dynamic)> Slots =
				new List<(int, RoadKind, RoadMesh.SnowSurface, bool)>();
		}

		private readonly Streamer owner;
		private readonly double x, z, height;
		private Storms.TileSnowSamples roadSamples;
		private readonly List<Surface> surfaces = new List<Surface>();
		private readonly List<Surface> renderSurfaces = new List<Surface>();
		private List<Surface> circuitSurfaces;
		internal bool HasCircuit => circuitSurfaces != null;
		private bool tracksVisible;
		private int pileStage;
		private MeshCollider pileCollider;
		private MeshRenderer pileRenderer;
		private MeshFilter pileFilter;
		private Mesh[] pileStages;
		private bool pileCollision;
		private Texture2D ground;
		private Color32[] bare;
		private byte[] mask;
		private bool hasRoad;
		internal readonly long Key;
		internal bool Removed;
		internal bool WaitingForMaterials;
		internal GameObject ParkingTracks;
		internal GameObject SnowmanGroup;

		internal void SetPiles(MeshCollider collider, MeshRenderer renderer, MeshFilter filter, Mesh[] stages)
		{
			pileCollider = collider;
			pileRenderer = renderer;
			pileRenderer.enabled = !ChristmasPerf.BareMaterials;
			pileFilter = filter;
			pileStages = stages;
		}

		internal void SetPileCollision(bool nearby)
		{
			if (pileCollider == null || pileCollision == nearby) return;
			pileCollision = nearby;
			pileCollider.sharedMesh = nearby && pileStage != 0 ? pileStages[pileStage - 1] : null;
		}

		internal TileSnow(Streamer streamer, long key, int tx, int tz, double elevation, Texture2D texture, Color32[] colours, byte[] snowMask,
			Storms.TileSnowSamples samples)
		{
			owner = streamer;
			Key = key;
			x = (tx + 0.5) * Streamer.TileSize;
			z = (tz + 0.5) * Streamer.TileSize;
			height = elevation;
			roadSamples = samples;
			if (snowMask != null)
			{
				ground = texture;
				bare = colours;
				mask = snowMask;
			}
		}

		internal static bool SnowSlot(string name, int slot, out RoadKind kind, out RoadMesh.SnowSurface finish, out bool moving)
		{
			kind = RoadKind.Street;
			finish = RoadMesh.SnowSurface.Settled;
			moving = false;
			switch (name)
			{
				case "Roads":
					if (slot == RoadMesh.Boards || slot == RoadMesh.Concrete) return false;
					if (slot != RoadMesh.Shingles)
					{
						kind = (RoadKind)slot;
						finish = RoadMesh.SnowSurface.Road;
						moving = true;
					}
					break;
				case "Median": break;
				case "Verges": finish = RoadMesh.SnowSurface.Verge; break;
				case "Shoopz Access": finish = RoadMesh.SnowSurface.Parking; moving = true; break;
				case "Sidewalks": finish = RoadMesh.SnowSurface.Sidewalk; break;
				case "Tracks": kind = RoadKind.Lane; moving = true; break;
				case "Circuit":
				case "Gravel": finish = RoadMesh.SnowSurface.Circuit; break;
				case "Buildings":
					if (slot == Buildings.Asphalt || slot == Buildings.Bays || slot == Buildings.Concrete)
					{
						finish = RoadMesh.SnowSurface.Parking;
						moving = true;
					}
					else if (slot < Buildings.RoofStart) return false;
					break;
				default: return false;
			}
			return true;
		}

		internal void Register(string name, MeshRenderer renderer, Material[] materials, int[] sourceSlots)
		{
			Surface group = null;
			for (int index = 0; index < materials.Length; index++)
			{
				int slot = sourceSlots == null ? index : sourceSlots[index];
				if (!SnowSlot(name, slot, out RoadKind kind, out RoadMesh.SnowSurface finish, out bool moving)) continue;
				if (Streamer.SnowSource(materials[index]) == null) continue;
				group ??= new Surface { Renderer = renderer, Sources = materials, SnowStages = new byte[materials.Length],
					TargetStages = new byte[materials.Length] };
				group.Slots.Add((index, kind, finish, moving));
				hasRoad |= moving;
			}
			if (group != null)
			{
				if (group.Slots[0].finish == RoadMesh.SnowSurface.Circuit)
					(circuitSurfaces ??= new List<Surface>()).Add(group);
				else surfaces.Add(group);
				renderSurfaces.Add(group);
			}
		}

		internal void CompareMaterials(bool bareMaterials)
		{
			foreach (Surface group in renderSurfaces)
				group.Renderer.sharedMaterials = bareMaterials ? group.Sources : group.Shown ?? group.Sources;
			if (ParkingTracks != null) ParkingTracks.SetActive(!bareMaterials && tracksVisible);
			if (pileRenderer != null) pileRenderer.enabled = !bareMaterials;
		}

		internal bool Samples(double snowLine) => (hasRoad || pileCollider != null) && snowLine < height + 50;
		internal Storms.RoadSnow Sample(Storms storms, double time) =>
			(roadSamples ??= new Storms.TileSnowSamples(x, z, height)).CoverAt(storms, time);
		internal void ShowRoad(Storms.RoadSnow road) => Show(road, 0, false);
		internal void ShowCircuit(int stage)
		{
			foreach (Surface group in circuitSurfaces)
			{
				bool changed = false;
				foreach (var slot in group.Slots) changed |= SetStage(group, slot, stage);
				if (changed && !ChristmasPerf.BareMaterials) group.Renderer.sharedMaterials = group.Shown;
			}
		}

		internal void Settle(double cover, Storms.RoadSnow? sampled = null)
		{
			if (mask != null)
			{
				if (cover > 0)
				{
					for (int i = 0; i < bare.Length; i++)
					{
						LandUse.Rgb colour = LandUse.UnderSnow(new LandUse.Rgb(bare[i].r, bare[i].g, bare[i].b), cover * mask[i] / 255);
						bare[i] = new Color32(colour.R, colour.G, colour.B, 255);
					}
					ground.SetPixels32(bare);
				}
				ground.Apply(false, true);
				bare = null;
				mask = null;
				ground = null;
			}
			if (SnowmanGroup != null) SnowmanGroup.SetActive(cover > Snowmen.Cover);
			Show(sampled ?? new Storms.RoadSnow(cover), cover, true);
			// Keep the settled slots for deferred uploads and the diagnostic. Only road groups need polling.
			surfaces.RemoveAll(group => !group.Slots.Exists(slot => slot.dynamic));
		}

		private void Show(Storms.RoadSnow road, double cover, bool settling)
		{
			if (pileCollider != null) ShowPiles(road.At(RoadKind.Street));
			if (ParkingTracks != null)
			{
				tracksVisible = road.At(RoadKind.Street) >= 0.36;
				bool showTracks = tracksVisible && !ChristmasPerf.BareMaterials;
				if (ParkingTracks.activeSelf != showTracks) ParkingTracks.SetActive(showTracks);
			}
			foreach (Surface group in surfaces)
			{
				bool changed = false;
				foreach (var slot in group.Slots)
				{
					if (!settling && !slot.dynamic) continue;
					int stage = RoadMesh.SnowStage(slot.dynamic ? road.At(slot.kind) : cover);
					changed |= SetStage(group, slot, stage);
				}
				if (changed && !ChristmasPerf.BareMaterials) group.Renderer.sharedMaterials = group.Shown;
			}
		}

		private bool SetStage(Surface group, (int index, RoadKind kind, RoadMesh.SnowSurface finish, bool dynamic) slot, int stage)
		{
			group.TargetStages[slot.index] = (byte)stage;
			if (stage == group.SnowStages[slot.index]) return false;
			Material source = group.Sources[slot.index];
			Material material = owner.SnowMaterial(source, stage, slot.kind, slot.finish);
			if (material == null)
			{
				owner.AwaitSnowMaterials(this);
				return false;
			}
			group.Shown ??= (Material[])group.Sources.Clone();
			group.Shown[slot.index] = material;
			group.SnowStages[slot.index] = (byte)stage;
			return true;
		}

		internal void ApplyPendingMaterials()
		{
			foreach (Surface group in renderSurfaces)
			{
				bool changed = false;
				foreach (var slot in group.Slots)
					changed |= SetStage(group, slot, group.TargetStages[slot.index]);
				if (changed && !ChristmasPerf.BareMaterials) group.Renderer.sharedMaterials = group.Shown;
			}
		}

		private void ShowPiles(double cover)
		{
			int stage = ParkingSnow.PileStage(cover, pileStage);
			if (stage == pileStage) return;
			pileStage = stage;
			Mesh mesh = stage != 0 ? pileStages[stage - 1] : null;
			pileFilter.sharedMesh = mesh;
			if (pileCollision) pileCollider.sharedMesh = mesh;
			pileCollider.gameObject.SetActive(stage != 0);
		}
	}

	/// <summary>Identifies which of the tile's trunk colliders took the hit without giving every pine its own object.</summary>
	internal sealed class PineTrunks : MonoBehaviour
	{
		private const float StrikeSpeed = (float)(10.0 * Traffic.Mph);
		private Streamer streamer;
		private long tile;
		private CapsuleCollider[] trunks;

		internal void Setup(Streamer owner, long key, CapsuleCollider[] colliders)
		{
			streamer = owner;
			tile = key;
			trunks = colliders;
		}

		private void OnCollisionEnter(Collision hit)
		{
			if (hit.relativeVelocity.sqrMagnitude <= StrikeSpeed * StrikeSpeed || !streamer.CanStrikePine(hit.rigidbody)) return;
			try
			{
				for (int i = 0; i < hit.contactCount; i++)
				{
					if (!(hit.GetContact(i).thisCollider is CapsuleCollider trunk)) continue;
					int tree = Array.IndexOf(trunks, trunk);
					if (tree >= 0) streamer.StrikePine(tile, tree);
				}
			}
			catch (Exception e)
			{
				Mod.Log.LogWarning("A pine could not shed its snow: " + e.Message);
			}
		}
	}

	/// <summary>A mailbox or bench that can be knocked loose for the life of its tile.</summary>
	internal sealed class BreakableProp : MonoBehaviour
	{
		private const float DebrisLife = 5f;
		private Streamer streamer;
		private long tile;
		private int index;
		private bool isBench, broken;
		private MeshRenderer propRenderer;

		internal void Setup(Streamer owner, long tile, int index, bool isBench, MeshRenderer renderer)
		{
			streamer = owner;
			this.tile = tile;
			this.index = index;
			this.isBench = isBench;
			propRenderer = renderer;
		}

		internal void SetShadows(bool enabled)
		{
			propRenderer.shadowCastingMode = enabled ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
		}

		private void OnCollisionEnter(Collision hit)
		{
			Rigidbody striker = hit.rigidbody;
			if (broken || !streamer.CanBreakProp(striker)) return;
			float threshold = (float)((isBench ? 15.0 : 10.0) * Traffic.Mph);
			Vector3 velocity = hit.relativeVelocity;
			for (int i = 0; i < hit.contactCount; i++)
			{
				ContactPoint contact = hit.GetContact(i);
				if (Mathf.Abs(Vector3.Dot(velocity, contact.normal)) <= threshold) continue;
				// Aim the debris away from the striker, regardless of the contact's velocity convention.
				if (Vector3.Dot(velocity, contact.point - striker.worldCenterOfMass) < 0f) velocity = -velocity;
				Vector3 fling = Vector3.ClampMagnitude(velocity * 0.65f + Vector3.up * 5f, PropBreakRoom.MaxVelocity);
				Break(fling);
				EventLink.PropBreakToAll(tile, index, fling);
				return;
			}
		}

		internal void Break(Vector3 velocity)
		{
			if (broken) return;
			broken = true;
			Rigidbody debris = gameObject.AddComponent<Rigidbody>();
			debris.mass = isBench ? 40f : 12f;
			debris.interpolation = RigidbodyInterpolation.Interpolate;
			debris.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
			debris.linearVelocity = velocity;
			debris.angularVelocity = Vector3.Cross(Vector3.up, velocity) * 0.12f;
			Destroy(gameObject, DebrisLife);
		}
	}

	/// <summary>Destroys a tile's mesh and texture with the tile (ones made in code are not freed with their object).</summary>
	internal sealed class TileMesh : MonoBehaviour
	{
		internal Mesh Mesh;
		internal Texture2D Texture;

		private void OnDestroy()
		{
			if (Mesh != null)
			{
				Destroy(Mesh);
			}
			if (Texture != null)
			{
				Destroy(Texture);
			}
		}
	}
}
