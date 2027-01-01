using Unity.Netcode;
using UnityEngine;

namespace Game.Sandbox.LagSpike
{
    /// <summary>The networked form of PlayerCommand.</summary>
    public struct SpikeInput : IInputComponentData
    {
        public Vector2 Move;
        public float Yaw;
        public Vector3 Aim;
        public bool Jump;
        public bool GrappleLeft;
        public bool GrappleRight;
        public bool Respawn;
    }
}
