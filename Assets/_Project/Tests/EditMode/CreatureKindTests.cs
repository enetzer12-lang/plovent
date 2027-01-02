using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>Each kind of creature is killed in its own way and attacks in its own way.</summary>
    public sealed class CreatureKindTests
    {
        private const float DeltaTime = 0.02f;

        private CreatureTuning tuning;

        [SetUp]
        public void ResetTuning()
        {
            tuning = new CreatureTuning();
        }

        [Test]
        public void EveryKind_HasAWeakPointForEachHealthValue()
        {
            foreach (CreatureKind kind in Enum.GetValues(typeof(CreatureKind)))
            {
                Vector3 health = tuning.EmberHealthOf(kind);
                for (int i = 0; i < 3; i++)
                {
                    Assert.That(health[i] > 0f, Is.EqualTo(i < CreatureBody.Of(kind).Embers.Count), $"{kind} {i}");
                }

                Assert.That(Standing(kind).EmbersLeft, Is.EqualTo(CreatureBody.Of(kind).Embers.Count));
            }
        }

        // --- Kilnhorn --------------------------------------------------------------------------------

        [Test]
        public void Kilnhorn_OpensItsCoreOnlyAfterACharge()
        {
            CreatureState state = Standing(CreatureKind.Kilnhorn);
            Vector3 above = state.ToWorld(state.Body.Embers[CreatureBody.Core]) + Vector3.up * 2f;
            Assert.That(CreatureCombat.TryFindEmber(state, above, above, tuning, out _, out _), Is.False);
            Assert.That(CreatureCombat.TryFindEmber(state, above, above, tuning, out _, out _, shut: true), Is.True);
            float distance = 50f;
            Assert.That(CreatureCombat.TryFindEmberAhead(state, above, Vector3.down, ref distance, out _), Is.False);

            state = Charge(state, 20f, out float openFor, out float length);
            Assert.That(length, Is.EqualTo(20f).Within(4f));
            Assert.That(openFor, Is.EqualTo(tuning.Kilnhorn.OverheatTime).Within(0.05f));
            Assert.That(state.Mode, Is.EqualTo(CreatureMode.Walk));
            Assert.That(state.IsOpen(CreatureBody.Core), Is.False, "It has cooled down.");
        }

        [Test]
        public void Kilnhorn_ChargesThroughWhoeverStandsInTheWayButNotItsRider()
        {
            CreatureState state = Standing(CreatureKind.Kilnhorn);
            state.Mode = CreatureMode.Charge;
            PlayerState ahead = PlayerState.At(new Vector3(0f, 0f, 5.5f));
            PlayerState beside = PlayerState.At(new Vector3(4.5f, 0f, 0f));
            PlayerState above = PlayerState.At(new Vector3(0f, 8f, 0f));
            PlayerState rider = PlayerState.At(new Vector3(0f, 5.1f, 1f));
            rider.Grounded = true;
            Assert.That(CreatureCombat.ChargeHits(state, ahead, tuning), Is.True);
            Assert.That(CreatureCombat.ChargeHits(state, beside, tuning), Is.False);
            Assert.That(CreatureCombat.ChargeHits(state, above, tuning), Is.False);
            Assert.That(CreatureCombat.ChargeHits(state, rider, tuning), Is.False);
            rider.Grounded = false;
            Assert.That(CreatureCombat.ChargeHits(state, rider, tuning), Is.True);
        }

        [Test]
        public void Kilnhorn_LeavesTimeForAtLeastTwoStrikesButNeedsMoreThanOneCharge()
        {
            Assert.That(tuning.Kilnhorn.OverheatTime, Is.GreaterThan(tuning.StrikeTime * 2f + 1f));
            Assert.That(tuning.Kilnhorn.CoreHealth, Is.GreaterThan(tuning.FastStrikeDamage * 2f));
        }

        // --- Wickstrider -----------------------------------------------------------------------------

        [Test]
        public void Wickstrider_FallsWithoutItsKneesAndOnlyThenItsCrownIsOpen()
        {
            CreatureState state = Standing(CreatureKind.Wickstrider);
            Assert.That(state.IsOpen(CreatureBody.Crown), Is.False);
            CreatureMotor.Damage(ref state, CreatureBody.LeftKnee, tuning.Wickstrider.KneeHealth, tuning);
            Assert.That(state.Mode, Is.EqualTo(CreatureMode.Stagger));
            CreatureMotor.Damage(ref state, CreatureBody.RightKnee, tuning.Wickstrider.KneeHealth, tuning);
            Assert.That(state.Mode, Is.EqualTo(CreatureMode.Fallen));

            state = Run(state, default, tuning.Wickstrider.FallTime + 0.1f);
            Assert.That(state.IsOpen(CreatureBody.Crown), Is.True);
            float chest = new MovementTuning().ChestHeight;
            float height = state.ToWorld(state.Body.Embers[CreatureBody.Crown]).y;
            Assert.That(height - chest, Is.LessThan(tuning.StrikeReach + CreatureShape.EmberRadius), "A standing player must reach it.");

            CreatureMotor.Damage(ref state, CreatureBody.Crown, tuning.Wickstrider.CrownHealth, tuning);
            Assert.That(state.Alive, Is.False);
        }

        [Test]
        public void Wickstrider_StandsUpWithBurningKneesButItsCrownStaysHurt()
        {
            CreatureState state = Standing(CreatureKind.Wickstrider);
            CreatureMotor.Damage(ref state, CreatureBody.LeftKnee, tuning.Wickstrider.KneeHealth, tuning);
            CreatureMotor.Damage(ref state, CreatureBody.RightKnee, tuning.Wickstrider.KneeHealth, tuning);
            CreatureMotor.Damage(ref state, CreatureBody.Crown, 50f, tuning);
            state = Run(state, default, tuning.Wickstrider.FallenTime + tuning.Wickstrider.RiseTime * 0.5f);
            Assert.That(state.Mode, Is.EqualTo(CreatureMode.Rise));
            Assert.That(state.IsOpen(CreatureBody.Crown), Is.False);
            Assert.That(state.Embers[CreatureBody.LeftKnee], Is.Zero);

            state = Run(state, default, tuning.Wickstrider.RiseTime * 0.5f + 0.1f);
            Assert.That(state.Mode, Is.EqualTo(CreatureMode.Walk));
            Assert.That(state.Drop, Is.Zero);
            Assert.That(state.Embers, Is.EqualTo(new Vector3(tuning.Wickstrider.KneeHealth, tuning.Wickstrider.KneeHealth,
                tuning.Wickstrider.CrownHealth - 50f)));
        }

        [Test]
        public void Wickstrider_AStrikeThatArrivesLateStillKillsIt()
        {
            // A server hears of a strike when the creature may already be on its way up.
            CreatureState state = Standing(CreatureKind.Wickstrider);
            CreatureMotor.Damage(ref state, CreatureBody.Crown, tuning.Wickstrider.CrownHealth, tuning);
            Assert.That(state.Alive, Is.False);
            Assert.That(state.EmbersLeft, Is.Zero);
        }

        [Test]
        public void Wickstrider_TakesALineDownWithIt()
        {
            CreatureState before = Standing(CreatureKind.Wickstrider);
            CreatureState after = before;
            after.Drop = 10f;
            PlayerState player = PlayerState.At(Vector3.zero);
            Vector3 held = new(0f, 18f, 1.1f);
            player.Left = new GrappleLine { Attached = true, Creature = 1, Anchor = held };
            CreatureContact.Carry(ref player, 0, before, after);
            Assert.That(Vector3.Distance(player.Left.Anchor, held + Vector3.down * 10f), Is.LessThan(0.001f));
        }

        [Test]
        public void Wickstrider_SweepsHighAndSpareWhoeverIsBelow()
        {
            CreatureState state = Standing(CreatureKind.Wickstrider);
            PlayerState high = PlayerState.At(new Vector3(0f, 14f, 9f));
            PlayerState low = PlayerState.At(new Vector3(0f, 7f, 9f));
            Assert.That(SweepHitsAt(state, high), Is.EqualTo(tuning.Wickstrider.SweepWindup + tuning.Wickstrider.SweepDuration * 0.5f).Within(0.06f));
            Assert.That(SweepHitsAt(state, low), Is.Null);

            // The arm comes from the left, so it reaches that side first.
            PlayerState left = PlayerState.At(new Vector3(-9f, 14f, 0f));
            PlayerState right = PlayerState.At(new Vector3(9f, 14f, 0f));
            Assert.That(SweepHitsAt(state, left), Is.LessThan(SweepHitsAt(state, right)));
            Assert.That(SweepHitsAt(state, PlayerState.At(new Vector3(0f, 14f, -9f))), Is.Null, "Its back is open.");
        }

        [TestCase(3f)]
        [TestCase(9f)]
        [TestCase(15f)]
        public void Wickstrider_TheSweepNeverSkipsAPlayer(float distance)
        {
            for (float angle = -100f; angle <= 100f; angle += 5f)
            {
                Vector3 place = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance + Vector3.up * 14f;
                Assert.That(SweepHitsAt(Standing(CreatureKind.Wickstrider), PlayerState.At(place)), Is.Not.Null, $"{angle} degrees");
            }
        }

        [Test]
        public void Wickstrider_StopsAimingBeforeTheLegComesDown()
        {
            Vector3 early = new(1f, 1f, 8f);
            CreatureState state = CreatureMotor.Step(Standing(CreatureKind.Wickstrider),
                new CreatureCommand { Attack = CreatureAttack.Stab, Target = early }, tuning, DeltaTime);
            state = Run(state, new CreatureCommand { Target = early }, tuning.Wickstrider.StabWindup - tuning.Wickstrider.StabLock);
            state = Run(state, new CreatureCommand { Target = Vector3.one * 50f }, tuning.Wickstrider.StabLock);
            Assert.That(state.Target, Is.EqualTo(early));
            Assert.That(CreatureCombat.StabHits(state, PlayerState.At(new Vector3(1f, 0f, 10f)), tuning), Is.True);
            Assert.That(CreatureCombat.StabHits(state, PlayerState.At(new Vector3(1f, 0f, 12f)), tuning), Is.False);
            float run = new MovementTuning().RunSpeed * tuning.Wickstrider.StabLock;
            Assert.That(run, Is.GreaterThan(tuning.Wickstrider.StabRadius), "Running the other way has to be enough.");
        }

        // --- Gloamdrift ------------------------------------------------------------------------------

        [Test]
        public void Gloamdrift_LightsItsLanternsAgainUnlessAllBurstInTime()
        {
            float health = tuning.Gloamdrift.LanternHealth;
            CreatureState state = Standing(CreatureKind.Gloamdrift);
            CreatureMotor.Damage(ref state, 0, health, tuning);
            state = Run(state, default, 5f);
            CreatureMotor.Damage(ref state, 1, health, tuning);
            Assert.That(state.Relight, Is.EqualTo(tuning.Gloamdrift.RelightTime - 5f).Within(0.05f), "The second one must not buy time.");
            CreatureMotor.Damage(ref state, 2, health * 0.5f, tuning);
            state = Run(state, default, tuning.Gloamdrift.RelightTime - 5f + 0.1f);
            Assert.That(state.Embers, Is.EqualTo(new Vector3(health, health, health * 0.5f)), "A hurt lantern stays hurt.");
            Assert.That(state.Relight, Is.Zero);

            for (int i = 0; i < 3; i++)
            {
                Assert.That(state.Alive, Is.True);
                CreatureMotor.Damage(ref state, i, health, tuning);
                state = Run(state, default, 3f);
            }

            Assert.That(state.Alive, Is.False);
            state = Run(state, default, 2f);
            Assert.That(state.EmbersLeft, Is.Zero, "The dead stay dark.");
        }

        [Test]
        public void Gloamdrift_ShootsToEverySideAndOncePerTurnAtThePlayer()
        {
            GloamdriftTuning drift = tuning.Gloamdrift;
            var spiral = new CreatureCommand { Attack = CreatureAttack.Spiral, Target = new Vector3(0f, 1f, 25f) };
            List<EmberBolt> bolts = Shoot(Standing(CreatureKind.Gloamdrift), spiral);
            Assert.That(bolts.Count, Is.EqualTo(drift.SpiralShots));
            Assert.That(360f % drift.SpiralStep, Is.Zero);

            PlayerState player = PlayerState.At(new Vector3(0f, 0f, 25f));
            int direct = bolts.Count(bolt => CreatureCombat.BoltHits(bolt.Position, bolt.Position + bolt.Velocity * bolt.Lifetime, player, player, tuning));
            Assert.That(direct, Is.EqualTo(Mathf.RoundToInt(drift.SpiralShots * drift.SpiralStep / 360f)));
            Assert.That(bolts.Count(bolt => bolt.Velocity.x > 5f), Is.GreaterThan(5));
            Assert.That(bolts.Count(bolt => bolt.Velocity.x < -5f), Is.GreaterThan(5));
            Assert.That(bolts.Count(bolt => bolt.Velocity.z < -5f), Is.GreaterThan(5));
            foreach (EmberBolt bolt in bolts)
            {
                Assert.That(CreatureBody.Of(CreatureKind.Gloamdrift).DistanceToSurface(bolt.Position), Is.GreaterThan(0.5f), "Its own body would stop it.");
            }
        }

        // --- Everyone --------------------------------------------------------------------------------

        [Test]
        public void EveryAttack_AnnouncesItselfForAtLeastAThirdOfASecond()
        {
            foreach (CreatureAttack attack in Enum.GetValues(typeof(CreatureAttack)))
            {
                foreach (CreatureKind kind in Enum.GetValues(typeof(CreatureKind)))
                {
                    if (attack == CreatureAttack.None)
                    {
                        continue;
                    }

                    CreatureState state = CreatureMotor.Step(Standing(kind), new CreatureCommand { Attack = attack }, tuning, DeltaTime);
                    Assert.That(CreatureMotor.IsWindingUp(state, tuning), Is.True, $"{kind} {attack}");
                    for (float time = DeltaTime; time < 0.33f; time += DeltaTime)
                    {
                        CreatureState next = CreatureMotor.Step(state, default, tuning, DeltaTime);
                        Assert.That(CreatureMotor.Lands(state, next, tuning), Is.False, $"{kind} {attack}");
                        state = next;
                    }
                }
            }
        }

        [Test]
        public void ExtraCreatures_StartFarFromTheOthers()
        {
            var line = new Vector3[11];
            var links = new Vector2Int[10];
            for (int i = 0; i < line.Length; i++)
            {
                line[i] = Vector3.forward * (i * 10f);
                if (i > 0)
                {
                    links[i - 1] = new Vector2Int(i - 1, i);
                }
            }

            var paths = new CreaturePaths(line, links);
            Assert.That(paths.Furthest(new[] { 0 }), Is.EqualTo(10));
            Assert.That(paths.Furthest(new[] { 0, 10 }), Is.EqualTo(5));
        }

        [TestCase(CreatureKind.Kilnhorn, CreatureAttack.Charge)]
        [TestCase(CreatureKind.Wickstrider, CreatureAttack.Sweep)]
        [TestCase(CreatureKind.Gloamdrift, CreatureAttack.Spiral)]
        public void LostMessages_DoNotChangeWhenAnAttackLands(CreatureKind kind, CreatureAttack attack)
        {
            const uint start = 1000;
            var steps = new List<CreatureState>();
            CreatureState state = Standing(kind);
            for (int i = 0; i < 245; i++)
            {
                steps.Add(state);
                bool stops = state.Position.z > 15f;
                var command = new CreatureCommand { Attack = i == 20 ? attack : CreatureAttack.None, Target = new Vector3(0f, 1f, 30f) };
                command.Move = command.Facing = stops ? Vector3.zero : Vector3.forward;
                state = CreatureMotor.Step(state, command, tuning, DeltaTime);
            }

            var complete = new HerdTimeline(1, tuning, DeltaTime);
            var patchy = new HerdTimeline(1, tuning, DeltaTime);
            for (int i = 0; i < steps.Count; i++)
            {
                complete.Record(0, start + (uint)i, 1, steps[i]);
                if (i % 3 == 0)
                {
                    patchy.Record(0, start + (uint)i, 1, steps[i]);
                }
            }

            int landings = 0;
            for (uint i = 1; i < 240; i++)
            {
                CreatureState found = patchy.At(0, start + i);
                bool lands = CreatureMotor.Lands(patchy.At(0, start + i - 1), found, tuning);
                Assert.That(lands, Is.EqualTo(CreatureMotor.Lands(steps[(int)i - 1], steps[(int)i], tuning)), $"Step {i}");
                Assert.That(found.Mode, Is.EqualTo(steps[(int)i].Mode), $"Step {i}");
                landings += lands ? 1 : 0;
            }

            Assert.That(landings, Is.GreaterThan(5));
            Assert.That(patchy.Shots.Select(shot => shot.Tick), Is.EqualTo(complete.Shots.Select(shot => shot.Tick)));
            for (int i = 0; i < complete.Shots.Count; i++)
            {
                Assert.That(Vector3.Distance(patchy.Shots[i].Bolt.Velocity, complete.Shots[i].Bolt.Velocity), Is.LessThan(0.1f));
            }
        }

        [Test]
        public void AClientThatGuesses_DoesNotEndAChargeTooEarly()
        {
            CreatureState state = CreatureMotor.Step(Standing(CreatureKind.Kilnhorn),
                new CreatureCommand { Attack = CreatureAttack.Charge, Facing = Vector3.forward }, tuning, DeltaTime);
            state = Run(state, new CreatureCommand { Facing = Vector3.forward }, tuning.Kilnhorn.ChargeWindup - 0.1f);
            var timeline = new HerdTimeline(1, tuning, DeltaTime);
            timeline.Record(0, 1000, 1, state);
            CreatureState guessed = timeline.At(0, 1020);
            Assert.That(guessed.Mode, Is.EqualTo(CreatureMode.Charge));
            Assert.That(guessed.Position.z, Is.GreaterThan(1f));
        }

        private List<EmberBolt> Shoot(CreatureState state, CreatureCommand command)
        {
            var bolts = new List<EmberBolt>();
            for (float time = 0f; time < 4f; time += DeltaTime)
            {
                CreatureState next = CreatureMotor.Step(state, command, tuning, DeltaTime);
                if (CreatureMotor.Lands(state, next, tuning))
                {
                    bolts.Add(CreatureCombat.Fire(next, bolts.Count, tuning));
                }

                state = next;
            }

            return bolts;
        }

        /// <summary>When the arm hits a player who stays where they are, or null.</summary>
        private float? SweepHitsAt(CreatureState state, PlayerState player)
        {
            var sweep = new CreatureCommand { Attack = CreatureAttack.Sweep };
            for (float time = 0f; time < tuning.Wickstrider.SweepTime - 0.1f; time += DeltaTime)
            {
                CreatureState next = CreatureMotor.Step(state, sweep, tuning, DeltaTime);
                if (CreatureMotor.Lands(state, next, tuning) && CreatureContact.Touches(next, 0, player, tuning, out _))
                {
                    return next.ModeTime;
                }

                state = next;
            }

            return null;
        }

        private CreatureState Charge(CreatureState state, float distance, out float openFor, out float length)
        {
            openFor = 0f;
            Vector3 start = state.Position;
            var command = new CreatureCommand { Attack = CreatureAttack.Charge, Facing = Vector3.forward };
            do
            {
                command.Move = state.Position.z < distance ? Vector3.forward : Vector3.zero;
                state = CreatureMotor.Step(state, command, tuning, DeltaTime);
                command.Attack = CreatureAttack.None;
                openFor += state.IsOpen(CreatureBody.Core) ? DeltaTime : 0f;
            }
            while (state.Mode != CreatureMode.Walk);

            length = Vector3.Distance(start, state.Position);
            return state;
        }

        private CreatureState Standing(CreatureKind kind) => CreatureState.At(Vector3.zero, 0f, tuning, kind);

        private CreatureState Run(CreatureState state, CreatureCommand command, float seconds)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds / DeltaTime); i++)
            {
                state = CreatureMotor.Step(state, command, tuning, DeltaTime);
            }

            return state;
        }
    }
}
