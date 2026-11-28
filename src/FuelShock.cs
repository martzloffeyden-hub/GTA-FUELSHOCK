using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace FuelShockOverdrive
{
    // FuelShock 4 "Feu reel": gasoline behaves like gasoline.
    // Every litre poured from the jerry can (or leaking from a holed tank) is a pool with a real
    // area. Once lit it burns with the power, flame height and duration of a real gasoline pool,
    // radiates heat that hurts and burns people by thermal dose, sets nearby cars alight after the
    // energy they actually receive, sends up black smoke, and witnesses call 911 (fire department,
    // and the police if somebody saw you pour it).
    public sealed class FuelShock : Script
    {
        private sealed class Pool
        {
            public Vector3 Pos;
            public float Litres, Area, Diameter, Hrr, BurnSec, Seed;
            public bool Burning, ByPlayer, Leak;
            public int PouredAt, IgnitedAt, Fire, Smoke;
        }
        private sealed class Victim { public Ped P; public float Dose, Lost; public int Degree; public bool Fled; }
        private sealed class CarFire { public Vehicle V; public float Exposure; public bool Burning; public int EndsAt; }
        private sealed class Call { public Vector3 Pos; public int At; public bool Arson, Done; }

        private readonly List<Pool> pools = new List<Pool>();
        private readonly Dictionary<int, Victim> victims = new Dictionary<int, Victim>();
        private readonly Dictionary<int, CarFire> cars = new Dictionary<int, CarFire>();
        private readonly List<Call> calls = new List<Call>();
        private readonly Random rng = new Random();
        private readonly string logPath = @"scripts\FuelShockOverdrive.log";

        private bool enabled = true, notify = true, heatDamage = true, carFires = true, witnesses = true, leaks = true;
        private int maxPools = 120, lastAmmo = -1, nextLogic, nextLeaks, lastLogicAt, poursLogged;
        private float range = 150f;
        private bool coreLoaded, demoHeld, toggleHeld, stopHeld;
        private static readonly Keys DemoKey = Keys.Control | Keys.Shift | Keys.J;
        private static readonly Keys ToggleKey = Keys.Control | Keys.Shift | Keys.K;
        private static readonly Keys StopKey = Keys.Delete;

        public FuelShock()
        {
            Interval = 0;
            LoadSettings();
            Tick += OnTick;
            KeyDown += OnKeyDown;
            KeyUp += OnKeyUp;
            Aborted += (s, e) => { ClearAll(); Log("UNLOADED"); };
            Log("LOADED FuelShock 4 real fire");
        }

        private void LoadSettings()
        {
            try
            {
                ScriptSettings c = ScriptSettings.Load(@"scripts\FuelShockOverdrive.ini");
                enabled = c.GetValue("General", "Enabled", true);
                notify = c.GetValue("General", "Notifications", true);
                heatDamage = c.GetValue("Fire", "HeatDamage", true);
                carFires = c.GetValue("Fire", "VehicleFires", true);
                leaks = c.GetValue("Fire", "TankLeaks", true);
                witnesses = c.GetValue("Fire", "Witnesses", true);
                maxPools = ShockRules.Clamp(c.GetValue("Performance", "MaxPools", 120), 10, 250);
                range = ShockRules.Clamp(c.GetValue("Performance", "Range", 150f), 40f, 400f);
            }
            catch (Exception e) { Log("INI " + e.Message); }
        }

        // =================================================================== keys
        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyData == StopKey)
            {
                if (stopHeld) return;
                stopHeld = true;
                ClearAll();
                enabled = false;
                Notify("~r~FuelShock~s~ stopped, fires out. Ctrl+Shift+K to resume.");
                return;
            }
            if (e.KeyData == ToggleKey)
            {
                if (toggleHeld) return;
                toggleHeld = true;
                enabled = !enabled;
                if (!enabled) ClearAll();
                Notify("~o~FuelShock~s~ " + (enabled ? "active" : "disabled"));
            }
            else if (e.KeyData == DemoKey && enabled)
            {
                if (demoHeld) return;
                demoHeld = true;
                Ped me = Game.Player.Character;
                if (me == null || !me.Exists()) return;
                // Demo: a 6 L puddle 8 m ahead, lit at once.
                Pool p = AddFuel(Ground(me.Position + me.ForwardVector * 8f), 6f, Game.GameTime, false, false);
                if (p != null) Ignite(p, Game.GameTime, me);
            }
        }

        private void OnKeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.J) demoHeld = false;
            if (e.KeyCode == Keys.K) toggleHeld = false;
            if (e.KeyCode == Keys.Delete) stopHeld = false;
        }

        // =================================================================== loop
        private void OnTick(object sender, EventArgs e)
        {
            if (!enabled || Game.IsPaused) return;
            Ped me = Game.Player.Character;
            if (me == null || !me.Exists()) return;
            int now = Game.GameTime;
            try
            {
                if (!coreLoaded) coreLoaded = LoadCore();
                TrackPour(me, now);
                if (now >= nextLogic)
                {
                    float dt = lastLogicAt == 0 ? .25f : Math.Min(1f, (now - lastLogicAt) / 1000f);
                    lastLogicAt = now; nextLogic = now + 250;
                    if (leaks && now >= nextLeaks) { nextLeaks = now + 1000; TrackLeaks(me, now); }
                    Spread(me, now);
                    Burn(now);
                    if (heatDamage) Heat(me, dt);
                    if (carFires) Cars(me, now, dt);
                    if (witnesses) Calls(me, now);
                    Shield(me, NearFire(me.Position));
                }
                Draw(now);
            }
            catch (Exception ex) { Log("TICK " + ex.GetType().Name + " " + ex.Message); nextLogic = now + 2000; }
        }

        // =================================================================== fuel on the ground
        // Litres come from the jerry can's own gauge (20 L = 4500 units in GTA).
        private void TrackPour(Ped me, int now)
        {
            uint held = Function.Call<uint>(Hash.GET_SELECTED_PED_WEAPON, me);
            if (held != (uint)WeaponHash.PetrolCan) { lastAmmo = -1; return; }
            int ammo = Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, me, (uint)WeaponHash.PetrolCan);
            float litres = lastAmmo < 0 ? 0f : ShockRules.LitresPoured(lastAmmo, ammo);
            lastAmmo = ammo;
            if (litres <= 0f) return;
            Vector3 at = Ground(me.Position + me.ForwardVector * 1.3f);
            // (Flashback up the stream removed: fire hurts NPCs only, never the player.)
            AddFuel(at, litres, now, true, false);
            if (poursLogged++ % 40 == 0) Log("POUR total pools=" + pools.Count);
        }

        // A holed tank loses ~0.15 L/s and leaves its own trail.
        private void TrackLeaks(Ped me, int now)
        {
            int n = 0;
            foreach (Vehicle v in World.GetNearbyVehicles(me.Position, 60f))
            {
                if (n >= 6) break;
                if (v == null || !v.Exists() || v.IsDead) continue;
                float tank = v.PetrolTankHealth;
                if (tank <= 0f || tank >= 650f) continue;
                n++;
                AddFuel(Ground(v.Position - v.ForwardVector * 1.6f), .15f * (1f + (650f - tank) / 650f), now, false, true);
            }
        }

        private Pool AddFuel(Vector3 at, float litres, int now, bool byPlayer, bool leak)
        {
            Pool best = null;
            float bestD = 9f;
            foreach (Pool p in pools)
            {
                if (p.Burning) continue;
                float d = p.Pos.DistanceTo(at);
                if (d < Math.Max(1.2f, p.Diameter * .5f) && d < bestD) { best = p; bestD = d; }
            }
            if (best == null)
            {
                if (pools.Count >= maxPools) DropOldest();
                best = new Pool { Pos = at, Seed = (float)rng.NextDouble() * 10f, Leak = leak };
                pools.Add(best);
            }
            best.Litres += litres;
            best.ByPlayer |= byPlayer;
            best.PouredAt = now;
            Size(best);
            return best;
        }

        private static void Size(Pool p)
        {
            p.Area = ShockRules.PoolArea(p.Litres);
            p.Diameter = ShockRules.PoolDiameter(p.Area);
            p.Hrr = ShockRules.HrrKw(p.Area);
            p.BurnSec = ShockRules.BurnSeconds(p.Area);
        }

        private void DropOldest()
        {
            for (int i = 0; i < pools.Count; i++) if (!pools[i].Burning) { pools.RemoveAt(i); return; }
        }

        // =================================================================== ignition and spread
        private void Spread(Ped me, int now)
        {
            foreach (Pool p in pools)
            {
                if (p.Burning || p.Pos.DistanceTo(me.Position) > range) continue;
                // Lit by GTA fire (lighter, bullet, explosion, burning car)...
                bool lit = Function.Call<int>(Hash.GET_NUMBER_OF_FIRES_IN_RANGE, p.Pos.X, p.Pos.Y, p.Pos.Z, p.Diameter * .5f + .8f) > 0;
                // ...or by a burning neighbour: the flame runs over the fuel film at ~1.5 m/s.
                if (!lit)
                    foreach (Pool b in pools)
                    {
                        if (!b.Burning) continue;
                        float d = b.Pos.DistanceTo(p.Pos), reach = (b.Diameter + p.Diameter) * .5f + 1.2f;
                        if (d < reach && now - b.IgnitedAt > d / 1.5f * 1000f) { lit = true; break; }
                    }
                if (lit) Ignite(p, now, me);
            }
        }

        private void Ignite(Pool p, int now, Ped me)
        {
            p.Burning = true;
            p.IgnitedAt = now;
            Size(p);
            p.Fire = Function.Call<int>(Hash.START_SCRIPT_FIRE, p.Pos.X, p.Pos.Y, p.Pos.Z, 25, true);
            if (coreLoaded)
            {
                float flame = ShockRules.FlameHeight(p.Hrr, p.Diameter);
                Function.Call(Hash.USE_PARTICLE_FX_ASSET, "core");
                p.Smoke = Function.Call<int>(Hash.START_PARTICLE_FX_LOOPED_AT_COORD, "ent_amb_smoke_foundry",
                    p.Pos.X, p.Pos.Y, p.Pos.Z + flame, 0f, 0f, 0f, ShockRules.Clamp(.4f + p.Diameter * .35f, .4f, 3f), false, false, false, false);
                // Gasoline soot: thick black smoke.
                if (p.Smoke != 0) Function.Call(Hash.SET_PARTICLE_FX_LOOPED_COLOUR, p.Smoke, .04f, .04f, .04f, false);
            }
            ScheduleCall(p, now);
            Log("IGNITE " + p.Litres.ToString("0.0") + " L, " + (p.Hrr / 1000f).ToString("0.0") + " MW, flame " + ShockRules.FlameHeight(p.Hrr, p.Diameter).ToString("0.0") + " m, " + p.BurnSec.ToString("0") + " s");
        }

        // Burns at full power, then dies out as the last of the film goes.
        private void Burn(int now)
        {
            for (int i = pools.Count - 1; i >= 0; i--)
            {
                Pool p = pools[i];
                if (!p.Burning) continue;
                float t = (now - p.IgnitedAt) / 1000f;
                if (t < p.BurnSec) continue;
                Extinguish(p);
                pools.RemoveAt(i);
            }
        }

        private float PowerNow(Pool p, int now)
        {
            float t = (now - p.IgnitedAt) / 1000f;
            float grow = ShockRules.Clamp(t / 1.5f, .15f, 1f);
            float fade = ShockRules.Clamp((p.BurnSec - t) / (p.BurnSec * .2f), 0f, 1f);
            return p.Hrr * grow * fade;
        }

        private static void Extinguish(Pool p)
        {
            if (p.Fire != 0) Function.Call(Hash.REMOVE_SCRIPT_FIRE, p.Fire);
            Function.Call(Hash.STOP_FIRE_IN_RANGE, p.Pos.X, p.Pos.Y, p.Pos.Z, p.Diameter * .5f + .5f);
            if (p.Smoke != 0) Function.Call(Hash.STOP_PARTICLE_FX_LOOPED, p.Smoke, false);
            p.Fire = 0; p.Smoke = 0; p.Burning = false;
        }

        // =================================================================== heat on people
        private float FluxAt(Vector3 at, int now)
        {
            float q = 0f;
            foreach (Pool p in pools)
                if (p.Burning) q += ShockRules.Flux(PowerNow(p, now), p.Pos.DistanceTo(at), p.Diameter);
            foreach (CarFire c in cars.Values)
                if (c.Burning && c.V.Exists()) q += ShockRules.Flux(3000f, c.V.Position.DistanceTo(at), 2.5f);
            return q;
        }

        private bool AnyFire()
        {
            foreach (Pool p in pools) if (p.Burning) return true;
            foreach (CarFire c in cars.Values) if (c.Burning) return true;
            return false;
        }

        private void Heat(Ped me, float dt)
        {
            if (!AnyFire()) { victims.Clear(); return; }
            int now = Game.GameTime;
            foreach (Ped p in World.GetNearbyPeds(me.Position, 45f))
            {
                if (p == null || !p.Exists() || p.IsDead || !p.IsHuman || p.IsPlayer) continue;   // heat hurts NPCs only
                if (p.IsInVehicle()) continue;
                float q = FluxAt(p.Position, now);
                Victim v;
                if (!victims.TryGetValue(p.Handle, out v)) { if (q < 1f) continue; v = new Victim { P = p }; victims[p.Handle] = v; }
                v.Dose += ShockRules.DoseStep(q, dt);
                if (ShockRules.IgnitesClothing(q) && !p.IsOnFire) Function.Call(Hash.START_ENTITY_FIRE, p);
                v.Lost += ShockRules.DamagePerSecond(q) * dt;
                if (v.Lost >= 1f && !p.IsInvincible) { int hp = (int)v.Lost; v.Lost -= hp; p.Health = Math.Max(0, p.Health - hp); }
                int degree = ShockRules.BurnDegree(v.Dose);
                if (ShockRules.Pain(v.Dose) && !v.Fled)
                {
                    v.Fled = true;
                    Function.Call(Hash.TASK_SMART_FLEE_COORD, p, p.Position.X, p.Position.Y, p.Position.Z, 60f, -1, false, false);
                }
                v.Degree = Math.Max(v.Degree, degree);
            }
        }

        // =================================================================== cars catching fire
        private void Cars(Ped me, int now, float dt)
        {
            Vehicle mine = me.CurrentVehicle, last = Game.Player.LastVehicle;
            foreach (Vehicle v in World.GetNearbyVehicles(me.Position, 70f))
            {
                if (v == null || !v.Exists() || v.IsDead || cars.ContainsKey(v.Handle)) continue;
                if ((mine != null && mine.Handle == v.Handle) || (last != null && last.Handle == v.Handle)) continue;   // NPC cars only
                float q = FluxAt(v.Position, now);
                if (q < 4f) continue;
                cars[v.Handle] = new CarFire { V = v };
            }
            var done = new List<int>();
            foreach (KeyValuePair<int, CarFire> kv in cars)
            {
                CarFire c = kv.Value;
                if (!c.V.Exists() || c.V.IsDead) { done.Add(kv.Key); continue; }
                if (!c.Burning)
                {
                    float q = FluxAt(c.V.Position, now);
                    c.Exposure += q * dt;
                    if (ShockRules.VehicleIgnites(c.Exposure, q))
                    {
                        c.Burning = true;
                        c.EndsAt = now + (int)(ShockRules.CarFireSeconds(rng.NextDouble()) * 1000f);
                        c.V.EngineHealth = -1f;
                        c.V.PetrolTankHealth = Math.Min(c.V.PetrolTankHealth, 400f);
                        Log("CAR_FIRE " + c.V.DisplayName);
                    }
                    else if (q < 1f && c.Exposure < 50f) done.Add(kv.Key);
                    continue;
                }
                // GTA would blow the car up within a minute; a real car fire just burns for minutes.
                if (c.V.EngineHealth < -900f) c.V.EngineHealth = -700f;
                if (now < c.EndsAt) continue;
                if (ShockRules.TankRupture(rng.NextDouble()))
                {
                    World.AddExplosion(c.V.Position, ExplosionType.Car, 1f, .6f);
                    Log("TANK_RUPTURE " + c.V.DisplayName);
                }
                else Function.Call(Hash.EXPLODE_VEHICLE, c.V, false, true); // burnt-out shell, no fireball
                done.Add(kv.Key);
            }
            foreach (int k in done) cars.Remove(k);
        }

        // =================================================================== 911
        private void ScheduleCall(Pool p, int now)
        {
            if (!witnesses) return;
            foreach (Call c in calls) if (!c.Done && c.Pos.DistanceTo(p.Pos) < 120f) { c.Arson |= p.ByPlayer && SeenPouring(p); return; }
            int seen = 0;
            foreach (Ped w in World.GetNearbyPeds(p.Pos, 70f))
                if (w != null && w.Exists() && !w.IsPlayer && w.IsHuman && !w.IsDead) seen++;
            float delay = ShockRules.CallDelaySeconds(seen, rng.NextDouble());
            if (delay < 0f) return;
            calls.Add(new Call { Pos = p.Pos, At = now + (int)(delay * 1000f), Arson = p.ByPlayer && SeenPouring(p) });
        }

        // Someone close with a clear view of you while you poured.
        private bool SeenPouring(Pool p)
        {
            if (Game.GameTime - p.PouredAt > 120000) return false;
            Ped me = Game.Player.Character;
            foreach (Ped w in World.GetNearbyPeds(me, 40f))
                if (w != null && w.Exists() && !w.IsDead && w.IsHuman && Function.Call<bool>(Hash.HAS_ENTITY_CLEAR_LOS_TO_ENTITY, w, me, 17)) return true;
            return false;
        }

        private void Calls(Ped me, int now)
        {
            for (int i = calls.Count - 1; i >= 0; i--)
            {
                Call c = calls[i];
                if (c.Done) { if (now > c.At + 180000) calls.RemoveAt(i); continue; }
                if (now < c.At) continue;
                c.Done = true;
                string street = World.GetStreetName(c.Pos);
                OutputArgument id = new OutputArgument();
                Function.Call<bool>(Hash.CREATE_INCIDENT, 3, c.Pos.X, c.Pos.Y, c.Pos.Z, 2, 3f, id, 0, 0);
                Notify("~r~911~s~: fire reported" + (string.IsNullOrEmpty(street) ? "" : " on " + street) + ". The fire department is on the way.");
                if (c.Arson && Game.Player.Wanted.WantedLevel < 2)
                {
                    Game.Player.Wanted.SetWantedLevel(2, false);
                    Game.Player.Wanted.ApplyWantedLevelChangeNow(false);
                    Notify("~b~Police~s~: a witness saw you pour the gasoline. Wanted for arson.");
                }
                Log("CALL911 arson=" + c.Arson + " " + street);
            }
        }

        // =================================================================== light
        private void Draw(int now)
        {
            float t = now / 1000f;
            foreach (Pool p in pools)
            {
                if (!p.Burning) continue;
                float q = PowerNow(p, now), flame = ShockRules.FlameHeight(q, p.Diameter), f = ShockRules.Flicker(t, p.Seed);
                World.DrawLightWithRange(p.Pos + new Vector3(0f, 0f, .3f + flame * .4f), Color.FromArgb(255, 140, 40),
                    (3f + flame * 2.2f) * f, (1.2f + q / 1500f) * f);
            }
        }

        // =================================================================== helpers
        private static Vector3 Ground(Vector3 p)
        {
            float z;
            return World.GetGroundHeight(p + new Vector3(0f, 0f, 2f), out z, GetGroundHeightMode.Normal) ? new Vector3(p.X, p.Y, z + .05f) : p;
        }

        private bool LoadCore()
        {
            if (Function.Call<bool>(Hash.HAS_NAMED_PTFX_ASSET_LOADED, "core")) return true;
            Function.Call(Hash.REQUEST_NAMED_PTFX_ASSET, "core");
            return false;
        }

        // Fire and explosions from this mod hurt NPCs only: near one of its fires, the player and his car
        // are fire- and explosion-proof. Proofs are removed only if this mod set them.
        private bool shielded;
        private Vehicle shieldCar;

        private bool NearFire(Vector3 at)
        {
            foreach (Pool p in pools) if (p.Burning && p.Pos.DistanceTo(at) < p.Diameter * .5f + 30f) return true;
            foreach (CarFire c in cars.Values) if (c.Burning && c.V.Exists() && c.V.Position.DistanceTo(at) < 35f) return true;
            return false;
        }

        private void Shield(Ped me, bool near)
        {
            Vehicle car = me != null && me.Exists() ? me.CurrentVehicle : null;
            if (shieldCar != null && (!near || car == null || shieldCar.Handle != car.Handle)) { Proof(shieldCar, false); shieldCar = null; }
            if (near)
            {
                Proof(me, true);
                if (car != null) { Proof(car, true); shieldCar = car; }
                if (me.IsOnFire) Function.Call(Hash.STOP_ENTITY_FIRE, me);
                shielded = true;
            }
            else if (shielded) { Proof(me, false); shielded = false; }
        }

        private static void Proof(Entity e, bool on)
        {
            if (e == null || !e.Exists()) return;
            e.IsFireProof = on;
            e.IsExplosionProof = on;
        }

        private void ClearAll()
        {
            Shield(Game.Player.Character, false);
            foreach (Pool p in pools) if (p.Burning) Extinguish(p);
            pools.Clear();
            victims.Clear();
            cars.Clear();
            calls.Clear();
            Function.Call(Hash.STOP_GAMEPLAY_CAM_SHAKING, true);
        }

        private void Notify(string text) { if (notify) Notification.PostTicker(text, false, false); }

        private void Log(string text)
        {
            try { File.AppendAllText(logPath, DateTime.Now.ToString("s") + " " + text + Environment.NewLine); }
            catch { }
        }
    }
}
