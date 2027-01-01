using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>
    /// Windows sürücü deposundaki eski ve kullanılmayan paketleri bulur (pnputil, salt okunur).
    /// pnputil çıktısı Windows diline göre değiştiği için etiketlere değil değerlere bakılır.
    /// </summary>
    public static class OldDrivers
    {
        public sealed class Package
        {
            public string Published = "", Original = "", Provider = "", ClassName = "", ClassGuid = "", VersionText = "";
            public DateTime Date;
            public Version Version = new(0, 0);
            public long Bytes;
            /// <summary>Ekran, ses, ağ, yonga ve disk sürücüleri: yalnız gösterilir, silinmez.</summary>
            public bool Protected => ProtectedClasses.Contains(ClassGuid) || Platform.IsMatch(Provider);
        }

        private static readonly HashSet<string> ProtectedClasses = new(StringComparer.OrdinalIgnoreCase)
        {
            "{4d36e968-e325-11ce-bfc1-08002be10318}", // ekran
            "{4d36e96c-e325-11ce-bfc1-08002be10318}", // ses
            "{4d36e972-e325-11ce-bfc1-08002be10318}", // ağ
            "{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}", // bluetooth
            "{4d36e97d-e325-11ce-bfc1-08002be10318}", // sistem (yonga seti)
            "{4d36e96a-e325-11ce-bfc1-08002be10318}", // disk denetleyicisi
            "{4d36e97b-e325-11ce-bfc1-08002be10318}", // depolama
            "{36fc9e60-c465-11cf-8056-444553540000}", // USB
            "{f2e7dd72-6468-4e36-b6f1-6488f42c1b52}", // aygıt yazılımı
            "{e2f84ce7-8efa-411c-aa69-97454ca4cb57}", // uzantı
            "{5c4c3332-344d-483c-8739-259e934c9cc8}", // yazılım bileşeni
            "{5989fce8-9cd0-467d-8a6a-5419e31529d4}", // ses işleme
        };

        // Ekran kartı ve yonga üreticilerinin yardımcı sürücüleri başka sınıflarda durur; onlar da korunur.
        private static readonly Regex Platform = new(@"NVIDIA|Intel|AMD|Advanced Micro", RegexOptions.IgnoreCase);
        private static readonly Regex Oem = new(@"\boem\d+\.inf\b", RegexOptions.IgnoreCase);

        public static List<Package> Parse(string enumDrivers)
        {
            var list = new List<Package>();
            foreach (var block in Regex.Split(enumDrivers.Replace("\r", ""), @"\n\s*\n"))
            {
                var values = block.Split('\n').Where(l => l.Contains(':'))
                    .Select(l => l[(l.IndexOf(':') + 1)..].Trim()).ToList();
                int first = values.FindIndex(v => Oem.IsMatch(v));
                if (first < 0 || values.Count < first + 4) continue;
                var p = new Package
                {
                    Published = values[first].ToLowerInvariant(),
                    Original = values[first + 1].ToLowerInvariant(),
                    Provider = values[first + 2],
                    ClassName = values[first + 3],
                    ClassGuid = values.FirstOrDefault(v => Regex.IsMatch(v, @"^\{[0-9a-fA-F-]{36}\}$")) ?? ""
                };
                var m = values.Select(v => Regex.Match(v, @"^(\d{2}/\d{2}/\d{4})\s+(\d+(\.\d+){1,3})$")).FirstOrDefault(x => x.Success);
                if (m == null) continue;
                DateTime.TryParseExact(m.Groups[1].Value, "MM/dd/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out p.Date);
                if (Version.TryParse(m.Groups[2].Value, out var ver)) p.Version = ver;
                p.VersionText = m.Value;
                list.Add(p);
            }
            return list;
        }

        /// <summary>Hiçbir aygıtın kullanmadığı VE aynı sürücünün daha yenisi bulunan paketler.</summary>
        public static List<Package> Select(IReadOnlyList<Package> all, string enumDevices)
        {
            var used = Oem.Matches(enumDevices).Select(m => m.Value.ToLowerInvariant()).ToHashSet();
            // Aygıt listesi boşsa neyin kullanıldığı bilinmiyor: hiçbir şey önerilmez.
            if (used.Count == 0) return new List<Package>();
            return all.Where(p => !used.Contains(p.Published) && all.Any(o => o.Original == p.Original &&
                (o.Date > p.Date || (o.Date == p.Date && o.Version > p.Version)))).ToList();
        }

        public static List<Package> Scan()
        {
            var old = Select(Parse(PnpUtil("/enum-drivers")), PnpUtil("/enum-devices /drivers"));
            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var repository = Path.Combine(windows, "System32", "DriverStore", "FileRepository");
            foreach (var p in old)
            {
                try
                {
                    var inf = File.ReadAllBytes(Path.Combine(windows, "INF", p.Published));
                    var folder = Directory.EnumerateDirectories(repository, p.Original + "_*").FirstOrDefault(d =>
                    {
                        var copy = Path.Combine(d, p.Original);
                        return File.Exists(copy) && File.ReadAllBytes(copy).AsSpan().SequenceEqual(inf);
                    });
                    if (folder != null) p.Bytes = new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return old;
        }

        /// <summary>
        /// Her paketi önce yedekler, yedek başarılıysa siler (/force ve /uninstall yok). Yönetici onayı Windows'tan istenir.
        /// Komutlar dosyaya yazılmaz: yönetici olarak çalışan şeyi sonradan kimse değiştiremez.
        /// </summary>
        public static void BackUpAndDelete(IEnumerable<Package> packages, string backupFolder)
        {
            var steps = new List<string>();
            foreach (var p in packages.Where(p => !p.Protected && Regex.IsMatch(p.Published, @"^oem\d+\.inf$")))
            {
                var folder = Path.Combine(backupFolder, Path.GetFileNameWithoutExtension(p.Published));
                Directory.CreateDirectory(folder);
                steps.Add($"(pnputil /export-driver {p.Published} \"{folder}\" && pnputil /delete-driver {p.Published})");
            }
            if (steps.Count == 0) return;
            var system = Environment.SystemDirectory;
            using var process = Process.Start(new ProcessStartInfo(Path.Combine(system, "cmd.exe"), "/d /c \"" + string.Join(" & ", steps) + "\"")
            { UseShellExecute = true, Verb = "runas", WorkingDirectory = system, WindowStyle = ProcessWindowStyle.Hidden });
            process?.WaitForExit();
        }

        private static string PnpUtil(string arguments)
        {
            using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "pnputil.exe"), arguments)
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })!;
            var text = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0 ? text : "";
        }
    }
}
