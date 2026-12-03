using System;
using System.Diagnostics;
using System.IO;
using HalfGripOpenWorld;

// Checks the storms (Storms.cs) without the game and draws them.
//   dotnet run -c Release --project tools/stormview -- [out.ppm] [room seed] [minutes apart]
// Prints, over 20 room seeds and two hours of race, how much of the land is under rain and under cloud, how often a spot is wet,
// whether the same seed gives the same weather twice, and what a sample costs; then draws the world at six times for the seed given
// (land shaded by height, cloud darkening it, rain blue, snow white) side by side. Also checks the storm field the painted sky reads
// (Storms.Fill) against Storms.At at its samples, and what a field costs. Exits 1 if a check fails.
internal static class Program
{
	private static bool CheckSnow()
	{
		for (int seed = 0; seed < 500; seed++)
		{
			for (int day = 1; day <= 31; day++)
			{
				var st = new Storms(seed,new RaceSeason(seed,SeasonMode.Auto,new DateTime(2026,12,day)));
				if (st.SnowShare(0) != 1 || st.SnowCover < 0.78 || st.CoverAt(0,0,0,0).At(RoadKind.Trunk) >= st.CoverAt(0,0,0,0).At(RoadKind.Lane)) return false;
			}
		}
		var shortFall = new Storms.RoadSnow(0);
		var longFall = new Storms.RoadSnow(0);
		shortFall.Fall(0.1,0);
		for (int age = 0; age <= 600; age += 45) longFall.Fall(0.1,age);
		if (longFall.At(RoadKind.Lane) <= shortFall.At(RoadKind.Lane) ||
			longFall.At(RoadKind.Trunk) >= longFall.At(RoadKind.Street)) return false;
		var cleared = new Storms.RoadSnow(0);
		cleared.Fall(1,950);
		if (cleared.At(RoadKind.Lane) != 0) return false;
		Console.WriteLine("All December dates snowy at sea level, duration of snowfall and road clearing pass");
		return true;
	}

	private static bool CheckSeason()
	{
		foreach ((DateTime date, bool dressed) in new[] {
			(new DateTime(2026, 11, 30), false), (new DateTime(2026, 12, 1), true),
			(new DateTime(2026, 12, 31), true), (new DateTime(2027, 1, 1), true),
			(new DateTime(2027, 1, 6), true), (new DateTime(2027, 1, 7), false) })
		{
			RaceSeason host = new RaceSeason(117, SeasonMode.Auto, date);
			foreach (SeasonMode mode in Enum.GetValues(typeof(SeasonMode)))
			{
				RaceSeason guest = new RaceSeason(117, mode, null);
				bool expected = mode == SeasonMode.ForceDecorations || (mode != SeasonMode.Off && dressed);
				if (host.Decorations != dressed || !host.Matches(guest.Packet()) ||
					guest.Accept(new RaceSeason(116, mode, date).Packet()) || !guest.Accept(host.Packet()) ||
					guest.Date != date || guest.Decorations != expected || guest.Accept(host.Packet()))
				{
					Console.WriteLine($"FAIL: season on {date:yyyy-MM-dd} with {mode}");
					return false;
				}
			}
		}
		for (int seed = 0; seed < 128; seed++)
		{
			RaceSeason guest = new RaceSeason(seed, SeasonMode.Auto, null);
			Storms storms = new Storms(seed, guest);
			if (storms.SnowShare(800) != 0) return false;
			foreach (int month in new[] { 7, 1 })
			{
				var season = new RaceSeason(seed, SeasonMode.Auto, new DateTime(2026, month, 1));
				var local = new Storms(seed, season);
				if (month == 7 && (local.SnowShare(1000) != 0 || season.WinterCoat)) return false;
				if (month == 1 && (!season.WinterCoat || local.SnowShare(300) != 1 ||
					!guest.Accept(season.Packet()) || local.SnowLine != storms.SnowLine)) return false;
				var forced = new Storms(seed, new RaceSeason(seed, SeasonMode.ForceWinter, season.Date));
				var off = new Storms(seed, new RaceSeason(seed, SeasonMode.Off, season.Date));
				if (forced.SnowCover < 0.78 || forced.SnowShare(0) != 1 || forced.SnowShare(300) != 1 || off.SnowShare(1000) != 0) return false;
			}
		}
		Console.WriteLine("Season dates, local overrides, seasonal snowfall and race-date packets pass");
		return true;
	}

