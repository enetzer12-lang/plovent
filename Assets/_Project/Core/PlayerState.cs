using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>One grapple line. The line only pulls: a slack line has no effect.</summary>
    [Serializable]
    public struct GrappleLine
    {
        public bool Attached;
        public Vector3 Anchor;

        /// <summary>The longest distance the line currently allows between chest and anchor.</summary>
        public float Length;

        /// <summary>How fast the line is being shortened, in metres per second.</summary>
        public float ReelSpeed;

        /// <summary>Id of the creature the line holds on to, plus one. 0 is the world, which never moves.</summary>
        public int Creature;
    }

    /// <summary>The complete movement state of one player. Stepping it needs nothing else from the past.</summary>
    [Serializable]
    public struct PlayerState
    {
        /// <summary>World position of the feet.</summary>
        public Vector3 Position;
        public Vector3 Velocity;

        public bool Grounded;
        public Vector3 GroundNormal;

        /// <summary>Time left in which a jump still counts as made from the ground.</summary>
        public float CoyoteTimer;

        /// <summary>Time left in which an early jump press still triggers on landing.</summary>
        public float JumpBufferTimer;

        /// <summary>Time left until the next dash can start. The dash itself is the first part of it.</summary>
        public float DashTimer;

        /// <summary>World direction of the last dash. Horizontal, length 1.</summary>
        public Vector3 DashDirection;

        /// <summary>World direction the player asked to move in during the last step. Length 0 to 1.</summary>
        public Vector3 MoveInput;

        public GrappleLine Left;
        public GrappleLine Right;

        /// <summary>Health lost so far. 0 is unhurt, so a fresh state is always a healthy player.</summary>
        public float Damage;

        /// <summary>Time left until lost health starts to come back.</summary>
        public float RecoverTimer;

        /// <summary>Time left in the current strike, including the pause before the next one.</summary>
        public float StrikeTimer;

        /// <summary>The current strike has already hit something. One strike hits one weak point once.</summary>
        public bool StrikeSpent;

        /// <summary>Darts fired since the last refill. 0 is a full launcher, so a fresh state is always loaded.</summary>
        public int DartsUsed;

        /// <summary>Time left until the next dart can be fired.</summary>
        public float FireTimer;

        /// <summary>World direction of the last press of the fire button.</summary>
        public Vector3 FireAim;

        /// <summary>What the player fights with until they start afresh.</summary>
        public Loadout Loadout;

        /// <summary>
        /// The player has taken a loadout. A fresh state has not, and takes the one in the next command. So a
        /// new choice applies after every respawn, whatever caused it, and never in the middle of a fight.
        /// </summary>
        public bool Armed;

        // Last step's buttons, to detect presses.
        public bool JumpHeld;
        public bool DashLeftHeld;
        public bool DashRightHeld;
        public bool GrappleLeftHeld;
        public bool GrappleRightHeld;
        public bool StrikeHeld;
        public bool FireHeld;

        public readonly bool AnyLineAttached => Left.Attached || Right.Attached;

        public static PlayerState At(Vector3 position)
        {
            return new PlayerState { Position = position, GroundNormal = Vector3.up };
        }
    }
}
