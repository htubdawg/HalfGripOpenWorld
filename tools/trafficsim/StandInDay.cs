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
		// A machine's inputs with 60 physics cars' readings (the most it drives): packed small, read back close, the same read twice.
		TrafficLive.Inputs ins = new TrafficLive.Inputs { From = 7UL, HasPlayer = true, PX = 11234.56, PZ = -8765.43 };
		Rng rr = new Rng((ulong)seed * 31UL + 5UL);
		for (int k = 0; k < 60; k++)
		{
			double a = rr.Next() * 6.283, off = rr.Next() * 420.0, h = rr.Next() * 6.283, v = (rr.Next() - 0.3) * 60.0;
			double cx = Math.Cos(a), sx = Math.Sin(a), ch = Math.Cos(h), sh = Math.Sin(h);
			ins.Reads.Add(new TrafficLive.CarRead { Car = 100 + k * 97, R = new Micro.Reading { X = ins.PX + cx * off, Z = ins.PZ + sx * off, Hx = ch, Hz = sh, Vx = ch * v, Vz = sh * v, At = 1234.5 + k * 0.004, Upright = k % 7 != 0 } });
		}
		// One far off its player (sent as floats).
		ins.Reads.Add(new TrafficLive.CarRead { Car = 5, R = new Micro.Reading { X = 2000.25, Z = 3000.5, Hx = 1.0, At = 1234.5, Upright = true } });
		byte[] packed = TrafficRoom.InputsBytes(ins);
		TrafficLive.Inputs back = TrafficRoom.InputsOf(packed);
		double placeOff = 0.0, headOff = 0.0, speedOff = 0.0, atOff = 0.0;
		bool same = back.Reads.Count == ins.Reads.Count;
		for (int k = 0; same && k < ins.Reads.Count; k++)
		{
			Micro.Reading a = ins.Reads[k].R, b = back.Reads[k].R;
			same &= back.Reads[k].Car == ins.Reads[k].Car && a.Upright == b.Upright;
			placeOff = Math.Max(placeOff, Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Z - b.Z)));
			headOff = Math.Max(headOff, Math.Max(Math.Abs(a.Hx - b.Hx), Math.Abs(a.Hz - b.Hz)));
			speedOff = Math.Max(speedOff, Math.Max(Math.Abs(a.Vx - b.Vx), Math.Abs(a.Vz - b.Vz)));
			atOff = Math.Max(atOff, Math.Abs(a.At - b.At));
		}
		byte[] again = TrafficRoom.InputsBytes(back);
		bool stable = again.Length == packed.Length;
		for (int k = 0; stable && k < again.Length; k++)
		{
			stable = again[k] == packed[k];
		}
		Check(same && placeOff < 0.02 && headOff < 1e-4 && speedOff < 0.01 && atOff < 1e-3, "readings packed", where + ": read back off by " + placeOff.ToString("0.0000") + " units, "
			+ headOff.ToString("0.00000") + " in heading, " + speedOff.ToString("0.0000") + " in speed, " + atOff.ToString("0.0000") + " s" + (same ? "" : ", cars or upright not the same"));
		Check(stable, "readings repack", where + ": the readings read back and written again weren't the same bytes");
		Check(packed.Length <= 61 * 20 + 40, "readings size", where + ": 61 readings went in " + packed.Length + " bytes (37 each before packing)");
		Console.WriteLine("  " + where + ": 61 readings in " + packed.Length + " bytes; off by at most " + placeOff.ToString("0.0000") + " units, " + speedOff.ToString("0.0000") + " units/s");
	}
}
