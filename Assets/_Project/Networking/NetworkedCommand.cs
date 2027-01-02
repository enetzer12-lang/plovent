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
        public bool DashLeft;
        public bool DashRight;
        public bool GrappleLeft;
        public bool GrappleRight;
        public bool Strike;
        public bool Fire;
        public Vector3 FireAim;
        public bool Respawn;
        public Loadout Loadout;
        public bool HasLoadout;

        public static NetworkedCommand From(in PlayerCommand command) => new()
        {
            Move = command.Move,
            Yaw = command.Yaw,
            Aim = command.Aim,
            Jump = command.Jump,
            DashLeft = command.DashLeft,
            DashRight = command.DashRight,
            GrappleLeft = command.GrappleLeft,
            GrappleRight = command.GrappleRight,
            Strike = command.Strike,
            Fire = command.Fire,
            FireAim = command.FireAim,
            Respawn = command.Respawn,
            Loadout = command.Loadout,
            HasLoadout = command.HasLoadout,
        };

        public readonly PlayerCommand ToCommand() => new()
        {
            Move = Move,
            Yaw = Yaw,
            Aim = Aim,
            Jump = Jump,
            DashLeft = DashLeft,
            DashRight = DashRight,
            GrappleLeft = GrappleLeft,
            GrappleRight = GrappleRight,
            Strike = Strike,
            Fire = Fire,
            FireAim = FireAim,
            Respawn = Respawn,
            Loadout = Loadout,
            HasLoadout = HasLoadout,
        };

        /// <summary>Keeps button presses from an earlier reading for the same tick, so that no tap is lost.</summary>
        public readonly NetworkedCommand WithPressesOf(in NetworkedCommand earlier)
        {
            NetworkedCommand merged = this;
            merged.Jump |= earlier.Jump;
            merged.DashLeft |= earlier.DashLeft;
            merged.DashRight |= earlier.DashRight;
            merged.GrappleLeft |= earlier.GrappleLeft;
            merged.GrappleRight |= earlier.GrappleRight;
            merged.Strike |= earlier.Strike;
            merged.Fire |= earlier.Fire;
            merged.FireAim = Fire ? FireAim : earlier.FireAim;
            merged.Respawn |= earlier.Respawn;
            merged.Loadout = HasLoadout ? Loadout : earlier.Loadout;
            merged.HasLoadout |= earlier.HasLoadout;
            return merged;
        }
    }
}
