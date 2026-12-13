// Stubs for the members WbbWarudoLocator.cs uses from the rest of Mod Mate, so the product file compiles and runs here
// without Unity: the path helper, the warning log, the per-project setting store and the batch state.
namespace StudioRaming.WarudoBatchBuilder
{
    public enum WbbExportType
    {
        Prop = 0,
        Character = 1,
        Environment = 2,
    }

    public static class WbbUtil
    {
        public const string PrefPrefix = "StudioRaming.WarudoBatchBuilder.";
        public static int Warnings;

        public static string NormalizePath(string path)
        {
            if (string.IsNullOrEmpty(path))
                return "";
            return path.Replace('\\', '/').TrimEnd('/');
        }

        public static void LogWarning(string message)
        {
            Warnings++;
            System.Console.WriteLine("  warning: " + message);
        }
    }

    public static class WbbPrefs
    {
        public static string Root = "";

        public static string GetString(string key, string fallback)
        {
            return key == WbbWarudoLocator.RootPrefKey ? Root : fallback;
        }
    }

    public static class WbbBuildRunner
    {
        public static bool AnyRunning;
    }
}
