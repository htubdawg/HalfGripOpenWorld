using System;
using System.Collections.Generic;

namespace HalfGripOpenWorld
{
	/// <summary>A fixed route over the generated homes. Keeps the planning off Unity's thread and samples flight by race time.</summary>
	internal sealed class SantaRoute
	{
		internal const double NightStart = 1860.0, Duration = 1080.0;
		private const double HomeReach = 75.0 * 3.3, SampleStep = 20.0, Approach = 12.0;
		private const int AttitudesPerSecond = 10, AttitudeWindow = 15;

		internal readonly struct Point
		{
			internal readonly double X, Z;
			internal Point(double x, double z) { X = x; Z = z; }
			public static Point operator +(Point a, Point b) => new Point(a.X + b.X, a.Z + b.Z);
			public static Point operator -(Point a, Point b) => new Point(a.X - b.X, a.Z - b.Z);
			public static Point operator *(Point p, double n) => new Point(p.X * n, p.Z * n);
			internal double Sq => X * X + Z * Z;
			internal double Length => Math.Sqrt(Sq);
		}

		private readonly Point[] path;
		private readonly double[] times, heights, speeds;
		private readonly double[] headings, pitches;
		internal readonly double Length, FarthestHome;
		internal readonly int Homes;

		internal static double FlightTime(double startHour, double raceTime, double daySeconds)
		{
			double time = startHour * daySeconds / 24.0 + raceTime - NightStart;
			return time - Math.Floor(time / daySeconds) * daySeconds;
		}

		internal SantaRoute()
		{
			Point shoopz = new Point(Network.SpawnX, Network.SpawnZ);
			if (Town.Shoopz != null)
			{
				Town.World(Town.Shoopz, 0, Town.ShoopzCanopyV + Town.ShoopzCanopyD + 8.0, out double x, out double z);
				shoopz = new Point(x, z);
			}
			List<Point> homes = HomeSites();
			Homes = homes.Count;
			List<Point> stops = OrderStops(homes, shoopz);
			path = RoundCorners(stops);
			foreach (Point home in homes)
			{
				FarthestHome = Math.Max(FarthestHome, DistanceToPath(home, path));
			}
			if (FarthestHome > HomeReach)
			{
				throw new InvalidOperationException("Santa route misses a home by " + (FarthestHome / 3.3).ToString("0.0") + " m");
			}

			int count = path.Length;
			times = new double[count];
			heights = new double[count];
			speeds = new double[count];
			double[] distances = new double[count], speedSquared = new double[count];
			for (int i = 0; i < count - 1; i++)
			{
				Point p = path[i];
				Point incoming = p - path[(i + count - 2) % (count - 1)], outgoing = path[i + 1] - p;
				Point span = incoming + outgoing;
				Point side = span.Length > 0.001 ? new Point(-span.Z, span.X) * (32.0 / span.Length) : new Point(32.0, 0.0);
				double town = 0, village = 0, tower = 0;
				foreach (Places.Place place in Places.All)
				{
					if (place.Kind == PlaceKind.Hamlet) continue;
					double radius = (p - new Point(place.X, place.Z)).Length / place.Radius;
					double influence = 1.0 - Smooth((radius - 0.9) / 0.5);
					if (place.Kind == PlaceKind.Town) town = Math.Max(town, influence);
					else village = Math.Max(village, influence);
					if (place == Places.All[0])
					{
						tower = 1.0 - Smooth((radius - Plots.TowerReach - 0.06) / 0.13);
					}
				}
				double settled = Math.Max(town, village);
				double pumpPass = 1.0 - Smooth(((p - shoopz).Length - 180.0) / 600.0);
				double clearance = Math.Max(148.0 - 63.0 * settled - 50.0 * pumpPass * (1.0 - settled), 175.0 * tower);
				double floor = Math.Max(Ground(p), Math.Max(Ground(p + side), Ground(p - side)));
				heights[i] = floor + clearance;
				double speed = (3.15 - 2.15 * settled) * (1.0 - 0.72 * pumpPass);
				// The local circumcircle estimates turn radius. Slow ahead of sharp corners so the team can bank into them.
				double cross = Math.Abs(incoming.X * outgoing.Z - incoming.Z * outgoing.X);
				double turnRadius = incoming.Length * outgoing.Length * span.Length / (2.0 * Math.Max(1e-8, cross));
				speedSquared[i] = Math.Min(speed * speed, Math.Max(0.075, turnRadius / 18.0));
				distances[i + 1] = distances[i] + outgoing.Length;
			}

			// Raise the profile ahead of ridges and tall roofs, and ease back down on the other side.
			int loop = count - 1;
			for (int i = 1; i <= 2 * loop; i++)
			{
				int a = (i - 1) % loop, b = i % loop;
				double step = distances[a + 1] - distances[a];
				heights[b] = Math.Max(heights[b], heights[a] - 0.19 * step);
				speedSquared[b] = Math.Min(speedSquared[b], speedSquared[a] + 0.018 * step);
			}
			for (int i = 2 * loop - 1; i >= 0; i--)
			{
				int a = i % loop, b = (i + 1) % loop;
				double step = distances[a + 1] - distances[a];
				heights[a] = Math.Max(heights[a], heights[b] - 0.19 * step);
				speedSquared[a] = Math.Min(speedSquared[a], speedSquared[b] + 0.018 * step);
			}
			heights[loop] = heights[0];
			speedSquared[loop] = speedSquared[0];
			speeds[0] = Math.Sqrt(speedSquared[0]);
			for (int i = 1; i < count; i++)
			{
				speeds[i] = Math.Sqrt(speedSquared[i]);
				times[i] = times[i - 1] + (distances[i] - distances[i - 1]) * 2.0 / (speeds[i - 1] + speeds[i]);
			}
			Length = distances[loop];
			double scale = Duration / times[loop];
			for (int i = 1; i < loop; i++) times[i] *= scale;
			times[loop] = Duration;
			headings = new double[(int)Duration * AttitudesPerSecond + 1];
			pitches = new double[headings.Length];
			BuildAttitudes();
		}

