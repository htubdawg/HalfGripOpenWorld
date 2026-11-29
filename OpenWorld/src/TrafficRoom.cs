using System;
using System.Collections.Generic;
using System.IO;

namespace HalfGripOpenWorld
{
	/// <summary>
	/// The traffic of a race in a room, in lockstep (the rework's phase 6, <c>docs/TRAFFIC_REWORK.md</c> §4 Rooms): every machine runs the
	/// whole simulation (<see cref="TrafficLive"/>, pure and deterministic) from the same inputs, and the room's host settles the inputs.
	///
	/// <para>Each machine sends the host its inputs (<see cref="TrafficLive.Inputs"/>: its player's place and car, its loose cars' bodies, the
	/// changes its game made and its physics cars' readings, <see cref="TrafficLive.TakeOutgoing"/>) a few times a step. The host closes each
	/// step's bundle as the step is due on its clock, with whatever has come (a late input goes into the next; a machine not heard from is
	/// held where it was last heard), sends it to everybody and applies it itself, read back from the bytes it sent so its numbers are the
	/// others' to the last bit. Another machine runs a step only on the host's bundle for it, a little behind the host. Who drives a physics
	/// car is settled in the simulation itself (the first take in a step wins, <see cref="TrafficLive.DriverOf"/>), so the same everywhere.</para>
	///
	/// <para>Every <see cref="HashEvery"/> steps the bundle carries a hash of the host's state before it (<see cref="TrafficLive.Hash"/>); a
	/// machine whose own differs is out of step and asks for the whole state again. A machine whose traffic is built (or built late) says
	/// Hello with the step it is at: the host sends the bundles since then if it still has them, else its whole state
	/// (<see cref="TrafficState"/>) at the step it is at, and the bundles from there come as to everybody. A machine leaving: the host puts a
	/// <see cref="TrafficLive.Input.Left"/> in the next bundle (its bodies given back, its held cars let go). The room's host never changes
	/// (the room ends when it leaves).</para>
	///
	/// <para>Messages larger than one reliable message (<see cref="MostReliable"/>) go in pieces. Messages come in order from each sender
	/// (Steam's reliable messages). No Unity types: <c>tools/trafficsim</c>'s room check drives it on pretend machines over a pretend network.</para>
	/// </summary>
	internal sealed class TrafficRoom
	{
		/// <summary>The first byte of every traffic message (never an <see cref="EventRoom.Version"/> nor <see cref="DeerRoom.Tag"/>).</summary>
		internal const byte Tag = 0x7B;

		/// <summary>The messages' layout. Raise it with any change to what they carry.</summary>
		internal const byte Version = 1;

		/// <summary>The most bytes in one reliable message (HalfGripTools' limit, as the old room's).</summary>
		internal const int MostReliable = 3800;

		/// <summary>How often the host's bundle carries its state's hash (steps: 5 s of the race).</summary>
		internal const int HashEvery = 20;

		/// <summary>How many past bundles the host keeps for a machine catching up (steps: a minute of the race).</summary>
		internal const int KeepSteps = 240;

		/// <summary>How often a machine sends its inputs with no change to send (seconds of its own clock): twice a step.</summary>
		internal const double SendEvery = Meso.Step * 0.5;

		private enum Msg : byte
		{
			/// <summary>A machine's inputs, to the host.</summary>
			Inputs = 1,
			/// <summary>A step's bundle, from the host.</summary>
			Bundle = 2,
			/// <summary>A machine's traffic is ready at a step (-1: out of step, send the state), to the host.</summary>
			Hello = 3,
			/// <summary>The host's whole traffic at a step, to one machine.</summary>
			State = 4,
			/// <summary>A piece of a message too big for one.</summary>
			Piece = 5,
		}

		/// <summary>How the room's messages go (the game's network, or a pretend one).</summary>
		internal interface ILink
		{
			/// <summary>This machine settles (the room's host, or alone).</summary>
			bool IsHost { get; }

