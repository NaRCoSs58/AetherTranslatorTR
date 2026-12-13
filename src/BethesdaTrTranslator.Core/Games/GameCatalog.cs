using System;
using System.Collections.Generic;
using BethesdaTrTranslator.Core.Models;

namespace BethesdaTrTranslator.Core.Games
{
    public sealed class GameFamilyOption
    {
        public GameFamily Family { get; init; }
        public string DisplayName { get; init; } = string.Empty;
        public override string ToString() => DisplayName;
    }

    public static class GameCatalog
    {
        public static readonly GameProfile SkyrimSE = new()
        {
            GameType = GameType.SkyrimSE,
            DisplayName = "The Elder Scrolls V: Skyrim (Special / Anniversary Edition)",
            SteamAppId = "489830",
            ExecutableNames = new[] { "SkyrimSE.exe", "SkyrimSELauncher.exe" },
            RegistrySubKeys = new[]
            {
                @"SOFTWARE\WOW6432Node\Bethesda Softworks\Skyrim Special Edition",
                @"SOFTWARE\Bethesda Softworks\Skyrim Special Edition"
            },
            SteamFolderNames = new[] { "Skyrim Special Edition" },
            ArchiveExtension = ".bsa",
            FontArchiveName = "Skyrim - Interface.bsa",
            FontSwfRelativePath = @"Interface\fonts_en.swf",
            BasePluginNames = new[] { "Skyrim.esm", "Update.esm" },
            OfficialDlcNames = new[] { "Dawnguard.esm", "HearthFires.esm", "Dragonborn.esm" },
            DefaultUtf8Strings = true,
            IsFullTranslationSupported = true,
            SupportsCreationClub = true,
            CreationManifestFileName = "Skyrim.ccc",
            ModToolkitLabel = "Creation Kit & Creations (Creation Club)"
        };

        public static readonly GameProfile SkyrimVR = new()
        {
            GameType = GameType.SkyrimVR,
            DisplayName = "The Elder Scrolls V: Skyrim VR",
            SteamAppId = "611670",
            ExecutableNames = new[] { "SkyrimVR.exe" },
            RegistrySubKeys = new[]
            {
                @"SOFTWARE\WOW6432Node\Bethesda Softworks\Skyrim VR",
                @"SOFTWARE\Bethesda Softworks\Skyrim VR"
            },
            SteamFolderNames = new[] { "SkyrimVR" },
            ArchiveExtension = ".bsa",
            FontArchiveName = "Skyrim - Interface.bsa",
            FontSwfRelativePath = @"Interface\fonts_en.swf",
            BasePluginNames = new[] { "Skyrim.esm", "Update.esm", "SkyrimVR.esm" },
            OfficialDlcNames = new[] { "Dawnguard.esm", "HearthFires.esm", "Dragonborn.esm" },
            DefaultUtf8Strings = true,
            IsFullTranslationSupported = true,
            SupportsCreationClub = true,
            CreationManifestFileName = "Skyrim.ccc",
            ModToolkitLabel = "Creation Kit & Creations (VR)"
        };

        public static readonly GameProfile SkyrimLE = new()
        {
            GameType = GameType.SkyrimLE,
            DisplayName = "The Elder Scrolls V: Skyrim (Legendary Edition / 2011)",
            SteamAppId = "72850",
            ExecutableNames = new[] { "TESV.exe", "SkyrimLauncher.exe" },
            RegistrySubKeys = new[]
            {
                @"SOFTWARE\WOW6432Node\Bethesda Softworks\Skyrim",
                @"SOFTWARE\Bethesda Softworks\Skyrim"
            },
            SteamFolderNames = new[] { "Skyrim" },
            ArchiveExtension = ".bsa",
            FontArchiveName = "Skyrim - Interface.bsa",
            FontSwfRelativePath = @"Interface\fonts_en.swf",
            BasePluginNames = new[] { "Skyrim.esm", "Update.esm" },
            OfficialDlcNames = new[] { "Dawnguard.esm", "HearthFires.esm", "Dragonborn.esm" },
            DefaultUtf8Strings = false,
            IsFullTranslationSupported = true,
            SupportsCreationClub = false,
            ModToolkitLabel = "Creation Kit (2011) • Creation Club yok"
        };

