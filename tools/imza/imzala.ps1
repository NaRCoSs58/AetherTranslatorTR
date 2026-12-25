<#
    Yayın dosyasını dijital olarak imzalar. Sertifika yoksa hiçbir şey yapmadan başarıyla biter.

    Sertifika iki yoldan verilir:
      AETHER_SIGN_THUMBPRINT           Windows sertifika deposundaki sertifikanın parmak izi (USB anahtar, kart ya da Certum SimplySign)
      AETHER_SIGN_PFX_BASE64 + AETHER_SIGN_PFX_PASSWORD   Base64 yazılmış .pfx (GitHub gizli değişkenleri)

    Kendinden imzalı sertifika kabul edilmez: Windows ona güvenmez, kullanıcıya gerçek imza gibi gösterilmez.
#>
param([Parameter(Mandatory)][string]$File, [string]$TimestampServer = 'http://timestamp.digicert.com')
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $File)) { throw "Dosya bulunamadı: $File" }

$cert = $null
if ($env:AETHER_SIGN_THUMBPRINT) {
    $id = $env:AETHER_SIGN_THUMBPRINT -replace '[^0-9A-Fa-f]'
    $cert = Get-ChildItem Cert:\CurrentUser\My, Cert:\LocalMachine\My | Where-Object { $_.Thumbprint -eq $id } | Select-Object -First 1
    if (-not $cert) { throw 'Parmak izi verilen sertifika bu bilgisayarda yok (kart ya da SimplySign bağlı mı?).' }
}
elseif ($env:AETHER_SIGN_PFX_BASE64) {
    $cert = [Security.Cryptography.X509Certificates.X509Certificate2]::new(
        [Convert]::FromBase64String($env:AETHER_SIGN_PFX_BASE64), $env:AETHER_SIGN_PFX_PASSWORD)
}
else { Write-Host 'Sertifika tanımlı değil: dosya imzasız bırakıldı.'; exit 0 }

if ($cert.Subject -eq $cert.Issuer) { throw 'Kendinden imzalı sertifika kullanılmaz.' }
if ($cert.NotAfter -lt (Get-Date)) { throw 'Sertifikanın süresi dolmuş.' }

$null = Set-AuthenticodeSignature -LiteralPath $File -Certificate $cert -HashAlgorithm SHA256 -IncludeChain NotRoot -TimestampServer $TimestampServer
$result = Get-AuthenticodeSignature -LiteralPath $File
if ($result.Status -ne 'Valid') { throw "İmza doğrulanmadı: $($result.Status) - $($result.StatusMessage)" }
if (-not $result.TimeStamperCertificate) { throw 'Zaman damgası eklenemedi; sertifika bitince imza geçersiz olurdu.' }
Write-Host "İmzalandı: $($cert.GetNameInfo('SimpleName', $false))"
