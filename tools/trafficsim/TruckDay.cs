using System;
using System.Collections.Generic;
using HalfGripOpenWorld;

// Tractor trailers on the highway (the owner, 2026-12-01): the simulation drives each as one car 68.5 units long, and the game draws the
// rig hanging off the point it is posed by (TruckRig: the tractor's tandem trailing it, the trailer's tandem trailing the kingpin). Here
// the player drives the trunk's longest road end to end at highway speed for the micro to come with it, and every truck in the micro is
// drawn frame by frame as TrafficCars draws it: fails if a drawn trailer's tandem leaves its lane (more than OffLane from where its line
// is that far back along the truck's way, Micro.Trail, past the inside of a bend a real trailer cuts; not within a lane change or the seconds after it, when the rig is still swinging
// over), or if no truck came into the micro to be looked at.
internal static partial class Program
{
	/// <summary>
	/// How far a drawn trailer's tandem may be off its line past what it cuts inside a bend (units). A 102-inch van in an 11-unit lane has
	/// 1.2 each side; where the trunk turns at a junction (node 524's straight-through connectors) the rig rounds the kink and the drawn
	/// pose, a step behind, cuts it too: about 3.5 there, under a metre into the next lane for a moment.
	/// </summary>
	private const double OffLane = 4.0;

