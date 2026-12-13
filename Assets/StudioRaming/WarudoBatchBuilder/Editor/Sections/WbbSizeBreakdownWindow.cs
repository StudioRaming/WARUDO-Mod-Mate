using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;

namespace StudioRaming.WarudoBatchBuilder
{
    // Lists the largest source assets (textures, meshes, animation and audio clips) a prefab depends on.
    // The numbers are Unity's in-editor memory size of the source assets, an estimate that does not equal the compressed size inside the .warudo.
    public class WbbSizeBreakdownWindow : EditorWindow
    {
        private const int TopCount = 20;
        private class Entry
        {
            public string path = "";
            public long bytes;
            public string kinds = "";
        }

        private readonly List<Entry> top = new List<Entry>();
        private string prefabPath = "";
        private string modName = "";
        private long totalBytes;
        private int assetCount;
        private bool canceled;
        private Vector2 scroll;
        private GUIStyle rightMini;
        private GUIStyle leftMini;
        private bool stylesDark;
        private static string L(string key, params object[] args)
        {
            return WbbLang.T(key, args);
        }

        public static void Open(string prefabPath, string modName)
        {
            if (string.IsNullOrEmpty(prefabPath))
                return;
            var window = CreateInstance<WbbSizeBreakdownWindow>();
            window.prefabPath = prefabPath;
            window.modName = modName ?? "";
            window.titleContent = new GUIContent(L("History.SizeBreakdown.Title"));
            window.minSize = new Vector2(420f, 300f);
            window.Compute();
            window.ShowUtility();
        }

        // On demand only: loads every texture, mesh and clip the prefab depends on, so a progress bar with Cancel stays up.
        private void Compute()
        {
            top.Clear();
            totalBytes = 0L;
            assetCount = 0;
            canceled = false;
            var all = new List<Entry>();
            string title = L("History.SizeBreakdown.Title");
            try
            {
                string[] deps = AssetDatabase.GetDependencies(prefabPath, true);
                for (int i = 0; i < deps.Length; i++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar(title, deps[i], (float)i / deps.Length))
                    {
                        canceled = true;
                        break;
                    }

                    if (IsSkippedExtension(deps[i]))
                        continue;
                    Entry entry = Measure(deps[i]);
                    if (entry != null)
                        all.Add(entry);
                }
            }
            catch (System.Exception e)
            {
                WbbUtil.LogWarning("Size breakdown failed for " + prefabPath + ": " + e.Message);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            all.Sort(delegate (Entry a, Entry b)
            {
                return b.bytes.CompareTo(a.bytes);
            });
            assetCount = all.Count;
            for (int i = 0; i < all.Count; i++)
            {
                totalBytes += all[i].bytes;
                if (i < TopCount)
                    top.Add(all[i]);
            }
        }

        // Code, shaders, materials, prefabs and scenes hold none of the four kinds; skipping them saves loading them.
        private static bool IsSkippedExtension(string path)
        {
            string p = path.ToLowerInvariant();
            return p.EndsWith(".cs") || p.EndsWith(".dll") || p.EndsWith(".prefab") || p.EndsWith(".mat") || p.EndsWith(".shader") || p.EndsWith(".cginc") || p.EndsWith(".hlsl") || p.EndsWith(".unity") || p.EndsWith(".controller") || p.EndsWith(".overridecontroller") || p.EndsWith(".asmdef");
        }

        private static Entry Measure(string path)
        {
            Object[] objects = AssetDatabase.LoadAllAssetsAtPath(path);
            if (objects == null || objects.Length == 0)
                return null;
            long bytes = 0L;
            bool texture = false;
            bool mesh = false;
            bool clip = false;
            bool audio = false;
            for (int i = 0; i < objects.Length; i++)
            {
                Object o = objects[i];
                if (o == null)
                    continue;
                if (o is Texture)
                    texture = true;
                else if (o is Mesh)
                    mesh = true;
                else if (o is AnimationClip)
                    clip = true;
                else if (o is AudioClip)
                    audio = true;
                else
                    continue;
                bytes += Profiler.GetRuntimeMemorySizeLong(o);
            }

            if (bytes <= 0L)
                return null;
            var kinds = new List<string>();
            if (texture)
                kinds.Add(L("History.SizeBreakdown.KindTexture"));
            if (mesh)
                kinds.Add(L("History.SizeBreakdown.KindMesh"));
            if (clip)
                kinds.Add(L("History.SizeBreakdown.KindAnimation"));
            if (audio)
                kinds.Add(L("History.SizeBreakdown.KindAudio"));
            return new Entry
            {
                path = path,
                bytes = bytes,
                kinds = string.Join(", ", kinds.ToArray())
            };
        }

        private void EnsureStyles()
        {
            bool dark = EditorGUIUtility.isProSkin;
            if (rightMini != null && leftMini != null && stylesDark == dark)
                return;
            stylesDark = dark;
            rightMini = new GUIStyle(WbbStyles.Caption)
            {
                alignment = TextAnchor.MiddleRight
            };
            leftMini = new GUIStyle(WbbStyles.Caption)
            {
                alignment = TextAnchor.MiddleLeft
            };
        }

        private void OnGUI()
        {
            EnsureStyles();
            WbbStyles.WindowBackground(this);
            WbbStyles.BeginWindowBody();
            GUILayout.Label(L("History.SizeBreakdown.Header", string.IsNullOrEmpty(modName) ? prefabPath : modName), WbbStyles.CardTitle);
            WbbStyles.StatusLine(L("History.SizeBreakdown.Note"), MessageType.Info);
            if (canceled)
                WbbStyles.StatusLine(L("History.SizeBreakdown.Canceled"), MessageType.Warning);
            if (top.Count == 0)
            {
                GUILayout.Label(L("History.SizeBreakdown.Empty"), WbbStyles.BodyText);
            }
            else
            {
                GUILayout.Label(L("History.SizeBreakdown.Total", assetCount, WbbUtil.FormatSize(totalBytes), top.Count), WbbStyles.BodyText);
                scroll = EditorGUILayout.BeginScrollView(scroll);
                for (int i = 0; i < top.Count; i++)
                    DrawEntry(top[i]);
                EditorGUILayout.EndScrollView();
            }

            WbbStyles.EndWindowBody();
        }

        private void DrawEntry(Entry entry)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(WbbUtil.FormatSize(entry.bytes), rightMini, GUILayout.Width(WbbSize.History.ColSize + WbbSize.SpaceSmall));
            GUILayout.Label(new GUIContent(entry.path, entry.path + "\n" + entry.kinds), leftMini, GUILayout.ExpandWidth(true));
            GUILayout.Label(entry.kinds, leftMini, GUILayout.Width(WbbSize.History.ColAuthor));
            if (WbbStyles.MiniButton(new GUIContent(L("Common.Ping"))))
            {
                Object asset = AssetDatabase.LoadAssetAtPath<Object>(entry.path);
                if (asset != null)
                {
                    Selection.activeObject = asset;
                    EditorGUIUtility.PingObject(asset);
                }
            }

            EditorGUILayout.EndHorizontal();
        }
    }
}
