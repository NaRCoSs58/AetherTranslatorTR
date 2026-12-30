# Programin okudugu butun satirlari dosyaya doker (hicbir oyun dosyasi degismez).
param([string]$Cekirdek,[string]$Oyun,[string]$Kurulum,[string]$Cikti)
[Threading.Thread]::CurrentThread.CurrentCulture=[Globalization.CultureInfo]::InvariantCulture
$null=[Reflection.Assembly]::LoadFrom("$Cekirdek\BethesdaTrTranslator.Core.dll")
$tur=[BethesdaTrTranslator.Core.Models.GameType]::$Oyun
$katalog=[BethesdaTrTranslator.Core.Games.GameCatalog]
$profil=$katalog::GetByType($tur)
$tara=[BethesdaTrTranslator.Core.Games.PluginScanner]
$ek=$tara::ScanPlugins($profil,$Kurulum,$null)
foreach($p in $ek){$p.Selected=$true}
$is=$tara::ExtractAllTranslatableText($profil,$Kurulum,$ek,$false)
$w=[IO.StreamWriter]::new($Cikti,$false,[Text.UTF8Encoding]::new($false))
foreach($e in $is.Entries){ $w.WriteLine(("{0}`t{1:X8}`t{2:X8}`t{3}`t{4}`t{5}`t{6}" -f $e.PluginFileName,$e.FormId,$e.StringId,$e.RecordType,$e.SubrecordType,$e.StringsFilePathInOutput,$e.OriginalText.Replace('\','\\').Replace("`r",'\r').Replace("`n",'\n').Replace("`t",'\t'))) }
$w.Close(); "$Oyun eklenti=$($ek.Count) satir=$($is.Entries.Count)"