			/// <summary>This machine's id in the room (never 0).</summary>
			ulong Local { get; }

			void ToHost(byte[] data);

			void ToAll(byte[] data);

			void ToOne(ulong to, byte[] data);
		}

		private readonly ILink link;
		private TrafficLive live;

		/// <summary>The host: machines in the bundles' order (this one first), the inputs come from each since the last bundle, the last heard.</summary>
		private readonly List<ulong> order = new List<ulong>();
		private readonly Dictionary<ulong, TrafficLive.Inputs> came = new Dictionary<ulong, TrafficLive.Inputs>();
		private readonly Dictionary<ulong, TrafficLive.Inputs> heard = new Dictionary<ulong, TrafficLive.Inputs>();
		private readonly List<ulong> left = new List<ulong>();
		private readonly HashSet<ulong> gone = new HashSet<ulong>();
		private readonly Dictionary<long, byte[]> sent = new Dictionary<long, byte[]>();

		/// <summary>Another machine: the host's bundles come and not yet run, and whether it waits for the host's state.</summary>
		private readonly Dictionary<long, (TrafficLive.Bundle b, bool hasHash, ulong hash)> bundles = new Dictionary<long, (TrafficLive.Bundle, bool, ulong)>();
		private bool awaitingState;
		private double lastSent = double.NegativeInfinity;

		/// <summary>Pieces of messages being put back together, by sender and message.</summary>
		private readonly Dictionary<(ulong from, int id), byte[][]> pieces = new Dictionary<(ulong, int), byte[][]>();
		private int nextPieceId;

		/// <summary>
		/// The host's state came (another machine: as it joined, or found out of step) at the step given: the caller loads it
		/// (<see cref="TrafficState.Load"/>, a worker's job in the game) and gives the loaded traffic to <see cref="Attach"/>.
		/// </summary>
		internal Action<long, byte[]> StateCame;

		/// <summary>For the log and trafficsim: bundles closed (host) or run, states sent, times found out of step, pieces sent.</summary>
		internal int Bundles, StatesSent, OutOfStep, PiecesSent, BundlesResent;

		internal TrafficRoom(ILink link)
		{
			this.link = link;
		}

		internal bool IsHost => link.IsHost;

		/// <summary>The traffic this room runs (null before it is built or while a state is loading).</summary>
		internal TrafficLive Live => live;

		/// <summary>Whether this machine waits for the host's state (its traffic stands still meanwhile).</summary>
		internal bool AwaitingState => awaitingState;

		/// <summary>How many of the host's bundles have come and wait to be run (another machine).</summary>
		internal int BundlesWaiting => bundles.Count;

		/// <summary>
		/// The room's traffic from now on (built at the race's start, or loaded from the host's state): the host's paced by its clock and closing
		/// a bundle for each step, another machine's run on the host's bundles, and the host told where it is.
		/// </summary>
		internal void Attach(TrafficLive l)
		{
			live = l;
			live.Local = link.Local;
			if (link.IsHost)
			{
				live.Leads = true;
				live.Source = Close;
				if (!order.Contains(link.Local))
				{
					order.Insert(0, link.Local);
				}
				return;
			}
			live.Leads = false;
			live.Source = Next;
			awaitingState = false;
			List<long> old = new List<long>();
			foreach (long s in bundles.Keys)
			{
				if (s < live.Steps)
				{
					old.Add(s);
				}
			}
			foreach (long s in old)
			{
				bundles.Remove(s);
			}
			Send(link.ToHost, Hello(live.Steps));
		}

		/// <summary>The traffic let go (the race over): nothing runs or is sent.</summary>
		internal void Detach()
		{
			if (live != null)
			{
				live.Source = null;
				live.Leads = false;
			}
			live = null;
		}

