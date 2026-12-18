using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace StudioRaming.WarudoBatchBuilder
{
    // What WARUDO's Player.log says about the builds it loaded. Pure data, no Unity types, so tools/warudo-log-check compiles it.
    //
    // WARUDO 0.15.3 writes no line that names a mod file when it loads one. It does write, for every prop or character it
    // adds, a "Found assets" block that lists the mod's asset paths, and Mod Mate builds from a temporary folder whose
    // name ("_WBB_Temp_do_not_edit_<stamp>") is also stored inside the built .warudo (WbbBuildStamp). That folder name
    // is the only thing the log and the file have in common, so it is what identifies "this build".
    public sealed class WbbWarudoParsed
    {
        // Build stamps (the temp folder names) that appear in an asset path line of the log.
        public readonly HashSet<string> builds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Hot reload only: path under WARUDO's data folder (e.g. "Props/Hat_Red.warudo") to the stamps WARUDO read when it
        // reloaded that very file. This is the one place the log ties a file name to a build.
        public readonly Dictionary<string, HashSet<string>> fileBuilds = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
    }

    public enum WbbWarudoOpenState
    {
        // The log does not say whether WARUDO opened this build. Not a claim that it did not.
        NoEvidence = 0,
        // The log shows WARUDO reading this build.
        Opened = 1,
        // The log shows WARUDO reading the build run that made this file, but several listed files came from that run
        // and the log does not say which of them WARUDO opened.
        SameRun = 2,
    }

    public static partial class WbbWarudoLog
    {
        // filesWithStamp: how many of the listed files carry the same build stamp as this one (at least 1: itself).
        // A batch build puts every output into one temp folder, so the stamp names the run, not always one file.
        public static WbbWarudoOpenState Judge(WbbWarudoParsed parsed, string relativePath, string buildStamp, int filesWithStamp)
        {
            if (parsed == null || string.IsNullOrEmpty(buildStamp) || !parsed.builds.Contains(buildStamp))
                return WbbWarudoOpenState.NoEvidence;
            HashSet<string> tied;
            if (parsed.fileBuilds.TryGetValue(RelativeKey(relativePath), out tied) && tied.Contains(buildStamp))
                return WbbWarudoOpenState.Opened;
            return filesWithStamp <= 1 ? WbbWarudoOpenState.Opened : WbbWarudoOpenState.SameRun;
        }

        private const string ReferenceMarker = "Checking references to ";
        private const string ReloadMarker = "Reloading asset";
        // How many log lines a hot-reload reference line may be away from the asset path lines it produced (28 measured).
        private const int ReloadWindowLines = 100;
        // "\tAssets/_WBB_Temp_do_not_edit_20261219-060114_1662/Build/Prop.prefab"; Quick Build uses "..._QB_<time>_<n>".
        private static readonly Regex BuildAssetLine = new Regex(@"Assets/(" + WbbBuildStamp.Prefix + @"[^/\\\s]+)[/\\]", RegexOptions.Compiled);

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
            string pending = "";
            bool reloading = false;
            int sincePending = 0;
            using (var reader = new StringReader(text))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (pending.Length > 0 && ++sincePending > ReloadWindowLines)
                        pending = "";
                    int at = line.IndexOf(ReferenceMarker, StringComparison.Ordinal);
                    if (at >= 0)
                    {
                        pending = ReferencePath(line.Substring(at + ReferenceMarker.Length));
                        reloading = false;
                        sincePending = 0;
                        continue;
                    }

                    if (pending.Length > 0 && line.IndexOf(ReloadMarker, StringComparison.Ordinal) >= 0)
                    {
                        reloading = true;
                        continue;
                    }

                    if (line.IndexOf("_WBB_Temp_", StringComparison.Ordinal) < 0)
                        continue;
                    Match m = BuildAssetLine.Match(line);
                    if (!m.Success)
                        continue;
                    string stamp = m.Groups[1].Value;
                    parsed.builds.Add(stamp);
                    // The asset lines that follow a reload of one file belong to that file; the first one ends the tie.
                    if (pending.Length > 0 && reloading)
                    {
                        HashSet<string> set;
                        if (!parsed.fileBuilds.TryGetValue(pending, out set))
                        {
                            set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            parsed.fileBuilds[pending] = set;
                        }

                        set.Add(stamp);
                        pending = "";
                    }
                }
            }

            return parsed;
        }

        // "prop://data/Props/Hat_Red.warudo" to "Props/Hat_Red.warudo"; empty when it is not that shape.
        private static string ReferencePath(string reference)
        {
            reference = reference.Trim();
            int sep = reference.IndexOf("://", StringComparison.Ordinal);
            if (sep <= 0)
                return "";
            string rest = Unescape(reference.Substring(sep + 3));
            if (rest.StartsWith("data/", StringComparison.OrdinalIgnoreCase))
                rest = rest.Substring(5);
            return RelativeKey(rest);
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
    }
}
