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
        [UnityTest]
        public IEnumerator BootstrapScene_LoadsAndBecomesReady()
        {
            yield return SceneManager.LoadSceneAsync("Bootstrap", LoadSceneMode.Single);
            yield return null;

            Bootstrapper bootstrapper = Object.FindAnyObjectByType<Bootstrapper>();
            Assert.That(bootstrapper, Is.Not.Null, "The Bootstrap scene has no Bootstrapper.");
            Assert.That(bootstrapper.IsReady, Is.True);
            Assert.That(Camera.main, Is.Not.Null, "The Bootstrap scene has no main camera.");
        }
    }
}
