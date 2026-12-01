using System;
using System.Collections.Generic;
using HalfGripOpenWorld;

// Deer and the traffic (the owner, 2026-12-01: "the traffic has to interact with deer when players are nearby"): the game gives the micro
// each deer on a road near a player as a body (Deer.RoadBodies, Micro.DeerBody: where it is and where it will be over the next 4 s,
// standing), and the drivers stop for it as for a car standing in the road. Here a deer trots over the highway again and again, the way a
// deer crosses it in the game, with the player standing by; fails if a micro car drives into it without braking (the owner: a car may hit
// a deer that steps out too close now and then), or if no car ever slowed for it.
internal static partial class Program
{
	/// <summary>A deer's real footprint, for the hits (its body for the drivers is wider: <see cref="Micro.DeerHalfWide"/>).</summary>
	private const double DeerHitLong = 3.3, DeerHitWide = 1.2;

	private static void DeerDay(int seed)
	{
		double start = Schedules.StartOf(StartHourOf(seed));
		Meso.Ensure();
		// The crossing: the middle of the trunk's longest stretch between junctions, 400 from its ends at least (as the deer's sites).
		int road = -1;
		double best = 0.0, at = 0.0;
		for (int r = 0; r < Network.Roads.Count; r++)
		{
			Network.Road nr = Network.Roads[r];
			if (nr.Kind != RoadKind.Trunk || nr.Count < 2)
			{
				continue;
			}
			double length = nr.S[nr.Count - 1];
			List<double> stops = new List<double> { 400.0, length - 400.0 };
			foreach (TrunkLanes.Junction j in TrunkLanes.Junctions)
			{
				if (j.Road == r)
				{
					stops.Add(j.S);
				}
			}
			stops.Sort();
			for (int k = 0; k + 1 < stops.Count; k++)
			{
				if (stops[k] >= 400.0 && stops[k + 1] <= length - 400.0 && stops[k + 1] - stops[k] > best)
				{
					best = stops[k + 1] - stops[k];
					at = (stops[k] + stops[k + 1]) * 0.5;
					road = r;
				}
			}
		}
		string where = "seed " + seed + " in game from " + TrafficLive.Clock(start) + ", a deer trotting over the highway";
		if (!Check(road >= 0, "game deer", where + ": no stretch of trunk to cross"))
		{
			return;
		}
		Network.Road trunk = Network.Roads[road];
		Network.Edge(trunk, at, 0, -TrunkLanes.Half, out double cx, out double cz, out double _);
		Network.Edge(trunk, at, 1, 0.0, out double ex, out double ez, out double _);
		double nx = ex - cx, nz = ez - cz, nl = Math.Sqrt(nx * nx + nz * nz);
		nx /= nl;
		nz /= nl;
		double half = TrunkLanes.Half;
		// The player beside the road, 150 back: the junctions round it micro.
		TrafficLive live = TrafficLive.Build(seed, start, cx + nx * (half + 40.0), cz + nz * (half + 40.0));
		double race = 0.0;
		const double frame = 1.0 / 30.0;
		while (race < 60.0)
		{
			race += frame;
			live.Advance(live.DayAt(race));
		}
		// Every 25 s a crossing at a trot (10 a second) from one verge point to the other, each way in turn: 8 of them.
		const double speed = 10.0, every = 25.0;
		double from = half + 5.0, across = 2.0 * from / speed;
		int crossings = 8, hits = 0, stopped = 0;
		string firstHit = null;
		double t0 = race;
		HashSet<int> stoppedCars = new HashSet<int>();
		Dictionary<int, double> enter = new Dictionary<int, double>();
		int unbraked = 0;
		// Per car, since when the deer's body has been in its way (on its lane ahead of it, within what it could see), for the hits.
		while (race < t0 + crossings * every)
		{
			race += frame;
			double into = race - t0;
			int k = (int)Math.Floor(into / every);
			double tau = into - k * every;
			int dir = k % 2 == 0 ? 1 : -1;
			live.OtherBodies.Clear();
			bool onRoad = false;
			double deerX = 0.0, deerZ = 0.0, yaw = DetMath.Atan2(nz * dir, nx * dir);
			foreach (double ahead in Micro.DeerAhead)
			{
				double tt = tau + ahead;
				if (tt > across)
				{
					continue;
				}
				double off = dir * (-from + speed * tt);
				if (Math.Abs(off) >= half + 3.0)
				{
					continue;
				}
				double x = cx + nx * off, z = cz + nz * off;
				live.OtherBodies.Add(Micro.DeerBody(x, z, yaw, speed, ahead == 0.0));
				if (ahead == 0.0)
				{
					onRoad = true;
					deerX = x;
					deerZ = z;
				}
			}
			live.Advance(live.DayAt(race));
			if (!onRoad)
			{
				continue;
			}
			TrafficParking.Spot deer = new TrafficParking.Spot { X = deerX, Z = deerZ, Hx = nx * dir, Hz = nz * dir };
			foreach (int c in live.Mi.Active)
			{
				Micro.Agent a = live.Mi.Agents[c];
				live.Mi.Pose(c, out double x, out double z, out double ax, out double az);
				double dx = x - cx, dz = z - cz;
				if (dx * dx + dz * dz > 300.0 * 300.0)
				{
					continue;
				}
				if (dx * dx + dz * dz < 200.0 * 200.0)
				{
					if (!enter.ContainsKey(c))
					{
						enter[c] = a.V;
					}
					if (a.V < 0.5 * enter[c] && enter[c] > 10.0 && stoppedCars.Add(c))
					{
						stopped++;
					}
				}
				if (DeerTouches(deer, x, z, ax, az))
				{
					hits++;
					// The owner: the traffic may hit a deer now and then (one that steps out too close to stop for). Never one it didn't brake for.
					unbraked += a.A > -3.0 && a.V > 3.0 ? 1 : 0;
					if (firstHit == null)
					{
						Console.WriteLine("    deer hit: car " + c + " lane " + a.Lane + " conn " + a.Conn + " X " + a.X.ToString("0.0") + " V " + a.V.ToString("0.0") + " A " + a.A.ToString("0.0") + " why " + a.Reason + " " + a.ReasonCar + "; blocks " + live.Mi.BlocksText() + "; bodies " + live.OtherBodies.Count);
					}
					firstHit ??= "car " + c + " lane " + a.Lane + " V " + a.V.ToString("0.0") + " at " + x.ToString("0") + ", " + z.ToString("0") + ", the deer " + ((deerX - cx) * nx + (deerZ - cz) * nz).ToString("0") + " across, " + race.ToString("0.0") + " s";
				}
			}
		}
		Console.WriteLine("  game, " + where + " at " + cx.ToString("0") + ", " + cz.ToString("0") + " (" + crossings + " crossings): " + stopped + " cars slowed to half their speed or less for it, " + hits + " car-frames in it (" + unbraked + " not braking)" + (firstHit != null ? "; first: " + firstHit : ""));
		Check(unbraked == 0, "game deer", where + ": a car drove into the deer without braking (" + firstHit + ")");
		Check(stopped > 0, "game deer", where + ": no car ever slowed for it");
	}

	/// <summary>Whether a car at (x, z) facing (hx, hz) touches the deer's real footprint.</summary>
	private static bool DeerTouches(TrafficParking.Spot deer, double x, double z, double hx, double hz)
	{
		// Separating axes of two rectangles: the car (half 7 by 3.2) and the deer (its own half extents).
		double[] axes = { hx, hz, -hz, hx, deer.Hx, deer.Hz, -deer.Hz, deer.Hx };
		double dx = deer.X - x, dz = deer.Z - z;
		double cl = Traffic.CarLength * 0.5, cw = TrafficParking.CarWide * 0.5;
		for (int k = 0; k < 4; k++)
		{
			double ux = axes[2 * k], uz = axes[2 * k + 1];
			double rc = cl * Math.Abs(hx * ux + hz * uz) + cw * Math.Abs(-hz * ux + hx * uz);
			double rd = DeerHitLong * Math.Abs(deer.Hx * ux + deer.Hz * uz) + DeerHitWide * Math.Abs(-deer.Hz * ux + deer.Hx * uz);
			if (Math.Abs(dx * ux + dz * uz) > rc + rd)
			{
				return false;
			}
		}
		return true;
	}
}
