using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Deployment.Health
{
    public static class CrashDiagnosticService
    {
        public static IReadOnlyList<HealthFinding> Collect(GameProfile profile, string installPath, int days = 30)
        {
            var findings = new List<HealthFinding>();
            var processNames = new HashSet<string>(profile.ExecutableNames.Select(name => Path.GetFileName(name))
                .Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name!), StringComparer.OrdinalIgnoreCase);
            DateTime since = DateTime.UtcNow.AddDays(-Math.Clamp(days, 1, 180));
            CollectWerReports(profile, processNames, since, findings);
            CollectCrashDumps(processNames, since, findings);
            if (OperatingSystem.IsWindows()) CollectApplicationEvents(processNames, since, findings);
            if (findings.Count == 0)
                findings.Add(new HealthFinding { Severity = HealthSeverity.Information, Area = "Crash data", Message = "No matching crash dump, WER report, or recent Application event was found.", Recommendation = "A quiet process exit may not create WER data. Do not infer a cause without a matching game-process record." });
            return findings.OrderByDescending(f => f.Path != null && File.Exists(f.Path) ? File.GetLastWriteTimeUtc(f.Path) : DateTime.MinValue).ToArray();
        }

        private static void CollectCrashDumps(HashSet<string> processNames, DateTime since, List<HealthFinding> findings)
        {
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrashDumps");
            if (!Directory.Exists(root)) return;
            foreach (string file in SafeFiles(root, "*.dmp", SearchOption.TopDirectoryOnly))
            {
                try
                {
                    var info = new FileInfo(file);
                    string process = Path.GetFileName(file).Split('.')[0];
                    if (info.LastWriteTimeUtc < since || !processNames.Contains(process + ".exe")) continue;
                    findings.Add(new HealthFinding { Severity = HealthSeverity.Warning, Area = "Crash dump", Message = $"Matching dump found: {Path.GetFileName(file)} ({info.Length:N0} bytes). The dump is not parsed by this build.", Recommendation = "Keep the dump private; share only a redacted diagnostic extract.", Path = file });
                }
                catch { }
            }
        }

        private static void CollectWerReports(GameProfile profile, HashSet<string> processNames, DateTime since, List<HealthFinding> findings)
        {
            foreach (string root in new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "WER", "ReportArchive"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "WER", "ReportQueue"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows", "WER", "ReportArchive"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows", "WER", "ReportQueue")
            })
            {
                if (!Directory.Exists(root)) continue;
                foreach (string file in SafeFiles(root, "Report.wer", SearchOption.AllDirectories).Take(500))
                {
                    try
                    {
                        var info = new FileInfo(file);
                        if (info.LastWriteTimeUtc < since) continue;
                        string body = File.ReadAllText(file);
                        string? app = processNames.FirstOrDefault(n => body.Contains(n, StringComparison.OrdinalIgnoreCase));
                        if (app == null) continue;
                        string exception = ReadWerValue(body, "故障コード") ?? ReadWerValue(body, "Exception Code") ?? "not recorded";
                        string module = ReadWerValue(body, "Fault Module Name") ?? ReadWerValue(body, "Modül adı") ?? "not recorded";
                        findings.Add(new HealthFinding
                        {
                            Severity = HealthSeverity.Warning,
                            Area = "Windows Error Reporting",
                            Message = $"{app}: exception {exception}; module {module}.",
                            Recommendation = "This report is evidence for that process only; correlate it with the time of the user's failure.",
                            Path = file
                        });
                    }
                    catch { }
                }
            }
        }

        private static string? ReadWerValue(string body, string key)
        {
            foreach (string line in body.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = line.Trim();
                if (trimmed.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase)) return trimmed[(key.Length + 1)..].Trim('"', ' ');
            }
            return null;
        }

        private static void CollectApplicationEvents(HashSet<string> processNames, DateTime since, List<HealthFinding> findings)
        {
            string executable = Path.Combine(Environment.SystemDirectory, "wevtutil.exe");
            if (!File.Exists(executable)) return;
            var start = new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            start.ArgumentList.Add("qe");
            start.ArgumentList.Add("Application");
            start.ArgumentList.Add("/q:*[System[(EventID=1000 or EventID=1001 or EventID=1002 or EventID=1026)]]");
            start.ArgumentList.Add("/f:xml");
            start.ArgumentList.Add("/c:250");
            try
            {
                using var process = Process.Start(start);
                if (process == null) return;
                var outputTask = process.StandardOutput.ReadToEndAsync();
                if (!process.WaitForExit(5000)) { process.Kill(entireProcessTree: true); return; }
                string xml = outputTask.GetAwaiter().GetResult();
                if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(xml)) return;
                foreach (XElement evt in ParseEventXml(xml))
                {
                    string raw = evt.ToString(SaveOptions.DisableFormatting);
                    string? processName = processNames.FirstOrDefault(n => raw.Contains(n, StringComparison.OrdinalIgnoreCase));
                    if (processName == null) continue;
                    string time = (string?)evt.Element("System")?.Element("TimeCreated")?.Attribute("SystemTime") ?? string.Empty;
                    if (DateTime.TryParse(time, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out var parsed) && parsed < since) continue;
                    string id = (string?)evt.Element("System")?.Element("EventID") ?? "?";
                    string provider = (string?)evt.Element("System")?.Element("Provider")?.Attribute("Name") ?? "Windows Application";
                    string data = string.Join("; ", evt.Descendants().Where(x => x.Name.LocalName == "Data")
                        .Select(x => $"{(string?)x.Attribute("Name") ?? "Data"}={(string?)x ?? string.Empty}").Take(12));
                    findings.Add(new HealthFinding
                    {
                        Severity = HealthSeverity.Warning,
                        Area = "Windows Application event",
                        Message = $"{processName}, event {id} ({provider}) at {time}. {data}",
                        Recommendation = "Match the timestamp and process name before treating this as the reported game failure."
                    });
                }
            }
            catch { /* Event log access can be denied; the report remains useful without it. */ }
        }

        internal static IReadOnlyList<XElement> ParseEventXml(string xml)
        {
            try
            {
                string wrapped = "<root>" + xml + "</root>";
                return XDocument.Parse(wrapped).Root!.Elements().Where(x => x.Name.LocalName == "Event").ToArray();
            }
            catch { return Array.Empty<XElement>(); }
        }

        private static IEnumerable<string> SafeFiles(string root, string pattern, SearchOption option)
        {
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(root, pattern, option).Take(2000).ToArray(); }
            catch { yield break; }
            foreach (string file in files) yield return file;
        }
    }
}
