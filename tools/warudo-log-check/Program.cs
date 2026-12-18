// Offline check of how a Mod Mate build is matched against WARUDO's Player.log (WbbWarudoLog.Parse.cs and WbbBuildStamp.cs,
// the product files, no Unity types).
//
// fixtures/Player-0.15.3-trimmed.log is a real WARUDO 0.15.3 Player.log (adds of a prop and characters built by Mod Mate,
// a scene close and reopen, two hot reloads), cut to the lines after the first add and with nothing else changed.
// fixtures/sharedassets.meta is the real archive entry of a Mod Mate build. Everything else here is made up.
//
// Run from the repo root:  dotnet run --project tools/warudo-log-check
// Exit code 1 on any mismatch.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using StudioRaming.WarudoBatchBuilder;

static class Program
{
    static int run;
    static int passed;
    static bool anyMismatch;

    // The three Mod Mate build folders that appear in the real log.
    const string PropFirst = "_WBB_Temp_do_not_edit_20261219-060114_1662";
    const string PropReplaced = "_WBB_Temp_do_not_edit_20261219-054851_2927";
    const string CharBuild = "_WBB_Temp_do_not_edit_20261219-061945_6036";
    // A build that never reached the log (the real archive fixture).
    const string NeverLoaded = "_WBB_Temp_do_not_edit_20261219-060254_7251";

    const string PropPath = "Props/zz-wbb013-prop.warudo";
    const string CharA = "Characters/zz-wbb013-charA.warudo";
    const string CharB = "Characters/zz-wbb013-charB.warudo";

    static string Lines(params string[] lines)
    {
        return string.Join("\n", lines) + "\n";
    }

    static string Fixture(string name)
    {
        // Next to the exe (dotnet run copies them), else under the current folder (csc builds run from the tool folder or the repo root).
        foreach (string root in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory(), Path.Combine(Directory.GetCurrentDirectory(), "tools", "warudo-log-check") })
        {
            string candidate = Path.Combine(root, "fixtures", name);
            if (File.Exists(candidate))
                return candidate;
        }