        public static readonly GameProfile Fallout4 = new()
        {
            GameType = GameType.Fallout4,
            DisplayName = "Fallout 4 (Standard / GOTY / Next-Gen / Anniversary)",
            SteamAppId = "377160",
            ExecutableNames = new[] { "Fallout4.exe", "Fallout4Launcher.exe" },
            RegistrySubKeys = new[]
            {
                @"SOFTWARE\WOW6432Node\Bethesda Softworks\Fallout4",
                @"SOFTWARE\Bethesda Softworks\Fallout4"
            },
            SteamFolderNames = new[]
            {
                "Fallout 4",
                "Fallout 4 GOTY"
            },
            ArchiveExtension = ".ba2",
            FontArchiveName = "Fallout4 - Interface.ba2",
            FontSwfRelativePath = @"Interface\fonts_en.swf",
            BasePluginNames = new[] { "Fallout4.esm" },
            OfficialDlcNames = new[]
            {
                "DLCRobot.esm", "DLCworkshop01.esm", "DLCCoast.esm",
                "DLCworkshop02.esm", "DLCworkshop03.esm", "DLCNukaWorld.esm"
            },
            DefaultUtf8Strings = true,
            IsFullTranslationSupported = true,
            SupportsCreationClub = true,
            CreationManifestFileName = "Fallout4.ccc",
            ModToolkitLabel = "Creation Kit & Creations (Creation Club)"
        };

        public static readonly GameProfile Fallout4VR = new()
        {
            GameType = GameType.Fallout4VR,
            DisplayName = "Fallout 4 VR",
            SteamAppId = "611660",
            ExecutableNames = new[] { "Fallout4VR.exe" },
            RegistrySubKeys = new[]
            {
                @"SOFTWARE\WOW6432Node\Bethesda Softworks\Fallout 4 VR",
                @"SOFTWARE\Bethesda Softworks\Fallout 4 VR"
            },
            SteamFolderNames = new[] { "Fallout 4 VR" },
            ArchiveExtension = ".ba2",
            FontArchiveName = "Fallout4 - Interface.ba2",
            FontSwfRelativePath = @"Interface\fonts_en.swf",
            BasePluginNames = new[] { "Fallout4.esm", "Fallout4_VR.esm" },
            OfficialDlcNames = new[]
            {
                "DLCRobot.esm", "DLCworkshop01.esm", "DLCCoast.esm",
                "DLCworkshop02.esm", "DLCworkshop03.esm", "DLCNukaWorld.esm"
            },
            DefaultUtf8Strings = true,
            IsFullTranslationSupported = true,
            SupportsCreationClub = true,
            CreationManifestFileName = "Fallout4.ccc",
            ModToolkitLabel = "Creation Kit & Creations (VR)"
        };

        public static readonly GameProfile Fallout76 = new()
        {
            GameType = GameType.Fallout76,
            DisplayName = "Fallout 76",
            SteamAppId = "1151340",
            ExecutableNames = new[] { "Fallout76.exe" },
            RegistrySubKeys = new[]
            {
                @"SOFTWARE\WOW6432Node\Bethesda Softworks\Fallout 76",
                @"SOFTWARE\Bethesda Softworks\Fallout 76"
            },
            SteamFolderNames = new[] { "Fallout76" },
            ArchiveExtension = ".ba2",
            FontArchiveName = "SeventySix - Interface.ba2",
            FontSwfRelativePath = @"Interface\fonts_en.swf",
            BasePluginNames = new[] { "SeventySix.esm" },
            OfficialDlcNames = Array.Empty<string>(),
            DefaultUtf8Strings = true,
            IsFullTranslationSupported = false,
            SupportsCreationClub = false,
            ModToolkitLabel = "Çevrimiçi oyun • Creation Kit / Creation Club yok"
        };