		/// <summary>
		/// Each frame, before the traffic steps: another machine sends its inputs to the host (at once if its game made a change, else every
		/// <see cref="SendEvery"/> of its clock <paramref name="now"/>, seconds).
		/// </summary>
		internal void Tick(double now)
		{
			if (live == null || link.IsHost || awaitingState)
			{
				return;
			}
			if (live.ChangesQueued == 0 && now - lastSent < SendEvery && now >= lastSent)
			{
				return;
			}
			lastSent = now;
			TrafficLive.Inputs o = live.TakeOutgoing();
			using (MemoryStream m = new MemoryStream(256))
			using (BinaryWriter w = new BinaryWriter(m))
			{
				Head(w, Msg.Inputs);
				w.Write(live.Steps);
				WriteInputs(w, o);
				w.Flush();
				Send(link.ToHost, m.ToArray());
			}
		}

		/// <summary>The host: machine <paramref name="id"/> left the room; its bodies are given back and its held cars let go in the next bundle.</summary>
		internal void PlayerLeft(ulong id)
		{
			if (!link.IsHost || id == link.Local)
			{
				return;
			}
			order.Remove(id);
			came.Remove(id);
			heard.Remove(id);
			gone.Add(id);
			if (!left.Contains(id))
			{
				left.Add(id);
			}
		}

		/// <summary>The host: machine <paramref name="id"/> joined the room (again): its messages count from now on.</summary>
		internal void PlayerJoined(ulong id)
		{
			gone.Remove(id);
		}

		// ---- the host --------------------------------------------------------------------------------------------------------

		/// <summary>
		/// The host's bundle for step <paramref name="step"/>, closed as the step is due: its own inputs first (with any machines that left),
		/// then every machine's come since the last (or as last heard); sent to everybody and applied here as read back from the bytes.
		/// </summary>
		private TrafficLive.Bundle Close(long step)
		{
			TrafficLive.Bundle b = new TrafficLive.Bundle { Step = step };
			TrafficLive.Inputs own = live.TakeOutgoing();
			if (left.Count > 0)
			{
				List<TrafficLive.Change> leaving = new List<TrafficLive.Change>();
				foreach (ulong id in left)
				{
					leaving.Add(new TrafficLive.Change { What = TrafficLive.Input.Left, Car = -1, Who = id });
				}
				own.Changes.InsertRange(0, leaving);
				left.Clear();
			}
			b.Machines.Add(own);
			foreach (ulong id in order)
			{
				if (id == link.Local)
				{
					continue;
				}
				if (came.TryGetValue(id, out TrafficLive.Inputs got))
				{
					b.Machines.Add(got);
					heard[id] = got;
				}
				else if (heard.TryGetValue(id, out TrafficLive.Inputs last))
				{
					// Not heard since the last bundle (stalled, or its messages late): its player held where it was last heard.
					TrafficLive.Inputs held = new TrafficLive.Inputs { From = id, HasPlayer = last.HasPlayer, PX = last.PX, PZ = last.PZ, HasBody = last.HasBody, Body = last.Body };
					held.Others.AddRange(last.Others);
					b.Machines.Add(held);
				}
			}
			came.Clear();
			bool hasHash = step % HashEvery == 0;
			ulong hash = hasHash ? live.Hash() : 0UL;
			byte[] data = WriteBundle(b, hasHash, hash);
			sent[step] = data;
			sent.Remove(step - KeepSteps);
			Send(link.ToAll, data);
			Bundles++;
			// Applied as every other machine reads it (floats as sent).
			ReadBundle(data, out TrafficLive.Bundle back, out _, out _);
			return back;
		}

