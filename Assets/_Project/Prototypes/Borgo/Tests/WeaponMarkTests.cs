#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.Core;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Sandbox.Borgo.Tests
{
    /// <summary>What weapons show has to be what the rules hit.</summary>
    public sealed class WeaponMarkTests
    {
        private CourierStage stage;
        private CreatureSimulation creatures;

        [UnitySetUp]
        public IEnumerator Load()
        {
            stage = new CourierStage();
            yield return stage.Load();
            creatures = Object.FindAnyObjectByType<CreatureSimulation>();
        }

        [UnityTearDown]
        public IEnumerator Unload() => stage.Unload();

        [UnityTest]
        public IEnumerator AStrikeShowsItsReachExactlyWhileItCanHit([Values] MeleeWeapon weapon)
        {
            yield return stage.Begin(CourierStage.Square, (t, _) => new PlayerCommand
                { Strike = t > 0.1f, HasLoadout = true, Loadout = new Loadout { Melee = weapon } });

            // The scene has a player of its own.
            Renderer ball = Find("Strike reach").OrderBy(found => Vector3.Distance(found.transform.position, CourierStage.Square)).First();
            int shown = 0;
            bool couldHit = false;
            for (int frame = 0; frame < 80; frame++)
            {
                yield return null;
                PlayerState state = stage.Player.Current;
                CreatureTuning tuning = creatures.TuningOf(state);
                // This frame is not drawn yet, so the ball still shows the one before.
                if (couldHit)
                {
                    shown++;
                    Assert.That(ball.enabled, Is.True, "It can hit, and nothing shows it");
                    Assert.That(ball.transform.lossyScale.x, Is.EqualTo(tuning.StrikeReach).Within(0.001f));
                }

                couldHit = CreatureCombat.CanHit(state, tuning);
            }

            Assert.That(shown, Is.GreaterThan(5));
            Assert.That(ball.enabled, Is.False, "It stays although nothing can be hit any more");
        }

        [UnityTest]
        public IEnumerator AStrikeThatHitsInItsFirstStepTurnsGoldToo()
        {
            Vector3 Above() => creatures.Creatures[0].Current.ToWorld(CreatureShape.Embers[CreatureShape.BackEmber]) + Vector3.up * 2f;
            yield return stage.Begin(Above(), (_, _) => new PlayerCommand { Strike = true }, settleFrames: 0);

            // As if the strike before this one had hit something.
            PlayerState player = stage.Player.Current;
            player.StrikeSpent = true;
            typeof(SimulatedPlayer).GetProperty("Current").SetValue(stage.Player, player);
            for (int frame = 0; frame < 4; frame++) yield return null;

            Assert.That(stage.Player.Current.StrikeSpent, Is.True, "It did not hit");
            Renderer ball = Find("Strike reach").OrderBy(found => Vector3.Distance(found.transform.position, Above())).First();
            var painted = new MaterialPropertyBlock();
            ball.GetPropertyBlock(painted);
            Assert.That(ball.enabled, Is.True);
            Assert.That(painted.GetColor("_Color").r, Is.GreaterThan(0.9f));
        }

        [UnityTest]
        public IEnumerator EveryProjectileShowsWhereItEnded([Values] RangedWeapon weapon)
        {
            var ends = new List<Vector3>();
            void Note(CombatEvent happened)
            {
                if (happened.Kind == CombatEventKind.DartFired) ends.Add(happened.Position);
            }

            creatures.Happened += Note;
            yield return stage.Begin(CourierStage.Square, (t, _) => new PlayerCommand
            {
                Aim = Vector3.back, FireAim = Vector3.back, Fire = t > 0.1f,
                HasLoadout = true, Loadout = new Loadout { Ranged = weapon },
            });
            for (int frame = 0; frame < 20; frame++) yield return null;

            creatures.Happened -= Note;
            Assert.That(ends, Has.Count.EqualTo(creatures.TuningOf(stage.Player.Current).DartPellets));
            Assert.That(Find("Shot end").Select(mark => mark.transform.position), Is.EquivalentTo(ends));
            for (int frame = 0; frame < 60; frame++) yield return null;
            Assert.That(Find("Shot end"), Is.Empty, "The marks stay forever");
        }

        private static Renderer[] Find(string name) =>
            Object.FindObjectsByType<Renderer>().Where(found => found.name == name).ToArray();
    }
}
#endif
