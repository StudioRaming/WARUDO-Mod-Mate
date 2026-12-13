using System.Collections.Generic;
using UnityEditor;

namespace StudioRaming.WarudoBatchBuilder
{
    // Signature of a prefab and everything it depends on, built from the AssetDatabase dependency hashes.
    // Costs one dependency walk per prefab, so call it from a build step or a progress loop, never per redraw.
    public static class WbbContentSignature
    {
        public static string Compute(string prefabPath)
        {
            if (string.IsNullOrEmpty(prefabPath))
                return "";
            try
            {
                string self = WbbUtil.NormalizePath(prefabPath);
                string[] deps = AssetDatabase.GetDependencies(prefabPath, true);
                var pairs = new List<KeyValuePair<string, string>>(deps.Length + 1);
                bool selfSeen = false;
                for (int i = 0; i < deps.Length; i++)
                {
                    string path = WbbUtil.NormalizePath(deps[i]);
                    if (string.Equals(path, self, System.StringComparison.Ordinal))
                        selfSeen = true;
                    pairs.Add(new KeyValuePair<string, string>(path, AssetDatabase.GetAssetDependencyHash(deps[i]).ToString()));
                }

                if (!selfSeen)
                    pairs.Add(new KeyValuePair<string, string>(self, AssetDatabase.GetAssetDependencyHash(prefabPath).ToString()));
                return WbbChangeRule.Combine(pairs);
            }
            catch (System.Exception e)
            {
                WbbUtil.LogWarning("Could not compute the content signature of " + prefabPath + ": " + e.Message);
                return "";
            }
        }
    }
}
