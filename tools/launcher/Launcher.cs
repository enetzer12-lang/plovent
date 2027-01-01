// The single file players download. It carries the packaged game inside itself, unpacks it once
// per version, replaces itself when GitHub has a newer release, and starts the game.
//
// tools/devlib/launcher.py compiles this with the C# 5 compiler that is part of Windows, and
// generates the Build class. How it works: docs/guides/packaging.md.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class Program
{
    /// <summary>The same argument the game uses: start, report, quit. It needs no window and no update.</summary>
    private const string SmokeTest = "-smokeTest";

    /// <summary>Set on the start that follows an update, so a faulty release can never cause a loop.</summary>
    private const string AfterUpdate = "-afterUpdate";

    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    [STAThread]
    private static int Main(string[] args)
    {
        bool smokeTest = args.Contains(SmokeTest);
        bool checkForUpdate = !smokeTest && !args.Contains(AfterUpdate);
        args = args.Where(arg => arg != AfterUpdate).ToArray();

        if (smokeTest)
        {
            return new Launcher(null).Run(args, false, true);
        }

        SetProcessDPIAware();
        Application.EnableVisualStyles();
        using (var window = new ProgressWindow())
        {
            int code = 1;
            var launcher = new Launcher(window);
            window.Skipped += launcher.SkipUpdate;
            window.Shown += delegate
            {
                var work = new Thread(delegate()
                {
                    code = launcher.Run(args, checkForUpdate, false);
                    window.Finish();
                });
                work.IsBackground = true;
                work.Start();
            };
            Application.Run(window);
            return code;
        }
    }
}

internal sealed class Launcher
{
    private const int CheckTimeout = 5000;
    private const int StallTimeout = 15000;

    private readonly ProgressWindow window;
    private readonly string self = Assembly.GetExecutingAssembly().Location;
    private readonly string home;
    private readonly string versions;
    private readonly string downloads;
    private readonly ManualResetEvent skipped = new ManualResetEvent(false);
    private volatile HttpWebRequest request;