	/// <summary>Whether (x, z) is in or near the wrap's tunnels (within 350 of a mouth): the poses jump through them out of sight.</summary>
	private static bool NearTunnel(double x, double z)
	{
		foreach (int p in new[] { Wrap.A, Wrap.B })
		{
			if (p < 0)
			{
				continue;
			}
			Wrap.Into(p, x, z, out double along, out double across);
			if (along > -350.0 && Math.Abs(across) < 120.0)
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// The drawn rig's tilts (TruckRig.Tilt) against Unity's rotation, written out on its own: Quaternion.Euler(t, 0, 0) turns forward
	/// (0, 0, 1) to (0, -sin t, cos t). The trailer's tandem, its kingpin up or down a grade from it, and the tractor's steer axle, up or
	/// down from its tandem, must land on the ground (the first build's trailer floated on every grade, its tilt's sign reversed).
	/// </summary>
	private static void TiltCheck()
	{
		double worst = 0.0;
		foreach (double drop in new[] { -3.0, -1.0, 0.0, 0.7, 2.5 })
		{
			// The trailer: origin at the kingpin (y 0), the tandem TrailerBase behind on ground at -drop.
			double t = TruckRig.Tilt(0.0, -drop, TruckRig.TrailerBase) * Math.PI / 180.0;
			double y = -(-TruckRig.TrailerBase) * Math.Sin(t);
			worst = Math.Max(worst, Math.Abs(y - -drop));
			// The tractor: origin at the tandem (y 0), the steer axle a wheelbase ahead on ground at drop.
			double wb = TruckModel.TractorWheels[1] * 3.3;
			double u = TruckRig.Tilt(0.0, drop, -wb) * Math.PI / 180.0;
			worst = Math.Max(worst, Math.Abs(-wb * Math.Sin(u) - drop));
		}
		Console.WriteLine("  trucks' tilts: the trailer's tandem and the tractor's steer axle at most " + worst.ToString("0.0000") + " off the ground on grades");
		Check(worst < 0.01, "truck tilt", "a drawn truck's wheels off the ground on a grade by " + worst.ToString("0.000"));
	}

	private static void TruckBendCheck()
	{
		const double gravity = 9.81 * 3.3, radius = 150.0;
		double[] x = new double[40], z = new double[x.Length];
		for (int i = 0; i < x.Length; i++)
		{
			double angle = i * 6.0 / radius;
			x[i] = radius * Math.Cos(angle);
			z[i] = radius * Math.Sin(angle);
		}
		double forward = TruckRig.BendLimit(x, z, x.Length, gravity);
		Array.Reverse(x);
		Array.Reverse(z);
		double reverse = TruckRig.BendLimit(x, z, x.Length, gravity);
		double expected = Math.Sqrt(TruckRig.BendG * gravity * radius);
		Check(Math.Abs(forward - expected) < 0.05 && Math.Abs(reverse - expected) < 0.05,
			"truck bend limit", "wrong speed on the same bend in opposite directions");
		for (int i = 0; i < x.Length; i++)
		{
			x[i] = i * 6.0;
			z[i] = 0.0;
		}
		Check(TruckRig.BendLimit(x, z, x.Length, gravity) == double.MaxValue,
			"truck bend limit", "curve limit applied to a straight");
		z[4] = 3.0;
		Check(TruckRig.BendLimit(x, z, x.Length, gravity) == double.MaxValue,
			"truck bend limit", "an isolated waypoint offset slowed a truck on a straight");
		Console.WriteLine("  trucks' bend limit: " + (forward / Traffic.Mph).ToString("0.0")
			+ " mph on the test bend, both directions, with no slowdown for the waypoint offset");
	}

	private static void TruckRollCheck()
	{
		double load = TruckRig.AntiRollLoad(-0.1, 0.1, 650.0, 350.0, 1000.0);
		double reverse = TruckRig.AntiRollLoad(0.1, -0.1, 350.0, 650.0, 1000.0);
		double limit = TruckRig.AntiRollLoad(-0.3, 0.3, 900.0, 100.0, 1000.0);
		Check(Math.Abs(load - 200.0) < 1e-6 && Math.Abs(load + reverse) < 1e-6 && limit == 100.0,
			"truck anti-roll", "load transfer should restore roll in both directions without pulling on the road");
		Check(TruckRig.AntiRollLoad(0.0, 0.0, 500.0, 500.0, 1000.0) == 0.0,
			"truck anti-roll", "level axle should have no load transfer");
	}

	private static void TruckDay(int seed)
	{
		TiltCheck();
		TruckBendCheck();
		TruckRollCheck();
		double start = Schedules.StartOf(StartHourOf(seed));
		Meso.Ensure();
		int road = -1;
		double longest = 0.0;
		for (int r = 0; r < Network.Roads.Count; r++)
		{
			Network.Road nr = Network.Roads[r];
			if (nr.Kind == RoadKind.Trunk && nr.Count >= 2 && nr.S[nr.Count - 1] > longest)
			{
				longest = nr.S[nr.Count - 1];
				road = r;
			}
		}
		string where = "seed " + seed + " in game from " + TrafficLive.Clock(start) + ", the player along the highway";
		if (!Check(road >= 0, "game trucks", where + ": no trunk"))
		{
			return;
		}
		Network.Road trunk = Network.Roads[road];
		Network.Edge(trunk, 200.0, 0, -TrunkLanes.Half, out double sx, out double sz, out double _);
		TrafficLive live = TrafficLive.Build(seed, start, sx, sz);
		const double frame = 1.0 / 30.0, speed = 30.0;
		double race = 0.0, s = 200.0;
		var rigs = new Dictionary<int, TruckRig>();
		var calm = new Dictionary<int, double>();
		var seen = new HashSet<int>();
		double worst = 0.0, worstTractor = 0.0, measured = 0.0;
		string worstAt = "", worstTractorAt = "";
		int offFrames = 0;
		while (s < longest - 200.0)
		{
			race += frame;
			s += speed * frame;
			Network.Edge(trunk, s, 0, -TrunkLanes.Half, out double px, out double pz, out double _);
			live.PlayerX = px;
			live.PlayerZ = pz;
			live.HasPlayer = true;
			double now = live.DayAt(race);
			live.Advance(now);
			for (int i = 0; i < live.Count; i++)
			{
				if (!live.Truck(i))
				{
					continue;
				}
				Micro.Agent a = live.Mi.Agents[i];
				if (a == null || live.Pose(i, now, out double x, out double z, out double hx, out double hz, out double _) != TrafficLive.Driving)
				{
					rigs.Remove(i);
					calm.Remove(i);
					continue;
				}
				seen.Add(i);
				rigs.TryGetValue(i, out TruckRig k);
				bool reset = k.Step(x, z, hx, hz);
				rigs[i] = k;
				if (reset || (a.ChangeFrom >= 0 && a.ChangeLeft > 0.0) || !calm.ContainsKey(i) || NearTunnel(x, z))
				{
					calm[i] = race;
				}
				if (race - calm[i] < 8.0)
				{
					continue;
				}
				// Where its line is that far back along its way (now, against a pose drawn a step behind: along the way, not across it).
				live.Mi.Trail(i, TruckRig.TrailerBack, out double lx, out double lz, out double ux, out double uz);
				double off = Math.Abs((k.Tx - lx) * uz - (k.Tz - lz) * ux);
				// A trailer cuts inside a bend: by (Lead² + TrailerBase² - King²) / 2R steady on a bend of radius R (the line's turn between
				// the pose point and the trailer's tandem), as a real one does. What it may be off: that and OffLane.
				// (The sharpest stretch of line under it and just behind: a trailer still cuts in for a while after a bend, coming out of it.)
				double curv = 0.0;
				for (double back = Lanes.Axle; back < TruckRig.TrailerBack + 40.0; back += 18.0)
				{
					live.Mi.Trail(i, back, out double _, out double _, out double ax, out double az);
					live.Mi.Trail(i, back + 18.0, out double _, out double _, out double bx, out double bz);
					curv = Math.Max(curv, Math.Abs(Math.Atan2(ax * bz - az * bx, ax * bx + az * bz)) / 18.0);
				}
				double radius = 1.0 / Math.Max(1e-9, curv);
				double offTrack = (TruckRig.Lead * TruckRig.Lead + TruckRig.TrailerBase * TruckRig.TrailerBase - TruckRig.King * TruckRig.King) / (2.0 * radius);
				off = Math.Max(0.0, off - offTrack);
				live.Mi.Trail(i, Lanes.Axle + TruckRig.Lead, out double rx, out double rz, out double vx, out double vz);
				double offR = Math.Abs((k.Rx - rx) * vz - (k.Rz - rz) * vx);
				measured += frame;
				if (offR > worstTractor)
				{
					worstTractor = offR;
					worstTractorAt = "truck " + i + " at " + k.Rx.ToString("0") + ", " + k.Rz.ToString("0") + (a.Conn >= 0 ? " on connector " + a.Conn : " on lane " + a.Lane) + " at " + TrafficLive.Clock(now);
				}
				if (off > worst)
				{
					worst = off;
					worstAt = "truck " + i + " at " + k.Tx.ToString("0") + ", " + k.Tz.ToString("0") + (a.Conn >= 0 ? " on connector " + a.Conn : " on lane " + a.Lane) + " at " + TrafficLive.Clock(now);
				}
				offFrames += off > OffLane ? 1 : 0;
			}
		}
		Console.WriteLine("  game, " + where + ": " + seen.Count + " trucks in the micro, " + measured.ToString("0") + " truck-seconds looked at; the drawn trailer's tandem at most "
			+ worst.ToString("0.00") + " off its line (" + worstAt + "), the tractor's " + worstTractor.ToString("0.00") + " (" + worstTractorAt + "); " + offFrames + " frames over " + OffLane);
		Check(seen.Count > 0, "game trucks", where + ": no truck came into the micro");
		Check(offFrames == 0, "game trucks", where + ": a drawn trailer left its lane in " + offFrames + " frames, at most " + worst.ToString("0.00") + " off (" + worstAt + ")");
	}
}
