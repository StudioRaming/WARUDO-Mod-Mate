using System;
using System.Collections.Generic;

namespace StudioRaming.WarudoBatchBuilder
{
    // Which history record a .warudo file on disk belongs to. Pure (no Unity types, no database access) so the
    // offline check in tools/library-match-check runs the same rule the Mod list uses.
    //
    // The index is built once per scan: every record's output path is normalized once, so a rescan costs
    // records + files lookups instead of records x files normalizations.
    public sealed class WbbRecordMatch
    {
        private readonly Dictionary<string, WbbRecord> pathSuccess = new Dictionary<string, WbbRecord>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, WbbRecord> pathAny = new Dictionary<string, WbbRecord>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, WbbRecord> nameSuccess = new Dictionary<string, WbbRecord>(StringComparer.OrdinalIgnoreCase);

        public WbbRecordMatch(IList<WbbRecord> records)
        {
            if (records == null)
                return;
            for (int i = 0; i < records.Count; i++)
            {
                WbbRecord record = records[i];
                if (record == null)
                    continue;
                bool success = record.status == (int)WbbBuildStatus.Success;
                string path = PathKey(record.outputFilePath);
                if (path.Length > 0)
                {
                    KeepNewest(pathAny, path, record);
                    if (success)
                        KeepNewest(pathSuccess, path, record);
                }

                if (success)
                    KeepNewest(nameSuccess, NameKey(record.modName, record.exportType), record);
            }
        }

        // Order: (1) a record that wrote exactly this file, newest Success first and then the newest of any status;
        // (2) the same mod name and export type, newest Success only (a Failed record never wrote this file, so its
        // author, version and rebuild source must not be shown for it); (3) none, the file is untracked.
        public WbbRecord Find(string filePath, string fileName, int exportType)
        {
            string key = PathKey(filePath);
            if (key.Length > 0)
            {
                WbbRecord found;
                if (pathSuccess.TryGetValue(key, out found))
                    return found;
                if (pathAny.TryGetValue(key, out found))
                    return found;
            }

            if (string.IsNullOrEmpty(fileName))
                return null;
            WbbRecord byName;
            return nameSuccess.TryGetValue(NameKey(fileName, exportType), out byName) ? byName : null;
        }

        private static string NameKey(string name, int exportType)
        {
            return exportType + "|" + (name ?? "");
        }

        private static void KeepNewest(Dictionary<string, WbbRecord> map, string key, WbbRecord record)
        {
            WbbRecord current;
            if (!map.TryGetValue(key, out current) || IsNewer(record, current))
                map[key] = record;
        }

        // Output paths are stored as given to the build: absolute, or project relative ("Assets/...").
        private static string PathKey(string path)
        {
            if (string.IsNullOrEmpty(path))
                return "";
            return WbbUtil.NormalizePath(WbbUtil.ToAbsolutePath(path));
        }

        // Does not rely on the list order: startedIso is a sortable ISO string, the id breaks ties like the database does.
        private static bool IsNewer(WbbRecord candidate, WbbRecord current)
        {
            int cmp = string.CompareOrdinal(candidate.startedIso ?? "", current.startedIso ?? "");
            if (cmp != 0)
                return cmp > 0;
            return string.CompareOrdinal(candidate.id ?? "", current.id ?? "") > 0;
        }
    }
}
