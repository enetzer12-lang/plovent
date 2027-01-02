using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    /// <summary>Movement against real colliders.</summary>
    public sealed class PlayerPhysicsTests
    {
        private const float DeltaTime = 0.02f;

        // Far from the origin, so scenes loaded by other tests cannot interfere.
        private static readonly Vector3 Origin = new(5000f, 0f, 5000f);

        private readonly List<GameObject> created = new();
        private readonly MovementTuning tuning = new();
        private IWorldQuery world;

        [TearDown]
        public void RemoveObjects()
        {
            foreach (GameObject item in created)
            {
                Object.DestroyImmediate(item);
            }

            created.Clear();
            world = null;
        }

        [UnityTest]
        public IEnumerator FastPlayer_StopsAtAThinWall()
        {
            Box(new Vector3(0f, -0.5f, 0f), new Vector3(200f, 1f, 200f));
            Box(new Vector3(0f, 10f, 20f), new Vector3(60f, 20f, 0.1f));
            yield return new WaitForFixedUpdate();

            PlayerState state = PlayerState.At(Origin + Vector3.up * 5f);
            state.Velocity = Vector3.forward * tuning.MaxSpeed;
            state = Run(state, default, 100);

            Assert.That(state.Position.z - Origin.z, Is.InRange(19f, 20f));
            Assert.That(state.Grounded, Is.True);
        }

        [UnityTest]
        public IEnumerator Player_RunsUpARampAndStaysOnIt()
        {
            Box(new Vector3(0f, -0.5f, 0f), new Vector3(200f, 1f, 200f));
            Box(new Vector3(0f, 8f, 20f), new Vector3(20f, 1f, 40f), Quaternion.Euler(-25f, 0f, 0f));
            yield return new WaitForFixedUpdate();

            PlayerState state = Run(PlayerState.At(Origin + new Vector3(0f, 0.1f, -5f)), default, 10);
            state = Run(state, new PlayerCommand { Move = Vector2.up }, 100);

            Assert.That(state.Position.y, Is.GreaterThan(3f));
            Assert.That(state.Grounded, Is.True);
        }

        [UnityTest]
        public IEnumerator RandomInput_NeverEscapesAClosedRoom()
        {
            const float half = 30f;
            Box(new Vector3(0f, -0.5f, 0f), new Vector3(62f, 1f, 62f));
            Box(new Vector3(0f, 40.5f, 0f), new Vector3(62f, 1f, 62f));
            Box(new Vector3(half + 0.5f, 20f, 0f), new Vector3(1f, 42f, 62f));
            Box(new Vector3(-half - 0.5f, 20f, 0f), new Vector3(1f, 42f, 62f));
            Box(new Vector3(0f, 20f, half + 0.5f), new Vector3(62f, 42f, 1f));
            Box(new Vector3(0f, 20f, -half - 0.5f), new Vector3(62f, 42f, 1f));
            Box(new Vector3(8f, 6f, 5f), new Vector3(6f, 12f, 6f), Quaternion.Euler(0f, 30f, 0f));
            Box(new Vector3(-9f, 3f, -7f), new Vector3(14f, 1f, 10f), Quaternion.Euler(20f, 50f, 10f));
            Box(new Vector3(-6f, 20f, 9f), new Vector3(12f, 2f, 3f), Quaternion.Euler(0f, 0f, 35f));
            yield return new WaitForFixedUpdate();

            var room = new Bounds(Origin + Vector3.up * 20f, new Vector3(60f, 40f, 60f));
            for (int seed = 0; seed < 20; seed++)
            {
                var random = new System.Random(seed);
                PlayerState state = PlayerState.At(Origin + Vector3.up);
                for (int i = 0; i < 150; i++)
                {
                    state = Run(state, RandomCommand(random), 20);
                    Vector3 chest = PlayerMotor.Chest(state, tuning);
                    Assert.That(room.Contains(chest), Is.True, $"seed {seed}, part {i}: escaped to {chest - Origin}");
                    Assert.That(state.Velocity.magnitude, Is.LessThanOrEqualTo(tuning.MaxSpeed + 0.01f));
                }
            }
        }

        [UnityTest]
        public IEnumerator Simulation_MovesEachPlayerByTheirOwnCommands()
        {
            Box(new Vector3(0f, -0.5f, 0f), new Vector3(200f, 1f, 200f));
            var host = new GameObject("Simulation");
            created.Add(host);
            PlayerSimulation simulation = host.AddComponent<PlayerSimulation>();
            SimulatedPlayer runner = simulation.AddPlayer(new Scripted(new PlayerCommand { Move = Vector2.up }), Origin + Vector3.up);
            SimulatedPlayer waiter = simulation.AddPlayer(new Scripted(default), Origin + new Vector3(5f, 1f, 0f));

            for (int i = 0; i < 50; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(runner.Current.Position.z - Origin.z, Is.GreaterThan(4f));
            Assert.That(waiter.Current.Position.z - Origin.z, Is.EqualTo(0f).Within(0.01f));
            Assert.That(runner.Id, Is.Not.EqualTo(waiter.Id));
        }

        [UnityTest]
        public IEnumerator RemovedPlayer_StopsMovingAndTheirIdIsNotReused()
        {
            Box(new Vector3(0f, -0.5f, 0f), new Vector3(200f, 1f, 200f));
            var host = new GameObject("Simulation");
            created.Add(host);
            PlayerSimulation simulation = host.AddComponent<PlayerSimulation>();
            var forward = new Scripted(new PlayerCommand { Move = Vector2.up });
            SimulatedPlayer leaver = simulation.AddPlayer(forward, Origin + Vector3.up);
            SimulatedPlayer stayer = simulation.AddPlayer(forward, Origin + new Vector3(5f, 1f, 0f));

            Assert.That(simulation.RemovePlayer(leaver), Is.True);
            SimulatedPlayer joiner = simulation.AddPlayer(forward, Origin + new Vector3(10f, 1f, 0f));
            for (int i = 0; i < 25; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(leaver.Current.Position, Is.EqualTo(leaver.SpawnPoint));
            Assert.That(stayer.Current.Position.z - Origin.z, Is.GreaterThan(1f));
            Assert.That(joiner.Id, Is.Not.EqualTo(stayer.Id).And.Not.EqualTo(leaver.Id));
        }

        private PlayerState Run(PlayerState state, in PlayerCommand command, int steps)
        {
            if (world == null)
            {
                var body = new GameObject("Body");
                created.Add(body);
                world = new PhysicsWorldQuery(Physics.defaultPhysicsScene, tuning, body.AddComponent<CapsuleCollider>());
            }

            for (int i = 0; i < steps; i++)
            {
                state = PlayerMotor.Step(state, command, tuning, world, DeltaTime);
            }

            return state;
        }

        private void Box(Vector3 position, Vector3 size, Quaternion? rotation = null)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.SetPositionAndRotation(Origin + position, rotation ?? Quaternion.identity);
            box.transform.localScale = size;
            created.Add(box);
        }

        private static PlayerCommand RandomCommand(System.Random random)
        {
            float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);
            return new PlayerCommand
            {
                Move = new Vector2(Range(-1f, 1f), Range(-1f, 1f)),
                Yaw = Range(0f, 360f),
                Aim = new Vector3(Range(-1f, 1f), Range(-1f, 1f), Range(-1f, 1f)).normalized,
                Jump = random.Next(2) == 0,
                GrappleLeft = random.Next(2) == 0,
                GrappleRight = random.Next(2) == 0,
                DashLeft = random.Next(4) == 0,
                DashRight = random.Next(4) == 0,
            };
        }

        private sealed class Scripted : ICommandSource
        {
            private readonly PlayerCommand command;

            public Scripted(PlayerCommand command)
            {
                this.command = command;
            }

            public PlayerCommand NextCommand()
            {
                return command;
            }
        }
    }
}
