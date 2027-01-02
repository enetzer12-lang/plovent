using System;
using System.Collections;
using Game.Modes;
using Game.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    /// <summary>What a player meets when the game starts: the main menu, and from there the map.</summary>
    public sealed class BootstrapSceneTests
    {
        private const float LoadTimeout = 60f;

        [UnityTearDown]
        public IEnumerator CloseTheMenu()
        {
            // Both outlive their scene, and would stay around during the next tests.
            foreach (MainMenu menu in Object.FindObjectsByType<MainMenu>())
            {
                Object.Destroy(menu.gameObject);
            }

            foreach (Bootstrapper bootstrapper in Object.FindObjectsByType<Bootstrapper>())
            {
                Object.Destroy(bootstrapper.gameObject);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator Game_WaitsInTheMainMenu()
        {
            yield return SceneManager.LoadSceneAsync("Bootstrap", LoadSceneMode.Single);
            for (int i = 0; i < 10; i++)
            {
                yield return null;
            }

            Assert.That(Object.FindAnyObjectByType<Bootstrapper>(), Is.Not.Null, "The Bootstrap scene has no Bootstrapper.");
            Assert.That(Menu.Current, Is.EqualTo(MainMenu.Page.Home));
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Bootstrap"));
        }

        [UnityTest]
        public IEnumerator FreeRoam_OpensThePlayableCity_AndLeadsBackToTheMenu()
        {
            yield return SceneManager.LoadSceneAsync("Bootstrap", LoadSceneMode.Single);
            for (int visit = 0; visit < 2; visit++)
            {
                Bootstrapper bootstrapper = Object.FindAnyObjectByType<Bootstrapper>();
                Menu.FreeRoam();
                yield return Until(() => !Menu, "The menu never went away.");

                Assert.That(bootstrapper.IsReady, Is.True);
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Borgo"));
                Assert.That(Object.FindAnyObjectByType<PrototypeSession>().Player, Is.Not.Null, "Nobody can play.");
                Assert.That(Camera.main, Is.Not.Null, "The city has no main camera.");

                Object.FindAnyObjectByType<OnlineMode>().Leave(MainMenu.Page.Home);
                yield return Until(() => Menu, "The menu never came back.");
                Assert.That(Menu.Current, Is.EqualTo(MainMenu.Page.Home));
            }
        }

        [UnityTest]
        public IEnumerator Multiplayer_ReturnsToTheFormWithTheReason_WhenItCannotConnect()
        {
            yield return SceneManager.LoadSceneAsync("Bootstrap", LoadSceneMode.Single);
            MainMenu first = Menu;

            // This port cannot exist, so the answer does not depend on the network.
            first.Join("127.0.0.1:99999", "secret");
            Assert.That(first.Current, Is.EqualTo(MainMenu.Page.Loading));
            yield return Until(() => !first && Menu, "The player is stuck behind the menu.");

            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Bootstrap"));
            Assert.That(Menu.Current, Is.EqualTo(MainMenu.Page.Multiplayer));
            Assert.That(Menu.Message, Does.Contain("127.0.0.1:99999"));
        }

        private static MainMenu Menu => Object.FindAnyObjectByType<MainMenu>();

        private static IEnumerator Until(Func<bool> done, string otherwise)
        {
            float deadline = Time.realtimeSinceStartup + LoadTimeout;
            while (!done())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), otherwise);
                yield return null;
            }
        }
    }
}
