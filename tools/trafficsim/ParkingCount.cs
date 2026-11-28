using System;
using System.Collections.Generic;
using System.Linq;
using HalfGripOpenWorld;

// TRAFFICSIM_PARKING=1: the parking the world draws against the cars that need it. Per place: its lot's bays as drawn, the kerb spaces on
// its stretch (if its road has kerb parking), the meso's count (Destination.Spaces), and the most cars its plans have parked there at once
// over the day (Schedules.At every 2 day seconds, on empty roads). Homes: cars against their own spaces. Visits: the most at once.
internal static partial class Program
{
	private static void ParkingCount(int seed)
	{
		Schedules plans = Schedules.Build(seed);
		int nd = Traffic.Destinations.Count;
		int[] now = new int[nd], most = new int[nd];
		int visitsMost = 0, visitsNoKerbMost = 0, homesMost = 0;
		for (double t = 0.0; t < Traffic.DaySeconds; t += 2.0)
		{
			Array.Clear(now, 0, nd);
			int visits = 0, visitsNoKerb = 0, homes = 0;
			foreach (Schedules.Car c in plans.Cars)
			{
				if (c.Through)
				{
					continue;
				}
				Schedules.Where w = Schedules.At(c, t);
				if (w.State != Schedules.State.Parked)
				{
					continue;
				}
				Schedules.Stop st = c.Stops[w.Index];
				if (st.Kind == Schedules.StopKind.Place)
				{
					now[st.Dest]++;
				}
				else if (st.Kind == Schedules.StopKind.Visit)
				{
					visits++;
					Traffic.Anchor at = st.Host >= 0 ? Traffic.Households[st.Host].Home : st.At;
					visitsNoKerb += KerbOf(at.Edge) == 0 ? 1 : 0;
				}
				else if (st.Kind == Schedules.StopKind.Home)
				{
					homes++;
				}
			}
			for (int d = 0; d < nd; d++)
			{
				most[d] = Math.Max(most[d], now[d]);
			}
			visitsMost = Math.Max(visitsMost, visits);
			visitsNoKerbMost = Math.Max(visitsNoKerbMost, visitsNoKerb);
			homesMost = Math.Max(homesMost, homes);
		}
		// By place name, for the kinds with no lot: the most at once of every such stop at the place together (grouped as one car park would serve them).
		Dictionary<string, int> groupMost = new Dictionary<string, int>();
		Dictionary<string, int> groupNow = new Dictionary<string, int>();
		Dictionary<string, string> groupWhat = new Dictionary<string, string>();
		for (double t = 0.0; t < Traffic.DaySeconds; t += 2.0)
		{
			groupNow.Clear();
			foreach (Schedules.Car c in plans.Cars)
			{
				if (c.Through)
				{
					continue;
				}
				Schedules.Where w = Schedules.At(c, t);
				if (w.State != Schedules.State.Parked)
				{
					continue;
				}
				Schedules.Stop st = c.Stops[w.Index];
				if (st.Kind == Schedules.StopKind.Place && Traffic.Destinations[st.Dest].Lot < 0 && Traffic.Destinations[st.Dest].Kind != Traffic.DestinationKind.Edge)
				{
					string g = Traffic.Destinations[st.Dest].Name;
					groupNow[g] = groupNow.TryGetValue(g, out int n) ? n + 1 : 1;
				}
			}
			foreach (var kv in groupNow)
			{
				groupMost[kv.Key] = Math.Max(groupMost.TryGetValue(kv.Key, out int m) ? m : 0, kv.Value);
			}
		}
		for (int d = 0; d < nd; d++)
		{
			Traffic.Destination dest = Traffic.Destinations[d];
			if (dest.Lot < 0 && dest.Kind != Traffic.DestinationKind.Edge)
			{
				groupWhat.TryGetValue(dest.Name, out string was);
				groupWhat[dest.Name] = (was ?? "") + dest.Kind.ToString()[0];
			}
		}
		foreach (var kv in groupWhat.OrderBy(kv => kv.Key, StringComparer.Ordinal))
		{
			Console.WriteLine("    group " + kv.Key + ": " + (groupMost.TryGetValue(kv.Key, out int m) ? m : 0) + " at once; places " + kv.Value.Count(ch => ch == 'H') + " high street, " + kv.Value.Count(ch => ch == 'O') + " offices, " + kv.Value.Count(ch => ch == 'C') + " church");
		}
		foreach (Places.Place place in Places.All)
		{
			if (place.Kind == PlaceKind.Hamlet)
			{
				continue;
			}
			var parks = Town.Lots.Where(l => l.Kind == LotKind.CarPark && l.Place == place.Name).ToList();
			Console.WriteLine("    car parks at " + place.Name + ": " + parks.Count + " (" + string.Join(", ", parks.Select(l => TrafficParking.Usable(l) + " bays at " + l.X.ToString("0") + ", " + l.Z.ToString("0") + " " + (l.X - place.X < 0 ? "" : "+") + Math.Sqrt((l.X - place.X) * (l.X - place.X) + (l.Z - place.Z) * (l.Z - place.Z)).ToString("0") + " from the middle on a " + Network.Roads[l.Road].Kind)) + ")");
		}
		foreach (string at in (Environment.GetEnvironmentVariable("TRAFFICSIM_PARKING_AT") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
		{
			string[] xz = at.Split(',');
			double qx = double.Parse(xz[0]), qz = double.Parse(xz[1]);
			for (int e = 0; e < Traffic.Edges.Count; e++)
			{
				Traffic.Edge ed = Traffic.Edges[e];
				Network.Road rd = Network.Roads[ed.Road];
				for (double ss = Math.Min(ed.Sa, ed.Sb); ss <= Math.Max(ed.Sa, ed.Sb); ss += 4.0)
				{
					Traffic.At(rd, ss, out double ex, out double ez, out double _);
					if ((ex - qx) * (ex - qx) + (ez - qz) * (ez - qz) < 30.0 * 30.0)
					{
						for (int nn = 0; nn < Traffic.Nodes.Count; nn++)
						{
							double ndx = Traffic.Nodes[nn].X - qx, ndz = Traffic.Nodes[nn].Z - qz;
							if (ndx * ndx + ndz * ndz < 150.0 * 150.0)
							{
								Console.WriteLine("    node " + nn + " at " + Traffic.Nodes[nn].X.ToString("0") + ", " + Traffic.Nodes[nn].Z.ToString("0") + " box " + Traffic.Nodes[nn].Box.ToString("0") + " links " + string.Join(",", Traffic.Links[nn].Select(l => l + ":" + Network.Roads[Traffic.Edges[l].Road].Kind)));
							}
						}
						Console.WriteLine("    near " + at + ": edge " + e + " road " + ed.Road + " " + rd.Kind + " length " + ed.Length.ToString("0") + ", node A " + ed.A + " (" + Traffic.Links[ed.A].Count + " stretches) node B " + ed.B + " (" + Traffic.Links[ed.B].Count + " stretches)");
						break;
					}
				}
			}
		}
		Dictionary<string, int> notKept = new Dictionary<string, int>();
		foreach (var kv in Traffic.NotKept)
		{
			Traffic.Household hh = Traffic.Households[kv.Key];
			string key = (hh.Place >= 0 ? Places.All[hh.Place].Name : "country") + " " + hh.Kind + " on " + Network.Roads[Traffic.Edges[hh.Home.Edge].Road].Kind;
			notKept[key] = (notKept.TryGetValue(key, out int n) ? n : 0) + kv.Value;
		}
		foreach (var kv in notKept.OrderByDescending(kv => kv.Value))
		{
			Console.WriteLine("    not kept: " + kv.Value + " " + kv.Key);
		}
		Dictionary<string, int> terr = new Dictionary<string, int>();
		var plotList = new List<Plots.Plot>();
		for (int r = 0; r < Network.Roads.Count; r++)
		{
			Network.Road rd = Network.Roads[r];
			for (int i = 0; i + 1 < rd.Count; i++)
			{
				plotList.Clear();
				Plots.Along(r, rd, i, plotList);
				foreach (Plots.Plot pl in plotList)
				{
					if (pl.Terrace && !pl.Towers && Plots.Fits(pl))
					{
						string key = pl.Place.Name + " " + rd.Kind;
						terr[key] = (terr.TryGetValue(key, out int n) ? n : 0) + 1;
					}
				}
			}
		}
		foreach (var kv in terr.OrderBy(kv => kv.Key, StringComparer.Ordinal))
		{
			Console.WriteLine("    terraces: " + kv.Value + " " + kv.Key);
		}
		Console.WriteLine("parking, seed " + seed + (plans.Weekend ? " (a weekend day)" : " (a weekday)") + ": by kind of place, places / drawn lot bays / kerb spaces on their stretch / the meso's count / the most cars there at once (summed over places) / places where more cars come at once than lot and kerb hold, and the cars over");
		List<(int bays, int kerb, int meso, int most)> rows = new List<(int, int, int, int)>();
		var lot = new List<(double u, double v, double nu, double nv)>();
		foreach (Traffic.DestinationKind kind in Enum.GetValues(typeof(Traffic.DestinationKind)))
		{
			int count = 0, bays = 0, kerb = 0, meso = 0, peak = 0, short_ = 0, over = 0;
			for (int d = 0; d < nd; d++)
			{
				Traffic.Destination dest = Traffic.Destinations[d];
				if (dest.Kind != kind)
				{
					continue;
				}
				count++;
				int b = 0;
				if (dest.Lot >= 0)
				{
					TrafficParking.Spaces(Town.Lots[dest.Lot], lot);
					b = lot.Count;
				}
				int k = KerbOf(dest.At.Edge);
				bays += b;
				kerb += k;
				meso += dest.Spaces;
				peak += most[d];
				if (most[d] > b + k)
				{
					short_++;
					over += most[d] - b - k;
				}
			}
			if (count > 0)
			{
				Console.WriteLine("    " + kind + ": " + count + " / " + bays + " / " + kerb + " / " + meso + " / " + peak + " / " + short_ + " short by " + over);
			}
		}
		int own = 0, kerbHome = 0, none = 0, cars = 0;
		TrafficParking p = new TrafficParking(plans.Cars.ToArray());
		Console.WriteLine("    homes: " + Traffic.Households.Count + " households, " + plans.Cars.Count(c => !c.Through) + " cars; " + p.OwnSpaces + " with their own space, " + p.KerbHomes + " at the kerb by the door, " + p.RoundTheBack + " with none (round the back); the most at home at once " + homesMost);
		// The cars with no space at home, by the kind of home, its road's kind, and which of its household's cars it is.
		Dictionary<string, int> noneBy = new Dictionary<string, int>();
		Schedules.Car[] all = plans.Cars.ToArray();
		for (int c = 0; c < all.Length; c++)
		{
			if (all[c].Household < 0 || !p.HomeOf(c).Away)
			{
				continue;
			}
			Traffic.Household hh = Traffic.Households[all[c].Household];
			string key = hh.Kind + " on " + Network.Roads[Traffic.Edges[hh.Home.Edge].Road].Kind + ", car " + all[c].Index;
			if (Environment.GetEnvironmentVariable("TRAFFICSIM_PARKING_PLACE") == "1")
			{
				key = (hh.Place >= 0 ? Places.All[hh.Place].Name : "country") + " " + hh.Kind + " on " + Network.Roads[Traffic.Edges[hh.Home.Edge].Road].Kind;
			}
			noneBy[key] = noneBy.TryGetValue(key, out int n) ? n + 1 : 1;
		}
		foreach (var kv in noneBy.OrderByDescending(kv => kv.Value))
		{
			Console.WriteLine("      none at home: " + kv.Value + " " + kv.Key);
		}
		Console.WriteLine("    visits: the most parked at once " + visitsMost + ", " + visitsNoKerbMost + " of them at a home whose road has no kerb parking");
	}

	/// <summary>Kerb spaces (both sides, at the kerb pitch) on a stretch whose road has kerb parking; 0 otherwise.</summary>
	private static int KerbOf(int edge)
	{
		if (edge < 0 || edge >= Traffic.Edges.Count)
		{
			return 0;
		}
		Traffic.Edge e = Traffic.Edges[edge];
		RoadKind kind = Network.Roads[e.Road].Kind;
		if (kind != RoadKind.Secondary && kind != RoadKind.Street)
		{
			return 0;
		}
		double len = Math.Abs(e.Sb - e.Sa) - Traffic.Nodes[e.A].Box - Traffic.Nodes[e.B].Box - TrafficParking.KerbSpacing;
		return len <= 0.0 ? 0 : 2 * ((int)(len / TrafficParking.KerbSpacing) + 1);
	}
}
