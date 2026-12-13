using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace StudioRaming.WarudoBatchBuilder
{
    // What WARUDO's Player.log says about one mod file. Pure data, no Unity types, so tools/warudo-log-check compiles it.
    public sealed class WbbWarudoModRef
    {
        public string scheme = "";
        // Path under WARUDO's data folder with forward slashes, e.g. "Props/Hat_Red.warudo".
        public string path = "";
        // "Checking references to" lines for this mod.
        public int references;
        // Whether any time-stamped line came before the last reference line of this mod (unload lines do not count).
        public bool hasTime;
        // Time of day of the nearest time-stamped line before that last reference, and how many midnights the log had passed
        // by then (the first time-stamped line is day 0).
        public TimeSpan timeOfDay;
        public int dayOffset;
        // Lines that look like an exception, between the last reference and the next mod line or the end of the log.
        public int errors;
        // Filled by the reader from the log file's own time, never by the parser.
        public DateTime? at;
    }

    public sealed class WbbWarudoParsed
    {
        public readonly Dictionary<string, WbbWarudoModRef> mods = new Dictionary<string, WbbWarudoModRef>(StringComparer.OrdinalIgnoreCase);
        public bool hasStamp;
        public TimeSpan firstStamp;
        public TimeSpan lastStamp;
        public int lastStampDay;
        // Filled by the reader: when the first time-stamped line was written. A mod line before it has no time of its own.
        public DateTime? firstStampAt;
    }

    public enum WbbWarudoOpenState
    {
        // No evidence either way: show nothing.
        Unknown = 0,
        NotOpened = 1,
        Opened = 2,
    }

    public static partial class WbbWarudoLog
    {
        // Whether the log shows WARUDO opening a file that was last written at fileLastWrite. mod is the log entry for the
        // file (null when the log never names it). Only reference lines count; an unload-only entry proves nothing.
        public static WbbWarudoOpenState Judge(WbbWarudoParsed parsed, WbbWarudoModRef mod, DateTime fileLastWrite)
        {
            if (mod == null)
                return WbbWarudoOpenState.NotOpened;
            if (mod.references <= 0)
                return WbbWarudoOpenState.Unknown;
            if (mod.at.HasValue)
                return mod.at.Value < fileLastWrite ? WbbWarudoOpenState.NotOpened : WbbWarudoOpenState.Opened;
            // The reference came before the log's first time-stamped line. It still predates a file written after that line.
            if (parsed != null && parsed.firstStampAt.HasValue && parsed.firstStampAt.Value < fileLastWrite)
                return WbbWarudoOpenState.NotOpened;
            return WbbWarudoOpenState.Unknown;
        }

        // The time of day goes back by more than this only when midnight passed; web server lines from two threads can be a
        // few milliseconds out of order and must not count as a new day.
        private static readonly TimeSpan RolloverGap = TimeSpan.FromHours(12);
        private const string ReferenceMarker = "Checking references to ";
        private const string UnloadMarker = "Unloaded ModHost<";
        private const string FileUrl = "file:///";
        private const string StreamingAssetsFolder = "/StreamingAssets/";
        // " 07:52:37.553 INF >> ..." is the only line shape that carries a time.
        private static readonly Regex StampLine = new Regex(@"^\s*(\d{2}):(\d{2}):(\d{2})\.(\d{3})\s+[A-Z]{3,5}\s*>>", RegexOptions.Compiled);
        // "NullReferenceException: ..." or "System.InvalidOperationException: ..." at the start of the line.
        private static readonly Regex ExceptionLine = new Regex(@"^\s*[A-Za-z_][\w.]*Exception:(\s|$)", RegexOptions.Compiled);

        public static string RelativeKey(string path)
        {
            return string.IsNullOrEmpty(path) ? "" : path.Replace('\\', '/').Trim('/');
        }

        // One pass over the log text, line by line.
        public static WbbWarudoParsed Parse(string text)
        {
            var parsed = new WbbWarudoParsed();
            if (string.IsNullOrEmpty(text))
                return parsed;
            WbbWarudoModRef current = null;
            bool hasStamp = false;
            TimeSpan first = TimeSpan.Zero;
            TimeSpan stamp = TimeSpan.Zero;
            int day = 0;
            using (var reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    TimeSpan tod;
                    if (TryStamp(line, out tod))
                    {
                        if (hasStamp && stamp - tod > RolloverGap)
                            day++;
                        if (!hasStamp)
                            first = tod;
                        stamp = tod;
                        hasStamp = true;
                    }

                    string scheme;
                    string path;
                    bool unload;
                    if (TryModLine(line, out scheme, out path, out unload))
                    {
                        WbbWarudoModRef mod;
                        string key = RelativeKey(path);
                        if (!parsed.mods.TryGetValue(key, out mod))
                        {
                            mod = new WbbWarudoModRef { scheme = scheme, path = key };
                            parsed.mods[key] = mod;
                        }

                        if (unload)
                        {
                            // An unload ends the window: errors after it belong to nothing known.
                            current = null;
                        }
                        else
                        {
                            // Only a reference sets the time: an unload says nothing about a build made after the load.
                            mod.hasTime = hasStamp;
                            mod.timeOfDay = stamp;
                            mod.dayOffset = day;
                            mod.references++;
                            mod.errors = 0;
                            current = mod;
                        }

                        continue;
                    }

                    if (current != null && ExceptionLine.IsMatch(line))
                        current.errors++;
                }
            }

            parsed.hasStamp = hasStamp;
            parsed.firstStamp = first;
            parsed.lastStamp = stamp;
            parsed.lastStampDay = day;
            return parsed;
        }

        private static bool TryStamp(string line, out TimeSpan timeOfDay)
        {
            timeOfDay = TimeSpan.Zero;
            // A cheap guard first: most lines are not time-stamped.
            if (line.Length < 14 || line.IndexOf(">>", StringComparison.Ordinal) < 0)
                return false;
            Match m = StampLine.Match(line);
            if (!m.Success)
                return false;
            int h = int.Parse(m.Groups[1].Value);
            int mi = int.Parse(m.Groups[2].Value);
            int s = int.Parse(m.Groups[3].Value);
            int ms = int.Parse(m.Groups[4].Value);
            if (h > 23 || mi > 59 || s > 59)
                return false;
            timeOfDay = new TimeSpan(0, h, mi, s, ms);
            return true;
        }

        private static bool TryModLine(string line, out string scheme, out string path, out bool unload)
        {
            scheme = "";
            path = "";
            unload = false;
            int at = line.IndexOf(ReferenceMarker, StringComparison.Ordinal);
            if (at >= 0)
            {
                string reference = line.Substring(at + ReferenceMarker.Length).Trim();
                int sep = reference.IndexOf("://", StringComparison.Ordinal);
                if (sep <= 0)
                    return false;
                scheme = reference.Substring(0, sep).ToLowerInvariant();
                string rest = Unescape(reference.Substring(sep + 3));
                if (rest.StartsWith("data/", StringComparison.OrdinalIgnoreCase))
                    rest = rest.Substring(5);
                path = rest;
                return path.Length > 0;
            }

            at = line.IndexOf(UnloadMarker, StringComparison.Ordinal);
            if (at >= 0)
            {
                int url = line.IndexOf(FileUrl, at, StringComparison.OrdinalIgnoreCase);
                if (url < 0)
                    return false;
                string full = Unescape(line.Substring(url + FileUrl.Length).Trim()).Replace('\\', '/');
                int folder = full.IndexOf(StreamingAssetsFolder, StringComparison.OrdinalIgnoreCase);
                if (folder < 0)
                    return false;
                path = full.Substring(folder + StreamingAssetsFolder.Length);
                unload = true;
                return path.Length > 0;
            }

            return false;
        }

        // The log writes some paths URL-escaped (file:///...%20...) and some raw; a raw '%' that is not an escape stays.
        private static string Unescape(string value)
        {
            try
            {
                return Uri.UnescapeDataString(value);
            }
            catch (Exception)
            {
                return value;
            }
        }

        // Turns the time of day of a mod line into a date. The anchor is the log's newest time-stamped line, whose date is
        // the day of anchorTime (the log file's last write, or now while WARUDO still writes it) unless that would put it
        // after anchorTime, then the day before. Earlier lines are placed by counting the midnights between them and it.
        public static DateTime ResolveTime(DateTime anchorTime, WbbWarudoParsed parsed, WbbWarudoModRef mod)
        {
            DateTime anchor = anchorTime.Date + parsed.lastStamp;
            if (anchor > anchorTime.AddMinutes(AnchorSlackMinutes))
                anchor = anchor.AddDays(-1);
            return anchor.Date.AddDays(mod.dayOffset - parsed.lastStampDay) + mod.timeOfDay;
        }

        // The write time of a file WARUDO holds open can trail the last line a little.
        private const double AnchorSlackMinutes = 2d;
    }
}
