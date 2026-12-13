// Offline check of WbbRecordMatch (the product file, compiled against the stubs in Stubs.cs): which history record a
// .warudo file in the Mod list belongs to. Records are made up; nothing is read from disk.
//
// Run from the repo root:  dotnet run --project tools/library-match-check
// Exit code 1 on any mismatch.
using System;
using System.Collections.Generic;
using StudioRaming.WarudoBatchBuilder;

static class Program
{
    static int run;
    static int passed;
    static bool anyMismatch;

    static int Main()
    {
        Console.WriteLine("case | expected | actual");
        const int Prop = (int)WbbExportType.Prop;
        const int Character = (int)WbbExportType.Character;
        const int Ok = (int)WbbBuildStatus.Success;
        const int Bad = (int)WbbBuildStatus.Failed;

        // (a) The same name as a Prop and as a Character: each file gets its own record, whichever record is newer.
        var both = new List<WbbRecord>
        {
            Rec("c1", "2026-11-02T10:00:00", "Hat_Red", Character, "D:/Out/Characters/Hat_Red.warudo", Ok),
            Rec("p1", "2026-11-01T10:00:00", "Hat_Red", Prop, "D:/Out/Props/Hat_Red.warudo", Ok),
        };
        Check("(a1) Prop file next to a newer Character record", "p1", Id(both, "D:/Out/Props/Hat_Red.warudo", "Hat_Red", Prop));
        Check("(a2) Character file", "c1", Id(both, "D:/Out/Characters/Hat_Red.warudo", "Hat_Red", Character));
        // The same file copied to a folder no record knows: the name and type pick the record of the same type.
        Check("(a3) copy in another folder, Prop type", "p1", Id(both, "D:/Elsewhere/Hat_Red.warudo", "Hat_Red", Prop));
        Check("(a4) copy in another folder, Environment type", "none", Id(both, "D:/Elsewhere/Hat_Red.warudo", "Hat_Red", (int)WbbExportType.Environment));

        // (b) The newest record is Failed, an older one succeeded: the file on disk comes from the Success.
        var failedNewest = new List<WbbRecord>
        {
            Rec("f2", "2026-11-03T10:00:00", "Hat_Red", Prop, "D:/Out/Props/Hat_Red.warudo", Bad),
            Rec("s1", "2026-11-01T10:00:00", "Hat_Red", Prop, "D:/Out/Props/Hat_Red.warudo", Ok),
        };
        Check("(b1) same path: newest Success beats a newer Failed", "s1", Id(failedNewest, "D:/Out/Props/Hat_Red.warudo", "Hat_Red", Prop));
        Check("(b2) by name only: a Failed record is never used", "s1", Id(failedNewest, "D:/Other/Hat_Red.warudo", "Hat_Red", Prop));
        var onlyFailed = new List<WbbRecord> { Rec("f1", "2026-11-03T10:00:00", "Hat_Red", Prop, "D:/Out/Props/Hat_Red.warudo", Bad) };
        Check("(b3) same path, only a Failed record: it is still the record of that path", "f1", Id(onlyFailed, "D:/Out/Props/Hat_Red.warudo", "Hat_Red", Prop));
        Check("(b4) by name only, only a Failed record: untracked", "none", Id(onlyFailed, "D:/Other/Hat_Red.warudo", "Hat_Red", Prop));
        var twoSuccess = new List<WbbRecord>
        {
            Rec("s1", "2026-11-01T10:00:00", "Hat_Red", Prop, "D:/Out/Props/Hat_Red.warudo", Ok),
            Rec("s2", "2026-11-05T10:00:00", "Hat_Red", Prop, "D:/Out/Props/Hat_Red.warudo", Ok),
        };
        Check("(b5) newest Success wins even when the list is oldest first", "s2", Id(twoSuccess, "D:/Out/Props/Hat_Red.warudo", "Hat_Red", Prop));

        // (c) A hand-copied file: no record has its path or its name.
        Check("(c1) no record with that name", "none", Id(both, "D:/Out/Props/Hand_Made.warudo", "Hand_Made", Prop));
        Check("(c2) no records at all", "none", Id(new List<WbbRecord>(), "D:/Out/Props/Hat_Red.warudo", "Hat_Red", Prop));
        Check("(c3) null records", "none", Id(null, "D:/Out/Props/Hat_Red.warudo", "Hat_Red", Prop));

        // (d) Path spelling: case, backslashes, a project-relative record path.
        var one = new List<WbbRecord> { Rec("r1", "2026-11-01T10:00:00", "Hat_Red", Prop, "D:\\Out\\Props\\Hat_Red.warudo", Ok) };
        Check("(d1) record with backslashes, file with slashes", "r1", Id(one, "D:/Out/Props/Hat_Red.warudo", "Renamed_File", Prop));
        Check("(d2) path differs in case only", "r1", Id(one, "d:/out/PROPS/hat_red.WARUDO", "Renamed_File", Prop));
        Check("(d3) file path with backslashes", "r1", Id(one, "D:\\Out\\Props\\Hat_Red.warudo", "Renamed_File", Prop));
        var relative = new List<WbbRecord> { Rec("r2", "2026-11-01T10:00:00", "Hat_Red", Prop, "Assets/Out/Hat_Red.warudo", Ok) };
        Check("(d4) record path relative to the project", "r2", Id(relative, WbbUtil.ProjectAssets + "/Out/Hat_Red.warudo", "Renamed_File", Prop));
        Check("(d5) same name, other folder and no path match: falls to name and type", "r1", Id(one, "D:/Out/Props/Sub/Hat_Red.warudo", "hat_red", Prop));
        Check("(d6) a different name in the same folder is another file", "none", Id(one, "D:/Out/Props/Hat_Blue.warudo", "Hat_Blue", Prop));

        // (e) A record with an empty output path matches nothing by path.
        var noPath = new List<WbbRecord> { Rec("n1", "2026-11-01T10:00:00", "Hat_Red", Prop, "", Ok) };
        Check("(e1) an empty file path does not match an empty record path, name and type do", "n1", Id(noPath, "", "Hat_Red", Prop));
        Check("(e2) empty record path, other folder: matched by name and type", "n1", Id(noPath, "D:/Out/Props/Hat_Red.warudo", "Hat_Red", Prop));

        // (f) Thousands of records x files through the index give what the plain per-file rule gives (correctness, not timing).
        var bulk = new List<WbbRecord>();
        uint seed = 12345u;
        for (int i = 0; i < 3000; i++)
        {
            int type = (int)(Next(ref seed) % 3u);
            string name = "Mod_" + (Next(ref seed) % 150u);
            int status = (int)(Next(ref seed) % 6u);
            string dir = Folder(Next(ref seed) % 4u, type);
            string path = Next(ref seed) % 7u == 0u ? "" : dir + "/" + name + ".warudo";
            bulk.Add(Rec("id" + i, "2026-11-" + (1 + Next(ref seed) % 20u).ToString("00") + "T10:00:00", name, type, path, status));
        }

        var index = new WbbRecordMatch(bulk);
        int differing = 0;
        for (int i = 0; i < 3000; i++)
        {
            int type = (int)(Next(ref seed) % 3u);
            string name = "mod_" + (Next(ref seed) % 160u);
            string path = Folder(Next(ref seed) % 4u, type).ToUpperInvariant().Replace('/', '\\') + "\\" + name + ".WARUDO";
            WbbRecord viaIndex = index.Find(path, name, type);
            WbbRecord viaRule = PlainRule(bulk, path, name, type);
            if (!ReferenceEquals(viaIndex, viaRule))
                differing++;
        }

        Check("(f1) 3000 records x 3000 files: index equals the per-file rule", "0", differing.ToString());

        Console.WriteLine((anyMismatch ? "FAIL " : "PASS ") + passed + "/" + run);
        return anyMismatch ? 1 : 0;
    }