		internal void At(double flightTime, out Point point, out double height)
		{
			double time = flightTime - Approach;
			time -= Math.Floor(time / Duration) * Duration;
			int found = Array.BinarySearch(times, time);
			int i = found >= 0 ? Math.Min(found, times.Length - 2) : ~found - 1;
			double u = (time - times[i]) / (times[i + 1] - times[i]);
			double speedChange = speeds[i + 1] - speeds[i];
			double f = u * (speeds[i] + 0.5 * u * speedChange) / (speeds[i] + 0.5 * speedChange);
			point = path[i] + (path[i + 1] - path[i]) * f;
			height = heights[i] + (heights[i + 1] - heights[i]) * f;
		}

		/// <summary>Filter unwrapped angles across corners so a near reversal still banks through a continuous turn.</summary>
		private void BuildAttitudes()
		{
			int n = headings.Length - 1;
			double[] yaw = new double[n], pitch = new double[n];
			for (int i = 0; i < n; i++)
			{
				double t = i / (double)AttitudesPerSecond;
				At(t - 0.04, out Point back, out double low);
				At(t + 0.04, out Point ahead, out double high);
				Point span = ahead - back;
				double angle = DetMath.Atan2(span.X, span.Z);
				yaw[i] = i == 0 ? angle : yaw[i - 1] + WrapAngle(angle - yaw[i - 1]);
				pitch[i] = DetMath.Atan2(high - low, span.Length);
			}
			double turn = yaw[n - 1] + WrapAngle(yaw[0] - yaw[n - 1]) - yaw[0];
			double total = (AttitudeWindow + 1) * (AttitudeWindow + 1);
			for (int i = 0; i < n; i++)
			{
				for (int k = -AttitudeWindow; k <= AttitudeWindow; k++)
				{
					int index = i + k;
					double angle = index < 0 ? yaw[index + n] - turn : index >= n ? yaw[index - n] + turn : yaw[index];
					double weight = (AttitudeWindow + 1 - Math.Abs(k)) / total;
					headings[i] += angle * weight;
					pitches[i] += pitch[(index + n) % n] * weight;
				}
			}
			headings[n] = headings[0] + turn;
			pitches[n] = pitches[0];
		}

