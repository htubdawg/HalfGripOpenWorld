using System;
using System.Collections.Generic;
using HalfGripOpenWorld;

// Phase 6 (rooms): the race's traffic in a room of pretend machines over a pretend network (TrafficRoom.cs, lockstep from the host's
// bundles). Five machines, each with its own TrafficLive and pretend player: the host standing at node 6, one driving from the trunk that
// stalls for four seconds, one built at the start that only says Hello ten seconds in (the bundles since sent again), one joining two
// minutes in (given the host's state) and one leaving at four minutes with bodies it drives and a car it holds. Every machine takes the
// body of the free micro car nearest node 6 every few seconds (so they ask for the same car in the same step), reads it, gives it back;
// one holds a parked car still a while, one puts a loose body on the road, one asks for the debug skip. Messages take 30 to 150 ms, in
// order from each sender.
// Fails on: a machine's state not the host's byte for byte at the same step (checked every minute of steps), a machine finding itself
// out of step, a machine more than a second behind the host (but just after its stall, join or the skip), the leaver still driving a body
// or holding a car once its leaving is applied, the late joiner not given a state, the Hello's bundles not sent again, a take nobody won.
// Measured: the bundles' sizes, pieces, the state's size, takes lost to another machine's in the same step.
internal static partial class Program
{
	private sealed class PretendNet
	{
		internal double Now;
		private readonly Rng rng;
		private long seq;
		private readonly List<(double at, long seq, ulong from, ulong to, byte[] data)> queue = new List<(double, long, ulong, ulong, byte[])>();
		private readonly Dictionary<(ulong, ulong), double> last = new Dictionary<(ulong, ulong), double>();
		internal long Bytes, Messages;
		internal int Largest;

		internal PretendNet(int seed)
		{
			rng = new Rng((ulong)seed * 7919UL + 3UL);
		}

		internal void Send(ulong from, ulong to, byte[] data)
		{
			double at = Now + 0.03 + 0.12 * rng.Next();
			if (last.TryGetValue((from, to), out double l) && at < l)
			{
				at = l;
			}
			last[(from, to)] = at;
			queue.Add((at, seq++, from, to, data));
			Bytes += data.Length;
			Messages++;
			Largest = Math.Max(Largest, data.Length);
		}

		/// <summary>Every message due delivered (in time order; those to a stalled machine wait, keeping their order).</summary>
		internal void Deliver(Func<ulong, RoomMachine> machine)
		{
			queue.Sort((a, b) => a.at != b.at ? a.at.CompareTo(b.at) : a.seq.CompareTo(b.seq));
			List<(double at, long seq, ulong from, ulong to, byte[] data)> now = new List<(double, long, ulong, ulong, byte[])>(queue);
			queue.Clear();
			List<(double, long, ulong, ulong, byte[])> keep = new List<(double, long, ulong, ulong, byte[])>();
			foreach (var q in now)
			{
				RoomMachine m = machine(q.to);
				if (q.at > Now || (m != null && m.Stalled))
				{
					keep.Add(q);
					continue;
				}
				if (m != null && m.In)
				{
					m.Room.Receive(q.from, q.data);
				}
			}
			// Messages sent while delivering (answers) are later than these.
			keep.AddRange(queue);
			queue.Clear();
			queue.AddRange(keep);
		}
	}

	private sealed class RoomMachine : TrafficRoom.ILink
	{
		internal ulong Id;
		internal bool Host, In, Stalled;
		internal PretendNet Net;
		internal List<RoomMachine> All;
		internal TrafficRoom Room;
		internal Walker W;
		internal string Name;
		/// <summary>Cars this machine drives (or waits to know whether it does), since when (race seconds).</summary>
		internal readonly Dictionary<int, double> Driving = new Dictionary<int, double>();
		internal int Takes, Lost, Gave;
		internal double LastTake;

		public bool IsHost => Host;
		public ulong Local => Id;

		public void ToHost(byte[] data)
		{
			Net.Send(Id, All[0].Id, data);
		}

		public void ToAll(byte[] data)
		{
			foreach (RoomMachine m in All)
			{
				if (m != this && m.In)
				{
					Net.Send(Id, m.Id, data);
				}
			}
		}

		public void ToOne(ulong to, byte[] data)
		{
			Net.Send(Id, to, data);
		}
	}

