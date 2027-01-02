using Game.Core;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>Rules for creatures and for fighting them, checked without a scene.</summary>
    public sealed class CreatureTests
    {
        private const float DeltaTime = 0.02f;

        private CreatureTuning tuning;

        [SetUp]
        public void ResetTuning()
        {
            tuning = new CreatureTuning();
        }

        [Test]
        public void Walking_TurnsBeforeItSetsOff()
        {
            var command = new CreatureCommand { Move = Vector3.back, Facing = Vector3.back };
            CreatureState state = Run(Standing(), command, 25);
            Assert.That(state.Position.magnitude, Is.LessThan(0.1f));

            state = Run(state, command, 250);
            Assert.That(state.Velocity.z, Is.EqualTo(-tuning.HuntSpeed).Within(0.01f));
        }

        [Test]
        public void Attack_LandsOnceAfterItsWindUpAndThenRests()
        {
            var stomp = new CreatureCommand { Attack = CreatureAttack.Stomp };
            CreatureState state = Standing();
            int landings = 0;
            float landedAt = 0f;
            int steps = Mathf.RoundToInt((tuning.StompTime + tuning.StompCooldown * 0.5f) / DeltaTime);
            for (int i = 1; i <= steps; i++)
            {
                CreatureState next = CreatureMotor.Step(state, stomp, tuning, DeltaTime);
                if (CreatureMotor.Lands(state, next, tuning))
                {
                    landings++;
                    landedAt = i * DeltaTime;
                }

                state = next;
            }

            Assert.That(landings, Is.EqualTo(1));
            Assert.That(landedAt, Is.EqualTo(tuning.StompWindup).Within(0.05f));
            Assert.That(state.Mode, Is.EqualTo(CreatureMode.Walk));
        }

        [Test]
        public void BurstingAnEmber_InterruptsAnAttackAndTheLastOneKills()
        {
            CreatureState state = Run(Standing(), new CreatureCommand { Attack = CreatureAttack.Stomp }, 5);
            Assert.That(CreatureMotor.Damage(ref state, 0, tuning.EmberHealth * 0.5f, tuning), Is.False);
            Assert.That(state.Mode, Is.EqualTo(CreatureMode.Stomp));
            Assert.That(CreatureMotor.Damage(ref state, 0, tuning.EmberHealth * 0.5f, tuning), Is.True);
            Assert.That(state.Mode, Is.EqualTo(CreatureMode.Stagger));
            Assert.That(CreatureMotor.Damage(ref state, 0, tuning.EmberHealth, tuning), Is.False, "It has already burst.");

            CreatureMotor.Damage(ref state, 1, tuning.EmberHealth, tuning);
            Assert.That(state.Alive, Is.True);
            CreatureMotor.Damage(ref state, 2, tuning.EmberHealth, tuning);
            Assert.That(state.Alive, Is.False);

            state = Run(state, default, Mathf.CeilToInt(tuning.DyingTime / DeltaTime) + 1);
            Assert.That(state.Mode, Is.EqualTo(CreatureMode.Dead));
        }

        [Test]
        public void FastStrikes_HitHarder()
        {
            Assert.That(CreatureCombat.StrikeDamage(0f, tuning), Is.EqualTo(tuning.SlowStrikeDamage));
            Assert.That(CreatureCombat.StrikeDamage(20f, tuning), Is.InRange(tuning.SlowStrikeDamage + 1f, tuning.FastStrikeDamage - 1f));
            Assert.That(CreatureCombat.StrikeDamage(40f, tuning), Is.EqualTo(tuning.FastStrikeDamage));
        }

        [Test]
        public void Strike_ReachesAnEmberThatThePlayerFliesPastWithinOneStep()
        {
            CreatureState state = Standing();
            Vector3 beside = state.ToWorld(CreatureShape.Embers[1]) + Vector3.up * (CreatureShape.EmberRadius + tuning.StrikeReach - 0.1f);
            Assert.That(CreatureCombat.TryFindEmber(state, beside + Vector3.left * 20f, beside + Vector3.right * 20f, tuning,
                out int ember, out _), Is.True);
            Assert.That(ember, Is.EqualTo(1));
            Assert.That(CreatureCombat.TryFindEmber(state, beside + Vector3.up, beside + Vector3.up, tuning, out _, out _), Is.False);
        }

        [Test]
        public void HoldingStrike_StrikesOnce()
        {
            PlayerState player = PlayerState.At(Vector3.zero);
            player.StrikeHeld = true;
            CreatureCombat.StepPlayer(ref player, false, tuning, DeltaTime);
            Assert.That(CreatureCombat.CanHit(player, tuning), Is.True);

            for (float time = 0f; time < tuning.StrikeTime * 3f; time += DeltaTime)
            {
                CreatureCombat.StepPlayer(ref player, true, tuning, DeltaTime);
            }

            Assert.That(player.StrikeTimer, Is.EqualTo(0f));
        }

        [Test]
        public void Launcher_FiresOncePerPressUntilItIsEmpty()
        {
            PlayerState player = PlayerState.At(Vector3.zero);
            player.FireHeld = true;
            Assert.That(CreatureCombat.StepLauncher(ref player, false, tuning, DeltaTime, out _), Is.True);
            Assert.That(CreatureCombat.StepLauncher(ref player, false, tuning, DeltaTime, out _), Is.False, "Too soon.");
            for (float time = 0f; time < 1f; time += DeltaTime)
            {
                Assert.That(CreatureCombat.StepLauncher(ref player, true, tuning, DeltaTime, out _), Is.False, "Held, not pressed.");
            }

            for (int i = 1; i < tuning.Darts; i++)
            {
                Assert.That(CreatureCombat.StepLauncher(ref player, false, tuning, 1f, out _), Is.True);
            }

            Assert.That(CreatureCombat.StepLauncher(ref player, false, tuning, 1f, out bool empty), Is.False);
            Assert.That(empty, Is.True);
            Assert.That(player.DartsUsed, Is.EqualTo(tuning.Darts));
        }

        [Test]
        public void Dart_HitsOnlyTheEmberItIsAimedAt()
        {
            CreatureState creature = Standing();
            Vector3 throat = CreatureShape.Embers[CreatureShape.ThroatEmber];
            Vector3 front = throat + Vector3.forward * 40f;
            float distance = tuning.DartRange;
            Assert.That(CreatureCombat.TryFindEmberAhead(creature, front + Vector3.down * (CreatureShape.EmberRadius + 0.01f),
                Vector3.back, ref distance, out _), Is.False, "There is no aim help.");
            Assert.That(distance, Is.EqualTo(tuning.DartRange));
            Assert.That(CreatureCombat.TryFindEmberAhead(creature, front + Vector3.down * (CreatureShape.EmberRadius - 0.01f),
                Vector3.back, ref distance, out int ember), Is.True);
            Assert.That(ember, Is.EqualTo(CreatureShape.ThroatEmber));
            Assert.That(distance, Is.InRange(39f, 40f));

            distance = tuning.DartRange;
            Assert.That(CreatureCombat.TryFindEmberAhead(creature, front, Vector3.forward, ref distance, out _), Is.False, "Behind.");
            distance = 30f;
            Assert.That(CreatureCombat.TryFindEmberAhead(creature, front, Vector3.back, ref distance, out _), Is.False, "Too far.");
            CreatureMotor.Damage(ref creature, CreatureShape.ThroatEmber, tuning.EmberHealth, tuning);
            distance = tuning.DartRange;
            Assert.That(CreatureCombat.TryFindEmberAhead(creature, front, Vector3.back, ref distance, out _), Is.False, "Already burst.");
        }

        [Test]
        public void AFullLauncher_CannotBurstAnEmberAlone()
        {
            Assert.That(tuning.DartDamage * tuning.Darts, Is.LessThan(tuning.EmberHealth));
            Assert.That(tuning.DartRange, Is.LessThanOrEqualTo(tuning.SpitRange), "A creature must be able to answer.");
        }

        [Test]
        public void Attacks_MissPlayersWhoEvadeThemTheRightWay()
        {
            CreatureState creature = Standing();
            PlayerState ground = PlayerState.At(new Vector3(0f, 0f, 6f));
            PlayerState airborne = PlayerState.At(new Vector3(0f, 7f, 6f));
            PlayerState far = PlayerState.At(new Vector3(0f, 0f, tuning.StompRange + 1f));

            Assert.That(CreatureCombat.StompHits(creature, ground, tuning), Is.True);
            Assert.That(CreatureCombat.StompHits(creature, airborne, tuning), Is.False);
            Assert.That(CreatureCombat.StompHits(creature, far, tuning), Is.False);
            Assert.That(CreatureCombat.SnapHits(creature, airborne.Position, tuning), Is.True);
            Assert.That(CreatureCombat.SnapHits(creature, ground.Position, tuning), Is.False);
        }

        [Test]
        public void Snap_LeavesTheSidesOpenAndTheBackOnceTheTailEmberIsGone()
        {
            CreatureState creature = Standing();
            Assert.That(CreatureCombat.SnapHits(creature, new Vector3(7f, 7f, 0f), tuning), Is.False);
            Assert.That(CreatureCombat.SnapHits(creature, new Vector3(-7f, 7f, 0f), tuning), Is.False);
            Assert.That(CreatureCombat.SnapHits(creature, new Vector3(0f, 7f, -7f), tuning), Is.True);

            CreatureMotor.Damage(ref creature, CreatureShape.TailEmber, tuning.EmberHealth, tuning);
            Assert.That(CreatureCombat.SnapHits(creature, new Vector3(0f, 7f, -7f), tuning), Is.False);
            Assert.That(CreatureCombat.SnapHits(creature, new Vector3(0f, 7f, 7f), tuning), Is.True);
        }

        [Test]
        public void Pulse_HitsWhoeverHoldsOnFromAnyDistance()
        {
            CreatureState creature = Standing();
            PlayerState player = PlayerState.At(new Vector3(30f, 0f, 0f));
            Assert.That(CreatureCombat.PulseHits(creature, 2, player, tuning), Is.False);
            player.Right = new GrappleLine { Attached = true, Creature = 3 };
            Assert.That(CreatureCombat.PulseHits(creature, 2, player, tuning), Is.True);
            Assert.That(CreatureCombat.PulseHits(creature, 1, player, tuning), Is.False, "It holds on to another creature.");
        }

        [Test]
        public void Volley_LandsOnceForEveryShot()
        {
            var spit = new CreatureCommand { Attack = CreatureAttack.Spit, Target = new Vector3(0f, 1f, 40f) };
            CreatureState state = Standing();
            int shots = 0;
            for (float time = 0f; time < tuning.SpitWindup + tuning.SpitShots * tuning.SpitInterval + 1f; time += DeltaTime)
            {
                CreatureState next = CreatureMotor.Step(state, spit, tuning, DeltaTime);
                shots += CreatureMotor.Lands(state, next, tuning) ? 1 : 0;
                state = next;
            }

            Assert.That(shots, Is.EqualTo(tuning.SpitShots));
        }

        [TestCase(0f, true)]
        [TestCase(1f, false)]
        public void Bolt_MeetsAFallingPlayerWhoDoesNotReactAndMissesOneWhoTurns(float turn, bool hits)
        {
            CreatureState creature = Standing();
            PlayerState player = PlayerState.At(new Vector3(-10f, 25f, 40f));
            player.Velocity = new Vector3(20f, 5f, 0f);
            PlayerState previous = player;
            previous.Velocity += Vector3.up * (24f * DeltaTime);
            creature.Target = CreatureCombat.AimAhead(creature.ToWorld(CreatureShape.Head), previous, player, tuning, 0f, DeltaTime);
            EmberBolt bolt = CreatureCombat.Fire(creature, 0, tuning);

            bool hit = false;
            for (float time = 0f; time < 1.5f; time += DeltaTime)
            {
                previous = player;
                player.Velocity += new Vector3(-40f * turn, -24f, 0f) * DeltaTime;
                player.Position += player.Velocity * DeltaTime;
                Vector3 next = bolt.Position + bolt.Velocity * DeltaTime;
                hit |= CreatureCombat.BoltHits(bolt.Position, next, previous, player, tuning);
                bolt.Position = next;
            }

            Assert.That(hit, Is.EqualTo(hits));
        }

        [Test]
        public void Hurt_KnocksThePlayerAwayAndHealthReturnsAfterAPause()
        {
            PlayerState player = PlayerState.At(new Vector3(5f, 0f, 0f));
            player.Left.Attached = true;
            Assert.That(CreatureCombat.Hurt(ref player, CreatureCombat.ThrowAway(Standing(), player, tuning), 40f, tuning), Is.False);
            Assert.That(player.Velocity.x, Is.GreaterThan(5f));
            Assert.That(player.AnyLineAttached, Is.False);
            Assert.That(CreatureCombat.IsSpared(player, tuning), Is.True, "Hits must not chain.");

            CreatureCombat.StepPlayer(ref player, false, tuning, DeltaTime);
            Assert.That(player.Damage, Is.EqualTo(40f));
            for (float time = 0f; time < tuning.RecoverDelay + 40f / tuning.RecoverRate + 0.1f; time += DeltaTime)
            {
                CreatureCombat.StepPlayer(ref player, false, tuning, DeltaTime);
            }

            Assert.That(player.Damage, Is.EqualTo(0f));
            Assert.That(CreatureCombat.Hurt(ref player, Vector3.zero, tuning.PlayerHealth, tuning), Is.True);
        }

        [Test]
        public void Paths_FindTheShortestWay()
        {
            // A square with one long detour on the way round.
            var paths = new CreaturePaths(
                new[] { Vector3.zero, new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 10f), new Vector3(-50f, 0f, 10f) },
                new[] { new Vector2Int(0, 1), new Vector2Int(1, 2), new Vector2Int(2, 3), new Vector2Int(3, 0) });
            Assert.That(paths.StepTowards(0, 2), Is.EqualTo(1));
            Assert.That(paths.Distance(0, 2), Is.EqualTo(20f).Within(0.01f));
            Assert.That(paths.Nearest(new Vector3(9f, 3f, 8f)), Is.EqualTo(2));
        }

        private CreatureState Standing()
        {
            return CreatureState.At(Vector3.zero, 0f, tuning);
        }

        private CreatureState Run(CreatureState state, CreatureCommand command, int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                state = CreatureMotor.Step(state, command, tuning, DeltaTime);
            }

            return state;
        }
    }
}
