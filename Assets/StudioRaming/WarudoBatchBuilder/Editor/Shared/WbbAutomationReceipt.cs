using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace StudioRaming.WarudoBatchBuilder
{
    // The machine-readable result of one WbbAutomation request, written as JSON when the batch ends. Plain serializable
    // fields (no Unity types) so UnityEngine.JsonUtility reads and writes it and an offline check can compile this file alone.
    // Times are local, in the same "yyyy-MM-dd HH:mm:ss" form as the History records.
    [System.Serializable]
    public class WbbAutomationReceipt
    {
        public string requestId = "";
        public string startedIso = "";
        public string finishedIso = "";
        // Preparing, Running, Finished or Failed (WbbAutomationState). Finished means the batch ran to its end; read each
        // item's status for what was built. Failed means it did not start or was stopped (cancel, script reload, Play Mode).
        public string state = "Preparing";
        public string error = "";
        public string modMateVersion = "";
        public string unityVersion = "";
        // The editor process that wrote the receipt. A receipt that still says Preparing or Running while that process is
        // gone belongs to an editor that closed or crashed mid-batch.
        public int editorPid;
        // The WARUDO StreamingAssets folder the batch used, and where it came from: "a" output folder, "b" WARUDO folder
        // setting, "c" Steam (the letters of WbbWarudoLocator.ResolveForOutput). Empty before the batch starts.
        public string warudoStreamingAssets = "";
        public string warudoSource = "";
        public List<WbbAutomationReceiptItem> items = new List<WbbAutomationReceiptItem>();
    }

    [System.Serializable]
    public class WbbAutomationReceiptItem
    {
        public string prefabPath = "";
        public string modName = "";
        public string exportType = "";
        // WbbBuildStatus name: Success, Failed, Canceled, Skipped, or Pending when the batch ended before the item ran.
        public string status = "Pending";
        public string message = "";
        public string outputFilePath = "";
        public long outputSizeBytes;
        // Lower-case hex, empty when there is no output file.
        public string sha256 = "";
        public double durationSec;
    }

    public static class WbbAutomationHash
    {
        // The SHA-256 of a file as lower-case hex, or "" when the path is empty, the file is missing or it cannot be read.
        public static string Sha256File(string path)
        {
            if (string.IsNullOrEmpty(path))
                return "";
            try
            {
                if (!File.Exists(path))
                    return "";
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(stream);
                    var sb = new StringBuilder(hash.Length * 2);
                    for (int i = 0; i < hash.Length; i++)
                        sb.Append(hash[i].ToString("x2"));
                    return sb.ToString();
                }
            }
            catch (System.Exception)
            {
                return "";
            }
        }
    }
}
