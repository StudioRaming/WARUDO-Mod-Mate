// Offline check of two rules of Mod Mate (the product files WbbChangeRule.cs, WbbSizeRule.cs and WbbModels.cs, compiled
// against the stubs in Stubs.cs): which prefabs "Select changed" picks, and the size change the History tab shows.
// Nothing here reads the disk or Unity.
//
// Run from the repo root:  dotnet run --project tools/changed-check
// Exit code 1 on any mismatch.
using System;
using System.Collections.Generic;
using StudioRaming.WarudoBatchBuilder;

static class Program
{
    static int run;
    static int passed;
    static bool anyMismatch;
    static int idCounter;

    static int Main()
    {
        Console.WriteLine("case | expected | actual");

        // ---- Select changed ----
        var okRecord = Rec("g1", WbbExportType.Prop, WbbBuildStatus.Success, "2026-11-01 10:00:00", "d1:aaa", "/out/A.warudo", 1000);
        Check("(a) no successful build: changed", "True", Chg("d1:aaa", null, true).ToString());
        Check("(b) same signature and the file exists: unchanged", "False", Chg("d1:aaa", okRecord, true).ToString());
        Check("(c) a different signature: changed", "True", Chg("d1:bbb", okRecord, true).ToString());
        Check("(d) same signature but the output file is gone: changed", "True", Chg("d1:aaa", okRecord, false).ToString());
        var oldRecord = Rec("g1", WbbExportType.Prop, WbbBuildStatus.Success, "2026-10-01 10:00:00", "", "/out/A.warudo", 1000);
        Check("(e) a record from before signatures: changed", "True", Chg("d1:aaa", oldRecord, true).ToString());
        Check("(f) a signature that could not be computed: changed", "True", Chg("", okRecord, true).ToString());

        var list = new List<WbbRecord>
        {
            Rec("g1", WbbExportType.Prop, WbbBuildStatus.Failed, "2026-11-03 10:00:00", "d1:fail", "/out/A.warudo", 0),
            Rec("g1", WbbExportType.Character, WbbBuildStatus.Success, "2026-11-02 10:00:00", "d1:char", "/out/A.warudo", 5),
            Rec("g2", WbbExportType.Prop, WbbBuildStatus.Success, "2026-11-02 09:00:00", "d1:other", "/out/B.warudo", 5),
            okRecord,
            oldRecord,
        };
        Check("(g) newest success of the same guid and type, past a newer failure and other type/guid", okRecord.id, WbbChangeRule.NewestSuccess(list, "g1", (int)WbbExportType.Prop).id);
        var reversed = new List<WbbRecord>(list);
        reversed.Reverse();
        Check("(h) the same result when the list is oldest first", okRecord.id, WbbChangeRule.NewestSuccess(reversed, "g1", (int)WbbExportType.Prop).id);
        Check("(i) other export type has its own newest success", "d1:char", WbbChangeRule.NewestSuccess(list, "g1", (int)WbbExportType.Character).contentSignature);
        Check("(j) no success for an unknown guid", "null", WbbChangeRule.NewestSuccess(list, "g9", (int)WbbExportType.Prop) == null ? "null" : "found");
        Check("(k) an empty guid never matches", "null", WbbChangeRule.NewestSuccess(list, "", (int)WbbExportType.Prop) == null ? "null" : "found");
        var newestNoSig = new List<WbbRecord>
        {
            Rec("g1", WbbExportType.Prop, WbbBuildStatus.Success, "2026-11-05 10:00:00", "", "/out/A.warudo", 10),
            okRecord,
        };
        Check("(l) the newest success decides, even when an older one matches", "True", Chg("d1:aaa", WbbChangeRule.NewestSuccess(newestNoSig, "g1", (int)WbbExportType.Prop), true).ToString());

        Check("(l2) same settings, same signature: unchanged", "False", Chg("d1:aaa", okRecord, true, "1.0.0", "me", "C:/out").ToString());
        Check("(l3) a new mod version: changed", "True", Chg("d1:aaa", okRecord, true, "1.1.0").ToString());
        Check("(l4) a new author: changed", "True", Chg("d1:aaa", okRecord, true, "1.0.0", "someone else").ToString());
        Check("(l5) another output folder: changed", "True", Chg("d1:aaa", okRecord, true, "1.0.0", "me", "D:/mods").ToString());
        Check("(l6) the same folder written with backslashes, a trailing slash and other case: unchanged", "False", Chg("d1:aaa", okRecord, true, "1.0.0", "me", "c:\\OUT\\").ToString());
        Check("(l7) null settings count as empty and differ from a set author", "True", WbbChangeRule.IsChanged("d1:aaa", okRecord, true, null, null, null).ToString());

        var ab = new List<KeyValuePair<string, string>>
        {
            new KeyValuePair<string, string>("Assets/B.png", "h2"),
            new KeyValuePair<string, string>("Assets/A.prefab", "h1"),
        };
        var ba = new List<KeyValuePair<string, string>> { ab[1], ab[0] };
        string sig = WbbChangeRule.Combine(ab);
        Check("(m) the signature does not depend on the order given", sig, WbbChangeRule.Combine(ba));
        Check("(n) the signature has the version prefix and 40 hex digits", "True", (sig.StartsWith(WbbChangeRule.SignaturePrefix) && sig.Length == WbbChangeRule.SignaturePrefix.Length + 40).ToString());
        var changedHash = new List<KeyValuePair<string, string>> { ab[0], new KeyValuePair<string, string>("Assets/A.prefab", "h1x") };
        Check("(o) a changed dependency hash changes the signature", "True", (WbbChangeRule.Combine(changedHash) != sig).ToString());
        var added = new List<KeyValuePair<string, string>> { ab[0], ab[1], new KeyValuePair<string, string>("Assets/C.mat", "h3") };
        Check("(p) an added dependency changes the signature", "True", (WbbChangeRule.Combine(added) != sig).ToString());
        var moved = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("Assets/B2.png", "h2"), ab[1] };
        Check("(q) the same hash under another path changes the signature", "True", (WbbChangeRule.Combine(moved) != sig).ToString());
        Check("(r) nothing to hash gives an empty signature", "", WbbChangeRule.Combine(new List<KeyValuePair<string, string>>()));

