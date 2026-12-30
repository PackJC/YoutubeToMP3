<#
Makes the installer:  powershell -ExecutionPolicy Bypass -File installer\build.ps1
Needs the .NET SDK and NSIS (https://nsis.sourceforge.io).

To sign it, install a code-signing certificate in Windows and add its thumbprint:
  ... -File installer\build.ps1 -Certificate 0123ABCD...

When releasing on GitHub, tag it with the plain version (2.0.0, not v2.0.0) and attach the installer
as the first file. Version 1.0.0.1 can't find the update otherwise.
#>
param([string]$Certificate, [string]$Output)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if (-not $Output) { $Output = Join-Path $root 'bin\installer' }
New-Item -ItemType Directory -Force $Output | Out-Null

$nsis = @((Get-Command makensis -ErrorAction SilentlyContinue).Source, "${env:ProgramFiles(x86)}\NSIS\makensis.exe") +
    @(Get-ChildItem "$env:LOCALAPPDATA\electron-builder\Cache" -Recurse -Filter makensis.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.Directory.Name -ne 'Bin' } | ForEach-Object FullName) |
    Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $nsis) { throw 'NSIS is missing. Get it from https://nsis.sourceforge.io' }

$signer = $null
if ($Certificate) {
    $signer = Get-ChildItem Cert:\CurrentUser\My, Cert:\LocalMachine\My -CodeSigningCert | Where-Object Thumbprint -eq $Certificate | Select-Object -First 1
    if (-not $signer) { throw "There is no code-signing certificate with thumbprint $Certificate." }
}
function Add-Signature($file) {
    if (-not $signer) { return }
    $result = Set-AuthenticodeSignature $file -Certificate $signer -HashAlgorithm SHA256 -TimestampServer 'http://timestamp.digicert.com'
    if ($result.Status -ne 'Valid') { throw "Signing $file failed: $($result.StatusMessage)" }
}

$app = Join-Path $Output 'app'
dotnet publish (Join-Path $root 'YoutubeToMP3.csproj') -p:PublishProfile=FolderProfile "-p:PublishDir=$app\" -v q --nologo
if ($LASTEXITCODE) { throw 'The app did not build.' }
$exe = Join-Path $app 'YoutubeToMP3.exe'
Add-Signature $exe

$details = (Get-Item $exe).VersionInfo
$version = $details.ProductVersion
$setup = Join-Path $Output "YoutubeToMP3-Setup-$version.exe"
& $nsis /V2 /INPUTCHARSET UTF8 "/DVERSION=$version" "/DCOPYRIGHT=$($details.LegalCopyright)" "/DSOURCE=$exe" "/DOUTPUT=$setup" (Join-Path $PSScriptRoot 'YoutubeToMP3.nsi')
if ($LASTEXITCODE) { throw 'The installer did not build.' }
Add-Signature $setup

Write-Host "$setup ($([math]::Round((Get-Item $setup).Length / 1MB)) MB), $(if ($signer) { 'signed by ' + $signer.Subject } else { 'not signed' })"
