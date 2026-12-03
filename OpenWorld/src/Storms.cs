using System;
using System.Threading;

namespace HalfGripOpenWorld
{
	internal enum SeasonMode { Auto, Off, ForceWinter, ForceDecorations }

	/// <summary>The race keeps its opening date through midnight. Only the host supplies a date in a room.</summary>
	internal sealed class RaceSeason
	{
		internal const byte Tag = 0xC1;
		internal readonly int Seed;
		internal readonly SeasonMode Mode;
		internal DateTime? Date { get; private set; }

		internal RaceSeason(int seed, SeasonMode mode, DateTime? date)
		{
			Seed = seed;
			Mode = mode;
			Date = date?.Date;
		}

		internal int ClimateMonth => Mode == SeasonMode.Off ? 0 :
			Mode == SeasonMode.ForceWinter ? 1 : Date?.Month ?? 0;

		internal bool WinterCoat => ClimateMonth == 11 || ClimateMonth == 12 ||
			(ClimateMonth >= 1 && ClimateMonth <= 3);

		internal bool FrozenInlandWater => ClimateMonth == 12 || ClimateMonth == 1 || ClimateMonth == 2;

		internal bool Decorations => Mode == SeasonMode.ForceDecorations ||
			(Mode != SeasonMode.Off && Date.HasValue &&
			(Date.Value.Month == 12 || (Date.Value.Month == 1 && Date.Value.Day <= 6)));

		/// <summary>A request contains the race seed. The host appends its day count to the reply.</summary>
		internal byte[] Packet()
		{
			byte[] packet = new byte[Date.HasValue ? 9 : 5];
			packet[0] = Tag;
			BitConverter.GetBytes(Seed).CopyTo(packet, 1);
			if (Date.HasValue)
			{
				BitConverter.GetBytes((int)(Date.Value.Ticks / TimeSpan.TicksPerDay)).CopyTo(packet, 5);
			}
			return packet;
		}

		internal bool Matches(byte[] packet) => (packet.Length == 5 || packet.Length == 9) &&
			packet[0] == Tag && BitConverter.ToInt32(packet, 1) == Seed;

		internal bool Accept(byte[] packet)
		{
			if (Date.HasValue || !Matches(packet) || packet.Length != 9)
			{
				return false;
			}
			int days = BitConverter.ToInt32(packet, 5);
			if (days < 0 || days > DateTime.MaxValue.Ticks / TimeSpan.TicksPerDay)
			{
				return false;
			}
			Date = new DateTime(days * TimeSpan.TicksPerDay);
			return true;
		}
	}

	/// <summary>
	/// The weather over the world: rain cells that are born, drift with the wind, build, rain and die away, so it rains in some places
	/// and not in others, and a shower can be seen coming, driven out of or waited out. Snow instead of rain above the race's snow line.
	///
	/// Everything is a pure function of the room's seed, a world position and the race clock (<c>TrackManager.TimeSinceRaceStart</c>,
	/// which the Multiplayer mod starts on the host's go for everybody). So every player in a room gets the same storms in the same places
	/// at the same moments without anything being sent, and a player who drives to where another is sees the same sky. Like the world's
	/// layout it draws only from integer hashing and plain arithmetic (<see cref="Noise"/>, <see cref="DetMath"/>), never System.Random or
	/// UnityEngine.Random.
	///
	/// The cells: race time is cut into slots of <see cref="Slot"/> seconds, and each slot gives birth to a few cells (more on a wetter
	/// day), each with its own birth time, life, size, strength and drift (the wind at its birth, which turns slowly over the race, plus a
	/// little of its own). Cells born before the race started are counted too, so the race does not begin under a clear sky everywhere.
	/// A cell's middle is where it rains hardest, ragged at the edge (noise carried along with the cell); its cloud reaches further, so
	/// the sky darkens before the rain comes. High ground gets a little more rain.
	///
	/// Wet roads have memory: <see cref="Wetness"/> looks back over the last <see cref="DrySeconds"/> of rain at a spot, so a road a storm
	/// has just passed over is still wet under a clear sky, and dries.
	/// </summary>
	internal sealed class Storms
	{
		/// <summary>Seconds of race time per birth slot.</summary>
		internal const double Slot = 600.0;

		/// <summary>The longest a cell lives; slots this far back can still have a cell alive.</summary>
		private const double MaxLife = 3600.0;

