using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Gameplay;
using Game.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Autoplay
{
    /// <summary>
    /// Plays every route when a playtest build starts with <c>-autoplay &lt;folder&gt;</c>, writes a report
    /// there and quits. Without that argument it does nothing. Development and release builds do not
    /// contain this assembly.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class AutoplayRunner : MonoBehaviour
    {
        private const string FolderArgument = "-autoplay";
        private const string RouteArgument = "-autoplayRoute";

        private readonly AutoplayReport report = new();
        private AutoplayDriver driver;
        private string folder;
        private string onlyRoute;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            string folder = Argument(FolderArgument);
            if (folder == null)
            {
                return;
            }

            AutoplayRunner runner = new GameObject("Autoplay").AddComponent<AutoplayRunner>();
            runner.folder = folder;
            runner.onlyRoute = Argument(RouteArgument);
        }

        private IEnumerator Start()
        {
            Application.logMessageReceived += RecordError;
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;

            // One simulation step per frame, as fast as the machine allows: results do not depend on its speed.
            Time.captureDeltaTime = Time.fixedDeltaTime;
            yield return null;

            var session = FindAnyObjectByType<PrototypeSession>();
            if (session == null)
            {
                report.errors.Add("This scene has no PrototypeSession, so there is nobody to control.");
            }
            else
            {
                driver = new AutoplayDriver(session, report, folder);
                foreach ((string name, Func<AutoplayDriver, IEnumerator> play) in Routes())
                {
                    if (onlyRoute == null || onlyRoute == name)
                    {
                        yield return play(driver);
                    }
                }

                // Give the last screenshot time to be written.
                yield return driver.Wait(0.2f);
                driver.SaveSamples();
            }

            File.WriteAllText(Path.Combine(folder, "report.json"), JsonUtility.ToJson(report, prettyPrint: true));
            Application.Quit(0);
        }

        /// <summary>The creature routes need a scene with creatures, such as Borgo.</summary>
        private static IEnumerable<(string name, Func<AutoplayDriver, IEnumerator> play)> Routes()
        {
            var creatures = FindAnyObjectByType<CreatureSimulation>();
            return creatures == null ? GrappleRoutes.All() : GrappleRoutes.All().Concat(new CreatureRoutes(creatures).All());
        }

        private void Update()
        {
            driver?.Update();
        }

        private void LateUpdate()
        {
            // Leave the real mouse to whoever is using this computer.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void RecordError(string message, string stackTrace, LogType type)
        {
            if (type is LogType.Error or LogType.Exception or LogType.Assert)
            {
                report.errors.Add(message);
            }
        }

        private static string Argument(string name)
        {
            string[] arguments = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(arguments, name);
            return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
        }
    }
}