        public static readonly GameProfile Fallout3 = new()
        {
            GameType = GameType.Fallout3,
            DisplayName = "Fallout 3",
            SteamAppId = "22370",
            ExecutableNames = new[] { "Fallout3.exe", "FalloutLauncher.exe" },
            RegistrySubKeys = new[]
            {
                @"SOFTWARE\WOW6432Node\Bethesda Softworks\Fallout3",
                @"SOFTWARE\Bethesda Softworks\Fallout3"
            },
            SteamFolderNames = new[] { "Fallout 3 goty", "Fallout 3" },
            ArchiveExtension = ".bsa",
            FontArchiveName = "Fallout - Misc.bsa",
            FontSwfRelativePath = string.Empty,
            BasePluginNames = new[] { "Fallout3.esm" },
            OfficialDlcNames = new[] { "Anchorage.esm", "ThePitt.esm", "BrokenSteel.esm", "PointLookout.esm", "Zeta.esm" },
            DefaultUtf8Strings = false,
            IsFullTranslationSupported = true,
            SupportsCreationClub = false,
            ModToolkitLabel = "G.E.C.K. & Klasik Modlar • Creation Club yok"
        };

        public static readonly GameProfile FalloutNV = new()
        {
            GameType = GameType.FalloutNV,
            DisplayName = "Fallout: New Vegas",
            SteamAppId = "22380",
            ExecutableNames = new[] { "FalloutNV.exe", "FalloutNVLauncher.exe" },
            RegistrySubKeys = new[]
            {
                @"SOFTWARE\WOW6432Node\Bethesda Softworks\FalloutNV",
                @"SOFTWARE\Bethesda Softworks\FalloutNV"
            },
            SteamFolderNames = new[] { "Fallout New Vegas" },
            ArchiveExtension = ".bsa",
            FontArchiveName = "Fallout - Misc.bsa",
            FontSwfRelativePath = string.Empty,
            BasePluginNames = new[] { "FalloutNV.esm" },
            OfficialDlcNames = new[] { "DeadMoney.esm", "HonestHearts.esm", "OldWorldBlues.esm", "LonesomeRoad.esm", "GunRunnersArsenal.esm" },
            DefaultUtf8Strings = false,
            IsFullTranslationSupported = true,
            SupportsCreationClub = false,
            ModToolkitLabel = "G.E.C.K. & Klasik Modlar • Creation Club yok"
        };

        // Profiles are intentionally independent. The TES4 plugin codec currently uses a
        // Skyrim/Fallout subrecord whitelist, so Classic remains analysis-only until an
        // Oblivion-specific record and localized-archive validator is available.
        public static readonly GameProfile OblivionClassic = new()
        {
            GameType = GameType.OblivionClassic,
            DisplayName = "The Elder Scrolls IV: Oblivion Classic (2006)",
            SteamAppId = "22330",
            ExecutableNames = new[] { "Oblivion.exe", "OblivionLauncher.exe" },
            RegistrySubKeys = new[] { @"SOFTWARE\WOW6432Node\Bethesda Softworks\Oblivion", @"SOFTWARE\Bethesda Softworks\Oblivion" },
            SteamFolderNames = new[] { "Oblivion", "Oblivion GOTY" },
            ArchiveExtension = ".bsa",
            FontArchiveName = "Oblivion - Misc.bsa",
            FontSwfRelativePath = string.Empty,
            BasePluginNames = new[] { "Oblivion.esm" },
            OfficialDlcNames = new[] { "DLCShiveringIsles.esp", "DLCSpellTomes.esp", "DLCFrostcrag.esp", "DLCMehrunesRazor.esp", "DLCHorseArmor.esp", "DLCThievesDen.esp", "DLCVileLair.esp", "DLCBattlehornCastle.esp", "DLCOrrey.esp" },
            DefaultUtf8Strings = false,
            IsFullTranslationSupported = false,
            SupportsCreationClub = false,
            ModToolkitLabel = "Construction Set • Resmî Creation Club yok",
            SupportStatus = "Oyun/eklenti tespiti ve sağlık taraması; Oblivion'a özel çeviri doğrulaması bekliyor"
        };