		/// <summary>The most cells one slot can give birth to (on the wettest day).</summary>
		private const int MaxPerSlot = 20;

		/// <summary>How long a road takes to dry after the rain on it stops, in seconds.</summary>
		internal const double DrySeconds = 600.0;

		/// <summary>Steps of the look back for <see cref="Wetness"/>.</summary>
		private const double WetStep = 30.0;

		private readonly ulong salt;

		/// <summary>How wet the day is, 0.1 to 1: scales how many cells are born.</summary>
		internal readonly double Raininess;

		internal const double NoSnowLine = 10000;

		/// <summary>Height from sea level above which it snows rather than rains (with a band of sleet either side).</summary>
		internal double SnowLine
		{
			get
			{
				if (season?.Mode == SeasonMode.ForceWinter) return -100;
				switch (season?.ClimateMonth ?? 0)
				{
					case 11: return 180 + 400 * snowDraw;
					case 12: return -100;
					case 1: return -140 + 330 * snowDraw;
					case 2: return -120 + 350 * snowDraw;
					case 3: return 120 + 400 * snowDraw;
					default: return NoSnowLine; // Above every summit, including while waiting for the host's date.
				}
			}
		}

		private readonly RaceSeason season;
		private readonly double snowDraw;
		private readonly double coverDraw, depthDraw;

		/// <summary>Settled snow at the start, held for the race. December always opens with snow lying.</summary>
		internal double SnowCover
		{
			get
			{
				if (season?.Date == null || season.Mode == SeasonMode.Off) return 0;
				bool guaranteed = season.Mode == SeasonMode.ForceWinter || season.ClimateMonth == 12;
				double odds = season.ClimateMonth switch { 11 => 0.06, 1 => 0.56, 2 => 0.50, 3 => 0.19, _ => 0 };
				if (!guaranteed && coverDraw >= odds) return 0;
				return guaranteed ? 0.78 + 0.22 * depthDraw : 0.36 + 0.64 * depthDraw;
			}
		}

		/// <summary>Snow retained from the start and from each snowfall sample. Ploughing and salt clear the trunk first.</summary>
		internal struct RoadSnow
		{
			private double trunk, main, minor, street, lane;
			internal RoadSnow(double settled)
			{
				trunk = settled * 0.10;
				main = settled * 0.19;
				minor = settled * 0.38;
				street = settled * 0.64;
				lane = settled;
			}

			internal void Fall(double amount, double age)
			{
				trunk += amount * Math.Max(0, 1 - age / 120);
				main += amount * Math.Max(0, 1 - age / 210);
				minor += amount * Math.Max(0, 1 - age / 360);
				street += amount * Math.Max(0, 1 - age / 540);
				lane += amount * Math.Max(0, 1 - age / 900);
			}

			internal double At(RoadKind kind) => Math.Min(1, kind switch {
				RoadKind.Trunk => trunk, RoadKind.Primary => main, RoadKind.Secondary => minor,
				RoadKind.Street => street, _ => lane });
		}

		/// <summary>Integrate snowfall since the race began on fixed 45-second intervals. A late join or a clock skip costs at most 21 samples.</summary>
		internal RoadSnow CoverAt(double x, double z, double t, double height) =>
			TileSnowSamples.Integrate(this, x, z, t, height);

		/// <summary>Full-interval rainfall at one tile centre, owned by the tile and used by one sampling worker at a time.</summary>
		internal sealed class TileSnowSamples
		{
			private const int Step = 45;
			private const int Window = 900;
			private readonly double x, z, height;
			private Storms race;
			private double[] rain;
			private long firstBin, endBin;

			internal TileSnowSamples(double x, double z, double height)
			{
				this.x = x;
				this.z = z;
				this.height = height;
			}

			internal RoadSnow CoverAt(Storms storms, double t) => Integrate(storms, x, z, t, height, this);