		/// <summary>The host: machine <paramref name="from"/>'s traffic is ready at step <paramref name="at"/> (-1: out of step).</summary>
		private void HelloFrom(ulong from, long at)
		{
			if (gone.Contains(from))
			{
				return;
			}
			if (!order.Contains(from))
			{
				order.Add(from);
			}
			if (live == null)
			{
				return;
			}
			long now = live.Steps;
			if (at >= 0 && at <= now && (at == now || sent.ContainsKey(at)))
			{
				bool all = true;
				for (long s = at; s < now; s++)
				{
					all &= sent.ContainsKey(s);
				}
				if (all)
				{
					for (long s = at; s < now; s++)
					{
						Send(d => link.ToOne(from, d), sent[s]);
						BundlesResent++;
					}
					return;
				}
			}
			byte[] state = TrafficState.Save(live);
			using (MemoryStream m = new MemoryStream(state.Length + 16))
			using (BinaryWriter w = new BinaryWriter(m))
			{
				Head(w, Msg.State);
				w.Write(now);
				w.Write(state.Length);
				w.Write(state);
				w.Flush();
				Send(d => link.ToOne(from, d), m.ToArray());
			}
			StatesSent++;
		}

		/// <summary>The host: machine <paramref name="from"/>'s inputs, merged with any come since the last bundle (the changes in order, the latest place and readings).</summary>
		private void InputsFrom(ulong from, TrafficLive.Inputs i)
		{
			if (gone.Contains(from))
			{
				return;
			}
			if (!order.Contains(from))
			{
				order.Add(from);
			}
			i.From = from;
			if (!came.TryGetValue(from, out TrafficLive.Inputs had))
			{
				came[from] = i;
				return;
			}
			had.HasPlayer = i.HasPlayer;
			had.PX = i.PX;
			had.PZ = i.PZ;
			had.HasBody = i.HasBody;
			had.Body = i.Body;
			had.Others.Clear();
			had.Others.AddRange(i.Others);
			had.Changes.AddRange(i.Changes);
			foreach (TrafficLive.CarRead r in i.Reads)
			{
				int k = had.Reads.FindIndex(x => x.Car == r.Car);
				if (k >= 0)
				{
					had.Reads[k] = r;
				}
				else
				{
					had.Reads.Add(r);
				}
			}
		}

		// ---- another machine -------------------------------------------------------------------------------------------------

		/// <summary>
		/// Another machine's bundle for step <paramref name="step"/>, if the host's has come; null (the traffic waits) if not, or if the state
		/// before it differs from the host's (out of step: the host's whole state asked for).
		/// </summary>
		private TrafficLive.Bundle Next(long step)
		{
			if (awaitingState || !bundles.TryGetValue(step, out var got))
			{
				return null;
			}
			if (got.hasHash && live.Hash() != got.hash)
			{
				OutOfStep++;
				awaitingState = true;
				Send(link.ToHost, Hello(-1));
				return null;
			}
			bundles.Remove(step);
			Bundles++;
			return got.b;
		}

		// ---- messages --------------------------------------------------------------------------------------------------------

		/// <summary>A traffic message from another machine (or from the host to itself, alone in a room never).</summary>
		internal void Receive(ulong from, byte[] data)
		{
			if (data == null || data.Length < 3 || data[0] != Tag || data[1] != Version)
			{
				return;
			}
			try
			{
				if ((Msg)data[2] == Msg.Piece)
				{
					data = Piece(from, data);
					if (data == null)
					{
						return;
					}
				}
				using (MemoryStream m = new MemoryStream(data, 3, data.Length - 3))
				using (BinaryReader r = new BinaryReader(m))
				{
					switch ((Msg)data[2])
					{
						case Msg.Inputs:
							if (link.IsHost)
							{
								r.ReadInt64();
								InputsFrom(from, ReadInputs(r));
							}
							return;
						case Msg.Hello:
							if (link.IsHost)
							{
								HelloFrom(from, r.ReadInt64());
							}
							return;
						case Msg.Bundle:
							if (!link.IsHost)
							{
								ReadBundle(data, out TrafficLive.Bundle b, out bool hasHash, out ulong hash);
								if (live == null || b.Step >= live.Steps)
								{
									bundles[b.Step] = (b, hasHash, hash);
								}
							}
							return;
						case Msg.State:
							if (!link.IsHost)
							{
								long at = r.ReadInt64();
								byte[] state = r.ReadBytes(r.ReadInt32());
								awaitingState = true;
								if (live != null)
								{
									live.Source = null;
								}
								live = null;
								List<long> old = new List<long>();
								foreach (long s in bundles.Keys)
								{
									if (s < at)
									{
										old.Add(s);
									}
								}
								foreach (long s in old)
								{
									bundles.Remove(s);
								}
								StateCame?.Invoke(at, state);
							}
							return;
					}
				}
			}
			catch (Exception e) when (e is EndOfStreamException || e is InvalidDataException || e is ArgumentException)
			{
				// A broken message: dropped (a version mismatch never reaches here, the room checks it).
			}
		}