        // Bethesda states that Remastered has no official mod support. Detection and
        // read-only health checks are enabled; all patch installation/export is fail-closed.
        public static readonly GameProfile OblivionRemastered = new()
        {
            GameType = GameType.OblivionRemastered,
            DisplayName = "The Elder Scrolls IV: Oblivion Remastered (2025)",
            SteamAppId = "2623190",
            ExecutableNames = new[] { "OblivionRemastered.exe" },
            SteamFolderNames = new[] { "Oblivion Remastered" },
            ArchiveExtension = ".pak",
            FontArchiveName = string.Empty,
            FontSwfRelativePath = string.Empty,
            BasePluginNames = Array.Empty<string>(),
            OfficialDlcNames = Array.Empty<string>(),
            DefaultUtf8Strings = true,
            IsFullTranslationSupported = false,
            SupportsCreationClub = false,
            ModToolkitLabel = "Resmî Creation Kit & Creation Club yok (salt okunur)",
            SupportStatus = "Salt okunur tespit/sağlık profili; resmî mod desteği yok, yama dışa aktarma/kurma kapalı"
        };

        public static IReadOnlyList<GameProfile> AllProfiles { get; } = new[]
        {
            SkyrimSE,
            SkyrimVR,
            SkyrimLE,
            Fallout4,
            Fallout4VR,
            Fallout76,
            Fallout3,
            FalloutNV,
            OblivionClassic,
            OblivionRemastered
        };

        public static IReadOnlyList<GameFamilyOption> FamilyMenuOptions { get; } = new[]
        {
            new GameFamilyOption { Family = GameFamily.Skyrim, DisplayName = "Skyrim (LE / SE / AE / VR)" },
            new GameFamilyOption { Family = GameFamily.Fallout4, DisplayName = "Fallout 4 / Fallout 4 VR" },
            new GameFamilyOption { Family = GameFamily.Fallout76, DisplayName = "Fallout 76" },
            new GameFamilyOption { Family = GameFamily.Fallout3, DisplayName = "Fallout 3" },
            new GameFamilyOption { Family = GameFamily.FalloutNV, DisplayName = "Fallout: New Vegas" },
            new GameFamilyOption { Family = GameFamily.OblivionClassic, DisplayName = "Oblivion Classic (2006)" },
            new GameFamilyOption { Family = GameFamily.OblivionRemastered, DisplayName = "Oblivion Remastered (2025) — salt okunur" }
        };

        public static GameProfile GetByType(GameType type) => type switch
        {
            GameType.SkyrimSE => SkyrimSE,
            GameType.SkyrimVR => SkyrimVR,
            GameType.SkyrimLE => SkyrimLE,
            GameType.Fallout4 => Fallout4,
            GameType.Fallout4VR => Fallout4VR,
            GameType.Fallout76 => Fallout76,
            GameType.Fallout3 => Fallout3,
            GameType.FalloutNV => FalloutNV,
            GameType.OblivionClassic => OblivionClassic,
            GameType.OblivionRemastered => OblivionRemastered,
            _ => SkyrimSE
        };

        public static GameFamily GetFamily(GameType type) => type switch
        {
            GameType.SkyrimSE or GameType.SkyrimVR or GameType.SkyrimLE => GameFamily.Skyrim,
            GameType.Fallout4 or GameType.Fallout4VR => GameFamily.Fallout4,
            GameType.Fallout76 => GameFamily.Fallout76,
            GameType.Fallout3 => GameFamily.Fallout3,
            GameType.FalloutNV => GameFamily.FalloutNV,
            GameType.OblivionClassic => GameFamily.OblivionClassic,
            GameType.OblivionRemastered => GameFamily.OblivionRemastered,
            _ => GameFamily.Skyrim
        };

        public static IReadOnlyList<GameProfile> GetProfilesForFamily(GameFamily family) => family switch
        {
            // Order newest/universal first so AutoDetect selects newest if multiple editions exist
            GameFamily.Skyrim => new[] { SkyrimSE, SkyrimVR, SkyrimLE },
            GameFamily.Fallout4 => new[] { Fallout4, Fallout4VR },
            GameFamily.Fallout76 => new[] { Fallout76 },
            GameFamily.Fallout3 => new[] { Fallout3 },
            GameFamily.FalloutNV => new[] { FalloutNV },
            GameFamily.OblivionClassic => new[] { OblivionClassic },
            GameFamily.OblivionRemastered => new[] { OblivionRemastered },
            _ => new[] { SkyrimSE, SkyrimVR, SkyrimLE }
        };
    }
}
