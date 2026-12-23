using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using BethesdaTrTranslator.Core.Formats;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Translation
{
    public sealed class GlossaryLoadReport
    {
        public int BuiltInCount { get; set; }
        public int ExternalFilesScanned { get; set; }
        public int ExternalTermsLoaded { get; set; }
        public int TotalTerms { get; set; }
        public List<string> ScannedFiles { get; } = new();
    }

    /// <summary>
    /// Game-scoped Turkish Bethesda glossary (Skyrim, each Fallout title, and both Oblivion profiles) and external
    /// dictionary scanner (.json, .csv, .tsv, .txt, xTranslator .xml, paired .STRINGS).
    /// </summary>
    public sealed class TurkishGlossary
    {
        private readonly Dictionary<string, string> _exactTerms = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<(string Term, Lazy<Regex> Pattern, string Replacement)>> _phraseRulesByFirstWord = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<(string Term, Lazy<Regex> Pattern, string Replacement)> _unindexedPhraseRules = new();
        private static readonly Regex PhraseWordRx = new(@"[\p{L}\p{N}]+", RegexOptions.Compiled);
        private GameFamily _loadedFamily = GameFamily.Skyrim;
        private ProtectedNameSet _protectedNames = ProtectedNameSet.Empty;

        /// <summary>Names the post-translation consistency pass must never rewrite (set per pipeline run).</summary>
        public void SetProtectedNames(ProtectedNameSet names) => _protectedNames = names ?? ProtectedNameSet.Empty;

        private static readonly (Regex Pattern, string Replacement)[] SkyrimLoreNormalizers =
        {
            (new Regex(@"\bEjderha\s*do[ğg]an\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Ejderdoğan"),
            (new Regex(@"\bEjder\s*do[ğg]an\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Ejderdoğan"),
            (new Regex(@"\bBeyaz\s*ko[şs]u\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Akçay"),
            (new Regex(@"\bR[üu]zgar\s*mi[ğg]fer\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Miğferyeli"),
            (new Regex(@"\bK[ıi][şs]\s*tut[uü][şs]\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Kışhisar"),
            (new Regex(@"\b[ŞS]afak\s*y[ıi]ld[ıi]z[ıi]?\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Seheryıldızı"),
            (new Regex(@"\bF[ıi]rt[ıi]na\s*pelerinliler\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Fırtınapelerinler"),
            (new Regex(@"\bF[ıi]rt[ıi]na\s*pelerin\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Fırtınapelerin"),
            (new Regex(@"\bH[ıi]rs[ıi]zlar\s*Loncas[ıi]\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Hırsızlar Loncası"),
            (new Regex(@"\bKaranl[ıi]k\s*Karde[şs]lik\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Karanlık Kardeşlik"),
            (new Regex(@"\bKadim\s*Par[şs][öo]men\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Kadim Tomar"),
            (new Regex(@"\bRuh\s*(Ta[şs][ıi]|cevheri)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Ruh Cevheri"),
            (new Regex(@"\bKilit\s*(se[çc]ici|a[çc][ıi]c[ıi])\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Maymuncuk"),
            (new Regex(@"\bB[üu]y[üu]\s*kitab[ıi]\s*:", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Büyü Kitabı:"),
            (new Regex(@"\bDayanma\s*g[üu]c[üu]\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Kuvvet"),
            (new Regex(@"\bEjderha\s*ruhu\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Ejderha Ruhu"),
            (new Regex(@"\bK[ıi][şs]kale\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Kışhisar"),
            (new Regex(@"\bB[üu]y[üu]'y[ıia]\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Büyüyü")
        };

        private static readonly (Regex Pattern, string Replacement)[] FalloutLoreNormalizers =
        {
            (new Regex(@"\b(?:Elektrikli|Enerji)\s*Z[ıi]rh[ıi]?\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Güç Zırhı"),
            (new Regex(@"\b(?:[ÇC]elik\s*Karde[şs]lik|Demir\s*Karde[şs]li[ğg]i?)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Çelik Kardeşliği"),
            (new Regex(@"\b[ÖO]l[üu]m\s*pen[çc]esi\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Ölümpençesi"),
            (new Regex(@"\bVah[şs]i\s*(?:Hortlak|Zombi)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Vahşi Gulyabani"),
            (new Regex(@"\bF[üu]zyon\s*[ÇC]ekirdekleri?\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Füzyon Çekirdeği"),
            (new Regex(@"\bTel\s*tokalar\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Tel Tokalar"),
            (new Regex(@"\bRadyo\s*akrep\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Radyoakrep"),
            (new Regex(@"\bHolotayt([ıiu]|n[ıiu])?\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Kayıt Kaseti"),
            (new Regex(@"\bKaseti'in([ei])\b", RegexOptions.IgnoreCase | RegexOptions.Compiled), "Kaseti'n$1")
        };

        public int Count => _exactTerms.Count;
        public GameFamily ActiveGameFamily => _loadedFamily;

        public int LoadEmbeddedDefault() => LoadEmbeddedForFamily(GameFamily.Skyrim);

        public int LoadEmbeddedForFamily(GameFamily family)
        {
            if (_loadedFamily != family)
            {
                _exactTerms.Clear();
                _phraseRulesByFirstWord.Clear();
                _unindexedPhraseRules.Clear();
            }
            _loadedFamily = family;
            int added = 0;

            if (family == GameFamily.Skyrim)
            {
                added += LoadEmbeddedResource("BethesdaTrTranslator.Core.Resources.skyrim_tr_glossary.json");
            }
            else if (family is GameFamily.Fallout4 or GameFamily.Fallout76 or GameFamily.Fallout3 or GameFamily.FalloutNV)
            {
                added += LoadEmbeddedResource("BethesdaTrTranslator.Core.Resources.fallout_tr_glossary.json");
                string resource = family switch
                {
                    GameFamily.Fallout3 => "fallout3_tr_glossary.json",
                    GameFamily.FalloutNV => "falloutnv_tr_glossary.json",
                    GameFamily.Fallout4 => "fallout4_tr_glossary.json",
                    _ => "fallout76_tr_glossary.json"
                };
                added += LoadEmbeddedResource($"BethesdaTrTranslator.Core.Resources.{resource}");
            }
            else if (family == GameFamily.OblivionClassic)
                added += LoadEmbeddedResource("BethesdaTrTranslator.Core.Resources.oblivion_classic_tr_glossary.json");
            else if (family == GameFamily.OblivionRemastered)
                added += LoadEmbeddedResource("BethesdaTrTranslator.Core.Resources.oblivion_remastered_tr_glossary.json");

            RebuildPhraseRules();
            return added;
        }

        private int LoadEmbeddedResource(string resName)
        {
            var asm = typeof(TurkishGlossary).Assembly;
            using Stream? stream = asm.GetManifestResourceStream(resName);
            if (stream == null) return 0;

            using var reader = new StreamReader(stream, Encoding.UTF8);
            string json = reader.ReadToEnd();
            int before = _exactTerms.Count;
            LoadJsonFromString(json);
            return Math.Max(0, _exactTerms.Count - before);
        }

        public IReadOnlyDictionary<string, string> ExactTerms => _exactTerms;

        public void AddOrUpdate(string english, string turkish)
        {
            if (string.IsNullOrWhiteSpace(english) || string.IsNullOrWhiteSpace(turkish))
                return;

            _exactTerms[english.Trim()] = turkish.Trim();
        }

        public void RebuildPhraseRules()
        {
            _phraseRulesByFirstWord.Clear();
            _unindexedPhraseRules.Clear();
            foreach (var kv in _exactTerms.OrderByDescending(k => k.Key.Length))
            {
                if (kv.Key.Length < 4) continue;
                // Cümleler yalnız birebir eşleşme ile kullanılır; ifade kuralı kısa terimler içindir (≤4 kelime).
                if (kv.Key.Length > 48 || kv.Key.Count(char.IsWhiteSpace) > 3 || kv.Key.IndexOfAny(new[] { '<', '\n', '%' }) >= 0) continue;
                // Yalnızca gerçekten kullanılan terim derlenir: hepsini baştan derlemek oyun açılışında arayüzü ~3 sn donduruyordu.
                string term = kv.Key;
                var rx = new Lazy<Regex>(() => new Regex($@"\b{Regex.Escape(term)}\b", RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant | RegexOptions.Compiled));
                var rule = (kv.Key, rx, kv.Value);
                var firstWord = PhraseWordRx.Match(kv.Key);
                if (!firstWord.Success)
                {
                    _unindexedPhraseRules.Add(rule);
                    continue;
                }
                if (!_phraseRulesByFirstWord.TryGetValue(firstWord.Value, out var bucket))
                {
                    bucket = new List<(string Term, Lazy<Regex> Pattern, string Replacement)>();
                    _phraseRulesByFirstWord[firstWord.Value] = bucket;
                }
                bucket.Add(rule);
            }
        }

        public bool TryExactMatch(string source, out string turkish)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                turkish = source;
                return false;
            }

            string trimmed = source.Trim();
            if (_exactTerms.TryGetValue(trimmed, out string? found))
            {
                turkish = source.Replace(trimmed, found);
                return true;
            }

            turkish = string.Empty;
            return false;
        }

        /// <summary>
        /// Record-context disambiguation for ambiguous single/short RPG nouns (e.g., CONT "Chest" = Sandık
        /// vs ARMO/BPTD "Chest" = Göğüs; Fallout "Iron" = Demir; Fallout "Caps" = Kapak; WEAP "Bat" = Sopa).
        /// </summary>
        public bool TryContextualMatch(TranslatableEntry entry, GameFamily family, out string turkish)
        {
            turkish = string.Empty;
            string s = entry.OriginalText?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(s)) return false;

            if (ModUiLabels.TryGet(entry, out turkish))
                return true;

            string rec = entry.RecordType;
            if (s.Equals("Chest", StringComparison.OrdinalIgnoreCase))
            {
                turkish = (rec.StartsWith("CONT", StringComparison.OrdinalIgnoreCase) || rec.StartsWith("ACTI", StringComparison.OrdinalIgnoreCase))
                    ? "Sandık"
                    : (rec.StartsWith("BPTD", StringComparison.OrdinalIgnoreCase) || rec.StartsWith("ARMO", StringComparison.OrdinalIgnoreCase) ? "Göğüs" : "Sandık");
                return true;
            }

            if (s.Equals("Iron", StringComparison.OrdinalIgnoreCase) &&
                (rec.StartsWith("MISC", StringComparison.OrdinalIgnoreCase) || rec.StartsWith("INGR", StringComparison.OrdinalIgnoreCase) || rec.StartsWith("ALCH", StringComparison.OrdinalIgnoreCase)))
            {
                turkish = "Demir";
                return true;
            }

            if (family is GameFamily.Fallout3 or GameFamily.FalloutNV or GameFamily.Fallout4 or GameFamily.Fallout76)
            {
                if (s.Equals("Bat", StringComparison.OrdinalIgnoreCase) && rec.StartsWith("WEAP", StringComparison.OrdinalIgnoreCase))
                {
                    turkish = "Beyzbol Sopası";
                    return true;
                }
                if (s.Equals("Light", StringComparison.OrdinalIgnoreCase) && rec.StartsWith("LIGH", StringComparison.OrdinalIgnoreCase))
                {
                    turkish = "Işık";
                    return true;
                }
            }

            if (TryExactMatch(entry.OriginalText ?? string.Empty, out turkish))
            {
                if (ModUiLabels.IsModInterfaceEntry(entry))
                    turkish = ModUiLabels.MirrorCase(s, turkish);
                return true;
            }
            return false;
        }

        public string ApplyPostTranslationConsistency(string sourceEnglish, string translatedTurkish) =>
            ApplyPostTranslationConsistency(sourceEnglish, translatedTurkish, _loadedFamily);

        public string ApplyPostTranslationConsistency(string sourceEnglish, string translatedTurkish, GameFamily family)
        {
            if (string.IsNullOrWhiteSpace(sourceEnglish) || string.IsNullOrWhiteSpace(translatedTurkish))
                return translatedTurkish;

            // Shield protected names with private-use placeholders so no glossary rule or lore normalizer touches them.
            var shielded = new List<string>();
            // Motor etiketleri (<Alias=Vampire>, <Global=..>, $Font, %d) de kalkanlanır: sözlük kuralı etiket içine girmesin.
            string result = TagProtector.TokenPattern.Replace(translatedTurkish, m =>
            {
                shielded.Add(m.Value);
                return $"{shielded.Count - 1}";
            });
            result = _protectedNames.Replace(result, m =>
            {
                shielded.Add(m.Value);
                return $"\uE000{shielded.Count - 1}\uE001";
            });
            // Sitelerin yanlış anladığı oyun kelimeleri (asa → "personel") sözlük kurallarından önce, ekiyle birlikte düzeltilir.
            result = SenseRepair.Apply(sourceEnglish, result, family);
            var candidateRules = new List<(string Term, Lazy<Regex> Pattern, string Replacement)>();
            var seenSourceWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // A rule can only apply when its English term is present in the result.
            // Indexing on translated words avoids huge buckets such as "The" in English sources.
            foreach (Match word in PhraseWordRx.Matches(result))
            {
                if (seenSourceWords.Add(word.Value) && _phraseRulesByFirstWord.TryGetValue(word.Value, out var bucket))
                    candidateRules.AddRange(bucket);
            }
            candidateRules.AddRange(_unindexedPhraseRules);
            candidateRules.Sort(static (left, right) => right.Term.Length.CompareTo(left.Term.Length));

            foreach (var (term, rx, replacement) in candidateRules)
            {
                if (sourceEnglish.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 &&
                    result.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 &&
                    rx.Value.IsMatch(sourceEnglish) && rx.Value.IsMatch(result) &&
                    !string.Equals(rx.Value.Match(sourceEnglish).Value, replacement, StringComparison.OrdinalIgnoreCase))
                {
                    result = ReplaceWithSuffix(result, rx.Value, replacement);
                }
            }

            var normalizers = family switch
            {
                GameFamily.Skyrim => SkyrimLoreNormalizers,
                GameFamily.Fallout3 or GameFamily.FalloutNV or GameFamily.Fallout4 or GameFamily.Fallout76 => FalloutLoreNormalizers,
                _ => Array.Empty<(Regex Pattern, string Replacement)>()
            };
            foreach (var (rx, replacement) in normalizers)
            {
                if (rx.IsMatch(result))
                    result = rx.Replace(result, replacement);
            }

            if (shielded.Count > 0)
            {
                result = ShieldRx.Replace(result, m =>
                    int.TryParse(m.Groups[1].Value, out int i) && i < shielded.Count ? shielded[i] : m.Value);
            }

            // Literal \n markers (SkyUI/MCM) must not gain spaces the English source did not have.
            if (sourceEnglish.Contains("\\n") && result.Contains("\\n") && !sourceEnglish.Contains(" \\n") && !sourceEnglish.Contains("\\n "))
                result = Regex.Replace(result, @"[ \t]*\\n[ \t]*", "\\n");

            // Kural/normalizer bir motor etiketini yine de bozduysa çeviriyi kuralsız haliyle bırak.
            return TagProtector.IsEngineSafe(translatedTurkish, result) ? result : translatedTurkish;
        }

        private static readonly Regex TailRx = new(@"\G['’]\p{Ll}+", RegexOptions.Compiled);

        // "Magicka'nın" → "Efsunun": kelime değişince eki de yeni kelimeye uyar.
        private static string ReplaceWithSuffix(string text, Regex rx, string replacement)
        {
            var sb = new StringBuilder(text.Length + 16);
            int at = 0;
            foreach (Match m in rx.Matches(text))
            {
                sb.Append(text, at, m.Index - at);
                at = m.Index + m.Length;
                Match tail = TailRx.Match(text, at);
                string? word = tail.Success ? TurkishInflector.Transfer(m.Value + tail.Value, m.Value, replacement, false) : null;
                if (word != null) at += tail.Length;
                sb.Append(word ?? replacement);
            }
            return sb.Append(text, at, text.Length - at).ToString();
        }

        private static readonly Regex ShieldRx = new("\uE000(\\d+)\uE001", RegexOptions.Compiled);

        public GlossaryLoadReport LoadFromDirectory(string directoryPath, GameFamily? familyFilter = null)
        {
            var report = new GlossaryLoadReport();
            if (!Directory.Exists(directoryPath))
                return report;

            var files = Directory.GetFiles(directoryPath, "*.*", SearchOption.AllDirectories)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (string file in files)
            {
                string fileName = Path.GetFileName(file);
                GameFamily? namedFamily = GetNamedDictionaryFamily(fileName);
                bool genericFalloutDictionary = fileName.Contains("fallout", StringComparison.OrdinalIgnoreCase) && namedFamily == null;
                bool falloutFamily = familyFilter is GameFamily.Fallout3 or GameFamily.FalloutNV or GameFamily.Fallout4 or GameFamily.Fallout76;
                if (genericFalloutDictionary && familyFilter.HasValue && !falloutFamily ||
                    familyFilter.HasValue && namedFamily.HasValue && familyFilter.Value != namedFamily.Value)
                    continue;

                string ext = Path.GetExtension(file).ToLowerInvariant();
                int before = _exactTerms.Count;
                bool handled = true;

                switch (ext)
                {
                    case ".json":
                        LoadJsonDictionary(file);
                        break;
                    case ".csv":
                    case ".tsv":
                        LoadDelimitedDictionary(file, ext == ".tsv" ? '\t' : ';');
                        break;
                    case ".txt":
                        LoadTxtDictionary(file);
                        break;
                    case ".xml":
                        LoadXTranslatorXml(file);
                        break;
                    default:
                        handled = false;
                        break;
                }

                if (handled)
                {
                    report.ExternalFilesScanned++;
                    report.ScannedFiles.Add(file);
                    int added = Math.Max(0, _exactTerms.Count - before);
                    string fname = Path.GetFileName(file);
                    if (fname.Equals("skyrim_tr_glossary.json", StringComparison.OrdinalIgnoreCase) ||
                        fname.Equals("fallout_tr_glossary.json", StringComparison.OrdinalIgnoreCase))
                        report.BuiltInCount += added;
                    else
                        report.ExternalTermsLoaded += added;
                }
            }

            LoadPairedStringsDictionaries(directoryPath, report, familyFilter);
            RebuildPhraseRules();
            report.TotalTerms = _exactTerms.Count;
            return report;
        }

        private static GameFamily? GetNamedDictionaryFamily(string fileName)
        {
            if (fileName.Contains("skyrim", StringComparison.OrdinalIgnoreCase)) return GameFamily.Skyrim;
            if (fileName.Contains("fallout76", StringComparison.OrdinalIgnoreCase) || fileName.Contains("fallout_76", StringComparison.OrdinalIgnoreCase)) return GameFamily.Fallout76;
            if (fileName.Contains("fallout3", StringComparison.OrdinalIgnoreCase) || fileName.Contains("fallout_3", StringComparison.OrdinalIgnoreCase)) return GameFamily.Fallout3;
            if (fileName.Contains("falloutnv", StringComparison.OrdinalIgnoreCase) || fileName.Contains("newvegas", StringComparison.OrdinalIgnoreCase)) return GameFamily.FalloutNV;
            if (fileName.Contains("fallout4", StringComparison.OrdinalIgnoreCase) || fileName.Contains("fallout_4", StringComparison.OrdinalIgnoreCase)) return GameFamily.Fallout4;
            if (fileName.Contains("oblivion_classic", StringComparison.OrdinalIgnoreCase) || fileName.Contains("oblivionclassic", StringComparison.OrdinalIgnoreCase)) return GameFamily.OblivionClassic;
            if (fileName.Contains("oblivion_remastered", StringComparison.OrdinalIgnoreCase) || fileName.Contains("oblivionremastered", StringComparison.OrdinalIgnoreCase)) return GameFamily.OblivionRemastered;
            return null;
        }

        private void LoadJsonDictionary(string path)
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            LoadJsonFromString(json);
        }

        private void LoadJsonFromString(string json)
        {
            using var doc = JsonDocument.Parse(json);

            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.String)
                        AddOrUpdate(prop.Name, prop.Value.GetString() ?? string.Empty);
                }
            }
            else if (doc.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var elem in doc.RootElement.EnumerateArray())
                {
                    if (elem.ValueKind != JsonValueKind.Object) continue;
                    string? en = elem.TryGetProperty("en", out var pEn) ? pEn.GetString() :
                                 elem.TryGetProperty("source", out var pSrc) ? pSrc.GetString() : null;
                    string? tr = elem.TryGetProperty("tr", out var pTr) ? pTr.GetString() :
                                 elem.TryGetProperty("dest", out var pDst) ? pDst.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(en) && !string.IsNullOrWhiteSpace(tr))
                        AddOrUpdate(en, tr);
                }
            }
        }

        private void LoadDelimitedDictionary(string path, char defaultSep)
        {
            foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
            {
                if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#"))
                    continue;
                char sep = line.Contains('\t') ? '\t' : (line.Contains(';') ? ';' : (line.Contains('|') ? '|' : defaultSep));
                int idx = line.IndexOf(sep);
                if (idx <= 0)
                {
                    idx = line.IndexOf(',');
                    if (idx <= 0) continue;
                }

                string en = line[..idx].Trim().Trim('"');
                string tr = line[(idx + 1)..].Trim().Trim('"');
                if (en.Equals("en", StringComparison.OrdinalIgnoreCase) && tr.Equals("tr", StringComparison.OrdinalIgnoreCase))
                    continue;
                AddOrUpdate(en, tr);
            }
        }

        private void LoadTxtDictionary(string path)
        {
            foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
            {
                if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#") || line.TrimStart().StartsWith("//"))
                    continue;

                int idx = line.IndexOf('=');
                if (idx <= 0) idx = line.IndexOf('|');
                if (idx <= 0) idx = line.IndexOf('\t');
                if (idx <= 0) continue;

                AddOrUpdate(line[..idx], line[(idx + 1)..]);
            }
        }

        private void LoadXTranslatorXml(string path)
        {
            try
            {
                var doc = XDocument.Load(path);
                foreach (var strElem in doc.Descendants("String"))
                {
                    string? src = strElem.Element("Source")?.Value;
                    string? dst = strElem.Element("Dest")?.Value;
                    if (!string.IsNullOrWhiteSpace(src) && !string.IsNullOrWhiteSpace(dst) &&
                        !string.Equals(src.Trim(), dst.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        AddOrUpdate(src, dst);
                    }
                }
            }
            catch
            {
            }
        }

        private void LoadPairedStringsDictionaries(string directoryPath, GlossaryLoadReport report, GameFamily? familyFilter)
        {
            var enFiles = Directory.GetFiles(directoryPath, "*_English.*STRINGS", SearchOption.AllDirectories);
            foreach (string enFile in enFiles)
            {
                string dictionaryName = Path.GetFileNameWithoutExtension(enFile);
                GameFamily? namedFamily = GetNamedDictionaryFamily(dictionaryName);
                if (familyFilter.HasValue && namedFamily.HasValue && familyFilter.Value != namedFamily.Value)
                    continue;

                string trFile = Regex.Replace(enFile, "_English(?=\\.[^.]+$)", "_Turkish", RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
                if (!File.Exists(trFile)) continue;

                var kind = StringsFileCodec.DetectKind(enFile);
                var enList = StringsFileCodec.Read(File.ReadAllBytes(enFile), kind, Encoding.UTF8);
                var trList = StringsFileCodec.Read(File.ReadAllBytes(trFile), kind, Encoding.UTF8);
                var trById = trList.GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First().Text);

                int before = _exactTerms.Count;
                foreach (var en in enList)
                {
                    // Yalnız gerçekten çevrilmiş ve motor kapısından geçen satırlar sözlüğe girer (insan çevirisi kaynağı).
                    if (trById.TryGetValue(en.Id, out string? trText) &&
                        !string.IsNullOrWhiteSpace(en.Text) &&
                        !string.IsNullOrWhiteSpace(trText) &&
                        !string.Equals(en.Text.Trim(), trText.Trim(), StringComparison.Ordinal) &&
                        TagProtector.IsEngineSafe(en.Text, trText))
                    {
                        AddOrUpdate(en.Text, trText);
                    }
                }

                report.ExternalFilesScanned += 2;
                report.ScannedFiles.Add(enFile);
                report.ScannedFiles.Add(trFile);
                report.ExternalTermsLoaded += Math.Max(0, _exactTerms.Count - before);
            }
        }
    }
}
