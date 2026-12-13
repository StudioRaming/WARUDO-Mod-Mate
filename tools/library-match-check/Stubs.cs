// Stubs for the members WbbRecordMatch.cs uses from the rest of Mod Mate, so the product file compiles and runs here
// without Unity. ToAbsolutePath mirrors the real one: "Assets/..." resolves under the project's Assets folder.
namespace StudioRaming.WarudoBatchBuilder
{
    public enum WbbExportType
    {
        Prop = 0,
        Character = 1,
        Environment = 2,
    }

    public enum WbbBuildStatus
    {
        Pending = 0,
        Running = 1,
        Success = 2,
        Failed = 3,
        Canceled = 4,
        Skipped = 5,
    }

    public class WbbRecord
    {
        public string id = "";
        public string startedIso = "";
        public string modName = "";
        public int exportType = (int)WbbExportType.Prop;
        public string outputFilePath = "";
        public int status = (int)WbbBuildStatus.Pending;
    }

    public static class WbbUtil
    {
        public const string ProjectAssets = "D:/Proj/Assets";

        public static string NormalizePath(string path)
        {
            if (string.IsNullOrEmpty(path))
                return "";
            return path.Replace('\\', '/').TrimEnd('/');
        }

        public static string ToAbsolutePath(string assetPath)
        {
            string p = NormalizePath(assetPath);
            if (p.StartsWith("Assets/"))
                return ProjectAssets + p.Substring("Assets".Length);
            return p;
        }
    }
}
