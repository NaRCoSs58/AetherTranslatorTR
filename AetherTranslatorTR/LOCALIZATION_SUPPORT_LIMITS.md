# AetherTranslatorTR — format and coverage limits

This file is a handoff for future source-code work. A profile that can run the pipeline does not mean the game is fully translated or runtime-tested. Never report 100% until every relevant source surface is inventoried, translated, structurally validated, and tested on that game's supported installation.

## Current verified boundaries

| Game | Existing code path | Work still required before claiming complete support |
|---|---|---|
| Skyrim LE/SE/AE | BSA extraction, STRINGS/DLSTRINGS/ILSTRINGS, plugin extraction, Interface Translate, loose-file package generation. | BSA writing is absent. General SWF/GFX text is not extracted. MO2/Vortex scanning is candidate discovery, not active-profile/priority resolution. Creation, plugin and archive scan failures must remain visible and block output. Runtime/game/save testing is separate. |
| Fallout 3 / New Vegas | Shared BSA, string-table and plugin reader paths. | Validate game-specific BSA variants and record/subrecord allowlists independently; verify DLC/voice paths, CP1252/1254 needs and localized-table dependencies with fixtures and real owned archives. Current shared whitelist does not establish full coverage. |
| Fallout 4 | BA2 GNRL path, plugin and string-table path, Interface Translate extraction. | BA2 DX10 is not indexed; no BA2 writer. Validate Next-Gen/AE and Creation versions, note/terminal records, fonts and loose-file priority. |
| Oblivion Classic | BSA v103 path and TES4 20-byte header branch. | Validate Oblivion-specific records/subrecords, encoding, localized tables, assets and load order. Header support alone is not translation support. |
| Oblivion Remastered | Profile metadata only; translation/export disabled. | Separate Unreal PAK and IoStore `.utoc/.ucas` extraction, localization format, rebuilding/mount policy, version validation and runtime testing. Do not route through BSA/BA2 readers. |
| Fallout 76 | Read-only analysis profile; translation/deployment is blocked. | Bethesda does not support mods or third-party programs for Fallout 76. Do not enable patch/Data/BA2 deployment without a verified official supported route and security review. |

## Safety invariants

- A scan error or a referenced missing localization table blocks package generation and direct installation.
- A broken UTF-16LE Interface Translate file fails package verification.
- A selected-scope success message never implies whole-game coverage. Font glyph verification is only reported when the font was actually inspected or generated and checked.
- Do not modify game files, Saves, INIs, user mods, Creations, or SCSKiller during source development. Do not install a test package without explicit approval.
- Old user-provided Nexus archives are structural references only. Do not reuse their translation text or assets.
- Do not use paid APIs without explicit approval. Never bypass TLS verification or expose API keys.

## Maintained technical references

