using System;
using System.Diagnostics;
using UnityEngine;

namespace HalfGripOpenWorld
{
	/// <summary>A local, opt-in comparison of Christmas rendering in one parked view.</summary>
	internal sealed class ChristmasPerf : MonoBehaviour
	{
		// Each isolated change has a normal sample on either side to expose drift during the test.
		private static readonly string[] phases = {
			"normal before materials", "original surface materials", "normal after materials",
			"falling snow hidden", "normal after falling snow", "decorations hidden", "normal after decorations"
		};
		internal static bool BareMaterials { get; private set; }
		internal static bool HideSnow { get; private set; }
		internal static bool HideDecorations { get; private set; }

		private TrackManager track;
		private int phase = -1;
		private bool requested, finished;
		private double phaseStart, previous, elapsed, worst, readyAt;
		private int frames;
		private Vector3 parked;
		private Quaternion view;
		private Camera camera;
		private double worldX, worldZ;

		internal void Setup(TrackManager manager) => track = manager;

		private void Update()
		{
			bool want = Mod.ChristmasPerformanceTest.Value;
			if (!want)
			{
				requested = finished = false;
				readyAt = 0;
				Reset();
				return;
			}
			if (finished || track == null || track.playerCarController == null) return;
			var car = track.playerCarController;
			if (!requested)
			{
				if (Weather.Season?.Date == null || !(Weather.Storms?.SnowCover > 0)) return;
				if (Time.timeScale == 0 || (car.rb != null && car.rb.linearVelocity.sqrMagnitude > 0.01f))
				{
					readyAt = 0;
					return;
				}
				if (readyAt == 0) readyAt = Clock() + 20;
				if (Clock() < readyAt) return;
				camera = Camera.main;
				if (camera == null) return;
				Origin.World(car.transform.position, out worldX, out worldZ);
				parked = car.transform.position;
				view = camera.transform.rotation;
				requested = true;
				phase = 0;
				phaseStart = previous = Clock();
				Mod.Log.LogInfo("Christmas comparison started. Stay parked with the same camera for 70 seconds. Ground and horizon colours, weather simulation and grip stay active.");
				BeginPhase();
				return;
			}

			Origin.World(car.transform.position, out double x, out double z);
			double dx = x - worldX, dz = z - worldZ;
			if (Time.timeScale == 0 || dx * dx + dz * dz > 0.04 || Math.Abs(car.transform.position.y - parked.y) > 0.2f
				|| camera == null || camera != Camera.main || Quaternion.Angle(camera.transform.rotation, view) > 0.5f)
			{
				Mod.Log.LogInfo("Christmas comparison aborted because the car, camera or pause state changed. Turn ChristmasPerformanceTest off and on to retry.");
				finished = true;
				Reset();
				return;
			}
			double now = Clock(), delta = now - previous;
			previous = now;
			double age = now - phaseStart;
			// Discard two seconds after changing render state, including particles draining and renderer setup.
			if (age - delta >= 2)
			{
				elapsed += delta;
				worst = Math.Max(worst, delta);
				frames++;
			}
			if (age < 10) return;
			Mod.Log.LogInfo("Christmas comparison: " + phases[phase] + ", " + frames + " frames, mean "
				+ (frames > 0 ? elapsed * 1000 / frames : 0).ToString("0.00") + " ms, "
				+ (elapsed > 0 ? frames / elapsed : 0).ToString("0.0") + " FPS, worst " + (worst * 1000).ToString("0.00")
				+ " ms; precipitation snow " + WeatherView.Snow.ToString("0.00") + ", rain " + WeatherView.Rain.ToString("0.00")
				+ "; last-second timings: " + FramePerf.Text()?.Replace("\n", "; "));
			phase++;
			if (phase == phases.Length)
			{
				finished = true;
				Reset();
				Mod.Log.LogInfo("Christmas comparison complete. All rendering restored. Compare each isolated change with both surrounding normal samples.");
				return;
			}
			phaseStart = now;
			BeginPhase();
		}

		private void BeginPhase()
		{
			BareMaterials = phase == 1;
			HideSnow = phase == 3;
			HideDecorations = phase == 5;
			elapsed = worst = 0;
			frames = 0;
			Mod.Log.LogInfo("Christmas comparison phase: " + phases[phase]);
		}

		private static double Clock() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

		private void Reset()
		{
			phase = -1;
			BareMaterials = HideSnow = HideDecorations = false;
		}

		private void OnDisable() => Reset();
	}
}
