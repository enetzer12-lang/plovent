using System.Collections.Generic;
using System.Diagnostics;
using Game.Core;
using Game.Gameplay;
using Unity.Netcode;
using Unity.Transforms;
using UnityEngine;

namespace Game.Sandbox.LagSpike
{
    /// <summary>Runs the real movement code in the prediction loop, and measures how often the server corrects it.</summary>
    public partial class SpikePlayer : GhostBehaviour
    {
        private const int History = 1024;
        private const float KillHeight = -6f;

        public static readonly List<SpikePlayer> All = new();

        private readonly uint[] historyTicks = new uint[History];
        private readonly Vector3[] historyPositions = new Vector3[History];

        private GhostInput<SpikeInput> input;
        private GhostField<PlayerState> state;

        private float lastCorrection = -1f;
        private Vector3 drawn;
        private bool hasDrawn;

        public PlayerState State => state.Value;

        /// <summary>
        /// Where to draw this player in LateUpdate. The transform of our own player still holds the last tick there:
        /// Netcode smooths the entity before LateUpdate, but copies that to the transform only afterwards.
        /// </summary>
        public Vector3 DrawnPosition => CanWriteState
            ? (Vector3)Ghost.World.EntityManager.GetComponentData<LocalToWorld>(Ghost.Entity).Position
            : transform.position;

        /// <summary>Server only: puts a new player into the world.</summary>
        public void Place(Vector3 position)
        {
            state.Value = PlayerState.At(position);
            transform.position = position;
        }

        public override void OnGhostSpawn()
        {
            All.Add(this);
        }

        public override void OnGhostDespawn()
        {
            All.Remove(this);
        }

        public override void PredictionGatherInput(PredictionGatherInputContext context)
        {
            input.Capture(SpikeHuman.Active && !SpikeHuman.Active.Autopilot
                ? SpikeHuman.Active.NextInput(Netcode.Tick.TickIndexForValidTick)
                : SpikeBot.Next(state.Value, Netcode.Tick.TickIndexForValidTick, Ghost.OwnerNetworkId.Value));
        }

        public override void PredictionUpdate(PredictionUpdateContext context)
        {
            SpikeInput current = input.GetForCurrentTick();
            var command = new PlayerCommand
            {
                Move = current.Move,
                Yaw = current.Yaw,
                Aim = current.Aim,
                Jump = current.Jump,
                GrappleLeft = current.GrappleLeft,
                GrappleRight = current.GrappleRight,
            };

            long started = Stopwatch.GetTimestamp();
            PlayerState next = PlayerMotor.Step(state.Value, command, SpikeSession.Tuning, SpikeSession.World, context.TickedDeltaTime);
            SpikeStats.MotorTicks += Stopwatch.GetTimestamp() - started;
            SpikeStats.MotorSteps++;

            if (current.Respawn || next.Position.y < KillHeight)
            {
                next = PlayerState.At(SpikeSession.SpawnPoint(Ghost.OwnerNetworkId.Value));
            }

            state.Value = next;
            transform.position = next.Position;
            if (!IsServer)
            {
                Compare(Netcode.Tick.TickIndexForValidTick, next.Position);
            }
        }

        /// <summary>A replayed tick that ends somewhere else than before is a correction.</summary>
        private void Compare(uint tick, Vector3 position)
        {
            uint slot = tick % History;
            if (historyTicks[slot] == tick)
            {
                // The last replayed tick of a frame is the newest, so its difference is what the player would see.
                lastCorrection = Vector3.Distance(historyPositions[slot], position);
                SpikeStats.Replays++;
            }

            historyTicks[slot] = tick;
            historyPositions[slot] = position;
        }

        private void LateUpdate()
        {
            if (IsServer)
            {
                return;
            }

            if (lastCorrection >= 0f)
            {
                SpikeStats.Corrections.Add(lastCorrection);
                lastCorrection = -1f;
            }

            // Remote players: how far the drawn body moves in one frame, against the fastest possible flight.
            if (!CanWriteState)
            {
                if (hasDrawn)
                {
                    float moved = Vector3.Distance(drawn, transform.position);
                    SpikeStats.RemoteFrames++;
                    SpikeStats.RemoteDistance += moved;
                    if (moved > SpikeSession.Tuning.MaxSpeed * Time.deltaTime * 1.5f + 0.1f)
                    {
                        SpikeStats.RemoteJumps++;
                    }
                }

                drawn = transform.position;
                hasDrawn = true;
            }
        }
    }
}
