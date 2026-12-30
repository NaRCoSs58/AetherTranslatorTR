using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Deployment;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Games;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <param name="Entry">Satırın dosyadaki yeri; düzeltme bunu kullanır.</param>
    public sealed record RemainingLine(string Source, string Category, string Record, string EditorId, string Text, string? Known, string? MixedWord = null, string Kind = "", TranslatableEntry? Entry = null);

    public sealed class RemainingGroup
    {
        public int Total { get; set; }
        public int English { get; set; }
        /// <summary>Türkçe cümlenin içinde tek tük kalmış İngilizce sözcük; çoğu özel ad olabilir, bu yüzden ayrı sayılır.</summary>
        public int Mixed { get; set; }
        /// <summary>Tek satır bile İngilizceyken %100 yazmaz.</summary>
        public double TurkishPercent => Total == 0 || English == 0 ? 100 : Math.Min(99.9, Math.Floor(1000.0 * (Total - English) / Total) / 10);
    }

    public sealed class RemainingEnglishReport
    {
        public RemainingGroup All { get; } = new();
        public Dictionary<string, RemainingGroup> ByCategory { get; } = new();
        /// <summary>Ana oyun, DLC, Creation Club, Modlar.</summary>
        public Dictionary<string, RemainingGroup> ByKind { get; } = new();
        /// <summary>Türün içindeki metin çeşitleri: "Modlar" → "Kitaplar" → sayılar.</summary>
        public Dictionary<string, Dictionary<string, RemainingGroup>> ByKindCategory { get; } = new();
        /// <summary>Bilerek sayılmayanlar: neden → satır sayısı.</summary>
        public Dictionary<string, int> Skipped { get; } = new();
        public Dictionary<string, RemainingGroup> BySource { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<RemainingLine> Lines { get; } = new();
        /// <summary>Doğrusu bilinen yarım satırlar; LeftoverFixer bunları dosyalara yazar.</summary>
        public List<(TranslatableEntry Entry, string Now, string Fixed)> Fixable { get; } = new();
        internal List<DiscoveredPlugin> Plugins { get; } = new();
        /// <summary>Oyunun gösterdiği bütün metinler; dil denetimi bunları okur.</summary>
        public List<(TranslatableEntry Entry, string Text)> Texts { get; private set; } = new();
        internal void SetTexts(List<(TranslatableEntry Entry, string Text)> rows) => Texts = rows;

        /// <summary>Bütün satırlar, mod mod; oyuncunun not defterinde okuyabileceği düz yazı.</summary>
        public string ToText(string game)
        {
            var text = new System.Text.StringBuilder();
            text.AppendLine($"{game} - Türkçe denetimi ({DateTime.Now:dd.MM.yyyy HH:mm})").AppendLine($"Okunan metin: {All.Total:N0}   İngilizce kalan: {All.English:N0}   İçinde İngilizce sözcük olabilecek: {All.Mixed:N0}   Türkçe: %{All.TurkishPercent}").AppendLine();
            foreach (string kind in RemainingEnglishScanner.Kinds.Where(ByKind.ContainsKey))
            {
                var g = ByKind[kind];
                text.AppendLine($"{kind}: %{g.TurkishPercent} Türkçe ({g.Total:N0} metin, {g.English:N0} İngilizce, {g.Mixed:N0} yarım olabilir)");
                foreach (var c in ByKindCategory[kind].OrderBy(c => c.Value.TurkishPercent).ThenByDescending(c => c.Value.Total)) text.AppendLine($"    {c.Key}: %{c.Value.TurkishPercent} ({c.Value.English:N0} / {c.Value.Total:N0})");
            }
            text.AppendLine().AppendLine("Bilerek çevrilmeyenler (yüzdeye katılmaz):");
            foreach (var x in Skipped.OrderByDescending(x => x.Value)) text.AppendLine($"    {x.Key}: {x.Value:N0}");
            foreach (bool mixed in new[] { false, true })
            {
                text.AppendLine().AppendLine(mixed ? "=== İÇİNDE İNGİLİZCE SÖZCÜK OLABİLECEK SATIRLAR (bir kısmı özel addır) ===" : "=== İNGİLİZCE KALAN SATIRLAR ===");
                foreach (var source in Lines.Where(l => l.MixedWord != null == mixed).GroupBy(l => l.Source).OrderByDescending(g => g.Count()))
                {
                    text.AppendLine().AppendLine($"[{source.Key}] {source.Count()} satır");
                    foreach (var l in source) text.AppendLine($"  {l.Category}: {Short(l)}");
                }
            }
            return text.ToString();
        }

        public static string Short(RemainingLine l)
        {
            string text = Regex.Replace(Regex.Replace(l.Text, "<[^>]*>", " "), @"\s+", " ").Trim();
            int at = l.MixedWord == null ? 0 : Math.Max(0, text.IndexOf(l.MixedWord, StringComparison.Ordinal) - 60);
            return (l.MixedWord == null ? "" : $"({l.MixedWord}) ") + (at > 0 ? "..." : "") + (text.Length - at > 160 ? text.Substring(at, 160) + "..." : text[at..]);
        }
    }

    /// <summary>
    /// Oyunun ve modların şu an ekrana yazacağı metinleri okur ve İngilizce kalanları bulur; hiçbir dosyaya yazmaz.
    /// Özel adlar ("Whiterun", "Lydia") İngilizce sayılmaz: bir satır ancak gündelik İngilizce sözcük taşıyorsa ya da
    /// çeviri hafızasında farklı bir Türkçesi varsa kalmış kabul edilir.
    /// </summary>
    public static class RemainingEnglishScanner
    {
        public const string BaseGame = "Oyunun kendisi", Menus = "Menüler";

        // Türkçede de bulunan yazılışlar İngilizce kanıtı sayılmaz.
        private static readonly HashSet<string> Ambiguous = new(StringComparer.OrdinalIgnoreCase)
        { "not", "her", "on", "at", "an", "in", "as", "do", "he", "it", "by", "me", "of", "us", "major", "minor", "sir", "petty", "magicka", "bobby", "die", "ring", "perk", "elven", "terminal", "daedric", "grand" };

        // Türkçe cümlede doğal duran yazılışlar ("can sıkıntısı", "bu site") yarım kalmış çeviri sayılmaz.
        private static readonly HashSet<string> TurkishHomographs = new(StringComparer.OrdinalIgnoreCase)
        { "can", "his", "has", "say", "site", "role", "profile", "once", "per", "fun", "lot", "men", "win", "had", "bit", "mum", "set", "hit", "grip", "stand", "mama", "papa", "off", "sense", "nice", "and", "art", "but", "fit", "katana", "bat", "holding", "cover", "jam", "hard", "led", "ale", "listen", "sure", "one", "cut", "rid", "bad", "milord", "milady", "sir", "case", "bar", "son", "ton", "pay", "far", "var", "tip", "test", "plan", "park", "bone", "mana", "final", "video" };

        // "PROJECT-X/AUTOPSY-18b" dosya yolu değil, terminalde okunan belge kodudur.
        private static readonly Regex DocumentCode = new(@"^([A-Z]+-[A-Z]+/[A-Z]+-\w+|IN/OUT)$", RegexOptions.Compiled);

        private static readonly Regex WordRx = new(@"(?<![\p{L}'’])[A-Za-z]{2,}(?![\p{L}'’])", RegexOptions.Compiled);

        public static RemainingEnglishReport Scan(GameProfile profile, string install, IEnumerable<string>? extraFolders, TurkishGlossary glossary, TranslationCacheDb? memory,
            IProgress<string>? log = null, CancellationToken ct = default)
        {
            log?.Report("Eklentiler okunuyor…");
            string data = Path.Combine(install, "Data");
            var family = GameCatalog.GetFamily(profile.GameType);
            var order = PluginActivationChecker.LoadOrder(profile.GameType);
            var plugins = PluginScanner.ScanPlugins(profile, install, extraFolders)
                .Where(p => p.Category != PluginCategory.Mod || order.Count == 0 || order.ContainsKey(p.BaseName) || p.IsTextCarrier).ToList();
            foreach (var p in plugins) p.Selected = true;
            var workspace = PluginScanner.ExtractAllTranslatableText(profile, install, plugins, false);
            ct.ThrowIfCancellationRequested();

            log?.Report("Metinler denetleniyor…");
            var owners = plugins.GroupBy(p => p.FileName, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var entries = workspace.Entries.Concat(LooseMenus(data)).ToList();
            var shown = LooseInterface(data);
            LooseTables(data, entries, profile.GetStringsEncoding(false), shown);
            var rows = new List<(TranslatableEntry Entry, string Text)>(entries.Count);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in entries)
            {
                // Tarayıcı metin tablolarını ve ana menüyü özgün arşivden okur; oyun ise Data'daki gevşek kopyayı gösterir.
                string text = e.StringsFilePathInOutput.Length > 0 && shown.TryGetValue(e.StringsFilePathInOutput + "|" + (e.SourceKind == TextSourceKind.InterfaceText && e.RecordType != "CREDITS" ? e.InterfaceKey : e.StringId.ToString("X8")), out var loose) ? loose : e.OriginalText;
                if (string.IsNullOrWhiteSpace(text) || !seen.Add(e.UniqueKey)) continue;
                rows.Add((e, text));
            }

            var known = memory?.LoadForSourcesWithOlderScopes(rows.Where(r => !HasTurkishLetter(r.Text)).Select(r => r.Text).Distinct().ToList(), "tr", "") ?? new Dictionary<string, string>();
            var turkishWords = new HashSet<string>();
            var english = memory?.EnglishOnlyWords(out turkishWords) ?? new HashSet<string>();
            var report = new RemainingEnglishReport();
            report.Plugins.AddRange(plugins);
            report.SetTexts(rows);
            var rules = LeftoverRules.For(profile.GameType);
            var fixes = new string?[rows.Count];
            var terms = profile.GameType == GameType.Fallout4 && memory != null ? Performance.Fallout4Terms.Installed(memory.LoadAllPairs()) : null;
            var marks = new (bool Count, bool English, string? Known, string? Mixed)[rows.Count];
            var skipped = new string?[rows.Count];
            Parallel.For(0, rows.Count, new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, i =>
            {
                var (e, text) = rows[i];
                var probe = ReferenceEquals(text, e.OriginalText) ? e : new TranslatableEntry { RecordType = e.RecordType, SubrecordType = e.SubrecordType, EditorId = e.EditorId, InterfaceKey = e.InterfaceKey, SourceKind = e.SourceKind, OriginalText = text };
                // Eski motorun menüleri exe'den okunur; ekranda görünen Türkçeleri ayrı eklentide durur, burada sayılmaz.
                if (e.PluginFileName == GamebryoUiText.PluginName || e.StringsFilePathInOutput == GamebryoUiText.OblivionStringsXml || IsSceneName(e)) { skipped[i] = e.RecordType == "CREDITS" ? "Emeği geçenler (kişi adları)" : "Oyuncunun görmediği iç adlar"; return; }
                // Özgünü bilinen satır kendi İngilizcesiyle, moda gömülü satır hafızadaki eşiyle düzeltilir.
                string named = terms == null ? text : text != e.OriginalText ? Performance.Fallout4Terms.Fix(e.OriginalText, FalloutTermUnifier.Fix(e.OriginalText, text, GameType.Fallout4)) : terms.GetValueOrDefault(text, text);
                string better = rules.Fix(named);
                if (TurkishTextHeuristics.LooksTurkish(better)) better = ScreenTextCleaner.RuneText(TurkishProofreader.Fix(SpellingFixer.Fix(NameSuffixFixer.Fix(better))));
                if (better != text && (TagProtector.IsEngineSafe(text, better) || DocumentCode.IsMatch(text.Trim()))) fixes[i] = better;
                if (IsInternalName(text, EditorIdOf(e)) || IsHiddenRecord(e, text)) { skipped[i] = "Oyuncunun görmediği iç adlar"; return; }
                if (ContentAnalyzer.Classify(probe, true, family) != ContentDisposition.Translate) { skipped[i] = "Kod, etiket ve özgün kalan metinler (Ejderha dili gibi)"; return; }
                // Gevşek kopya özgünden farklıysa zaten çevrilmiştir; hafızadaki eşleşme yalnız özgün metin içindir.
                string? turkish = !ReferenceEquals(text, e.OriginalText) && !string.Equals(text, e.OriginalText, StringComparison.Ordinal) ? null : known.TryGetValue(text, out var k) ? k : glossary.TryExactMatch(text, out var g) ? g : null;
                bool left = IsEnglish(text, turkish, e.IsCharacterNameCandidate, english, turkishWords);
                string? mixed = left || e.IsCharacterNameCandidate ? null : MixedWord(text, english);
                // Oyun yapımcısının bilerek bozduğu ekranlar ("W¤lcom¤") ve elle onaylanmış özgün adlar eksik sayılmaz.
                string rest = left || mixed != null ? rules.WithoutKept(text) : text;
                if ((left || mixed != null) && (text.IndexOfAny(new[] { '¤', '§' }) >= 0 || rest != text && MixedWord(rest, english) == null &&
                    !WordRx.Matches(TagProtector.TokenPattern.Replace(rest, " ")).Any(m => TranslationAuditor.CommonEnglishWords.Contains(m.Value) && !Ambiguous.Contains(m.Value) && !TurkishHomographs.Contains(m.Value))))
                { left = false; mixed = null; skipped[i] = "Bilerek özgün kalan özel adlar"; }
                // Oyunun kendi menüsünde İngilizce kalmış satırın Türkçesi hafızada hazırsa o yazılır.
                if (left && fixes[i] == null && turkish != null && e.StringsFilePathInOutput.Contains("Translate_en", StringComparison.OrdinalIgnoreCase) && HasTurkishLetter(turkish) && text.Contains(' ') && TagProtector.IsEngineSafe(text.Trim(), turkish.Trim())) fixes[i] = text.Replace(text.Trim(), turkish.Trim());
                marks[i] = (true, left, turkish, mixed);
            });
            // "Kabul Et", "Mor Khazgur Mahzeni": Türkçe harfi olmayan ama başka bir satırın Türkçesi olan metinler ayıklanır.
            if (memory != null)
            {
                var translated = memory.FindTranslated(Enumerable.Range(0, rows.Count).Where(i => marks[i].English).Select(i => rows[i].Text).Distinct().ToList());
                for (int i = 0; i < rows.Count; i++) if (marks[i].English && translated.Contains(rows[i].Text)) marks[i].English = false;
            }
            for (int i = 0; i < rows.Count; i++) if (fixes[i] != null) report.Fixable.Add((rows[i].Entry, rows[i].Text, fixes[i]!));
            foreach (var g in skipped.Where(s => s != null).GroupBy(s => s!)) report.Skipped[g.Key] = g.Count();
            for (int i = 0; i < rows.Count; i++)
            {
                if (!marks[i].Count) continue;
                var (e, text) = rows[i];
                string category = CategoryOf(e), source = SourceOf(e, owners), kind = KindOf(e, owners);
                if (!report.ByKindCategory.TryGetValue(kind, out var kindCategories)) report.ByKindCategory[kind] = kindCategories = new();
                foreach (var group in new[] { report.All, Get(report.ByKind, kind), Get(kindCategories, category), Get(report.ByCategory, category), Get(report.BySource, source) }) { group.Total++; if (marks[i].English) group.English++; else if (marks[i].Mixed != null) group.Mixed++; }
                if (marks[i].English || marks[i].Mixed != null)
                    report.Lines.Add(new RemainingLine(source, category, e.RecordType + (e.SubrecordType.Length > 0 && !e.RecordType.Contains(':') ? ":" + e.SubrecordType : ""), EditorIdOf(e), text, marks[i].Known, marks[i].English ? null : marks[i].Mixed, kind, e));
            }
            return report;
        }

        private static RemainingGroup Get(Dictionary<string, RemainingGroup> all, string key) => all.TryGetValue(key, out var g) ? g : all[key] = new RemainingGroup();

        private static bool HasTurkishLetter(string text) => text.IndexOfAny("çğıöşüÇĞİÖŞÜ".ToCharArray()) >= 0;

        /// <summary>Sahne ve konuşma yöneten görevlerin adı günlükte görünmez.</summary>
        private static bool IsSceneName(TranslatableEntry e) => (e.RecordType.StartsWith("QUST") && (e.RecordType.Contains("FULL") || e.SubrecordType == "FULL") && Regex.IsMatch(EditorIdOf(e), "Dialogue|Scene|Post$")) || e.RecordType == "CREDITS";

        /// <summary>Köşeli ayraçlı görev adları, sabit nesne yolları ve kod adı taşıyan satırlar yalnız oyunun düzenleyicisinde görünür.</summary>
        internal static bool IsHiddenRecord(TranslatableEntry e, string text) => e.RecordType.StartsWith("SCOL") || Regex.IsMatch(text, @"\p{L}+\d*_\p{L}+_\p{L}+") && !text.Contains('\n') && text.Length < 160 ||
            e.RecordType.StartsWith("QUST:FULL") && (Regex.IsMatch(text.Trim(), @"^\[.*\]$") || Regex.IsMatch(EditorIdOf(e), @"^(?:DLC\d+)?RE[A-Z]"));

        /// <summary>"DB06GabriellaTopic1", "WaterDamage" ve deneme kayıtları: oyunun içinde kullanılan, oyuncunun görmediği adlar.</summary>
        internal static bool IsInternalName(string text, string editorId) =>
            Regex.IsMatch(text.Trim(), @"^(?=.*(?:\p{Ll}\p{Lu}|\p{L}\d))[\p{L}\d_]+$") || Regex.IsMatch(editorId, @"^(?:Test|QA|zz)", RegexOptions.None);

        /// <param name="turkish">Bu metnin hafızadaki ya da sözlükteki Türkçesi; yoksa boş.</param>
        internal static bool IsEnglish(string text, string? turkish, bool characterName, IReadOnlySet<string> english, IReadOnlySet<string>? turkishWords = null)
        {
            string plain = TagProtector.TokenPattern.Replace(text, " ");
            var words = WordRx.Matches(plain).Select(m => m.Value).ToList();
            if (words.Count == 0) return false;
            if (HasTurkishLetter(plain) || TurkishTextHeuristics.LooksTurkish(plain)) return TurkishTextHeuristics.HasMixedEnglishClause(text);
            if (characterName) return false; // kişi adları özgün kalır
            // Hafızada Türkçe bir satırın daha düzgün Türkçesi de bulunabilir ("Teskin Etme"); İngilizceye benzeyen sözcük aranır.
            if (turkish != null) return !string.Equals(Simple(turkish), Simple(text), StringComparison.OrdinalIgnoreCase) && (turkishWords == null || words.Any(w => w.Length > 2 && !turkishWords.Contains(w)));
            return words.Any(w => english.Contains(w) || TranslationAuditor.CommonEnglishWords.Contains(w) && !Ambiguous.Contains(w));
        }

        internal static string? MixedWord(string text, IReadOnlySet<string> english)
        {
            // Süslü ilk harfi resim olan kitaplarda "R" + "aven" gibi bölünmüş sözcükler atlanır.
            string plain = TagProtector.TokenPattern.Replace(Regex.Replace(text, @"<img[^>]*>\s*\w*|\[[^\]]*\]|\{[^}]*\}|https?://\S+|""[^""\r\n]{1,60}""|\b\p{Lu}\w*(?:-\w+)+|\b\w+_\w+\b", " "), " ");
            if (ContentAnalyzer.CollectMixedDovahzulWords(plain).Count > 2) return null;
            return WordRx.Matches(plain).Select(m => m.Value).FirstOrDefault(w => english.Contains(w) && !Ambiguous.Contains(w) && !TurkishHomographs.Contains(w));
        }

        // Metin tablolarında kayıt adı "BOOK:DESC (QABook)" biçiminde bağlam içinde gelir.
        private static string EditorIdOf(TranslatableEntry e) => e.EditorId.Length > 0 ? e.EditorId : Regex.Match(e.RecordType, @"\(([^)]*)\)").Groups[1].Value;

        private static string Simple(string s) => Regex.Replace(s, @"[\W_]+", "");

        internal static string CategoryOf(TranslatableEntry e)
        {
            if (e.SourceKind == TextSourceKind.InterfaceText) return Menus;
            if (e.SourceKind == TextSourceKind.PapyrusScript) return "Ekran iletileri";
            string record = e.RecordType.Split(':', '/')[0], sub = e.RecordType.Contains(':') ? e.RecordType[(e.RecordType.IndexOf(':') + 1)..] : e.SubrecordType;
            return record switch
            {
                "INFO" => sub.StartsWith("NAM1") ? "Konuşmalar" : "Konuşma seçenekleri",
                "DIAL" => "Konuşma seçenekleri",
                "QUST" => "Görevler",
                "BOOK" => sub.StartsWith("FULL") ? "Eşyalar" : "Kitaplar",
                "MESG" or "LSCR" => "Ekran iletileri",
                "NPC_" or "FACT" or "RACE" or "CLAS" => "Karakterler",
                "CELL" or "WRLD" or "REFR" or "LCTN" or "REGN" => "Yerler",
                "SPEL" or "MGEF" or "ENCH" or "PERK" or "SHOU" or "WOOP" or "AVIF" => "Büyü ve yetenekler",
                "GMST" => Menus,
                _ => "Eşyalar"
            };
        }

        public static readonly string[] Kinds = { "Ana oyun", "DLC", "Creation Club", "Modlar" };

        internal static string KindOf(TranslatableEntry e, IReadOnlyDictionary<string, DiscoveredPlugin> owners) => owners.TryGetValue(e.PluginFileName, out var p)
            ? Kinds[(int)p.Category]
            : SourceOf(e, owners) == BaseGame ? Kinds[0] : Kinds[3];

        private static string SourceOf(TranslatableEntry e, IReadOnlyDictionary<string, DiscoveredPlugin> owners)
        {
            if (owners.TryGetValue(e.PluginFileName, out var p))
                return p.Category == PluginCategory.Mod ? p.ModDisplayName.Length > 0 ? p.ModDisplayName : p.BaseName : p.Category == PluginCategory.CreationClub ? "Creation Club" : p.Category == PluginCategory.OfficialDlc ? p.BaseName : BaseGame;
            string file = e.StringsFilePathInOutput;
            if (file.Length == 0) return e.PluginFileName;
            string name = Path.GetFileNameWithoutExtension(file);
            if (name.StartsWith("Translate_", StringComparison.OrdinalIgnoreCase) || name.Equals("credits", StringComparison.OrdinalIgnoreCase)) return BaseGame;
            return Regex.Replace(name, "_(english|en)$", "", RegexOptions.IgnoreCase);
        }

        /// <summary>Data\Interface içindeki, oyunun gerçekten okuduğu menü metinleri: "dosya|anahtar" → metin.</summary>
        internal static Dictionary<string, string> LooseInterface(string data)
        {
            var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string dir = Path.Combine(data, "Interface");
            if (!Directory.Exists(dir)) return found;
            foreach (string file in Directory.EnumerateFiles(dir, "Translate_en*.txt"))
                try { foreach (var line in InterfaceTextCodec.Read(File.ReadAllBytes(file)).Lines) if (line.Key != null && line.Value != null) found[Path.Combine("Interface", Path.GetFileName(file)) + "|" + line.Key] = line.Value; }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
            // Modun kendisinin denetlediği dosya İngilizce kalır; oyunda yanındaki Türkçe dosyamız okunur.
            string mods = Path.Combine(dir, "Translations");
            foreach (string ours in Directory.Exists(mods) ? Directory.EnumerateFiles(mods, Deployment.CheckedLanguageFiles.Prefix + "*.txt") : Array.Empty<string>())
                try { foreach (var line in InterfaceTextCodec.Read(File.ReadAllBytes(ours)).Lines) if (line.Key != null && line.Value != null) found[Path.Combine("Interface", "Translations", Path.GetFileName(ours)[Deployment.CheckedLanguageFiles.Prefix.Length..]) + "|" + line.Key] = line.Value; }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
            string credits = Path.Combine(dir, CreditsTextCodec.FileName);
            try { if (File.Exists(credits)) foreach (var (index, text) in CreditsTextCodec.ReadHeadings(File.ReadAllBytes(credits))) found[Path.Combine("Interface", CreditsTextCodec.FileName) + "|" + index.ToString("X8")] = text; }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
            return found;
        }

        private static void LooseTables(string data, IEnumerable<TranslatableEntry> entries, System.Text.Encoding encoding, Dictionary<string, string> shown)
        {
            foreach (string rel in entries.Where(e => e.SourceKind is TextSourceKind.StringsFile or TextSourceKind.DlStringsFile or TextSourceKind.IlStringsFile).Select(e => e.StringsFilePathInOutput).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string file = Path.Combine(data, rel);
                if (!File.Exists(file)) continue;
                try { foreach (var item in StringsFileCodec.Read(File.ReadAllBytes(file), StringsFileCodec.DetectKind(file), encoding)) shown[rel + "|" + item.Id.ToString("X8")] = item.Text; }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
            }
        }

        /// <summary>Data'ya yerleştirilmiş mod menüleri (MCM Helper, SKSE / F4SE eklentileri); çeviri taraması bunları mod klasöründen okur.</summary>
        private static IEnumerable<TranslatableEntry> LooseMenus(string data)
        {
            var list = new List<TranslatableEntry>();
            foreach (var (rel, file) in MenuJsonCodec.FindIn(data))
                try { foreach (var t in MenuJsonCodec.Read(File.ReadAllBytes(file), rel)) list.Add(New($"MENUJSON::{rel}::{t.Index}", rel, t.Path, t.Value)); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            foreach (string sub in new[] { "SKSE", "F4SE" })
            {
                string dir = Path.Combine(data, sub, "Plugins");
                if (!Directory.Exists(dir)) continue;
                foreach (string file in Directory.EnumerateFiles(dir, "*.txt").Where(f => Regex.IsMatch(f, @"_(en|english)\.txt$", RegexOptions.IgnoreCase)))
                    try
                    {
                        string rel = Path.GetRelativePath(data, file);
                        foreach (var line in InterfaceTextCodec.Read(File.ReadAllBytes(file)).Lines)
                            if (line.Key != null && !string.IsNullOrWhiteSpace(line.Value)) list.Add(New($"INTERFACE::{rel}::{line.Index}::{line.Key}", rel, line.Key, line.Value));
                    }
                    catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
            }
            return list;

            static TranslatableEntry New(string key, string rel, string name, string text) =>
                new() { UniqueKey = key, PluginFileName = "Interface", SourceKind = TextSourceKind.InterfaceText, StringsFilePathInOutput = rel, InterfaceKey = name, RecordType = "INTERFACE", OriginalText = text };
        }
    }
}