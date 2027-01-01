#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using Game.Core;
using Game.Gameplay;
using UnityEngine;

namespace Game.Modes
{
    /// <summary>Hunts creatures for a person in tests with many clients: swings there, shoots darts, pulls itself to an ember and strikes.</summary>
    public sealed class FightingBot : ICommandSource
    {
        private const float DiveRange = 24f;
        private const float DiveSeconds = 1.4f;
        private const float RestSeconds = 0.6f;
        private const float ChestHeight = 1.2f;
        private const float StrikeDistance = 3.6f;

        private readonly Func<PlayerState> state;
        private readonly CreatureSimulation creatures;
        private readonly WanderingBot travel;
        private float diveStart = float.NegativeInfinity;

        public FightingBot(Func<PlayerState> state, CreatureSimulation creatures)
        {
            this.state = state;
            this.creatures = creatures;
            travel = new WanderingBot(state);
        }

        public PlayerCommand NextCommand()
        {
            Vector3 chest = state().Position + Vector3.up * ChestHeight;
            Vector3? ember = NearestEmber(chest);
            travel.Goal = ember;
            float diving = Time.time - diveStart;
            bool fires = ember is { } seen && Vector3.Distance(chest, seen) < creatures.Tuning.DartRange && Time.time % 0.5f < 0.1f;
            if (ember is not { } target || (Vector3.Distance(chest, target) > DiveRange && diving > DiveSeconds))
            {
                PlayerCommand command = travel.NextCommand();
                command.Fire = fires;
                command.FireAim = fires ? (ember.Value - chest).normalized : default;
                return command;
            }

            if (diving > DiveSeconds + RestSeconds)
            {
                diveStart = Time.time;
                diving = 0f;
            }

            Vector3 way = target - chest;
            bool pulls = diving is > 0.1f and < DiveSeconds;
            return new PlayerCommand
            {
                Move = pulls ? Vector2.up : Vector2.down,
                Yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg,
                Aim = way.normalized,
                Fire = fires,
                FireAim = fires ? way.normalized : default,
                GrappleLeft = pulls,
                Jump = pulls,
                Strike = pulls && way.magnitude < StrikeDistance,
            };
        }

        private Vector3? NearestEmber(Vector3 from)
        {
            Vector3? nearest = null;
            foreach (SimulatedCreature creature in creatures.Creatures)
            {
                CreatureState body = creature.Current;
                for (int i = 0; body.Alive && i < CreatureShape.Embers.Length; i++)
                {
                    Vector3 ember = body.ToWorld(CreatureShape.Embers[i]);
                    if (body.Embers[i] > 0f && (nearest is not { } best || Vector3.Distance(from, ember) < Vector3.Distance(from, best)))
                    {
                        nearest = ember;
                    }
                }
            }

            return nearest;
        }
    }
}
#endif