		/// <summary>Sends <paramref name="data"/> one way, in pieces if it is too big for one message.</summary>
		private void Send(Action<byte[]> how, byte[] data)
		{
			if (data.Length <= MostReliable)
			{
				how(data);
				return;
			}
			const int Head = 3 + 4 + 2 + 2;
			int each = MostReliable - Head;
			int count = (data.Length + each - 1) / each;
			int id = nextPieceId++;
			for (int k = 0; k < count; k++)
			{
				int from = k * each, n = Math.Min(each, data.Length - from);
				byte[] p = new byte[Head + n];
				p[0] = Tag;
				p[1] = Version;
				p[2] = (byte)Msg.Piece;
				BitConverter.GetBytes(id).CopyTo(p, 3);
				BitConverter.GetBytes((ushort)k).CopyTo(p, 7);
				BitConverter.GetBytes((ushort)count).CopyTo(p, 9);
				Array.Copy(data, from, p, Head, n);
				how(p);
				PiecesSent++;
			}
		}

		/// <summary>A piece put with the others of its message; the whole message once every piece has come.</summary>
		private byte[] Piece(ulong from, byte[] p)
		{
			if (p.Length < 11)
			{
				return null;
			}
			int id = BitConverter.ToInt32(p, 3);
			int k = BitConverter.ToUInt16(p, 7), count = BitConverter.ToUInt16(p, 9);
			if (count == 0 || k >= count)
			{
				return null;
			}
			if (!pieces.TryGetValue((from, id), out byte[][] got) || got.Length != count)
			{
				got = new byte[count][];
				pieces[(from, id)] = got;
			}
			byte[] part = new byte[p.Length - 11];
			Array.Copy(p, 11, part, 0, part.Length);
			got[k] = part;
			int total = 0;
			foreach (byte[] g in got)
			{
				if (g == null)
				{
					return null;
				}
				total += g.Length;
			}
			pieces.Remove((from, id));
			byte[] whole = new byte[total];
			int at = 0;
			foreach (byte[] g in got)
			{
				Array.Copy(g, 0, whole, at, g.Length);
				at += g.Length;
			}
			return whole.Length >= 3 && whole[0] == Tag && whole[1] == Version && (Msg)whole[2] != Msg.Piece ? whole : null;
		}

		private static void Head(BinaryWriter w, Msg type)
		{
			w.Write(Tag);
			w.Write(Version);
			w.Write((byte)type);
		}

		private static byte[] Hello(long at)
		{
			using (MemoryStream m = new MemoryStream(16))
			using (BinaryWriter w = new BinaryWriter(m))
			{
				Head(w, Msg.Hello);
				w.Write(at);
				w.Flush();
				return m.ToArray();
			}
		}

		private static byte[] WriteBundle(TrafficLive.Bundle b, bool hasHash, ulong hash)
		{
			using (MemoryStream m = new MemoryStream(256))
			using (BinaryWriter w = new BinaryWriter(m))
			{
				Head(w, Msg.Bundle);
				w.Write(b.Step);
				w.Write(hasHash);
				w.Write(hash);
				w.Write((ushort)b.Machines.Count);
				foreach (TrafficLive.Inputs i in b.Machines)
				{
					WriteInputs(w, i);
				}
				w.Flush();
				return m.ToArray();
			}
		}

