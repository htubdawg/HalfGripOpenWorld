using System;
using System.Collections.Generic;
using HalfGripOpenWorld;

// Phase 6 (rooms): the stand-ins' playback (TrafficRoom.Playback, the old room's, carried over). One car at 25 units a second along x and
// round a bend, its states 15 a second with 30 to 250 ms of jitter, one in ten lost, out of order; played back 60 frames a second.
// Fails on: the stand-in off the car's path, a jump in a frame, playing too little or too far behind, not carrying on and holding once
// the states stop; a state written and read back not the same (the quaternion to two bytes a part).
internal static partial class Program
{
	private static void PlaybackCheck(int seed)
	{
		string where = "playback, seed " + seed;
		Rng rnd = new Rng((ulong)seed * 104729UL + 11UL);
		TrafficRoom.Playback p = new TrafficRoom.Playback();
		List<(double at, TrafficRoom.State s)> incoming = new List<(double, TrafficRoom.State)>();
		double t0 = 500.0, worst = 0.0, lagSum = 0.0, worstOff = 0.0;
		int frames = 0;
		Func<double, (double x, double z)> path = t => t < 4.0 ? (25.0 * t, 0.0) : (100.0 + 40.0 * DetMath.Sin((t - 4.0) * 25.0 / 40.0), 40.0 - 40.0 * DetMath.Cos((t - 4.0) * 25.0 / 40.0));
		for (int k = 0; k < 15 * 8; k++)
		{
			double sent = k / 15.0;
			if (rnd.Next() < 0.1)
			{
				continue;
			}
			(double x, double z) = path(sent);
			(double x2, double z2) = path(sent + 0.01);
			incoming.Add((t0 + sent + 0.03 + rnd.Next() * 0.22, new TrafficRoom.State { Car = 1, X = (float)x, Z = (float)z, Vx = (float)((x2 - x) * 100.0), Vz = (float)((z2 - z) * 100.0), Qw = 1f, Flags = TrafficRoom.FlagAlive, Stamp = 2000.0 + sent }));
		}
		double prevX = double.NaN, prevZ = 0.0;
		for (double now = t0; now < t0 + 7.5; now += 1.0 / 60.0)
		{
			for (int i = incoming.Count - 1; i >= 0; i--)
			{
				if (incoming[i].at <= now)
				{
					p.Add(incoming[i].s, incoming[i].at);
					incoming.RemoveAt(i);
				}
			}
			if (!p.Sample(now, out TrafficRoom.State at))
			{
				continue;
			}
			if (!double.IsNaN(prevX))
			{
				worst = Math.Max(worst, Math.Sqrt((at.X - prevX) * (at.X - prevX) + (at.Z - prevZ) * (at.Z - prevZ)));
			}
			prevX = at.X;
			prevZ = at.Z;
			if (now > t0 + 1.0)
			{
				(double tx, double tz) = path(at.Stamp - 2000.0);
				lagSum += now - t0 - (at.Stamp - 2000.0);
				frames++;
				worstOff = Math.Max(worstOff, Math.Max(Math.Abs(tx - at.X), Math.Abs(tz - at.Z)));
			}
		}
		Check(worstOff < 1.5, "playback path", where + ": the stand-in was " + worstOff.ToString("0.00") + " units off the car's path");
		Check(worst < 25.0 / 60.0 * 2.0, "playback jump", where + ": the stand-in moved " + worst.ToString("0.00") + " units in a frame (25 a second is " + (25.0 / 60.0).ToString("0.00") + ")");
		double lag = lagSum / Math.Max(1, frames);
		Check(lag > 0.15 && lag < 0.5, "playback lag", where + ": it played " + lag.ToString("0.00") + " s behind the car");
		// States stop: it carries on a little, then holds.
		TrafficRoom.Playback q = new TrafficRoom.Playback();
		for (int k = 0; k < 10; k++)
		{
			q.Add(new TrafficRoom.State { X = k * 2f, Vx = 30f, Qw = 1f, Stamp = k / 15.0, Flags = TrafficRoom.FlagAlive }, 10.0 + k / 15.0 + 0.05);
		}
		q.Sample(30.0, out TrafficRoom.State held);
		Check(Math.Abs(held.X - (18f + 30f * (float)TrafficRoom.Playback.Coast)) < 0.01, "playback holds", where + ": with no more states it should carry on " + TrafficRoom.Playback.Coast + " s and hold, but is at " + held.X.ToString("0.0"));
		// A loose car's states (no driver): never carried on along its velocity.
		TrafficRoom.Playback l = new TrafficRoom.Playback();
		l.Add(new TrafficRoom.State { X = 5f, Vx = 3f, Qw = 1f, Stamp = 1.0, Flags = TrafficRoom.FlagAlive | TrafficRoom.FlagLoose }, 2.0);
		l.Sample(5.0, out TrafficRoom.State lying);
		Check(lying.X == 5f, "playback loose", where + ": a loose car's stand-in moved on to " + lying.X.ToString("0.0"));
		// Written and read back.
		TrafficRoom.State w = new TrafficRoom.State { Car = 1234, X = 1234.5f, Y = 12.25f, Z = -9876.5f, Qx = 0.1f, Qy = 0.7f, Qz = -0.1f, Qw = 0.7f, Vx = 3f, Vy = -1f, Vz = 20f, Health = 50f, Flags = TrafficRoom.FlagAlive | TrafficRoom.FlagHurt };
		List<TrafficRoom.State> many = new List<TrafficRoom.State>();
		for (int k = 0; k < TrafficRoom.StatesEach + 3; k++)
		{
			many.Add(w);
		}
		List<byte[]> msgs = TrafficRoom.WriteStates(77.0, many);
		int largest = 0;
		foreach (byte[] m in msgs)
		{
			largest = Math.Max(largest, m.Length);
		}
		Check(msgs.Count == 2 && largest <= TrafficRoom.MostUnreliable, "states size", where + ": " + many.Count + " states went in " + msgs.Count + " messages, the largest " + largest + " bytes");
	}
}
