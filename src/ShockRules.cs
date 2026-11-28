using System;

namespace FuelShockOverdrive
{
    // Fire science for a gasoline spill (SFPE handbook values), no GTA types so it can be unit tested.
    // Units: litres, metres, seconds, kW, kW/m2.
    public static class ShockRules
    {
        public static int Clamp(int n, int low, int high) { return Math.Max(low, Math.Min(high, n)); }
        public static float Clamp(float n, float low, float high) { return Math.Max(low, Math.Min(high, n)); }
        public static float DistSq(float ax, float ay, float az, float bx, float by, float bz)
        {
            float x = ax - bx, y = ay - by, z = az - bz;
            return x * x + y * y + z * z;
        }

        // A jerry can holds 20 L; GTA counts it as 4500 "ammo".
        public const float CanLitres = 20f, CanAmmo = 4500f;
        public static float LitresPoured(int ammoBefore, int ammoAfter)
        {
            return ammoAfter >= ammoBefore ? 0f : (ammoBefore - ammoAfter) * CanLitres / CanAmmo;
        }

        // Unconfined spill on asphalt spreads to ~1.5 mm: 1 L covers ~0.67 m2.
        public const float SpillDepthMm = 1.5f;
        public static float PoolArea(float litres) { return Math.Max(0f, litres) / SpillDepthMm; }
        public static float PoolDiameter(float area) { return (float)Math.Sqrt(4.0 * area / Math.PI); }

        // Burning rate m'' = 0.055 (1 - e^(-2.1 D)) kg/m2s, heat of combustion 43.7 MJ/kg.
        public static float HrrKw(float area)
        {
            float d = PoolDiameter(area);
            return .055f * (1f - (float)Math.Exp(-2.1 * d)) * 43700f * area;
        }

        // Regression ~0.074 mm/s for a big pool (slower for small ones): a thin spill is gone fast.
        public static float BurnSeconds(float area)
        {
            float d = PoolDiameter(area);
            float mmPerSec = .055f * (1f - (float)Math.Exp(-2.1 * d)) / 740f * 1000f;
            return mmPerSec <= 0f ? 0f : Clamp(SpillDepthMm / mmPerSec, 6f, 600f);
        }

        // Heskestad flame height.
        public static float FlameHeight(float hrrKw, float diameter)
        {
            return Math.Max(0f, .235f * (float)Math.Pow(Math.Max(0f, hrrKw), .4) - 1.02f * diameter);
        }

        // Point-source radiation: 30 % of the fire's power radiated over a sphere.
        public static float Flux(float hrrKw, float distance, float diameter)
        {
            float r = Math.Max(distance, diameter * .5f + .3f);
            return .3f * hrrKw / (float)(4.0 * Math.PI * r * r);
        }

        // Thermal dose (kW/m2)^4/3 s: pain 92, first-degree burns 105, second-degree 290, third 1000.
        public static float DoseStep(float flux, float dt) { return flux < 1f ? 0f : (float)Math.Pow(flux, 4.0 / 3.0) * dt; }
        public static int BurnDegree(float dose) { return dose >= 1000f ? 3 : dose >= 290f ? 2 : dose >= 105f ? 1 : 0; }
        public static bool Pain(float dose) { return dose >= 92f; }

        // GTA health points lost per second: nothing under 2.5 kW/m2 (long exposure tolerable).
        public static float DamagePerSecond(float flux) { return flux < 2.5f ? 0f : Clamp((flux - 2.5f) * .9f, 0f, 60f); }

        // In the flames (> 35 kW/m2) clothes ignite.
        public static bool IgnitesClothing(float flux) { return flux >= 35f; }

        // A car ignites after ~1 MJ/m2 received at more than 12 kW/m2 (tyres, plastics, fuel lines).
        public static bool VehicleIgnites(float exposureKj, float flux) { return flux >= 12f && exposureKj >= 1000f; }

        // A car fire burns 3-6 minutes; the tank only ruptures in about one fire in ten.
        public static float CarFireSeconds(double roll) { return 180f + 180f * (float)roll; }
        public static bool TankRupture(double roll) { return roll < .1; }

        // Witnesses phone it in after 20-60 s; nobody around, nobody calls.
        public static float CallDelaySeconds(int witnesses, double roll)
        {
            return witnesses <= 0 ? -1f : 20f + 40f * (float)roll / Math.Min(3, witnesses);
        }

        // Flicker of an open gasoline flame (~1.5-3 Hz puffing).
        public static float Flicker(float t, float seed)
        {
            return .78f + .14f * (float)Math.Sin(t * 11.3 + seed) + .08f * (float)Math.Sin(t * 23.7 + seed * 2.1);
        }
    }
}
