using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace StudioRaming.WarudoBatchBuilder
{
    // The rule behind "Select changed", kept free of Unity so tools/changed-check can run it offline.
    public static class WbbChangeRule
    {
        // Bump the prefix if the way the signature is built ever changes, so old records read as changed instead of equal.
        public const string SignaturePrefix = "d1:";

        // pathHashes: every asset the prefab depends on (including itself) with its AssetDatabase dependency hash text.
        // Sorted ordinally here, so the caller's order never changes the result.
        public static string Combine(IList<KeyValuePair<string, string>> pathHashes)
        {
            if (pathHashes == null || pathHashes.Count == 0)
                return "";
            var sorted = new List<KeyValuePair<string, string>>(pathHashes);
            sorted.Sort(delegate (KeyValuePair<string, string> a, KeyValuePair<string, string> b)
            {
                return string.CompareOrdinal(a.Key, b.Key);
            });
            var sb = new StringBuilder();
            for (int i = 0; i < sorted.Count; i++)
                sb.Append(sorted[i].Key).Append('\n').Append(sorted[i].Value).Append('\n');
            using (SHA1 sha = SHA1.Create())
            {
                byte[] hash = sha.ComputeHash(new UTF8Encoding(false).GetBytes(sb.ToString()));
                var hex = new StringBuilder(SignaturePrefix, SignaturePrefix.Length + hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    hex.Append(hash[i].ToString("x2"));
                return hex.ToString();
            }
        }

        // The newest successful record of this prefab for this export type, whatever order the list is in; null when there is none.
        public static WbbRecord NewestSuccess(IList<WbbRecord> records, string prefabGuid, int exportType)
        {
            if (records == null || string.IsNullOrEmpty(prefabGuid))
                return null;
            WbbRecord best = null;
            for (int i = 0; i < records.Count; i++)
            {
                WbbRecord r = records[i];
                if (r == null || r.status != (int)WbbBuildStatus.Success || r.exportType != exportType)
                    continue;
                if (!string.Equals(r.prefabGuid, prefabGuid, StringComparison.Ordinal))
                    continue;
                if (best == null || IsNewer(r, best))
                    best = r;
            }

            return best;
        }

        private static bool IsNewer(WbbRecord a, WbbRecord b)
        {
            int cmp = string.CompareOrdinal(a.startedIso ?? "", b.startedIso ?? "");
            if (cmp != 0)
                return cmp > 0;
            return string.CompareOrdinal(a.id ?? "", b.id ?? "") > 0;
        }

        // True when the prefab needs a new build: no successful build, its output file is gone, its signature differs, or the
        // settings the next build would use (version, author, output folder) differ from the ones that record was built with.
        // A record from before signatures existed, or a signature that could not be computed, cannot prove "unchanged".
        public static bool IsChanged(string currentSignature, WbbRecord newestSuccess, bool outputExists, string currentVersion, string currentAuthor, string currentOutputDirectory)
        {
            if (newestSuccess == null || !outputExists)
                return true;
            if (string.IsNullOrEmpty(currentSignature) || string.IsNullOrEmpty(newestSuccess.contentSignature))
                return true;
            if (!string.Equals(currentSignature, newestSuccess.contentSignature, StringComparison.Ordinal))
                return true;
            if (!string.Equals(Trimmed(currentVersion), Trimmed(newestSuccess.modVersion), StringComparison.Ordinal))
                return true;
            if (!string.Equals(Trimmed(currentAuthor), Trimmed(newestSuccess.modAuthor), StringComparison.Ordinal))
                return true;
            return !string.Equals(FolderKey(currentOutputDirectory), FolderKey(newestSuccess.outputDirectory), StringComparison.OrdinalIgnoreCase);
        }

        private static string Trimmed(string value)
        {
            return value == null ? "" : value.Trim();
        }

        private static string FolderKey(string path)
        {
            return string.IsNullOrEmpty(path) ? "" : path.Replace('\\', '/').Trim().TrimEnd('/');
        }
    }
}
