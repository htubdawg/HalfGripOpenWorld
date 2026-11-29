using System;
using System.Collections.Generic;

namespace HalfGripOpenWorld
{
	/// <summary>
	/// Part of <see cref="TrafficLive"/>: every change the game makes to the traffic from outside (the rework's phase 6, <c>docs/TRAFFIC_REWORK.md</c>
	/// §4 Rooms) goes through one queue and is applied at the start of the next step, in the order it was made: a body taken or given back, a
	/// car lost from the micro or from its day, a car held still or let go, let go by its body, its body taken, a way's clock wound back, the
	/// debug skip, and the physics cars' readings (the last one before the step counts). So the simulation changes only at its steps, from
	/// a list of inputs: what a room's host will gather into each step's bundle and every machine apply alike. Until then the queue is this
	/// machine's own (not <see cref="TrafficState"/>'s).
	///
	/// <para>A change's result is known only after the step it is applied at: <see cref="TakeBody"/> may still find no micro car then (the car
	/// parked or handed to the meso in the meantime), and the game waits to see (<see cref="Taking"/>; a body whose take came to nothing is let
	/// go as one whose car parked). The few things the game asks between a change and its step see it as made: a car being lost is drawn
	/// nowhere (<see cref="Losing"/>), a car held is drawn where it was held (<see cref="Pose"/>), held is held (<see cref="Frozen"/>), a way's
	/// clock wound back is wound back (<see cref="WayOf"/>), and the skip asked for is asked (<see cref="SkipAsked"/>).</para>
	/// No Unity types.
	/// </summary>
	internal sealed partial class TrafficLive
	{
		/// <summary>What a change from the game does.</summary>
		internal enum Input : byte
		{
			/// <summary>The car driven by a body from its reading (<see cref="Micro.TakeBody"/>); <see cref="Change.Flag"/>: from aside.</summary>
			Take,
			/// <summary>Its body let go at (x, z) (<see cref="Micro.GiveBody"/>).</summary>
			Give,
			/// <summary>A micro car leaves the day where its body is (<see cref="Micro.LoseCar"/>: wrecked, its body gone).</summary>
			LoseMicro,
			/// <summary>The car leaves the day from wherever it is (the contact physics).</summary>
			LoseCar,
			/// <summary>Held still (<see cref="Change.Flag"/>) where it is drawn at <see cref="Change.At"/>, or let go.</summary>
			Freeze,
			/// <summary>A held car let go to drive off by its body.</summary>
			LetGoByBody,
			/// <summary>Its body taken (or given up): no longer waiting to be taken by it.</summary>
			TookBody,
			/// <summary>Its way's clock held back <see cref="Change.Seconds"/>.</summary>
			WindBack,
			/// <summary>The debug skip: the day moved <see cref="Change.Seconds"/> on.</summary>
			Skip,
		}

		/// <summary>One change from the game: what, to which car, and what it carries.</summary>
		internal struct Change
		{
			public Input What;
			public int Car;
			public bool Flag;
			public double X, Z, Seconds, At;
			public Micro.Reading Reading;
		}

		/// <summary>The changes made since the last step, in order, and the physics cars' latest readings (one a car, in the order first read).</summary>
		[NonSerialized] private readonly List<Change> inputs = new List<Change>();
		[NonSerialized] private readonly List<(int car, Micro.Reading r)> readsIn = new List<(int, Micro.Reading)>();

		/// <summary>
		/// Per car, what is queued for it, so the game's questions before the step see its changes as made: takes and losses pending, the hold
		/// asked for (0 none, 1 held, -1 let go) and when, the seconds its way's clock is wound back.
		/// </summary>
		[NonSerialized] private int[] pendTake, pendLose;
		[NonSerialized] private sbyte[] pendFreeze;
		[NonSerialized] private double[] pendFreezeAt, pendWind;
		[NonSerialized] private double pendSkip;

		/// <summary>How many changes wait for the next step (trafficsim: run on until they are applied).</summary>
		internal int Pending => inputs.Count + readsIn.Count;

		private void Queue(Change c)
		{
			if (pendTake == null)
			{
				int n = M.Cars.Length;
				pendTake = new int[n];
				pendLose = new int[n];
				pendFreeze = new sbyte[n];
				pendFreezeAt = new double[n];
				pendWind = new double[n];
			}
			inputs.Add(c);
			switch (c.What)
			{
				case Input.Take:
					pendTake[c.Car]++;
					break;
				case Input.LoseMicro:
				case Input.LoseCar:
					pendLose[c.Car]++;
					break;
				case Input.Freeze:
					pendFreeze[c.Car] = (sbyte)(c.Flag ? 1 : -1);
					pendFreezeAt[c.Car] = c.At;
					break;
				case Input.LetGoByBody:
					pendFreeze[c.Car] = -1;
					break;
				case Input.WindBack:
					pendWind[c.Car] += c.Seconds;
					break;
				case Input.Skip:
					pendSkip += c.Seconds;
					break;
			}
		}

		/// <summary>Car <paramref name="i"/> to be driven by a body from reading <paramref name="r"/> at the next step (<see cref="Micro.TakeBody"/>); see <see cref="Taking"/>.</summary>
		internal void TakeBody(int i, Micro.Reading r, bool fromAside = false)
		{
			Queue(new Change { What = Input.Take, Car = i, Reading = r, Flag = fromAside });
		}