    public Launcher(ProgressWindow window)
    {
        this.window = window;

        // The tests and the build use their own folder, so they never touch an installed game.
        string chosen = Environment.GetEnvironmentVariable("GAME_LAUNCHER_HOME");
        home = string.IsNullOrEmpty(chosen)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Build.Name)
            : chosen;
        versions = Path.Combine(home, "versions");
        downloads = Path.Combine(home, "downloads");
    }

    /// <summary>Called by the "Play now" button.</summary>
    public void SkipUpdate()
    {
        skipped.Set();
        HttpWebRequest running = request;
        if (running != null)
        {
            running.Abort();
        }
    }

    public int Run(string[] args, bool checkForUpdate, bool waitForGame)
    {
        try
        {
            Directory.CreateDirectory(versions);
            Process game;
            using (var single = new Mutex(false, @"Local\" + Build.Name + "-launcher"))
            {
                try
                {
                    single.WaitOne(60000);
                }
                catch (AbandonedMutexException)
                {
                    // The previous launcher was closed half-way. Everything below copes with that.
                }

                try
                {
                    Log("Started " + Build.Version + " from " + self);
                    RemoveUpdateLeftovers();
                    if (checkForUpdate && Update(args))
                    {
                        return 0;
                    }

                    string folder = Install();
                    Report("Starting...", -1, false);
                    game = Start(Path.Combine(folder, Build.Name + ".exe"), args);
                    RemoveOldVersions(folder);
                }
                finally
                {
                    try
                    {
                        single.ReleaseMutex();
                    }
                    catch (ApplicationException)
                    {
                        // Waiting timed out, so there is nothing to release.
                    }
                }
            }

            if (waitForGame)
            {
                game.WaitForExit();
                return game.ExitCode;
            }

            WaitForWindow(game);
            return 0;
        }
        catch (Exception exception)
        {
            Log(exception.ToString());
            if (window != null)
            {
                window.ShowError(Build.Name + " could not start:\n\n" + exception.Message + "\n\nDetails: " + LogPath);
            }

            return 1;
        }
    }

    // --- Installing -------------------------------------------------------------------------

    /// <summary>Unpacks the game unless this exact build is already there. Returns its folder.</summary>
    private string Install()
    {
        string folder = Path.Combine(versions, Build.Version + "-" + Build.PayloadId);
        using (Stream payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload"))
        using (var archive = new ZipArchive(payload, ZipArchiveMode.Read))
        {
            if (IsComplete(archive, folder))
            {
                return folder;
            }

            // Unpack next to the final folder, so a half-finished copy never looks like a game.
            string unpacking = Path.Combine(versions, ".new-" + Guid.NewGuid().ToString("N"));
            long total = Math.Max(1, archive.Entries.Sum(entry => entry.Length));
            long done = 0;
            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                Report("Unpacking " + Build.Version + "...", (int)(done * 100 / total), false);
                string path = Path.Combine(unpacking, entry.FullName);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                entry.ExtractToFile(path);
                done += entry.Length;
            }

            if (Directory.Exists(folder))
            {
                Log("Files are missing or changed, so the game is unpacked again.");
                Retry(() => Directory.Move(folder, Path.Combine(versions, ".old-" + Guid.NewGuid().ToString("N"))));
            }

            Retry(() => Directory.Move(unpacking, folder));
            return folder;
        }
    }

    private static bool IsComplete(ZipArchive archive, string folder)
    {
        return Directory.Exists(folder) && archive.Entries.All(entry =>
        {
            var file = new FileInfo(Path.Combine(folder, entry.FullName));
            return file.Exists && file.Length == entry.Length;
        });
    }

    private void RemoveOldVersions(string current)
    {
        foreach (string folder in Directory.GetDirectories(versions))
        {
            if (string.Equals(folder, current, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Try("remove " + folder, () =>
            {
                // Renaming fails while that version is running, and then nothing is deleted from under it.
                string doomed = Path.Combine(versions, ".old-" + Guid.NewGuid().ToString("N"));
                Directory.Move(folder, doomed);
                Directory.Delete(doomed, true);
            });
        }
    }

    // --- Updating ---------------------------------------------------------------------------

    /// <summary>Hands over to a newer release. Any problem means: play the version we have.</summary>
    private bool Update(string[] args)
    {
        try
        {
            Report("Checking for updates...", -1, true);
            Release release = FindNewerRelease();
            if (release == null)
            {
                return false;
            }

            string file = Download(release);
            return !skipped.WaitOne(0) && HandOver(file, args);
        }
        catch (Exception exception)
        {
            Log("No update: " + exception.Message);
            return false;
        }
    }

    private Release FindNewerRelease()
    {
        // Looking up a host name can block for a long time without a connection, so never wait for it.
        Task<string> check = Task.Run(() => ReadText(Build.Releases + "/latest/download/update.txt"));
        check.ContinueWith(task => task.Exception, TaskContinuationOptions.OnlyOnFaulted);
        int finished = WaitHandle.WaitAny(new[] { skipped, ((IAsyncResult)check).AsyncWaitHandle }, CheckTimeout);
        if (finished != 1)
        {
            Log(finished == 0 ? "Update check skipped." : "Update check timed out.");
            return null;
        }

        var release = new Release(check.GetAwaiter().GetResult());
        Log("Newest release: " + release.Version);
        return release.Version > new Version(Build.Version.Split('-')[0]) ? release : null;
    }

    private string Download(Release release)
    {
        Directory.CreateDirectory(downloads);
        string file = Path.Combine(downloads, Build.Name + "-" + release.Version + ".exe");
        if (File.Exists(file) && Hash(file) == release.Sha256)
        {
            return file;
        }

        string partial = file + ".part";
        using (WebResponse response = Open(Build.Releases + "/download/v" + release.Version + "/" + Build.Name + ".exe"))
        using (Stream source = response.GetResponseStream())
        using (FileStream target = File.Create(partial))
        {
            var buffer = new byte[1 << 16];
            int count;
            while ((count = source.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (skipped.WaitOne(0) || target.Length + count > release.Bytes)
                {
                    throw new IOException("the download was skipped or is larger than announced");
                }

                target.Write(buffer, 0, count);
                Report("Downloading version " + release.Version + "...", (int)(target.Length * 100 / release.Bytes), true);
            }
        }

        if (Hash(partial) != release.Sha256)
        {
            File.Delete(partial);
            throw new IOException("the download is damaged");
        }

        File.Delete(file);
        File.Move(partial, file);
        return file;
    }

    /// <summary>
    /// Puts the new file in place of this one and starts it. Windows allows renaming a running
    /// program. Where this file cannot be replaced, the new one runs from the download folder.
    /// </summary>
    private bool HandOver(string file, string[] args)
    {
        Report("Installing the update...", -1, false);
        string backup = self + ".old";
        bool replaced = false;
        if (window != null)
        {
            window.CanClose = false;
        }

        try
        {
            replaced = Try("replace " + self, () =>
            {
                File.Delete(backup);
                File.Move(self, backup);
                try
                {
                    File.Copy(file, self);
                }
                catch
                {
                    Restore(backup);
                    throw;
                }
            });
            Start(replaced ? self : file, args.Concat(new[] { "-afterUpdate" }));
            Log("Handed over to " + (replaced ? self : file));
            return true;
        }
        catch
        {
            if (replaced)
            {
                Restore(backup);
            }

            throw;
        }
        finally
        {
            if (window != null)
            {
                window.CanClose = true;
            }
        }
    }

    private void Restore(string backup)
    {
        File.Delete(self);
        File.Move(backup, self);
    }

    private void RemoveUpdateLeftovers()
    {
        string backup = self + ".old";
        if (File.Exists(backup))
        {
            // The launcher that started this one may still be closing.
            Try("remove " + backup, () => Retry(() => File.Delete(backup)));
        }

        if (!Directory.Exists(downloads))
        {
            return;
        }

        foreach (string file in Directory.GetFiles(downloads))
        {
            // Keep a complete download: where this file cannot be replaced, it is used again next time.
            Match match = Regex.Match(Path.GetFileName(file), @"-(\d+\.\d+\.\d+)\.exe$");
            bool newer = match.Success && new Version(match.Groups[1].Value) > new Version(Build.Version.Split('-')[0]);
            if (!newer && !string.Equals(file, self, StringComparison.OrdinalIgnoreCase))
            {
                Try("remove " + file, () => File.Delete(file));
            }
        }
    }

    private WebResponse Open(string url)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var opened = (HttpWebRequest)WebRequest.Create(url);
        opened.UserAgent = "game-launcher";
        opened.Timeout = StallTimeout;
        opened.ReadWriteTimeout = StallTimeout;
        request = opened;
        WebResponse response = opened.GetResponse();
        if (response.ResponseUri.Scheme != new Uri(url).Scheme)
        {
            response.Dispose();
            throw new WebException("redirected to an insecure address");
        }

        return response;
    }

    private string ReadText(string url)
    {
        using (WebResponse response = Open(url))
        using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
        {
            return reader.ReadToEnd();
        }
    }

    // --- Helpers ----------------------------------------------------------------------------

    private static Process Start(string file, IEnumerable<string> args)
    {
        return Process.Start(new ProcessStartInfo
        {
            FileName = file,
            Arguments = string.Join(" ", args.Select(Quote)),
            WorkingDirectory = Path.GetDirectoryName(file),
            UseShellExecute = false,
        });
    }

    /// <summary>Quotes one argument by the rules Windows programs use to split their command line.</summary>
    private static string Quote(string arg)
    {
        string escaped = Regex.Replace(arg, "(\\\\*)\"", "$1$1\\\"");
        return "\"" + Regex.Replace(escaped, @"(\\+)$", "$1$1") + "\"";
    }

    /// <summary>Keeps the progress window up until the game shows its own.</summary>
    private static void WaitForWindow(Process game)
    {
        try
        {
            game.WaitForInputIdle(15000);
        }
        catch (InvalidOperationException)
        {
            // It has already closed, or it has no window.
        }
    }

    private static string Hash(string file)
    {
        using (var algorithm = SHA256.Create())
        using (FileStream stream = File.OpenRead(file))
        {
            return BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }

    /// <summary>Virus scanners hold new files open for a moment, so a first failure means little.</summary>
    private static void Retry(Action action)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception exception)
            {
                if (attempt == 20 || !(exception is IOException || exception is UnauthorizedAccessException))
                {
                    throw;
                }

                Thread.Sleep(150);
            }
        }
    }

    private bool Try(string what, Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception exception)
        {
            Log("Could not " + what + ": " + exception.Message);
            return false;
        }
    }

    private void Report(string text, int percent, bool canSkip)
    {
        if (window != null)
        {
            window.Report(text, percent, canSkip);
        }
    }

    private string LogPath
    {
        get { return Path.Combine(home, "launcher.log"); }
    }

    private void Log(string text)
    {
        try
        {
            if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 1 << 18)
            {
                File.Delete(LogPath);
            }

            File.AppendAllText(LogPath, DateTime.Now.ToString("s") + "  " + text + Environment.NewLine);
        }
        catch (Exception)
        {
            // A log that cannot be written must not stop anyone from playing.
        }
    }
}

