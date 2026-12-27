using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Web.Script.Serialization;

internal static class QuotaCheck
{
    private static QuotaSnapshot Get(string input)
    {
        var json = new JavaScriptSerializer();
        return QuotaReader.Parse(json.DeserializeObject(input.Replace('\'', '"')) as Dictionary<string, object>);
    }
    private static void Check(bool ok)
    {
        if (!ok) throw new Exception("Quota parser mismatch");
    }

    public static int Main(string[] args)
    {
        var week = "{'primary':{'windowDurationMins':10080,'usedPercent':8,'resetsAt':1798963344}}";
        var dual = "{'primary':{'windowDurationMins':10080,'usedPercent':11},'secondary':{'windowDurationMins':300,'usedPercent':0}}";
        var w = Get("{'rateLimits':" + week + "}");
        Check(w.WeekRemaining == 92 && w.ShortRemaining == null && w.WeekReset.Value.ToUniversalTime().Year == 2027);
        var d = Get("{'rateLimits':" + week + ",'rateLimitsByLimitId':{'codex':" + dual + "}}");
        Check(d.WeekRemaining == 89 && d.ShortRemaining == 100 && d.ShortReset == null);
        Check(Get("{'rateLimitsByLimitId':{'other':" + dual + "}}") == null);
        Check(Get("{'rateLimits':{'limitId':'other','primary':{'windowDurationMins':10080,'usedPercent':31}}}") == null);
        Check(Get("{'rateLimits':{'primary':{'windowDurationMins':300,'usedPercent':null}}}") == null);
        Check(Get("{'rateLimits':{'primary':{'windowDurationMins':300,'usedPercent':103}}}").ShortRemaining == 0);
        Check(Get("{'rateLimits':{'primary':{'windowDurationMins':200,'usedPercent':17}}}") == null);
        Check(Get("{}") == null);
        Console.WriteLine("8 offline parser checks OK.");
        if (args.Length == 0 || args[0] != "--live") return 0;
        var watch = Stopwatch.StartNew();
        var live = QuotaReader.Read();
        Console.WriteLine("Elapsed {0} ms",watch.ElapsedMilliseconds);
        if (live == null) { Console.WriteLine("No result"); return 1; }
        Console.WriteLine("Short={0} ShortReset={1} Week={2} WeekReset={3}", live.ShortRemaining, live.ShortReset, live.WeekRemaining, live.WeekReset);
        return 0;
    }
}