        // ---- Size change in the History tab (newest first, as WbbDatabase keeps it) ----
        var history = new List<WbbRecord>
        {
            Rec("g1", WbbExportType.Prop, WbbBuildStatus.Success, "2026-11-05", "", "C:\\out\\A.warudo", 3000),
            Rec("g1", WbbExportType.Prop, WbbBuildStatus.Failed, "2026-11-04", "", "C:/out/A.warudo", 0),
            Rec("g1", WbbExportType.Prop, WbbBuildStatus.Success, "2026-11-03", "", "c:/out/a.warudo", 2000),
            Rec("g1", WbbExportType.Prop, WbbBuildStatus.Success, "2026-11-02", "", "C:/other/A.warudo", 1500),
            Rec("g1", WbbExportType.Prop, WbbBuildStatus.Success, "2026-11-01", "", "C:/out/A.warudo", 1000),
        };
        long?[] d = WbbSizeRule.Deltas(history);
        Check("(s) same path (slashes and case ignored): against the previous success", "1000", Show(d[0]));
        Check("(t) a failed record has no change", "none", Show(d[1]));
        Check("(u) the previous record of that path skips the failed one", "1000", Show(d[2]));
        Check("(v) another path: falls back to the same prefab and type", "500", Show(d[3]));
        Check("(w) the first success has nothing to compare", "none", Show(d[4]));
        var otherType = new List<WbbRecord>
        {
            Rec("g1", WbbExportType.Character, WbbBuildStatus.Success, "2026-11-02", "", "C:/out2/A.warudo", 900),
            Rec("g1", WbbExportType.Prop, WbbBuildStatus.Success, "2026-11-01", "", "C:/out/A.warudo", 1000),
        };
        Check("(x) another path and another type: nothing to compare", "none", Show(WbbSizeRule.Deltas(otherType)[0]));
        var shrink = new List<WbbRecord>
        {
            Rec("", WbbExportType.Prop, WbbBuildStatus.Success, "2026-11-02", "", "C:/out/S.warudo", 400),
            Rec("", WbbExportType.Prop, WbbBuildStatus.Success, "2026-11-01", "", "C:/out/S.warudo", 1000),
        };
        Check("(y) a smaller file gives a negative change", "-600", Show(WbbSizeRule.Deltas(shrink)[0]));
        var zero = new List<WbbRecord>
        {
            Rec("g1", WbbExportType.Prop, WbbBuildStatus.Success, "2026-11-02", "", "C:/out/Z.warudo", 700),
            Rec("g1", WbbExportType.Prop, WbbBuildStatus.Success, "2026-11-01", "", "C:/out/Z.warudo", 0),
        };
        Check("(z) a previous success with an unknown size is not compared", "none", Show(WbbSizeRule.Deltas(zero)[0]));
        Check("(aa) an empty list", "0", WbbSizeRule.Deltas(new List<WbbRecord>()).Length.ToString());

        Check("(ab) +12.4 MB", "+12.4 MB", WbbSizeRule.FormatDelta((long)(12.4 * 1024 * 1024)));
        Check("(ac) -512 B", "-512 B", WbbSizeRule.FormatDelta(-512));
        Check("(ad) no change", "\u00B10 B", WbbSizeRule.FormatDelta(0));
        Check("(ae) +1.5 KB", "+1.5 KB", WbbSizeRule.FormatDelta(1536));
        Check("(af) -1.25 GB", "-1.25 GB", WbbSizeRule.FormatDelta(-(long)(1.25 * 1024 * 1024 * 1024)));

        Console.WriteLine((anyMismatch ? "FAIL " : "PASS ") + passed + "/" + run);
        return anyMismatch ? 1 : 0;
    }

    static WbbRecord Rec(string guid, WbbExportType type, WbbBuildStatus status, string started, string signature, string output, long size)
    {
        var r = new WbbRecord();
        r.id = "r" + (++idCounter).ToString("D3");
        r.startedIso = started;
        r.prefabGuid = guid;
        r.exportType = (int)type;
        r.status = (int)status;
        r.contentSignature = signature;
        r.outputFilePath = output;
        r.modVersion = "1.0.0";
        r.modAuthor = "me";
        r.outputDirectory = "C:/out";
        r.outputSizeBytes = size;
        return r;
    }

    // The settings the records above were built with, unless a case passes others.
    static bool Chg(string signature, WbbRecord record, bool exists, string version = "1.0.0", string author = "me", string dir = "C:/out")
    {
        return WbbChangeRule.IsChanged(signature, record, exists, version, author, dir);
    }

    static string Show(long? value)
    {
        return value.HasValue ? value.Value.ToString() : "none";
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