		internal void Attitude(double flightTime, out double yaw, out double climb, out double turnRate)
		{
			double sample = (flightTime - Math.Floor(flightTime / Duration) * Duration) * AttitudesPerSecond;
			int i = Math.Min((int)sample, headings.Length - 2);
			double f = sample - i;
			yaw = headings[i] + (headings[i + 1] - headings[i]) * f;
			climb = pitches[i] + (pitches[i + 1] - pitches[i]) * f;
			double before = i == 0 ? headings[^2] - (headings[^1] - headings[0]) : headings[i - 1];
			double a = (headings[i + 1] - before) * 0.5;
			int next = i + 2;
			double after = next == headings.Length ? headings[1] + (headings[^1] - headings[0]) : headings[next];
			double b = (after - headings[i]) * 0.5;
			turnRate = (a + (b - a) * f) * AttitudesPerSecond;
		}

		private static double WrapAngle(double angle)
		{
			double lap = 2.0 * DetMath.Pi;
			return angle - Math.Floor((angle + DetMath.Pi) / lap) * lap;
		}

		private static List<Point> HomeSites()
		{
			List<Point> homes = new List<Point>();
			List<Plots.Plot> plots = new List<Plots.Plot>();
			for (int r = 0; r < Network.Roads.Count; r++)
			{
				Network.Road road = Network.Roads[r];
				for (int i = 0; i < road.X.Length - 1; i++)
				{
					plots.Clear();
					Plots.Along(r, road, i, plots);
					foreach (Plots.Plot plot in plots)
					{
						if (plot.Towers)
						{
							Plots.Tower(plot, road, out double x, out double z, out double w, out double d, out double setback);
							AddHome(homes, r, setback, x, z, plot.Dx * plot.Side, plot.Dz * plot.Side, w, d);
						}
						else if (Plots.Fits(plot)) homes.Add(new Point(plot.Cx, plot.Cz));
					}
				}
			}
			foreach (Network.Home home in Network.Homes)
			{
				if (home.House) AddHome(homes, -1, 0, home.X, home.Z, home.DirZ, -home.DirX, Network.HomeWidth, Network.HomeDepth);
			}
			foreach (Places.Place p in Places.All)
			{
				if (p.Kind != PlaceKind.Hamlet) continue;
				double angle = Plots.FarmAngle(p, out _), x = DetMath.Cos(angle), z = DetMath.Sin(angle);
				AddHome(homes, -1, 0, p.X + x * Plots.FarmhouseOffset, p.Z + z * Plots.FarmhouseOffset,
					x, z, Plots.FarmhouseWidth, Plots.FarmhouseDepth);
			}
			foreach (Town.Lot lot in Town.Lots)
			{
				if (lot.Kind != LotKind.Market) continue;
				for (int k = 0; k < 5; k++)
				{
					Plots.Market(lot, k, out double x, out double z, out double setback);
					AddHome(homes, lot.Road, setback, x, z, lot.Dx, lot.Dz, Plots.MarketWidth, Plots.MarketDepth);
				}
			}
			return homes;
		}

		private static void AddHome(List<Point> homes, int road, double setback, double x, double z, double dx, double dz, double w, double d)
		{
			if (Plots.Fits(road, setback, x, z, dx, dz, w, d, 1.5, out _, out _)) homes.Add(new Point(x, z));
		}

