param(
    [string]$Target = (Join-Path $PSScriptRoot 'publish'),
    [string]$Subject = 'CN=SangMoL, O=Cloudmore Studio, C=CN'
)

$ErrorActionPreference = 'Stop'
$certificateDir = Join-Path $PSScriptRoot 'signing\证书'
New-Item -ItemType Directory -Force -Path $certificateDir | Out-Null

$cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
    Where-Object { $_.Subject -eq $Subject } |
    Select-Object -First 1

if (-not $cert) {
    Write-Host 'Creating SangMoL code-signing certificate...'
    $cert = New-SelfSignedCertificate `
        -Type CodeSigningCert `
        -Subject $Subject `
        -FriendlyName 'SangMoL Cloudmore Studio Code Signing' `
        -CertStoreLocation Cert:\CurrentUser\My `
        -KeyExportPolicy Exportable `
        -KeyUsage DigitalSignature `
        -KeyAlgorithm RSA `
        -KeyLength 3072 `
        -NotAfter (Get-Date).AddYears(10)
}

$cerPath = Join-Path $certificateDir 'SangMoL-CodeSigning.cer'
Export-Certificate -Cert $cert -FilePath $cerPath -Force | Out-Null
$publicCertificateDir = Join-Path $PSScriptRoot 'Assets\Certificate'
New-Item -ItemType Directory -Force -Path $publicCertificateDir | Out-Null
Copy-Item $cerPath (Join-Path $publicCertificateDir 'SangMoL-CodeSigning.cer') -Force

# Trust the signing certificate for the current user. certutil avoids the
# interactive confirmation dialog that Import-Certificate may show in a
# non-interactive session.
$rootHasCert = Get-ChildItem Cert:\CurrentUser\Root | Where-Object { $_.Thumbprint -eq $cert.Thumbprint }
if (-not $rootHasCert) {
    certutil -user -addstore -f Root $cerPath | Out-Null
}
$publisherHasCert = Get-ChildItem Cert:\CurrentUser\TrustedPublisher | Where-Object { $_.Thumbprint -eq $cert.Thumbprint }
if (-not $publisherHasCert) {
    certutil -user -addstore -f TrustedPublisher $cerPath | Out-Null
}

$files = Get-ChildItem -LiteralPath $Target -File |
    Where-Object { $_.Name -like 'CloudmoreEMH.*' -and $_.Extension -in '.exe', '.dll' }
if ($files.Count -eq 0) {
    throw "No CloudmoreEMH.exe / CloudmoreEMH.dll found in $Target"
}

foreach ($file in $files) {
    $signature = Set-AuthenticodeSignature -FilePath $file.FullName -Certificate $cert -HashAlgorithm SHA256
    Write-Host ("{0} -> {1}" -f $file.Name, $signature.Status)
    if ($signature.Status -ne 'Valid') {
        throw "Signing failed for $($file.FullName): $($signature.StatusMessage)"
    }
}

Write-Host "Publisher: $($cert.Subject)"
Write-Host "Thumbprint: $($cert.Thumbprint)"
