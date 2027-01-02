using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>The numbers of one weapon for the strike button. They mean the same as in <see cref="CreatureTuning"/>.</summary>
    [Serializable]
    public struct MeleeTuning
    {
        public float StrikeTime;
        public float StrikeActiveTime;
        public float Reach;
        public float SlowDamage;
        public float SlowSpeed;
        public float FastDamage;
        public float FastSpeed;
        [Tooltip("Against another player. Even the lightest one has to survive one fast strike.")]
        public float SlowDuelDamage;
        public float FastDuelDamage;
    }

    /// <summary>The numbers of one weapon for the fire button.</summary>
    [Serializable]
    public struct LauncherTuning
    {
        public int Shots;
        [Tooltip("How many projectiles leave with one shot.")]
        public int Pellets;
        [Tooltip("Of each projectile.")]
        public float Damage;
        public float Interval;
        public float Range;
        [Tooltip("Angle between the aim and the outer projectiles, in degrees.")]
        public float Spread;
    }

    /// <summary>
    /// Every number of the weapons and perks that players can choose. The twin blades and the darts are not
    /// here: they are the values in <see cref="CreatureTuning"/>, which every loadout starts from.
    /// </summary>
    [Serializable]
    public sealed class LoadoutTuning
    {
        [Tooltip("Reaches far. Weak when slow, and the hardest hit at full speed.")]
        public MeleeTuning Lance = new()
        {
            StrikeTime = 0.8f, StrikeActiveTime = 0.25f, Reach = 4.5f,
            SlowDamage = 10f, SlowSpeed = 12f, FastDamage = 120f, FastSpeed = 32f,
            SlowDuelDamage = 10f, FastDuelDamage = 60f,
        };

        [Tooltip("Strong without speed: two hits burst a weak point, just before a pulse throws the player off.")]
        public MeleeTuning Maul = new()
        {
            StrikeTime = 1.1f, StrikeActiveTime = 0.35f, Reach = 2.5f,
            SlowDamage = 55f, SlowSpeed = 12f, FastDamage = 90f, FastSpeed = 28f,
            SlowDuelDamage = 35f, FastDuelDamage = 50f,
        };

        [Tooltip("Few strong shots.")]
        public LauncherTuning HeavyBolt = new() { Shots = 2, Pellets = 1, Damage = 36f, Interval = 0.9f, Range = 60f };

        [Tooltip("All projectiles hit a weak point up to about 8 m away. Further away, most of them miss.")]
        public LauncherTuning Scatter = new() { Shots = 4, Pellets = 6, Damage = 3f, Interval = 0.6f, Range = 18f, Spread = 5f };

        [Header("Quick reel")]
        public float QuickReelSpeed = 1.2f;
        public float QuickReelHealth = -20f;

        [Header("Thick coat")]
        public float ThickCoatHealth = 30f;
        public float ThickCoatReelSpeed = 0.9f;

        [Header("Deep pouch")]
        public float DeepPouchShots = 1.5f;
        [Tooltip("Part of all shots that a strike gives back.")]
        public float DeepPouchRefill = 0.5f;

        [Header("Keen edge")]
        [Tooltip("Scales the speed from which a strike does its full damage.")]
        public float KeenEdgeFastSpeed = 24f / 28f;
        public float KeenEdgeSlowDamage = 0.6f;
    }
}
