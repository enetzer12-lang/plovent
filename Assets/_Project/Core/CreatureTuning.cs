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

        [Header("Stomp: hits everyone near the ground around it, and throws off anyone standing on it")]
        public float StompWindup = 0.9f;
        public float StompTime = 1.8f;
        public float StompCooldown = 1.6f;
        public float StompRange = 10f;
        [Tooltip("Players whose feet are higher than this are safe.")]
        public float StompHeight = 2f;
        public float StompDamage = 40f;

        [Header("Snap: the head strikes to the front, or the tail to the back. The sides are open")]
        public float SnapWindup = 0.35f;
        public float SnapTime = 0.9f;
        public float SnapCooldown = 1.5f;
        public float SnapRange = 9.5f;
        [Tooltip("It reacts to a player who will be in range after the wind-up, from this far away.")]
        public float SnapNoticeRange = 22f;
        public float SnapFrontHalfAngle = 65f;
        [Tooltip("Needs the tail ember.")]
        public float SnapBackHalfAngle = 50f;
        public float SnapDamage = 20f;

        [Header("Pulse: throws off whoever hangs on it. Needs the back ember")]
        [Tooltip("How long a line may hold on to it before it reacts.")]
        public float PulsePatience = 0.7f;
        public float PulseWindup = 0.5f;
        public float PulseTime = 1.1f;
        public float PulseCooldown = 2f;
        [Tooltip("Also hits players this close to the body without a line.")]
        public float PulseRange = 4f;
        public float PulseDamage = 10f;

        [Header("Spit: a volley of bolts at a player out of reach. Needs the throat ember")]
        public float SpitWindup = 0.7f;
        public int SpitShots = 3;
        public float SpitInterval = 0.25f;
        public float SpitCooldown = 2.2f;
        public float SpitMinRange = 13f;
        public float SpitRange = 60f;
        [Tooltip("It can only shoot this far to either side.")]
        public float SpitHalfAngle = 110f;
        public float BoltSpeed = 55f;
        public float BoltRadius = 1.3f;
        public float BoltLifetime = 2f;
        public float BoltDamage = 12f;
        [Tooltip("Part of the speed a player keeps after a hit.")]
        public float BoltMomentumKept = 0.3f;
        public float BoltPush = 9f;
        [Tooltip("It aims at most this far ahead of the player, in seconds.")]
        public float AimAhead = 1f;

        [Header("Hits")]
        public float Knockback = 18f;
        [Tooltip("After a hit, nothing else hits the player for this long, so hits cannot chain.")]
        public float MercyTime = 0.7f;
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

        [Header("Player darts: weak shots from a distance. Only a strike that hits refills them")]
        public int Darts = 12;
        public float DartDamage = 6f;
        [Tooltip("The shortest time between two darts.")]
        public float DartInterval = 0.15f;
        [Tooltip("Not further than a creature can spit, or it could not answer.")]
        public float DartRange = 60f;
        [Tooltip("How many darts leave with one press. Each does the damage above.")]
        public int DartPellets = 1;
        [Tooltip("Angle between the aim and the outer darts of one press, in degrees.")]
        public float DartSpread;
        [Tooltip("Part of all darts that a strike gives back, 0 to 1.")]
        public float DartRefill = 1f;

        [Header("Player health")]
        public float PlayerHealth = 100f;
        public float RecoverDelay = 5f;
        public float RecoverRate = 12f;

        [Header("Player against player: only online")]
        [Tooltip("Like the damage to a weak point, but a player has to survive one fast strike.")]
        public float SlowDuelDamage = 20f;
        public float FastDuelDamage = 50f;
        [Tooltip("How close to the middle of a body a dart has to pass. Wider than the body, because players are small and fast.")]
        public float DuelDartRadius = 0.6f;
        [Tooltip("After a knockout, a player can neither hurt others nor be hurt by them for this long.")]
        public float SpawnTruce = 2f;

        [Header("Herd")]
        [Tooltip("A new herd arrives this long after the last creature died.")]
        public float HerdReturnDelay = 15f;

        public CreatureTuning Copy() => (CreatureTuning)MemberwiseClone();

        // The numbers above describe the lanternback, and everything that all kinds share.
        public KilnhornTuning Kilnhorn = new();
        public WickstriderTuning Wickstrider = new();
        public GloamdriftTuning Gloamdrift = new();

        public CreatureGait GaitOf(CreatureKind kind)
        {
            return kind switch
            {
                CreatureKind.Kilnhorn => Kilnhorn.Gait,
                CreatureKind.Wickstrider => Wickstrider.Gait,
                CreatureKind.Gloamdrift => Gloamdrift.Gait,
                _ => new CreatureGait
                {
                    WalkSpeed = WalkSpeed, HuntSpeed = HuntSpeed, Acceleration = Acceleration, TurnRate = TurnRate, StandOff = StandOff,
                },
            };
        }

        /// <summary>A Wickstrider has none.</summary>
        public PulseTuning PulseOf(CreatureKind kind)
        {
            return kind switch
            {
                CreatureKind.Kilnhorn => Kilnhorn.Flare,
                CreatureKind.Gloamdrift => Gloamdrift.Pulse,
                _ => new PulseTuning
                {
                    Patience = PulsePatience, Windup = PulseWindup, Time = PulseTime, Cooldown = PulseCooldown,
                    Range = PulseRange, Damage = PulseDamage,
                },
            };
        }

        /// <summary>The full health of each weak point. 0 where a kind has fewer than three.</summary>
        public Vector3 EmberHealthOf(CreatureKind kind)
        {
            return kind switch
            {
                CreatureKind.Kilnhorn => new Vector3(Kilnhorn.CoreHealth, 0f, 0f),
                CreatureKind.Wickstrider => new Vector3(Wickstrider.KneeHealth, Wickstrider.KneeHealth, Wickstrider.CrownHealth),
                CreatureKind.Gloamdrift => Vector3.one * Gloamdrift.LanternHealth,
                _ => Vector3.one * EmberHealth,
            };
        }
    }
}
