using System.Globalization;
using System.Text.RegularExpressions;
using BethesdaTrTranslator.Core.Translation;

namespace BethesdaTrTranslator.Core.Performance
{
    /// <summary>
    /// Fallout 4 ve modlarının silah, mermi ve ilaç adları. Makine çevirisi "Round"u yuvarlak, "Receiver"ı alıcı, "Stock"u stok, "Scope"u kapsam
    /// sanıyor; topluluk yaması da "Knuckles"ı "P." diye kısaltmış. Ana oyunun kendi adları (Taarruz Tüfeği, Piyade Tüfeği) esas alınır.
    /// </summary>
    internal static class Fallout4Terms
    {
        private sealed record Rule(Regex English, Regex Turkish, Func<Match, string> Right);

        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
        private static Regex Rx(string s) => new(s, RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static Rule Text(string english, string turkish, string right) => new(Rx(english), Rx(turkish), m => Cased(m.Value, right));

        /// <summary>Çekimli karşılıklar: "yanlış=doğru" çiftleri, yalnız sözcüğün tamamı.</summary>
        private static Rule Forms(string english, string pairs, string after = "")
        {
            var map = pairs.Split(' ').Select(p => p.Replace('+', ' ').Split('=')).ToDictionary(p => p[0].ToLower(Tr), p => p[1]);
            string any = string.Join('|', map.Keys.OrderByDescending(k => k.Length).Select(k => $"[{k[0]}{char.ToUpper(k[0], Tr)}]{Regex.Escape(k[1..]).Replace(@"\ ", " ")}"));
            return new(Rx(english), Rx($@"(?<![\p{{L}}<'])(?:{any})(?![\p{{L}}>]|['’]\p{{L}}){after}"), m => Cased(m.Value, map[m.Value.ToLower(Tr)]));
        }

        /// <summary>Özgün kalan ad; yanlış karşılığın eki adın okunuşuna uydurulur.</summary>
        private static Rule Name(string english, string turkish, string name, string spoken) => new(Rx(english), Rx($@"(?<!\p{{L}})(?:{turkish})(?:['’]?(\p{{Ll}}*))(?!\p{{L}})"),
            m => m.Groups[1].Length == 0 ? name : name + "'" + (NameSuffixFixer.Harmonise(spoken, m.Groups[1].Value) ?? m.Groups[1].Value));

        private static string Cased(string old, string right) => char.IsUpper(old.First(char.IsLetter)) ? char.ToUpper(right[0], Tr) + right[1..] : right;

        private const string Ammo = @"\bRounds?\b(?! (?:Shield|Top|Table|and|robin|\d))(?! \d)";
        private const string Shells = @"\b(?:Gauge|Shotgun|Fat Man|M203|M79|Detonator|Nuke|Flare|Firework|Weather Change|Splintering|Rifle|Standard) Shells?\b|^(?:Added )?Shell Holder";

        private static readonly Rule[] Rules =
        {
            // Mermiler
            new(Rx(@"^(?:Added )?\.?(?:44|357) Round$"), Rx(@"\.?(44|357) (?:Kalibre|Yuvarlak|Mermi|Tur)\b"), m => $".{m.Groups[1].Value} Magnum Mermisi"),
            Text(@"^(?:Added )?[\d.,x\-]+ ?(?:mm)? Rounds?$", @"\bKalibre\b", "mermi"),
            Text(Ammo, @"\b[Yy]uvarlak(?! [Bb]urun)|\bTur\b", "mermi"),
            Text("Full Metal Jacket", @"\b(?:Tam|Full) Metal Ceket(?:li)?\b", "Tam Metal Gömlekli"),
            Text("Hollow Point", @"\bİçi Boş Nokta\b", "Oyuk Uçlu"),
            Text("Bird Shot", @"\bKuş Vuruşu\b", "Kuş Saçması"),
            Text("Snake Shot", @"\bYılan (?:Vuruşu|Atışı)\b", "Yılan Saçması"),
            Text(@"\bSlug\b", @"\bSümüklüböcek\b", "Tek Kurşun"),
            Text("Caseless", @"\bKasasız\b", "Kovansız"),
            Text("Rimmed", @"\bÇerçeveli\b(?! Gözl)", "Kenarlı"),
            Text("Round:? Match", @"\bMaç\b", "Müsabaka"),
            Text("Mortar Shell", @"\b(?:Havan|Harcı|Harç) Kabuğu\b", "Havan Mermisi"),
            Text("Gauge", @"\b(?:Gösterge(?:li)?|Ölçer|Ayar)\b", "Kalibre"),
            Forms(Shells, "kabuğu=fişeği kabuk=fişek kabuklar=fişekler kabukları=fişekleri kovanlari=mermileri"),
            Text(@"^M203 Shell$", "Kabuk", "Fişek"),

            // Silah parçaları
            Forms(@"\bReceivers?\b", "alıcısı=gövdesi alıcısını=gövdesini alıcı=gövde alıcıya=gövdeye alıcıyı=gövdeyi alıcılar=gövdeler kubzu=gövdesi"),
            Text("Hair Trigger", @"\b(?:Saç|İnce|İstinatlı) Tetik(?:leyici)?\b", "Hassas Tetik"),
            Text("Hair Trigger", @"\bİstinatlı\b(?! Tetik)", "Hassas Tetikli"),
            Text("Slip Fire", @"\bKayma Yangın\b", "Seri Atış"),
            Forms(@"\bSuppressors?\b(?<!HalluciGen Suppressor)", "bastırıcı=susturucu bastırıcısı=susturucusu bastırıcılı=susturuculu bastırıcılar=susturucular"),
            Text(@"\bSuppressed\b(?! Immunity)", @"\b[Bb]astır(?:ılmış|malı)\b", "Susturuculu"),
            Forms(@"^(?!.*\b(?:I|we|[Ll]ook|Vase|Cart|Uranium|Pipes?|Fire Barrel|Flammable|Fish|Kitty|Radioactive|Waste|Toxic|Rain|Wooden|Steel|Beer|Cactus|Trap|laughs|Oil|Fat|Keg|Explosive|Metal)\b).*\w.* Barrels?\b",
                "varil=namlu varili=namlusu variller=namlular varilleri=namluları varilini=namlusunu fıçı=namlu fıçısı=namlusu fıçılar=namlular fıçıları=namluları"),
            Text("Light Barrel", @"\bIşık (?=Naml)", "Hafif "),
            Text("Bull Barrel", @"\bBoğa\b", "Kalın"),
            Forms(@"(?i)^(?!.*(?:Vice Grip|Tape|Attachment|Losing|Get a)).*\bGrip\b", "kavrama=kabza kavraması=kabzası kavrayışı=kabzası tutuş=kabza tutuşu=kabzası tutma=kabza tutacağı=kabzası tutacak=kabza tutamaç=kabza tutamağı=kabzası tutamak=kabza kulpü=kabzası kulüp=kabza kulübü=kabzası kabzesi=kabzası"),
            Text("Foregrip", @"\bÖn Kabza\b", "Ön Kabza"),
            Forms(@"^(?!.*(?:Stock up|Stock's|Shares?|Exchange|in Stock|Livestock|\bGrip\b)).*\bStock\b", "stok=dipçik stoku=dipçiği stoğu=dipçiği hisse+senedi=dipçiği kundağı=dipçiği kundak=dipçik kabza=dipçik kabzası=dipçiği"),
            Text("Mare's Leg", @"\bMare'nin Bacak\b", "Mare's Leg"),
            new(Rx(@"(?<!<)\bMag(?:azine)?\b(?![>.'])"), Rx(@"(?<![\p{L}<\-])Mag(['’][iıaı]|azini?)?(?![\p{L}>.'’]| [Uu]zat| Dergi)"), m => m.Groups[1].Value is "" or "azin" ? "Şarjör" : "Şarjörü"),
            Text(@"\bMag Extension\b", @"(?<!\p{L})Mag(?= [Uu]zat)", "Şarjör"),
            Text(@"\bMag(?:azine)?\b", @"\bMermi Haznesi\b", "Şarjör"),
            Text(@"\bMag(?:azine)?\b", @"\bŞarşör", "Şarjör"),
            new(Rx(@"\b(?:Drum|Round|Quick|Large|Extended|Standard|[EP]-Mag)\b.*\bMagazine\b"), Rx(@"\bDergi(si)?\b"), m => m.Groups[1].Success ? "Şarjörü" : "Şarjör"),
            Forms(@"\bScopes?\b", "kapsam=dürbün kapsamı=dürbünü kapsamlar=dürbünler kapsamları=dürbünleri"),
            Text("Glow Sights?", @"\bGörüş Nişangah", "Parlak Nişangah"),
            Forms(@"\b(?:Reflex|Laser|Glow|Iron|Holo|Holographic|Dot|Standard|Heavy|Trench|Combat|Front|Rear|Gunner|Collimator|Mechanical|Aimpoint|AimpointCS|Experimental|2x|4x|Eotech|Cyclops|Ring|Adjustable|Ghost|Night|Improved|Target|Acog|ACOG) Sights?\b",
                "görüş=nişangah görüşü=nişangahı görüşler=nişangahlar görüşleri=nişangahları manzaralar=nişangahlar manzara=nişangah", "(?! (?:Dürbün|Nişangah))"),
            Text("Reflex Sight", @"(?<=Nişangah\p{L}* )\(Parantez\)", "(Köşeli)"),

            Text("Frame Receiver", @"\b(?:Işık Çerçevesi|Hafif Çerçevesi)(?= Gövde)", "Hafif Çerçeve"),
            Text("Frame Receiver", @"\b(?:Gövde|Kare|Çerçeve) Gövde(?:si)?(?!\p{L})", "Çerçeveli Gövde"),
            Text("Ported Barrel", @"\bNamlulu Namlu", "Delikli Namlu"),
            Text("Fluted Barrel", @"\bFlüt(?:lü)? Namlu", "Yivli Namlu"),
            Text("Light Barrel$", @"\bHafif Namlusu$", "Hafif Namlu"),
            Text("Round Projectile", @"\bMermi Mermi", "Mermi"),
            Text("Muzzle (?:Heavy )?Break", @"\bNamlu (?:Kırığı|Ağır Arası)", "Namlu Freni"),
            Text("Mag Fed Kit", @"\bŞarjör Fed Kiti", "Şarjör Beslemeli Kit"),
            Text("Hi Power", @"\bMerhaba Güç\b", "Hi Power"),
            Text("^Light stock and grip$", @"\bstok\b", "dipçik"),
            Text("properly machined grip", @"\bbir kabzası\b", "bir kabza"),

            // Modlar ana oyunun silah adlarını kullansın
            Text(@"\bAssault Rifle\b", @"\bSaldırı (?=Tüfe)", "Taarruz "),
            Text(@"\bCombat Rifle\b", @"\b(?:Savaş|Hareketli|Hafif) (?=Tüfe)", "Piyade "),
            Text(@"\bCombat Shotgun\b", @"\b(?:Savaş Av Tüfeği|Savaş Pompalı Tüfeği|Kombat Pompalı Tüfek|Combat Shotgun|Hareketli Tüfek|Hafif Tüfek Savaş)(?!\p{L}|['’])", "Pompalı Tüfek"),
            Text(@"\bLever Action Rifle\b", @"\b(?:Kol Tetiği|Kol İşlemeli|Kazmalı|Kaldıraçlı|Lever Aksiyon|Lever Action) Tüfe(?:ği|k)(?!\p{L})", "Levye Mekanizmalı Tüfek"),

            // Yakın dövüş
            Forms(@"\bKnuckles?\b", "eklem=muşta eklemi=muştası eklemler=muşta eklemleri=muştası mafsal=muşta mafsallar=muşta parmaklıkları=muştası eller=muşta yumruk=muşta yumrukları=muştası knuckles=muşta knuckle'ları=muştası"),
            new(Rx("^Knuckles$"), Rx(@"^(?:P\.|muşta)$"), _ => "Muşta"),
            Text(@"\bRusty Knuckle", @"\bRusty\b", "Paslı"),
            Text(@"\bSuper Sledge\b", @"\b(?:Süper|Super) (?:Kızak|Sledge)\b", "Süper Balyoz"),

            Text("Rusty Knuckles$", @"\bPaslı Muştası$", "Paslı Muşta"),
            Text("^Stock's in decent shape", @"^Hisse senedi\b", "Mallar"),

            // Pip-Boy: sekme adı kutuya sığar, can puanı oyundaki gibi HP
            new(Rx("^INV$"), Rx(@"^ENVA\.$"), _ => "EŞYA"),
            new(Rx("^HP$"), Rx("^SP$"), _ => "HP"),
            Text("Commonwealth Weaponry", "Çölhisar Silahları", "Commonwealth Silahları"),

            Forms("Uranium Barrel", "namluları=fıçıları namlusu=fıçısı"),
            // Kısaltmalar
            Text("^Bracers$", @"^D\.$", "Bilezikler"),
            Text("^Overdriven$", @"^A\.$", "Aşırı Yüklü"),
            Text("^VATS$", @"^V\.$", "V.A.T.S."),
            Text("^Mutated ", @"^M\. Geçirmiş", "Mutasyon Geçirmiş"),
            Text("^Electrified ", @"^E\. ", "Elektrikli "),
            Text("^Nuka-.* Ammo$", @"\bCep\.", "Cephanesi"),
            Text("Overdrive Servos", @"\b(?:Eklemlerde Aşırı Yükleme|Aşırı (?:Hız|Yük|Güç) (?:Servoları|Tahrikleri))", "Hızlandırılmış Servolar"),

            // Özgün kalan adlar
            Text("^Stimpak$", @"^İyileştir:$", "Stimpak"),
            Name(@"\bPsycho\b(?<!Raider Psycho|\ba Psycho)(?!.*look in your)", "Psikosu|Psiko(?!pat)|Sapık|Psikopat(?= m[ıi]|, jet| Jet)", "Psycho", "sayko"),
            Text(@"\bPsycho\b", @"\bPsycho mı\b", "Psycho mu"),
            Text(@"\bPsycho\b", @"\bPsycho'sa\b", "Psycho'ysa"),
            Text("^Pickman's a Psycho!$", @"\bPiskopat\b|\bSapık\b", "Psikopat"),
            Text(@"^(?:Added )?Buffout$|^Addiction Buffout$", @"\bTakviye\b", "Buffout"),
            Text("Buffout", @"\bBuff mı\b", "Buffout mu"),
            Name(@"\bDaddy-O (?:Addiction)|^(?:Added )?Daddy-O$", "Baba-O", "Daddy-O", "dedio"),
            Name(@"\bDay ?[Tt]ripper\b", "Günübirlikçi|Günübirlik Gezgin|Gündüzgezen|Günlük Gezgin|Günlük Gezici", "Day Tripper", "deytripır"),
            Text(@"\bDay ?[Tt]ripper\b", @"\bDay Tripper'si\b", "Day Tripper"),
            Name(@"\bX-Cell\b", "X[- ]Hücresi|X-Hücre", "X-Cell", "eksel"),
            Text(@"\bOverdrive\b(?! Servo)", @"\b(?:Aşırıhız|Hız Aşırtma|Aşırı (?:Yükleme|Hızı|Hızını|Hız))(?!\p{L})", "Overdrive"),
            Name("Cryolat[eo]r", "[Kk]r[iy]yolat[oö]r|Kriyoter", "Cryolator", "krayoleytır"),
            Text(@"\bFat Man\b", @"\bŞişman Adam\b|\bFat man\b", "Fat Man"),
            Text("^Fat Man Shells$", @"(?<=Fat Man )kovanlari", "Mermileri"),
            Text("^Fat Man shells!", @"(?<=Fat Man )kabukları", "mermileri"),
            Text(@"\bBroadsider\b", @"\b(?:Üstünlük|Geniş Taraflı|Geniş Yönlendirici)(?!\p{L})", "Broadsider"),
            Text(@"\bDeliverer\b", @"\b(?:Kurtarıcı|Dağıtıcı|Sağlayıcı|Teslimatçı|Verici)(?!\p{L})", "Deliverer"),
            Text(@"\bGatling Laser\b", @"\b(?:Lazer Mitralyöz|Mitralyöz Lazeri?|Toplama Lazeri)(?!\p{L})", "Gatling Lazer"),
            Text("Laser Gatling", @"\bLazer Mitralyözü", "Lazer Gatling"),
            Text("Med-X", @"\bMed-x\b", "Med-X"),
            Text("Rad-X", @"\bRad-x\b", "Rad-X"),
            Text(@"\bInstitute\b", @"\bEndüstri\b", "Enstitü"),
        };

        /// <summary>Kurulu modlardaki yanlış adlar: şimdiki Türkçe → doğrusu. Aynı Türkçe başka bir İngilizceden de geliyorsa dokunulmaz.</summary>
        public static Dictionary<string, string> Installed(IEnumerable<(string Source, string Translated)> pairs)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            var mixed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var (source, translated) in pairs)
            {
                if (translated.Length < 3 || source == translated) continue;
                string right = Fix(source, translated);
                if (!map.TryAdd(translated, right) && map[translated] != right) mixed.Add(translated);
            }
            return map.Where(p => p.Key != p.Value && !mixed.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        }

        public static string Fix(string english, string turkish)
        {
            if (ModUiLabels.AllScriptTexts.TryGetValue("yer4:" + english, out string? place)) return place;
            // Eski yamanın terminal yazılarında kalan işareti; oyunda ekranda görünür.
            if (turkish.StartsWith("[T]", StringComparison.Ordinal) && !english.Contains("[T]", StringComparison.Ordinal)) turkish = turkish[3..];
            if (english.Length > 220) return turkish;
            foreach (var rule in Rules)
                if (rule.Turkish.IsMatch(turkish) && rule.English.IsMatch(english)) turkish = rule.Turkish.Replace(turkish, m => rule.Right(m));
            return turkish;
        }
    }
}
