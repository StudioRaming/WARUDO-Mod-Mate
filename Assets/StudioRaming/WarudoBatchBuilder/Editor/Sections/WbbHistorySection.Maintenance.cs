using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace StudioRaming.WarudoBatchBuilder
{
    public partial class WbbHistorySection
    {
        private void ExportCsv()
        {
            string defaultName = "WarudoModMate_History_" + System.DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + ".csv";
            string path = EditorUtility.SaveFilePanel(L("History.ExportTitle"), "", defaultName, "csv");
            if (string.IsNullOrEmpty(path))
                return;
            string error;
            if (WbbDatabase.ExportCsv(path, out error))
            {
                SetStatus(L("History.ExportDone", WbbDatabase.Records.Count, path), WbbTone.Success);
            }
            else
            {
                string failed = L("History.ExportFailed", string.IsNullOrEmpty(error) ? L("Common.None") : error);
                SetStatus(failed, WbbTone.Error);
                EditorUtility.DisplayDialog(L("Common.ProductName"), failed, L("Common.Ok"));
            }
        }

        private void DeleteSingle(string id)
        {
            Row row = null;
            for (int i = 0; i < rows.Count; i++)
            {
                if (string.Equals(rows[i].record.id, id, System.StringComparison.Ordinal))
                {
                    row = rows[i];
                    break;
                }
            }

            if (row == null)
                return;
            string when = string.IsNullOrEmpty(row.record.startedIso) ? L("Common.None") : row.record.startedIso;
            if (!EditorUtility.DisplayDialog(L("Common.ProductName"), L("History.DeleteOneConfirm", row.nameText, when), L("Common.Delete"), L("Common.Cancel")))
                return;
            WbbDatabase.DeleteRecord(id);
            selected.Remove(id);
            SetStatus(L("History.DeleteDone", 1), WbbTone.Success);
            pendingForceRefresh = true;
            if (host != null)
                host.RequestRepaint();
        }

        // Same shape as the Library delete confirm: the selected records that a search, filter or folded group hides are named.
        private bool ConfirmDeleteSelected(List<Row> picked)
        {
            string text = L("History.DeleteSelectedConfirm", picked.Count, picked[0].nameText);
            if (hiddenSelectedCount > 0)
                text += "\n\n" + L("History.DeleteHiddenWarn", hiddenSelectedCount);
            return ConfirmDialog(L("Common.ProductName"), text, L("Common.Delete"), L("Common.Cancel"));
        }

        private void DeleteSelected()
        {
            var picked = CollectSelected();
            if (picked.Count == 0)
                return;
            if (!ConfirmDeleteSelected(picked))
                return;
            var ids = new List<string>(picked.Count);
            for (int i = 0; i < picked.Count; i++)
                ids.Add(picked[i].record.id);
            WbbDatabase.DeleteRecords(ids);
            selected.Clear();
            SetStatus(L("History.DeleteDone", ids.Count), WbbTone.Success);
            pendingForceRefresh = true;
            if (host != null)
                host.RequestRepaint();
        }

        private void CleanOldRecords()
        {
            System.DateTime cutoff = System.DateTime.Now.AddDays(-CleanDays);
            var ids = new List<string>();
            string oldestName = "";
            string oldestWhen = "";
            for (int i = 0; i < rows.Count; i++)
            {
                WbbRecord record = rows[i].record;
                System.DateTime started;
                if (!WbbUtil.TryParseIso(record.startedIso, out started))
                    continue;
                if (started >= cutoff)
                    continue;
                ids.Add(record.id);
                oldestName = rows[i].nameText;
                oldestWhen = record.startedIso;
            }

            if (ids.Count == 0)
                return;
            string oldest = string.IsNullOrEmpty(oldestName) ? L("Common.None") : oldestName + "  " + oldestWhen;
            if (!EditorUtility.DisplayDialog(L("Common.ProductName"), L("History.CleanOldConfirm", CleanDays, ids.Count, oldest), L("History.CleanOldRun"), L("Common.Cancel")))
                return;
            WbbDatabase.DeleteRecords(ids);
            for (int i = 0; i < ids.Count; i++)
                selected.Remove(ids[i]);
            SetStatus(L("History.DeleteDone", ids.Count), WbbTone.Success);
            pendingForceRefresh = true;
            if (host != null)
                host.RequestRepaint();
        }

        // ---- Previous output backups (WbbOutputBackups) ----
        private const int BackupKeepDays = 30;
        private const int BackupRowsShown = 8;
        private readonly List<WbbOutputBackup> backups = new List<WbbOutputBackup>();
        private GUIContent[] backupRowContents = new GUIContent[0];
        private GUIContent[] backupSizeContents = new GUIContent[0];
        private GUIContent[] backupRestoreContents = new GUIContent[0];
        private GUIContent backupSummaryContent = new GUIContent();
        private GUIContent backupMoreContent;
        private GUIContent backupOpenContent;
        private GUIContent backupCleanupContent;
        private bool backupsDirty = true;
        private int backupsLangVersion = -1;
        private bool backupsBlocked;
        private bool pendingBackupOpen;
        private bool pendingBackupCleanup;
        private string pendingBackupRestore = "";

        // Reads the backup folder only when marked stale (opening the area, Refresh, after a restore or clean up), at Layout, never per redraw.
        private void RefreshBackups()
        {
            backupsDirty = false;
            backupsLangVersion = WbbLang.Version;
            backups.Clear();
            backups.AddRange(WbbOutputBackups.Scan());
            int unknown = 0;
            for (int i = 0; i < backups.Count; i++)
            {
                if (!backups[i].originKnown)
                    unknown++;
            }

            string tip = L("History.Backups.Tip");
            if (backups.Count == 0)
                backupSummaryContent = new GUIContent(L("History.Backups.None"), tip);
            else if (unknown == 0)
                backupSummaryContent = new GUIContent(L("History.Backups.Summary", backups.Count, WbbUtil.FormatSize(WbbOutputBackups.TotalSize(backups))), tip);
            else
                backupSummaryContent = new GUIContent(L("History.Backups.SummaryUnknown", backups.Count, WbbUtil.FormatSize(WbbOutputBackups.TotalSize(backups)), unknown), tip);
            int shown = System.Math.Min(backups.Count, BackupRowsShown);
            backupRowContents = new GUIContent[shown];
            backupSizeContents = new GUIContent[shown];
            backupRestoreContents = new GUIContent[shown];
            string unknownText = L("History.Backups.OriginUnknown");
            for (int i = 0; i < shown; i++)
            {
                WbbOutputBackup b = backups[i];
                string name = b.originKnown ? (string.IsNullOrEmpty(b.modName) ? b.fileName : b.modName) + "  " + b.when.ToString("MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) : b.fileName + "  (" + unknownText + ")";
                backupRowContents[i] = new GUIContent(name, L("History.Backups.RowTip", b.when.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture), b.originKnown ? b.originalPath : unknownText, b.filePath));
                backupSizeContents[i] = new GUIContent(WbbUtil.FormatSize(b.sizeBytes));
                backupRestoreContents[i] = new GUIContent(L("History.Backups.Restore"), b.originKnown ? L("History.Backups.Restore.tip") : L("History.Backups.RestoreNoOrigin.tip"));
            }

            backupMoreContent = backups.Count > shown ? new GUIContent(L("History.Backups.More", backups.Count - shown)) : null;
            backupOpenContent = new GUIContent(L("History.Backups.OpenFolder"), tip);
            backupCleanupContent = new GUIContent(L("History.Backups.Cleanup"), L("History.Backups.Cleanup.tip"));
        }

        private bool BuildActiveForBackups()
        {
            return (host != null && host.BuildBusy) || WbbBuildRunner.AnyRunning || WbbJournal.HasPendingOutputs;
        }

        // A journal file left on disk (a failed recovery) still points at its backups, so they stay untouched too. Exists is one file check.
        private bool BackupActionsBlocked()
        {
            return BuildActiveForBackups() || WbbJournal.Exists;
        }

        private string BackupBlockedMessage()
        {
            return L(BuildActiveForBackups() ? "History.Backups.Busy" : "History.Backups.RecoveryPending");
        }

        private void DrawBackupsPanel()
        {
            if (Event.current.type == EventType.Layout)
            {
                if (backupsDirty || backupsLangVersion != WbbLang.Version)
                    RefreshBackups();
                backupsBlocked = BackupActionsBlocked();
            }

            if (backupSummaryContent == null || backupOpenContent == null)
                return;
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(backupSummaryContent, midMini, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true));
            if (WbbStyles.MiniButton(backupOpenContent, GUILayout.Height(WbbSize.ControlSmall)))
            {
                pendingBackupOpen = true;
                if (host != null)
                    host.RequestRepaint();
            }

            using (new EditorGUI.DisabledScope(backups.Count == 0 || backupsBlocked))
            {
                backupCleanupContent.tooltip = backupsBlocked ? L("History.Backups.Busy.tip") : L("History.Backups.Cleanup.tip");
                if (WbbStyles.MiniButton(backupCleanupContent, GUILayout.Height(WbbSize.ControlSmall)))
                {
                    pendingBackupCleanup = true;
                    if (host != null)
                        host.RequestRepaint();
                }
            }

            EditorGUILayout.EndHorizontal();
            int shown = backupRowContents.Length;
            for (int i = 0; i < shown && i < backups.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(WbbSize.SpaceGroup);
                GUILayout.Label(backupRowContents[i], midMini, GUILayout.MinWidth(0f), GUILayout.ExpandWidth(true));
                GUILayout.Label(backupSizeContents[i], rightMini, GUILayout.Width(WbbSize.History.ColSize));
                using (new EditorGUI.DisabledScope(!backups[i].originKnown || backupsBlocked))
                {
                    if (WbbStyles.MiniButton(backupRestoreContents[i], GUILayout.Height(WbbSize.ControlSmall)))
                    {
                        pendingBackupRestore = backups[i].filePath;
                        if (host != null)
                            host.RequestRepaint();
                    }
                }

                EditorGUILayout.EndHorizontal();
            }

            if (backupMoreContent != null)
                GUILayout.Label(backupMoreContent, midMini);
        }

        private void OpenBackupFolder()
        {
            string dir = WbbOutputBackups.Directory;
            try
            {
                if (!System.IO.Directory.Exists(dir))
                    System.IO.Directory.CreateDirectory(dir);
            }
            catch (System.Exception e)
            {
                WbbUtil.LogWarning("Could not open the output backup folder: " + e.Message);
                return;
            }

            WbbUtil.RevealFolder(dir);
        }

        private void RestoreBackup(string filePath)
        {
            if (BackupActionsBlocked())
            {
                SetStatus(BackupBlockedMessage(), WbbTone.Warning);
                return;
            }

            WbbOutputBackup target = null;
            for (int i = 0; i < backups.Count; i++)
            {
                if (string.Equals(backups[i].filePath, filePath, System.StringComparison.OrdinalIgnoreCase))
                {
                    target = backups[i];
                    break;
                }
            }

            if (target == null || !target.originKnown)
                return;
            string text = L("History.Backups.RestoreConfirm", target.fileName, WbbUtil.FormatSize(target.sizeBytes), target.originalPath);
            if (System.IO.File.Exists(target.originalPath))
                text += "\n\n" + L("History.Backups.RestoreReplace");
            if (!ConfirmDialog(L("Common.ProductName"), text, L("History.Backups.Restore"), L("Common.Cancel")))
                return;
            string error;
            if (WbbOutputBackups.Restore(target, out error))
            {
                SetStatus(L("History.Backups.Restored", target.originalPath), WbbTone.Success);
                pendingForceRefresh = true;
            }
            else
            {
                SetStatus(L("History.Backups.RestoreFailed", error), WbbTone.Error);
            }

            backupsDirty = true;
            if (host != null)
                host.RequestRepaint();
        }

        private void CleanupBackups()
        {
            if (BackupActionsBlocked())
            {
                SetStatus(BackupBlockedMessage(), WbbTone.Warning);
                return;
            }

            List<WbbOutputBackup> all = WbbOutputBackups.Scan();
            if (all.Count == 0)
            {
                SetStatus(L("History.Backups.CleanupNothing"), WbbTone.Info);
                backupsDirty = true;
                return;
            }

            System.DateTime cutoff = System.DateTime.Now.AddDays(-BackupKeepDays);
            var older = new List<WbbOutputBackup>();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].when < cutoff)
                    older.Add(all[i]);
            }

            string body = L("History.Backups.CleanupBody", all.Count, WbbUtil.FormatSize(WbbOutputBackups.TotalSize(all)), BackupKeepDays, older.Count, WbbUtil.FormatSize(WbbOutputBackups.TotalSize(older)));
            // DisplayDialogComplex returns 0 for the first button, 1 for the second (cancel) and 2 for the third.
            int choice = EditorUtility.DisplayDialogComplex(L("History.Backups.CleanupTitle"), body, L("History.Backups.CleanupOlder", BackupKeepDays), L("Common.Cancel"), L("History.Backups.CleanupAll"));
            if (choice == 1)
                return;
            List<WbbOutputBackup> targets = choice == 2 ? all : older;
            if (targets.Count == 0)
            {
                SetStatus(L("History.Backups.CleanupNothing"), WbbTone.Info);
                return;
            }

            int removed = 0;
            int failed = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                string error;
                if (WbbOutputBackups.Discard(targets[i], out error))
                {
                    removed++;
                }
                else
                {
                    failed++;
                    WbbUtil.LogWarning("Could not clean up the output backup " + targets[i].filePath + ": " + error);
                }
            }

            SetStatus(L("History.Backups.CleanupDone", removed, failed), failed > 0 ? WbbTone.Warning : WbbTone.Success);
            backupsDirty = true;
            if (host != null)
                host.RequestRepaint();
        }

        private void ClearAllRecords()
        {
            int count = rows.Count;
            if (count == 0)
                return;
            if (!EditorUtility.DisplayDialog(L("Common.ProductName"), L("History.ClearAllConfirm1", count), L("Common.Delete"), L("Common.Cancel")))
                return;
            if (!EditorUtility.DisplayDialog(L("Common.ProductName"), L("History.ClearAllConfirm2", count), L("Common.Delete"), L("Common.Cancel")))
                return;
            WbbDatabase.ClearRecords();
            selected.Clear();
            collapsed.Clear();
            SetStatus(L("History.DeleteDone", count), WbbTone.Success);
            pendingForceRefresh = true;
            if (host != null)
                host.RequestRepaint();
        }
    }
}