    static uint Next(ref uint seed)
    {
        seed = seed * 1664525u + 1013904223u;
        return seed >> 8;
    }

    static string Folder(uint pick, int type)
    {
        string kind = type == 0 ? "Props" : type == 1 ? "Characters" : "Environments";
        switch (pick)
        {
            case 0: return "D:/Out/" + kind;
            case 1: return "D:/Other/" + kind;
            case 2: return "Assets/Out/" + kind;
            default: return WbbUtil.ProjectAssets + "/Out/" + kind;
        }
    }

    // The rule written out per file, with no index: the reference the index must agree with.
    static WbbRecord PlainRule(IList<WbbRecord> records, string path, string name, int type)
    {
        string key = WbbUtil.NormalizePath(WbbUtil.ToAbsolutePath(path));
        WbbRecord any = null, ok = null, byName = null;
        foreach (WbbRecord r in records)
        {
            if (r.outputFilePath.Length > 0 && string.Equals(WbbUtil.NormalizePath(WbbUtil.ToAbsolutePath(r.outputFilePath)), key, StringComparison.OrdinalIgnoreCase))
            {
                if (any == null || Newer(r, any))
                    any = r;
                if (r.status == (int)WbbBuildStatus.Success && (ok == null || Newer(r, ok)))
                    ok = r;
            }

            if (r.status == (int)WbbBuildStatus.Success && r.exportType == type && string.Equals(r.modName, name, StringComparison.OrdinalIgnoreCase) && (byName == null || Newer(r, byName)))
                byName = r;
        }

        return ok ?? any ?? byName;
    }

    static bool Newer(WbbRecord a, WbbRecord b)
    {
        int c = string.CompareOrdinal(a.startedIso, b.startedIso);
        return c != 0 ? c > 0 : string.CompareOrdinal(a.id, b.id) > 0;
    }

    static WbbRecord Rec(string id, string started, string name, int type, string path, int status)
    {
        return new WbbRecord { id = id, startedIso = started, modName = name, exportType = type, outputFilePath = path, status = status };
    }

    static string Id(IList<WbbRecord> records, string path, string name, int type)
    {
        var found = new WbbRecordMatch(records).Find(path, name, type);
        return found == null ? "none" : found.id;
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
