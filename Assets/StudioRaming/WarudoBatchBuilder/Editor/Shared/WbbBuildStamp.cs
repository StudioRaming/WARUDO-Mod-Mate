using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace StudioRaming.WarudoBatchBuilder
{
    // The build stamp of a built .warudo: the name of the temporary folder Mod Mate built it from
    // ("_WBB_Temp_do_not_edit_20261219-060114_1662"). UMod stores the asset paths of the mod in the small
    // sharedassets.meta entry of the archive, so the stamp can be read back from the file and compared with what WARUDO's
    // log says it loaded (WbbWarudoLog). Pure data and System.IO only, so tools/warudo-log-check compiles it.
    public static class WbbBuildStamp
    {
        public const string Prefix = "_WBB_Temp_do_not_edit_";
        private const string MetaEntry = "sharedassets.meta";
        // The entry is a few hundred bytes; a bigger one is not what this reads.
        private const long MaxMetaBytes = 1024L * 1024L;
        private static readonly Regex StampInText = new Regex(Prefix + @"[^/\\\s""\u0000-\u001f]+", RegexOptions.Compiled);

        // Empty when the file has no stamp (not built by Mod Mate, an older layout, not an archive) or cannot be read.
        //
        // The archive is read by hand because the .warudo files UMod writes carry a few bytes before the first entry, so the
        // offsets in the central directory are off by that prefix; Mono's ZipArchive (the Unity editor) refuses such a file
        // although it is a valid archive to every other reader. The central directory is found from the end of the file
        // and its recorded offsets are corrected by the gap.
        public static string Read(string path)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    byte[] data = ReadEntry(stream, MetaEntry);
                    return data == null ? "" : Find(Encoding.UTF8.GetString(data));
                }
            }
            catch (Exception)
            {
                return "";
            }
        }

        private const uint EndOfDirectory = 0x06054b50;
        private const uint DirectoryEntry = 0x02014b50;
        private const uint LocalEntry = 0x04034b50;
        private const int MaxTailBytes = 22 + 65535;

        // Null when the archive has no such entry or it is not a plain stored or deflated entry of reasonable size.
        private static byte[] ReadEntry(FileStream stream, string name)
        {
            long length = stream.Length;
            int tailLength = (int)Math.Min(length, MaxTailBytes);
            var tail = new byte[tailLength];
            stream.Seek(length - tailLength, SeekOrigin.Begin);
            ReadFully(stream, tail, tailLength);
            int eocd = -1;
            for (int i = tailLength - 22; i >= 0; i--)
            {
                if (U32(tail, i) == EndOfDirectory)
                {
                    eocd = i;
                    break;
                }
            }

            if (eocd < 0)
                return null;
            int entries = U16(tail, eocd + 10);
            long directorySize = U32(tail, eocd + 12);
            long recordedOffset = U32(tail, eocd + 16);
            long eocdPosition = length - tailLength + eocd;
            long directoryStart = eocdPosition - directorySize;
            if (directoryStart < 0 || directorySize > 4L * 1024L * 1024L)
                return null;
            long prefix = directoryStart - recordedOffset;
            var directory = new byte[directorySize];
            stream.Seek(directoryStart, SeekOrigin.Begin);
            ReadFully(stream, directory, directory.Length);
            int at = 0;
            for (int n = 0; n < entries && at + 46 <= directory.Length; n++)
            {
                if (U32(directory, at) != DirectoryEntry)
                    return null;
                int method = U16(directory, at + 10);
                long compressed = U32(directory, at + 20);
                long size = U32(directory, at + 24);
                int nameLength = U16(directory, at + 28);
                int extraLength = U16(directory, at + 30);
                int commentLength = U16(directory, at + 32);
                long localOffset = U32(directory, at + 42);
                if (at + 46 + nameLength > directory.Length)
                    return null;
                string entryName = Encoding.UTF8.GetString(directory, at + 46, nameLength);
                at += 46 + nameLength + extraLength + commentLength;
                if (!string.Equals(entryName, name, StringComparison.Ordinal))
                    continue;
                if (size > MaxMetaBytes || compressed > MaxMetaBytes || (method != 0 && method != 8))
                    return null;
                var local = new byte[30];
                stream.Seek(localOffset + prefix, SeekOrigin.Begin);
                if (ReadFully(stream, local, 30) < 30 || U32(local, 0) != LocalEntry)
                    return null;
                stream.Seek(localOffset + prefix + 30 + U16(local, 26) + U16(local, 28), SeekOrigin.Begin);
                var packed = new byte[compressed];
                if (ReadFully(stream, packed, packed.Length) < packed.Length)
                    return null;
                if (method == 0)
                    return packed;
                using (var inflate = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress))
                using (var result = new MemoryStream())
                {
                    inflate.CopyTo(result);
                    return result.ToArray();
                }
            }

            return null;
        }

        private static int ReadFully(Stream stream, byte[] buffer, int count)
        {
            int filled = 0;
            while (filled < count)
            {
                int got = stream.Read(buffer, filled, count - filled);
                if (got <= 0)
                    break;
                filled += got;
            }

            return filled;
        }

        private static int U16(byte[] b, int at)
        {
            return b[at] | (b[at + 1] << 8);
        }

        private static uint U32(byte[] b, int at)
        {
            return (uint)(b[at] | (b[at + 1] << 8) | (b[at + 2] << 16) | (b[at + 3] << 24));
        }

        public static string Find(string text)
        {
            if (string.IsNullOrEmpty(text))
                return "";
            Match m = StampInText.Match(text);
            return m.Success ? m.Value : "";
        }
    }
}
