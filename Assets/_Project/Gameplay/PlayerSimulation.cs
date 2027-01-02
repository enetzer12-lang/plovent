using System.Collections.Generic;
using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>One player in the simulation. Visuals read it and never write to it.</summary>
    public sealed class SimulatedPlayer
    {
        internal SimulatedPlayer(int id, ICommandSource source, Vector3 spawnPoint)
        {
            Id = id;
            Source = source;
            SpawnPoint = spawnPoint;
            Previous = Current = PlayerState.At(spawnPoint);
        }

        public int Id { get; }
        public Vector3 SpawnPoint { get; }
        public PlayerState Previous { get; internal set; }
        public PlayerState Current { get; internal set; }
        internal ICommandSource Source { get; }

        /// <summary>Feet position between the last two steps, for smooth drawing at any frame rate.</summary>
        public Vector3 DrawnPosition(float blend)
        {
            return Vector3.Lerp(Previous.Position, Current.Position, blend);
        }
    }

    /// <summary>Steps every player at the fixed rate.</summary>
    public sealed class PlayerSimulation : MonoBehaviour
    {
        [SerializeField] private MovementTuning tuning = new();
        [SerializeField] private LoadoutTuning loadouts = new();
        [SerializeField, Tooltip("Players who fall below this height return to their spawn point.")]
        private float killHeight = -30f;

        private readonly List<SimulatedPlayer> players = new();
        private readonly Dictionary<Loadout, MovementTuning> tunings = new();
        private IWorldQuery world;
        private int nextId;

        /// <summary>What everyone shares. Call <see cref="RefreshTuning"/> after changing it.</summary>
        public MovementTuning Tuning => tuning;
        public LoadoutTuning Loadouts => loadouts;
        public IReadOnlyList<SimulatedPlayer> Players => players;

        /// <summary>The creatures that share this world, or null while there are none.</summary>
        public CreatureSimulation Creatures { get; internal set; }

        public IWorldQuery World => world ??= new PhysicsWorldQuery(gameObject.scene.GetPhysicsScene(), tuning,
            gameObject.AddComponent<CapsuleCollider>());

        /// <summary>How far drawing has progressed from the previous step to the current one, 0 to 1.</summary>
        public static float DrawBlend => Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);

        /// <summary>The numbers that one player moves by.</summary>
        public MovementTuning TuningOf(in PlayerState state)
        {
            if (!tunings.TryGetValue(state.Loadout, out MovementTuning own))
            {
                own = LoadoutRules.Moving(tuning, loadouts, state.Loadout);
                tunings.Add(state.Loadout, own);
            }

            return own;
        }

        /// <summary>Applies a change of the shared numbers to every loadout.</summary>
        public void RefreshTuning()
        {
            tunings.Clear();
            if (Creatures != null)
            {
                Creatures.RefreshTuning();
            }
        }

        private void OnValidate() => RefreshTuning();

        public SimulatedPlayer AddPlayer(ICommandSource source, Vector3 spawnPoint)
        {
            var player = new SimulatedPlayer(nextId++, source, spawnPoint);
            players.Add(player);
            return player;
        }

        /// <summary>Takes a player out of the simulation. Their id is never used again.</summary>
        public bool RemovePlayer(SimulatedPlayer player)
        {
            return players.Remove(player);
        }

        /// <summary>Puts a player somewhere else, standing still and with no lines attached.</summary>
        public void Place(SimulatedPlayer player, Vector3 position)
        {
            player.Previous = player.Current = PlayerState.At(position);
        }

        /// <summary>
        /// Shows a player who was stepped elsewhere, such as by the network, at a position that is already
        /// smoothed between two steps. Switch this component off first.
        /// </summary>
        /// <param name="previous">The step before the current one. Animations read the acceleration from the two.</param>
        public void Show(SimulatedPlayer player, PlayerState previous, PlayerState current, Vector3 position)
        {
            previous.Position = current.Position = position;
            player.Previous = previous;
            player.Current = current;
        }

        /// <summary>Steps any player by these rules. Returns false if they were put back at their spawn point.</summary>
        public bool Advance(ref PlayerState state, in PlayerCommand command, Vector3 spawnPoint, float deltaTime)
        {
            LoadoutRules.Arm(ref state, command);
            PlayerState next = PlayerMotor.Step(state, command, TuningOf(state), World, deltaTime);
            bool stays = !command.Respawn && next.Position.y >= killHeight;
            state = stays ? next : PlayerState.At(spawnPoint);
            return stays;
        }

        private void FixedUpdate()
        {
            foreach (SimulatedPlayer player in players)
            {
                Step(player, Time.fixedDeltaTime);
            }
        }

        private void Step(SimulatedPlayer player, float deltaTime)
        {
            PlayerState state = player.Current;
            bool stays = Advance(ref state, player.Source.NextCommand(), player.SpawnPoint, deltaTime);
            player.Previous = stays ? player.Current : state;
            player.Current = state;
        }
    }
}