- [xEdit / TES5Edit](https://github.com/TES5Edit/TES5Edit) and its [BSArch source](https://github.com/TES5Edit/TES5Edit/blob/dev-4.1.6/BSArch.dpr): Bethesda archive variants; reference the license before copying code.
- [xEdit FOP documentation](https://github.com/TES5Edit/fopdoc): Fallout 3/New Vegas plugin records.
- [Mutagen](https://github.com/Mutagen-Modding/Mutagen): maintained .NET Bethesda plugin ecosystem; review its GPL-3.0 license before reuse.
- [Epic Unreal localization overview](https://dev.epicgames.com/documentation/unreal-engine/localization-overview-for-unreal-engine?lang=en-US) and [packaging settings](https://dev.epicgames.com/documentation/unreal-engine/project-section-of-the-unreal-engine-project-settings?lang=en-US): Unreal localization and container concepts.
- [CUE4Parse](https://github.com/FabianFG/CUE4Parse) and [retoc](https://github.com/trumank/retoc): research references for Unreal package/IoStore tooling; they do not prove support for a particular Oblivion Remastered build.
- [Bethesda Fallout 76 third-party program guidance](https://help.bethesda.net/app/answers/detail/a_id/44429/~/can-i-use-mods-or-other-third-party-programs-with-fallout-76%3F).

These references inform architecture research only. Verify current versions, exact file layouts and licenses before adopting any implementation.

## Skyrim kullanıcı örnekleri ve kurulu çıktı — 28.11.2026

Kullanıcının Skyrim örneğinin dış paketi bir BSA, bir küçük ESP ve iki URL dosyası. BSA v105 ve ad envanterinde 332 öğe içeriyor; 79'ar STRINGS/DLSTRINGS/ILSTRINGS, 15 SWF, 1 GFX ve 64 DDS görüldü. Bu yapı biçim referansı olarak incelendi, iç metin/varlıklar kopyalanmadı. Bu projedeki BSA okuyucu v105'i destekliyor, BSA yazıcı yok.

Kurulu uygulamadaki Skyrim_Test_Mod_TR.zip yalnızca 2 Creation adı için beş string tablosu ve 456 kayıt taşıyor; Skyrim ana oyun/DLC, 861 arayüz anahtarı ve diğer içerikler yok. fonts_en.swf mevcut ama glyph ve runtime doğrulaması yok. ZIP'in eski FOMOD açıklaması yanlış biçimde %100 iddia ediyor; güncel kaynak kod açıklaması seçilen kapsamı belirtiyor. Eski ZIP tam yama olarak sunulamaz.

Önceki kurulu kaynak sayımındaki 92.797 kayıt, 15 dakika hedefi için en az yaklaşık 103 kayıt/saniye gerektiriyor. Bu hız/kalite düzeyinde tam test yok; hedef doğrulanmamış.

Nexus: [Fallout 3 Türkçe yama](https://www.nexusmods.com/fallout3/mods/27202?tab=files) sayfasında Türkçe karakterler için Fallout.ini kullanan isteğe bağlı dosya yönergesi var; bu projede kullanıcı INI'leri değiştirilmeyecek. [Oblivion Remastered Türkçe yama](https://www.nexusmods.com/oblivionremastered/mods/5617) sayfasının izinleri dosyanın değiştirilmesine ve varlıklarının yeniden kullanımına izin vermiyor. Skyrim 70113, Fallout 4 108222 ve Oblivion Classic 50761 sayfaları bu araştırmada 403 verdi; izin durumu teyit edilmedi.


## Takip düzeltmesi — 28.11.2026

- Yukarıdaki ilk incelemeden sonra eski ZIP'in yanlış FOMOD “%100” açıklaması, yalnızca paket içi fomod/info.xml değiştirilerek “iki Creation / 456 kayıtlık kısmi test paketi” olarak düzeltildi.
- Paket öncesi bire bir kopyası ve SHA-256 doğrulaması Belgeler\Codex\AetherTranslatorTR_backups altında tutuluyor. ZIP'in diğer 6 girdisinin açılmış içerik hash'leri değişmedi; toplam girdi sayısı 7.
- Paket oyuna kurulmadı. İçerik hâlâ kısmi; tam Skyrim Türkçe yaması değildir.


## İki Creation için anahtar karşılaştırması — 28.11.2026

- Kullanıcının verdiği eski BSA, AetherTranslator'ın gerçek v105 okuyucusuyla açıldı. Yalnızca ccasvsse001-almsivi ve ccafdsse001-dwesanctuary için tablo kimlikleri karşılaştırıldı; çeviri satırları gösterilmedi veya kopyalanmadı.
- Beş tabloda Aether çıktısındaki 456 kayıt kimliğinin tamamı eski örnekte de bulundu. 53 değer birebir aynı, 403 farklıydı. Eşleşen kimlikler yalnızca bu iki Creation'ın kayıt kapsamını doğrular; metin kalitesini, güncelliği veya tüm oyunu doğrulamaz.
- Olumlu teknik kanıt: gerçek bir Skyrim v105 BSA'sı okundu ve iki seçili Creation'ın tablo anahtar kümeleri karşılaştırıldı. Tam Skyrim paketi için kanıt değildir.