        return Path.Combine(AppContext.BaseDirectory, "fixtures", name);
    }

    static string Assets(string stamp)
    {
        return "Found assets\n\tAssets/" + stamp + "/Build/Prop.prefab";
    }

    static string Filler(int n)
    {
        return string.Join("\n", Enumerable.Repeat("Checking path access for something", n));
    }

    static int Main()
    {
        Console.WriteLine("case | expected | actual");

        // The real log. Mod Mate builds are the only _WBB_Temp names; the MingToon build folder is not one of them.
        string real = File.ReadAllText(Fixture("Player-0.15.3-trimmed.log"), Encoding.UTF8);
        WbbWarudoParsed log = WbbWarudoLog.Parse(real);
        Check("(a1) real log: build stamps", string.Join(",", new[] { CharBuild, PropFirst, PropReplaced }.OrderBy(x => x, StringComparer.Ordinal)), string.Join(",", log.builds.OrderBy(x => x, StringComparer.Ordinal)));
        Check("(a2) real log: the two hot reloads tie a file to a build", "Characters/zz-wbb013-charB.warudo=" + CharBuild + ";Props/zz-wbb013-prop.warudo=" + PropReplaced,
            string.Join(";", log.fileBuilds.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + "=" + string.Join("+", kv.Value))));
        // The six cases of the live check, each as the Mod list sees it (filesWithStamp: files in the list with that stamp).
        Check("(b1) prop added, its build is in the log, one file has it: opened", "Opened", WbbWarudoLog.Judge(log, "Props/other-name.warudo", PropFirst, 1).ToString());
        Check("(b2) character A added; A and B share one build run, log names no file for A: same run", "SameRun", WbbWarudoLog.Judge(log, CharA, CharBuild, 2).ToString());
        Check("(b3) character B hot reloaded, the reload line ties B to the build: opened", "Opened", WbbWarudoLog.Judge(log, CharB, CharBuild, 2).ToString());
        Check("(b4) file whose build never reached the log: no evidence", "NoEvidence", WbbWarudoLog.Judge(log, "Characters/zz-wbb013-neverloaded.warudo", NeverLoaded, 1).ToString());
        Check("(b5) prop file rewritten and hot reloaded: its new build is tied to its path", "Opened", WbbWarudoLog.Judge(log, PropPath, PropReplaced, 2).ToString());
        Check("(b6) the prop's older build was unloaded and reloaded; 2 listed files share it and the path is tied to another build: same run", "SameRun", WbbWarudoLog.Judge(log, PropPath, PropFirst, 2).ToString());
        Check("(b7) file with no build stamp (not built by Mod Mate): no evidence", "NoEvidence", WbbWarudoLog.Judge(log, PropPath, "", 1).ToString());
        Check("(b8) no log read: no evidence", "NoEvidence", WbbWarudoLog.Judge(null, PropPath, PropFirst, 1).ToString());
        // The old signals alone must not give a state: an unload line names the file but no build, and 'Unloaded' is in the real log for the prop.
        Check("(b9) unload line of the file is not evidence of a build", "NoEvidence", WbbWarudoLog.Judge(log, PropPath, "_WBB_Temp_do_not_edit_20200101-000000_1", 1).ToString());

        // Hot reload tie: needs the reference line, the Reloading line, and the asset line within the window.
        string refProp = "[LocalResourceMonitor] Checking references to prop://data/Props/Hat_Red.warudo";
        string reloadHat = "[LocalResourceMonitor] Reloading asset: hat (id)";
        var c1 = WbbWarudoLog.Parse(Lines(refProp, reloadHat, "Unloaded ModHost<Hat> at file:///D:/S/Warudo_Data/StreamingAssets/Props/Hat_Red.warudo", Assets(PropFirst)));
        Check("(c1) reference + reload + assets: tied", PropFirst, string.Join("+", c1.fileBuilds["Props/Hat_Red.warudo"]));
        var c2 = WbbWarudoLog.Parse(Lines(refProp, Assets(PropFirst)));
        Check("(c2) reference line alone (the old marker) ties nothing, build still seen", "0 1", c2.fileBuilds.Count + " " + c2.builds.Count);
        var c3 = WbbWarudoLog.Parse(Lines(refProp, reloadHat, Filler(150), Assets(PropFirst)));
        Check("(c3) asset line far after the reload (more than 100 lines): not tied", "0 1", c3.fileBuilds.Count + " " + c3.builds.Count);
        var c4 = WbbWarudoLog.Parse(Lines(reloadHat, Assets(PropFirst)));
        Check("(c4) reload line without a reference line: not tied", "0 1", c4.fileBuilds.Count + " " + c4.builds.Count);
        var c5 = WbbWarudoLog.Parse(Lines(refProp, reloadHat, Assets(PropFirst), Assets(CharBuild)));
        Check("(c5) only the first asset line after a reload is tied to the file", PropFirst, string.Join("+", c5.fileBuilds["Props/Hat_Red.warudo"]));
        var c6 = WbbWarudoLog.Parse(Lines("[LocalResourceMonitor] Checking references to prop://data/Props/My%20Hat%25.warudo", reloadHat, Assets(PropFirst)));
        Check("(c6) escaped path is unescaped", "Props/My Hat%.warudo", c6.fileBuilds.Keys.Single());
        var c7 = WbbWarudoLog.Parse(Lines("[LocalResourceMonitor] Checking references to prop://data/Props/100%.warudo", reloadHat, Assets(PropFirst)));
        Check("(c7) a '%' that is not an escape stays", "Props/100%.warudo", c7.fileBuilds.Keys.Single());
        var c8 = WbbWarudoLog.Parse(Lines(refProp, reloadHat, Assets(PropFirst)));
        Check("(c8) path lookup ignores case and a leading slash", "Opened", WbbWarudoLog.Judge(c8, "\\props\\hat_red.warudo", PropFirst, 3).ToString());

        // Build names in the log.
        var d1 = WbbWarudoLog.Parse(Lines("Found assets", "\tAssets/_MingToon_WarudoBuild_aaac799e/Character.prefab", "Assets/_WBB_Temp_do_not_edit_QB_101530_5021/Prop.prefab"));
        Check("(d1) quick build name counts, other tools' build folders do not", "_WBB_Temp_do_not_edit_QB_101530_5021", string.Join(",", d1.builds));
        var d2 = WbbWarudoLog.Parse("Assets/" + PropFirst + "/Build/Prop.prefab\r\nAssets/" + CharBuild + "\\Build\\Character.prefab\r\n");
        Check("(d2) CRLF and backslashes", "2", d2.builds.Count.ToString());
        Check("(d3) empty and null text", "0 0", WbbWarudoLog.Parse("").builds.Count + " " + WbbWarudoLog.Parse(null).builds.Count);
        var d4 = WbbWarudoLog.Parse(Lines("log mentions " + PropFirst + " without an Assets path"));
        Check("(d4) the name alone, not as an asset path, is not a build line", "0", d4.builds.Count.ToString());

        // The stamp inside a built file.
        string meta = Fixture("sharedassets.meta");
        Check("(e1) stamp in the real archive entry", NeverLoaded, WbbBuildStamp.Find(Encoding.UTF8.GetString(File.ReadAllBytes(meta))));
        string dir = Path.Combine(Path.GetTempPath(), "warudo-log-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string good = Path.Combine(dir, "good.warudo");
            MakeZip(good, new[] { new[] { "modinfo.dat", "UMOD" }, new[] { "sharedassets.meta", Encoding.UTF8.GetString(File.ReadAllBytes(meta)) } });
            Check("(e2) stamp read from a .warudo archive", NeverLoaded, WbbBuildStamp.Read(good));
            string noMeta = Path.Combine(dir, "nometa.warudo");
            MakeZip(noMeta, new[] { new[] { "modinfo.dat", "UMOD" } });
            Check("(e3) archive without the entry: empty", "", WbbBuildStamp.Read(noMeta));
            string noStamp = Path.Combine(dir, "nostamp.warudo");
            MakeZip(noStamp, new[] { new[] { "sharedassets.meta", "Assets/SomeFolder/Prop.prefab" } });
            Check("(e4) entry without a Mod Mate folder name: empty", "", WbbBuildStamp.Read(noStamp));
            string notZip = Path.Combine(dir, "notzip.warudo");
            File.WriteAllText(notZip, "not an archive");
            Check("(e5) not an archive: empty", "", WbbBuildStamp.Read(notZip));
            Check("(e6) missing file: empty", "", WbbBuildStamp.Read(Path.Combine(dir, "missing.warudo")));
            // WARUDO keeps the file open while it runs; a reader must not need exclusive access.
            using (new FileStream(good, FileMode.Open, FileAccess.Read, FileShare.Read))
                Check("(e7) file held open by another reader", NeverLoaded, WbbBuildStamp.Read(good));
            // UMod writes a few bytes before the first entry, so the offsets in the central directory are off by that prefix; Mono's
            // ZipArchive refuses such a file (found in the Unity editor), so the reader must correct the offsets itself.
            string prefixed = Path.Combine(dir, "prefixed.warudo");
            byte[] plain = File.ReadAllBytes(good);
            var withPrefix = new byte[plain.Length + 12];
            Array.Copy(plain, 0, withPrefix, 12, plain.Length);
            File.WriteAllBytes(prefixed, withPrefix);
            Check("(e8) archive with 12 bytes before the first entry", NeverLoaded, WbbBuildStamp.Read(prefixed));
            string stored = Path.Combine(dir, "stored.warudo");
            MakeZip(stored, new[] { new[] { "sharedassets.meta", "7Assets/" + PropFirst + "/Build" } }, CompressionLevel.NoCompression);
            Check("(e9) stored (not deflated) entry", PropFirst, WbbBuildStamp.Read(stored));
            string cut = Path.Combine(dir, "cut.warudo");
            File.WriteAllBytes(cut, plain.Take(plain.Length - 30).ToArray());
            Check("(e10) archive cut short: empty", "", WbbBuildStamp.Read(cut));
            // The end to end rule: the stamp read from a file, matched against the real log.
            string loaded = Path.Combine(dir, "loaded.warudo");
            MakeZip(loaded, new[] { new[] { "sharedassets.meta", "7Assets/" + PropFirst + "/Build\u0001\u0000\u0000\u0000CAssets/" + PropFirst + "/Build/Prop.prefab" } });
            Check("(f1) file built in a run the log shows, no other file in that run: opened", "Opened", WbbWarudoLog.Judge(log, "Props/loaded.warudo", WbbBuildStamp.Read(loaded), 1).ToString());
        }
        finally
        {
            Directory.Delete(dir, true);
        }

        Console.WriteLine((anyMismatch ? "FAIL " : "PASS ") + passed + "/" + run);
        return anyMismatch ? 1 : 0;
    }

    static void MakeZip(string path, string[][] entries, CompressionLevel level = CompressionLevel.Optimal)
    {
        using (var stream = new FileStream(path, FileMode.Create))
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            foreach (string[] entry in entries)
            {
                using (var w = new StreamWriter(zip.CreateEntry(entry[0], level).Open(), new UTF8Encoding(false)))
                    w.Write(entry[1]);
            }
        }
    }

    static void Check(string name, string expected, string actual)
    {
        run++;
        bool ok = expected == actual;
        if (ok)
            passed++;
        else
            anyMismatch = true;
        Console.WriteLine(name + " | " + expected + " | " + actual + (ok ? "" : "  <-- MISMATCH"));
    }
}