		private static void ReadBundle(byte[] data, out TrafficLive.Bundle b, out bool hasHash, out ulong hash)
		{
			using (MemoryStream m = new MemoryStream(data, 3, data.Length - 3))
			using (BinaryReader r = new BinaryReader(m))
			{
				b = new TrafficLive.Bundle { Step = r.ReadInt64() };
				hasHash = r.ReadBoolean();
				hash = r.ReadUInt64();
				int n = r.ReadUInt16();
				for (int k = 0; k < n; k++)
				{
					b.Machines.Add(ReadInputs(r));
				}
			}
		}

		private static void WriteInputs(BinaryWriter w, TrafficLive.Inputs i)
		{
			w.Write(i.From);
			w.Write((byte)((i.HasPlayer ? 1 : 0) | (i.HasBody ? 2 : 0)));
			if (i.HasPlayer)
			{
				w.Write((float)i.PX);
				w.Write((float)i.PZ);
			}
			if (i.HasBody)
			{
				WriteBody(w, i.Body);
			}
			w.Write((ushort)i.Others.Count);
			foreach (Micro.Body o in i.Others)
			{
				WriteBody(w, o);
			}
			w.Write((ushort)i.Changes.Count);
			foreach (TrafficLive.Change c in i.Changes)
			{
				w.Write((byte)c.What);
				w.Write(c.Car);
				w.Write(c.Flag);
				switch (c.What)
				{
					case TrafficLive.Input.Take:
						WriteReading(w, c.Reading);
						break;
					case TrafficLive.Input.Give:
						w.Write((float)c.X);
						w.Write((float)c.Z);
						break;
					case TrafficLive.Input.Freeze:
						w.Write(c.At);
						break;
					case TrafficLive.Input.WindBack:
					case TrafficLive.Input.Skip:
						w.Write(c.Seconds);
						break;
					case TrafficLive.Input.Left:
						w.Write(c.Who);
						break;
				}
			}
			w.Write((ushort)i.Reads.Count);
			foreach (TrafficLive.CarRead r in i.Reads)
			{
				w.Write(r.Car);
				WriteReading(w, r.R);
			}
		}

		private static TrafficLive.Inputs ReadInputs(BinaryReader r)
		{
			TrafficLive.Inputs i = new TrafficLive.Inputs { From = r.ReadUInt64() };
			byte flags = r.ReadByte();
			i.HasPlayer = (flags & 1) != 0;
			i.HasBody = (flags & 2) != 0;
			if (i.HasPlayer)
			{
				i.PX = r.ReadSingle();
				i.PZ = r.ReadSingle();
			}
			if (i.HasBody)
			{
				i.Body = ReadBody(r);
			}
			int n = r.ReadUInt16();
			for (int k = 0; k < n; k++)
			{
				i.Others.Add(ReadBody(r));
			}
			n = r.ReadUInt16();
			for (int k = 0; k < n; k++)
			{
				byte what = r.ReadByte();
				if (what > (byte)TrafficLive.Input.Left)
				{
					throw new InvalidDataException("TrafficRoom: an unknown change");
				}
				TrafficLive.Change c = new TrafficLive.Change { What = (TrafficLive.Input)what, Car = r.ReadInt32(), Flag = r.ReadBoolean(), At = double.NaN };
				switch (c.What)
				{
					case TrafficLive.Input.Take:
						c.Reading = ReadReading(r);
						break;
					case TrafficLive.Input.Give:
						c.X = r.ReadSingle();
						c.Z = r.ReadSingle();
						break;
					case TrafficLive.Input.Freeze:
						c.At = r.ReadDouble();
						break;
					case TrafficLive.Input.WindBack:
					case TrafficLive.Input.Skip:
						c.Seconds = r.ReadDouble();
						break;
					case TrafficLive.Input.Left:
						c.Who = r.ReadUInt64();
						break;
				}
				i.Changes.Add(c);
			}
			n = r.ReadUInt16();
			for (int k = 0; k < n; k++)
			{
				i.Reads.Add(new TrafficLive.CarRead { Car = r.ReadInt32(), R = ReadReading(r) });
			}
			return i;
		}

