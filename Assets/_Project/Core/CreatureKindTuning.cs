using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>How one kind of creature walks and hunts.</summary>
    [Serializable]
    public struct CreatureGait
    {
        public float WalkSpeed;
        public float HuntSpeed;
        public float Acceleration;
        public float TurnRate;
        [Tooltip("Stops this far from the player and attacks from there.")]
        public float StandOff;
    }

    /// <summary>A burst around the body that throws off whoever stays too long.</summary>
    [Serializable]
    public struct PulseTuning
    {
        [Tooltip("How long a player may stay before it reacts.")]
        public float Patience;
        public float Windup;
        public float Time;
        public float Cooldown;
        [Tooltip("From the surface of the body.")]
        public float Range;
        public float Damage;
    }

    /// <summary>A Kilnhorn charges along the street, overheats, and is only vulnerable until it has cooled down.</summary>
    [Serializable]
    public sealed class KilnhornTuning
    {
        public CreatureGait Gait = new() { WalkSpeed = 3f, HuntSpeed = 7f, Acceleration = 14f, TurnRate = 90f, StandOff = 5f };
        public float CoreHealth = 220f;

        [Header("Charge: along the street, through everyone in the way")]
        public float ChargeWindup = 1f;
        public float ChargeSpeed = 24f;
        public float ChargeAcceleration = 90f;
        [Tooltip("The longest charge, without its wind-up.")]
        public float ChargeTime = 2.2f;
        public float ChargeRange = 40f;
        [Tooltip("It runs this far past the player.")]
        public float ChargeOverrun = 12f;
        [Tooltip("From the surface of the body. Players who stand on its back are safe.")]
        public float ChargeReach = 1f;
        public float ChargeDamage = 35f;

        [Tooltip("How long the shutters stay open after a charge.")]
        public float OverheatTime = 3.2f;
        [Tooltip("The pause between closing the shutters and the next attack.")]
        public float OverheatCooldown = 0.6f;

        [Header("Flare: burns everyone who stays close")]
        public PulseTuning Flare = new() { Patience = 1.2f, Windup = 0.6f, Time = 1.2f, Cooldown = 1.2f, Range = 3.5f, Damage = 15f };
    }

    /// <summary>A Wickstrider stabs at low players and sweeps at high ones. Without its knees it falls.</summary>
    [Serializable]
    public sealed class WickstriderTuning
    {
        public CreatureGait Gait = new() { WalkSpeed = 4f, HuntSpeed = 8.5f, Acceleration = 12f, TurnRate = 70f, StandOff = 9f };
        public float KneeHealth = 100f;
        [Tooltip("Damage to the crown stays when it stands up again.")]
        public float CrownHealth = 200f;

        [Header("Stab: one leg comes down where the player will be")]
        public float StabWindup = 0.8f;
        [Tooltip("It stops aiming this long before the leg lands, so that a change of direction evades it.")]
        public float StabLock = 0.35f;
        public float StabTime = 1.3f;
        public float StabCooldown = 1.1f;
        public float StabRange = 15f;
        public float StabRadius = 3f;
        public float StabDamage = 30f;

        [Header("Sweep: the long arm crosses the roofs. Everyone below it is safe")]
        public float SweepWindup = 0.7f;
        [Tooltip("How long the arm needs from one side to the other.")]
        public float SweepDuration = 0.6f;
        public float SweepTime = 1.9f;
        public float SweepCooldown = 1.6f;
        public float SweepRange = 16f;
        public float SweepHalfAngle = 110f;
        [Tooltip("Half the thickness of the arm, including the player.")]
        public float SweepWidth = 1.6f;
        public float SweepLow = 10.5f;
        public float SweepHigh = 23f;
        public float SweepDamage = 25f;
        [Tooltip("How long a line may hold on to it before it reacts.")]
        public float Patience = 1f;

        [Header("Fall: both knees are burst")]
        [Tooltip("How far the body comes down.")]
        public float FallDrop = 15f;
        public float FallTime = 0.9f;
        [Tooltip("From losing the second knee until it starts to rise.")]
        public float FallenTime = 7f;
        public float RiseTime = 1.6f;
    }

    /// <summary>A Gloamdrift fills the air with slow bolts. Its lanterns have to burst shortly after one another.</summary>
    [Serializable]
    public sealed class GloamdriftTuning
    {
        public CreatureGait Gait = new() { WalkSpeed = 3f, HuntSpeed = 5f, Acceleration = 6f, TurnRate = 45f, StandOff = 8f };
        public float LanternHealth = 100f;
        [Tooltip("After the first lantern bursts, the others have to burst within this time, or all light up again.")]
        public float RelightTime = 12f;
        public float StaggerTime = 1.2f;

        [Header("Spiral: bolts to every side. The first of every turn flies at the player")]
        public float SpiralWindup = 0.9f;
        public int SpiralShots = 30;
        public float SpiralInterval = 0.06f;
        [Tooltip("Degrees from one bolt to the next. 360 has to be a multiple of it.")]
        public float SpiralStep = 24f;
        public float SpiralCooldown = 3.2f;
        public float SpiralRange = 45f;
        public float SpiralBoltSpeed = 26f;
        public float SpiralBoltLifetime = 2.2f;
        public float SpiralDamage = 10f;

        [Header("Pulse: shakes off whoever holds on or stands on it")]
        public PulseTuning Pulse = new() { Patience = 1.6f, Windup = 0.6f, Time = 1.2f, Cooldown = 2.5f, Range = 3f, Damage = 10f };

        [Tooltip("How far it falls when it dies.")]
        public float DeathDrop = 14f;
    }
}
