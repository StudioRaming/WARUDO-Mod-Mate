using UnityEditor;
using UnityEngine;

namespace StudioRaming.WarudoBatchBuilder
{
    // Whether WARUDO's own log shows that WARUDO opened a .warudo file after it was built. The log is read off the main
    // thread by WbbWarudoLog; this part only turns its last finished read into a small state per row.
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

        // Sets row.warudo* from the last finished log read. Empty text means "show nothing".
        private void ApplyWarudoState(Row row, WbbWarudoLog.Snapshot log)
        {
            row.warudoText = "";
            row.warudoContent = null;
            row.warudoErrors = 0;
            WbbModFile file = row.file;
            string root;
            if (log == null || !log.HasLog || !string.Equals(file.extension, ".warudo", System.StringComparison.OrdinalIgnoreCase))
                return;
            if (!WbbWarudoLocator.IsInsideWarudoData(file.filePath, out root) || file.filePath.Length <= root.Length + 1)
                return;
            string relative = file.filePath.Substring(root.Length + 1);
            WbbWarudoModRef mod = log.Find(relative);
            WbbWarudoOpenState state = WbbWarudoLog.Judge(log.parsed, mod, file.lastWrite);
            if (state == WbbWarudoOpenState.NotOpened)
            {
                SetNotOpened(row);
                return;
            }

            if (state != WbbWarudoOpenState.Opened)
                return;
            row.warudoText = L("Library.WarudoOpened", mod.at.Value.ToString("HH:mm"));
            row.warudoColor = WbbStyles.Success;
            row.warudoErrors = mod.errors;
            if (mod.errors > 0)
            {
                row.warudoText += " " + L("Library.WarudoErrors", mod.errors);
                row.warudoColor = WbbStyles.Warning;
            }

            row.warudoContent = new GUIContent(string.Empty, L("Library.WarudoTip") + (mod.errors > 0 ? "\n" + L("Library.WarudoErrorsTip", mod.errors) : ""));
        }

        private void SetNotOpened(Row row)
        {
            row.warudoText = L("Library.WarudoNotOpened");
            row.warudoColor = WbbStyles.Muted;
            row.warudoContent = new GUIContent(string.Empty, L("Library.WarudoTip"));
        }

        private string WarudoRowTip(Row row)
        {
            if (row.warudoContent == null)
                return "";
            return row.warudoText + "\n" + row.warudoContent.tooltip;
        }
    }
}