	private static void RoomDay(int seed, double minutes)
	{
		double start = Schedules.StartOf(StartHourOf(seed));
		Meso.Ensure();
		string where = "room, seed " + seed + " from " + TrafficLive.Clock(start);
		List<Walker> walkers = Walkers(seed);
		walkers.AddRange(Walkers(seed + 1).GetRange(1, 2));
		Walker spawn = walkers[0];
		PretendNet net = new PretendNet(seed);
		List<RoomMachine> all = new List<RoomMachine>();
		string[] names = { "host", "staller", "says Hello late", "late joiner", "leaver" };
		for (int k = 0; k < 5; k++)
		{
			RoomMachine m = new RoomMachine { Id = 1001UL + (ulong)k, Host = k == 0, Net = net, All = all, W = walkers[k], Name = names[k], LastTake = k * 1.3 };
			m.Room = new TrafficRoom(m);
			all.Add(m);
		}
		RoomMachine host = all[0], staller = all[1], helloLate = all[2], late = all[3], leaver = all[4];
		foreach (RoomMachine m in all)
		{
			RoomMachine me = m;
			m.Room.StateCame = (at, state) =>
			{
				TrafficLive loaded = TrafficState.Load(state);
				Check(loaded.Steps == at, "room state's step", where + ": " + me.Name + " was sent the state of step " + at + " but it loaded at " + loaded.Steps);
				me.Room.Attach(loaded);
			};
		}
		var watch = System.Diagnostics.Stopwatch.StartNew();
		// Built at the race's start from the same spawn (the late joiner builds when it joins; its build is too old, so it is sent the state).
		TrafficLive helloLive = null;
		foreach (RoomMachine m in new[] { host, staller, helloLate, leaver })
		{
			TrafficLive l = TrafficLive.Build(seed, start, spawn.SX, spawn.SZ);
			if (m == helloLate)
			{
				helloLive = l;
				continue;
			}
			m.In = true;
			m.Room.Attach(l);
		}
		helloLate.In = true;
		double buildMs = watch.Elapsed.TotalMilliseconds;
		const double dt = 1.0 / 60.0;
		double race = 0.0, end = minutes * 60.0;
		const double StallFrom = 150.0, StallTo = 154.0, HelloAt = 10.0, JoinAt = 120.0, LeaveAt = 240.0, SkipAt = 300.0, Skip = 120.0;
		double worstLag = 0.0, worstLagAt = 0.0;
		string worstLagWho = "";
		long leaveStep = -1;
		bool leaverChecked = false;
		int parted = 0, compared = 0;
		Dictionary<long, byte[]> hostRaw = new Dictionary<long, byte[]>();
		HashSet<(int, long)> seen = new HashSet<(int, long)>();
		int frozenCar = -1, leaverFrozen = -1;
		bool skipped = false;
		double quietUntil = 0.0;
		while (race < end)
		{
			race += dt;
			net.Now = race;
			staller.Stalled = race >= StallFrom && race < StallTo;
			if (!helloLate.Room.IsHost && helloLive != null && race >= HelloAt)
			{
				helloLate.Room.Attach(helloLive);
				helloLive = null;
				quietUntil = Math.Max(quietUntil, race + 5.0);
			}
			if (!late.In && race >= JoinAt)
			{
				late.In = true;
				foreach (RoomMachine m in all)
				{
					m.Room.PlayerJoined(late.Id);
				}
				late.Room.Attach(TrafficLive.Build(seed, start, spawn.SX, spawn.SZ));
				quietUntil = Math.Max(quietUntil, race + 8.0);
			}
			if (leaver.In && race >= LeaveAt)
			{
				leaver.In = false;
				host.Room.PlayerLeft(leaver.Id);
				leaveStep = host.Room.Live.Steps;
			}
			for (int k = 0; k < all.Count; k++)
			{
				RoomMachine m = all[k];
				m.W.Step(dt);
				if (!m.In || m.Stalled)
				{
					continue;
				}
				TrafficLive l = m.Room.Live;
				if (l == null || m.Room.AwaitingState)
				{
					m.Room.Tick(race);
					continue;
				}
				l.PlayerX = m.W.SX;
				l.PlayerZ = m.W.SZ;
				l.HasPlayer = true;
				l.HasBody = false;
				l.OtherBodies.Clear();
				if (m == staller && race > 60.0 && race < 120.0)
				{
					// A loose body lying by its player's way.
					l.OtherBodies.Add(new Micro.Body { X = m.W.SX + 30.0, Z = m.W.SZ, Hx = 1.0, Hz = 0.0, HalfLong = Traffic.CarLength * 0.5, HalfWide = TrafficParking.CarWide * 0.5 });
				}
				RoomGame(m, l, race, ref frozenCar, ref leaverFrozen, staller, leaver);
				if (m == helloLate && !skipped && race >= SkipAt)
				{
					skipped = true;
					l.SkipAhead(Skip);
					quietUntil = Math.Max(quietUntil, race + 20.0);
				}
				m.Room.Tick(race);
				l.WaitForNextDay();
				l.Advance(l.DayAt(race));
				// Every 240 steps the state compared with the host's at the same step.
				if (l.Steps % TrafficRoom.KeepSteps == 0 && l.Steps > 0 && seen.Add((k, l.Steps)))
				{
					byte[] raw = TrafficState.Raw(l);
					if (m.Host)
					{
						hostRaw[l.Steps] = raw;
					}
					else if (hostRaw.TryGetValue(l.Steps, out byte[] h))
					{
						compared++;
						int diff = FirstDiff(h, raw);
						if (diff >= 0 && parted++ < 3)
						{
							Check(false, "room in step", where + ": " + m.Name + "'s state at step " + l.Steps + " differs from the host's from byte " + diff + " (" + TrafficState.PathAt(l, diff) + ")");
						}
					}
				}
			}
			net.Deliver(id => all.Find(x => x.Id == id));
			// How far behind the host each machine runs (seconds of the day).
			TrafficLive hl = host.Room.Live;
			foreach (RoomMachine m in all)
			{
				if (m.Host || !m.In || m.Room.Live == null || m.Room.AwaitingState || race < quietUntil || (race >= StallFrom && race < StallTo + 5.0))
				{
					continue;
				}
				double lag = (hl.Steps - m.Room.Live.Steps) * Meso.Step;
				if (lag > worstLag)
				{
					worstLag = lag;
					worstLagAt = race;
					worstLagWho = m.Name;
				}
			}
			if (!leaverChecked && leaveStep >= 0 && hl.Steps > leaveStep + 1)
			{
				leaverChecked = true;
				int still = 0, held = 0;
				for (int c = 0; c < hl.Count; c++)
				{
					still += hl.DriverOf(c) == leaver.Id ? 1 : 0;
					held += hl.HolderOf(c) == leaver.Id ? 1 : 0;
				}
				Check(still == 0 && held == 0, "room leaver", where + ": once the leaver's going was applied it still drove " + still + " bodies and held " + held + " cars");
				Check(leaver.Driving.Count > 0 || leaver.Takes > 0, "room leaver drove", where + ": the leaver never took a body (the check proves nothing)");
			}
		}
		Check(compared >= 4 * ((int)(end / 60.0) - 1) - 6, "room compared", where + ": only " + compared + " states compared");
		int outOfStep = 0;
		foreach (RoomMachine m in all)
		{
			outOfStep += m.Room.OutOfStep;
		}
		Check(outOfStep == 0, "room out of step", where + ": machines found themselves out of step " + outOfStep + " times");
		Check(worstLag <= 1.0, "room lag", where + ": " + worstLagWho + " ran " + worstLag.ToString("0.00") + " s behind the host at " + worstLagAt.ToString("0") + " s");
		Check(host.Room.StatesSent >= 1, "room late joiner", where + ": the late joiner was never sent the host's state");
		Check(host.Room.BundlesResent > 0, "room hello", where + ": the bundles since a late Hello were never sent again");
		int takes = 0, lost = 0;
		foreach (RoomMachine m in all)
		{
			takes += m.Takes;
			lost += m.Lost;
		}
		Check(takes > 20, "room takes", where + ": only " + takes + " takes asked for");
		Console.WriteLine("  " + where + ": built in " + buildMs.ToString("0") + " ms; " + minutes + " minutes, 5 machines: " + compared + " states compared with the host's, "
			+ parted + " parted; worst lag " + worstLag.ToString("0.00") + " s (" + worstLagWho + "); " + takes + " takes, " + lost + " lost to another machine's in the step; "
			+ host.Room.Bundles + " bundles, " + host.Room.StatesSent + " states sent, " + host.Room.BundlesResent + " bundles sent again, "
			+ net.Messages + " messages (" + (net.Bytes / 1024) + " KB, the largest " + net.Largest + " bytes), " + host.Room.PiecesSent + " pieces from the host");
	}

