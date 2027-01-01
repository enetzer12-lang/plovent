using System;
using System.IO;
using System.Linq;
using Game.Networking;
using UnityEngine;

namespace Game.Modes
{
    /// <summary>
    /// Connects the dedicated server to its updater, tools/server/update.py, through two small files: this
    /// writes the version and the number of players, and reads when the server will restart.
    /// </summary>
    public sealed class ServerStatus : MonoBehaviour
    {
        private const float Interval = 2f;
        private const float AnnounceInterval = 10f;

        private NetworkSession network;
        private string version;
        private string statusFile;
        private string noticeFile;
        private string written;
        private float announceAt;

        /// <param name="folder">Where to write server.txt, or null for not at all.</param>
        /// <param name="notice">The file in which the updater announces a restart, or null.</param>
        public void Begin(NetworkSession session, string gameVersion, string folder, string notice)
        {
            network = session;
            version = gameVersion;
            statusFile = folder == null ? null : Path.Combine(folder, "server.txt");
            noticeFile = notice;
            InvokeRepeating(nameof(Refresh), 0f, Interval);
        }

        private void Refresh()
        {
            try
            {
                Write();
                Announce();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // The game matters more than the updater, so keep serving and try again.
                Debug.LogWarning($"[Server] updater files: {exception.Message}");
            }
        }

        private void Write()
        {
            string text = $"version={version}\nplayers={network.PlayerCount}\n";
            if (statusFile == null || (text == written && File.Exists(statusFile)))
            {
                return;
            }

            File.WriteAllText(statusFile, text);
            written = text;
        }

        private void Announce()
        {
            if (noticeFile == null || Time.unscaledTime < announceAt || network.PlayerCount == 0 || !File.Exists(noticeFile))
            {
                return;
            }

            string line = File.ReadLines(noticeFile).FirstOrDefault(text => text.StartsWith("restart_at=", StringComparison.Ordinal));
            if (line != null && long.TryParse(line.Substring("restart_at=".Length), out long at))
            {
                network.AnnounceRestart((int)Math.Clamp(at - DateTimeOffset.UtcNow.ToUnixTimeSeconds(), 0, 3600));
                announceAt = Time.unscaledTime + AnnounceInterval;
            }
        }
    }
}
