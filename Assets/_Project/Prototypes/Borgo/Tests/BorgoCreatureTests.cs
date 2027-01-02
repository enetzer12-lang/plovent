#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using Game.Core;
using Game.Gameplay;
using Game.Modes;
using Game.Presentation;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Sandbox.Borgo.Tests
{
    /// <summary>The herd in the real city.</summary>
    public sealed class BorgoCreatureTests
    {
        private const string ScenePath = "Assets/_Project/Prototypes/Borgo/Borgo.unity";

        private CreatureSimulation creatures;
        private PlayerSimulation players;
        private SimulatedPlayer player;

        [UnitySetUp]
        public IEnumerator LoadCity()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            creatures = Object.FindAnyObjectByType<CreatureSimulation>();
            var session = Object.FindAnyObjectByType<PrototypeSession>();
            players = session.Simulation;
            player = session.Player;
        }

        [UnityTearDown]
        public IEnumerator LeaveCity()
        {
            Time.timeScale = 1f;
            Scene city = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Empty " + System.Guid.NewGuid()));
            yield return SceneManager.UnloadSceneAsync(city);
        }

        [Test]
        public void EveryStreetOnTheirPathsIsWideEnough()
        {
            foreach (Rigidbody body in creatures.GetComponentsInChildren<Rigidbody>())
            {
                body.gameObject.SetActive(false);
            }

            Physics.SyncTransforms();
            Assert.That(Fits(new Vector3(0f, 0f, -11f), Quaternion.identity), Is.False, "The check must notice the wall of the launch house.");
            foreach (Vector2Int link in creatures.Paths.Links)
            {
                Vector3 from = creatures.Paths.Points[link.x];
                Vector3 to = creatures.Paths.Points[link.y];
                Quaternion heading = Quaternion.LookRotation(to - from);
                for (float along = 0f; along <= Vector3.Distance(from, to); along += 1f)
                {
                    Vector3 position = Vector3.MoveTowards(from, to, along);
                    Assert.That(Fits(position, heading), Is.True, $"Path {link.x}-{link.y} is blocked at {position}");
                    foreach (CreatureKind kind in System.Enum.GetValues(typeof(CreatureKind)))
                    {
                        Assert.That(Fits(kind, position, heading), Is.True, $"Path {link.x}-{link.y} is blocked for a {kind} at {position}");
                    }

                    Assert.That(Physics.Raycast(position + Vector3.up * 2f, Vector3.down, out RaycastHit ground, 4f), Is.True);
                    Assert.That(ground.point.y, Is.EqualTo(position.y).Within(0.15f), $"Path {link.x}-{link.y} leaves the ground");
                }
            }
        }

        /// <summary>Every solid part and every weak point needs room, or nobody could strike it.</summary>
        private static bool Fits(CreatureKind kind, Vector3 position, Quaternion heading)
        {
            CreatureBody body = CreatureBody.Of(kind);
            return body.Limbs.All(limb => !Physics.CheckCapsule(position + heading * limb.From, position + heading * limb.To, limb.Radius + 0.1f))
                && body.Embers.All(ember => !Physics.CheckSphere(position + heading * ember, CreatureShape.EmberRadius));
        }

        private static bool Fits(Vector3 position, Quaternion heading)
        {
            Vector3 centre = position + CreatureShape.BodyCentre;
            Vector3 end = heading * Vector3.forward * (CreatureShape.BodyHalfLength - CreatureShape.BodyRadius);
            return !Physics.CheckCapsule(centre - end, centre + end, CreatureShape.BodyRadius + 0.2f)
                && !Physics.CheckBox(position + Vector3.up * 3.3f, new Vector3(2.2f, 2.8f, 3.4f), heading);
        }

        [UnityTest]
        public IEnumerator TheHerdKeepsWalkingAndStaysOnItsPaths()
        {
            const float slowest = 100f / 90f;
            float[] before = creatures.Creatures.Select(creature => creature.Current.Stride).ToArray();

            // Whoever hunts a player out of reach may stand and wait for them, so that time does not count.
            var walked = new float[before.Length];
            var alone = new float[before.Length];
            Time.timeScale = 20f;
            float end = Time.time + 90f;
            while (Time.time < end)
            {
                yield return new WaitForFixedUpdate();
                foreach (SimulatedCreature creature in creatures.Creatures)
                {
                    Assert.That(DistanceToPaths(creature.Current.Position), Is.LessThan(2.5f));
                }

                for (int i = 0; i < before.Length; i++)
                {
                    SimulatedCreature creature = creatures.Creatures[i];
                    if (creature.Prey == null)
                    {
                        walked[i] += creature.Current.Stride - before[i];
                        alone[i] += Time.fixedDeltaTime;
                    }

                    before[i] = creature.Current.Stride;
                }
            }

            for (int i = 0; i < before.Length; i++)
            {
                Assert.That(walked[i], Is.GreaterThanOrEqualTo(alone[i] * slowest), $"Creature {i} got stuck");
            }

            Assert.That(alone.Count(time => time > 60f), Is.GreaterThanOrEqualTo(6), "Too few creatures walked about to tell.");
        }

        private float DistanceToPaths(Vector3 position)
        {
            return creatures.Paths.Links.Min(link => CreatureShape.DistanceToSegment(position,
                creatures.Paths.Points[link.x], creatures.Paths.Points[link.y]));
        }

        [UnityTest]
        public IEnumerator ALineOnACreatureMovesWithIt()
        {
            // It would stop to attack, and every attack cuts the line.
            creatures.Tuning.SpitRange = 0f;
            creatures.Tuning.PulsePatience = float.PositiveInfinity;
            SimulatedCreature creature = creatures.Creatures[0];
            var commands = new ScriptedCommands();
            SimulatedPlayer second = players.AddPlayer(commands, creature.Current.ToWorld(new Vector3(0f, 0.1f, 30f)));
            yield return new WaitForFixedUpdate();
            commands.Next.Aim = creature.Current.ToWorld(CreatureShape.BodyCentre) - second.Current.Position - Vector3.up * 1.2f;
            commands.Next.GrappleLeft = true;
            for (int i = 0; i < 3; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(second.Current.Left.Creature, Is.EqualTo(creature.Id + 1));
            Vector3 held = creature.Current.ToLocal(second.Current.Left.Anchor);
            Vector3 start = creature.Current.Position;
            for (int i = 0; i < 40; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(Vector3.Distance(creature.Current.Position, start), Is.GreaterThan(1f));
            Assert.That(Vector3.Distance(creature.Current.ToLocal(second.Current.Left.Anchor), held), Is.LessThan(0.05f));
        }

        [UnityTest]
        public IEnumerator StandingInFrontOfACreatureGetsYouKnockedOut()
        {
            SimulatedCreature creature = creatures.Creatures[0];
            var commands = new ScriptedCommands();
            SimulatedPlayer second = players.AddPlayer(commands, creature.Current.ToWorld(new Vector3(0f, 0.1f, 20f)));
            int hits = 0;
            SimulatedPlayer knockedOut = null;
            creatures.Happened += happened =>
            {
                hits += happened.Kind == CombatEventKind.PlayerHurt ? 1 : 0;
                knockedOut = happened.Kind == CombatEventKind.PlayerKnockedOut ? happened.Player : knockedOut;
            };

            Time.timeScale = 10f;
            float end = Time.time + 60f;
            while (knockedOut == null && Time.time < end)
            {
                // Runs straight back at it after every hit.
                Vector3 way = creature.Current.Position - second.Current.Position;
                commands.Next.Move = Vector2.ClampMagnitude(new Vector2(way.x, way.z), 1f);
                yield return new WaitForFixedUpdate();
            }

            Assert.That(knockedOut, Is.SameAs(second));
            Assert.That(hits, Is.InRange(2, 8), "It should take several hits, whichever attacks it chooses.");
            Assert.That(Vector3.Distance(second.Current.Position, second.SpawnPoint), Is.LessThan(5f));
            Assert.That(second.Current.Damage, Is.EqualTo(0f));
            Assert.That(player.Current.Damage, Is.EqualTo(0f), "The other player was not there.");
        }

        [UnityTest]
        public IEnumerator HangingOnForTooLongGetsYouThrownOff()
        {
            // Every other attack would cut the line first.
            creatures.Tuning.StompRange = 0f;
            creatures.Tuning.SnapRange = 0f;
            creatures.Tuning.SpitRange = 0f;
            SimulatedCreature creature = creatures.Creatures[0];
            var commands = new ScriptedCommands();
            SimulatedPlayer second = players.AddPlayer(commands, creature.Current.ToWorld(new Vector3(11f, 0.1f, 0f)));
            bool pulsed = false;
            creatures.Happened += happened => pulsed |= happened.Kind == CombatEventKind.PulseLanded;
            yield return new WaitForFixedUpdate();
            commands.Next.Aim = creature.Current.ToWorld(CreatureShape.BodyCentre) - second.Current.Position - Vector3.up * 1.2f;
            commands.Next.GrappleLeft = true;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(second.Current.Left.Creature, Is.EqualTo(creature.Id + 1));

            float end = Time.time + creatures.Tuning.PulsePatience + creatures.Tuning.PulseWindup + 0.3f;
            while (!pulsed && Time.time < end)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(pulsed, Is.True);
            Assert.That(second.Current.Left.Attached, Is.False);
            Assert.That(second.Current.Damage, Is.GreaterThan(0f));
        }

        [UnityTest]
        public IEnumerator BoltsHitAPlayerInTheOpenButNotBehindAHouse()
        {
            SimulatedCreature creature = creatures.Creatures[0];
            SimulatedPlayer open = players.AddPlayer(new ScriptedCommands(), creature.Current.ToWorld(new Vector3(0f, 0.1f, 40f)));
            int fired = 0;
            creatures.Happened += happened => fired += happened.Kind == CombatEventKind.BoltFired ? 1 : 0;
            Time.timeScale = 5f;
            float end = Time.time + 4f;
            while (open.Current.Damage <= 0f && Time.time < end)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(open.Current.Damage, Is.GreaterThan(0f));

            // The launch house stands between this spot and everything to the north of it.
            players.Place(open, new Vector3(0f, 0.1f, -22f));
            Vector3 chest = open.Current.Position + Vector3.up;
            Assert.That(players.World.Raycast(chest, Vector3.forward, 5f, out _), Is.True);
            CreatureState north = CreatureState.At(new Vector3(0f, 0f, 15f), 180f, creatures.Tuning);
            Assert.That(CreatureCombat.CanReach(north, open.Current, players.Tuning, players.World), Is.False);
            Assert.That(fired, Is.GreaterThan(0));
        }

        [Test]
        public void OnAServer_CreaturesStaySolidAndStandWhereTheyArePut()
        {
            Object.FindAnyObjectByType<OnlineMode>().HandOverCreatures();
            Assert.That(creatures.enabled, Is.False, "The network must step them.");

            CreatureState[] herd = creatures.Creatures.Select(creature => creature.Current).ToArray();
            herd[0].Position += Vector3.up * 300f;
            creatures.Pose(herd);
            Vector3 body = herd[0].ToWorld(CreatureShape.BodyCentre);
            Assert.That(players.World.Raycast(body + Vector3.left * 30f, Vector3.right, 60f, out _), Is.True, "Lines must find it.");

            herd[0].Mode = CreatureMode.Dead;
            creatures.Pose(herd);
            Assert.That(players.World.Raycast(body + Vector3.left * 30f, Vector3.right, 60f, out _), Is.False);
        }

        [UnityTest]
        public IEnumerator DartsHurtOnlyEmbersInTheOpen_AndGiveThePlayerAway()
        {
            Assert.That(creatures.Tuning.Darts, Is.EqualTo(new CreatureTuning().Darts), "The scene and the defaults must agree.");
            Assert.That(creatures.Tuning.DartDamage, Is.EqualTo(new CreatureTuning().DartDamage));
            creatures.Tuning.NoticeRange = 0f;
            creatures.Tuning.SpitRange = 0f;
            SimulatedCreature creature = creatures.Creatures[0];
            var commands = new ScriptedCommands();
            SimulatedPlayer second = players.AddPlayer(commands, creature.Current.ToWorld(new Vector3(12f, 0.1f, -0.5f)));
            float gap = float.PositiveInfinity;
            creatures.Happened += happened => gap = happened.Kind == CombatEventKind.DartBlocked
                ? CreatureShape.DistanceToSurface(creature.Current.ToLocal(happened.Position))
                : gap;
            yield return new WaitForFixedUpdate();
            Assert.That(creature.Brain.Prey, Is.Null);

            // From the ground beside it, its flank covers the lower part of the ember on its back.
            yield return Shoot(commands, second,
                () => creature.Current.ToWorld(CreatureShape.Embers[CreatureShape.BackEmber] + Vector3.down * 0.45f));
            Assert.That(gap, Is.EqualTo(0f).Within(0.05f), "The body should have stopped it.");

            players.Place(second, creature.Current.ToWorld(new Vector3(0f, 0.1f, 40f)));
            yield return Shoot(commands, second, () => creature.Current.ToWorld(CreatureShape.BodyCentre + Vector3.up));
            Assert.That(creature.Current.Embers, Is.EqualTo(Vector3.one * creatures.Tuning.EmberHealth));
            Assert.That(creature.Brain.Prey, Is.Null);

            yield return Shoot(commands, second, () => creature.Current.ToWorld(CreatureShape.Embers[CreatureShape.ThroatEmber]));
            Assert.That(creature.Current.Embers[CreatureShape.ThroatEmber],
                Is.EqualTo(creatures.Tuning.EmberHealth - creatures.Tuning.DartDamage));
            Assert.That(creature.Brain.Prey, Is.SameAs(second));
            Assert.That(second.Current.DartsUsed, Is.EqualTo(2), "Placing a player somewhere else hands them a full launcher.");
            Assert.That(player.Current.DartsUsed, Is.EqualTo(0), "The other player has their own darts.");
        }

        [UnityTest]
        public IEnumerator OnlyAStrikeThatHitsRefillsTheDarts()
        {
            creatures.Tuning.StompRange = 0f;
            creatures.Tuning.SnapRange = 0f;
            creatures.Tuning.SpitRange = 0f;
            SimulatedCreature creature = creatures.Creatures[0];
            var commands = new ScriptedCommands();
            SimulatedPlayer second = players.AddPlayer(commands, creature.Current.ToWorld(new Vector3(0f, 0.1f, 30f)));
            yield return new WaitForFixedUpdate();
            for (int i = 0; i <= creatures.Tuning.Darts; i++)
            {
                yield return Shoot(commands, second, () => second.Current.Position + Vector3.up * 50f);
            }

            Assert.That(second.Current.DartsUsed, Is.EqualTo(creatures.Tuning.Darts));
            yield return Strike(commands);
            Assert.That(second.Current.DartsUsed, Is.EqualTo(creatures.Tuning.Darts), "It hit nothing.");

            // Just above its back.
            PlayerState above = second.Current;
            players.Place(second, creature.Current.ToWorld(CreatureShape.Embers[CreatureShape.BackEmber] + Vector3.up));
            PlayerState placed = second.Current;
            placed.DartsUsed = above.DartsUsed;
            players.Show(second, placed, placed, placed.Position);
            yield return Strike(commands);
            Assert.That(creature.Current.Embers[CreatureShape.BackEmber], Is.LessThan(creatures.Tuning.EmberHealth));
            Assert.That(second.Current.DartsUsed, Is.EqualTo(0));
        }

        private IEnumerator Shoot(ScriptedCommands commands, SimulatedPlayer shooter, System.Func<Vector3> target)
        {
            commands.Next.Fire = true;
            commands.Next.FireAim = (target() - PlayerMotor.Chest(shooter.Current, players.Tuning)).normalized;
            yield return new WaitForFixedUpdate();
            commands.Next.Fire = false;
            for (float time = 0f; time <= creatures.Tuning.DartInterval; time += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
            }
        }

        private IEnumerator Strike(ScriptedCommands commands)
        {
            commands.Next.Strike = true;
            yield return new WaitForFixedUpdate();
            commands.Next.Strike = false;
            for (float time = 0f; time <= creatures.Tuning.StrikeTime; time += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
            }
        }

        [UnityTest]
        public IEnumerator OnlineTheOwnHerdWaits_AndReturnsAfterwards()
        {
            var online = Object.FindAnyObjectByType<OnlineMode>();
            SimulatedCreature creature = creatures.Creatures[0];
            int count = creatures.Creatures.Count;
            Vector3 body = creature.Current.ToWorld(CreatureShape.BodyCentre);
            Assert.That(Physics.CheckSphere(body, 0.5f), Is.True, "The check must notice a creature.");

            // Nothing has arrived from a server yet, so there is no creature at all.
            online.SwitchTo(true);
            Assert.That(Physics.CheckSphere(body, 0.5f), Is.False, "Its collider is still there.");
            Assert.That(creatures.Creatures, Is.Empty);
            Assert.That(creatures.enabled, Is.False, "It must not step by itself.");
            Assert.That(players.Creatures, Is.SameAs(creatures), "Darts are aimed at the creatures of the server.");

            // No server is connected, so the game notices by itself that the player is not online any more.
            yield return null;
            yield return null;
            float stride = creature.Current.Stride;
            Assert.That(Object.FindObjectsByType<CreatureView>().Length, Is.EqualTo(count));
            Assert.That(creatures.Creatures[0], Is.SameAs(creature), "It must be the same herd as before.");
            Assert.That(Object.FindObjectsByType<CombatHud>().Length, Is.EqualTo(1));
            Assert.That(Physics.CheckSphere(creature.Current.ToWorld(CreatureShape.BodyCentre), 0.5f), Is.True);
            Assert.That(player.Current.Damage, Is.EqualTo(0f));
            for (int i = 0; i < 50; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Assert.That(creature.Current.Stride, Is.GreaterThan(stride), "It should walk again.");
        }

        [UnityTest]
        public IEnumerator CombatHud_ShowsTheServersCreaturesToo()
        {
            var hud = Object.FindAnyObjectByType<CombatHud>();
            var camera = Object.FindAnyObjectByType<FollowCamera>();
            camera.enabled = false;
            CreatureState hunter = creatures.Creatures[0].Current;

            // Creatures from a server have no brain here. The server says whom they hunt.
            Object.FindAnyObjectByType<OnlineMode>().enabled = false;
            creatures.enabled = false;
            creatures.BeginShowing();
            creatures.Show(new[] { hunter }, new[] { hunter }, new[] { player }, new EmberBolt[0], 0f);
            creatures.Pose(new[] { hunter });
            Vector3 spot = hunter.ToWorld(new Vector3(0f, 0.1f, 20f));
            players.Place(player, spot);
            camera.transform.position = spot + Vector3.up * 2f;
            camera.transform.LookAt(hunter.ToWorld(CreatureShape.BodyCentre));
            yield return null;
            yield return null;
            Assert.That(hud.Target, Is.SameAs(creatures.Creatures[0]));

            creatures.Show(new[] { hunter }, new[] { hunter }, new SimulatedPlayer[] { null }, new EmberBolt[0], 0f);
            yield return null;
            Assert.That(hud.Target, Is.Null, "It hunts somebody else.");
        }

        [UnityTest]
        public IEnumerator CombatHudKeepsPlayerHealthVisibleAfterTheFight()
        {
            var hud = Object.FindAnyObjectByType<CombatHud>();
            var camera = Object.FindAnyObjectByType<FollowCamera>();
            camera.enabled = false;
            SimulatedCreature target = creatures.Creatures[0];
            Vector3 spot = target.Current.ToWorld(new Vector3(0f, 0.1f, 20f));
            players.Place(player, spot);
            camera.transform.position = spot + Vector3.up * 2f;
            camera.transform.LookAt(target.Current.ToWorld(CreatureShape.BodyCentre));
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return null;

            Assert.That(hud.Target, Is.SameAs(target));
            Assert.That(hud.ShowingHealth, Is.True);
            camera.transform.Rotate(0f, 180f, 0f, Space.World);
            yield return null;
            yield return null;
            Assert.That(hud.Target, Is.Null, "An off-screen attacker must not have floating health bars.");
            Assert.That(hud.ShowingHealth, Is.True);

            players.Place(player, new Vector3(0f, 250f, 0f));
            yield return new WaitForSeconds(0.7f);
            Assert.That(hud.Target, Is.Null);
            Assert.That(player.Current.Damage, Is.Zero);
            Assert.That(hud.ShowingHealth, Is.True, "Full health stays visible outside combat.");
        }

        private sealed class ScriptedCommands : ICommandSource
        {
            public PlayerCommand Next;

            public PlayerCommand NextCommand()
            {
                return Next;
            }
        }
    }
}
#endif
