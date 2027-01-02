#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using Game.Core;
using Game.Gameplay;
using Game.Networking;
using UnityEngine;

namespace Game.Modes
{
    /// <summary>Goes to the lit tower for a person in tests with many clients, and hangs there on a line.</summary>
    public sealed class HoldingBot : ICommandSource
    {
        private const float PullRange = 65f;
        private const float PullSeconds = 4f;
        private const float RestSeconds = 0.3f;
        private const float ChestHeight = 1.2f;

        // A line to the floor itself would leave the feet below it.
        private const float AimHeight = 3f;

        private readonly Func<PlayerState> state;
        private readonly MatchArena arena;
        private readonly WanderingBot travel;

        public HoldingBot(Func<PlayerState> state, MatchArena arena)
        {
            this.state = state;
            this.arena = arena;
            travel = new WanderingBot(state);
        }

        public PlayerCommand NextCommand()
        {
            MatchState match = NetworkSession.Active.Match.State;
            if (match.Objective != ObjectiveKind.Tower)
            {
                // Every match starts on a roof with a clear view of the first tower.
                return default;
            }

            TowerSite tower = arena.Towers[match.Target];
            Vector3 position = state().Position;
            Vector3 way = tower.Floor + Vector3.up * AimHeight - (position + Vector3.up * ChestHeight);
            travel.Goal = tower.Floor;
            if (way.magnitude > PullRange)
            {
                return travel.NextCommand();
            }

            // Lets go now and then, because the line may have caught a house on the way.
            bool pulls = tower.Contains(position) || Time.time % (PullSeconds + RestSeconds) > RestSeconds;
            return new PlayerCommand
            {
                Yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg,
                Aim = way.normalized,
                GrappleRight = pulls,
                Jump = pulls,
            };
        }
    }
}
#endif
