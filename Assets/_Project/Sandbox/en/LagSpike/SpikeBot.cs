using Game.Core;
using UnityEngine;

namespace Game.Sandbox.LagSpike
{
    /// <summary>Plays like a busy person: circles the city, swings on alternating lines, reels and strafes.</summary>
    public static class SpikeBot
    {
        private const int CycleTicks = 150;
        private const float CircuitRadius = 70f;

        public static SpikeInput Next(in PlayerState state, uint tick, int seed)
        {
            long phase = (tick + seed * 37L) % CycleTicks;
            var flat = new Vector3(state.Position.x, 0f, state.Position.z);
            Vector3 outwards = flat.sqrMagnitude > 1f ? flat.normalized : Vector3.forward;
            Vector3 along = Vector3.Cross(Vector3.up, outwards);
            Vector3 heading = (along + outwards * Mathf.Clamp((CircuitRadius - flat.magnitude) / 20f, -1f, 1f)).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, heading);
            bool left = phase is >= 10 and < 70;
            bool rightLine = phase is >= 80 and < 140;
            return new SpikeInput
            {
                Move = new Vector2(Mathf.Sin(tick * 0.05f + seed), 1f),
                Yaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg,
                Aim = (heading + Vector3.up * 0.7f + right * (left ? -0.4f : 0.4f)).normalized,
                Jump = phase is >= 20 and < 55 or >= 90 and < 125,
                GrappleLeft = left,
                GrappleRight = rightLine,
            };
        }
    }
}
