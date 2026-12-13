// Offline check of WbbWarudoLocator (the product file, compiled against the stubs in Stubs.cs): which Steam library's
// WARUDO is taken, and what the WARUDO folder setting accepts. The fixtures are new folders under the system temp folder
// and are removed afterwards. The registry and the real Steam install are not read.
//
// Run from the repo root:  dotnet run --project tools/locator-check
// Exit code 1 on any mismatch.
using System;
using System.Collections.Generic;
using System.IO;
using StudioRaming.WarudoBatchBuilder;

static class Program
{
    static int run;
    static int passed;
    static bool anyMismatch;

    static int Main()
    {
        Console.WriteLine("case | expected | actual");
        string root = Path.Combine(Path.GetTempPath(), "wmm-locator-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            // A library WARUDO was moved out of: Warudo_Data/StreamingAssets stayed, Warudo_Data/Managed did not.
            string leftover = Library(root, "leftover", "Warudo", false);
            string leftover2 = Library(root, "leftover2", "Warudo", false);
            string real = Library(root, "real", "Warudo", true);
            string empty = WbbUtil.NormalizePath(Path.Combine(root, "empty"));
            Directory.CreateDirectory(empty);
            // The app manifest names another install folder than the default.
            string renamed = Library(root, "renamed", "Warudo Beta", true);
            Directory.CreateDirectory(Path.Combine(renamed, "steamapps"));
            File.WriteAllText(Path.Combine(renamed, "steamapps", "appmanifest_" + WbbWarudoLocator.AppId + ".acf"),
                "\"AppState\"\n{\n\t\"appid\"\t\t\"" + WbbWarudoLocator.AppId + "\"\n\t\"installdir\"\t\t\"Warudo Beta\"\n}\n");

            Check("(a) a leftover library before the real install", Data(real, "Warudo"), Pick(leftover, real));
            Check("(b) the real install first", Data(real, "Warudo"), Pick(real, leftover));
            Check("(c) only leftovers: the first one, as before", Data(leftover, "Warudo"), Pick(leftover, leftover2));
            Check("(d) no library holds WARUDO", "", Pick(empty));
            Check("(e) no library at all", "", Pick());
            Check("(f) the install folder named by the app manifest", Data(renamed, "Warudo Beta"), Pick(leftover, renamed));

            // The candidate list the Build tab shows: library order, a library without WARUDO left out, leftovers flagged.
            List<WbbWarudoLocator.SteamCandidate> list = WbbWarudoLocator.CandidatesFor(new List<string>(new[] { leftover, empty, real, renamed }));
            Check("(f1) candidates keep library order and skip a library without WARUDO", "leftover,real,renamed", Names(list));
            Check("(f2) the leftover is flagged, installs are not", "False,True,True", Flags(list));
            Check("(f3) a candidate names its library and StreamingAssets folder", real + " " + Data(real, "Warudo"), list[1].library + " " + list[1].streamingAssets);
            Check("(f4) the picked one is the first install, not the leftover before it", list[1].streamingAssets, WbbWarudoLocator.PickSteamInstall(list));
            Check("(f5) only leftovers: the first candidate is picked", list[0].streamingAssets, WbbWarudoLocator.PickSteamInstall(list.GetRange(0, 1)));

            Check("(g) ManagedExists on a leftover", "False", WbbWarudoLocator.ManagedExists(Data(leftover, "Warudo")).ToString());
            Check("(h) the setting accepts the install root", Data(real, "Warudo"), WbbWarudoLocator.NormalizeStreamingAssets(real + "/steamapps/common/Warudo"));
            Check("(i) the setting accepts Warudo_Data/Managed", Data(real, "Warudo"), WbbWarudoLocator.NormalizeStreamingAssets(real + "/steamapps/common/Warudo/Warudo_Data/Managed"));
            Check("(j) the setting accepts a folder inside StreamingAssets", Data(real, "Warudo"), WbbWarudoLocator.NormalizeStreamingAssets(Data(real, "Warudo") + "/Props"));
            string inside;
            Check("(k) StreamingAssetsX is not inside StreamingAssets", "False", WbbWarudoLocator.IsInsideWarudoData(Data(real, "Warudo") + "X/Props", out inside).ToString());

            // ResolveForOutput with the Steam search turned off: the output path decides first, then the setting.
            WbbWarudoLocator.DisableSteamLookupForTests = true;
            string source;
            WbbPrefs.Root = "";
            Check("(l) an output folder inside a real WARUDO", Data(real, "Warudo") + " a", WbbWarudoLocator.ResolveForOutput(Data(real, "Warudo") + "/Props", out source) + " " + source);
            WbbPrefs.Root = real + "/steamapps/common/Warudo";
            Check("(m) an output folder inside a leftover falls to the setting", Data(real, "Warudo") + " b", WbbWarudoLocator.ResolveForOutput(Data(leftover, "Warudo") + "/Props", out source) + " " + source);
            WbbPrefs.Root = leftover + "/steamapps/common/Warudo";
            int warnings = WbbUtil.Warnings;
            string resolved = WbbWarudoLocator.ResolveForOutput("", out source);
            WbbWarudoLocator.ResolveForOutput("", out source);
            Check("(n) a setting that names a leftover is ignored and reported once", "// 1", resolved + "/" + source + "/ " + (WbbUtil.Warnings - warnings));

            // The same order for code without an output path, with where the folder came from.
            string ambientSource;
            string ambient = WbbWarudoLocator.ResolveAmbient(new WbbWarudoLocator.AmbientInputs(Data(real, "Warudo"), real + "/steamapps/common/Warudo", true, 0), out ambientSource);
            Check("(o) the running batch's folder comes first", Data(real, "Warudo") + " a", ambient + " " + ambientSource);
            ambient = WbbWarudoLocator.ResolveAmbient(new WbbWarudoLocator.AmbientInputs("", real + "/steamapps/common/Warudo", true, 0), out ambientSource);
            Check("(p) then the WARUDO folder setting", Data(real, "Warudo") + " b", ambient + " " + ambientSource);
            ambient = WbbWarudoLocator.ResolveAmbient(new WbbWarudoLocator.AmbientInputs("", leftover + "/steamapps/common/Warudo", true, 0), out ambientSource);
            Check("(q) a setting naming a leftover and no Steam: nothing", " ", ambient + " " + ambientSource);
        }
        finally
        {
            WbbWarudoLocator.DisableSteamLookupForTests = false;
            if (Directory.Exists(root))
                Directory.Delete(root, true);
        }

        Console.WriteLine((anyMismatch ? "FAIL " : "PASS ") + passed + "/" + run);
        return anyMismatch ? 1 : 0;
    }

