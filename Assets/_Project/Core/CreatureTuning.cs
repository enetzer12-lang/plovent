using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>Every number that shapes a fight against a creature. Units are metres, seconds and degrees.</summary>
    [Serializable]
    public sealed class CreatureTuning
    {
        [Header("Walking")]
        public float WalkSpeed = 3.5f;
        public float HuntSpeed = 6.5f;
        public float Acceleration = 12f;
        public float TurnRate = 55f;

        [Header("Hunting")]
        [Tooltip("A player closer than this is hunted.")]
        public float NoticeRange = 45f;
        [Tooltip("The hunt ends when the player is further away than this.")]
        public float LoseRange = 70f;
        [Tooltip("Stops this far from the player and attacks from there.")]
        public float StandOff = 6f;
        public float AttackCooldown = 1.6f;

        [Header("Stomp: hits everyone near the ground around it, and throws off anyone standing on it")]
        public float StompWindup = 0.9f;
        public float StompTime = 1.8f;
        public float StompRange = 10f;
        [Tooltip("Players whose feet are higher than this are safe.")]
        public float StompHeight = 2f;
        public float StompDamage = 40f;

        [Header("Lash: the neck sweeps across the front")]
        public float LashWindup = 0.7f;
        public float LashTime = 1.5f;
        public float LashRange = 10f;
        public float LashHalfAngle = 65f;
        public float LashDamage = 30f;

        [Header("Being hit")]
        public float Knockback = 18f;
        public float EmberHealth = 100f;
        [Tooltip("How long a burst weak point stops it.")]
        public float StaggerTime = 2.2f;
        public float DyingTime = 5f;

        [Header("Player strike")]
        [Tooltip("From one strike to the next.")]
        public float StrikeTime = 0.45f;
        [Tooltip("The first part of a strike, in which it can hit.")]
        public float StrikeActiveTime = 0.25f;
        [Tooltip("From the chest to the surface of a weak point.")]
        public float StrikeReach = 3f;
        [Tooltip("Damage up to the slow speed, rising to the fast damage at the fast speed.")]
        public float SlowStrikeDamage = 25f;
        public float SlowStrikeSpeed = 12f;
        public float FastStrikeDamage = 100f;
        public float FastStrikeSpeed = 28f;

        [Header("Player health")]
        public float PlayerHealth = 100f;
        public float RecoverDelay = 5f;
        public float RecoverRate = 12f;

        [Header("Herd")]
        [Tooltip("A new herd arrives this long after the last creature died.")]
        public float HerdReturnDelay = 15f;
    }
}
