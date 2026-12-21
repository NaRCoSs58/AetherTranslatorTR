using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BethesdaTrTranslator.Core.Formats;

namespace BethesdaTrTranslator.Core.Translation
{
    /// <summary>Bir hizalama turunun sayıları (kullanıcıya/rapora gösterilir).</summary>
    public sealed class CommunityAlignReport
    {
        public int EnglishLines { get; set; }
        public int TurkishLines { get; set; }
        public int Matched { get; set; }
        public int Accepted { get; set; }
        public int SkippedTagMismatch { get; set; }
        public int SkippedUnchanged { get; set; }
        public int SkippedConflict { get; set; }
        public double IdOverlap => EnglishLines == 0 ? 0 : (double)Matched / EnglishLines;
        public override string ToString() =>
            $"EN {EnglishLines}, TR {TurkishLines}, eşleşen {Matched} (%{IdOverlap * 100:0.#}), alınan {Accepted}, " +
            $"etiket uyuşmaz {SkippedTagMismatch}, çevrilmemiş {SkippedUnchanged}, çelişen {SkippedConflict}";
    }

    /// <summary>
    /// Kullanıcının bilgisayarındaki eski topluluk Türkçe yamasından çeviri hafızası üretir:
    /// oyunun İngilizce STRINGS tablosu ile yamanın Türkçe tablosu aynı dize kimliğiyle (ID) eşleştirilir.
    /// Yalnızca etiket/değişkenleri birebir tutan, gerçekten çevrilmiş satırlar alınır; aynı İngilizceye
    /// iki farklı Türkçe veren satırlar (bağlama göre değişen) hafızaya alınmaz.
    /// Üretilen hafıza yalnızca yerel önbelleğe yazılır; dağıtılmaz.
    /// </summary>
    public static class CommunityPatchMemory
    {
        public const string EngineTag = "community-tm";

        static CommunityPatchMemory() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        /// <summary>
        /// Türkçe yama baytlarını çözer: geçerli UTF-8 ise UTF-8, değilse Windows-1254.
        /// (cp1252 ile okumak ş/ğ/ı yerine þ/ð/ý gösterir — "bozuk Türkçe"nin bir kaynağı.)
        /// </summary>
        public static Encoding DetectTurkishEncoding(byte[] raw)
        {
            try
            {
                new UTF8Encoding(false, true).GetString(raw);
                return new UTF8Encoding(false);
            }
            catch (DecoderFallbackException)
            {
                return Encoding.GetEncoding(1254);
            }
        }

        private static readonly Encoding Latin1 = Encoding.Latin1;
        private static readonly UTF8Encoding StrictUtf8 = new(false, true);

        /// <summary>Latin1 ile bayt-korumalı okunmuş dizeyi gerçek kodlamasıyla yeniden çözer (UTF-8, değilse tek baytlı kod sayfası).</summary>
        public static string Redecode(string latin1Text, int fallbackCodePage)
        {
            byte[] b = Latin1.GetBytes(latin1Text);
            try { return StrictUtf8.GetString(b); }
            catch (DecoderFallbackException) { return Encoding.GetEncoding(fallbackCodePage).GetString(b); }
        }

        public static Encoding DetectEnglishEncoding(byte[] raw)
        {
            try
            {
                new UTF8Encoding(false, true).GetString(raw);
                return new UTF8Encoding(false);
            }
            catch (DecoderFallbackException)
            {
                return Encoding.GetEncoding(1252);
            }
        }

        /// <summary>İki STRINGS tablosunu (aynı tür) kimliğe göre hizalar, güvenli çiftleri döndürür.</summary>
        public static List<(string Source, string Translated)> Align(
            byte[] englishRaw, byte[] turkishRaw, StringsFileKind kind, CommunityAlignReport report)
        {
            // Dize başına çözülür: dosyalar çoğu zaman karışıktır (çoğu satır UTF-8, bazıları tek baytlı).
            var en = StringsFileCodec.Read(englishRaw, kind, Latin1);
            var tr = StringsFileCodec.Read(turkishRaw, kind, Latin1);
            foreach (var e in en) e.Text = Redecode(e.Text, 1252);
            foreach (var e in tr) e.Text = Redecode(e.Text, 1254);
            return Align(en, tr, report);
        }

        public static List<(string Source, string Translated)> Align(
            IReadOnlyList<StringsEntry> english, IReadOnlyList<StringsEntry> turkish, CommunityAlignReport report)
        {
            report.EnglishLines += english.Count;
            report.TurkishLines += turkish.Count;
            var trById = new Dictionary<uint, string>();
            foreach (var e in turkish) trById[e.Id] = e.Text;

            var bySource = new Dictionary<string, string>(StringComparer.Ordinal);
            var conflicted = new HashSet<string>(StringComparer.Ordinal);
            foreach (var e in english)
            {
                if (!trById.TryGetValue(e.Id, out var t)) continue;
                report.Matched++;
                string src = e.Text, dst = t;
                if (string.IsNullOrWhiteSpace(src) || string.IsNullOrWhiteSpace(dst)) continue;
                if (string.Equals(src.Trim(), dst.Trim(), StringComparison.Ordinal)) { report.SkippedUnchanged++; continue; }
                if (!TagProtector.ValidateTagParity(src, dst) || !SameNumbers(src, dst) || !SameEdgeSpace(src, dst)) { report.SkippedTagMismatch++; continue; }
                if (conflicted.Contains(src)) continue;
                if (bySource.TryGetValue(src, out var prev))
                {
                    if (!string.Equals(prev, dst, StringComparison.Ordinal))
                    {
                        bySource.Remove(src); conflicted.Add(src); report.SkippedConflict++;
                    }
                    continue;
                }
                bySource[src] = dst;
            }
            report.Accepted += bySource.Count;
            return bySource.Select(kv => (kv.Key, kv.Value)).ToList();
        }

        // Baş/son boşluk farkı, yamanın satırı başka bağlamda kullandığını gösterir (ör. "Steal" → " Çalınabilir").
        private static bool SameEdgeSpace(string a, string b) =>
            char.IsWhiteSpace(a[0]) == char.IsWhiteSpace(b[0]) && char.IsWhiteSpace(a[^1]) == char.IsWhiteSpace(b[^1]);

        private static bool SameNumbers(string a, string b)
        {
            static string Digits(string s) => string.Join(",", System.Text.RegularExpressions.Regex.Matches(s, @"\d+").Select(m => m.Value).OrderBy(x => x));
            return Digits(a) == Digits(b);
        }

        /// <summary>Çiftleri önbelleğe yazar; aynı İngilizce için önceki (makine) çevirisinin üstüne yazar.</summary>
        public static int Seed(TranslationCacheDb cache, IEnumerable<(string Source, string Translated)> pairs)
        {
            var items = pairs.Where(p => TranslationPipeline.IsCacheSafe(p.Source, p.Translated))
                             .Select(p => (p.Source, p.Translated, EngineTag)).ToList();
            cache.UpsertBatch(items);
            return items.Count;
        }
    }
}
