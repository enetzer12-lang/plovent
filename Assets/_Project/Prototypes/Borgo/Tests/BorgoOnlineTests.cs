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
    }
}