	private static bool CheckTileSnowSamples()
	{
		// Exact and clipped bins, rolling past the whole cache, a forward skip, and a rewind.
		double[] times = { 0, 12.5, Math.BitDecrement(45), 45, Math.BitIncrement(45), 899.75, 900, 900.25, 904.5, 945, 990.5,
			1350, 1800.25, 1810, 100000.5, 100010, 945.25, 900, 0, 1810 };
		RoadKind[] roads = { RoadKind.Trunk, RoadKind.Primary, RoadKind.Secondary, RoadKind.Street, RoadKind.Lane };
		bool sawAccumulation = false;
		foreach (int seed in new[] { 7919, 12345, 39595 })
		{
			var date = new DateTime(2026, 1, 4);
			var host = new Storms(seed, new RaceSeason(seed, SeasonMode.Auto, date));
			var guestSeason = new RaceSeason(seed, SeasonMode.Auto, null);
			var guest = new Storms(seed, guestSeason);
			foreach ((double x, double z, double height) in new[] {
				(-8000.0, 4000.0, 500.0), (125.0, -125.0, host.SnowLine), (5000.0, 7000.0, 0.0) })
			{
				var cache = new Storms.TileSnowSamples(x, z, height);
				double settled = host.CoverAt(x, z, 0, height).At(RoadKind.Trunk);
				foreach (double time in times)
				{
					Storms.RoadSnow expected = host.CoverAt(x, z, time, height);
					Storms.RoadSnow actual = cache.CoverAt(host, time);
					if (!SameCover(expected, actual))
					{
						Console.WriteLine($"FAIL: cached snow for seed {seed}, time {time} and tile ({x}, {z})");
						return false;
					}
					sawAccumulation |= actual.At(RoadKind.Trunk) > settled;
				}
				// A cache reused with another Storms instance must also discard the previous race's rainfall.
				var otherRace = DecemberStorms(seed + 1);
				if (!SameCover(cache.CoverAt(otherRace, 1810), otherRace.CoverAt(x, z, 1810, height))) return false;
			}

			var joined = new Storms.TileSnowSamples(125, -125, host.SnowLine);
			if (!SameCover(joined.CoverAt(guest, 1800.25), guest.CoverAt(125, -125, 1800.25, host.SnowLine)) ||
				!guestSeason.Accept(new RaceSeason(seed, SeasonMode.Auto, date).Packet()) ||
				!SameCover(joined.CoverAt(guest, 1800.25), host.CoverAt(125, -125, 1800.25, host.SnowLine))) return false;
		}
		if (!sawAccumulation) return false;
		Console.WriteLine("Cached tile snow matches direct cover through clipped intervals, clock jumps, race changes and late joins");
		return true;

		bool SameCover(Storms.RoadSnow a, Storms.RoadSnow b)
		{
			foreach (RoadKind road in roads)
				if (BitConverter.DoubleToInt64Bits(a.At(road)) != BitConverter.DoubleToInt64Bits(b.At(road))) return false;
			return true;
		}
	}

	private static bool CheckStormSlotCache()
	{
		const int seed = 12345;
		var shared = DecemberStorms(seed);
		// Alternate distant clock times on several workers, then check a rewind against fresh weather.
		var times = new[] { -50.0, 450.0, 450.0 + 32 * Storms.Slot, 450.0 + 64 * Storms.Slot };
		var expected = Array.ConvertAll(times, t => WeatherAt(DecemberStorms(seed), t));
		System.Threading.Tasks.Parallel.For(0, 4, worker =>
		{
			for (int i = 0; i < 200; i++)
			{
				int index = (i + worker) % times.Length;
				if (WeatherAt(shared, times[index]) != expected[index])
					throw new InvalidOperationException($"Storm slot cache changed the weather at {times[index]} seconds");
			}
		});
		Console.WriteLine("Storm slots reproduce weather through simultaneous reads, eviction and rewind");
		return true;

		static (double rain, double cloud) WeatherAt(Storms storms, double time)
		{
			storms.At(5000, 7000, time, 200, out double rain, out double cloud);
			return (rain, cloud);
		}
	}

	/// <summary>The six weather frames and timing checks use a reproducible winter race.</summary>
	private static Storms DecemberStorms(int seed)
	{
		return new Storms(seed, new RaceSeason(seed, SeasonMode.Auto, new DateTime(2026, 12, 1)));
	}