    static string Pick(params string[] libraries)
    {
        return WbbWarudoLocator.PickSteamInstall(WbbWarudoLocator.CandidatesFor(new List<string>(libraries)));
    }

    // The library folder's name for each candidate, so a case reads "leftover,real".
    static string Names(List<WbbWarudoLocator.SteamCandidate> list)
    {
        var names = new List<string>();
        foreach (WbbWarudoLocator.SteamCandidate candidate in list)
            names.Add(Path.GetFileName(candidate.library));
        return string.Join(",", names);
    }

    static string Flags(List<WbbWarudoLocator.SteamCandidate> list)
    {
        var flags = new List<string>();
        foreach (WbbWarudoLocator.SteamCandidate candidate in list)
            flags.Add(candidate.hasManaged.ToString());
        return string.Join(",", flags);
    }

    // Makes a Steam library folder with WARUDO's StreamingAssets folder, and its Managed folder when asked.
    static string Library(string root, string name, string installDir, bool managed)
    {
        string library = WbbUtil.NormalizePath(Path.Combine(root, name));
        string data = library + "/steamapps/common/" + installDir + "/Warudo_Data";
        Directory.CreateDirectory(data + "/StreamingAssets/Props");
        if (managed)
            Directory.CreateDirectory(data + "/Managed");
        return library;
    }

    static string Data(string library, string installDir)
    {
        return library + "/steamapps/common/" + installDir + "/Warudo_Data/StreamingAssets";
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
