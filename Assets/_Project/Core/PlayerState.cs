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

        /// <summary>World direction the player asked to move in during the last step. Length 0 to 1.</summary>
        public Vector3 MoveInput;

        public GrappleLine Left;
        public GrappleLine Right;

        // Last step's buttons, to detect presses.
        public bool JumpHeld;
        public bool GrappleLeftHeld;
        public bool GrappleRightHeld;

        public readonly bool AnyLineAttached => Left.Attached || Right.Attached;

        public static PlayerState At(Vector3 position)
        {
            return new PlayerState { Position = position, GroundNormal = Vector3.up };
        }
    }
}
