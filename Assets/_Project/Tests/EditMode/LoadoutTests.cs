using System.Linq;
using Game.Core;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>What weapons and perks give a player, and what they cost.</summary>
    public sealed class LoadoutTests
    {
        private const float DeltaTime = 0.02f;

        private CreatureTuning shared;
        private MovementTuning movement;
        private LoadoutTuning tuning;

        [SetUp]
        public void ResetTuning()
        {
            shared = new CreatureTuning();
            movement = new MovementTuning();
            tuning = new LoadoutTuning();
        }

        [Test]
        public void TheDefaultLoadout_ChangesNothing()
        {
            Assert.That(JsonUtility.ToJson(Fighting(default)), Is.EqualTo(JsonUtility.ToJson(shared)));
            Assert.That(JsonUtility.ToJson(LoadoutRules.Moving(movement, tuning, default)), Is.EqualTo(JsonUtility.ToJson(movement)));
        }

        [Test]
        public void ALoadout_NeverChangesTheSharedNumbers()
        {
            string fighting = JsonUtility.ToJson(shared);
            string moving = JsonUtility.ToJson(movement);
            var loadout = new Loadout { Melee = MeleeWeapon.Maul, Ranged = RangedWeapon.Scatter, Perks = Perks.QuickReel | Perks.DeepPouch };
            Assert.That(JsonUtility.ToJson(Fighting(loadout)), Is.Not.EqualTo(fighting));
            Assert.That(JsonUtility.ToJson(LoadoutRules.Moving(movement, tuning, loadout)), Is.Not.EqualTo(moving));
            Assert.That(JsonUtility.ToJson(shared), Is.EqualTo(fighting));
            Assert.That(JsonUtility.ToJson(movement), Is.EqualTo(moving));
        }

        [Test]
        public void AForgedLoadout_IsReducedToWhatTheRulesAllow()
        {
            var forged = new Loadout { Melee = (MeleeWeapon)200, Ranged = (RangedWeapon)3, Perks = (Perks)255 };
            var expected = new Loadout { Perks = Perks.QuickReel | Perks.ThickCoat };
            Assert.That(forged.Allowed(), Is.EqualTo(expected));

            var fair = new Loadout { Melee = MeleeWeapon.Maul, Ranged = RangedWeapon.Scatter, Perks = Perks.DeepPouch | Perks.KeenEdge };
            Assert.That(fair.Allowed(), Is.EqualTo(fair));
        }

        [Test]
        public void AChoice_AppliesOnlyToAPlayerWhoStartsAfresh()
        {
            var lance = new PlayerCommand { HasLoadout = true, Loadout = new Loadout { Melee = MeleeWeapon.Lance } };
            var maul = new PlayerCommand { HasLoadout = true, Loadout = new Loadout { Melee = MeleeWeapon.Maul, Perks = (Perks)255 } };
            PlayerState player = PlayerState.At(Vector3.zero);
            LoadoutRules.Arm(ref player, default);
            Assert.That(player.Armed, Is.False, "A server steps players before their first command arrives.");

            LoadoutRules.Arm(ref player, lance);
            LoadoutRules.Arm(ref player, maul);
            Assert.That(player.Loadout.Melee, Is.EqualTo(MeleeWeapon.Lance), "Not in the middle of a fight.");

            player = PlayerCombat.Return(Vector3.zero, shared);
            LoadoutRules.Arm(ref player, maul);
            Assert.That(player.Loadout.Melee, Is.EqualTo(MeleeWeapon.Maul));
            Assert.That(player.Loadout, Is.EqualTo(player.Loadout.Allowed()), "Commands come from other computers.");
        }

        [Test]
        public void EveryPlayer_SurvivesOneFastStrikeOfEveryWeapon([Values] MeleeWeapon weapon)
        {
            CreatureTuning attacker = Fighting(new Loadout { Melee = weapon, Perks = Perks.KeenEdge });
            CreatureTuning victim = Fighting(new Loadout { Perks = Perks.QuickReel });
            PlayerState player = PlayerState.At(Vector3.zero);
            Assert.That(CreatureCombat.Hurt(ref player, default, PlayerCombat.StrikeDamage(99f, attacker), victim), Is.False);
        }

        [Test]
        public void HealthIsTheVictimsAndDamageTheAttackers()
        {
            CreatureTuning bolt = Fighting(new Loadout { Ranged = RangedWeapon.HeavyBolt });
            PlayerState thin = PlayerState.At(Vector3.zero);
            PlayerState thick = thin;
            thin.Damage = thick.Damage = 50f;
            Assert.That(PlayerCombat.Sting(ref thin, bolt.DartDamage, Fighting(new Loadout { Perks = Perks.QuickReel })), Is.True);
            Assert.That(PlayerCombat.Sting(ref thick, bolt.DartDamage, Fighting(new Loadout { Perks = Perks.ThickCoat })), Is.False);
        }

        [Test]
        public void TheLance_ReachesFurtherAndNeedsSpeed()
        {
            CreatureTuning lance = Fighting(new Loadout { Melee = MeleeWeapon.Lance });
            Assert.That(lance.StrikeReach, Is.GreaterThan(shared.StrikeReach));
            Assert.That(lance.StrikeTime, Is.GreaterThan(shared.StrikeTime));
            Assert.That(CreatureCombat.StrikeDamage(10f, lance), Is.LessThan(CreatureCombat.StrikeDamage(10f, shared)));
            Assert.That(CreatureCombat.StrikeDamage(40f, lance), Is.GreaterThan(CreatureCombat.StrikeDamage(40f, shared)));
        }

        [Test]
        public void TheMaul_BurstsAnEmberWithoutSpeedBeforeAPulse()
        {
            CreatureTuning maul = Fighting(new Loadout { Melee = MeleeWeapon.Maul });
            Assert.That(maul.StrikeTime, Is.LessThan(shared.PulsePatience + shared.PulseWindup), "The second hit comes in time.");
            Assert.That(CreatureCombat.StrikeDamage(0f, maul) * 2f, Is.GreaterThanOrEqualTo(shared.EmberHealth));
            Assert.That(CreatureCombat.StrikeDamage(50f, maul), Is.LessThan(shared.EmberHealth), "A fast pass is for the other weapons.");
        }

        [Test]
        public void AFullLauncherWithoutPerks_NeverBurstsAnEmber([Values] RangedWeapon weapon)
        {
            CreatureTuning own = Fighting(new Loadout { Ranged = weapon });
            Assert.That(own.Darts * own.DartPellets * own.DartDamage, Is.LessThan(shared.EmberHealth));
            Assert.That(own.DartRange, Is.LessThanOrEqualTo(shared.SpitRange), "A creature must be able to answer.");
        }

        [Test]
        public void Scatter_HitsWithEverythingUpCloseAndWithLittleFarAway()
        {
            CreatureTuning scatter = Fighting(new Loadout { Ranged = RangedWeapon.Scatter });
            Assert.That(Hits(scatter, 6f), Is.EqualTo(scatter.DartPellets));
            Assert.That(Hits(scatter, scatter.DartRange - 1f), Is.EqualTo(1));
        }

        [Test]
        public void Pellets_SpreadByTheSameAngleInEveryDirection([Values(0, 1, 2, 3)] int direction)
        {
            CreatureTuning scatter = Fighting(new Loadout { Ranged = RangedWeapon.Scatter });
            Vector3 aim = new[] { Vector3.forward, Vector3.up, Vector3.down, new Vector3(1f, -2f, 0.5f) }[direction];
            Vector3[] pellets = Enumerable.Range(0, scatter.DartPellets).Select(i => LoadoutRules.PelletDirection(aim, i, scatter)).ToArray();
            Assert.That(Vector3.Angle(pellets[0], aim), Is.LessThan(0.1f));
            foreach (Vector3 pellet in pellets.Skip(1))
            {
                Assert.That(pellet.magnitude, Is.EqualTo(1f).Within(0.001f));
                Assert.That(Vector3.Angle(pellet, aim), Is.EqualTo(scatter.DartSpread).Within(0.1f));
            }

            Assert.That(pellets.Distinct().Count(), Is.EqualTo(scatter.DartPellets));
        }

        [Test]
        public void QuickReelAndThickCoat_TradeHealthForReeling()
        {
            var quick = new Loadout { Perks = Perks.QuickReel };
            Assert.That(LoadoutRules.Moving(movement, tuning, quick).ReelSpeed, Is.EqualTo(38.4f).Within(0.01f));
            Assert.That(Fighting(quick).PlayerHealth, Is.EqualTo(80f));

            var thick = new Loadout { Perks = Perks.ThickCoat };
            Assert.That(LoadoutRules.Moving(movement, tuning, thick).ReelSpeed, Is.EqualTo(28.8f).Within(0.01f));
            Assert.That(Fighting(thick).PlayerHealth, Is.EqualTo(130f));
        }

        [TestCase(RangedWeapon.Darts, 18, 9)]
        [TestCase(RangedWeapon.HeavyBolt, 3, 1)]
        [TestCase(RangedWeapon.Scatter, 6, 3)]
        public void DeepPouch_HoldsHalfAsMuchAgainAndRefillsHalf(RangedWeapon weapon, int shots, int usedAfterRefill)
        {
            CreatureTuning own = Fighting(new Loadout { Ranged = weapon, Perks = Perks.DeepPouch });
            Assert.That(own.Darts, Is.EqualTo(shots));
            Assert.That(CreatureCombat.Refill(shots, own), Is.EqualTo(usedAfterRefill));
            Assert.That(CreatureCombat.Refill(1, own), Is.EqualTo(0), "It never holds more than full.");
        }

        [Test]
        public void KeenEdge_NeedsLessSpeedButIsWeakWhenSlow([Values] MeleeWeapon weapon)
        {
            CreatureTuning plain = Fighting(new Loadout { Melee = weapon });
            CreatureTuning keen = Fighting(new Loadout { Melee = weapon, Perks = Perks.KeenEdge });
            Assert.That(keen.FastStrikeSpeed, Is.GreaterThan(keen.SlowStrikeSpeed));
            Assert.That(CreatureCombat.StrikeDamage(keen.FastStrikeSpeed, keen), Is.EqualTo(plain.FastStrikeDamage).Within(0.01f));
            Assert.That(CreatureCombat.StrikeDamage(keen.FastStrikeSpeed, plain), Is.LessThan(plain.FastStrikeDamage));
            Assert.That(CreatureCombat.StrikeDamage(0f, keen), Is.EqualTo(plain.SlowStrikeDamage * 0.6f).Within(0.01f));
        }

        [Test]
        public void TheLauncher_FollowsTheLoadout([Values] RangedWeapon weapon)
        {
            CreatureTuning own = Fighting(new Loadout { Ranged = weapon });
            PlayerState player = PlayerState.At(Vector3.zero);
            player.FireHeld = true;
            int fired = 0;
            bool empty = false;
            for (float time = 0f; !empty && time < 30f; time += DeltaTime)
            {
                fired += CreatureCombat.StepLauncher(ref player, false, own, DeltaTime, out empty) ? 1 : 0;
            }

            Assert.That(fired, Is.EqualTo(own.Darts));
        }

        private CreatureTuning Fighting(Loadout loadout) => LoadoutRules.Fighting(shared, tuning, loadout);

        /// <summary>How many projectiles of one shot hit a weak point whose surface is this far away.</summary>
        private int Hits(CreatureTuning own, float distance)
        {
            CreatureState creature = CreatureState.At(Vector3.zero, 0f, shared);
            Vector3 from = creature.ToWorld(CreatureShape.Embers[CreatureShape.BackEmber]) + Vector3.up * (CreatureShape.EmberRadius + distance);
            return Enumerable.Range(0, own.DartPellets).Count(i => CreatureContact.Trace(from,
                LoadoutRules.PelletDirection(Vector3.down, i, own), new[] { creature }, own, new OpenSky()).Creature == 0);
        }

        private sealed class OpenSky : IWorldQuery
        {
            public bool Raycast(Vector3 origin, Vector3 direction, float distance, out SurfaceHit hit)
            {
                hit = default;
                return false;
            }

            public bool SphereCast(Vector3 origin, float radius, Vector3 direction, float distance, out SurfaceHit hit) =>
                Raycast(origin, direction, distance, out hit);

            public bool SweepBody(Vector3 feet, Vector3 direction, float distance, out SurfaceHit hit) =>
                Raycast(feet, direction, distance, out hit);

            public Vector3 PushOut(Vector3 feet) => feet;
        }
    }
}
