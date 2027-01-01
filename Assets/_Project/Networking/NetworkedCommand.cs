using Game.Core;
using Unity.Netcode;
using UnityEngine;

namespace Game.Networking
{
    /// <summary>A PlayerCommand in the form Netcode sends. Keep the two in step.</summary>
    public struct NetworkedCommand : IInputComponentData
    {
        public Vector2 Move;
        public float Yaw;
        public Vector3 Aim;
        public bool Jump;
        public bool GrappleLeft;
        public bool GrappleRight;
        public bool Respawn;

        public static NetworkedCommand From(in PlayerCommand command) => new()
        {
            Move = command.Move,
            Yaw = command.Yaw,
            Aim = command.Aim,
            Jump = command.Jump,
            GrappleLeft = command.GrappleLeft,
            GrappleRight = command.GrappleRight,
            Respawn = command.Respawn,
        };

        public readonly PlayerCommand ToCommand() => new()
        {
            Move = Move,
            Yaw = Yaw,
            Aim = Aim,
            Jump = Jump,
            GrappleLeft = GrappleLeft,
            GrappleRight = GrappleRight,
            Respawn = Respawn,
        };

        /// <summary>Keeps button presses from an earlier reading for the same tick, so that no tap is lost.</summary>
        public readonly NetworkedCommand WithPressesOf(in NetworkedCommand earlier)
        {
            NetworkedCommand merged = this;
            merged.Jump |= earlier.Jump;
            merged.GrappleLeft |= earlier.GrappleLeft;
            merged.GrappleRight |= earlier.GrappleRight;
            merged.Respawn |= earlier.Respawn;
            return merged;
        }
    }
}