		private static void WriteBody(BinaryWriter w, Micro.Body b)
		{
			w.Write((float)b.X);
			w.Write((float)b.Z);
			w.Write((float)b.Hx);
			w.Write((float)b.Hz);
			w.Write((float)b.Vx);
			w.Write((float)b.Vz);
			w.Write((float)b.HalfLong);
			w.Write((float)b.HalfWide);
		}

		private static Micro.Body ReadBody(BinaryReader r)
		{
			return new Micro.Body { X = r.ReadSingle(), Z = r.ReadSingle(), Hx = r.ReadSingle(), Hz = r.ReadSingle(), Vx = r.ReadSingle(), Vz = r.ReadSingle(), HalfLong = r.ReadSingle(), HalfWide = r.ReadSingle() };
		}

		private static void WriteReading(BinaryWriter w, Micro.Reading g)
		{
			w.Write((float)g.X);
			w.Write((float)g.Z);
			w.Write((float)g.Hx);
			w.Write((float)g.Hz);
			w.Write((float)g.Vx);
			w.Write((float)g.Vz);
			w.Write(g.At);
			w.Write(g.Upright);
		}

		private static Micro.Reading ReadReading(BinaryReader r)
		{
			return new Micro.Reading { X = r.ReadSingle(), Z = r.ReadSingle(), Hx = r.ReadSingle(), Hz = r.ReadSingle(), Vx = r.ReadSingle(), Vz = r.ReadSingle(), At = r.ReadDouble(), Upright = r.ReadBoolean() };
		}

		// ---- the network's thread ----------------------------------------------------------------------------------

		/// <summary>Traffic messages come on the network's own thread or the main one: held here until the room reads them each frame.</summary>
		private static readonly List<(ulong from, byte[] data)> inbox = new List<(ulong, byte[])>();

		/// <summary>The most messages held unread (a state comes in a few hundred pieces): the oldest go.</summary>
		private const int InboxMost = 8192;

		internal static void Received(ulong from, byte[] data)
		{
			lock (inbox)
			{
				if (inbox.Count >= InboxMost)
				{
					inbox.RemoveAt(0);
				}
				inbox.Add((from, data));
			}
		}

		/// <summary>Players joining and leaving the room, held as the messages are (the network's events), read with them.</summary>
		private static readonly List<(ulong id, bool joined)> playerEvents = new List<(ulong, bool)>();

		internal static void PlayerEvent(ulong id, bool joined)
		{
			lock (inbox)
			{
				if (playerEvents.Count < 256)
				{
					playerEvents.Add((id, joined));
				}
			}
		}

		/// <summary>The players joined and left since the last call, in order (null if none).</summary>
		internal static List<(ulong id, bool joined)> TakePlayerEvents()
		{
			lock (inbox)
			{
				if (playerEvents.Count == 0)
				{
					return null;
				}
				List<(ulong, bool)> list = new List<(ulong, bool)>(playerEvents);
				playerEvents.Clear();
				return list;
			}
		}

		/// <summary>Everything held dropped (a race over: the next one's room starts afresh).</summary>
		internal static void DropAll()
		{
			lock (inbox)
			{
				inbox.Clear();
				playerEvents.Clear();
			}
		}

		/// <summary>The messages come since the last call, in the order they came (null if none).</summary>
		internal static List<(ulong from, byte[] data)> Take()
		{
			lock (inbox)
			{
				if (inbox.Count == 0)
				{
					return null;
				}
				List<(ulong, byte[])> list = new List<(ulong, byte[])>(inbox);
				inbox.Clear();
				return list;
			}
		}
	}
}