			internal static RoadSnow Integrate(Storms storms, double x, double z, double t, double height, TileSnowSamples cache = null)
			{
				long previousFirst = 0, previousEnd = 0;
				if (cache != null)
				{
					if (cache.race == storms)
					{
						previousFirst = cache.firstBin;
						previousEnd = cache.endBin;
					}
					cache.race = storms;
					cache.firstBin = cache.endBin = 0;
				}

				RoadSnow result = new RoadSnow(storms.SnowCover);
				double share = storms.SnowShare(height);
				if (share <= 0 || t <= 0) return result;
				long first = long.MaxValue, end = 0;
				double start = Math.Max(0, t - Window);
				for (double bin = Math.Floor(start / Step) * Step; bin < t; bin += Step)
				{
					double lo = Math.Max(start, bin), hi = Math.Min(t, bin + Step);
					double mid = (lo + hi) * 0.5;
					double amount;
					if (cache != null && lo == bin && hi == bin + Step)
					{
						long index = (long)(bin / Step);
						cache.rain ??= new double[Window / Step];
						int slot = (int)(index % cache.rain.Length);
						if (index < previousFirst || index >= previousEnd)
							storms.At(x, z, mid, height, out cache.rain[slot], out _);
						amount = cache.rain[slot];
						first = Math.Min(first, index);
						end = index + 1;
					}
					else storms.At(x, z, mid, height, out amount, out _);
					result.Fall(amount * share * (hi - lo) / 95, t - mid);
				}
				// Only full bins in this window are valid. They have distinct ring slots even if the clock moved backward.
				if (cache != null && end != 0)
				{
					cache.firstBin = first;
					cache.endBin = end;
				}
				return result;
			}
		}

		/// <summary>The wind's direction at the start (radians, 0 = towards +x, east) and speed (units a second).</summary>
		internal readonly double WindAngle;
		internal readonly double WindSpeed;

		private readonly double windPhase;

		internal Storms(int roomSeed, RaceSeason season)
		{
			salt = Noise.Mix((ulong)(uint)roomSeed ^ 0x5707_3A1D_0E7AUL);
			Rng rng = new Rng(salt);
			Raininess = 0.1 + 0.9 * rng.Next();
			snowDraw = rng.Next();
			this.season = season;
			Rng cover = new Rng(Noise.Mix(salt ^ 0x5A0C0UL));
			coverDraw = cover.Next();
			depthDraw = cover.Next();
			WindAngle = rng.Range(0.0, 2.0 * DetMath.Pi);
			WindSpeed = rng.Range(4.0, 11.0);
			windPhase = rng.Range(0.0, 2.0 * DetMath.Pi);
		}

		/// <summary>One rain cell, worked out from its slot and number.</summary>
		private struct Cell
		{
			internal double X0, Z0, Vx, Vz, Born, Life, Radius, Strength;
			internal ulong Salt;

			internal double X(double t)
			{
				return X0 + Vx * (t - Born);
			}

			internal double Z(double t)
			{
				return Z0 + Vz * (t - Born);
			}

			/// <summary>0 before birth and after death, rising over the first quarter of its life and dying away over the last third.</summary>
			internal double Envelope(double t)
			{
				double a = (t - Born) / Life;
				if (a <= 0.0 || a >= 1.0)
				{
					return 0.0;
				}
				return Noise.Step(0.0, 0.25, a) * (1.0 - Noise.Step(0.65, 1.0, a));
			}
		}

		/// <summary>A value from 0 to 1 for slot <paramref name="k"/>, cell <paramref name="i"/>, property <paramref name="j"/>.</summary>
		private double U(long k, int i, int j)
		{
			unchecked
			{
				ulong h = Noise.Mix(salt ^ Noise.Mix((ulong)k * 0x9E3779B97F4A7C15UL ^ Noise.Mix((ulong)(i * 64 + j))));
				return (double)(h >> 11) * (1.0 / 9007199254740992.0);
			}
		}

		/// <summary>How many cells slot <paramref name="k"/> gives birth to.</summary>
		private int Count(long k)
		{
			return (int)(Raininess * (MaxPerSlot + 1) * U(k, 255, 0));
		}

