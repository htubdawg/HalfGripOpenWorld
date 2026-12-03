using System;
using System.Collections.Generic;
using HalfGripOpenWorld;

// Phase 6 (rooms): the race's traffic in a room of pretend machines over a pretend network (TrafficRoom.cs, lockstep from the host's
// bundles). Five machines, each with its own TrafficLive and pretend player: the host standing at node 6, one driving from the trunk that
// stalls for four seconds, one built at the start that only says Hello ten seconds in (the bundles since sent again), one joining two
// minutes in (given the host's state) and one leaving at four minutes with bodies it drives and a car it holds. Every machine takes the
// body of the free micro car nearest node 6 every few seconds (so they ask for the same car in the same step), reads it, gives it back;
// one holds a parked car still a while, one puts a loose body on the road, one asks for the debug skip. Messages take 30 to 150 ms, in
// order from each sender. A machine driving a body hands it to a player clearly nearer it (TrafficLive.HandTo: the host stands at node 6,
// so the cars the others take there go to it) and a machine finding itself the driver of a car it has no body for takes it up; each machine
// sends its bodies' states 15 times a second unreliably (one in ten lost, any order) and plays the others' back as stand-ins.
// Fails on: a machine's state not the host's byte for byte at the same step (checked every minute of steps), a machine finding itself
// out of step, a machine more than a second behind the host (but just after its stall, join or the skip), the leaver still driving a body
// or holding a car once its leaving is applied, the late joiner not given a state, the Hello's bundles not sent again, a take nobody won,
// no hand-overs, a car handed on that nobody took up, stand-ins far from the sender's car at the playback timestamp.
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
		/// <summary>Bytes by message kind (the third byte), to the host and from it.</summary>
		internal readonly long[] ToHostBytes = new long[16], FromHostBytes = new long[16];
		internal ulong HostId;
		internal int Largest;

		internal PretendNet(int seed)
		{
			rng = new Rng((ulong)seed * 7919UL + 3UL);
		}

		internal int Dropped;

		internal void Send(ulong from, ulong to, byte[] data, bool fast = false)
		{
			double at = Now + 0.03 + 0.12 * rng.Next();
			if (fast)
			{
				// Unreliable: one in ten lost, in any order.
				if (rng.Next() < 0.1)
				{
					Dropped++;
					return;
				}
			}
			else
			{
				if (last.TryGetValue((from, to), out double l) && at < l)
				{
					at = l;
				}
				last[(from, to)] = at;
			}
			queue.Add((at, seq++, from, to, data));
			Bytes += data.Length;
			Messages++;
			if (data.Length > 2)
			{
				int kind = data[2] == 5 && data.Length > 3 ? 15 : data[2] & 15;
				if (to == HostId)
				{
					ToHostBytes[kind] += data.Length;
				}
				else if (from == HostId)
				{
					FromHostBytes[kind] += data.Length;
				}
			}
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

	// An independent 60 Hz record of the sender's pose, including frames with no packet sent.
	private sealed class BodyHistory
	{
		private const int Frames = 120;
		private readonly (double time, double x, double z)[] poses = new (double, double, double)[Frames];
		private int next, count;

		internal void Add(double time, double x, double z)
		{
			poses[next] = (time, x, z);
			next = (next + 1) % Frames;
			count = Math.Min(Frames, count + 1);
		}

		internal bool At(double time, out double x, out double z)
		{
			x = z = 0;
			var after = poses[(next + Frames - 1) % Frames];
			for (int i = 2; i <= count && time <= after.time; i++)
			{
				var before = poses[(next + Frames - i) % Frames];
				if (time >= before.time)
				{
					double u = (time - before.time) / (after.time - before.time);
					x = before.x + (after.x - before.x) * u;
					z = before.z + (after.z - before.z) * u;
					return true;
				}
				after = before;
			}
			return false;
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
		internal readonly Dictionary<int, BodyHistory> History = new Dictionary<int, BodyHistory>();
		internal int Takes, Lost, Gave, Handed, Adopted, StatesIn, StatesRefused, HitsSent, HitsCame, HitsAstray;
		internal double LastTake, NextStates, NextHit;
		/// <summary>Cars this machine handed on and waits to see go.</summary>
		internal readonly HashSet<int> Handing = new HashSet<int>();
		/// <summary>Stand-ins: each car's playback, the machine it stands in for and when it began (race seconds).</summary>
		internal readonly Dictionary<int, (TrafficRoom.Playback p, ulong from, double since)> StandIns = new Dictionary<int, (TrafficRoom.Playback, ulong, double)>();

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

		public void ToAllFast(byte[] data)
		{
			foreach (RoomMachine m in All)
			{
				if (m != this && m.In)
				{
					Net.Send(Id, m.Id, data, true);
				}
			}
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
		// Keep one receiver near the host's bodies so sparse seeds still exercise playback and damage.
		walkers[3] = new Walker { Still = true, SX = spawn.SX + 200.0, SZ = spawn.SZ };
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
		net.HostId = host.Id;
		int parted = 0, compared = 0;
		Dictionary<long, byte[]> hostRaw = new Dictionary<long, byte[]>();
		HashSet<(ulong, long)> seen = new HashSet<(ulong, long)>();
		foreach (RoomMachine m in all)
		{
			RoomMachine me = m;
			m.Room.Damaged = (car, amount) =>
			{
				// A hit on a stand-in elsewhere: this machine should have the car's body (or have just handed it on or let it go).
				me.HitsCame++;
				if (!me.Driving.ContainsKey(car) && me.Room.Live != null && me.Room.Live.DriverOf(car) != me.Id)
				{
					me.HitsAstray++;
				}
			};
			m.Room.BodyCame = (from, st) =>
			{
				TrafficLive ml = me.Room.Live;
				if (ml == null || !ml.HasBodyOf(st.Car, from) || me.Driving.ContainsKey(st.Car))
				{
					me.StatesRefused++;
					return;
				}
				me.StatesIn++;
				if (!me.StandIns.TryGetValue(st.Car, out var si) || si.from != from)
				{
					si = (new TrafficRoom.Playback(), from, me.Net.Now);
					me.StandIns[st.Car] = si;
				}
				si.p.Add(st, me.Net.Now);
			};
			m.Room.StateCame = (at, state) =>
			{
				TrafficLive loaded = TrafficState.Load(state);
				Check(loaded.Steps == at, "room state's step", where + ": " + me.Name + " was sent the state of step " + at + " but it loaded at " + loaded.Steps);
				Attach(me, loaded);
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
			Attach(m, l);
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
		int frozenCar = -1, leaverFrozen = -1;
		bool skipped = false;
		double quietUntil = 0.0;
		List<double> standInOff = new List<double>(), standInNow = new List<double>();
		while (race < end)
		{
			race += dt;
			net.Now = race;
			staller.Stalled = race >= StallFrom && race < StallTo;
			if (!helloLate.Room.IsHost && helloLive != null && race >= HelloAt)
			{
				Attach(helloLate, helloLive);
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
				Attach(late, TrafficLive.Build(seed, start, spawn.SX, spawn.SZ));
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
				RoomStandIns(m, l, race, race < quietUntil || (race >= StallFrom && race < StallTo + 5.0) ? null : standInOff, standInNow);
				if (m == helloLate && !skipped && race >= SkipAt)
				{
					skipped = true;
					l.SkipAhead(Skip);
					quietUntil = Math.Max(quietUntil, race + 20.0);
				}
				m.Room.Tick(race);
				l.WaitForNextDay();
				l.Advance(l.DayAt(race));
				CompareAtStep(m, l);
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
		int handed = 0, adopted = 0, statesIn = 0, refused = 0, hitsSent = 0, hitsCame = 0, hitsAstray = 0;
		foreach (RoomMachine m in all)
		{
			hitsSent += m.HitsSent;
			hitsCame += m.HitsCame;
			hitsAstray += m.HitsAstray;
			handed += m.Handed;
			adopted += m.Adopted;
			statesIn += m.StatesIn;
			refused += m.StatesRefused;
		}
		// States go only to machines with a player within TrafficRoom.StatesNear, so stand-ins (and hits on them) are fewer on some seeds; one
		// hit may land just after its car was handed on.
		Check(hitsSent >= 3 && hitsCame >= hitsSent - 2 && hitsAstray <= 1 + hitsCame / 10, "room hits", where + ": " + hitsSent + " hits on stand-ins sent, " + hitsCame + " came to a machine, " + hitsAstray + " to one without the car's body");
		Check(handed >= 5, "room hand-overs", where + ": only " + handed + " cars handed to a nearer player");
		// Ownership can be superseded inside catch-up before the destination has a game frame to adopt it.
		Check(adopted >= 5 && adopted >= handed - all.Count, "room taken up",
			where + ": " + handed + " cars handed on and " + adopted + " taken up");
		standInOff.Sort();
		double p95 = standInOff.Count > 0 ? standInOff[(int)(standInOff.Count * 0.95)] : 0.0, most = standInOff.Count > 0 ? standInOff[standInOff.Count - 1] : 0.0;
		Check(standInOff.Count > 1000, "room stand-ins", where + ": only " + standInOff.Count + " stand-in frames compared");
		Check(p95 < 15.0 && most < 60.0, "room stand-in place", where + ": stand-ins were " + p95.ToString("0.0") + " units from the sender at the playback timestamp (95th percentile; the most " + most.ToString("0.0") + ")");
		standInNow.Sort();
		double mostNow = standInNow.Count > 0 ? standInNow[standInNow.Count - 1] : 0.0;
		Check(mostNow < 60.0, "room stand-in distance", where + ": stand-in more than 60 units from the current simulation pose (" + mostNow.ToString("0.0") + ")");
		Console.WriteLine("  " + where + ": current-pose distance at most " + mostNow.ToString("0.0") + " units, including network and playback delay");
		Console.WriteLine("  " + where + ": built in " + buildMs.ToString("0") + " ms; " + minutes + " minutes, 5 machines: " + compared + " states compared with the host's, "
			+ parted + " parted; worst lag " + worstLag.ToString("0.00") + " s (" + worstLagWho + "); " + takes + " takes, " + lost + " lost to another machine's in the step; "
 + handed + " handed on, " + adopted + " taken up; " + statesIn + " stand-in states in (" + refused + " refused, " + net.Dropped + " lost), stand-ins off by "
			+ (standInOff.Count > 0 ? standInOff[standInOff.Count / 2] : 0.0).ToString("0.0") + " units (median), " + p95.ToString("0.0") + " (95%), " + most.ToString("0.0") + " (most); "
			+ hitsSent + " hits on stand-ins sent (" + hitsCame + " came, " + hitsAstray + " astray); "
			+ host.Room.Bundles + " bundles, " + host.Room.StatesSent + " states sent, " + host.Room.BundlesResent + " bundles sent again, "
			+ net.Messages + " messages (" + (net.Bytes / 1024) + " KB, the largest " + net.Largest + " bytes), " + host.Room.PiecesSent + " pieces from the host");
		// Bytes a second per machine, by kind (inputs, bundles, states, the rest), to the host and from it (the latter to each of 4).
		double secs = minutes * 60.0;
		string Rate(long b, int per) => (b / secs / per).ToString("0") + " B/s";
		long[] th = net.ToHostBytes, fh = net.FromHostBytes;
		Console.WriteLine("  " + where + ": a machine to the host: inputs " + Rate(th[1], 4) + ", states " + Rate(th[6], 4) + ", pieces " + Rate(th[15], 4)
			+ "; the host to a machine: bundles " + Rate(fh[2], 4) + ", states " + Rate(fh[6], 4) + ", pieces " + Rate(fh[15], 4) + ", whole states " + Rate(fh[4], 4));

		void Attach(RoomMachine machine, TrafficLive live)
		{
			machine.Room.Attach(live);
			// Catch each checkpoint even when a guest runs several buffered steps in one frame.
			var source = live.Source;
			live.Source = step =>
			{
				CompareAtStep(machine, live);
				return source(step);
			};
		}

		void CompareAtStep(RoomMachine machine, TrafficLive live)
		{
			long step = live.Steps;
			if (step <= 0 || step % TrafficRoom.KeepSteps != 0 || !seen.Add((machine.Id, step)))
				return;
			if (machine.Host)
				hostRaw[step] = Checkpoint(live);
			else if (hostRaw.TryGetValue(step, out byte[] expected))
			{
				compared++;
				int diff = FirstDiff(expected, Checkpoint(live));
				if (diff >= 0 && parted++ < 3)
					Check(false, "room in step", where + ": " + machine.Name + "'s state at step " + step +
						" differs from the host's from byte " + diff + " (" + TrafficState.PathAt(live, diff) + ")");
			}
		}

		static byte[] Checkpoint(TrafficLive live)
		{
			// Advance clears these diagnostic events at the end of each frame. A catch-up frame can
			// cross a checkpoint before it gets to that cleanup.
			List<Micro.Event> events = live.Mi.Events;
			if (events.Count == 0) return TrafficState.Raw(live);
			Micro.Event[] saved = events.ToArray();
			events.Clear();
			try { return TrafficState.Raw(live); }
			finally { events.AddRange(saved); }
		}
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
				if (m.Handing.Remove(c) && l.DriverOf(c) != 0UL)
				{
					m.Handed++;
				}
				else if (l.Mi.Agents[c] != null && l.DriverOf(c) != 0UL)
				{
					// Lost to another machine's take in the same step.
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
			if (!(m == leaver && race > 230.0) && !l.Handing(c))
			{
				// A player clearly nearer drives it from the next step (the game's rule).
				ulong to = l.HandTo(c, x, z);
				if (to != 0UL)
				{
					l.HandBody(c, to);
					m.Handing.Add(c);
				}
			}
		}
		foreach (int c in done)
		{
			m.Driving.Remove(c);
			m.History.Remove(c);
			m.Handing.Remove(c);
		}
		// A car handed here: taken up (as the game makes it a physics car from its stand-in).
		foreach (int c in l.Mi.Active)
		{
			Micro.Agent a = l.Mi.Agents[c];
			if (a != null && a.Driven && l.DriverOf(c) == m.Id && !m.Driving.ContainsKey(c) && !l.Taking(c) && !l.Giving(c))
			{
				m.Driving[c] = race;
				m.Adopted++;
				m.StandIns.Remove(c);
			}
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

	/// <summary>
	/// The stand-ins: this machine's bodies' states sent 15 times a second (unreliably), and each stand-in of another machine's car played
	/// against the sender's ground truth at the playback timestamp once it has played a second. Also watch for large differences from
	/// the current simulation even with playback delay. Exclude the settling period after a stall, join or clock skip.
	/// </summary>
	private static void RoomStandIns(RoomMachine m, TrafficLive l, double race, List<double> offs, List<double> now)
	{
		List<TrafficRoom.State> states = race >= m.NextStates ? new List<TrafficRoom.State>() : null;
		foreach (int c in m.Driving.Keys)
		{
			if (l.DriverOf(c) != m.Id || l.Mi.Agents[c] == null)
				continue;
			l.Mi.Pose(c, out double x, out double z, out double hx, out double hz);
			if (!m.History.TryGetValue(c, out BodyHistory history))
				m.History[c] = history = new BodyHistory();
			history.Add(race, x, z);
			if (states == null || !l.OtherPlayerWithin(x, z, TrafficRoom.StatesNear))
				continue;
			double v = l.Mi.Agents[c].V;
			states.Add(new TrafficRoom.State { Car = c, X = (float)x, Z = (float)z, Qw = 1f, Vx = (float)(hx * v), Vz = (float)(hz * v), Health = 100f, Flags = TrafficRoom.FlagAlive, Stamp = race });
		}
		if (states != null)
		{
			m.NextStates = race + 1.0 / 15.0;
			m.Room.SendStates(race, states);
		}
		List<int> gone = new List<int>();
		foreach (KeyValuePair<int, (TrafficRoom.Playback p, ulong from, double since)> kv in m.StandIns)
		{
			int c = kv.Key;
			if (!l.HasBodyOf(c, kv.Value.from) || l.Mi.Agents[c] == null)
			{
				gone.Add(c);
				continue;
			}
			if (!kv.Value.p.Sample(race, out TrafficRoom.State at) || race - kv.Value.since < 1.0 || race - kv.Value.p.LastCame > 0.5)
			{
				continue;
			}
			if (offs != null)
			{
				RoomMachine sender = m.All.Find(player => player.Id == kv.Value.from);
				if (sender.History.TryGetValue(c, out BodyHistory history) && history.At(at.Stamp, out double x, out double z))
					offs.Add(Distance(at, x, z));
				l.Mi.Pose(c, out double hereX, out double hereZ, out _, out _);
				now.Add(Distance(at, hereX, hereZ));
			}
			if (race >= m.NextHit)
			{
				// Now and then a hit on a stand-in, sent to the machine with its body.
				m.NextHit = race + 7.0;
				m.Room.Damage(kv.Value.from, c, 10f);
				m.HitsSent++;
			}
		}
		foreach (int c in gone)
		{
			m.StandIns.Remove(c);
		}

		static double Distance(TrafficRoom.State pose, double x, double z)
		{
			double dx = pose.X - x, dz = pose.Z - z;
			return Math.Sqrt(dx * dx + dz * dz);
		}
	}
}
