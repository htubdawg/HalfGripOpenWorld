using System;
using System.Collections.Generic;
using System.Linq;
using HalfGripOpenWorld;

/// <summary>
/// The guard rail's room (<see cref="RailRoom"/>) on pretend machines over a pretend network: each sender's messages in order, delayed
/// 1 to 8 ticks. Machines break panels at random (the same panel on two at once now and then), one joins late and says Hello, one
/// builds its world late (its inbox held), a message from another race arrives; at the end every machine must have the same broken
/// panels, each heard once, and none from the other race. Exits 1 on a failure.
///   dotnet run -c Release --project tools/railsim -- [seed]
/// </summary>
internal static class Program
{
	private const int Machines = 8, Panels = 3000, Ticks = 4000;

	private sealed class Net
	{
		internal readonly List<(int at, int from, int to, byte[] data)> Wire = new List<(int, int, int, byte[])>();
		internal readonly Dictionary<(int, int), int> Last = new Dictionary<(int, int), int>();
		internal Random Rand;
		internal int Now;

		internal void Send(int from, int to, byte[] data)
		{
			int at = Now + 1 + Rand.Next(8);
			// In order from each sender to each receiver, as Steam's reliable messages are.
			if (Last.TryGetValue((from, to), out int last) && at < last)
			{
				at = last;
			}
			Last[(from, to)] = at;
			Wire.Add((at, from, to, (byte[])data.Clone()));
		}
	}

	private sealed class Link : RailRoom.ILink
	{
		internal Net Net;
		internal int Me;
		internal Func<IEnumerable<int>> Present;

		public bool InRoom => true;

		public bool IsHost => Me == 0;

		public void ToHost(byte[] data)
		{
			Net.Send(Me, 0, data);
		}

		public void ToAll(byte[] data)
		{
			foreach (int m in Present())
			{
				if (m != Me)
				{
					Net.Send(Me, m, data);
				}
			}
		}

		public void ToOne(ulong to, byte[] data)
		{
			Net.Send(Me, (int)to, data);
		}
	}

	private static int Main(string[] args)
	{
		int seed = args.Length > 0 ? int.Parse(args[0]) : 1;
		int failures = 0;
		for (int s = seed; s < seed + 20; s++)
		{
			failures += Run(s);
		}
		Console.WriteLine(failures == 0 ? "railsim: all passed" : "railsim: " + failures + " failure(s)");
		return failures == 0 ? 0 : 1;
	}

	private static int Run(int seed)
	{
		Net net = new Net { Rand = new Random(seed) };
		const int race = 12345;
		RailRoom[] rooms = new RailRoom[Machines];
		int[] joinAt = new int[Machines];
		int[] buildAt = new int[Machines];
		joinAt[Machines - 1] = Ticks / 3; // joins late
		buildAt[Machines - 2] = Ticks / 2; // in the room, its world built late
		List<(int from, byte[] data)>[] inbox = new List<(int, byte[])>[Machines];
		int[] heardTwice = new int[Machines];
		HashSet<int> union = new HashSet<int>();
		IEnumerable<int> Present() => Enumerable.Range(0, Machines).Where(m => net.Now >= joinAt[m]);
		for (int m = 0; m < Machines; m++)
		{
			inbox[m] = new List<(int, byte[])>();
		}
		// Another race's message on its way to everyone: never taken.
		for (int m = 1; m < Machines; m++)
		{
			Link l = new Link { Net = net, Me = 0, Present = () => new[] { m } };
			new RailRoom(race + 1, l).Broke(Panels + 7, 1f, 2f, 3f);
		}
		for (net.Now = 0; net.Now < Ticks + 200; net.Now++)
		{
			for (int m = 0; m < Machines; m++)
			{
				if (rooms[m] == null && net.Now >= joinAt[m] && net.Now >= buildAt[m])
				{
					rooms[m] = new RailRoom(race, new Link { Net = net, Me = m, Present = Present });
					rooms[m].Hello();
				}
			}
			foreach ((int at, int from, int to, byte[] data) w in net.Wire.Where(w => w.at == net.Now).ToList())
			{
				if (net.Now >= joinAt[w.to])
				{
					inbox[w.to].Add((w.from, w.data));
				}
			}
			net.Wire.RemoveAll(w => w.at <= net.Now);
			for (int m = 0; m < Machines; m++)
			{
				if (rooms[m] == null)
				{
					continue;
				}
				foreach ((int from, byte[] data) in inbox[m])
				{
					rooms[m].Receive((ulong)from, data);
				}
				inbox[m].Clear();
				List<RailRoom.Break> fresh = rooms[m].TakeFresh();
				if (fresh != null)
				{
					heardTwice[m] += fresh.Count - fresh.Select(b => b.Index).Distinct().Count();
				}
				if (net.Now < Ticks && net.Rand.Next(60) == 0)
				{
					// A break here; now and then the same panel as another machine broke a moment ago.
					int p = net.Rand.Next(4) == 0 && union.Count > 0 ? union.ElementAt(net.Rand.Next(union.Count)) : net.Rand.Next(Panels);
					if (!rooms[m].IsBroken(p))
					{
						rooms[m].Broke(p, 0f, 6f, 0f);
						union.Add(p);
					}
				}
			}
		}
		int fails = 0;
		for (int m = 0; m < Machines; m++)
		{
			int missing = union.Count(p => !rooms[m].IsBroken(p));
			bool foreign = rooms[m].IsBroken(Panels + 7);
			if (missing > 0 || rooms[m].Count != union.Count || foreign || heardTwice[m] > 0)
			{
				Console.WriteLine("seed " + seed + ": machine " + m + " has " + rooms[m].Count + " of " + union.Count + " broken (" + missing + " missing)"
					+ (foreign ? ", one from another race" : "") + (heardTwice[m] > 0 ? ", " + heardTwice[m] + " heard twice" : ""));
				fails++;
			}
		}
		Console.WriteLine("seed " + seed + ": " + union.Count + " panels broken over " + Machines + " machines" + (fails == 0 ? ", all agree" : ""));
		return fails;
	}
}
