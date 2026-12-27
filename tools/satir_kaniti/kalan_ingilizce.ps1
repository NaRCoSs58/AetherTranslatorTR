# Oyun basina rapor: okunan satir, Turkce, Ingilizce kalan, yarim kalan. Yalniz okur; hafizanin kopyasi verilir.
param([string]$Cekirdek,[string]$Oyun,[string]$Kurulum,[string]$Hafiza,[string]$Cikti)
[Threading.Thread]::CurrentThread.CurrentCulture=[Globalization.CultureInfo]::InvariantCulture
$env:PATH="$Cekirdek;$Cekirdek\runtimes\win-x64\native;$env:PATH"
$null=[Reflection.Assembly]::LoadFrom("$Cekirdek\BethesdaTrTranslator.Core.dll")
Get-ChildItem $Cekirdek -Filter '*SQLite*.dll' | Where-Object Name -ne 'e_sqlite3.dll' | ForEach-Object { $null=[Reflection.Assembly]::LoadFrom($_.FullName) }
$profil=[BethesdaTrTranslator.Core.Games.GameCatalog]::GetByType([BethesdaTrTranslator.Core.Models.GameType]::$Oyun)
$sozluk=[BethesdaTrTranslator.Core.Translation.TurkishGlossary]::new()
$sozluk.LoadEmbeddedForFamily([BethesdaTrTranslator.Core.Games.GameCatalog]::GetFamily($profil.GameType))
$bellek=[BethesdaTrTranslator.Core.Translation.TranslationCacheDb]::new($Hafiza)
$tur=([AppDomain]::CurrentDomain.GetAssemblies() | ForEach-Object { try{$_.GetTypes()}catch{} } | Where-Object Name -eq 'RemainingEnglishScanner')[0]
$r=$tur.GetMethod('Scan').Invoke($null,@($profil,$Kurulum,$null,$sozluk,$bellek,$null,[Threading.CancellationToken]::None))
"$Oyun toplam=$($r.All.Total) ingilizce=$($r.All.English) yarim=$($r.All.Mixed)"
foreach($k in $r.ByKind.Keys){ "   $k toplam=$($r.ByKind[$k].Total) ingilizce=$($r.ByKind[$k].English) yarim=$($r.ByKind[$k].Mixed)" }
foreach($k in $r.Skipped.Keys){ "   sayilmayan: $k = $($r.Skipped[$k])" }
$r.Lines | ForEach-Object { "{0}`t{1}`t{2}`t{3}`t{4}" -f $_.Source,$_.Record,$_.EditorId,$_.MixedWord,$_.Text.Replace("`r",'').Replace("`n",'\n') } | Set-Content $Cikti -Encoding utf8
$bellek.Dispose()