/// <summary>What update.txt says about the newest release, as key=value lines.</summary>
internal sealed class Release
{
    public readonly Version Version;
    public readonly string Sha256;
    public readonly long Bytes;

    public Release(string text)
    {
        Version = new Version(Read(text, "version", @"\d+\.\d+\.\d+"));
        Sha256 = Read(text, "sha256", "[0-9a-f]{64}");
        Bytes = long.Parse(Read(text, "bytes", @"[1-9]\d{0,11}"));
    }

    private static string Read(string text, string key, string pattern)
    {
        Match match = Regex.Match(text, "^" + key + "=(" + pattern + ")\r?$", RegexOptions.Multiline);
        if (!match.Success)
        {
            throw new FormatException("update.txt has no valid " + key);
        }

        return match.Groups[1].Value;
    }
}

internal sealed class ProgressWindow : Form
{
    private readonly Label label = new Label();
    private readonly ProgressBar bar = new ProgressBar();
    private readonly Button skip = new Button();

    public event Action Skipped;

    /// <summary>False for the moment in which this file is being replaced.</summary>
    public volatile bool CanClose = true;

    private bool finished;

    public ProgressWindow()
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = Build.Name;
        Font = SystemFonts.MessageBoxFont;
        ClientSize = new Size(400, 104);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        label.SetBounds(16, 14, 368, 20);
        bar.SetBounds(16, 38, 368, 16);
        bar.Style = ProgressBarStyle.Marquee;
        skip.SetBounds(284, 66, 100, 26);
        skip.Text = "Play now";
        skip.Visible = false;
        skip.Click += delegate
        {
            skip.Enabled = false;
            Skipped();
        };
        Controls.AddRange(new Control[] { label, bar, skip });
        ResumeLayout(true);
    }

    public void Report(string text, int percent, bool canSkip)
    {
        OnWindow(delegate
        {
            label.Text = text;
            bar.Style = percent < 0 ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous;
            bar.Value = Math.Max(0, Math.Min(100, percent));
            skip.Visible = canSkip;
        });
    }

    public void ShowError(string text)
    {
        OnWindow(() => MessageBox.Show(this, text, Build.Name, MessageBoxButtons.OK, MessageBoxIcon.Error));
    }

    public void Finish()
    {
        OnWindow(delegate
        {
            finished = true;
            Close();
        });
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        e.Cancel = !finished && !CanClose;
        base.OnFormClosing(e);
    }

    private void OnWindow(Action action)
    {
        try
        {
            Invoke(action);
        }
        catch (InvalidOperationException)
        {
            // The player closed the window, and the program is about to end.
        }
    }
}
