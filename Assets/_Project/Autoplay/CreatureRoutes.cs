using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.Core;
using Game.Gameplay;
using Game.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Autoplay
{
    /// <summary>
    /// Fights in a scene with creatures. Run them with
    /// <c>autoplay --scene Assets/_Project/Prototypes/Borgo/Borgo.unity --route hunt</c>.
    /// </summary>
    public sealed class CreatureRoutes
    {
        private readonly CreatureSimulation simulation;
        private int fired;
        private int hits;
        private int knockOuts;

        public CreatureRoutes(CreatureSimulation simulation)
        {
            this.simulation = simulation;
            simulation.Happened += Count;
        }

        public IEnumerable<(string name, Func<AutoplayDriver, IEnumerator> play)> All()
        {
            yield return ("patrol", Patrol);
            yield return ("stomp", Stomp);
            yield return ("bolts", Bolts);
            yield return ("darts", Darts);
            yield return ("heavy-bolt", HeavyBolt);
            yield return ("scatter", Scatter);
            yield return ("reach", Reach);
            yield return ("charge", Charge);
            yield return ("reckless", Reckless);
            yield return ("hunt", Hunt);
            yield return ("kilnhorn", Kilnhorn);
            yield return ("wickstrider", Wickstrider);
            yield return ("gloamdrift", Gloamdrift);
            yield return ("controls", Controls);
        }

        private static IEnumerator Controls(AutoplayDriver driver)
        {
            var session = UnityEngine.Object.FindAnyObjectByType<PrototypeSession>();
            yield return driver.Begin("controls", session.SpawnPoint);
            yield return driver.Tap(Key.Escape);
            driver.Check("Esc opens controls", session.MenuOpen ? 1f : 0f, 1f, 1f, "");
            yield return driver.Screenshot("menu");
            yield return driver.Tap(Key.Escape);
            driver.Check("Esc returns to play", session.MenuOpen ? 1f : 0f, 0f, 0f, "");
            yield return driver.Screenshot("resumed");
        }

        private void Count(CombatEvent happened)
        {
            fired += happened.Kind == CombatEventKind.BoltFired ? 1 : 0;
            hits += happened.Kind is CombatEventKind.PlayerHurt or CombatEventKind.PlayerKnockedOut ? 1 : 0;
            knockOuts += happened.Kind == CombatEventKind.PlayerKnockedOut ? 1 : 0;
        }

        /// <summary>Nobody is near, so every creature should be strolling through the streets.</summary>
        private IEnumerator Patrol(AutoplayDriver driver)
        {
            yield return driver.Begin("patrol", new Vector3(0f, 12.6f, -15f));
            List<float> before = simulation.Creatures.Select(creature => creature.Current.Stride).ToList();
            yield return driver.Wait(10f);
            float slowest = simulation.Creatures.Select((creature, i) => creature.Current.Stride - before[i]).Min();
            driver.Check("creatures", simulation.AliveCount, 8f, 8f, "");
            driver.Check("shortest walk in 10 s", slowest, 15f, 70f, "m");
            SimulatedCreature seen = Nearest(driver);
            driver.LookAt(seen.Current.ToWorld(CreatureShape.BodyCentre));
            yield return driver.Wait(0.5f);
            yield return driver.Screenshot("from-the-roof");
        }

        /// <summary>Standing still in front of a creature has to hurt, and the wind-up has to leave time to react.</summary>
        private IEnumerator Stomp(AutoplayDriver driver)
        {
            SimulatedCreature creature = simulation.Creatures[0];
            yield return driver.Begin("stomp", creature.Current.ToWorld(new Vector3(0f, 0.1f, 12f)));
            driver.LookAt(creature.Current.ToWorld(CreatureShape.BodyCentre));
            yield return driver.Screenshot("approach");
            yield return Watch(driver, creature, () => creature.Current.Mode == CreatureMode.Stomp, 12f);
            driver.Measure();
            driver.LookAt(creature.Current.Position + Vector3.up);
            yield return driver.Until(() => creature.Current.ModeTime > 0.7f, 1f);
            yield return driver.Screenshot("wind-up");
            yield return Watch(driver, creature, () => driver.State.Damage > 0f, 2f);
            driver.Check("time to react", driver.Seconds, 0.7f, 1.2f, "s");
            driver.Check("damage", driver.State.Damage, 35f, 45f, "");
            yield return driver.Wait(0.1f);
            yield return driver.Screenshot("landed");
        }

        /// <summary>Bolts must hit someone who stands still, and miss most of the time if they keep changing direction.</summary>
        private IEnumerator Bolts(AutoplayDriver driver)
        {
            SimulatedCreature creature = simulation.Creatures[0];
            yield return driver.Begin("bolts", creature.Current.ToWorld(new Vector3(0f, 0.1f, 45f)));
            hits = 0;
            driver.LookAt(creature.Current.ToWorld(CreatureShape.BodyCentre));
            yield return Watch(driver, creature, () => simulation.Bolts.Count > 1, 5f);
            yield return driver.Screenshot("volley");
            yield return Watch(driver, creature, () => hits > 0, 4f);
            driver.Check("time until the first hit, standing still", driver.Seconds, 0.5f, 4f, "s");

            // Running across its view in a straight line is not enough, because it aims ahead.
            yield return driver.Begin("bolts", creature.Current.ToWorld(new Vector3(-7f, 0.1f, 42f)));
            fired = hits = 0;
            Vector3 along = creature.Current.Rotation * Vector3.forward;
            while (driver.Seconds < 5f && hits == 0)
            {
                driver.LookAt(driver.Position + along * 20f + Vector3.up);
                driver.Forward = true;
                yield return null;
            }

            driver.Check("hits on a player running straight away", hits, 1f, 1f, "");

            yield return driver.Begin("bolts", creature.Current.ToWorld(new Vector3(0f, 0.1f, 40f)));
            fired = hits = 0;
            bool pictured = false;
            float turnAt = 0f;
            while (driver.Seconds < 9f)
            {
                driver.LookAt(creature.Current.ToWorld(CreatureShape.BodyCentre));
                if (driver.Seconds > turnAt)
                {
                    turnAt = driver.Seconds + 0.45f;
                    driver.StrafeLeft = !driver.StrafeLeft;
                    driver.StrafeRight = !driver.StrafeLeft;
                }

                if (!pictured && simulation.Bolts.Any(bolt => IsIncoming(driver, creature, bolt)))
                {
                    pictured = true;
                    yield return driver.Screenshot("dodging");
                }

                yield return null;
            }

            driver.Check("hunted by the creature in front", creature.Brain.Prey != null ? 1f : 0f, 1f, 1f, "");
            driver.Check("bolts fired at a weaving player", fired, 3f, 20f, "");
            driver.Check("of those that hit", 100f * hits / Mathf.Max(1, fired), 0f, 50f, "%");
        }

        /// <summary>
        /// Darts go exactly where the crosshair is. Behind the lower edge of the throat is only the far end of
        /// the street, so this fails if the crosshair measures past the ember.
        /// </summary>
        private IEnumerator Darts(AutoplayDriver driver)
        {
            SimulatedCreature creature = simulation.Creatures[0];
            float Health() => creature.Current.Embers[CreatureShape.ThroatEmber];
            IEnumerator Volley(int count, float below)
            {
                for (int i = 0; i < count; i++)
                {
                    float end = driver.Seconds + 0.08f;
                    bool pressed = false;
                    int used = driver.State.DartsUsed;
                    while (driver.Seconds < end || !pressed)
                    {
                        pressed = driver.Seconds >= end - 0.04f;
                        driver.Fire = pressed;
                        driver.LookAt(creature.Current.ToWorld(CreatureShape.Embers[CreatureShape.ThroatEmber]) + Vector3.down * below);
                        yield return null;
                    }

                    driver.Fire = false;
                    yield return driver.Until(() => driver.State.DartsUsed > used, 0.04f);
                    if (i <= 1)
                    {
                        yield return driver.Screenshot($"aimed-{below * 100f:0}-cm-below-{i + 1}");
                    }

                    yield return driver.Wait(0.1f);
                }
            }

            yield return driver.Begin("darts", creature.Current.ToWorld(new Vector3(0f, 0.1f, 35f)));
            float before = Health();
            yield return Watch(driver, creature, () => false, 0.3f);
            yield return Volley(3, 1f);
            driver.Check("damage when aiming just below the ember", before - Health(), 0f, 0f, "");
            yield return Volley(3, 0.5f);
            driver.Check("damage when aiming at its lower edge", before - Health(), 18f, 18f, "");
            yield return Volley(6, 0f);
            driver.Check("damage with all darts", before - Health(), 54f, 54f, "");
            yield return Volley(1, 0f);
            driver.Check("damage after that", before - Health(), 54f, 54f, "");
            driver.Check("darts used", driver.State.DartsUsed, 12f, 12f, "");
            driver.Check("hunted by the creature", creature.Brain.Prey != null ? 1f : 0f, 1f, 1f, "");
        }

        /// <summary>Two shots that a person aims, and a third that the launcher does not have.</summary>
        private IEnumerator HeavyBolt(AutoplayDriver driver)
        {
            SimulatedCreature creature = First(CreatureKind.Lanternback);
            float before = creature.Current.Embers[CreatureShape.ThroatEmber];
            yield return driver.Begin("heavy-bolt", creature.Current.ToWorld(new Vector3(0f, 0.1f, 20f)),
                new Loadout { Ranged = RangedWeapon.HeavyBolt });
            yield return Press(driver, creature, 3);
            driver.Check("damage with both shots", before - creature.Current.Embers[CreatureShape.ThroatEmber], 72f, 72f, "");
            driver.Check("shots used", driver.State.DartsUsed, 2f, 2f, "");
        }

        /// <summary>From afar, only the middle one of six projectiles hits.</summary>
        private IEnumerator Scatter(AutoplayDriver driver)
        {
            SimulatedCreature creature = First(CreatureKind.Lanternback);
            float before = creature.Current.Embers[CreatureShape.ThroatEmber];
            yield return driver.Begin("scatter", creature.Current.ToWorld(new Vector3(0f, 0.1f, 20f)),
                new Loadout { Melee = MeleeWeapon.Lance, Ranged = RangedWeapon.Scatter });
            yield return Press(driver, creature, 1);
            driver.Check("damage of a shot from afar", before - creature.Current.Embers[CreatureShape.ThroatEmber], 3f, 9f, "");
            driver.Check("shots used", driver.State.DartsUsed, 1f, 1f, "");
        }

        /// <summary>What a strike shows has to be what it can hit.</summary>
        private IEnumerator Reach(AutoplayDriver driver)
        {
            Vector3 start = UnityEngine.Object.FindAnyObjectByType<PrototypeSession>().SpawnPoint;
            foreach (MeleeWeapon weapon in new[] { MeleeWeapon.TwinBlades, MeleeWeapon.Lance, MeleeWeapon.Maul })
            {
                yield return driver.Begin($"reach-{weapon}".ToLowerInvariant(), start, new Loadout { Melee = weapon });
                float reach = simulation.TuningOf(driver.State).StrikeReach;
                driver.Strike = true;
                yield return driver.Until(() => driver.State.StrikeTimer > 0f, 0.2f);
                yield return driver.Wait(0.08f);
                Renderer ball = GameObject.Find("Strike reach").GetComponent<Renderer>();
                driver.Check("shown while it can hit", ball.enabled ? ball.bounds.extents.y : 0f, reach - 0.05f, reach + 0.05f, "m");
                yield return driver.Screenshot("ready");
                driver.Strike = false;
                yield return driver.Wait(0.5f);
                driver.Check("shown after that", ball.enabled ? 1f : 0f, 0f, 0f, "");
            }
        }

        private static IEnumerator Press(AutoplayDriver driver, SimulatedCreature creature, int times)
        {
            Vector3 Throat() => creature.Current.ToWorld(CreatureShape.Embers[CreatureShape.ThroatEmber]);
            for (int i = 0; i < times; i++)
            {
                for (float end = driver.Seconds + 0.95f; driver.Seconds < end;)
                {
                    driver.LookAt(Throat());
                    driver.Fire = driver.Seconds > end - 0.06f;
                    yield return null;
                }

                driver.Fire = false;
                yield return driver.Screenshot($"shot-{i + 1}");
            }
        }

        /// <summary>Close, and coming from the creature that the camera looks at.</summary>
        private static bool IsIncoming(AutoplayDriver driver, SimulatedCreature creature, EmberBolt bolt)
        {
            Vector3 way = bolt.Position - driver.Position;
            return way.magnitude is > 6f and < 13f && Vector3.Angle(way, creature.Current.Position - driver.Position) < 30f;
        }

        /// <summary>Flying straight at its face must fail: the head strikes first and cuts the line.</summary>
        private IEnumerator Charge(AutoplayDriver driver)
        {
            SimulatedCreature creature = simulation.Creatures[0];
            yield return driver.Begin("charge", creature.Current.ToWorld(new Vector3(0f, 0.1f, 24f)));

            // Wait out a volley first, so that the creature is ready again.
            yield return Watch(driver, creature, () => creature.Current.Mode == CreatureMode.Walk && creature.Current.AttackCooldown < 0.1f, 6f);
            hits = 0;
            float health = creature.Current.Embers[CreatureShape.ThroatEmber];
            driver.Line = true;
            yield return Watch(driver, creature, () => driver.State.Right.Attached, 0.5f);
            driver.Jump = true;
            yield return Watch(driver, creature, () => creature.Current.Mode == CreatureMode.Snap, 2f);
            driver.Measure();
            float closest = float.PositiveInfinity;
            yield return Watch(driver, creature, () =>
            {
                closest = Mathf.Min(closest, Vector3.Distance(driver.Position, creature.Current.ToWorld(CreatureShape.Embers[0])));
                return hits > 0;
            }, 1f);
            driver.Check("hits taken", hits, 1f, 1f, "");
            driver.Check("time from the first sign to the hit", driver.Seconds, 0.3f, 0.45f, "s");
            driver.Check("lines left", driver.State.AnyLineAttached ? 1f : 0f, 0f, 0f, "");
            driver.Check("damage done to it", health - creature.Current.Embers[CreatureShape.ThroatEmber], 0f, 0f, "");
            yield return driver.Screenshot("snapped");
        }

        /// <summary>Goes in again and again without waiting for an opening. That has to cost a lot of health.</summary>
        private IEnumerator Reckless(AutoplayDriver driver)
        {
            SimulatedCreature creature = simulation.Creatures[1];
            yield return driver.Begin("reckless", creature.Current.ToWorld(new Vector3(0f, 0.1f, 30f)));
            hits = knockOuts = 0;
            int passes = 0;
            while (creature.Current.Alive && driver.Seconds < 40f && knockOuts == 0)
            {
                passes++;
                yield return Dive(driver, creature);
            }

            driver.Check("hits per pass", hits / (float)passes, 0.4f, 1.5f, "");
            driver.Check("hits taken", hits, 3f, 12f, "");
        }

        /// <summary>A line on the nearest ember from wherever the player is, and straight in.</summary>
        private static IEnumerator Dive(AutoplayDriver driver, SimulatedCreature creature)
        {
            Vector3 away = Vector3.ProjectOnPlane(driver.Position - creature.Current.Position, Vector3.up).normalized;
            yield return Watch(driver, creature, () =>
            {
                driver.LookAt(creature.Current.Position + away * 30f);
                driver.Forward = true;
                return Vector3.Distance(driver.Position, creature.Current.Position) > 18f;
            }, 2f);
            driver.Forward = false;
            yield return Strike(driver, creature, NearestEmber(driver, creature), 0);
        }

        /// <summary>
        /// Kills one creature the way a careful player would: keep moving at the edge of its reach, go in
        /// while it recovers from an attack, strike in passing and get out.
        /// </summary>
        private IEnumerator Hunt(AutoplayDriver driver)
        {
            SimulatedCreature creature = simulation.Creatures[1];
            yield return driver.Begin("hunt", creature.Current.ToWorld(new Vector3(14f, 0.1f, 14f)));
            hits = knockOuts = 0;
            int passes = 0;
            while (creature.Current.Alive && driver.Seconds < 75f && knockOuts == 0)
            {
                passes++;
                yield return AwaitOpening(driver, creature);
                yield return Pass(driver, creature, passes);
            }

            driver.Check("embers left", creature.Current.EmbersLeft, 0f, 0f, "");
            driver.Check("time to kill", driver.Seconds, 15f, 75f, "s");
            driver.Check("passes", passes, 3f, 25f, "");
            driver.Check("hits taken", hits, 1f, 12f, "");
            driver.Check("knock-outs", knockOuts, 0f, 0f, "");
            yield return driver.Wait(1f);
            driver.LookAt(creature.Current.Position + Vector3.up * 3f);
            yield return driver.Wait(0.5f);
            yield return driver.Screenshot("down");
        }

        /// <summary>Baits charges, gets out of the lane and strikes the core while it is open.</summary>
        private IEnumerator Kilnhorn(AutoplayDriver driver)
        {
            SimulatedCreature creature = First(CreatureKind.Kilnhorn);
            float Health() => creature.Current.Embers[CreatureBody.Core];
            yield return driver.Begin("kilnhorn", creature.Current.ToWorld(new Vector3(0f, 0.1f, 22f)));
            hits = knockOuts = 0;
            int charges = 0;
            float shutDamage = 0f;
            while (creature.Current.Alive && driver.Seconds < 75f && knockOuts == 0)
            {
                // Stay in its sight and out of its reach until it winds up.
                float before = Health();
                yield return KeepAway(driver, creature, 18f, () => creature.Current.Mode == CreatureMode.Charge, 8f);
                shutDamage += before - Health();
                if (creature.Current.Mode != CreatureMode.Charge)
                {
                    continue;
                }

                charges++;
                if (charges == 1)
                {
                    yield return driver.Until(() => creature.Current.ModeTime > 0.6f, 1f);
                    yield return driver.Screenshot("charge");
                }

                // Out of the lane, to the side where the player already is.
                Vector3 lane = creature.Current.Rotation * Vector3.forward;
                Vector3 side = Vector3.Cross(Vector3.up, lane);
                side *= Vector3.Dot(side, driver.Position - creature.Current.Position) < 0f ? -1f : 1f;
                driver.LookAt(driver.Position + side * 20f);
                driver.Forward = true;
                yield return driver.Until(() => creature.Current.Mode != CreatureMode.Charge, 4f);
                driver.Forward = false;
                if (charges == 1)
                {
                    driver.LookAt(creature.Current.ToWorld(creature.Current.Body.Embers[CreatureBody.Core]));
                    yield return driver.Wait(0.25f);
                    yield return driver.Screenshot("open");
                }

                while (creature.Current.Mode == CreatureMode.Overheat && creature.Current.ModeTime < 2.4f)
                {
                    yield return Strike(driver, creature, CreatureBody.Core, charges);
                }
            }

            driver.Check("core health left", Health(), 0f, 0f, "");
            driver.Check("damage while it was shut", shutDamage, 0f, 0f, "");
            driver.Check("time to kill", driver.Seconds, 8f, 75f, "s");
            driver.Check("charges", charges, 2f, 12f, "");
            driver.Check("hits taken", hits, 0f, 8f, "");
            driver.Check("knock-outs", knockOuts, 0f, 0f, "");
        }

        /// <summary>Bursts both knees in passing, and then strikes the crown until it gets up.</summary>
        private IEnumerator Wickstrider(AutoplayDriver driver)
        {
            SimulatedCreature creature = First(CreatureKind.Wickstrider);
            yield return driver.Begin("wickstrider", creature.Current.ToWorld(new Vector3(0f, 0.1f, 20f)));
            hits = knockOuts = 0;
            int falls = 0;
            bool pictured = false;
            while (creature.Current.Alive && driver.Seconds < 75f && knockOuts == 0)
            {
                yield return KeepAway(driver, creature, 13f, () => IsOpen(creature.Current), 5f);
                if (!pictured)
                {
                    pictured = true;
                    driver.LookAt(creature.Current.ToWorld(creature.Current.Body.Embers[0]));
                    yield return driver.Wait(0.1f);
                    yield return driver.Screenshot("standing");
                }

                yield return StrikeInPassing(driver, creature, NearestOpen(driver, creature));
                if (creature.Current.Mode != CreatureMode.Fallen)
                {
                    continue;
                }

                falls++;
                yield return driver.Until(() => creature.Current.ModeTime > Tuning.Wickstrider.FallTime, 2f);
                if (falls == 1)
                {
                    driver.LookAt(creature.Current.ToWorld(creature.Current.Body.Centre));
                    yield return driver.Wait(0.2f);
                    yield return driver.Screenshot("fallen");
                }

                while (creature.Current.Mode == CreatureMode.Fallen && knockOuts == 0)
                {
                    // Each new run at it makes the strike faster.
                    yield return KeepAway(driver, creature, 9f, () => Away(driver, creature) > 8f, 0.7f);
                    yield return Strike(driver, creature, CreatureBody.Crown, 0);
                }
            }

            driver.Check("crown health left", creature.Current.Embers[CreatureBody.Crown], 0f, 0f, "");
            driver.Check("time to kill", driver.Seconds, 8f, 75f, "s");
            driver.Check("falls", falls, 1f, 4f, "");
            driver.Check("hits taken", hits, 0f, 10f, "");
            driver.Check("knock-outs", knockOuts, 0f, 0f, "");
        }

        /// <summary>Strikes the lanterns one after another, as soon as it has fired its spiral.</summary>
        private IEnumerator Gloamdrift(AutoplayDriver driver)
        {
            SimulatedCreature creature = First(CreatureKind.Gloamdrift);
            yield return driver.Begin("gloamdrift", creature.Current.ToWorld(new Vector3(0f, 0.1f, 18f)));
            hits = knockOuts = fired = 0;
            int relit = 0;
            void CountRelit(CombatEvent happened) => relit += happened.Kind == CombatEventKind.EmbersRelit ? 1 : 0;
            simulation.Happened += CountRelit;
            yield return KeepAway(driver, creature, 16f, () => fired > 20, 8f);
            driver.LookAt(creature.Current.ToWorld(creature.Current.Body.Centre));
            yield return driver.Screenshot("spiral");
            while (creature.Current.Alive && driver.Seconds < 75f && knockOuts == 0)
            {
                bool started = creature.Current.Relight > 0f;
                yield return KeepAway(driver, creature, 11f, () => started || IsOpen(creature.Current), 5f);
                int lantern = NearestOpen(driver, creature);
                yield return StrikeInPassing(driver, creature, lantern);
                if (!started && creature.Current.Relight > 0f)
                {
                    driver.LookAt(creature.Current.ToWorld(creature.Current.Body.Embers[lantern]));
                    yield return driver.Wait(0.1f);
                    yield return driver.Screenshot("first-lantern");
                }
            }

            simulation.Happened -= CountRelit;
            driver.Check("lanterns left", creature.Current.EmbersLeft, 0f, 0f, "");
            driver.Check("time to kill", driver.Seconds, 5f, 75f, "s");
            driver.Check("times it lit up again", relit, 0f, 5f, "");
            driver.Check("hits taken", hits, 0f, 10f, "");
            driver.Check("knock-outs", knockOuts, 0f, 0f, "");
        }

        /// <summary>
        /// For weak points high up, with nothing solid behind them: runs to their side of the creature, pulls
        /// itself towards the body and strikes on the way.
        /// </summary>
        private static IEnumerator StrikeInPassing(AutoplayDriver driver, SimulatedCreature creature, int ember)
        {
            const float strikeDistance = 3.5f;
            CreatureBody body = creature.Current.Body;

            // From here, the straight way to the body leads past the weak point.
            Vector3 aside = Vector3.ProjectOnPlane(body.Embers[ember], Vector3.up);
            float chest = driver.Tuning.ChestHeight;
            float share = (body.Embers[ember].y - chest) / (body.Centre.y - chest);
            Vector3 outward = aside / (1f - share);
            float end = driver.Seconds + 2f;
            while (driver.Seconds < end && creature.Current.Alive)
            {
                Vector3 place = creature.Current.ToWorld(outward);
                driver.LookAt(new Vector3(place.x, driver.Position.y + 1.5f, place.z));
                driver.Forward = true;
                if (Vector3.ProjectOnPlane(place - driver.Position, Vector3.up).magnitude < 1f)
                {
                    break;
                }

                yield return null;
            }

            driver.Forward = false;
            Vector3 Target() => creature.Current.ToWorld(body.Embers[ember]);
            float Distance() => Vector3.Distance(driver.Position + Vector3.up * driver.Tuning.ChestHeight, Target());
            driver.LookAt(creature.Current.ToWorld(body.Centre));
            yield return driver.Wait(0.12f);
            driver.Line = true;
            end = driver.Seconds + 1.5f;
            while (driver.Seconds < end && creature.Current.Alive && Distance() > strikeDistance)
            {
                driver.LookAt(creature.Current.ToWorld(body.Centre));
                driver.Jump = driver.State.Right.Attached;
                yield return null;
            }

            driver.Strike = Distance() <= strikeDistance;
            yield return driver.Wait(0.06f);
            if (driver.Strike)
            {
                yield return driver.Screenshot($"strike-{ember}");
            }

            driver.Strike = driver.Line = driver.Jump = false;
            yield return driver.Until(() => driver.State.Grounded, 1.5f);
        }

        private CreatureTuning Tuning => simulation.Tuning;

        private SimulatedCreature First(CreatureKind kind) => simulation.Creatures.First(creature => creature.Kind == kind);

        private static int NearestOpen(AutoplayDriver driver, SimulatedCreature creature)
        {
            return Enumerable.Range(0, creature.Current.Body.Embers.Count).Where(creature.Current.IsOpen)
                .OrderBy(i => Vector3.Distance(creature.Current.ToWorld(creature.Current.Body.Embers[i]), driver.Position))
                .FirstOrDefault();
        }

        private static float Away(AutoplayDriver driver, SimulatedCreature creature)
        {
            return Vector3.ProjectOnPlane(driver.Position - creature.Current.Position, Vector3.up).magnitude;
        }

        /// <summary>Keeps running around the creature at a distance, which also evades most bolts.</summary>
        private static IEnumerator KeepAway(AutoplayDriver driver, SimulatedCreature creature, float distance, Func<bool> until, float timeout)
        {
            float end = driver.Seconds + timeout;
            while (driver.Seconds < end && creature.Current.Alive && !until())
            {
                Vector3 away = Vector3.ProjectOnPlane(driver.Position - creature.Current.Position, Vector3.up);

                // Turns back as soon as a stab has stopped aiming.
                bool committed = creature.Current.Mode == CreatureMode.Stab && creature.Current.ModeTime is > 0.42f and < 0.8f;
                Vector3 place = creature.Current.Position + Quaternion.Euler(0f, committed ? -40f : 30f, 0f) * away.normalized * distance;
                driver.LookAt(new Vector3(place.x, driver.Position.y + 1.5f, place.z));
                driver.Forward = true;
                yield return null;
            }

            driver.Forward = false;
        }

        /// <summary>Circles out of reach until the creature has just attacked, or reels from a burst ember.</summary>
        private IEnumerator AwaitOpening(AutoplayDriver driver, SimulatedCreature creature)
        {
            float end = driver.Seconds + 6f;
            while (driver.Seconds < end && creature.Current.Alive && !IsOpen(creature.Current))
            {
                Vector3 away = Vector3.ProjectOnPlane(driver.Position - creature.Current.Position, Vector3.up);
                Vector3 around = Quaternion.Euler(0f, 30f, 0f) * away.normalized * 13f;
                driver.LookAt(creature.Current.Position + around + Vector3.up * 1.5f);
                driver.Forward = true;
                yield return null;
            }

            driver.Forward = false;
        }

        private bool IsOpen(in CreatureState creature)
        {
            // After a stab or a sweep, a Wickstrider first has to take its leg or arm back.
            bool recovers = creature.Mode is CreatureMode.Stab or CreatureMode.Sweep
                && creature.ModeTime > (creature.Mode == CreatureMode.Stab ? Tuning.Wickstrider.StabWindup : Tuning.Wickstrider.SweepWindup
                    + Tuning.Wickstrider.SweepDuration);
            return recovers || creature.Mode == CreatureMode.Stagger || (creature.Mode == CreatureMode.Walk && creature.AttackCooldown > 0.8f);
        }

        private static IEnumerator Pass(AutoplayDriver driver, SimulatedCreature creature, int pass)
        {
            int ember = NearestEmber(driver, creature);

            // Run to the side of the creature that the ember is on. The legs do not block the way.
            float end = driver.Seconds + 2f;
            while (driver.Seconds < end && creature.Current.Alive)
            {
                Vector3 place = creature.Current.ToWorld(Approach(driver, creature, ember));
                driver.LookAt(place + Vector3.up * 1.5f);
                driver.Forward = true;
                if (Vector3.ProjectOnPlane(place - driver.Position, Vector3.up).magnitude < 2.5f)
                {
                    break;
                }

                yield return null;
            }

            driver.Forward = false;
            yield return Strike(driver, creature, ember, pass);
        }

        /// <summary>Attaches to an ember, reels in, strikes within reach and lets go. Takes pictures of the first passes.</summary>
        private static IEnumerator Strike(AutoplayDriver driver, SimulatedCreature creature, int ember, int pass)
        {
            const float strikeDistance = 3.6f;
            Vector3 Target() => creature.Current.ToWorld(creature.Current.Body.Embers[ember]);
            float Distance() => Vector3.Distance(driver.Position + Vector3.up * driver.Tuning.ChestHeight, Target());
            driver.LookAt(Target());
            yield return driver.Wait(0.12f);
            driver.Line = true;
            float end = driver.Seconds + 1.5f;
            while (driver.Seconds < end && creature.Current.Alive && Distance() > strikeDistance)
            {
                driver.LookAt(Target());
                driver.Jump = driver.State.Right.Attached;
                yield return null;
            }

            driver.Strike = Distance() <= strikeDistance;
            yield return driver.Wait(0.06f);
            if (driver.Strike && pass is > 0 and <= 4)
            {
                yield return driver.Screenshot($"strike-{pass}");
            }

            driver.Strike = driver.Line = driver.Jump = false;
            yield return driver.Until(() => driver.State.Grounded, 1f);
        }

        private static int NearestEmber(AutoplayDriver driver, SimulatedCreature creature)
        {
            int best = -1;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < CreatureShape.Embers.Length; i++)
            {
                float distance = Vector3.Distance(creature.Current.ToWorld(Approach(driver, creature, i)), driver.Position);
                if (creature.Current.Embers[i] > 0f && distance < nearest)
                {
                    nearest = distance;
                    best = i;
                }
            }

            return Mathf.Max(0, best);
        }

        /// <summary>Where to stand for a clear line to an ember, seen from the creature.</summary>
        private static Vector3 Approach(AutoplayDriver driver, SimulatedCreature creature, int ember)
        {
            const float distance = 9f;
            Vector3 place = CreatureShape.Embers[ember];
            return Mathf.Abs(place.z) > 2f
                ? new Vector3(0f, 0f, Mathf.Sign(place.z) * distance)
                : new Vector3(Mathf.Sign(creature.Current.ToLocal(driver.Position).x) * distance, 0f, place.z);
        }

        private static IEnumerator Watch(AutoplayDriver driver, SimulatedCreature creature, Func<bool> condition, float timeout)
        {
            return driver.Until(() =>
            {
                driver.LookAt(creature.Current.ToWorld(CreatureShape.BodyCentre));
                return condition();
            }, timeout);
        }

        private SimulatedCreature Nearest(AutoplayDriver driver)
        {
            return simulation.Creatures.OrderBy(creature => Vector3.Distance(creature.Current.Position, driver.Position)).First();
        }
    }
}
