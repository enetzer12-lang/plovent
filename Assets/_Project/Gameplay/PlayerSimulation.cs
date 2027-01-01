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
        [SerializeField, Tooltip("Players who fall below this height return to their spawn point.")]
        private float killHeight = -30f;

        private readonly List<SimulatedPlayer> players = new();
        private IWorldQuery world;

        public MovementTuning Tuning => tuning;
        public IReadOnlyList<SimulatedPlayer> Players => players;
        public IWorldQuery World => world ??= new PhysicsWorldQuery(gameObject.scene.GetPhysicsScene(), tuning,
            gameObject.AddComponent<CapsuleCollider>());

        /// <summary>How far drawing has progressed from the previous step to the current one, 0 to 1.</summary>
        public static float DrawBlend => Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);

        public SimulatedPlayer AddPlayer(ICommandSource source, Vector3 spawnPoint)
        {
            var player = new SimulatedPlayer(players.Count, source, spawnPoint);
            players.Add(player);
            return player;
        }

        /// <summary>Puts a player somewhere else, standing still and with no lines attached.</summary>
        public void Place(SimulatedPlayer player, Vector3 position)
        {
            player.Previous = player.Current = PlayerState.At(position);
        }

        /// <summary>Lag spike only: shows a state that the network simulated, so camera and input can read it.</summary>
        public void Present(SimulatedPlayer player, in PlayerState state)
        {
            player.Previous = player.Current = state;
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
            PlayerCommand command = player.Source.NextCommand();
            PlayerState next = PlayerMotor.Step(player.Current, command, tuning, World, deltaTime);
            if (command.Respawn || next.Position.y < killHeight)
            {
                Place(player, player.SpawnPoint);
                return;
            }

            player.Previous = player.Current;
            player.Current = next;
        }
    }
}
