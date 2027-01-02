using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>Every number that shapes how movement feels. Units are metres, seconds and degrees.</summary>
    [Serializable]
    public sealed class MovementTuning
    {
        [Header("Body")]
        public float Radius = 0.4f;
        public float Height = 1.8f;
        public float ChestHeight = 1.2f;

        [Header("Response without a line")]
        [Tooltip("Scales how fast input changes the movement on the ground and in the air. 1 is normal.")]
        public float MoveResponse = 1f;

        [Header("Ground")]
        public float RunSpeed = 12f;
        public float GroundAcceleration = 180f;
        [Tooltip("Slowdown when landing faster than run speed. Low values keep momentum.")]
        public float SlideDeceleration = 18f;
        public float MaxSlopeAngle = 50f;

        [Header("Jump")]
        public float JumpSpeed = 11f;
        public float CoyoteTime = 0.1f;
        public float JumpBufferTime = 0.12f;

        [Header("Dash")]
        [Tooltip("How far a dash shifts the player sideways. Their own flight continues on top of it.")]
        public float DashDistance = 7f;
        [Tooltip("How long the shift takes. It starts fast and eases out.")]
        public float DashTime = 0.25f;
        [Tooltip("Time from one dash to the next. Keep it longer than the dash itself.")]
        public float DashInterval = 1f;

        [Header("Air")]
        public float Gravity = 24f;
        public float AirAcceleration = 70f;
        [Tooltip("Slowdown from input against the flight direction.")]
        public float AirBrake = 90f;
        [Tooltip("Degrees per second that input turns the flight, or a slide faster than running. It never adds speed.")]
        public float AirTurnRate = 300f;
        [Tooltip("Steering adds speed only up to this value. Above run speed, hopping would beat running.")]
        public float AirControlSpeed = 12f;
        public float MaxSpeed = 55f;

        [Header("Grapple")]
        public float MaxRange = 80f;
        public float MinLineLength = 3f;
        [Tooltip("If the exact aim misses, anything within this radius of it still counts.")]
        public float AimAssistRadius = 1.5f;
        [Tooltip("Constant gentle pull while swinging.")]
        public float SwingReelSpeed = 2.5f;
        public float ReelSpeed = 32f;
        public float ReelAcceleration = 70f;

        [Header("Steering on a line")]
        [Tooltip("Scales turning and letting line out. 0 turns both off.")]
        public float SteerStrength = 1.5f;
        [Tooltip("Degrees per second that input turns the flight. It never adds speed.")]
        public float LineTurnRate = 150f;
        public float LineAcceleration = 22f;
        [Tooltip("Slowdown from input against the flight direction.")]
        public float LineBrake = 50f;
        [Tooltip("How fast a line lets out while steering away from its anchor, as a part of the flight speed.")]
        public float SteerPayOut = 0.2f;
        [Tooltip("Part of the reeling that steering away from the anchor cancels, 0 to 1.")]
        public float SteerReelCut = 0.6f;
        [Tooltip("How quickly the line reacts to steering away.")]
        public float SteerReelAcceleration = 250f;
        [Tooltip("How much of the speed lost to a line that lets out is given back, per second.")]
        public float SteerMomentumKept = 150f;

        public MovementTuning Copy() => (MovementTuning)MemberwiseClone();
    }
}
