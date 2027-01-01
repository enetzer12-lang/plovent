using System;
using Game.Core;
using UnityEngine;

namespace Game.Presentation
{
    /// <summary>
    /// Entry point of the Bootstrap scene. It only reports that the first scene is running;
    /// gameplay does not belong here.
    /// </summary>
    public sealed class Bootstrapper : MonoBehaviour
    {
        public bool IsReady { get; private set; }

        private void Start()
        {
            IsReady = true;
            Debug.Log($"{SmokeTest.ReadyMarker}: {gameObject.scene.name}, version {Application.version}");

            if (Array.IndexOf(Environment.GetCommandLineArgs(), SmokeTest.Argument) >= 0)
            {
                Application.Quit(0);
            }
        }
    }
}
