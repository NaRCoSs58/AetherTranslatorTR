using System.Collections.Concurrent;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>
    /// Mod yazılarını Türkçe dışında bir dile çevirir (ilk dil Rusça). Türkçe hattından ayrıdır: sözlük, ek düzeltme ve yazı tipi işleri
    /// buraya girmez. Oyuna dokunmaz; mod yöneticisine eklenecek ayrı bir klasör üretir. Oyunun kendi metinleri çevrilmez.
    /// </summary>
    public static class ModLanguagePack
    {
        /// <summary>Skyrim dosya adında dilin tam adını ("_russian"), Fallout 4 kısa kodunu ("_ru") kullanır.</summary>
        public sealed record Language(string Code, string Suffix, int CodePage);

        public static readonly Language Russian = new("ru", "russian", 1251);

        private static readonly Regex Source = new(
            @"^(interface\\translations\\.+_(english|en)\.txt|strings\\.+_(english|en)\.(il|dl)?strings)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex English = new(@"_(english|en)(?=\.[^.\\]+$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static bool Turkish(string path, byte[] bytes) =>
            (path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ? Encoding.Unicode : Encoding.UTF8).GetString(bytes).IndexOfAny(new[] { 'ğ', 'ş', 'ı', 'İ' }) >= 0;

        /// <summary>Modların İngilizce dil dosyaları: Data içindeki gevşek dosyalar ve oyunun kendisine ait olmayan arşivler.</summary>
        public static List<(string Path, byte[] Bytes)> Find(GameProfile profile, string installPath, Language language)
        {
            var found = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            var translated = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // modun kendi çevirisi varsa dokunulmaz
            string data = Path.Combine(installPath, "Data");
            if (!Directory.Exists(data)) return new();
            var official = profile.BasePluginNames.Concat(profile.OfficialDlcNames).Select(n => Path.GetFileNameWithoutExtension(n)!).ToList();
            bool Official(string file)
            {
                string name = Path.GetFileNameWithoutExtension(file);
                return name.StartsWith("cc", StringComparison.OrdinalIgnoreCase)
                    || official.Any(o => name.Equals(o, StringComparison.OrdinalIgnoreCase) || name.StartsWith(o + " - ", StringComparison.OrdinalIgnoreCase));
            }
            void Take(string path, Func<byte[]> read)
            {
                path = path.Replace('/', '\\');
                string other = Regex.Replace(path, "_(" + language.Suffix + "|" + language.Code + @")(?=\.[^.\\]+$)", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (other != path) { translated.Add(other); return; }
                if (Path.GetFileName(path).StartsWith("AetherTR_", StringComparison.OrdinalIgnoreCase)) return;
                if (Source.IsMatch(path) && !Official(Path.GetFileName(path).Split('_')[0])) found[path] = read();
            }
            foreach (string archive in Directory.GetFiles(data, "*" + profile.ArchiveExtension).Where(a => !Official(a)).OrderBy(a => a, StringComparer.OrdinalIgnoreCase))
            {
                using var reader = ArchiveFactory.Open(archive);
                foreach (var file in reader.Files) Take(file.VirtualPath, () => reader.ReadFile(file.VirtualPath));
            }
            foreach (string folder in new[] { "Interface\\Translations", "Strings" })
                if (Directory.Exists(Path.Combine(data, folder)))
                    foreach (string file in Directory.GetFiles(Path.Combine(data, folder)))
                        Take(Path.GetRelativePath(data, file), () => File.ReadAllBytes(file));
            // Türkçe yamamızın üstüne yazdığı dosya İngilizce kaynak sayılmaz.
            return found.Where(f => !translated.Contains(English.Replace(f.Key, "")) && !Turkish(f.Key, f.Value)).Select(f => (f.Key, f.Value)).ToList();
        }

        /// <summary>Çevrilen dosyaları <paramref name="output"/> altına yazar. Dönen: dosya ve çevrilen ayrı satır sayısı.</summary>
        public static async Task<(int Files, int Lines)> BuildAsync(GameProfile profile, string installPath, string output, Language language,
            IOnlineTranslator translator, IProgress<string>? progress = null, CancellationToken ct = default)
        {
            var sources = await Task.Run(() => Find(profile, installPath, language), ct);
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            Encoding strings = profile.DefaultUtf8Strings ? new UTF8Encoding(false) : Encoding.GetEncoding(language.CodePage);
            var done = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);
            using var gate = new SemaphoreSlim(4);
            async Task Translate(IEnumerable<string> texts)
            {
                await Task.WhenAll(texts.Where(t => t.Any(char.IsLetter) && !t.StartsWith('$') && !done.ContainsKey(t)).Distinct().Select(async text =>
                {
                    await gate.WaitAsync(ct);
                    try { if (await SegmentedTranslator.TranslateAsync(text, translator, null, ct) is { } t && TagProtector.ValidateTagParity(text, t)) done[text] = t; }
                    finally { gate.Release(); }
                }));
            }
            string Result(string text) => done.TryGetValue(text, out var t) ? t : text;

            int files = 0;
            foreach (var (path, bytes) in sources)
            {
                ct.ThrowIfCancellationRequested();
                files++;
                progress?.Report($"{files}/{sources.Count}: {Path.GetFileName(path)}");
                byte[] result;
                if (path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                {
                    // Menü (MCM) dosyası: "$anahtar<TAB>yazı" satırları, UTF-16.
                    using var reader = new StreamReader(new MemoryStream(bytes), Encoding.Unicode, true);
                    var lines = reader.ReadToEnd().Split("\r\n").Select(l => (Line: l, Tab: l.IndexOf('\t'))).ToList();
                    await Translate(lines.Where(l => l.Tab >= 0).Select(l => l.Line[(l.Tab + 1)..]));
                    string text = string.Join("\r\n", lines.Select(l => l.Tab < 0 ? l.Line : l.Line[..(l.Tab + 1)] + Result(l.Line[(l.Tab + 1)..])));
                    result = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(text)).ToArray();
                }
                else
                {
                    var kind = StringsFileCodec.DetectKind(path);
                    var rows = StringsFileCodec.Read(bytes, kind, new UTF8Encoding(false));
                    await Translate(rows.Select(r => r.Text));
                    foreach (var row in rows) row.Text = Result(row.Text);
                    result = StringsFileCodec.Write(rows, kind, strings);
                }
                string target = Path.Combine(output, English.Replace(path, m => "_" + (m.Groups[1].Length == 2 ? language.Code : language.Suffix)));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.WriteAllBytes(target, result);
            }
            return (files, done.Count);
        }
    }

    /// <summary>Anahtarsız Google çevirisi, hedef dil seçilebilir. Türkçe hattının motoruna dokunmaz.</summary>
    public sealed class LanguageTranslator : IOnlineTranslator, IDisposable
    {
        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };
        private readonly string _url;
        public LanguageTranslator(ModLanguagePack.Language language) =>
            _url = $"https://translate.googleapis.com/translate_a/single?client=gtx&sl=en&tl={language.Code}&dt=t";

        public TranslationEngineMode EngineMode { get; set; } = TranslationEngineMode.GoogleOnly;

        public async Task<bool> CheckInternetAsync(CancellationToken ct = default)
        {
            try { return (await TranslateAsync("Hello", ct)).Length > 0; }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException && !ct.IsCancellationRequested) { return false; }
        }

        public async Task<string> TranslateAsync(string englishText, CancellationToken ct = default)
        {
            using var content = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("q", englishText) });
            using var response = await _http.PostAsync(_url, content, ct);
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            return string.Concat(json.RootElement[0].EnumerateArray().Select(s => s[0].GetString()));
        }

        public async Task<List<string>> TranslateBatchAsync(IReadOnlyList<string> englishTexts, CancellationToken ct = default)
        {
            var result = new List<string>();
            foreach (string text in englishTexts) result.Add(await TranslateAsync(text, ct));
            return result;
        }

        public void Dispose() => _http.Dispose();
    }
}
