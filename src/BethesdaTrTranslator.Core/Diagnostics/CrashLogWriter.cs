using System;
using System.IO;
using System.Text;

namespace BethesdaTrTranslator.Core.Diagnostics
{
    public static class CrashLogWriter
    {
        public static string GetLogDirectory() => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppIdentity.DataFolder, "logs");

        public static string? TryWrite(Exception exception, string source, bool terminating = false)
            => TryWriteToDirectory(GetLogDirectory(), exception, source, terminating);

        public static string? TryWriteToDirectory(string directory, Exception exception, string source, bool terminating = false)
        {
            try
            {
                Directory.CreateDirectory(directory);
                string stem = $"crash_{DateTime.Now:yyyyMMdd_HHmmss}";
                var text = new StringBuilder()
                    .AppendLine($"Saat: {DateTimeOffset.Now:O}")
                    .AppendLine($"Kaynak: {source}")
                    .AppendLine($"Süreç sonlanıyor: {terminating}")
                    .AppendLine("İstisna ve stack trace:")
                    .AppendLine(exception.ToString())
                    .ToString();
                for (int suffix = 0; suffix < 1000; suffix++)
                {
                    string name = suffix == 0 ? $"{stem}.log" : $"{stem}_{suffix:00}.log";
                    string path = Path.Combine(directory, name);
                    try
                    {
                        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
                        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
                        writer.Write(text);
                        return path;
                    }
                    catch (IOException) when (File.Exists(path))
                    {
                        // Another crash handler already reserved this timestamp; try a new suffix.
                    }
                }
                return null;
            }
            catch
            {
                return null;
            }
        }
    }
}
