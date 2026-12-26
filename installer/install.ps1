# Installs Render Notes for the current user.
#
# Windows only installs an app whose signature it trusts. This package is signed with a certificate made for this single build,
# whose private key was destroyed with the machine that built it. So this script, in order:
#   1. checks that the package really is signed by the certificate next to it, and that the certificate can only sign programs;
#   2. asks once for administrator rights, only to trust that certificate;
#   3. installs the app, as you, without those rights;
#   4. removes the certificate again. Nothing stays trusted on your PC.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

function Stop-Here($why) { Write-Host "`n$why`n" -ForegroundColor Red; exit 1 }

$cer = Join-Path $PSScriptRoot 'RenderNotes.cer'
$msix = Join-Path $PSScriptRoot 'RenderNotes.msix'
if (-not (Test-Path -LiteralPath $cer) -or -not (Test-Path -LiteralPath $msix)) { Stop-Here 'Some files are missing. Extract the whole zip first (right-click it, "Extract All"), then try again.' }
if (-not [Environment]::Is64BitOperatingSystem -or [Environment]::OSVersion.Version.Build -lt 19041) { Stop-Here 'Render Notes needs 64-bit Windows 10 version 2004 or later, or Windows 11.' }

$c = New-Object Security.Cryptography.X509Certificates.X509Certificate2 $cer
$signer = (Get-AuthenticodeSignature -LiteralPath $msix).SignerCertificate
if (-not $signer -or $signer.Thumbprint -ne $c.Thumbprint) { Stop-Here 'This package is not signed by the certificate that came with it. Do not install it: download it again from the official page.' }
$usage = @($c.Extensions | Where-Object { $_ -is [Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension] } | ForEach-Object { $_.EnhancedKeyUsages } | ForEach-Object { $_.Value })
$authority = @($c.Extensions | Where-Object { $_ -is [Security.Cryptography.X509Certificates.X509BasicConstraintsExtension] -and $_.CertificateAuthority })
if (($usage -join ',') -ne '1.3.6.1.5.5.7.3.3' -or $authority.Count) { Stop-Here 'This certificate can do more than sign programs. Do not install this package.' }

$store = "Cert:\LocalMachine\TrustedPeople\$($c.Thumbprint)"
$known = Test-Path $store
if (-not $known) {
    Write-Host 'Windows will ask for your permission once: it is to trust this package while it installs.'
    # The helper trusts the certificate, waits for this window to be done, then removes it, whatever happened here.
    $helper = @"
`$s = New-Object Security.Cryptography.X509Certificates.X509Store 'TrustedPeople', 'LocalMachine'
`$c = New-Object Security.Cryptography.X509Certificates.X509Certificate2 (,[Convert]::FromBase64String('$([Convert]::ToBase64String($c.RawData))'))
`$s.Open('ReadWrite')
try { `$s.Add(`$c); Wait-Process -Id $PID -Timeout 600 -ErrorAction SilentlyContinue } finally { `$s.Remove(`$c); `$s.Close() }
"@
    try { $h = Start-Process powershell.exe -Verb RunAs -WindowStyle Hidden -PassThru -ArgumentList '-NoLogo', '-NoProfile', '-EncodedCommand', ([Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($helper))) }
    catch { Stop-Here 'Nothing was installed: the permission was not given.' }
    for ($i = 0; -not (Test-Path $store); $i++) { if ($i -ge 120 -or $h.HasExited) { Stop-Here 'Nothing was installed: Windows did not accept the certificate.' }; Start-Sleep -Milliseconds 250 }
}

Write-Host 'Installing Render Notes...'
try { Add-AppxPackage -Path $msix -ForceTargetApplicationShutdown }
catch {
    if ("$_" -match '0x80073CFB') { Write-Host 'This version is already installed.'; Start-Process 'shell:AppsFolder\AnnoterMesRendus_2k7jybgfa0bxg!App'; exit 0 }
    # Two Microsoft components the app relies on. Almost every PC already has them.
    Get-ChildItem -LiteralPath $PSScriptRoot -Filter *.appx | ForEach-Object { try { Add-AppxPackage -Path $_.FullName } catch { } }
    try { Add-AppxPackage -Path $msix -ForceTargetApplicationShutdown } catch { Stop-Here "Windows refused the installation:`n$($_.Exception.Message)" }
}
$app = Get-AppxPackage AnnoterMesRendus
if (-not $app) { Stop-Here 'Windows did not report an error, but the app is not there. Please open an issue.' }
Write-Host 'Done. Render Notes is in your Start menu.' -ForegroundColor Green
Start-Process "shell:AppsFolder\$($app.PackageFamilyName)!App"
