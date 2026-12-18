using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace StudioRaming.WarudoBatchBuilder
{
    // Whether WARUDO's own log shows that WARUDO opened this build of a .warudo file (the build stamp inside the file is
    // in the log), or does not say. The log is read off the main thread by WbbWarudoLog; this part only turns its last
    // finished read into a small state per row.
    public partial class WbbLibrarySection
    {
        // The state pill only fits when the row is wide enough to keep a usable name column.
        private const float ColWarudo = 150f;
        private const float ColWarudoStep = 154f;
        private bool warudoTickSubscribed;

        private void SubscribeWarudoLog()
        {
            if (warudoTickSubscribed)
                return;
            warudoTickSubscribed = true;
            EditorApplication.update += TickWarudoLog;
        }

        private void UnsubscribeWarudoLog()
        {
            if (!warudoTickSubscribed)
                return;
            warudoTickSubscribed = false;
            EditorApplication.update -= TickWarudoLog;
        }

        // Cheap: takes a finished read if there is one, no disk access.
        private void TickWarudoLog()
        {
            if (!WbbWarudoLog.Poll())
                return;
            displayDirty = true;
            if (host != null)
                host.RequestRepaint();
        }

        private static bool ShowWarudoColumn(float rowWidth)
        {
            return rowWidth > WbbSize.Library.WideMinWidth + ColWarudoStep;
        }

        // Build stamp per file, read from the archive once and kept while the file's write time and size stay the same.
        private struct StampEntry
        {
            public long writeTicks;
            public long size;
            public string stamp;
        }

        private readonly Dictionary<string, StampEntry> stampCache = new Dictionary<string, StampEntry>(System.StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> stampCounts = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);

        // The path of a .warudo row under WARUDO's data folder ("Props/Hat.warudo"); empty when the row does not count.
        private static string WarudoRelativePath(WbbModFile file)
        {
            string root;
            if (!string.Equals(file.extension, ".warudo", System.StringComparison.OrdinalIgnoreCase))
                return "";
            if (!WbbWarudoLocator.IsInsideWarudoData(file.filePath, out root) || file.filePath.Length <= root.Length + 1)
                return "";
            return file.filePath.Substring(root.Length + 1);
        }

        private string BuildStampOf(WbbModFile file)
        {
            StampEntry entry;
            long ticks = file.lastWrite.Ticks;
            if (stampCache.TryGetValue(file.filePath, out entry) && entry.writeTicks == ticks && entry.size == file.sizeBytes)
                return entry.stamp;
            entry = new StampEntry { writeTicks = ticks, size = file.sizeBytes, stamp = WbbBuildStamp.Read(file.filePath) };
            stampCache[file.filePath] = entry;
            return entry.stamp;
        }

        // Before the rows are judged: gives every row its build stamp and counts how many listed files share one.
        private void CollectWarudoStamps(WbbWarudoLog.Snapshot log)
        {
            stampCounts.Clear();
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                row.warudoStamp = "";
                if (log == null || !log.HasLog || WarudoRelativePath(row.file).Length == 0)
                    continue;
                string stamp = BuildStampOf(row.file);
                row.warudoStamp = stamp;
                if (stamp.Length == 0)
                    continue;
                int count;
                stampCounts.TryGetValue(stamp, out count);
                stampCounts[stamp] = count + 1;
            }
        }

        // Sets row.warudo* from the last finished log read. Empty text means "show nothing" (no log to read).
        private void ApplyWarudoState(Row row, WbbWarudoLog.Snapshot log)
        {
            row.warudoText = "";
            row.warudoContent = null;
            if (log == null || !log.HasLog)
                return;
            string relative = WarudoRelativePath(row.file);
            if (relative.Length == 0)
                return;
            int sharing = 1;
            if (row.warudoStamp.Length > 0)
                stampCounts.TryGetValue(row.warudoStamp, out sharing);
            WbbWarudoOpenState state = WbbWarudoLog.Judge(log.parsed, relative, row.warudoStamp, sharing);
            if (state == WbbWarudoOpenState.Opened)
            {
                row.warudoText = L("Library.WarudoOpened");
                row.warudoColor = WbbStyles.Success;
                row.warudoContent = new GUIContent(string.Empty, L("Library.WarudoTip"));
                return;
            }

            // Not "not opened": the log names a build only when WARUDO reads one, and keeps no record of a file it never read.
            row.warudoText = L("Library.WarudoNoEvidence");
            row.warudoColor = WbbStyles.Muted;
            row.warudoContent = new GUIContent(string.Empty, L(state == WbbWarudoOpenState.SameRun ? "Library.WarudoSameRunTip" : "Library.WarudoNoEvidenceTip"));
        }

        private string WarudoRowTip(Row row)
        {
            if (row.warudoContent == null)
                return "";
            return row.warudoText + "\n" + row.warudoContent.tooltip;
        }
    }
}
