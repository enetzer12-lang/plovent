#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Modes
{
    /// <summary>Plays for a person in tests with many clients: circles the city, swings on alternating lines and dashes on and off them.</summary>
    public sealed class WanderingBot : ICommandSource
    {
        private const float CycleSeconds = 3f;
        private const float CircuitRadius = 70f;

        private readonly Func<PlayerState> state;
        private readonly float offset = UnityEngine.Random.value * CycleSeconds;

        /// <summary>Where to go instead of around the city.</summary>
        public Vector3? Goal { get; set; }

        public WanderingBot(Func<PlayerState> state)
        {
            this.state = state;
        }

        public PlayerCommand NextCommand()
        {
            float phase = (Time.time + offset) % CycleSeconds;
            Vector3 position = state().Position;
            var flat = new Vector3(position.x, 0f, position.z);
            Vector3 outwards = flat.sqrMagnitude > 1f ? flat.normalized : Vector3.forward;
            Vector3 along = Vector3.Cross(Vector3.up, outwards);
            Vector3 heading = (along + outwards * Mathf.Clamp((CircuitRadius - flat.magnitude) / 20f, -1f, 1f)).normalized;
            if (Goal is { } goal)
            {
                heading = Vector3.ProjectOnPlane(goal - position, Vector3.up).normalized;
            }

            Vector3 right = Vector3.Cross(Vector3.up, heading);
            bool left = phase is >= 0.2f and < 1.4f;
            return new PlayerCommand
            {
                Move = new Vector2(Mathf.Sin(Time.time * 2.5f + offset), 1f),
                Yaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg,
                Aim = (heading + Vector3.up * 0.7f + right * (left ? -0.4f : 0.4f)).normalized,
                Jump = phase is (>= 0.4f and < 1.1f) or (>= 1.8f and < 2.5f),
                DashLeft = phase is >= 0.4f and < 0.5f,
                DashRight = phase is >= 1.45f and < 1.55f,
                GrappleLeft = left,
                GrappleRight = phase is >= 1.6f and < 2.8f,
            };
        }
    }
}
#endif
