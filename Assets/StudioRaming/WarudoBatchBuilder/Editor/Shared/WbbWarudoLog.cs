using System;
using System.IO;
using System.Text;
using System.Threading;
using UnityEditor;

namespace StudioRaming.WarudoBatchBuilder
{
    // Reads WARUDO's own log (Player.log) to show whether WARUDO opened a built mod. This is evidence, not proof: the log
    // has no "loaded successfully" line for props and characters, only a reference check and an unload line.
    //
    // The log is held open by WARUDO while it runs and can be several MB, so Read never touches the disk: it returns the
    // last finished read and starts the next one on a worker thread (the same shape as WbbWarudoPipeline, because the Build
    // tab once froze on a folder check that ran on every redraw). Poll takes a finished read and says when to draw again.
    public static partial class WbbWarudoLog
    {
        private const double RecheckSeconds = 3.0;
        // Only the end of the log is read: the newest references are what a just-built mod needs.
        private const long MaxReadBytes = 4L * 1024L * 1024L;

        // One finished read. Never changed after it is made, so the worker can hand it to the main thread whole.
        public sealed class Snapshot
        {
            public readonly string path;
            public readonly bool exists;
            // False after a failed read; it is read again at the next check instead of being cached.
            public readonly bool readable;
            public readonly long length;
            public readonly DateTime writeTimeUtc;
            public readonly WbbWarudoParsed parsed;
            public readonly string warning;

            public Snapshot(string path, bool exists, bool readable, long length, DateTime writeTimeUtc, WbbWarudoParsed parsed, string warning)
            {
                this.path = path;
                this.exists = exists;
                this.readable = readable;
                this.length = length;
                this.writeTimeUtc = writeTimeUtc;
                this.parsed = parsed;
                this.warning = warning;
            }

            // True when a log was read; the rows show nothing otherwise (no WARUDO log on this PC, or not read yet).
            public bool HasLog
            {
                get { return exists && readable && parsed != null; }
            }

            public WbbWarudoModRef Find(string relativePath)
            {
                WbbWarudoModRef mod;
                if (parsed == null || !parsed.mods.TryGetValue(RelativeKey(relativePath), out mod))
                    return null;
                return mod;
            }
        }

        private static readonly Snapshot None = new Snapshot("", false, true, 0L, DateTime.MinValue, null, "");

        // Main thread only.
        private static Snapshot current = None;
        private static double lastStartTime = double.NegativeInfinity;
        private static string lastWarning = "";
        private static bool started;

        // The one thing the worker writes: its result, taken by the main thread.
        private static Snapshot finished;

        public static string LogPath
        {
            get
            {
                string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (string.IsNullOrEmpty(profile))
                    return "";
                return WbbUtil.NormalizePath(profile) + "/AppData/LocalLow/HakuyaLabs/Warudo/Player.log";
            }
        }

        public static Snapshot Read()
        {
            Take();
            double now = EditorApplication.timeSinceStartup;
            if (!started && now - lastStartTime >= RecheckSeconds)
            {
                lastStartTime = now;
                started = true;
                Snapshot last = current;
                ThreadPool.QueueUserWorkItem(_ => Run(last));
            }

            return current;
        }

        // Main thread. Takes a finished read; true when the rows have to be worked out again.
        public static bool Poll()
        {
            return Take();
        }

        public static bool Waiting
        {
            get { return started; }
        }

        private static void Run(Snapshot last)
        {
            Snapshot next;
            try
            {
                next = Resolve(last);
            }
            catch (Exception e)
            {
                next = new Snapshot(LogPath, true, false, 0L, DateTime.MinValue, null, "Could not read the WARUDO log: " + e.Message);
            }

            Interlocked.Exchange(ref finished, next);
        }

        private static bool Take()
        {
            Snapshot done = Interlocked.Exchange(ref finished, null);
            if (done == null)
                return false;
            started = false;
            bool changed = !ReferenceEquals(done, current);
            current = done;
            if (done.warning.Length > 0 && !string.Equals(done.warning, lastWarning, StringComparison.Ordinal))
                WbbUtil.LogWarning(done.warning);
            lastWarning = done.warning;
            return changed;
        }

        // Worker thread. Reads the disk and its argument only.
        private static Snapshot Resolve(Snapshot last)
        {
            string path = LogPath;
            if (path.Length == 0)
                return None;
            var info = new FileInfo(path);
            if (!info.Exists)
                return new Snapshot(path, false, true, 0L, DateTime.MinValue, null, "");
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 64 * 1024))
            {
                // The handle's length is current even while WARUDO writes; the directory entry can trail it.
                long length = file.Length;
                DateTime writeUtc = info.LastWriteTimeUtc;
                if (last.exists && last.readable && last.parsed != null && last.length == length && last.writeTimeUtc == writeUtc)
                    return last;
                long start = Math.Max(0L, length - MaxReadBytes);
                file.Seek(start, SeekOrigin.Begin);
                var buffer = new byte[length - start];
                int filled = 0;
                while (filled < buffer.Length)
                {
                    int got = file.Read(buffer, filled, buffer.Length - filled);
                    if (got <= 0)
                        break;
                    filled += got;
                }

                string text = Encoding.UTF8.GetString(buffer, 0, filled);
                if (start > 0L)
                {
                    // The cut can land inside a line: start at the next one.
                    int newline = text.IndexOf('\n');
                    text = newline < 0 ? "" : text.Substring(newline + 1);
                }

                WbbWarudoParsed parsed = Parse(text);
                // While WARUDO runs, its log's last write time can trail what was written; the length of the open handle
                // then differs from the directory entry's, and the newest line is from now.
                DateTime anchor = info.Length != length ? DateTime.Now : info.LastWriteTime;
                if (parsed.hasStamp)
                    parsed.firstStampAt = ResolveTime(anchor, parsed, new WbbWarudoModRef { timeOfDay = parsed.firstStamp, dayOffset = 0 });
                foreach (WbbWarudoModRef mod in parsed.mods.Values)
                {
                    if (mod.hasTime && parsed.hasStamp)
                        mod.at = ResolveTime(anchor, parsed, mod);
                }

                return new Snapshot(path, true, true, length, writeUtc, parsed, "");
            }
        }
    }
}
