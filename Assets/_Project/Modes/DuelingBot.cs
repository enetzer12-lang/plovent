#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Modes
{
    /// <summary>Hunts the nearest other player for a person in tests with many clients: swings there, shoots darts and strikes.</summary>
    public sealed class DuelingBot : ICommandSource
    {
        private const float StrikeDistance = 5f;
        private const float AimHeight = 1.2f;

        private readonly Func<SimulatedPlayer> self;
        private readonly PlayerSimulation players;
        private readonly CreatureTuning tuning;
        private readonly WanderingBot travel;

        public DuelingBot(Func<SimulatedPlayer> self, PlayerSimulation players, CreatureTuning tuning)
        {
            this.self = self;
            this.players = players;
            this.tuning = tuning;
            travel = new WanderingBot(() => self().Current);
        }

        public PlayerCommand NextCommand()
        {
            Vector3 position = self().Current.Position;
            Vector3? nearest = null;
            foreach (SimulatedPlayer other in players.Players)
            {
                if (other != self() && (nearest is not { } best
                    || Vector3.Distance(position, other.Current.Position) < Vector3.Distance(position, best)))
                {
                    nearest = other.Current.Position;
                }
            }

            travel.Goal = nearest;
            PlayerCommand command = travel.NextCommand();
            if (nearest is { } target)
            {
                float distance = Vector3.Distance(position, target);
                command.Strike = distance < StrikeDistance && Time.time % 0.6f < 0.1f;
                command.Fire = distance < tuning.DartRange && Time.time % 0.5f < 0.1f;
                command.FireAim = command.Fire ? (target + Vector3.up * (AimHeight * 0.75f) - position - Vector3.up * AimHeight).normalized : default;
            }

            return command;
        }
    }
}
#endif