	private static int Main(string[] args)
	{
		string output = args.Length > 0 ? args[0] : "storms.ppm";
		int seed = args.Length > 1 ? int.Parse(args[1]) : 12345;
		double apart = (args.Length > 2 ? double.Parse(args[2]) : 10.0) * 60.0;
		bool ok = CheckSeason() && CheckSnow() && CheckTileSnowSamples() && CheckStormSlotCache();

		Console.WriteLine("seed   rainy  wet day  snow line  wind      raining: mean  min  max   overcast  wet");
		double all = 0.0;
		int dryRaces = 0;
		for (int s = 1; s <= 20; s++)
		{
			Storms storms = DecemberStorms(s * 7919);
			double sum = 0.0, min = 1.0, max = 0.0, over = 0.0, wet = 0.0;
			int frames = 0;
			for (double t = 0.0; t <= 7200.0; t += 600.0)
			{
				int land = 0, raining = 0, cloudy = 0, wetSpots = 0;
				for (int j = 0; j < 24; j++)
				{
					for (int i = 0; i < 24; i++)
					{
						double x = -WorldGen.Half + (i + 0.5) * WorldGen.Half * 2.0 / 24.0;
						double z = -WorldGen.Half + (j + 0.5) * WorldGen.Half * 2.0 / 24.0;
						double h = WorldGen.Natural(x, z);
						if (h < 0.0)
						{
							continue;
						}
						land++;
						storms.At(x, z, t, h, out double rain, out double cloud);
						raining += rain > 0.05 ? 1 : 0;
						cloudy += cloud > 0.3 ? 1 : 0;
						if (i % 4 == 0 && j % 4 == 0)
						{
							wetSpots += storms.Wetness(x, z, t, h) > 0.2 ? 16 : 0;
						}
					}
				}
				double share = raining / (double)land;
				sum += share;
				min = Math.Min(min, share);
				max = Math.Max(max, share);
				over += cloudy / (double)land;
				wet += wetSpots / (double)land;
				frames++;
			}
			all += sum / frames;
			dryRaces += max < 0.02 ? 1 : 0;
			string wind = (storms.WindSpeed.ToString("0.0") + " u/s").PadRight(10);
			Console.WriteLine((s * 7919).ToString().PadRight(7) + storms.Raininess.ToString("0.00").PadRight(7) + "         " + storms.SnowLine.ToString("0").PadRight(11) + wind
				+ "       " + Pct(sum / frames) + " " + Pct(min) + " " + Pct(max) + "   " + Pct(over / frames) + "     " + Pct(wet / frames));
		}
		Console.WriteLine("mean share of the land under rain over all seeds: " + Pct(all / 20.0) + "; races with no rain anywhere: " + dryRaces);
		if (all / 20.0 < 0.03 || all / 20.0 > 0.4)
		{
			Console.WriteLine("FAIL: the rain covers too little or too much of the world");
			ok = false;
		}

		// The same seed, position and time give the same weather (every player in a room has to agree).
		Storms a = DecemberStorms(seed), b = DecemberStorms(seed);
		for (int n = 0; n < 2000; n++)
		{
			double x = (n * 7919 % 32000) - 16000.0, z = (n * 104729 % 32000) - 16000.0, t = n * 3.7;
			a.At(x, z, t, 100.0, out double r1, out double c1);
			b.At(x, z, t, 100.0, out double r2, out double c2);
			if (r1 != r2 || c1 != c2)
			{
				Console.WriteLine("FAIL: the same seed gave different weather at " + x + ", " + z + ", " + t);
				ok = false;
				break;
			}
		}

		// The cost: the car's weather is sampled every frame, its wetness every second.
		Stopwatch watch = Stopwatch.StartNew();
		double junk = 0.0;
		for (int n = 0; n < 10000; n++)
		{
			a.At(n * 3.1 - 15000.0, n * 1.7 - 8000.0, 1000.0 + n * 0.5, 120.0, out double r, out double _);
			junk += r;
		}
		double perSample = watch.Elapsed.TotalMilliseconds / 10000.0;
		watch.Restart();
		for (int n = 0; n < 200; n++)
		{
			junk += a.Wetness(n * 31.0 - 3000.0, n * 17.0, 1000.0 + n * 5.0, 120.0);
		}
		double perWet = watch.Elapsed.TotalMilliseconds / 200.0;
		Console.WriteLine("a sample costs " + (perSample * 1000.0).ToString("0.0") + " us, a wetness " + perWet.ToString("0.00") + " ms" + (junk < -1.0 ? "" : ""));
		if (perSample > 0.05 || perWet > 2.0)
		{
			Console.WriteLine("FAIL: too slow for every frame");
			ok = false;
		}

		// The painted sky's storm field: the same weather as At at every sample (for ground at sea level), and its cost on a worker.
		{
			Storms st = DecemberStorms(seed);
			double worst = 0.0, fillMs = 0.0;
			int fields = 0;
			for (double t = 600.0; t <= 7200.0; t += 1300.0)
			{
				StormField f = new StormField(64, 800.0, (t * 3.0) % 16000.0 - 8000.0, -(t * 2.0) % 12000.0 + 4000.0);
				Stopwatch fw = Stopwatch.StartNew();
				st.Fill(f, t);
				fillMs += fw.Elapsed.TotalMilliseconds;
				fields++;
				for (int j = 0; j < f.N; j += 3)
				{
					for (int i = 0; i < f.N; i += 3)
					{
						st.At(f.X0 + i * f.Spacing, f.Z0 + j * f.Spacing, t, 0.0, out double rain, out double cloud);
						worst = Math.Max(worst, Math.Max(Math.Abs(rain - f.Rain[j * f.N + i]), Math.Abs(cloud - f.Cloud[j * f.N + i])));
					}
				}
			}
			bool same = worst < 1e-5;
			Console.WriteLine("storm field (64 a side, 800 apart): off At by at most " + worst.ToString("0.000000") + (same ? "  ok" : "  FAIL") + "; a field costs " + (fillMs / fields).ToString("0.0") + " ms");
			ok &= same;
		}

		Draw(output, DecemberStorms(seed), apart);
		Console.WriteLine("wrote " + output + " (room seed " + seed + ", six times " + (apart / 60.0).ToString("0") + " minutes apart from the start)");
		return ok ? 0 : 1;
	}

