// Offline check of the WARUDO log parser (WbbWarudoLog.Parse.cs, the product file, no Unity types): which mod files a
// Player.log refers to, when, how often, and which exception lines belong to which mod. The log text is made up.
//
// Run from the repo root:  dotnet run --project tools/warudo-log-check
// Exit code 1 on any mismatch.
using System;
using System.Text;
using StudioRaming.WarudoBatchBuilder;

static class Program
{
    static int run;
    static int passed;
    static bool anyMismatch;

    const string Hat = "[LocalResourceMonitor] Checking references to prop://data/Props/Hat_Red.warudo";
    const string Avatar = "[LocalResourceMonitor] Checking references to character://data/Characters/Avatar_A.warudo";

    static string Stamp(string time)
    {
        return " " + time + " INF >> [WebServer] [abc] GET /api/thumbnail: \"200 OK\" sent in 21ms (0 bytes)";
    }

    static string Lines(params string[] lines)
    {
        return string.Join("\n", lines) + "\n";
    }

    static int Main()
    {
        Console.WriteLine("case | expected | actual");

        // (a) A reference before any time-stamped line has no time; one after a stamp takes that stamp's time of day.
        var a = WbbWarudoLog.Parse(Lines(Hat, Stamp("07:52:37.553"), Avatar));
        Check("(a1) before the first stamp: no time", "False", a.mods["props/hat_red.warudo"].hasTime.ToString());
        Check("(a2) after a stamp: its time", "True 07:52:37.5530000", a.mods["characters/avatar_a.warudo"].hasTime + " " + a.mods["characters/avatar_a.warudo"].timeOfDay);
        Check("(a3) scheme and path kept", "character Characters/Avatar_A.warudo", a.mods["characters/avatar_a.warudo"].scheme + " " + a.mods["characters/avatar_a.warudo"].path);

        // (b) Two references to one file: counted twice, the time is the last one's.
        var b = WbbWarudoLog.Parse(Lines(Stamp("07:00:00.000"), Hat, Stamp("07:30:00.000"), Hat));
        Check("(b1) count", "2", b.mods["Props/Hat_Red.warudo"].references.ToString());
        Check("(b2) time of the last reference", "07:30:00", b.mods["Props/Hat_Red.warudo"].timeOfDay.ToString());

        // (c) Exceptions go to the mod referenced last; a new reference starts a new window; noise lines do not count.
        var c = WbbWarudoLog.Parse(Lines(
            "NullReferenceException: before any mod",
            Hat,
            "NullReferenceException: Object reference not set to an instance of an object",
            "  at Warudo.Core.Foo.Bar () [0x00000] in <abc>:0",
            "UserException: bad prop",
            "[Foo] NullReferenceException: not at the line start",
            "The Exception handling was set up",
            Avatar,
            "System.InvalidOperationException: nope",
            Stamp("08:00:00.000")));
        Check("(c1) first mod gets its own two", "2", c.mods["Props/Hat_Red.warudo"].errors.ToString());
        Check("(c2) second mod gets one", "1", c.mods["Characters/Avatar_A.warudo"].errors.ToString());
        var c2 = WbbWarudoLog.Parse(Lines(Hat, "NullReferenceException: old", Stamp("08:00:00.000"), Hat, Stamp("08:01:00.000")));
        Check("(c3) a second reference clears the old window", "0", c2.mods["Props/Hat_Red.warudo"].errors.ToString());
        var c3 = WbbWarudoLog.Parse(Lines(Hat, "Unloaded ModHost<Hat_Red> at file:///D:/Steam/steamapps/common/Warudo/Warudo_Data/StreamingAssets/Props/Hat_Red.warudo", "NullReferenceException: after unload"));
        Check("(c4) errors after an unload belong to nothing", "0", c3.mods["Props/Hat_Red.warudo"].errors.ToString());
        Check("(c5) an unload is not a reference", "1", c3.mods["Props/Hat_Red.warudo"].references.ToString());

        // (d) Midnight: the time of day goes back by hours, so the day counter moves; small jitter does not move it.
        var d = WbbWarudoLog.Parse(Lines(Stamp("23:59:58.000"), Hat, Stamp("00:00:02.000"), Avatar, Stamp("00:05:00.000")));
        Check("(d1) day of the mod before midnight", "0", d.mods["Props/Hat_Red.warudo"].dayOffset.ToString());
        Check("(d2) day of the mod after midnight", "1", d.mods["Characters/Avatar_A.warudo"].dayOffset.ToString());
        var anchor = new DateTime(2026, 11, 24, 0, 10, 0);
        Check("(d3) resolved time before midnight", "2026-11-23 23:59:58", WbbWarudoLog.ResolveTime(anchor, d, d.mods["Props/Hat_Red.warudo"]).ToString("yyyy-MM-dd HH:mm:ss"));
        Check("(d4) resolved time after midnight", "2026-11-24 00:00:02", WbbWarudoLog.ResolveTime(anchor, d, d.mods["Characters/Avatar_A.warudo"]).ToString("yyyy-MM-dd HH:mm:ss"));
        var late = WbbWarudoLog.Parse(Lines(Stamp("23:59:59.000"), Hat));
        Check("(d5) newest stamp after the anchor's clock time: the day before", "2026-11-23 23:59:59", WbbWarudoLog.ResolveTime(new DateTime(2026, 11, 24, 0, 0, 30), late, late.mods["Props/Hat_Red.warudo"]).ToString("yyyy-MM-dd HH:mm:ss"));
        var jitter = WbbWarudoLog.Parse(Lines(Stamp("10:00:00.500"), Stamp("10:00:00.100"), Hat));
        Check("(d6) a few ms backwards is not a new day", "0", jitter.mods["Props/Hat_Red.warudo"].dayOffset.ToString());
        Check("(d7) first stamp", "10:00:00.5000000", jitter.firstStamp.ToString());

        // (e) Non-ASCII names, spaces, URL-escaped file paths and a raw one all land on one key.
        var e = WbbWarudoLog.Parse(Lines(
            "[LocalResourceMonitor] Checking references to prop://data/Props/\u30CF\u30C3\u30C8 Red.warudo",
            Stamp("09:00:00.000"),
            "Unloaded ModHost<\u30CF\u30C3\u30C8 Red> at file:///D:/Steam%20Library/steamapps/common/Warudo/Warudo_Data/StreamingAssets/Props/%E3%83%8F%E3%83%83%E3%83%88%20Red.warudo",
            "Unloaded ModHost<Plain> at file:///D:/Steam/steamapps/common/Warudo/Warudo_Data/StreamingAssets/Props/Plain Hat.warudo"));
        Check("(e1) escaped and raw spelling are one mod", "1", CountKey(e, "Props/\u30CF\u30C3\u30C8 Red.warudo"));
        Check("(e2) the reference is counted once, the unload does not set a time", "1 False", e.mods["Props/\u30CF\u30C3\u30C8 Red.warudo"].references + " " + e.mods["Props/\u30CF\u30C3\u30C8 Red.warudo"].hasTime);
        Check("(e3) a raw space in an unload path", "True", e.mods.ContainsKey("Props/Plain Hat.warudo").ToString());
        Check("(e4) a '%' that is not an escape stays", "Props/100%.warudo", WbbWarudoLog.Parse(Lines("Checking references to prop://data/Props/100%.warudo")).mods["props/100%.warudo"].path);

        // (f) No time stamps at all: counted, no time, no anchor.
        var f = WbbWarudoLog.Parse(Lines(Hat, "NullReferenceException: x", Avatar));
        Check("(f1) no stamp", "False 2", f.hasStamp + " " + f.mods.Count);
        Check("(f2) no time on the mod", "False", f.mods["Props/Hat_Red.warudo"].hasTime.ToString());
        Check("(f3) empty and null text", "0 0", WbbWarudoLog.Parse("").mods.Count + " " + WbbWarudoLog.Parse(null).mods.Count);

        // (g) Windows line endings and a log that ends without a newline.
        var g = WbbWarudoLog.Parse(Hat + "\r\n" + Stamp("11:11:11.111") + "\r\n" + Hat + "\r\nNullReferenceException: tail");
        Check("(g1) CRLF text, last line without a newline", "2 1 11:11:11.1110000", g.mods["Props/Hat_Red.warudo"].references + " " + g.mods["Props/Hat_Red.warudo"].errors + " " + g.mods["Props/Hat_Red.warudo"].timeOfDay);

        // (h) The row decision. WARUDO opened the mod at 07:00; the file was rebuilt at 07:30 and WARUDO unloaded the old
        // one at 08:00: the unload must not read as an open of the new build.
        var anchorNow = new DateTime(2026, 11, 23, 9, 0, 0);
        const string Unload = "Unloaded ModHost<Hat_Red> at file:///D:/S/Warudo_Data/StreamingAssets/Props/Hat_Red.warudo";
        var h = WbbWarudoLog.Parse(Lines(Stamp("06:59:00.000"), Hat, Stamp("08:00:00.000"), Unload, Stamp("08:30:00.000")));
        Resolve(h, anchorNow);
        var hat = h.mods["Props/Hat_Red.warudo"];
        Check("(h1) rebuilt after the open, then unloaded: not opened", "NotOpened", WbbWarudoLog.Judge(h, hat, new DateTime(2026, 11, 23, 7, 30, 0)).ToString());
        Check("(h2) built before the open: opened", "Opened", WbbWarudoLog.Judge(h, hat, new DateTime(2026, 11, 23, 6, 0, 0)).ToString());
        var h2 = WbbWarudoLog.Parse(Lines(Stamp("08:00:00.000"), Unload, Stamp("08:30:00.000")));
        Resolve(h2, anchorNow);
        Check("(h3) unload line only: unknown", "Unknown", WbbWarudoLog.Judge(h2, h2.mods["Props/Hat_Red.warudo"], new DateTime(2026, 11, 23, 6, 0, 0)).ToString());
        Check("(h4) never named in the log: not opened", "NotOpened", WbbWarudoLog.Judge(h, null, new DateTime(2026, 11, 23, 6, 0, 0)).ToString());
        var h3 = WbbWarudoLog.Parse(Lines(Hat, Stamp("08:00:00.000")));
        Resolve(h3, anchorNow);
        Check("(h5) reference before the first stamp, file written after it: not opened", "NotOpened", WbbWarudoLog.Judge(h3, h3.mods["Props/Hat_Red.warudo"], new DateTime(2026, 11, 23, 8, 30, 0)).ToString());
        Check("(h6) reference before the first stamp, file written before it: unknown", "Unknown", WbbWarudoLog.Judge(h3, h3.mods["Props/Hat_Red.warudo"], new DateTime(2026, 11, 23, 7, 0, 0)).ToString());

        Console.WriteLine((anyMismatch ? "FAIL " : "PASS ") + passed + "/" + run);
        return anyMismatch ? 1 : 0;
    }

    // What the reader does after Parse: places every referenced mod and the first stamp in time.
    static void Resolve(WbbWarudoParsed parsed, DateTime anchor)
    {
        if (!parsed.hasStamp)
            return;
        parsed.firstStampAt = WbbWarudoLog.ResolveTime(anchor, parsed, new WbbWarudoModRef { timeOfDay = parsed.firstStamp, dayOffset = 0 });
        foreach (WbbWarudoModRef mod in parsed.mods.Values)
        {
            if (mod.hasTime)
                mod.at = WbbWarudoLog.ResolveTime(anchor, parsed, mod);
        }
    }

    static string CountKey(WbbWarudoParsed parsed, string key)
    {
        return parsed.mods.ContainsKey(key) ? "1" : "0";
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
