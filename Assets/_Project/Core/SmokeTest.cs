namespace Game.Core
{
    /// <summary>
    /// The contract between a packaged build and <c>tools/dev.py build</c>, which launches the
    /// build, waits for the marker in its log, and expects a clean exit.
    /// </summary>
    public static class SmokeTest
    {
        /// <summary>Command-line argument that makes the game quit once its first scene is ready.</summary>
        public const string Argument = "-smokeTest";

        /// <summary>Logged when the first scene is ready. tools/devlib/build.py looks for this text.</summary>
        public const string ReadyMarker = "[SmokeTest] first scene ready";
    }
}
