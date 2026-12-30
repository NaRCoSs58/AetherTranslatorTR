using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>
    /// Silah, mermi, ilaç ve marka adlarında sözlük anlamıyla çevrilmiş sözcükleri düzeltir: "Receiver" alıcı değil gövde, "Suppressed" bastırılmış
    /// değil susturuculu, ilaç adı "Psycho" psikopat değil Psycho'dur. Kural yalnız İngilizcesinde o sözcük geçen satıra uygulanır.
    /// </summary>
    internal static class ItemTerms
    {
        private sealed record Rule(string Needle, Regex English, Regex Turkish, string Right, string? Spoken);

        private const string Suffix = @"(?:['’]?(\p{Ll}*))";

        /// <summary>Özgün kalan ad: yanlış karşılığın aldığı ek, adın okunuşuna uydurulup kesme işaretiyle eklenir.</summary>
        private static Rule Name(string needle, string english, string turkish, string right, string spoken) =>
            new(needle, new(english, RegexOptions.Compiled), new($@"(?<!\p{{L}})(?:{turkish}){Suffix}(?!\p{{L}})", RegexOptions.Compiled), right, spoken);

        private static Rule Text(string needle, string english, string turkish, string right) =>
            new(needle, new(english, RegexOptions.Compiled), new(turkish, RegexOptions.Compiled), right, null);

        private static readonly Rule[] Rules =
        {
            // Özgün kalan adlar
            Text("Vault-Tec", "Vault-Tec", @"Sığına(?:k|ğı)-Tec", "Vault-Tec"),
            Name("Stimpak", @"\bStimpak", "Uyarım Paketi", "Stimpak", "stimpak"),
            Name("Enclave", @"^[^\n]{1,60}$(?<=\bEnclave\b.*)", "Yerleşim|Enklav|Enklave|Bölge", "Enclave", "enkleyv"),
            Name("Psycho", @"^(?!Raider Psycho)(?!.*(?:Player Title|a psycho)).*\bPsycho\b", "Psikopat|Psiko|Sapık", "Psycho", "sayko"),
            Name("Calmex", @"\bCalmex\b", "Sakinleştirici", "Calmex", "kalmeks"),
            Name("Daddy-O", @"\bDaddy-O\b", "Baba-O", "Daddy-O", "dedio"),
            Name("Day", @"\bDay ?[Tt]ripper\b", "Günübirlik Gezgin", "Day Tripper", "deytripır"),
            Name("X-Cell", @"\bX-Cell\b", "X-Hücresi", "X-Cell", "eksel"),
            Text("Overdrive", @"\bOverdrive\b(?! Servo)", @"Aşırı Hız(?:lanma|ı)?(?!\p{L})", "Overdrive"),
            Name("Cryolator", "Cryolator", "[Kk]r[iy]yolat[oö]r|Kyrolator|Kryolat[oö]r", "Cryolator", "krayoleytır"),
            Text("Fat Man", @"\bFat Man\b", "Şişman Adam", "Fat Man"),
            Text("Fixer", @"\([^)]*\bFixer\b[^)]*\)", "Tamirci|Onarıcı|Onarımcı|Sabitleyici", "The Fixer"),
            Text("Pip-Boy", "Pip-Boy", @"(?<!\[)\bPip ?[Bb]oy\b", "Pip-Boy"),
            Text("Nuka-Cola", "Nuka-Cola", @"\bNuka[- ][KC]ola\b", "Nuka-Cola"),
            Text("Excavator", @"^(?!.*Rockhound).*\bExcavator\b.*\b(?:Paint|Coils|Bonuses|Bracers|Rebar|Dynamo|Protocols|Headlamp|Power Armor|Poster)\b", @"\b(?:Çukuru Kazıcı|Ekskavatör|Kazıcı)(?!\p{L})", "Excavator"),
            Text("Hellcat", @"\bHellcat\b", "Cehennem Kedisi", "Hellcat"),
            Text("Med-X", "Med-X", @"\bMed-x\b", "Med-X"),
            Text("Rad-X", "Rad-X", @"\bRad-x\b", "Rad-X"),

            // Marka ve dükkân adları özgün kalır
            Name("Red Rocket", @"\bRed Rocket\b", "(?:Kırmızı|Kızıl) Roket", "Red Rocket", "rakıt"),
            Name("Mass Fusion", @"\bMass Fusion\b", "(?:Kütle|Kitle) (?:Füzyonu|Birleşimi)", "Mass Fusion", "füjın"),
            Name("Poseidon Energy", @"\bPoseidon Energy\b", "Poseidon Enerji(?:si)?", "Poseidon Energy", "enırci"),
            Name("General Atomics", @"\bGeneral Atomics\b", "Genel Atomik(?:ler)?", "General Atomics", "atamiks"),

            // Silah parçaları ve mermiler
            Text("Receiver", @"\bReceivers?\b", @"\bAlıcısı\b", "Gövdesi"),
            Text("Receiver", @"\bReceivers?\b", @"\bAlıcı\b", "Gövde"),
            Text("Hair Trigger", "Hair Trigger", @"\b(?:Saç|İnce|İstinatlı) Tetik(?:leyici)?\b", "Hassas Tetik"),
            Text("Vicious", @"\bVicious\b.*\bReceiver\b", @"\b(?:Kısır|Vicious)\b", "Vahşi"),
            Text("Suppressed", @"\bSuppressed Barrel\b", @"\bBastır(?:ılmış|malı)\b", "Susturuculu"),
            Text("Barrel", @"\b(?:Circuit Chiller|Energy|Fancy|Gilded|Karma) Barrel\b", @"\b(?:[Vv]aril|Fıçısı)\b", "Namlu"),
            Text("Shell", @"\b(?:Firework|Weather Change) Shell\b", @"\bKabu(?:k|ğu)\b", "Mermisi"),
            Text("Shell", @"\b(?:M79 Standard|Ultracite|Detonator) Shell\b", @"\bKabu(?:k|ğu)\b", "Fişek"),
            Text("Weather Change", "Weather Change Shell", @"\bHava Değişikliği\b", "Hava Değişimi"),
            Text("Rounds", @"^Buy +\d+x ?:.* Rounds$", @"\bTur$", "Cephane"),
            Text("Swift", @"\bSwift Magazine\b", @"\b(?:Swift|Seri) (?:Şarjör|Şarjörü|Dergisi)\b", "Seri Şarjör"),
            Text("Stinging", @"\bStinging Magazine\b", @"\b(?:Stinging|Batan) (?:Şarjör|Şarjörü|Dergisi)\b", "İğneleyici Şarjör"),
            Text("Spring Assisted", "Spring Assisted", @"\bBahar Destekli\b", "Yay Destekli"),
            Text("Turret", @"\bTurrets?\b", @"\b[Kk]ulesi\b", "Tareti"),
            Text("Turret", @"\bTurrets?\b", @"\b[Kk]ule(?=ler|\b)", "Taret"),
            Text("Bruising", @"\bBruising\b", @"\b(?:Çürük|Morarma)\b", "Ezici"),
            Text("Pistol", @"\bPistol\b(?! Packin)", @"\bPistol\b", "Tabancası"),
            Text("Combat Rifle", @"\bCombat Rifle\b", @"\bSavaş Tüfeği", "Muharebe Tüfeği"),
            Text("Combat Shotgun", @"\bCombat Shotgun\b", @"\bSavaş (?:Av Tüfeği|Pompalı)", "Muharebe Av Tüfeği"),
            Text("Combat Knife", @"\bCombat Knife\b", @"\b(?:Savaş|Yakın Dövüş) Bıçağı", "Muharebe Bıçağı"),
            Text("Combat Armor", @"\bCombat Armor\b", @"\bSavaş Zırhı", "Muharebe Zırhı"),
            Text("Marine Armor", @"\bMarine Armor\b", @"\bDeniz Zırhı", "Denizci Zırhı"),
            Text("Hunting Rifle", @"\bHunting Rifle\b", @"(?<!Yivli )\bAv Tüfeği", "Yivli Av Tüfeği"),
            Text("Pump Action Shotgun", @"\bPump Action Shotgun\b", @"\bPompalı Tüfek\b", "Pompalı Av Tüfeği"),
            Text("Gauss Shotgun", @"\bGauss Shotgun\b", @"\bGauss (?:Pompalı Tüfek|Pompalı|Tüfek|Tüfeği)(?!\p{L})", "Gauss Av Tüfeği"),
            Text("Machine Gun", @"\bMachine Gun\b", @"\b(?:Makinal[ıi] Tüfe(?=[kğ])|Makine Tüfe(?=[kğ]))", "Makineli Tüfe"),
            Text("50 Cal", @"\b50 Cal Machine Gun\b", @"(?<![.\d])50 (?:Cal|Kalibre)\b", ".50 Kalibre"),
            Text("War Glaive", @"\bWar Glaive\b", @"\bWar Glaive\b", "Savaş Mızrağı"),
            Text("Security Baton", @"\bSecurity Baton\b", @"\bBaton\b", "Copu"),
            Text("Death Tambo", @"\bDeath Tambo\b", @"\bÖlüm Tambo(?:su)?\b", "Ölüm Tefi"),
            Text("Super Sledge", @"\bSuper Sledge\b", @"\b(?:Süper|Super) (?:Kızak|Sledge)\b", "Süper Balyoz"),
            Text("Mini Nuke", @"\bMini Nuke\b", @"\bKüçük Nükleer Bomba", "Mini Nükleer Bomba"),
            Text("Firm Grip", @"\bFirm Grip\b", @"\bFirma\b", "Sağlam"),
            Text("Frag Mine", @"\bFrag Mine\b", @"\bParçalama Mayını", "Parça Tesirli Mayın"),
            Text("CRYOLATOR", "CRYOLATOR", @"\bKR[Yİ]+OLAT[OÖ]R", "CRYOLATOR"),
            Text("Paint (", @"\bPaint \(", @"\bPaint(?= \()", "Boyası"),
            Text("Jet Pack", @"\bJet Pack\b", @"\b(?:Sırt Roketi|Jet Pack)\b", "Jet Paketi"),
            Text("Cryo", @"\bCryo\b", @"\bK[yr]{2}o\b", "Kriyo"),
            Text("Full Stock", @"\bFull Stock\b", @"\bFull\b", "Tam"),
            Text("Rifle", @"\bRifle\b", @"\bRifle Hasarını\b", "Tüfek Hasarını"),
            Text("Flair", @"\bFlair\b", @"\b(?:Flair|Yeteneği)\b", "Süsü"),
            Text("Blue", "^Blue (?!Devil|Ridge)", @"^Blue\b", "Mavi"),

            // Dergi adları: kapaktaki yazıyla aynı
            Text("Astoundingly", "Astoundingly Awesome Tales", @"(?:Şaşırtıcı [Dd]erecede (?:Müthiş|Harika) (?:Masallar|Öyküler|Hik[aâ]yeler)|Harika Distopyalar)", "İnanılmaz Harika Öyküler"),
            Text("Taboo", "Taboo Tattoos", @"\b(?:Seküler|Tabu) Dövmeler(?:i\b)?", "Tabu Dövmeler"),
            Text("Picket Fences", "^Picket Fences", @"^(?:Kazık |Bahçe )?Çitler(?:i\b)?", "Ahşap Çitler"),
            Text("Wasteland Survival", "Wasteland Survival", @"\bÇorak Topraklar'da Hayatta Kalma Rehberi", "Çölhisar'da Sağ Kalma Rehberi"),
        Text("Commonwealth", "Commonwealth", @"\b(?:(?:İngiliz|Massachusetts) )?(?:Milletler|Uluslar) Topluluğu'nda(?!\p{L})", "Commonwealth'te"),
        Text("Commonwealth", "Commonwealth", @"\b(?:(?:İngiliz|Massachusetts) )?(?:Milletler|Uluslar) Topluluğu'ndaki\b", "Commonwealth'teki"),
        Text("Commonwealth", "Commonwealth", @"\b(?:(?:İngiliz|Massachusetts) )?(?:Milletler|Uluslar) Topluluğu'ndan(?!\p{L})", "Commonwealth'ten"),
        Text("Commonwealth", "Commonwealth", @"\b(?:(?:İngiliz|Massachusetts) )?(?:Milletler|Uluslar) Topluluğu'na(?!\p{L})", "Commonwealth'e"),
        Text("Commonwealth", "Commonwealth", @"\b(?:(?:İngiliz|Massachusetts) )?(?:Milletler|Uluslar) Topluluğu'nun(?!\p{L})", "Commonwealth'in"),
        Text("Commonwealth", "Commonwealth", @"\b(?:(?:İngiliz|Massachusetts) )?(?:Milletler|Uluslar) Topluluğu'nu(?!\p{L})", "Commonwealth'i"),
        Text("Commonwealth", "Commonwealth", @"\b(?:(?:İngiliz|Massachusetts) )?(?:Milletler|Uluslar) Topluluğu(?!['\p{L}])", "Commonwealth"),
            Text("Total Hack", "Total Hack", @"\bToplam Hack\b", "Total Hack"),
            Text("Junktown", "Tales of a Junktown Jerky Vendor", @"(?:Bir Junktown Jerky|Junktown'un Salak) Satıcısının Hik[aâ]yeleri", "Junktown'lı Kuru Et Satıcısının Öyküleri"),
            Text("Jerky", @"\bJerky\b", @"\bSarsıntılı\b", "Kuru Eti"),

            // Fallout'ta "Holiday" yılbaşıdır, tatil değil
            Text("Holiday", @"^[^\n]{0,80}\bHappy Holidays\b", @"\bMutlu Tatiller\b", "Mutlu Yıllar"),
            Text("Holiday", @"^(?!.*[Vv]acation)[^\n]{0,80}\bHolidays?\b[^\n]{0,80}$", @"\bTatil(?:i|ler|leri)?\b", "Yılbaşı"),
            Text("Vault Girl", @"\bVault Girl\b", @"\b(?:(?:Vault|Sığınak) Kız[ıi]?|Kasa Kızı|Kız Kasa)\b", "Vault Girl"),
            Text("Vault Boy", @"\bVault Boy\b", @"\b(?:Vault|Sığınak) Çocu(?:k|ğu)\b", "Vault Boy"),
            Text("Ghoul", @"\bGhouls?\b", @"\bGulyabani\b", "Hortlak"),
        };

        /// <summary>Satırda geçen ve özgün kalması gereken ad ve markalar.</summary>
        internal static IEnumerable<string> KeptNames(string english) =>
            Rules.Where(r => r.Needle == r.Right && r.English.IsMatch(english)).Select(r => r.Right);

        /// <summary>Silah ve eşya kuralları olmadan yalnız özgün kalan adları onarır.</summary>
        public static string FixNames(string english, string turkish) => Apply(Rules.Where(r => r.Needle == r.Right), english, turkish);

        private static string Apply(IEnumerable<Rule> rules, string english, string turkish)
        {
            foreach (var rule in rules)
            {
                if (!english.Contains(rule.Needle, StringComparison.Ordinal) || !rule.English.IsMatch(english)) continue;
                turkish = rule.Turkish.Replace(turkish, m =>
                {
                    if (rule.Spoken == null) return m.Value.Any(char.IsUpper) || char.IsUpper(rule.Right[0]) && rule.Right.Contains('-') ? rule.Right : rule.Right.ToLower(Tr);
                    string end = m.Groups[1].Value;
                    return end.Length == 0 ? rule.Right : rule.Right + "'" + (NameSuffixFixer.Harmonise(rule.Spoken, end) ?? end);
                });
            }
            return turkish;
        }

        public static string Fix(string english, string turkish)
        {
            turkish = Apply(Rules, english, turkish);
            // Biçimli iletilerde "%%" yüzde işareti demektir; tek "%" ile "%30 daha" motorun dolduracağı alan sanılabilir.
            if (english.Contains("%%", StringComparison.Ordinal) && !turkish.Contains("%%", StringComparison.Ordinal)) turkish = Regex.Replace(turkish, @"%(?=\d+(?![\d.]*[fdsi]\b))", "%%");
            foreach (var (en, tr) in Endings) // mağaza ürünü: "Mutlu Tatiller! ifade" → "Mutlu Tatiller! İfadesi"
                if (english.EndsWith(" " + en, StringComparison.Ordinal) && (en is "Emote" or "Frame" || english.Count(c => c == ' ') > 1)) // "Kırmızı Boya" sıfat tamlamasıdır, ek almaz
                    foreach (string end in new[] { " " + en, " " + tr[..^2], " " + char.ToLower(tr[0], Tr) + tr[1..^2] })
                        if (turkish.EndsWith(end, StringComparison.Ordinal)) { turkish = turkish[..^end.Length] + " " + tr; break; }
            turkish = turkish.Replace("K.A.M.P", "C.A.M.P", StringComparison.Ordinal); // kullanıcının kararı: özgün yazılış kalır
            if (english.Contains("Fallout 1st", StringComparison.OrdinalIgnoreCase)) turkish = Regex.Replace(turkish, @"(?i)(fallout) 1\.(?!\d)", m => m.Groups[1].Value + (m.Groups[1].Value.All(char.IsUpper) ? " 1ST" : " 1st"));
            if (english.Contains("<mag>%", StringComparison.Ordinal) && !turkish.Contains('%')) turkish = turkish.Replace("<mag>", "%<mag>", StringComparison.Ordinal);
            return turkish;
        }

        private static readonly (string, string)[] Endings = { ("Emote", "İfadesi"), ("Frame", "Çerçevesi"), ("Uniform", "Üniforması"), ("Paint", "Boyası"), ("Skin", "Kaplaması") };
        private static readonly System.Globalization.CultureInfo Tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
    }
}
