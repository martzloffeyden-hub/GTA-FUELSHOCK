using System;
using FuelShockOverdrive;
public static class ShockTests
{
  static int passed;
  static void Check(bool ok, string label)
  {
    if (!ok) throw new Exception("FAIL " + label);
    passed++;
    Console.WriteLine("PASS " + label);
  }
  public static int Main()
  {
    try
    {
      Check(ShockRules.Clamp(7, 0, 2) == 2 && ShockRules.DistSq(0, 0, 0, 3, 4, 0) == 25f, "helpers");
      Check(Math.Abs(ShockRules.LitresPoured(4500, 0) - 20f) < .01f && ShockRules.LitresPoured(100, 200) == 0f, "jerry can = 20 L");
      float a1 = ShockRules.PoolArea(1f);
      Check(a1 > .6f && a1 < .7f, "1 L covers ~0.67 m2");
      float q1 = ShockRules.HrrKw(a1);
      Check(q1 > 1000f && q1 < 1800f, "1 L pool ~1.4 MW (" + q1.ToString("0") + " kW)");
      float t1 = ShockRules.BurnSeconds(a1);
      Check(t1 > 15f && t1 < 35f, "thin 1 L spill burns ~24 s (" + t1.ToString("0") + ")");
      float energy = q1 * t1, fuel = .74f * 43700f;
      Check(Math.Abs(energy - fuel) / fuel < .05f, "energy released = energy in the litre");
      float d1 = ShockRules.PoolDiameter(a1), h1 = ShockRules.FlameHeight(q1, d1);
      Check(h1 > 2f && h1 < 4.5f, "flames ~3 m high (" + h1.ToString("0.0") + ")");
      Check(ShockRules.HrrKw(ShockRules.PoolArea(20f)) > 15f * q1, "whole can: bigger and more efficient pool");
      float f3 = ShockRules.Flux(q1, 3f, d1);
      Check(f3 > 2.5f && f3 < 6f, "3 m from 1 L: painful heat (" + f3.ToString("0.0") + " kW/m2)");
      Check(ShockRules.Flux(q1, 10f, d1) < 1f, "10 m: harmless");
      Check(ShockRules.Flux(q1, 0f, d1) > ShockRules.Flux(q1, 1f, d1) - .001f, "inside the pool capped at its edge");
      Check(ShockRules.DoseStep(.5f, 10f) == 0f && ShockRules.DoseStep(5f, 10f) > 80f, "thermal dose");
      Check(ShockRules.BurnDegree(100f) == 0 && ShockRules.BurnDegree(150f) == 1 && ShockRules.BurnDegree(400f) == 2 && ShockRules.BurnDegree(1200f) == 3, "burn degrees");
      Check(ShockRules.Pain(95f) && !ShockRules.Pain(50f), "pain threshold 92 TDU");
      Check(ShockRules.DamagePerSecond(2f) == 0f && ShockRules.DamagePerSecond(12.5f) > 5f, "damage only above 2.5 kW/m2");
      Check(ShockRules.IgnitesClothing(40f) && !ShockRules.IgnitesClothing(20f), "clothes ignite in the flames");
      Check(!ShockRules.VehicleIgnites(2000f, 8f) && !ShockRules.VehicleIgnites(500f, 20f) && ShockRules.VehicleIgnites(1100f, 15f), "car ignition needs flux and energy");
      Check(ShockRules.CarFireSeconds(0) == 180f && ShockRules.CarFireSeconds(1) == 360f, "car burns 3-6 minutes");
      Check(ShockRules.TankRupture(.05) && !ShockRules.TankRupture(.5), "tank rupture rare");
      Check(ShockRules.CallDelaySeconds(0, .5) < 0f, "no witness, no call");
      float c1 = ShockRules.CallDelaySeconds(1, 1), c3 = ShockRules.CallDelaySeconds(5, 1);
      Check(c1 == 60f && c3 < c1 && c3 >= 20f, "more witnesses, faster call");
      float fl = ShockRules.Flicker(1.3f, 2f);
      Check(fl > .5f && fl < 1.01f, "flicker bounded");
      Console.WriteLine("ALL_PASS " + passed);
      return 0;
    }
    catch (Exception e) { Console.Error.WriteLine(e.ToString()); return 1; }
  }
}
