using System.Collections;
using Game.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    public sealed class BootstrapSceneTests
    {
        private const float LoadTimeout = 60f;

        [UnityTest]
        public IEnumerator BootstrapScene_OpensThePlayableCity()
        {
            yield return SceneManager.LoadSceneAsync("Bootstrap", LoadSceneMode.Single);
            Bootstrapper bootstrapper = Object.FindAnyObjectByType<Bootstrapper>();
            Assert.That(bootstrapper, Is.Not.Null, "The Bootstrap scene has no Bootstrapper.");

            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (!bootstrapper.IsReady && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(bootstrapper.IsReady, Is.True);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Borgo"));
            Assert.That(Object.FindAnyObjectByType<PrototypeSession>().Player, Is.Not.Null, "Nobody can play.");
            Assert.That(Camera.main, Is.Not.Null, "The city has no main camera.");
        }
    }
}
