using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace StudioRaming.WarudoBatchBuilder
{
    public enum WbbAutomationState
    {
        // No request since the editor loaded scripts (or the last one was restored as finished from its receipt).
        Idle,
        // Start returned; the Build tab is applying the selection. A few editor ticks, up to PrepareTimeoutSeconds.
        Preparing,
        // The batch is building.
        Running,
        // The batch ran to its end. Each item in the receipt says whether it was built.
        Finished,
        // The batch did not start or was stopped: see LastError and the receipt.
        Failed,
    }

    public sealed class WbbAutomationRequest
    {
        // Prefab asset paths ("Assets/.../X.prefab") to build, in the Build tab's order.
        public string[] prefabPaths;
        public WbbExportType exportType = WbbExportType.Prop;
        // Names the receipt file. Optional: 1-64 letters, digits, "_" or "-"; a new id is made when empty.
        public string requestId = "";
    }

    // A stable entry for scripts and agents that build with Mod Mate, in place of reflection into the window.
    //
    //   var request = new WbbAutomationRequest { prefabPaths = new[] { "Assets/Props/A.prefab" }, exportType = WbbExportType.Prop };
    //   string receiptPath, error;
    //   if (!WbbAutomation.Start(request, out receiptPath, out error)) { /* refused: error says why */ }
    //   // poll WbbAutomation.State until Finished or Failed, then read the JSON at receiptPath
    //
    // Start returns at once; the build is asynchronous and every step runs on the editor's update loop. It uses the Build
    // tab's saved settings (version, author, output folder, scripts), so those are the caller's to set beforehand: the request
    // carries no output folder because the tab has no way to change it for one build without overwriting the user's saved one.
    //
    // The receipt is JSON at Library/StudioRaming/WarudoBatchBuilder/Receipts/<requestId>.json, written atomically (temp file,
    // then replace) when the batch ends. A file in Preparing or Running state is the batch's progress marker, not a result.
    //
    // Script reload: the runner stops the batch before the domain unloads (items not built are Canceled) and that ends the
    // request as Failed with the receipt written. If the reload comes before the batch started, or the receipt could not be
    // completed in time, the first script load afterwards rewrites the unfinished receipt as Failed ("interrupted"), so a
    // receipt never stays Running while the editor lives. State and LastError are restored from the last receipt after a
    // reload. An editor that crashed or was closed leaves a receipt in Running state; its editorPid is that of the dead process.
    [InitializeOnLoad]
    public static class WbbAutomation
    {
        private const double PrepareTimeoutSeconds = 120d;
        private const string PendingKey = "StudioRaming.WarudoBatchBuilder.Automation.Pending";
        private const string LastKey = "StudioRaming.WarudoBatchBuilder.Automation.Last";
        private static readonly Regex IdPattern = new Regex("^[A-Za-z0-9_-]{1,64}$");

        private sealed class Entry
        {
            public string guid = "";
            public WbbBuildItem item;
            public WbbAutomationReceiptItem row;
            public bool recorded;
        }

        private static List<Entry> entries = new List<Entry>();
        private static WbbAutomationReceipt receipt;
        private static string receiptFile = "";
        private static WbbBuildRunner hooked;
        private static double prepareStarted;
        private static WbbExportType requestType;

        public static WbbAutomationState State { get; private set; }

        // The reason of the last refusal or failure, "" after a request that finished. Refusals made by Start itself (a build
        // is running, a bad path) set it but leave State and the earlier request alone.
        public static string LastError { get; private set; }

        public static string LastReceiptPath { get; private set; }

        static WbbAutomation()
        {
            LastError = "";
            LastReceiptPath = "";
            // Run now, not on delayCall: delayCall can come many update ticks after the scripts loaded, and a request
            // started in between would be taken for one the reload cut off and closed as Failed while its batch runs.
            RestoreAfterReload();
        }

        public static bool Start(WbbAutomationRequest request, out string receiptPath, out string error)
        {
            receiptPath = "";
            error = Validate(request);
            if (error.Length == 0 && (State == WbbAutomationState.Preparing || State == WbbAutomationState.Running || WbbBuildRunner.AnyRunning))
                error = "A build is already running. Wait for it to finish (WbbAutomation.State) before starting another.";
            string requestId = request != null && !string.IsNullOrEmpty(request.requestId) ? request.requestId : WbbUtil.NewId();
            if (error.Length == 0 && File.Exists(ReceiptPathFor(requestId)))
                error = "A receipt for requestId '" + requestId + "' already exists. Use a new requestId.";
            if (error.Length > 0)
            {
                LastError = error;
                return false;
            }

            if (!WbbWindow.SelectForBuild(request.prefabPaths, request.exportType, out error))
            {
                LastError = error;
                return false;
            }

            requestType = request.exportType;
            receipt = new WbbAutomationReceipt();
            receipt.requestId = requestId;
            receipt.startedIso = WbbUtil.NowIso();
            receipt.modMateVersion = WbbProduct.Version;
            receipt.unityVersion = Application.unityVersion;
            receipt.editorPid = System.Diagnostics.Process.GetCurrentProcess().Id;
            receiptFile = ReceiptPathFor(requestId);
            entries = new List<Entry>();
            LastError = "";
            State = WbbAutomationState.Preparing;
            prepareStarted = EditorApplication.timeSinceStartup;
            // The marker comes first: a reload from here on finds it and closes the receipt.
            SessionState.SetString(PendingKey, requestId);
            if (!WriteReceipt())
            {
                error = LastError;
                SessionState.EraseString(PendingKey);
                State = WbbAutomationState.Failed;
                return false;
            }

            receiptPath = receiptFile;
            LastReceiptPath = receiptFile;
            SessionState.SetString(LastKey, receiptFile);
            EditorApplication.update -= Pump;
            EditorApplication.update += Pump;
            return true;
        }

        private static string Validate(WbbAutomationRequest request)
        {
            if (request == null)
                return "The request is null.";
            if (request.prefabPaths == null || request.prefabPaths.Length == 0)
                return "The request has no prefab path.";
            if (!string.IsNullOrEmpty(request.requestId) && !IdPattern.IsMatch(request.requestId))
                return "requestId must be 1-64 letters, digits, '_' or '-'.";
            return "";
        }

        public static string ReceiptPathFor(string requestId)
        {
            return WbbBuildLog.LibraryDirectory + "/Receipts/" + requestId + ".json";
        }

        // One editor tick: wait for the Build tab to apply the selection, then start the batch.
        private static void Pump()
        {
            try
            {
                if (State != WbbAutomationState.Preparing)
                {
                    EditorApplication.update -= Pump;
                    return;
                }

                if (EditorApplication.timeSinceStartup - prepareStarted > PrepareTimeoutSeconds)
                {
                    Finish(WbbAutomationState.Failed, "The Build tab did not apply the selection within " + (int)PrepareTimeoutSeconds + " seconds (is the editor busy compiling or importing?).");
                    return;
                }

                if (WbbWindow.AutomationSelectionPending())
                {
                    // The selection is applied on a repaint, which an unfocused window may not get by itself.
                    WbbWindow.RepaintOpenWindows();
                    return;
                }

                WbbBuildRunner runner = WbbBuildSection.SharedRunner;
                if (runner == null)
                {
                    Finish(WbbAutomationState.Failed, "The Mod Mate window has no build runner.");
                    return;
                }

                runner.RecordFinished += OnRecordFinished;
                runner.Finished += OnBatchFinished;
                hooked = runner;
                string error;
                if (!WbbWindow.StartBuildUnattended(out error))
                {
                    Finish(WbbAutomationState.Failed, error);
                    return;
                }

                EditorApplication.update -= Pump;
                BeginRunning(runner);
            }
            catch (System.Exception e)
            {
                Finish(WbbAutomationState.Failed, "Automation failed: " + e.Message);
            }
        }

        // Takes the batch's item list and WARUDO folder the moment it has started (the folder is cleared again when it ends).
        private static void BeginRunning(WbbBuildRunner runner)
        {
            entries = new List<Entry>();
            IList<WbbBuildItem> items = runner.Items;
            for (int i = 0; i < items.Count; i++)
            {
                var entry = new Entry();
                entry.item = items[i];
                entry.guid = items[i].prefabGuid;
                entry.row = new WbbAutomationReceiptItem();
                entry.row.prefabPath = items[i].prefabPath;
                entry.row.modName = items[i].modName;
                entry.row.exportType = requestType.ToString();
                entries.Add(entry);
                receipt.items.Add(entry.row);
            }

            string outputDirectory = WbbWindow.AutomationOutputDirectory();
            string source;
            receipt.warudoStreamingAssets = WbbWarudoLocator.BatchStreamingAssets;
            WbbWarudoLocator.ResolveForOutput(outputDirectory, out source);
            receipt.warudoSource = source;
            receipt.state = WbbAutomationState.Running.ToString();
            State = WbbAutomationState.Running;
            WriteReceipt();
        }

        // Runs inside the runner for this batch only: the handlers are attached after Start and removed when it ends.
        private static void OnRecordFinished(WbbRecord record)
        {
            if (record == null)
                return;
            for (int i = 0; i < entries.Count; i++)
            {
                Entry entry = entries[i];
                if (entry.guid.Length == 0 || !string.Equals(entry.guid, record.prefabGuid, System.StringComparison.Ordinal))
                    continue;
                WbbAutomationReceiptItem row = entry.row;
                row.modName = record.modName;
                row.exportType = record.ExportType.ToString();
                row.status = record.Status.ToString();
                row.message = record.message ?? "";
                row.outputFilePath = record.outputFilePath ?? "";
                row.outputSizeBytes = record.outputSizeBytes;
                row.durationSec = record.durationSec;
                entry.recorded = true;
                return;
            }
        }

        private static void OnBatchFinished(bool canceled)
        {
            // Items that ended without a record (skipped or canceled at the end of the batch) keep the runner's own status.
            for (int i = 0; i < entries.Count; i++)
            {
                Entry entry = entries[i];
                if (entry.recorded)
                    continue;
                entry.row.status = entry.item.status.ToString();
                entry.row.message = entry.item.message ?? "";
                entry.row.durationSec = entry.item.durationSec;
            }

            if (canceled)
                Finish(WbbAutomationState.Failed, "The batch was stopped before it ended (Cancel, a script reload or Play Mode). Items that were not built are Canceled or Skipped.");
            else
                Finish(WbbAutomationState.Finished, "");
        }

        private static void Finish(WbbAutomationState state, string error)
        {
            if (hooked != null)
            {
                hooked.RecordFinished -= OnRecordFinished;
                hooked.Finished -= OnBatchFinished;
                hooked = null;
            }

            EditorApplication.update -= Pump;
            if (receipt == null || (State != WbbAutomationState.Preparing && State != WbbAutomationState.Running))
                return;
            for (int i = 0; i < entries.Count; i++)
                entries[i].row.sha256 = WbbAutomationHash.Sha256File(entries[i].row.outputFilePath);
            receipt.finishedIso = WbbUtil.NowIso();
            receipt.state = state.ToString();
            receipt.error = error ?? "";
            State = state;
            LastError = receipt.error;
            WriteReceipt();
            SessionState.EraseString(PendingKey);
            receipt = null;
            entries = new List<Entry>();
        }

        // Temp file next to the target, then a replace, so a reader sees the old receipt or the new one, never half of one.
        private static bool WriteReceipt()
        {
            return WriteReceiptFile(receiptFile, receipt);
        }

        private static bool WriteReceiptFile(string path, WbbAutomationReceipt data)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data, true), new UTF8Encoding(false));
                if (File.Exists(path))
                    File.Replace(tmp, path, null);
                else
                    File.Move(tmp, path);
                return true;
            }
            catch (System.Exception e)
            {
                LastError = "The receipt could not be written (" + path + "): " + e.Message;
                WbbUtil.LogWarning(LastError);
                return false;
            }
        }

        // Runs once when the scripts load, before any request can start. Closes the receipt of a request the reload cut
        // off, and brings State and LastError back from the last receipt of this editor session.
        private static void RestoreAfterReload()
        {
            try
            {
                // A request of this script domain is live; only a request from before the reload can be cut off.
                if (receipt != null)
                    return;
                string pending = SessionState.GetString(PendingKey, "");
                string last = SessionState.GetString(LastKey, "");
                if (last.Length == 0 || !File.Exists(last))
                    return;
                WbbAutomationReceipt data = JsonUtility.FromJson<WbbAutomationReceipt>(File.ReadAllText(last, Encoding.UTF8));
                if (data == null)
                    return;
                LastReceiptPath = last;
                bool unfinished = data.state == WbbAutomationState.Preparing.ToString() || data.state == WbbAutomationState.Running.ToString();
                if (pending.Length > 0 && unfinished && data.requestId == pending)
                {
                    data.state = WbbAutomationState.Failed.ToString();
                    data.finishedIso = WbbUtil.NowIso();
                    data.error = "Interrupted: Unity reloaded scripts before the batch finished. Items without an output file were not built; check History for what was.";
                    WriteReceiptFile(last, data);
                    SessionState.EraseString(PendingKey);
                }

                if (data.state == WbbAutomationState.Finished.ToString())
                    State = WbbAutomationState.Finished;
                else if (data.state == WbbAutomationState.Failed.ToString())
                    State = WbbAutomationState.Failed;
                LastError = data.error ?? "";
            }
            catch (System.Exception e)
            {
                WbbUtil.LogWarning("Could not restore the automation state: " + e.Message);
            }
        }
    }
}
