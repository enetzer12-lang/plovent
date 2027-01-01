using System;
using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>One creature in the simulation. Visuals read it and never write to it.</summary>
    public sealed class SimulatedCreature
    {
        internal SimulatedCreature(int id, CreatureBrain brain, CreatureState state, Transform body)
        {
            Id = id;
            Brain = brain;
            Body = body;
            Previous = Current = state;
        }

        public int Id { get; }
        public CreatureBrain Brain { get; }
        public CreatureState Previous { get; internal set; }
        public CreatureState Current { get; internal set; }

        /// <summary>Carries the colliders that players stand on and attach lines to.</summary>
        internal Transform Body { get; }

        public Vector3 DrawnPosition(float blend)
        {
            return Vector3.Lerp(Previous.Position, Current.Position, blend);
        }

        public Quaternion DrawnRotation(float blend)
        {
            return Quaternion.Slerp(Previous.Rotation, Current.Rotation, blend);
        }
    }

    public enum CombatEventKind
    {
        EmberHit,
        EmberBurst,
        CreatureDied,
        StompLanded,
        PlayerHurt,
        PlayerKnockedOut,
        HerdArrived,
    }

    /// <summary>Something that just happened in a fight, for effects and the HUD.</summary>
    public readonly struct CombatEvent
    {
        public CombatEvent(CombatEventKind kind, Vector3 position, SimulatedPlayer player = null, float amount = 0f)
        {
            Kind = kind;
            Position = position;
            Player = player;
            Amount = amount;
        }

        public CombatEventKind Kind { get; }
        public Vector3 Position { get; }

        /// <summary>The player who struck or was hurt, if any.</summary>
        public SimulatedPlayer Player { get; }
        public float Amount { get; }
    }

    /// <summary>Steps every creature and every fight at the fixed rate, right after the players have moved.</summary>
    [DefaultExecutionOrder(10)]
    public sealed class CreatureSimulation : MonoBehaviour
    {
        [SerializeField] private PlayerSimulation players;
        [SerializeField] private CreatureTuning tuning = new();
        [SerializeField] private CreaturePaths paths = new();
        [SerializeField, Tooltip("The path point where each creature starts.")] private int[] starts = Array.Empty<int>();

        private readonly List<SimulatedCreature> creatures = new();
        private float quietTime;
        private int herds;

        /// <summary>Raised during the simulation step. Listeners must not change the simulation.</summary>
        public event Action<CombatEvent> Happened;

        public CreatureTuning Tuning => tuning;
        public CreaturePaths Paths => paths;
        public IReadOnlyList<SimulatedCreature> Creatures => creatures;

        public int AliveCount
        {
            get
            {
                int count = 0;
                foreach (SimulatedCreature creature in creatures)
                {
                    count += creature.Current.Alive ? 1 : 0;
                }

                return count;
            }
        }

        private void Awake()
        {
            BringHerd();
        }

        private void FixedUpdate()
        {
            float deltaTime = Time.fixedDeltaTime;
            foreach (SimulatedPlayer player in players.Players)
            {
                HoldOn(player);
                PlayerState state = player.Current;
                CreatureCombat.StepPlayer(ref state, player.Previous.StrikeHeld, tuning, deltaTime);
                player.Current = state;
            }

            foreach (SimulatedCreature creature in creatures)
            {
                Step(creature, deltaTime);
            }

            Physics.SyncTransforms();
            foreach (SimulatedPlayer player in players.Players)
            {
                Strike(player);
            }

            quietTime = AliveCount == 0 ? quietTime + deltaTime : 0f;
            if (quietTime > tuning.HerdReturnDelay)
            {
                BringHerd();
            }
        }

        private void BringHerd()
        {
            foreach (SimulatedCreature creature in creatures)
            {
                Destroy(creature.Body.gameObject);
            }

            creatures.Clear();
            quietTime = 0f;
            herds++;
            for (int i = 0; i < starts.Length; i++)
            {
                int start = starts[i];
                Vector3 ahead = paths.Points[paths.Neighbours(start)[0]] - paths.Points[start];
                CreatureState state = CreatureState.At(paths.Points[start], Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, tuning);
                var brain = new CreatureBrain(paths, tuning, start, herds * 1000 + i);
                creatures.Add(new SimulatedCreature(i, brain, state, CreateBody(state)));
            }

            Happened?.Invoke(new CombatEvent(CombatEventKind.HerdArrived, default));
        }

        private Transform CreateBody(in CreatureState state)
        {
            var body = new GameObject("Creature body");
            body.transform.SetParent(transform, false);
            body.transform.SetPositionAndRotation(state.Position, state.Rotation);

            // Physics expects colliders that move to belong to a body, even one that it never moves itself.
            body.AddComponent<Rigidbody>().isKinematic = true;

            var trunk = body.AddComponent<CapsuleCollider>();
            trunk.direction = 2;
            trunk.center = CreatureShape.BodyCentre;
            trunk.radius = CreatureShape.BodyRadius;
            trunk.height = CreatureShape.BodyHalfLength * 2f;

            var neck = new GameObject("Neck");
            neck.transform.SetParent(body.transform, false);
            Vector3 along = CreatureShape.Head - CreatureShape.NeckBase;
            neck.transform.SetLocalPositionAndRotation(CreatureShape.NeckBase + along * 0.5f, Quaternion.LookRotation(along));
            var throat = neck.AddComponent<CapsuleCollider>();
            throat.direction = 2;
            throat.radius = CreatureShape.NeckRadius;
            throat.height = along.magnitude + CreatureShape.NeckRadius * 2f;
            return body.transform;
        }

        private void Step(SimulatedCreature creature, float deltaTime)
        {
            CreatureCommand command = creature.Current.Alive
                ? creature.Brain.Decide(creature, players.Players, creatures, players.Tuning, players.World, deltaTime)
                : default;
            CreatureState before = creature.Current;
            CreatureState after = CreatureMotor.Step(before, command, tuning, deltaTime);
            creature.Previous = before;
            creature.Current = after;
            creature.Body.SetPositionAndRotation(after.Position, after.Rotation);
            foreach (SimulatedPlayer player in players.Players)
            {
                Carry(player, creature.Id, before, after);
            }

            if (CreatureMotor.Lands(before, after, tuning))
            {
                Land(after);
            }
        }

        /// <summary>Remembers which creature a new line holds on to, so that its anchor moves along.</summary>
        private void HoldOn(SimulatedPlayer player)
        {
            PlayerState state = player.Current;
            state.Left.Creature = Holder(state.Left, player.Previous.Left);
            state.Right.Creature = Holder(state.Right, player.Previous.Right);
            player.Current = state;
        }

        private int Holder(in GrappleLine line, in GrappleLine before)
        {
            const float touching = 0.3f;
            if (!line.Attached || before.Attached)
            {
                return line.Creature;
            }

            foreach (SimulatedCreature creature in creatures)
            {
                if (creature.Current.Alive
                    && CreatureShape.DistanceToSurface(creature.Current.ToLocal(line.Anchor)) < touching)
                {
                    return creature.Id + 1;
                }
            }

            return 0;
        }

        /// <summary>Takes a player's lines, and a player standing on its back, along with a creature.</summary>
        private static void Carry(SimulatedPlayer player, int id, in CreatureState before, in CreatureState after)
        {
            PlayerState state = player.Current;
            CarryLine(ref state.Left, id, before, after);
            CarryLine(ref state.Right, id, before, after);
            if (CreatureCombat.StandsOn(before, state))
            {
                state.Position = after.ToWorld(before.ToLocal(state.Position));
            }

            player.Current = state;
        }

        private static void CarryLine(ref GrappleLine line, int id, in CreatureState before, in CreatureState after)
        {
            if (!line.Attached || line.Creature != id + 1)
            {
                return;
            }

            if (after.Alive)
            {
                line.Anchor = after.ToWorld(before.ToLocal(line.Anchor));
            }
            else
            {
                line = default;
            }
        }

        private void Land(in CreatureState creature)
        {
            bool stomp = creature.Mode == CreatureMode.Stomp;
            if (stomp)
            {
                Happened?.Invoke(new CombatEvent(CombatEventKind.StompLanded, creature.Position));
            }

            foreach (SimulatedPlayer player in players.Players)
            {
                PlayerState state = player.Current;
                float damage;
                if (stomp && CreatureCombat.StandsOn(creature, state))
                {
                    // Being thrown off is enough.
                    damage = 0f;
                }
                else if (stomp ? CreatureCombat.StompHits(creature, state, tuning) : CreatureCombat.LashHits(creature, state, tuning))
                {
                    damage = stomp ? tuning.StompDamage : tuning.LashDamage;
                }
                else
                {
                    continue;
                }

                if (!CreatureCombat.CanReach(creature, state, players.Tuning, players.World))
                {
                    continue;
                }

                Vector3 position = state.Position;
                bool knockedOut = CreatureCombat.Hurt(ref state, creature, damage, tuning);
                player.Current = state;
                if (knockedOut)
                {
                    players.Place(player, player.SpawnPoint);
                }

                Happened?.Invoke(new CombatEvent(knockedOut ? CombatEventKind.PlayerKnockedOut : CombatEventKind.PlayerHurt,
                    position, player, damage));
            }
        }

        private void Strike(SimulatedPlayer player)
        {
            PlayerState state = player.Current;
            if (!CreatureCombat.CanHit(state, tuning))
            {
                return;
            }

            Vector3 from = PlayerMotor.Chest(player.Previous, players.Tuning);
            Vector3 to = PlayerMotor.Chest(state, players.Tuning);
            SimulatedCreature target = null;
            int ember = -1;
            float nearest = float.PositiveInfinity;
            foreach (SimulatedCreature creature in creatures)
            {
                if (CreatureCombat.TryFindEmber(creature.Current, from, to, tuning, out int found, out float distance)
                    && distance < nearest)
                {
                    target = creature;
                    ember = found;
                    nearest = distance;
                }
            }

            if (target == null)
            {
                return;
            }

            state.StrikeSpent = true;
            player.Current = state;

            float damage = CreatureCombat.StrikeDamage(state.Velocity.magnitude, tuning);
            CreatureState hit = target.Current;
            bool burst = CreatureMotor.Damage(ref hit, ember, damage);
            target.Current = hit;
            Vector3 position = hit.ToWorld(CreatureShape.Embers[ember]);
            Happened?.Invoke(new CombatEvent(burst ? CombatEventKind.EmberBurst : CombatEventKind.EmberHit, position, player, damage));
            if (burst && !hit.Alive)
            {
                target.Body.gameObject.SetActive(false);
                Happened?.Invoke(new CombatEvent(CombatEventKind.CreatureDied, hit.Position, player));
            }
        }
    }
}
