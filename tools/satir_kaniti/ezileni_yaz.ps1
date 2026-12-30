# Ezilen satirlarin Turkcesini eklentiye yazar. -Kur verilmezse yalniz deneme dosyasi uretir.
param([string]$Cekirdek,[string]$SP,[string]$Eklenti,[string]$Data,[switch]$Kur,[switch]$Reddet) # -Reddet: etiketi uymayan satirlar yazilmaz; once etiket.tsv elle bakilir
[Threading.Thread]::CurrentThread.CurrentCulture=[Globalization.CultureInfo]::InvariantCulture
$asm=[Reflection.Assembly]::LoadFrom("$Cekirdek\BethesdaTrTranslator.Core.dll"); $T=@{}; foreach($n in 'PluginRecordCodec','ModInPlaceWriter','ModInPlaceTarget','ModLedger','TagProtector'){ $T[$n]=$asm.GetTypes()|Where-Object Name -eq $n|Select-Object -First 1 }
$F4=[BethesdaTrTranslator.Core.Models.GameType]::Fallout4; $u=[Text.UTF8Encoding]::new($false); $yol="$Data\$Eklenti"
$hazir=[Text.Json.JsonSerializer]::Deserialize([IO.File]::ReadAllText("$SP\ezilen.json"),[Collections.Generic.Dictionary[string,string]])
$ac={param($s) [regex]::Replace($s,'\\(.)',{param($m) switch -CaseSensitive ($m.Groups[1].Value){'n'{"`n"}'r'{"`r"}'t'{"`t"}'\'{'\'}default{$m.Value}}})}
$tr=@{}; foreach($i in 1,2){ foreach($l in [IO.File]::ReadAllLines("$SP\cevir_cikti$i.tsv")){ $x=$l.Split("`t"); $tr[$x[0]]=$x[1] } }
$dz=0; if(Test-Path "$SP\denetim.tsv"){ foreach($l in [IO.File]::ReadAllLines("$SP\denetim.tsv")){ $x=$l.Split("`t"); if($tr.ContainsKey($x[0]) -and $x[1]){ $tr[$x[0]]=$x[1]; $dz++ } } }
$el=[Collections.Generic.Dictionary[string,string]]::new(); foreach($i in 1,2){ foreach($l in [IO.File]::ReadAllLines("$SP\cevir_girdi$i.tsv")){ $x=$l.Split("`t"); $el[$x[1]+'|'+(& $ac $x[2])]=(& $ac $tr[$x[0]]) } }
$cik=$T.PluginRecordCodec.GetMethods()|Where-Object {$_.Name -eq 'Extract'}|Select-Object -First 1; $ex=$cik.Invoke($null,@($yol,$u,$F4))
$map=[Collections.Generic.Dictionary[string,string]]::new(); $yok=0; $etiket=[Collections.Generic.List[string]]::new()
foreach($e in $ex.EmbeddedEntries){ $k="$($e.RecordType):$($e.SubrecordType)|$($e.OriginalText)"; $v=$null
 if(!$hazir.TryGetValue(('{0:X8}|' -f $e.FormId)+$k,[ref]$v) -and !$el.TryGetValue($k,[ref]$v)){ $yok++; if($yok -le 5){"bulunamadi $k"}; continue }
 if($v -ceq $e.OriginalText){continue}
 if(!$T.TagProtector.GetMethod('IsEngineSafe',[type[]]@([string],[string])).Invoke($null,@($e.OriginalText,$v))){ $etiket.Add("$k => $v"); [IO.File]::AppendAllText("$SP\etiket.tsv",(($k.Split("|")[0]),$e.OriginalText,$v|ForEach-Object{$_.Replace("`r","\r").Replace("`n","\n").Replace("`t","\t")}|Join-String -Separator "`t")+"`n"); if($Reddet){continue} }
 $map[$e.UniqueKey]=$v }
"satir $($ex.EmbeddedEntries.Count) yazilacak $($map.Count) karsiligi yok $yok etiket uymaz $($etiket.Count) denetci duzeltmesi $dz"; $etiket|Select-Object -First 8|ForEach-Object{$_.Substring(0,[math]::Min(260,$_.Length))}
$yaz=$T.PluginRecordCodec.GetMethods()|Where-Object {$_.Name -eq 'ApplyEmbeddedTranslations'}|Select-Object -First 1
$b=$yaz.Invoke($null,@($yol,$map,$u,$F4)); $T.PluginRecordCodec.GetMethod('VerifyPluginBinaryIntegrity').Invoke($null,@([byte[]]$b,$F4)); $c="$SP\deneme\$Eklenti"; New-Item -ItemType Directory "$SP\deneme" -Force|Out-Null; [IO.File]::WriteAllBytes($c,$b); "deneme $c $($b.Length) bayt"
if($Kur){ if(Get-Process Fallout4 -EA Ignore){'oyun acik, yazilmadi';return}
 $kok="$env:LOCALAPPDATA\AetherTranslatorTR"; $once=$T.ModLedger::HashFiles([string[]]@($yol)); $h=[Activator]::CreateInstance($T.ModInPlaceTarget); foreach($p in @{OutputFile=$c;TargetPath=$yol;IsPlugin=$true;OwnerPlugin=$yol}.GetEnumerator()){ $T.ModInPlaceTarget.GetProperty($p.Key).SetValue($h,$p.Value) }
 $a=[Array]::CreateInstance($T.ModInPlaceTarget,1); $a.SetValue($h,0); $r=$T.ModInPlaceWriter.GetMethod('Apply').Invoke($null,@($a,"$kok\ModBackups",$F4)); "yazilan $($r.Replaced) atlanan $($r.Skipped) yedek $($r.BackupDirectory)"; $r.Messages
 if($r.Replaced){ $d=[Activator]::CreateInstance($T.ModLedger,@("$kok\ModLedger\Fallout4.json")); $d.Load(); $d.Record($yol,$once,$T.ModLedger::HashFiles([string[]]@($yol)),$r.BackupDirectory); $d.Save(); "ayni mi: $((Get-FileHash $yol).Hash -eq (Get-FileHash $c).Hash) baglanti: $((Get-Item $yol).LinkType)" } }


