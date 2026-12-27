using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

internal sealed class QuotaSnapshot
{
    public int? ShortRemaining, WeekRemaining;
    public DateTime? ShortReset, WeekReset;
    public DateTime Updated;
}

internal static class QuotaReader
{
    // One read-only stdio session. No shell, listening port, chat thread or saved credentials.
    private const int DeadlineMs = 12000;
    private const string Initialize =
        @"{""id"":1,""method"":""initialize"",""params"":{""clientInfo"":{""name"":""codex_quota_meter"",""title"":""Codex Quota Meter"",""version"":""0.3.0-preview.1""}}}";
    private const string ReadLimits =
        "{\"method\":\"initialized\"}\n{\"id\":2,\"method\":\"account/rateLimits/read\"}";

    private static string FindCodex()
    {
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OpenAI", "Codex", "bin");
        string newest = null;
        if (Directory.Exists(root))
        {
            foreach (string dir in Directory.GetDirectories(root))
            {
                string path = Path.Combine(dir, "codex.exe");
                if (File.Exists(path) && (newest == null || File.GetLastWriteTimeUtc(path) > File.GetLastWriteTimeUtc(newest)))
                    newest = path;
            }
        }
        if (newest != null) return newest;
        foreach (string entry in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            string dir = entry.Trim().Trim('"');
            if (dir.Length < 3 || dir[1] != ':' || (dir[2] != '\\' && dir[2] != '/')) continue;
            string path = Path.Combine(dir, "codex.exe");
            if (File.Exists(path)) return path;
        }
        return null;
    }

    public static QuotaSnapshot Read()
    {
        try
        {
            string path = FindCodex();
            if (path == null) return null;
            var command = new ProcessStartInfo(path, "app-server --stdio")
            {
                WorkingDirectory = Path.GetDirectoryName(path),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            using (Process process = Process.Start(command))
            {
                if (process == null) return null;
                try
                {
                    process.BeginErrorReadLine(); // Drain without logging any process output.
                    var clock = Stopwatch.StartNew();
                    var json = new JavaScriptSerializer();
                    Send(process, Initialize);
                    if (ReadResult(process, 1, clock, json) == null) return null;
                    Send(process, ReadLimits);
                    return Parse(ReadResult(process, 2, clock, json));
                }
                finally
                {
                    try { process.StandardInput.Close(); } catch (IOException) { }
                    if (!process.WaitForExit(650))
                    {
                        process.Kill();
                        process.WaitForExit(500);
                    }
                }
            }
        }
        catch (Exception) { return null; } // Offline, unavailable CLI or incompatible protocol.
    }

    private static void Send(Process process, string lines)
    {
        // UTF-8 without BOM, independent of the Windows console code page.
        byte[] bytes = Encoding.UTF8.GetBytes(lines + "\n");
        Stream stream = process.StandardInput.BaseStream;
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush();
    }

    private static Dictionary<string, object> ReadResult(Process process, int id, Stopwatch clock, JavaScriptSerializer json)
    {
        while (clock.ElapsedMilliseconds < DeadlineMs)
        {
            int budget = DeadlineMs - (int)clock.ElapsedMilliseconds;
            var pending = process.StandardOutput.ReadLineAsync();
            if (budget <= 0 || !pending.Wait(budget) || pending.Result == null) return null;
            var message = json.DeserializeObject(pending.Result) as Dictionary<string, object>;
            if (Object.Equals(Get(message, "id"), id) && Get(message, "method") == null)
                return Get(message, "result") as Dictionary<string, object>;
        }
        return null;
    }

    private static object Get(Dictionary<string, object> map, string key)
    {
        object value;
        return map != null && map.TryGetValue(key, out value) ? value : null;
    }

    internal static QuotaSnapshot Parse(Dictionary<string, object> result)
    {
        var all = Get(result, "rateLimitsByLimitId") as Dictionary<string, object>;
        var limits = Get(all, "codex") as Dictionary<string, object>;
        if (limits == null)
        {
            var legacy = Get(result, "rateLimits") as Dictionary<string, object>;
            string name = Get(legacy, "limitId") as string;
            if (name != "codex" && (!String.IsNullOrEmpty(name) || (all != null && all.Count > 0)))
                return null;
            limits = legacy;
        }

        var snapshot = new QuotaSnapshot { Updated = DateTime.Now };
        foreach (string role in new[] { "primary", "secondary" })
        {
            var window = Get(limits, role) as Dictionary<string, object>;
            int? minutes = Get(window, "windowDurationMins") as int?;
            int? used = Get(window, "usedPercent") as int?;
            if (!used.HasValue || (minutes != 300 && minutes != 10080)) continue;
            int remaining = 100 - Math.Max(0, Math.Min(100, used.Value));
            var stamp = Get(window, "resetsAt");
            DateTime? reset = null;
            if (stamp is int || stamp is long)
            {
                long seconds = Convert.ToInt64(stamp);
                if (seconds > 0 && seconds < 253402300800L)
                    reset = DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime;
            }
            if (minutes == 300) { snapshot.ShortRemaining = remaining; snapshot.ShortReset = reset; }
            else { snapshot.WeekRemaining = remaining; snapshot.WeekReset = reset; }
        }
        return snapshot.ShortRemaining.HasValue || snapshot.WeekRemaining.HasValue ? snapshot : null;
    }
}
