using System.Collections;
using Game.Core;
using Game.Networking;
using Game.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Sandbox.Borgo.Tests
{
    public sealed class BorgoOnlineTests
    {
        [UnityTest]
        public IEnumerator EveryOnlinePlayer_StartsSafelyOnTheSpawnRoof()
        {
            yield return SceneManager.LoadSceneAsync("Borgo", LoadSceneMode.Single);
            yield return new WaitForFixedUpdate();
            var session = Object.FindAnyObjectByType<PrototypeSession>();
            for (int slot = 0; slot < SessionRoster.MaxPlayers; slot++)
            {
                Vector3 spawn = session.SpawnPoint + NetworkSession.SpawnOffset(slot);
                PlayerState state = PlayerState.At(spawn);
                for (int step = 0; step < 50; step++)
                {
                    Assert.That(session.Simulation.Advance(ref state, default, spawn, 0.02f), $"Slot {slot} fell out of the world.");
                }

                Assert.That(state.Grounded, $"Slot {slot} is still falling.");
                Assert.That(Vector3.Distance(state.Position, spawn), Is.LessThan(1.5f), $"Slot {slot} did not stay on the roof.");
            }
        }

        [UnityTest]
        public IEnumerator EveryTower_HasRoomToStand()
        {
            yield return SceneManager.LoadSceneAsync("Borgo", LoadSceneMode.Single);
            yield return new WaitForFixedUpdate();
            var session = Object.FindAnyObjectByType<PrototypeSession>();
            var arena = Object.FindAnyObjectByType<MatchArena>();
            Assert.That(arena.Towers.Count, Is.GreaterThanOrEqualTo(3));
            for (int tower = 0; tower < arena.Towers.Count; tower++)
            {
                TowerSite site = arena.Towers[tower];
                int standing = 0;
                for (int i = 0; i < 24; i++)
                {
                    Vector3 side = Quaternion.Euler(0f, i % 8 * 45f, 0f) * Vector3.forward * (1 + i / 8);
                    PlayerState state = PlayerState.At(site.Floor + side + Vector3.up * 0.3f);
                    for (int step = 0; step < 100; step++)
                    {
                        session.Simulation.Advance(ref state, default, session.SpawnPoint, 0.02f);
                    }

                    standing += state.Grounded && site.Contains(state.Position) ? 1 : 0;
                }

                Debug.Log($"Tower {tower} at {site.Floor}: {standing} of 24 places to stand");
                Assert.That(standing, Is.GreaterThanOrEqualTo(8), $"Tower {tower} is no place to stand.");
            }
        }
    }
}
