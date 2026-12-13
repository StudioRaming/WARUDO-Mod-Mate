using System;
using System.Collections.Generic;

namespace StudioRaming.WarudoBatchBuilder
{
    // The size-change rule of the History tab, kept free of Unity so tools/changed-check can run it offline.
    public static class WbbSizeRule
    {
        // records: the history, newest first (the order WbbDatabase keeps). The result has one entry per record:
        // the size change against the previous successful record of the same output file path, or, when no earlier record
        // used that path, of the same prefab guid and export type. Null when the record is not a success with a known size
        // or has nothing earlier to compare with.
        public static long?[] Deltas(IList<WbbRecord> records)
        {
            int count = records == null ? 0 : records.Count;
            var result = new long?[count];
            var lastByPath = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            var lastByPrefab = new Dictionary<string, long>(StringComparer.Ordinal);
            // Oldest first, so each record sees only what was built before it.
            for (int i = count - 1; i >= 0; i--)
            {
                WbbRecord r = records[i];
                if (r == null || r.status != (int)WbbBuildStatus.Success || r.outputSizeBytes <= 0L)
                    continue;
                string pathKey = PathKey(r.outputFilePath);
                string prefabKey = string.IsNullOrEmpty(r.prefabGuid) ? "" : r.prefabGuid + "|" + r.exportType;
                long previous;
                if (pathKey.Length > 0 && lastByPath.TryGetValue(pathKey, out previous))
                    result[i] = r.outputSizeBytes - previous;
                else if (prefabKey.Length > 0 && lastByPrefab.TryGetValue(prefabKey, out previous))
                    result[i] = r.outputSizeBytes - previous;
                if (pathKey.Length > 0)
                    lastByPath[pathKey] = r.outputSizeBytes;
                if (prefabKey.Length > 0)
                    lastByPrefab[prefabKey] = r.outputSizeBytes;
            }

            return result;
        }

        private static string PathKey(string path)
        {
            return string.IsNullOrEmpty(path) ? "" : path.Replace('\\', '/').Trim();
        }

        // "+12.4 MB", "-512 B", "plus-minus 0 B". Uses the product's size format so the number reads like the size next to it.
        public static string FormatDelta(long deltaBytes)
        {
            if (deltaBytes == 0L)
                return "±0 B";
            long abs = deltaBytes < 0L ? -deltaBytes : deltaBytes;
            return (deltaBytes < 0L ? "-" : "+") + WbbUtil.FormatSize(abs);
        }
    }
}
