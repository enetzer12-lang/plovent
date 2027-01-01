using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Autoplay
{
    /// <summary>
    /// Fights in a scene with creatures. Run them with
    /// <c>autoplay --scene Assets/_Project/Prototypes/Borgo/Borgo.unity --route hunt</c>.
    /// </summary>
    public sealed class CreatureRoutes
    {
        private readonly CreatureSimulation simulation;

        public CreatureRoutes(CreatureSimulation simulation)
        {
            this.simulation = simulation;
        }

        public IEnumerable<(string name, Func<AutoplayDriver, IEnumerator> play)> All()
        {
            yield return ("patrol", Patrol);
            yield return ("stomp", Stomp);
            yield return ("hunt", Hunt);
        }

        /// <summary>Nobody is near, so every creature should be strolling through the streets.</summary>
        private IEnumerator Patrol(AutoplayDriver driver)
        {
            yield return driver.Begin("patrol", new Vector3(0f, 12.6f, -15f));
            List<float> before = simulation.Creatures.Select(creature => creature.Current.Stride).ToList();
            yield return driver.Wait(10f);
            float slowest = simulation.Creatures.Select((creature, i) => creature.Current.Stride - before[i]).Min();
            driver.Check("creatures", simulation.AliveCount, 5f, 5f, "");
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
            yield return driver.Begin("stomp", creature.Current.ToWorld(new Vector3(0f, 0.1f, 24f)));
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

        /// <summary>Kills one creature the way a player would: line on, reel in, strike in passing, repeat.</summary>
        private IEnumerator Hunt(AutoplayDriver driver)
        {
            SimulatedCreature creature = simulation.Creatures[1];
            yield return driver.Begin("hunt", creature.Current.ToWorld(new Vector3(3f, 0.1f, 26f)));
            int passes = 0;
            while (creature.Current.Alive && driver.Seconds < 60f)
            {
                passes++;
                yield return Pass(driver, creature, passes);
            }

            driver.Check("embers left", creature.Current.EmbersLeft, 0f, 0f, "");
            driver.Check("time to kill", driver.Seconds, 4f, 45f, "s");
            driver.Check("passes", passes, 3f, 25f, "");
            yield return driver.Wait(1f);
            driver.LookAt(creature.Current.Position + Vector3.up * 3f);
            yield return driver.Wait(0.5f);
            yield return driver.Screenshot("down");
        }

        private static IEnumerator Pass(AutoplayDriver driver, SimulatedCreature creature, int pass)
        {
            const float strikeDistance = 3.6f;
            int ember = NearestEmber(driver, creature);
            Vector3 Target() => creature.Current.ToWorld(CreatureShape.Embers[ember]);
            float Distance() => Vector3.Distance(driver.Position + Vector3.up * driver.Tuning.ChestHeight, Target());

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
            driver.LookAt(Target());
            yield return driver.Wait(0.12f);
            driver.Left = true;
            end = driver.Seconds + 1.5f;
            while (driver.Seconds < end && creature.Current.Alive && Distance() > strikeDistance)
            {
                driver.LookAt(Target());
                driver.Jump = driver.State.Left.Attached;
                yield return null;
            }

            driver.Strike = Distance() <= strikeDistance;
            yield return driver.Wait(0.06f);
            if (driver.Strike && pass <= 4)
            {
                yield return driver.Screenshot($"strike-{pass}");
            }

            driver.Strike = driver.Left = driver.Jump = false;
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