	/// <summary>
	/// What one machine's game does to the traffic this frame: takes the body of the free micro car nearest node 6 every few seconds (every
	/// machine the same rule, so they ask for the same car), reads it as its own pose, gives it back after eight seconds; the staller holds a
	/// parked car still for twenty seconds; the leaver holds one and keeps it as it leaves.
	/// </summary>
	private static void RoomGame(RoomMachine m, TrafficLive l, double race, ref int frozenCar, ref int leaverFrozen, RoomMachine staller, RoomMachine leaver)
	{
		Traffic.Node k6 = Traffic.Nodes[6];
		List<int> done = new List<int>();
		foreach (KeyValuePair<int, double> kv in m.Driving)
		{
			int c = kv.Key;
			if (l.Taking(c))
			{
				continue;
			}
			if (l.DriverOf(c) != m.Id)
			{
				// Lost to another machine's take in the same step, or the car left the micro.
				if (l.Mi.Agents[c] != null && l.DriverOf(c) != 0UL)
				{
					m.Lost++;
				}
				done.Add(c);
				continue;
			}
			l.Mi.Pose(c, out double x, out double z, out double hx, out double hz);
			double v = l.Mi.Agents[c].V;
			if (race - kv.Value > 8.0 && !(m == leaver && race > 230.0))
			{
				l.GiveBody(c, x, z);
				m.Gave++;
				done.Add(c);
				continue;
			}
			l.Read(c, new Micro.Reading { X = x, Z = z, Hx = hx, Hz = hz, Vx = hx * v, Vz = hz * v, At = l.M.Now, Upright = true });
		}
		foreach (int c in done)
		{
			m.Driving.Remove(c);
		}
		if (race - m.LastTake >= 6.0 && m.Driving.Count < 2)
		{
			m.LastTake = race;
			int best = -1;
			double bd = double.MaxValue;
			foreach (int c in l.Mi.Active)
			{
				Micro.Agent a = l.Mi.Agents[c];
				if (a == null || a.Driven || l.Taking(c) || l.Manoeuvring(c))
				{
					continue;
				}
				l.Mi.Pose(c, out double x, out double z, out _, out _);
				double d = (x - k6.X) * (x - k6.X) + (z - k6.Z) * (z - k6.Z);
				if (d < bd || (d == bd && c < best))
				{
					bd = d;
					best = c;
				}
			}
			if (best >= 0)
			{
				l.Mi.Pose(best, out double x, out double z, out double hx, out double hz);
				double v = l.Mi.Agents[best].V;
				l.TakeBody(best, new Micro.Reading { X = x, Z = z, Hx = hx, Hz = hz, Vx = hx * v, Vz = hz * v, At = l.M.Now, Upright = true });
				m.Driving[best] = race;
				m.Takes++;
			}
		}
		// The staller holds a parked car near its player still for twenty seconds; the leaver holds one and leaves with it held.
		if ((m == staller && race >= 30.0 && frozenCar < 0) || (m == leaver && race >= 200.0 && leaverFrozen < 0))
		{
			int pick = -1;
			double pd = double.MaxValue;
			for (int c = 0; c < l.Count; c++)
			{
				if (l.Where(c, out double x, out double z) != TrafficLive.Parked || l.Frozen(c))
				{
					continue;
				}
				double d = (x - m.W.SX) * (x - m.W.SX) + (z - m.W.SZ) * (z - m.W.SZ);
				if (d < pd)
				{
					pd = d;
					pick = c;
				}
			}
			if (pick >= 0)
			{
				l.Freeze(pick, true, l.DayAt(race));
				if (m == staller)
				{
					frozenCar = pick;
				}
				else
				{
					leaverFrozen = pick;
				}
			}
		}
		if (m == staller && frozenCar >= 0 && race >= 50.0 && l.Frozen(frozenCar) && l.HolderOf(frozenCar) == m.Id)
		{
			l.Freeze(frozenCar, false);
		}
	}
}
