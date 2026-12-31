using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BethesdaTrTranslator.Core.Deployment
{
    /// <summary>
    /// Writes a standalone remover for the isolated mod output (separate from the game-patch uninstaller).
    /// It only deletes files this package generated and that are still byte-identical (SHA-256 manifest);
    /// it refuses to run in a game folder and never touches game files or other mods.
    /// </summary>
    public static class ModOutputUninstaller
    {
        public const string BatName = "Aether_Mod_Kaldir.bat";
        public const string ScriptName = "Aether_Mod_Kaldir.ps1";
        public const string ManifestName = "Aether_Mod_Manifest.json";

        /// <summary>Writes bat + ps1 + manifest into <paramref name="modRoot"/>; returns the bat path.</summary>
        public static string Write(string modRoot, IReadOnlyDictionary<string, byte[]> generatedFiles)
        {
            Directory.CreateDirectory(modRoot);
            var files = generatedFiles
                .Select(kv => new { Path = kv.Key.Replace('/', '\\').TrimStart('\\'), Sha256 = Convert.ToHexString(SHA256.HashData(kv.Value)) })
                .OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase)
                .ToList();
            string json = JsonSerializer.Serialize(new { Files = files }, new JsonSerializerOptions { WriteIndented = true });

            var utf8 = new UTF8Encoding(false);
            File.WriteAllText(Path.Combine(modRoot, ManifestName), json, utf8);
            File.WriteAllText(Path.Combine(modRoot, ScriptName), PowerShellScript.Replace("\r\n", "\n").Replace("\n", "\r\n"), utf8);
            string batPath = Path.Combine(modRoot, BatName);
            File.WriteAllText(batPath, BatScript.Replace("\r\n", "\n").Replace("\n", "\r\n"), utf8);
            return batPath;
        }

        // ASCII only: Windows PowerShell 5.1 reads BOM-less files as ANSI.
        internal const string BatScript = @"@echo off
chcp 65001 >nul
echo.
echo Aether mod ciktisi kaldiriliyor.
echo Yalnizca bu paketin urettigi ve degismemis dosyalar silinir; oyun dosyalarina dokunulmaz.
echo.
powershell -NoProfile -ExecutionPolicy Bypass -File ""%~dp0Aether_Mod_Kaldir.ps1"" ""%~1""
set RC=%ERRORLEVEL%
echo.
if not ""%RC%""==""0"" goto done
if not ""%~1""=="""" goto done
del ""%~dp0Aether_Mod_Kaldir.ps1"" >nul 2>&1
echo Tamamlandi. MO2 / Vortex kullaniyorsaniz modu yoneticinin kendi listesinden de kaldirin.
pause
(goto) 2>nul & del ""%~f0""
:done
pause
";

        internal const string PowerShellScript = @"param([string]$Target)
$ErrorActionPreference = 'Stop'
$here = (Split-Path -Parent $MyInvocation.MyCommand.Path).TrimEnd('\')
if ([string]::IsNullOrWhiteSpace($Target)) { $Target = $here }
try {
  $Target = [IO.Path]::GetFullPath($Target).TrimEnd('\')
  $own = ($Target -ieq $here)
  $mf = Join-Path $here 'Aether_Mod_Manifest.json'
  if (-not (Test-Path -LiteralPath $mf)) { throw 'Manifest bulunamadi: hicbir dosya silinmedi.' }
  if (-not (Test-Path -LiteralPath $Target -PathType Container)) { throw 'Hedef klasor bulunamadi: hicbir dosya silinmedi.' }
  foreach ($d in @($Target, (Split-Path -Parent $Target))) {
    if ($d -and (Test-Path -LiteralPath $d)) {
      $exe = Get-ChildItem -LiteralPath $d -Filter *.exe -File -ErrorAction SilentlyContinue |
             Where-Object { $_.Name -match '^(Skyrim|TESV|Fallout|Oblivion|Starfield)' }
      if ($exe) { throw 'Bu klasor bir oyun klasoru gibi gorunuyor. Oyun yamasi icin Aether_Yama_Kaldir.bat kullanin; hicbir dosya silinmedi.' }
    }
  }
  $m = Get-Content -LiteralPath $mf -Raw -Encoding UTF8 | ConvertFrom-Json
  $removed = 0; $kept = 0
  $dirs = New-Object System.Collections.Generic.HashSet[string]
  $sha = [System.Security.Cryptography.SHA256]::Create()
  foreach ($f in $m.Files) {
    foreach ($pre in @('', 'Data\')) {
      $full = [IO.Path]::GetFullPath((Join-Path $Target ($pre + $f.Path)))
      if (-not $full.StartsWith($Target + '\', [StringComparison]::OrdinalIgnoreCase)) { throw ('Hedef disi yol reddedildi: ' + $f.Path) }
      if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { continue }
      $fs = [IO.File]::OpenRead($full)
      try { $h = ([BitConverter]::ToString($sha.ComputeHash($fs))).Replace('-', '') } finally { $fs.Dispose() }
      if ($h -eq $f.Sha256) {
        Remove-Item -LiteralPath $full -Force
        $removed++
        [void]$dirs.Add((Split-Path -Parent $full))
      } else {
        $kept++
        Write-Host ('Degistirilmis, korundu: ' + $f.Path)
      }
    }
  }
  foreach ($d in ($dirs | Sort-Object Length -Descending)) {
    $cur = $d
    while ($cur.Length -gt $Target.Length -and (Test-Path -LiteralPath $cur) -and -not (Get-ChildItem -LiteralPath $cur -Force | Select-Object -First 1)) {
      Remove-Item -LiteralPath $cur -Force
      $cur = Split-Path -Parent $cur
    }
  }
  $info = Join-Path $Target 'fomod\info.xml'
  if ((Test-Path -LiteralPath $info) -and ((Get-Content -LiteralPath $info -Raw -Encoding UTF8) -match 'AetherTranslator TR|Arvelion Translator')) {
    Remove-Item -LiteralPath $info -Force
    $fd = Split-Path -Parent $info
    if (-not (Get-ChildItem -LiteralPath $fd -Force | Select-Object -First 1)) { Remove-Item -LiteralPath $fd -Force }
  }
  Write-Host ('Silinen dosya: ' + $removed + ', korunan (degistirilmis): ' + $kept)
  if ($kept -gt 0) { Write-Host 'Degistirilmis dosyalar silinmedi; kaldirma araclari tekrar calistirmak icin birakildi.'; exit 2 }
  if ($own) { Remove-Item -LiteralPath $mf -Force }
  exit 0
} catch {
  Write-Host ('HATA: ' + $_.Exception.Message)
  exit 1
}
";
    }
}
