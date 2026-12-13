using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace StudioRaming.WarudoBatchBuilder
{
    // What a backup needs to be put back without the journal. Written next to the backup once its copy is verified.
    [Serializable]
    public class WbbBackupInfo
    {
        public string originalPath = "";
        public string modName = "";
        public string backedUpIso = "";
        public long originalLength;
    }

    public class WbbOutputBackup
    {
        public string filePath = "";
        public string fileName = "";
        public long sizeBytes;
        // Backup time: from the sidecar when there is one, else the file's creation time (a copy keeps the source's write time).
        public DateTime when = DateTime.MinValue;
        public bool originKnown;
        public string originalPath = "";
        public string modName = "";
    }

    // The copies of previous outputs that WbbJournal keeps under Library while a build may replace the real file.
    // The journal deletes them when a build commits; this class only adds the sidecar and lists, restores and cleans up
    // what was left behind. It never changes what the journal reverts.
    public static class WbbOutputBackups
    {
        public const string SidecarSuffix = ".origin.json";
        public static string Directory
        {
            get
            {
                return WbbJournal.OutputBackupDirectory;
            }
        }

        // Best effort: a missing sidecar only means the backup shows as "origin unknown", so it never fails a build.
        public static void WriteSidecar(string backupPath, string originalPath)
        {
            if (string.IsNullOrEmpty(backupPath) || string.IsNullOrEmpty(originalPath))
                return;
            try
            {
                var info = new WbbBackupInfo();
                info.originalPath = WbbUtil.NormalizePath(originalPath);
                info.modName = Path.GetFileNameWithoutExtension(originalPath);
                info.backedUpIso = WbbUtil.NowIso();
                info.originalLength = new FileInfo(backupPath).Length;
                WbbDatabase.WriteAtomic(backupPath + SidecarSuffix, JsonUtility.ToJson(info, true));
                if (!File.Exists(backupPath + SidecarSuffix))
                    WbbUtil.LogWarning("The origin note of the output backup could not be written: " + backupPath);
            }
            catch (Exception e)
            {
                WbbUtil.LogWarning("The origin note of the output backup could not be written: " + backupPath + " (" + e.Message + ")");
            }
        }

        // Called with the backup it belongs to, only for a backup the journal itself is removing.
        public static void DeleteSidecar(string backupPath)
        {
            if (string.IsNullOrEmpty(backupPath))
                return;
            try
            {
                string sidecar = backupPath + SidecarSuffix;
                if (File.Exists(sidecar) && WbbJournal.IsUnder(sidecar, Directory))
                    File.Delete(sidecar);
            }
            catch (Exception e)
            {
                WbbUtil.LogWarning("Could not remove the origin note " + backupPath + SidecarSuffix + ": " + e.Message);
            }
        }

        // Reads the folder once; callers keep the result and call again only on a refresh, never per redraw. Newest first.
        public static List<WbbOutputBackup> Scan()
        {
            var list = new List<WbbOutputBackup>();
            try
            {
                string dir = Directory;
                if (!System.IO.Directory.Exists(dir))
                    return list;
                string[] files = System.IO.Directory.GetFiles(dir);
                for (int i = 0; i < files.Length; i++)
                {
                    string path = WbbUtil.NormalizePath(files[i]);
                    if (IsSideFile(path))
                        continue;
                    var info = new FileInfo(path);
                    var backup = new WbbOutputBackup();
                    backup.filePath = path;
                    backup.fileName = info.Name;
                    backup.sizeBytes = info.Length;
                    backup.when = info.CreationTime;
                    ReadSidecar(backup);
                    list.Add(backup);
                }
            }
            catch (Exception e)
            {
                WbbUtil.LogWarning("Could not list the output backups: " + e.Message);
            }

            list.Sort(delegate (WbbOutputBackup a, WbbOutputBackup b)
            {
                return b.when.CompareTo(a.when);
            });
            return list;
        }

        private static bool IsSideFile(string path)
        {
            return path.EndsWith(SidecarSuffix, StringComparison.OrdinalIgnoreCase) || path.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase);
        }

        private static void ReadSidecar(WbbOutputBackup backup)
        {
            string sidecar = backup.filePath + SidecarSuffix;
            try
            {
                if (!File.Exists(sidecar))
                    return;
                WbbBackupInfo info = JsonUtility.FromJson<WbbBackupInfo>(File.ReadAllText(sidecar));
                if (info == null || string.IsNullOrEmpty(info.originalPath))
                    return;
                backup.originKnown = true;
                backup.originalPath = info.originalPath;
                backup.modName = info.modName ?? "";
                DateTime parsed;
                if (WbbUtil.TryParseIso(info.backedUpIso, out parsed))
                    backup.when = parsed;
            }
            catch (Exception e)
            {
                WbbUtil.LogWarning("Could not read the origin note " + sidecar + ": " + e.Message);
            }
        }

        public static long TotalSize(IList<WbbOutputBackup> backups)
        {
            long total = 0L;
            for (int i = 0; i < backups.Count; i++)
                total += backups[i].sizeBytes;
            return total;
        }

        // Puts the backup at its original path. A file already there goes to the Recycle Bin first; the backup itself stays
        // (Clean up removes it), so a restore can be repeated and nothing is lost if the copy turns out wrong.
        public static bool Restore(WbbOutputBackup backup, out string error)
        {
            error = "";
            if (backup == null || !backup.originKnown || string.IsNullOrEmpty(backup.originalPath))
            {
                error = WbbLang.T("History.Backups.NoOrigin");
                return false;
            }

            string target = backup.originalPath;
            try
            {
                if (!File.Exists(backup.filePath))
                {
                    error = WbbRecycleBin.Describe(WbbRecycleFailure.NotFound, "");
                    return false;
                }

                if (File.Exists(target))
                {
                    WbbRecycleFailure failure;
                    string detail;
                    if (WbbRecycleBin.Recycle(target, "", out failure, out detail) == WbbRecycleOutcome.Failed)
                    {
                        error = WbbRecycleBin.Describe(failure, detail);
                        return false;
                    }
                }

                string folder = Path.GetDirectoryName(target);
                if (!string.IsNullOrEmpty(folder) && !System.IO.Directory.Exists(folder))
                    System.IO.Directory.CreateDirectory(folder);
                File.Copy(backup.filePath, target, false);
                if (new FileInfo(target).Length != backup.sizeBytes)
                {
                    error = WbbLang.T("History.Backups.SizeMismatch");
                    return false;
                }

                WbbUtil.Log("Restored the previous output from its backup: " + backup.filePath + " -> " + target);
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                WbbUtil.LogWarning("Could not restore the output backup " + backup.filePath + ": " + e.Message);
                return false;
            }
        }

        // Sends the backup and its origin note to the Recycle Bin, never a hard delete. Returns true when the backup is gone.
        public static bool Discard(WbbOutputBackup backup, out string error)
        {
            error = "";
            if (backup == null || !WbbJournal.IsUnder(backup.filePath, Directory))
            {
                error = WbbRecycleBin.Describe(WbbRecycleFailure.NotFound, "");
                return false;
            }

            WbbRecycleFailure failure;
            string detail;
            if (File.Exists(backup.filePath) && WbbRecycleBin.Recycle(backup.filePath, WbbBuildLog.LibraryDirectory, out failure, out detail) == WbbRecycleOutcome.Failed)
            {
                error = WbbRecycleBin.Describe(failure, detail);
                return false;
            }

            string sidecar = backup.filePath + SidecarSuffix;
            if (File.Exists(sidecar))
                WbbRecycleBin.Recycle(sidecar, WbbBuildLog.LibraryDirectory, out failure, out detail);
            return true;
        }
    }
}
