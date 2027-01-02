using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Everything one player asks for in one simulation step. Buttons are "held" values; the
    /// simulation finds presses and releases itself, so replaying the same commands gives the same result.
    /// </summary>
    public struct PlayerCommand
    {
        /// <summary>Movement relative to <see cref="Yaw"/>: x is right, y is forward. Length 0 to 1.</summary>
        public Vector2 Move;

        /// <summary>Heading in degrees that <see cref="Move"/> is relative to.</summary>
        public float Yaw;

        /// <summary>World direction, from the player's chest, in which a grapple line is fired.</summary>
        public Vector3 Aim;

        /// <summary>Jumps on the ground. In the air, reels in every attached line.</summary>
        public bool Jump;

        /// <summary>A short burst to the side of <see cref="Yaw"/>, one per press.</summary>
        public bool DashLeft;
        public bool DashRight;

        public bool GrappleLeft;
        public bool GrappleRight;

        /// <summary>Strikes at weak points within reach. The faster the player moves, the harder it hits.</summary>
        public bool Strike;

        /// <summary>Fires one dart per press.</summary>
        public bool Fire;

        /// <summary>
        /// World direction, from the player's chest, in which a dart is fired. Unlike <see cref="Aim"/>, it
        /// also meets weak points, which lines pass through. Only set while <see cref="Fire"/> is.
        /// </summary>
        public Vector3 FireAim;

        /// <summary>Returns the player to their spawn point.</summary>
        public bool Respawn;

        /// <summary>
        /// What the player wants to carry. Repeated in every command, and used only by a player who just
        /// started afresh: <see cref="PlayerState.Armed"/>.
        /// </summary>
        public Loadout Loadout;

        /// <summary>Tells a choice from a missing one: a server steps players before their first command arrives.</summary>
        public bool HasLoadout;
    }

    /// <summary>Supplies one player's commands: a local device, a script, an AI or later the network.</summary>
    public interface ICommandSource
    {
        PlayerCommand NextCommand();
    }
}
