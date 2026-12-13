using UnityEditor;
using UnityEngine;

namespace StudioRaming.WarudoBatchBuilder
{
    // The Build tab's "which WARUDO is used" line and the dropdown that picks one of the Steam candidates. Everything it shows
    // comes from WbbWarudoPipeline.Folder, which the pipeline's worker thread fills; nothing here checks a folder, because
    // a folder check in OnGUI once froze this tab (see WbbWarudoPipeline).
    public partial class WbbBuildSection
    {
        private WbbWarudoPipeline.FolderInfo warudoFolder = WbbWarudoPipeline.FolderInfo.None;
        private bool warudoFolderLayout;
        private bool warudoFolderMenuLayout;
        private bool warudoFolderLeftoverLayout;
        private int warudoFolderLangVersion = -1;
        private readonly GUIContent warudoFolderContent = new GUIContent();
        private readonly GUIContent warudoFolderMenuContent = new GUIContent();
        private string warudoFolderLeftoverText = "";
        private GUIStyle warudoFolderWarnStyle;

        // True when the cached folder text has to be made again: the worker found another folder, or the language changed.
        private bool WarudoFolderChanged()
        {
            return !WbbWarudoPipeline.Folder.SameAs(warudoFolder) || warudoFolderLangVersion != WbbLang.Version;
        }

        private void RefreshWarudoFolder()
        {
            warudoFolder = WbbWarudoPipeline.Folder;
            warudoFolderLangVersion = WbbLang.Version;
            string root = warudoFolder.root;
            string source;
            switch (warudoFolder.source)
            {
                case "a":
                    source = L("Warudo.SourceOutput");
                    break;
                case "b":
                    source = L("Warudo.SourceSetting");
                    break;
                default:
                    source = L("Warudo.SourceSteam");
                    break;
            }

            warudoFolderContent.text = L("Warudo.FolderLine", root, source);
            warudoFolderContent.tooltip = root;
            warudoFolderMenuContent.text = L("Warudo.FolderChange");
            warudoFolderMenuContent.tooltip = L("Warudo.FolderChange.tip");
            warudoFolderLeftoverText = root.Length > 0 && !warudoFolder.hasManaged ? L("Warudo.LeftoverWarn") : "";
            // More than one install to choose from, or a leftover that could be mistaken for one.
            bool leftover = false;
            for (int i = 0; i < warudoFolder.candidates.Count; i++)
            {
                if (!warudoFolder.candidates[i].hasManaged)
                    leftover = true;
            }

            warudoFolderMenuLayout = warudoFolder.candidates.Count > 1 || leftover;
        }

        private void DrawWarudoFolderLine()
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(warudoFolderContent, midMini, GUILayout.MinWidth(WbbSize.TextMinWidth));
            GUILayout.FlexibleSpace();
            if (warudoFolderMenuLayout && WbbStyles.MiniButton(warudoFolderMenuContent, GUILayout.ExpandWidth(false)))
                OpenWarudoFolderMenu();
            EditorGUILayout.EndHorizontal();
            if (warudoFolderLeftoverLayout)
            {
                if (warudoFolderWarnStyle == null)
                {
                    warudoFolderWarnStyle = new GUIStyle(WbbStyles.MiniInfo);
                    warudoFolderWarnStyle.wordWrap = true;
                }

                warudoFolderWarnStyle.normal.textColor = WbbStyles.Warning;
                GUILayout.Label(warudoFolderLeftoverText, warudoFolderWarnStyle);
            }
        }

        private void OpenWarudoFolderMenu()
        {
            var menu = new GenericMenu();
            string setting = WbbPrefs.GetString(WbbWarudoLocator.RootPrefKey, "");
            menu.AddItem(LC("Warudo.AutoSteam"), setting.Length == 0, delegate { SetWarudoFolderSetting(""); });
            menu.AddSeparator("");
            var candidates = warudoFolder.candidates;
            for (int i = 0; i < candidates.Count; i++)
            {
                WbbWarudoLocator.SteamCandidate candidate = candidates[i];
                // GenericMenu reads "/" as a submenu, so the path is shown with backslashes.
                string label = candidate.streamingAssets.Replace('/', '\\');
                if (!candidate.hasManaged)
                {
                    menu.AddDisabledItem(new GUIContent(label + "  (" + L("Warudo.Leftover") + ")"));
                    continue;
                }

                string root = candidate.streamingAssets;
                bool active = string.Equals(WbbUtil.NormalizePath(setting), root, System.StringComparison.OrdinalIgnoreCase);
                menu.AddItem(new GUIContent(label), active, delegate { SetWarudoFolderSetting(root); });
            }

            menu.ShowAsContext();
        }

        // Writes the per-project "WARUDO folder" setting ("" returns to Steam) and makes the next look start from the disk.
        private void SetWarudoFolderSetting(string streamingAssets)
        {
            WbbPrefs.SetString(WbbWarudoLocator.RootPrefKey, streamingAssets);
            WbbWarudoLocator.Invalidate();
            preflightDirty = true;
            RequestRepaint();
        }
    }
}