		/// <summary>Visit the densest remaining cluster first, then shorten a closed tour of the cluster centres.</summary>
		private static List<Point> OrderStops(List<Point> homes, Point shoopz)
		{
			const double radius = 196.0;
			List<Point> stops = new List<Point> { shoopz };
			List<Point> left = homes.FindAll(p => (p - shoopz).Sq > radius * radius);
			List<int>[] nearby = new List<int>[left.Count];
			int[] uncovered = new int[left.Count];
			for (int i = 0; i < left.Count; i++) nearby[i] = new List<int> { i };
			for (int i = 0; i < left.Count; i++)
			{
				for (int j = i + 1; j < left.Count; j++)
				{
					if ((left[i] - left[j]).Sq > radius * radius) continue;
					nearby[i].Add(j);
					nearby[j].Add(i);
				}
			}
			for (int i = 0; i < left.Count; i++) uncovered[i] = nearby[i].Count;
			int remaining = left.Count;
			while (remaining > 0)
			{
				int best = 0;
				for (int i = 1; i < left.Count; i++)
				{
					if (uncovered[i] > uncovered[best]) best = i;
				}
				stops.Add(left[best]);
				foreach (int covered in nearby[best])
				{
					if (uncovered[covered] == 0) continue;
					uncovered[covered] = 0;
					remaining--;
					foreach (int neighbour in nearby[covered])
					{
						if (uncovered[neighbour] > 0) uncovered[neighbour]--;
					}
				}
			}
			for (int i = 1; i < stops.Count; i++)
			{
				int best = i;
				for (int j = i + 1; j < stops.Count; j++)
				{
					if ((stops[j] - stops[i - 1]).Sq < (stops[best] - stops[i - 1]).Sq) best = j;
				}
				(stops[i], stops[best]) = (stops[best], stops[i]);
			}
			bool shorter;
			do
			{
				shorter = false;
				for (int i = 1; i < stops.Count - 1; i++)
				{
					Point a = stops[i - 1], b = stops[i];
					for (int j = i + 1; j < stops.Count; j++)
					{
						Point c = stops[j], d = stops[(j + 1) % stops.Count];
						double gain = (a - b).Length + (c - d).Length - (a - c).Length - (b - d).Length;
						if (gain <= 0.01) continue;
						stops.Reverse(i, j - i + 1);
						b = c;
						shorter = true;
					}
				}
			} while (shorter);
			return stops;
		}

		private static Point[] RoundCorners(List<Point> stops)
		{
			List<Point> path = new List<Point>();
			for (int i = 0; i <= stops.Count; i++)
			{
				int k = i % stops.Count;
				Point b = stops[k], a = stops[(k + stops.Count - 1) % stops.Count] - b, c = stops[(k + 1) % stops.Count] - b;
				// The midpoint of the rounding is at most 46 units from the stop, keeping every clustered home within reach.
				double cut = Math.Min(92.0, Math.Min(a.Length, c.Length) * 0.35);
				Point begin = b + a * (cut / a.Length), end = b + c * (cut / c.Length);
				int first = i == 0 ? 6 : 0, last = i == stops.Count ? 6 : 12;
				if (path.Count > 0)
				{
					Point from = path[path.Count - 1];
					int steps = (int)Math.Ceiling((begin - from).Length / SampleStep);
					for (int j = 1; j < steps; j++) path.Add(from + (begin - from) * (j / (double)steps));
				}
				for (int j = first; j <= last; j++)
				{
					double t = j / 12.0, u = 1.0 - t;
					path.Add(begin * (u * u) + b * (2.0 * t * u) + end * (t * t));
				}
			}
			return path.ToArray();
		}

		private static double DistanceToPath(Point p, Point[] path)
		{
			double nearest = double.MaxValue;
			for (int i = 1; i < path.Length; i++)
			{
				Point a = path[i - 1], d = path[i] - a, q = p - a;
				double f = Math.Max(0.0, Math.Min(1.0, (d.X * q.X + d.Z * q.Z) / Math.Max(d.Sq, 1e-9)));
				nearest = Math.Min(nearest, (q - d * f).Sq);
			}
			return Math.Sqrt(nearest);
		}

		private static double Ground(Point p) => Math.Max(WorldGen.Height(p.X, p.Z), WorldGen.SeaLevel + Network.Lift);

		private static double Smooth(double t)
		{
			t = Math.Max(0.0, Math.Min(1.0, t));
			return t * t * (3.0 - 2.0 * t);
		}
	}
}
