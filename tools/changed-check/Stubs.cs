// Stubs for what WbbModels.cs and WbbSizeRule.cs use from the rest of Mod Mate and Unity, so the product files compile and
// run here without Unity. FormatSize is a copy of WbbUtil.FormatSize (the size format the History tab already uses).
namespace UnityEngine
{
    public class Object
    {
    }

    public class Texture2D : Object
    {
    }
}

namespace StudioRaming.WarudoBatchBuilder
{
    public static class WbbUtil
    {
        public static string FormatSize(long bytes)
        {
            if (bytes <= 0L)
                return "0 B";
            if (bytes < 1024L)
                return bytes + " B";
            double kb = bytes / 1024d;
            if (kb < 1024d)
                return kb.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " KB";
            double mb = kb / 1024d;
            if (mb < 1024d)
                return mb.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " MB";
            double gb = mb / 1024d;
            return gb.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " GB";
        }
    }
}
