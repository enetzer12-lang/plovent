using System;
using UnityEngine;

namespace Game.Core
{
    public enum CreatureMode
    {
        Walk,
        Stomp,
        Lash,
        Stagger,
        Dying,
        Dead,
    }

    public enum CreatureAttack
    {
        None,
        Stomp,
        Lash,
    }

    /// <summary>Everything one creature wants to do in one simulation step. Its brain or later the network decides.</summary>
    public struct CreatureCommand
    {
        /// <summary>World direction to walk in. Length 1 is the hunting speed.</summary>
        public Vector3 Move;

        /// <summary>World direction to turn to.</summary>
        public Vector3 Facing;

        public CreatureAttack Attack;
    }

    /// <summary>The complete state of one creature.</summary>
    [Serializable]
    public struct CreatureState
    {
        /// <summary>The point on the ground below the middle of the body.</summary>
        public Vector3 Position;
        public Vector3 Velocity;
        public float Yaw;

        /// <summary>Metres walked so far. The legs are drawn from it.</summary>
        public float Stride;

        public CreatureMode Mode;
        public float ModeTime;
        public float AttackCooldown;

        /// <summary>Health left in each weak point, in the order of <see cref="CreatureShape.Embers"/>.</summary>
        public Vector3 Embers;

        public readonly Quaternion Rotation => Quaternion.Euler(0f, Yaw, 0f);
        public readonly bool Alive => Mode < CreatureMode.Dying;

        public readonly int EmbersLeft => (Embers.x > 0f ? 1 : 0) + (Embers.y > 0f ? 1 : 0) + (Embers.z > 0f ? 1 : 0);

        public static CreatureState At(Vector3 position, float yaw, CreatureTuning tuning)
        {
            return new CreatureState { Position = position, Yaw = yaw, Embers = Vector3.one * tuning.EmberHealth };
        }

        public readonly Vector3 ToWorld(Vector3 local)
        {
            return Position + Rotation * local;
        }

        public readonly Vector3 ToLocal(Vector3 world)
        {
            return Quaternion.Inverse(Rotation) * (world - Position);
        }
    }
}