		/// <summary>Car <paramref name="i"/>'s body read now (each frame, before the simulation steps; the last before a step counts).</summary>
		internal void Read(int i, Micro.Reading r)
		{
			for (int k = 0; k < readsIn.Count; k++)
			{
				if (readsIn[k].car == i)
				{
					readsIn[k] = (i, r);
					return;
				}
			}
			readsIn.Add((i, r));
		}

		/// <summary>Car <paramref name="i"/>'s body let go at world (<paramref name="x"/>, <paramref name="z"/>) at the next step (<see cref="Micro.GiveBody"/>).</summary>
		internal void GiveBody(int i, double x, double z)
		{
			Queue(new Change { What = Input.Give, Car = i, X = x, Z = z });
		}

		/// <summary>Micro car <paramref name="i"/> leaves the day where its body is, at the next step (<see cref="Micro.LoseCar"/>).</summary>
		internal void LoseMicro(int i)
		{
			Queue(new Change { What = Input.LoseMicro, Car = i });
		}

		/// <summary>Car <paramref name="i"/> leaves the day from wherever it is, at the next step (<see cref="DoLoseCar"/>).</summary>
		internal void LoseCar(int i)
		{
			Queue(new Change { What = Input.LoseCar, Car = i });
		}

		/// <summary>
		/// Holds car <paramref name="i"/> still where it is drawn at day second <paramref name="now"/> (<paramref name="on"/>), or lets it go on,
		/// from the next step (<see cref="DoFreeze"/>); drawn held from now.
		/// </summary>
		internal void Freeze(int i, bool on, double now = double.NaN)
		{
			Queue(new Change { What = Input.Freeze, Car = i, Flag = on, At = now });
		}

		/// <summary>Held car <paramref name="i"/> let go to drive off by its body, at the next step (<see cref="DoLetGoByBody"/>).</summary>
		internal void LetGoByBody(int i)
		{
			Queue(new Change { What = Input.LetGoByBody, Car = i });
		}

		/// <summary>Car <paramref name="i"/>'s body taken (or given up), at the next step (<see cref="DoTookBody"/>).</summary>
		internal void TookBody(int i)
		{
			Queue(new Change { What = Input.TookBody, Car = i });
		}

		/// <summary>Car <paramref name="i"/>'s way's clock held back <paramref name="seconds"/> at the next step (<see cref="DoWindBack"/>); <see cref="WayOf"/> counts it at once.</summary>
		internal void WindBack(int i, double seconds)
		{
			if (seconds > 0.0)
			{
				Queue(new Change { What = Input.WindBack, Car = i, Seconds = seconds });
			}
		}

		/// <summary>The debug skip: the day moved <paramref name="seconds"/> on from the next step (<see cref="DoSkip"/>).</summary>
		internal void SkipAhead(double seconds)
		{
			if (seconds > 0.0)
			{
				Queue(new Change { What = Input.Skip, Seconds = seconds });
			}
		}

		/// <summary>The skip asked for so far, applied or not (what the game compares the sky's with).</summary>
		internal double SkipAsked => Skip + pendSkip;

		/// <summary>Whether a take of car <paramref name="i"/>'s body waits for the next step: the game keeps its body and waits to see.</summary>
		internal bool Taking(int i)
		{
			return pendTake != null && pendTake[i] > 0;
		}

		/// <summary>Whether car <paramref name="i"/> is to leave the day at the next step (drawn nowhere meanwhile).</summary>
		internal bool Losing(int i)
		{
			return pendLose != null && pendLose[i] > 0;
		}

		/// <summary>The queued changes applied, in order, then the readings; the queue emptied. At the start of a step.</summary>
		private void ApplyInputs()
		{
			if (inputs.Count == 0 && readsIn.Count == 0)
			{
				return;
			}
			foreach (Change c in inputs)
			{
				int i = c.Car;
				switch (c.What)
				{
					case Input.Take:
						pendTake[i]--;
						Mi.TakeBody(i, c.Reading, c.Flag);
						break;
					case Input.Give:
						Mi.GiveBody(i, c.X, c.Z);
						break;
					case Input.LoseMicro:
						pendLose[i]--;
						if (Mi.Agents[i] != null)
						{
							Mi.LoseCar(i);
						}
						break;
					case Input.LoseCar:
						pendLose[i]--;
						DoLoseCar(i);
						break;
					case Input.Freeze:
						DoFreeze(i, c.Flag, c.At);
						break;
					case Input.LetGoByBody:
						DoLetGoByBody(i);
						break;
					case Input.TookBody:
						DoTookBody(i);
						break;
					case Input.WindBack:
						pendWind[i] -= c.Seconds;
						DoWindBack(i, c.Seconds);
						break;
					case Input.Skip:
						pendSkip -= c.Seconds;
						DoSkip(c.Seconds);
						break;
				}
			}
			foreach (Change c in inputs)
			{
				if (c.What == Input.Freeze || c.What == Input.LetGoByBody)
				{
					pendFreeze[c.Car] = 0;
					pendFreezeAt[c.Car] = double.NaN;
				}
				if (c.What == Input.WindBack)
				{
					pendWind[c.Car] = 0.0;
				}
			}
			if (inputs.Count > 0)
			{
				pendSkip = 0.0;
			}
			inputs.Clear();
			foreach ((int car, Micro.Reading r) in readsIn)
			{
				Mi.Read(car, r);
			}
			readsIn.Clear();
		}
	}
}