	private static string Pct(double v)
	{
		return ((v * 100.0).ToString("0") + "%").PadLeft(4);
	}

	private static void Draw(string path, Storms storms, double apart)
	{
		const int size = 256, frames = 6, gap = 4;
		int width = size * frames + gap * (frames - 1);
		byte[] pixels = new byte[width * size * 3];
		for (int f = 0; f < frames; f++)
		{
			double t = f * apart;
			for (int py = 0; py < size; py++)
			{
				for (int px = 0; px < size; px++)
				{
					double x = -WorldGen.Half + (px + 0.5) * WorldGen.Half * 2.0 / size;
					double z = WorldGen.Half - (py + 0.5) * WorldGen.Half * 2.0 / size;
					double h = WorldGen.Natural(x, z);
					storms.At(x, z, t, h, out double rain, out double cloud);
					double r, g, b;
					if (h < 0.0)
					{
						r = 0.20; g = 0.32; b = 0.50;
					}
					else
					{
						double k = 0.35 + 0.5 * Math.Min(1.0, h / 700.0);
						r = k * 0.75; g = k * 0.85; b = k * 0.6;
					}
					double dark = 1.0 - 0.55 * cloud;
					r *= dark; g *= dark; b *= dark;
					double snow = h >= 0.0 ? storms.SnowShare(h) : 0.0;
					double cr = 0.25 + 0.75 * snow, cg = 0.45 + 0.55 * snow, cb = 1.0;
					r += (cr - r) * rain * 0.8;
					g += (cg - g) * rain * 0.8;
					b += (cb - b) * rain * 0.8;
					int o = (py * width + f * (size + gap) + px) * 3;
					pixels[o] = (byte)(Math.Min(1.0, r) * 255.0);
					pixels[o + 1] = (byte)(Math.Min(1.0, g) * 255.0);
					pixels[o + 2] = (byte)(Math.Min(1.0, b) * 255.0);
				}
			}
		}
		using FileStream file = File.Create(path);
		byte[] header = System.Text.Encoding.ASCII.GetBytes("P6\n" + width + " " + size + "\n255\n");
		file.Write(header, 0, header.Length);
		file.Write(pixels, 0, pixels.Length);
	}
}
