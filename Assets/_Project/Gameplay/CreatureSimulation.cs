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
            Previous = Current = Present = state;
        }

        public int Id { get; }

        /// <summary>Decides for it, or null when a server does that.</summary>
        public CreatureBrain Brain { get; }

        /// <summary>The player it hunts, or null.</summary>
        public SimulatedPlayer Prey { get; internal set; }

        public CreatureState Previous { get; internal set; }
        public CreatureState Current { get; internal set; }

        /// <summary>
        /// Where the players see it. The same as <see cref="Current"/>, except on a server, which decides ahead.
        /// </summary>
        internal CreatureState Present { get; set; }

        public CreatureKind Kind => Current.Kind;

        /// <summary>Carries the colliders that players stand on and attach lines to.</summary>
        internal Transform Body { get; }

        public Vector3 DrawnPosition(float blend)
        {
            return Vector3.Lerp(Previous.Position, Current.Position, blend);
        }

        /// <summary>How far the body has come down from its normal height.</summary>
        public float DrawnDrop(float blend)
        {
            return Mathf.Lerp(Previous.Drop, Current.Drop, blend);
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
        PulseLanded,
        StabLanded,

        /// <summary>A Wickstrider without knees hit the ground.</summary>
        CreatureFell,

        /// <summary>Burst weak points burn again, because nobody finished the creature in time.</summary>
        EmbersRelit,

        /// <summary>A player struck at a weak point that armour covers.</summary>
        ArmourStruck,
        BoltFired,
        BoltBurst,
        PlayerHurt,
        PlayerKnockedOut,
        HerdArrived,
        DartFired,
        DartBlocked,
        OutOfDarts,

        /// <summary>A player hit another player. The player of the event is the attacker.</summary>
        PlayerStruck,

        /// <summary>A player knocked out another player. The player of the event is the attacker.</summary>
        PlayerDefeated,

        /// <summary>Other creatures are shown now, because the player joined or left a server.</summary>
        HerdReplaced,
    }

    /// <summary>Something that just happened in a fight, for effects and the HUD.</summary>
    public readonly struct CombatEvent
    {
        public CombatEvent(CombatEventKind kind, Vector3 position, SimulatedPlayer player = null, float amount = 0f, int ember = -1,
            CreatureKind creature = CreatureKind.Lanternback)
        {
            Kind = kind;
            Position = position;
            Player = player;
            Amount = amount;
            Ember = ember;
            Creature = creature;
        }

        public CombatEventKind Kind { get; }
        public Vector3 Position { get; }

        /// <summary>The player who struck, fired or was hurt, if any.</summary>
        public SimulatedPlayer Player { get; }

        /// <summary>The damage done, or how far an attack reached.</summary>
        public float Amount { get; }

        /// <summary>The weak point that was struck, or -1.</summary>
        public int Ember { get; }

        /// <summary>The kind of creature whose armour was struck.</summary>
        public CreatureKind Creature { get; }
    }

    /// <summary>
    /// Steps every creature and every fight at the fixed rate, right after the players have moved. Switched
    /// off, it lets the network do that: a server decides with <see cref="Decide"/>, a client uses <see cref="Show"/>.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public sealed class CreatureSimulation : MonoBehaviour
    {
        [SerializeField] private PlayerSimulation players;
        [SerializeField] private CreatureTuning tuning = new();
        [SerializeField] private CreaturePaths paths = new();
        [SerializeField, Tooltip("The path point where each creature starts. Creatures without one start far from the others.")] private int[] starts = Array.Empty<int>();
        [SerializeField, Tooltip("The herd, in the order of its starts.")] private CreatureKind[] kinds =
        {
            CreatureKind.Lanternback, CreatureKind.Lanternback, CreatureKind.Kilnhorn, CreatureKind.Wickstrider,
            CreatureKind.Gloamdrift, CreatureKind.Kilnhorn, CreatureKind.Wickstrider, CreatureKind.Gloamdrift,
        };

        private static readonly RaycastHit[] BoltHits = new RaycastHit[32];

        private readonly List<SimulatedCreature> creatures = new();
        private readonly List<EmberBolt> bolts = new();
        private readonly Dictionary<Loadout, CreatureTuning> tunings = new();
        private readonly List<DartShot> shots = new();

        /// <summary>The player's own herd, which waits while they are online.</summary>
        private readonly List<SimulatedCreature> waiting = new();
        private CreatureState[] states = Array.Empty<CreatureState>();
        private float? shownBlend;
        private float quietTime;
        private int boltsFired;
        private int herds;

        /// <summary>Raised during the simulation step. Listeners must not change the simulation.</summary>
        public event Action<CombatEvent> Happened;

        /// <summary>What everyone shares. What depends on a player's loadout comes from <see cref="TuningOf"/>.</summary>
        public CreatureTuning Tuning => tuning;
        public CreaturePaths Paths => paths;
        public IReadOnlyList<SimulatedCreature> Creatures => creatures;
        public IReadOnlyList<EmberBolt> Bolts => bolts;

        /// <summary>How many creatures a herd has.</summary>
        public int HerdSize => kinds.Length;

        /// <summary>Counts the herds that arrived so far.</summary>
        public int Herds => herds;

        /// <summary>How far drawing has progressed from a creature's previous step to its current one, 0 to 1.</summary>
        public float DrawBlend => shownBlend ?? PlayerSimulation.DrawBlend;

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

        /// <summary>The numbers that one player fights by: their weapons, their darts and their health.</summary>
        public CreatureTuning TuningOf(in PlayerState state)
        {
            if (!tunings.TryGetValue(state.Loadout, out CreatureTuning own))
            {
                own = LoadoutRules.Fighting(tuning, players.Loadouts, state.Loadout);
                tunings.Add(state.Loadout, own);
            }

            return own;
        }

        internal void RefreshTuning() => tunings.Clear();

        private void OnValidate() => RefreshTuning();

        private void Awake()
        {
            BringHerd();
        }

        private void OnEnable()
        {
            players.Creatures = this;
        }

        private void OnDisable()
        {
            // Online, only this component is off: the creatures are still there, and darts are aimed at them.
            if (!gameObject.activeInHierarchy)
            {
                players.Creatures = null;
            }
        }

        /// <summary>Finds the first weak point on a straight line, if one is closer than the given distance.</summary>
        public bool TryFindEmberAhead(Vector3 from, Vector3 direction, ref float distance, out SimulatedCreature target, out int ember)
        {
            target = null;
            ember = -1;
            foreach (SimulatedCreature creature in creatures)
            {
                if (CreatureCombat.TryFindEmberAhead(creature.Current, from, direction, ref distance, out int found))
                {
                    target = creature;
                    ember = found;
                }
            }

            return target != null;
        }

        private void FixedUpdate()
        {
            float deltaTime = Time.fixedDeltaTime;
            ReadStates();
            foreach (SimulatedPlayer player in players.Players)
            {
                PlayerState state = player.Current;
                CreatureContact.HoldOn(ref state, player.Previous, states);
                CreatureCombat.StepPlayer(ref state, player.Previous.StrikeHeld, TuningOf(state), deltaTime);
                player.Current = state;

                // Before the creatures move, because the player aimed at where they still are.
                Fire(player, deltaTime);
            }

            MoveBolts(deltaTime);
            foreach (SimulatedCreature creature in creatures)
            {
                Step(creature, deltaTime);
            }

            Physics.SyncTransforms();
            ReadStates();
            foreach (SimulatedPlayer player in players.Players)
            {
                Strike(player);
            }

            AwaitHerd(deltaTime);
        }

        /// <summary>
        /// Server only: decides one more step of the herd, ahead of the players. It changes no player, because
        /// each player meets the herd in their own step.
        /// </summary>
        /// <param name="present">Where the players see the creatures now.</param>
        /// <param name="lead">How many seconds the new step is ahead of the players.</param>
        public void Decide(IReadOnlyList<CreatureState> present, float lead, float deltaTime)
        {
            foreach (SimulatedCreature creature in creatures)
            {
                creature.Present = present[creature.Id];
                creature.Previous = creature.Current;
                creature.Current = CreatureMotor.Step(creature.Current, Command(creature, lead, deltaTime), tuning, deltaTime);
            }

            AwaitHerd(deltaTime);
        }

        /// <summary>Server only: a player struck a weak point. The creature reacts in the next step it decides.</summary>
        public void Damage(int creature, int ember, float amount)
        {
            CreatureState state = creatures[creature].Current;
            CreatureMotor.Damage(ref state, ember, amount, tuning);
            creatures[creature].Current = state;
        }

        /// <summary>Server only: a dart gives the player away.</summary>
        public void Notice(int creature, SimulatedPlayer player) => creatures[creature].Brain.Notice(player);

        /// <summary>Puts the colliders where the creatures are in one step. Dead creatures have none.</summary>
        public void Pose(IReadOnlyList<CreatureState> herd)
        {
            foreach (SimulatedCreature creature in creatures)
            {
                CreatureState state = herd[creature.Id];
                creature.Body.SetPositionAndRotation(state.Origin, state.Rotation);
                if (creature.Body.gameObject.activeSelf != state.Alive)
                {
                    creature.Body.gameObject.SetActive(state.Alive);
                }
            }

            Physics.SyncTransforms();
        }

        /// <summary>How far a bolt can fly before it hits the city. Creatures do not stop it.</summary>
        public float ClearWay(Vector3 from, Vector3 direction, float longest)
        {
            int count = gameObject.scene.GetPhysicsScene().Raycast(from, direction, BoltHits, longest,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                // Only creatures have a body, because only they move.
                if (BoltHits[i].rigidbody == null)
                {
                    longest = Mathf.Min(longest, BoltHits[i].distance);
                }
            }

            return longest;
        }

        /// <summary>Client only: the player's own herd waits, and an empty one takes its place.</summary>
        public void BeginShowing()
        {
            waiting.AddRange(creatures);
            creatures.Clear();
            bolts.Clear();
            foreach (SimulatedCreature creature in waiting)
            {
                creature.Body.gameObject.SetActive(false);
            }

            shownBlend = 0f;
            Raise(new CombatEvent(CombatEventKind.HerdReplaced, default));
        }

        /// <summary>Client only: shows the server's herd between two steps.</summary>
        public void Show(IReadOnlyList<CreatureState> previous, IReadOnlyList<CreatureState> current,
            IReadOnlyList<SimulatedPlayer> prey, IReadOnlyList<EmberBolt> flying, float blend)
        {
            for (int i = creatures.Count; i < current.Count; i++)
            {
                creatures.Add(new SimulatedCreature(i, null, current[i], CreateBody(current[i])));
            }

            foreach (SimulatedCreature creature in creatures)
            {
                creature.Previous = previous[creature.Id];
                creature.Current = creature.Present = current[creature.Id];
                creature.Prey = prey[creature.Id];
            }

            bolts.Clear();
            bolts.AddRange(flying);
            shownBlend = blend;
        }

        /// <summary>Client only: brings the player's own herd back as they left it.</summary>
        public void EndShowing()
        {
            foreach (SimulatedCreature creature in creatures)
            {
                Destroy(creature.Body.gameObject);
            }

            creatures.Clear();
            bolts.Clear();
            creatures.AddRange(waiting);
            waiting.Clear();
            foreach (SimulatedCreature creature in creatures)
            {
                creature.Body.gameObject.SetActive(creature.Current.Alive);
            }

            shownBlend = null;
            Raise(new CombatEvent(CombatEventKind.HerdReplaced, default));
        }

        /// <summary>Tells the effects and the HUD about something that happened in a fight.</summary>
        public void Raise(CombatEvent happened) => Happened?.Invoke(happened);

        private void ReadStates()
        {
            Array.Resize(ref states, creatures.Count);
            for (int i = 0; i < states.Length; i++)
            {
                states[i] = creatures[i].Current;
            }
        }

        private void AwaitHerd(float deltaTime)
        {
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
            bolts.Clear();
            quietTime = 0f;
            herds++;
            var taken = new List<int>(starts);
            for (int i = 0; i < kinds.Length; i++)
            {
                if (i == taken.Count)
                {
                    taken.Add(paths.Furthest(taken));
                }

                int start = taken[i];
                Vector3 ahead = paths.Points[paths.Neighbours(start)[0]] - paths.Points[start];
                CreatureState state = CreatureState.At(paths.Points[start], Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, tuning, kinds[i]);
                var brain = new CreatureBrain(paths, tuning, kinds[i], start, herds * 1000 + i);
                creatures.Add(new SimulatedCreature(i, brain, state, CreateBody(state)));
            }

            Happened?.Invoke(new CombatEvent(CombatEventKind.HerdArrived, default));
        }

        private Transform CreateBody(in CreatureState state)
        {
            var body = new GameObject("Creature body");
            body.transform.SetParent(transform, false);
            body.transform.SetPositionAndRotation(state.Origin, state.Rotation);

            // Physics expects colliders that move to belong to a body, even one that it never moves itself.
            body.AddComponent<Rigidbody>().isKinematic = true;
            foreach (CreatureBody.Limb limb in state.Body.Limbs)
            {
                var part = new GameObject("Limb");
                part.transform.SetParent(body.transform, false);
                Vector3 along = limb.To - limb.From;
                part.transform.SetLocalPositionAndRotation(limb.From + along * 0.5f, Quaternion.FromToRotation(Vector3.forward, along));
                var capsule = part.AddComponent<CapsuleCollider>();
                capsule.direction = 2;
                capsule.radius = limb.Radius;
                capsule.height = along.magnitude + limb.Radius * 2f;
            }

            return body.transform;
        }

        private CreatureCommand Command(SimulatedCreature creature, float lead, float deltaTime)
        {
            CreatureCommand command = creature.Current.Alive
                ? creature.Brain.Decide(creature, players.Players, creatures, players.Tuning, players.World, lead, deltaTime)
                : default;
            creature.Prey = creature.Brain.Prey;
            return command;
        }

        private void Step(SimulatedCreature creature, float deltaTime)
        {
            CreatureState before = creature.Present = creature.Current;
            CreatureCommand command = Command(creature, 0f, deltaTime);
            CreatureState after = CreatureMotor.Step(before, command, tuning, deltaTime);
            creature.Previous = before;
            creature.Current = after;
            creature.Body.SetPositionAndRotation(after.Origin, after.Rotation);
            foreach (SimulatedPlayer player in players.Players)
            {
                PlayerState state = player.Current;
                CreatureContact.Carry(ref state, creature.Id, before, after);
                player.Current = state;
            }

            if (after.EmbersLeft > before.EmbersLeft)
            {
                Raise(new CombatEvent(CombatEventKind.EmbersRelit, after.ToWorld(after.Body.Centre)));
            }

            if (CreatureMotor.Lands(before, after, tuning))
            {
                Land(creature);
            }
        }

        private void Land(SimulatedCreature attacker)
        {
            CreatureState creature = attacker.Current;
            if (CreatureContact.TryDescribe(creature, tuning, out CombatEvent landed))
            {
                Raise(landed);
            }

            if (creature.Mode is CreatureMode.Spit or CreatureMode.Spiral)
            {
                bolts.Add(CreatureCombat.Fire(creature, boltsFired++, tuning));
                return;
            }

            foreach (SimulatedPlayer player in players.Players)
            {
                PlayerState state = player.Current;
                if (CreatureContact.Touches(creature, attacker.Id, state, tuning, out float damage)
                    && CreatureCombat.CanReach(creature, state, players.Tuning, players.World))
                {
                    Hurt(player, CreatureCombat.ThrowAway(creature, state, tuning), damage);
                }
            }
        }

        private void MoveBolts(float deltaTime)
        {
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                // A fresh bolt is still inside the creature's own head.
                const float leavingTime = 0.06f;
                EmberBolt bolt = bolts[i];
                Vector3 from = bolt.Position;
                float length = bolt.Velocity.magnitude * deltaTime;
                Vector3 to = from + bolt.Velocity * deltaTime;
                bool ends = bolt.Age > bolt.Lifetime;
                if (bolt.Age > leavingTime && players.World.Raycast(from, bolt.Velocity.normalized, length, out SurfaceHit wall))
                {
                    to = wall.Point;
                    ends = true;
                }

                foreach (SimulatedPlayer player in players.Players)
                {
                    PlayerState state = player.Current;
                    if (CreatureCombat.BoltHits(from, to, player.Previous, state, tuning))
                    {
                        Hurt(player, CreatureContact.PushByBolt(state, bolt.Velocity, tuning), bolt.Damage);
                        to = state.Position + Vector3.up;
                        ends = true;
                        break;
                    }
                }

                bolt.Position = to;
                bolt.Age += deltaTime;
                bolts[i] = bolt;
                if (ends)
                {
                    bolts.RemoveAt(i);
                    Happened?.Invoke(new CombatEvent(CombatEventKind.BoltBurst, to));
                }
            }
        }

        private void Hurt(SimulatedPlayer player, Vector3 velocity, float damage)
        {
            PlayerState state = player.Current;
            if (CreatureCombat.IsSpared(state, tuning))
            {
                return;
            }

            Vector3 position = state.Position;
            bool knockedOut = CreatureCombat.Hurt(ref state, velocity, damage, TuningOf(state));
            player.Current = state;
            if (knockedOut)
            {
                players.Place(player, player.SpawnPoint);
            }

            Happened?.Invoke(new CombatEvent(knockedOut ? CombatEventKind.PlayerKnockedOut : CombatEventKind.PlayerHurt,
                position, player, damage));
        }

        private void Strike(SimulatedPlayer player)
        {
            PlayerState state = player.Current;
            CreatureTuning own = TuningOf(state);
            if (CreatureContact.StrikesArmour(state, player.Previous, states, own, players.Tuning, out int armoured, out int covered))
            {
                CreatureState shut = states[armoured];
                Raise(new CombatEvent(CombatEventKind.ArmourStruck, shut.ToWorld(shut.Body.Embers[covered]), player,
                    ember: covered, creature: shut.Kind));
            }

            if (!CreatureContact.TryStrike(ref state, player.Previous, states, own, players.Tuning,
                out int creature, out int ember, out float damage))
            {
                return;
            }

            player.Current = state;
            Wound(player, creatures[creature], ember, damage);
        }

        private void Fire(SimulatedPlayer player, float deltaTime)
        {
            PlayerState state = player.Current;
            CreatureTuning own = TuningOf(state);
            CreatureContact.Shoot(ref state, player.Previous, states, own, players.Tuning, players.World, deltaTime, shots, out bool empty);
            player.Current = state;
            if (empty)
            {
                Raise(new CombatEvent(CombatEventKind.OutOfDarts, state.Position, player));
            }

            foreach (DartShot shot in shots)
            {
                Raise(new CombatEvent(CombatEventKind.DartFired, shot.End, player));
                if (shot.Creature >= 0)
                {
                    creatures[shot.Creature].Brain.Notice(player);
                    Wound(player, creatures[shot.Creature], shot.Ember, own.DartDamage);
                }
                else if (shot.Blocked)
                {
                    Raise(new CombatEvent(CombatEventKind.DartBlocked, shot.End, player));
                }
            }
        }

        private void Wound(SimulatedPlayer player, SimulatedCreature target, int ember, float damage)
        {
            CreatureState hit = target.Current;
            if (hit.Embers[ember] <= 0f)
            {
                // An earlier dart of the same press has already burst it.
                return;
            }

            bool burst = CreatureMotor.Damage(ref hit, ember, damage, tuning);
            target.Current = states[target.Id] = hit;
            Vector3 position = hit.ToWorld(hit.Body.Embers[ember]);
            Happened?.Invoke(new CombatEvent(burst ? CombatEventKind.EmberBurst : CombatEventKind.EmberHit, position, player, damage, ember));
            if (burst && !hit.Alive)
            {
                target.Body.gameObject.SetActive(false);
                Happened?.Invoke(new CombatEvent(CombatEventKind.CreatureDied, hit.Position, player));
            }
        }
    }
}
