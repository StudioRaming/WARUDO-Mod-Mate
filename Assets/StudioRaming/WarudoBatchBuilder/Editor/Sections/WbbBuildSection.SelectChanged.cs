using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace StudioRaming.WarudoBatchBuilder
{
    public partial class WbbBuildSection
    {
        private bool pendingSelectChanged;

        // Selects the listed prefabs whose content differs from their last successful build of the current export type.
        // Runs from the deferred work, never from a redraw: it walks the dependencies of every listed prefab.
        private void SelectChangedPrefabs()
        {
            var targets = new List<Item>();
            for (int i = 0; i < filtered.Count; i++)
            {
                Item item = items[filtered[i]];
                // Raw and hidden prefabs have no build history, so they would all count as changed.
                if (item.isScene || item.otherScope || item.dimmed)
                    continue;
                targets.Add(item);
            }

            if (targets.Count == 0)
            {
                SetStatus(L("Build.SelectChangedNone"), MessageType.Info);
                return;
            }

            WbbDatabase.EnsureLoaded();
            IList<WbbRecord> records = WbbDatabase.Records;
            int type = job.exportType;
            // The settings a build started now would use, taken through the runner's own rules.
            bool versionFixed;
            string version = WbbBuildRunner.NormalizeModVersion(job.modVersion, out versionFixed);
            string author = job.modAuthor;
            string outputDir = WbbBuildRunner.ResolveOutputDirectory(job);
            var changed = new bool[targets.Count];
            int changedCount = 0;
            bool canceled = false;
            string title = L("Build.SelectChangedTitle");
            try
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar(title, targets[i].name, (float)i / targets.Count))
                    {
                        canceled = true;
                        break;
                    }

                    WbbRecord newest = WbbChangeRule.NewestSuccess(records, targets[i].guid, type);
                    bool outputExists = newest != null && FileExistsSafe(newest.outputFilePath);
                    // No build or no output file already means changed, so the dependency walk is skipped.
                    string current = newest != null && outputExists ? WbbContentSignature.Compute(targets[i].path) : "";
                    changed[i] = WbbChangeRule.IsChanged(current, newest, outputExists, version, author, outputDir);
                    if (changed[i])
                        changedCount++;
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            if (canceled)
            {
                SetStatus(L("Build.SelectChangedCanceled"), MessageType.Info);
                RequestRepaint();
                return;
            }

            for (int i = 0; i < targets.Count; i++)
            {
                if (changed[i])
                    selected.Add(targets[i].guid);
                else
                    selected.Remove(targets[i].guid);
            }

            MarkSelectionChanged();
            SetStatus(L("Build.SelectChangedDone", changedCount, targets.Count - changedCount), MessageType.Info);
            RequestRepaint();
        }
    }
}