		private Cell Make(long k, int i)
		{
			Cell c = new Cell();
			c.Born = (k + U(k, i, 0)) * Slot;
			c.Life = 1200.0 + 2400.0 * U(k, i, 1);
			c.Radius = 1400.0 + 3000.0 * U(k, i, 2);
			c.Strength = 0.35 + 0.65 * U(k, i, 3);
			// The wind at the cell's birth: it swings slowly either side of the day's direction over a couple of hours.
			double angle = WindAngle + 0.6 * DetMath.Sin(c.Born / 5400.0 + windPhase);
			double speed = WindSpeed * (0.8 + 0.4 * U(k, i, 4));
			c.Vx = speed * DetMath.Cos(angle) + (U(k, i, 5) - 0.5) * 3.0;
			c.Vz = speed * DetMath.Sin(angle) + (U(k, i, 6) - 0.5) * 3.0;
			// Placed so that at the middle of its life it is anywhere over the world or a little beyond, then wound back to its birth.
			double mx = (U(k, i, 7) * 2.0 - 1.0) * WorldGen.Half * 1.2;
			double mz = (U(k, i, 8) * 2.0 - 1.0) * WorldGen.Half * 1.2;
			c.X0 = mx - c.Vx * c.Life * 0.5;
			c.Z0 = mz - c.Vz * c.Life * 0.5;
			c.Salt = Noise.Mix(salt + (ulong)(k * MaxPerSlot + i) * 0x632BE59BD9B4E019UL);
			return c;
		}

		private sealed class CachedSlot
		{
			internal readonly long Number;
			internal readonly Cell[] Cells;

			internal CachedSlot(long number, Cell[] cells)
			{
				Number = number;
				Cells = cells;
			}
		}

		// Keep the common weather and road history slots hot. Skips and worker samples can revisit any slot.
		private readonly CachedSlot[] cells = new CachedSlot[32];

		private Cell[] MakeSlot(long slot)
		{
			int count = Count(slot);
			if (count == 0) return Array.Empty<Cell>();
			Cell[] result = new Cell[count];
			for (int i = 0; i < count; i++) result[i] = Make(slot, i);
			return result;
		}

		private Cell[] Cells(long slot)
		{
			int index = (int)(slot & (cells.Length - 1));
			CachedSlot cached = Volatile.Read(ref cells[index]);
			if (cached != null && cached.Number == slot) return cached.Cells;
			Cell[] made = MakeSlot(slot);
			Volatile.Write(ref cells[index], new CachedSlot(slot, made));
			return made;
		}

		/// <summary>
		/// The weather at world (x, z) at race time <paramref name="t"/> seconds, for ground <paramref name="height"/> above sea level:
		/// <paramref name="rain"/> how hard it is raining or snowing (0 dry, 1 a downpour) and <paramref name="cloud"/> how overcast it is
		/// (0 clear, 1 a black sky).
		/// </summary>
		internal void At(double x, double z, double t, double height, out double rain, out double cloud)
		{
			double dry = 1.0, clear = 1.0;
			double lift = 1.0 + 0.35 * Noise.Step(150.0, 450.0, height);
			long first = (long)Math.Floor((t - MaxLife) / Slot);
			long last = (long)Math.Floor(t / Slot);
			for (long k = first; k <= last; k++)
			{
				foreach (Cell c in Cells(k))
				{
					double env = c.Envelope(t);
					if (env <= 0.0)
					{
						continue;
					}
					double dx = x - c.X(t), dz = z - c.Z(t);
					double d = Math.Sqrt(dx * dx + dz * dz) / c.Radius;
					if (d >= 1.8)
					{
						continue;
					}
					double over = c.Strength * env * (1.0 - Noise.Step(0.6, 1.8, d));
					clear *= 1.0 - Math.Min(1.0, over * 1.2);
					if (d < 1.0)
					{
						// Ragged: noise carried along with the cell, so the rain's edge is not a circle and has gaps. Sampled off the lattice at the
						// middle, where a corner's value would otherwise make a hole or a ring.
						double ragged = 0.7 + 0.3 * Noise.Value(c.Salt, dx + c.Radius * 0.37, dz - c.Radius * 0.21, c.Radius * 0.45);
						double r = c.Strength * env * (1.0 - Noise.Step(0.3, 1.0, d)) * ragged * lift;
						dry *= 1.0 - Noise.Step(0.1, 0.85, r);
					}
				}
			}
			rain = 1.0 - dry;
			cloud = Math.Max(1.0 - clear, rain);
		}

