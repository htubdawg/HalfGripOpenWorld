using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace HalfGripOpenWorld
{
	/// <summary>
	/// The player's weapons on a physics truck (the owner, 2026-12-01: "obviously we need gun damage. The trailer will take no damage, the cab
	/// will have double HP as a regular car"). The game's weapons each look for an <see cref="EnemyController"/> on what they hit, and a truck
	/// is not the enemy car (<see cref="TruckBody"/>), so each is followed here: where it would have damaged an enemy car, a truck's cab
	/// (<see cref="TruckPart.Tractor"/>) takes the same damage (<see cref="TruckBody.Damage"/>; a stand-in sends it to the machine with the
	/// bodies). The guns' bullets (<c>Gun.HandleEnemyCollision</c>), the blasts (<see cref="AreaBlast.Apply"/>: rockets, barrels), the ram
	/// (<see cref="Ram"/>, its cooldown and least speed as the game's) and the player's crashes (<see cref="CarControllerNew"/>'s crash damage,
	/// as the game deals it to an enemy car it hits). The trailer is skipped by all of them. Not the spike (it impales and holds an enemy car
	/// by its controller). As with the traffic's cars, a wreck is no kill: no heal, ammo, combo or "WRECKED". Only physics trucks and their
	/// stand-ins have the parts; a drawn truck far off is a wall, as a drawn car is.
	/// </summary>
	internal static class TruckDamage
	{
		/// <summary>The cab's truck if <paramref name="c"/> is a truck's cab's collider, else null.</summary>
		internal static TruckBody Cab(Collider c)
		{
			if (c == null)
			{
				return null;
			}
			TruckPart p = c.GetComponentInParent<TruckPart>();
			return p != null && p.Tractor && p.Truck != null && p.Truck.Alive ? p.Truck : null;
		}

		private static readonly HashSet<TruckBody> blasted = new HashSet<TruckBody>();

		/// <summary>A blast's damage on every truck cab in reach, by its nearest point as the game reckons an enemy car's.</summary>
		internal static void Blast(Vector3 centre, float radius, float damageMax, float damageMin)
		{
			blasted.Clear();
			int mask = 1 << LayerMask.NameToLayer("Enemy");
			foreach (Collider collider in Physics.OverlapSphere(centre, radius, mask, QueryTriggerInteraction.Ignore))
			{
				TruckBody t = Cab(collider);
				if (t == null || !blasted.Add(t))
				{
					continue;
				}
				Vector3 at = collider.ClosestPoint(centre);
				float u = radius > 0f ? Mathf.Clamp01(Vector3.Distance(at, centre) / radius) : 0f;
				t.Damage(Mathf.Lerp(damageMax, damageMin, u));
			}
			blasted.Clear();
		}
	}

	/// <summary>A bullet into a truck's cab: the gun's damage, as on an enemy car.</summary>
	[HarmonyPatch(typeof(Gun), "HandleEnemyCollision")]
	internal static class TruckGunPatch
	{
		private static void Postfix(Gun __instance, RaycastHit hit)
		{
			try
			{
				TruckBody t = TruckDamage.Cab(hit.collider);
				if (t != null)
				{
					t.Damage(__instance.Damage);
				}
			}
			catch (Exception e)
			{
				Mod.Log.LogWarning("A shot at a truck failed: " + e.Message);
			}
		}
	}

	/// <summary>A blast (a rocket, a barrel): truck cabs in reach take its damage, as enemy cars do.</summary>
	[HarmonyPatch(typeof(AreaBlast), nameof(AreaBlast.Apply))]
	internal static class TruckBlastPatch
	{
		private static void Postfix(Vector3 centre, float radius, float damageMax, float damageMin)
		{
			try
			{
				TruckDamage.Blast(centre, radius, damageMax, damageMin);
			}
			catch (Exception e)
			{
				Mod.Log.LogWarning("A blast on a truck failed: " + e.Message);
			}
		}
	}

	/// <summary>The ram into a truck's cab: its damage when the game's ram counts a hit (its cooldown and least speed passed).</summary>
	[HarmonyPatch(typeof(Ram), "OnCollisionEnter")]
	internal static class TruckRamPatch
	{
		private static void Prefix(float ___lastHitTime, out float __state)
		{
			__state = ___lastHitTime;
		}

		private static void Postfix(Collision collision, float ___lastHitTime, float ___damage, float __state)
		{
			try
			{
				if (___lastHitTime == __state || collision == null)
				{
					return;
				}
				TruckBody t = TruckDamage.Cab(collision.collider);
				if (t != null)
				{
					t.Damage(Stats.Get(Stat.RamDamage, ___damage));
				}
			}
			catch (Exception e)
			{
				Mod.Log.LogWarning("A ram on a truck failed: " + e.Message);
			}
		}
	}

	/// <summary>
	/// The player's car crashing into a truck's cab: the crash damage the game takes off the player's car it deals to the cab too, as it does
	/// to an enemy car it hits (counted when the game counts a crash: its debounce).
	/// </summary>
	[HarmonyPatch(typeof(CarControllerNew), "OnCollisionEnter")]
	internal static class TruckCrashPatch
	{
		private static MethodInfo compute;

		private static void Prefix(float ___lastCrashDamageTime, out float __state)
		{
			__state = ___lastCrashDamageTime;
		}

		private static void Postfix(CarControllerNew __instance, Collision collision, float ___lastCrashDamageTime, float __state)
		{
			try
			{
				if (!__instance.isPlayer || ___lastCrashDamageTime == __state || collision == null)
				{
					return;
				}
				TruckBody t = TruckDamage.Cab(collision.collider);
				if (t == null)
				{
					return;
				}
				compute ??= AccessTools.Method(typeof(CarControllerNew), "ComputeCrashDamage");
				if (compute != null && compute.Invoke(__instance, new object[] { collision }) is float amount && amount > 0f)
				{
					t.Damage(amount);
				}
			}
			catch (Exception e)
			{
				Mod.Log.LogWarning("A crash into a truck failed: " + e.Message);
			}
		}
	}
}
