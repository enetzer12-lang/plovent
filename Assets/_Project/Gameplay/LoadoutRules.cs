using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>
    /// Turns a loadout into the numbers that one player fights and moves by. The rules of combat and movement
    /// take these instead of the shared ones, and need to know nothing about weapons or perks.
    /// </summary>
    public static class LoadoutRules
    {
        /// <summary>A player who starts afresh takes what their command asks for. Everyone else keeps what they have.</summary>
        public static void Arm(ref PlayerState state, in PlayerCommand command)
        {
            if (!state.Armed && command.HasLoadout)
            {
                state.Loadout = command.Loadout.Allowed();
                state.Armed = true;
            }
        }

        /// <summary>Makes a new object, so keep it until the loadout or the shared numbers change.</summary>
        /// <param name="shared">Stays as it is. Everything about creatures is the same in the copy.</param>
        public static CreatureTuning Fighting(CreatureTuning shared, LoadoutTuning tuning, in Loadout loadout)
        {
            CreatureTuning own = shared.Copy();
            switch (loadout.Melee)
            {
                case MeleeWeapon.Lance:
                    Equip(own, tuning.Lance);
                    break;
                case MeleeWeapon.Maul:
                    Equip(own, tuning.Maul);
                    break;
            }

            switch (loadout.Ranged)
            {
                case RangedWeapon.HeavyBolt:
                    Equip(own, tuning.HeavyBolt);
                    break;
                case RangedWeapon.Scatter:
                    Equip(own, tuning.Scatter);
                    break;
            }

            if (loadout.Has(Perks.QuickReel))
            {
                own.PlayerHealth += tuning.QuickReelHealth;
            }

            if (loadout.Has(Perks.ThickCoat))
            {
                own.PlayerHealth += tuning.ThickCoatHealth;
            }

            if (loadout.Has(Perks.DeepPouch))
            {
                own.Darts = Mathf.RoundToInt(own.Darts * tuning.DeepPouchShots);
                own.DartRefill *= tuning.DeepPouchRefill;
            }

            if (loadout.Has(Perks.KeenEdge))
            {
                own.FastStrikeSpeed *= tuning.KeenEdgeFastSpeed;
                own.SlowStrikeDamage *= tuning.KeenEdgeSlowDamage;
                own.SlowDuelDamage *= tuning.KeenEdgeSlowDamage;
            }

            return own;
        }

        /// <inheritdoc cref="Fighting"/>
        public static MovementTuning Moving(MovementTuning shared, LoadoutTuning tuning, in Loadout loadout)
        {
            MovementTuning own = shared.Copy();
            own.ReelSpeed *= loadout.Has(Perks.QuickReel) ? tuning.QuickReelSpeed : 1f;
            own.ReelSpeed *= loadout.Has(Perks.ThickCoat) ? tuning.ThickCoatReelSpeed : 1f;
            return own;
        }

        /// <summary>
        /// Where one projectile of a shot flies: the first along the aim, and the others evenly around it.
        /// Without chance, so that a client and the server always agree.
        /// </summary>
        /// <param name="pellet">From 0 to <see cref="CreatureTuning.DartPellets"/> - 1.</param>
        public static Vector3 PelletDirection(Vector3 aim, int pellet, CreatureTuning tuning)
        {
            if (pellet == 0)
            {
                return aim.normalized;
            }

            float around = 360f * (pellet - 1) / (tuning.DartPellets - 1);
            return Quaternion.LookRotation(aim) * Quaternion.Euler(0f, 0f, around) * Quaternion.Euler(tuning.DartSpread, 0f, 0f)
                * Vector3.forward;
        }

        private static void Equip(CreatureTuning own, in MeleeTuning weapon)
        {
            own.StrikeTime = weapon.StrikeTime;
            own.StrikeActiveTime = weapon.StrikeActiveTime;
            own.StrikeReach = weapon.Reach;
            own.SlowStrikeDamage = weapon.SlowDamage;
            own.SlowStrikeSpeed = weapon.SlowSpeed;
            own.FastStrikeDamage = weapon.FastDamage;
            own.FastStrikeSpeed = weapon.FastSpeed;
            own.SlowDuelDamage = weapon.SlowDuelDamage;
            own.FastDuelDamage = weapon.FastDuelDamage;
        }

        private static void Equip(CreatureTuning own, in LauncherTuning weapon)
        {
            own.Darts = weapon.Shots;
            own.DartPellets = weapon.Pellets;
            own.DartDamage = weapon.Damage;
            own.DartInterval = weapon.Interval;
            own.DartRange = weapon.Range;
            own.DartSpread = weapon.Spread;
        }
    }
}