		/// <summary>
		/// Fills <paramref name="field"/> with the weather at time <paramref name="t"/> over all its samples, as <see cref="At"/> gives it
		/// for ground at sea level (a sky seen from afar needs no high ground's extra rain). Cell by cell, each over the samples it reaches,
		/// so a whole field of 4096 samples costs about as much as a few dozen calls to <see cref="At"/>. Display only (the painted sky).
		/// </summary>
		internal void Fill(StormField field, double t)
		{
			int n = field.N;
			double[] dry = new double[n * n], clear = new double[n * n];
			for (int k = 0; k < dry.Length; k++)
			{
				dry[k] = 1.0;
				clear[k] = 1.0;
			}
			long first = (long)Math.Floor((t - MaxLife) / Slot);
			long last = (long)Math.Floor(t / Slot);
			for (long s = first; s <= last; s++)
			{
				foreach (Cell c in Cells(s))
				{
					double env = c.Envelope(t);
					if (env <= 0.0)
					{
						continue;
					}
					double cx = c.X(t), cz = c.Z(t), reach = c.Radius * 1.8;
					int i0 = Math.Max(0, (int)Math.Ceiling((cx - reach - field.X0) / field.Spacing));
					int i1 = Math.Min(n - 1, (int)Math.Floor((cx + reach - field.X0) / field.Spacing));
					int j0 = Math.Max(0, (int)Math.Ceiling((cz - reach - field.Z0) / field.Spacing));
					int j1 = Math.Min(n - 1, (int)Math.Floor((cz + reach - field.Z0) / field.Spacing));
					for (int j = j0; j <= j1; j++)
					{
						for (int q = i0; q <= i1; q++)
						{
							double dx = field.X0 + q * field.Spacing - cx, dz = field.Z0 + j * field.Spacing - cz;
							double d = Math.Sqrt(dx * dx + dz * dz) / c.Radius;
							if (d >= 1.8)
							{
								continue;
							}
							int k = j * n + q;
							double over = c.Strength * env * (1.0 - Noise.Step(0.6, 1.8, d));
							clear[k] *= 1.0 - Math.Min(1.0, over * 1.2);
							if (d < 1.0)
							{
								double ragged = 0.7 + 0.3 * Noise.Value(c.Salt, dx + c.Radius * 0.37, dz - c.Radius * 0.21, c.Radius * 0.45);
								double r = c.Strength * env * (1.0 - Noise.Step(0.3, 1.0, d)) * ragged;
								dry[k] *= 1.0 - Noise.Step(0.1, 0.85, r);
							}
						}
					}
				}
			}
			for (int k = 0; k < dry.Length; k++)
			{
				double rain = 1.0 - dry[k];
				field.Rain[k] = (float)rain;
				field.Cloud[k] = (float)Math.Max(1.0 - clear[k], rain);
			}
			field.Measure();
		}

		/// <summary>How wet the ground at (x, z) is at time <paramref name="t"/>, 0 to 1: the rain there over the last <see cref="DrySeconds"/>, the older the less.</summary>
		internal double Wetness(double x, double z, double t, double height)
		{
			double wet = 0.0;
			for (double back = 0.0; back < DrySeconds; back += WetStep)
			{
				At(x, z, t - back, height, out double rain, out double _);
				wet = Math.Max(wet, Math.Min(1.0, rain * 2.0) * (1.0 - back / DrySeconds));
			}
			return wet;
		}

		/// <summary>How much of what falls at <paramref name="height"/> above sea level is snow, 0 to 1 (sleet in between).</summary>
		internal double SnowShare(double height)
		{
			return Noise.Step(SnowLine - 50.0, SnowLine + 50.0, height);
		}

		/// <summary>
		/// The nearest live cell to world (x, z) at time <paramref name="t"/> (by distance to its rain's edge), for the debug overlay:
		/// false if there is none. <paramref name="edge"/> is negative inside it.
		/// </summary>
		internal bool Nearest(double x, double z, double t, out double dx, out double dz, out double edge, out double strength)
		{
			dx = dz = 0.0;
			edge = double.MaxValue;
			strength = 0.0;
			long first = (long)Math.Floor((t - MaxLife) / Slot);
			long last = (long)Math.Floor(t / Slot);
			for (long k = first; k <= last; k++)
			{
				foreach (Cell c in Cells(k))
				{
					double env = c.Envelope(t);
					if (env < 0.2)
					{
						continue;
					}
					double cx = c.X(t) - x, cz = c.Z(t) - z;
					double e = Math.Sqrt(cx * cx + cz * cz) - c.Radius;
					if (e < edge)
					{
						edge = e;
						dx = cx;
						dz = cz;
						strength = c.Strength * env;
					}
				}
			}
			return edge < double.MaxValue;
		}
	}
}
