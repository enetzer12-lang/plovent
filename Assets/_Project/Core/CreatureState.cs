using System;
using UnityEngine;

namespace Game.Core
{
    /// <summary>All of them come from the same world: slate, bone and embers that keep them alive.</summary>
    public enum CreatureKind
    {
        /// <summary>Four long legs and three embers, each of which powers an ability.</summary>
        Lanternback,

        /// <summary>A low, armoured charger. Its core is only open while it overheats after a charge.</summary>
        Kilnhorn,

        /// <summary>A hooded figure on high stilts. Without its knees it falls, and only then its crown is open.</summary>
        Wickstrider,

        /// <summary>It floats above the streets. Its lanterns light up again unless all of them burst in time.</summary>
        Gloamdrift,
    }

    public enum CreatureMode
    {
        Walk,
        Stomp,
        Snap,
        Pulse,
        Spit,
        Charge,
        Stab,
        Sweep,
        Spiral,
        Stagger,

        /// <summary>A Kilnhorn after a charge, with its shutters open.</summary>
        Overheat,

        /// <summary>A Wickstrider on the ground.</summary>
        Fallen,

        /// <summary>A Wickstrider on its way up again.</summary>
        Rise,
        Dying,
        Dead,
    }

    public enum CreatureAttack
    {
        None,
        Stomp,
        Snap,
        Pulse,
        Spit,
        Charge,
        Stab,
        Sweep,
        Spiral,
    }

    /// <summary>Everything one creature wants to do in one simulation step. Its brain or later the network decides.</summary>
    public struct CreatureCommand
    {
        /// <summary>World direction to walk in. Length 1 is the hunting speed.</summary>
        public Vector3 Move;

        /// <summary>World direction to turn to.</summary>
        public Vector3 Facing;

        public CreatureAttack Attack;

        /// <summary>World point that an attack is aimed at. It may still change during the wind-up.</summary>
        public Vector3 Target;
    }

    /// <summary>A glowing shot on its way. It flies straight, so a change of direction evades it.</summary>
    [Serializable]
    public struct EmberBolt
    {
        public int Id;
        public Vector3 Position;
        public Vector3 Velocity;
        public float Age;

        /// <summary>How long it flies if it meets nothing.</summary>
        public float Lifetime;
        public float Damage;
    }

    /// <summary>The complete state of one creature.</summary>
    [Serializable]
    public struct CreatureState
    {
        public CreatureKind Kind;

        /// <summary>The point on the ground below the middle of the body.</summary>
        public Vector3 Position;
        public Vector3 Velocity;
        public float Yaw;

        /// <summary>Metres walked so far. The legs are drawn from it.</summary>
        public float Stride;

        public CreatureMode Mode;
        public float ModeTime;
        public float AttackCooldown;

        /// <summary>World point of the current or last aimed attack.</summary>
        public Vector3 Target;

        /// <summary>Health left in each weak point, in the order of <see cref="CreatureBody.Embers"/>.</summary>
        public Vector3 Embers;

        /// <summary>How far the whole body has come down from its normal height, in metres.</summary>
        public float Drop;

        /// <summary>Time left until burst weak points light up again, or 0 while none will.</summary>
        public float Relight;

        public readonly Quaternion Rotation => Quaternion.Euler(0f, Yaw, 0f);
        public readonly bool Alive => Mode < CreatureMode.Dying;

        public readonly int EmbersLeft => (Embers.x > 0f ? 1 : 0) + (Embers.y > 0f ? 1 : 0) + (Embers.z > 0f ? 1 : 0);

        public readonly CreatureBody Body => CreatureBody.Of(Kind);

        /// <summary>The origin of the body. It only differs from the position while the body is down.</summary>
        public readonly Vector3 Origin => Position + Vector3.down * Drop;

        public static CreatureState At(Vector3 position, float yaw, CreatureTuning tuning, CreatureKind kind = CreatureKind.Lanternback)
        {
            return new CreatureState { Kind = kind, Position = position, Yaw = yaw, Embers = tuning.EmberHealthOf(kind) };
        }

        /// <summary>Whether a strike or a dart can hurt this weak point now. Armour covers some of them most of the time.</summary>
        public readonly bool IsOpen(int ember)
        {
            return Alive && Embers[ember] > 0f && !IsShut(ember);
        }

        /// <summary>Armour covers this weak point.</summary>
        public readonly bool IsShut(int ember)
        {
            return Kind switch
            {
                CreatureKind.Kilnhorn => Mode != CreatureMode.Overheat,
                CreatureKind.Wickstrider => ember == CreatureBody.Crown && Mode != CreatureMode.Fallen,
                _ => false,
            };
        }

        public readonly Vector3 ToWorld(Vector3 local)
        {
            return Origin + Rotation * local;
        }

        public readonly Vector3 ToLocal(Vector3 world)
        {
            return Quaternion.Inverse(Rotation) * (world - Origin);
        }
    }
}
