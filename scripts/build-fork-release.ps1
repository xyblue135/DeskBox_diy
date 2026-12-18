<#
.SYNOPSIS
    Builds the fork release artifacts for DeskBox_diy (x64 by default). When a
    signing certificate is supplied the build is signed; without a certificate
    release.yml runs in unsigned mode (-AllowUnsigned):
      - runs the Full Native AOT retail publish (scripts\publish-aot-retail.ps1)
        and Authenticode-signs every first-party payload with the supplied
        certificate thumbprint;
      - compiles the Inno Setup Direct installer
        (DeskBox_Setup_<version>_<arch>.exe); when signing, the outer setup and
        the uninstaller are signed through Sign-DeskBoxFiles.ps1;
      - verifies the installer signature and writes the matching .sha256
        sidecar plus release-summary.json.

    The GitHub Actions workflow (.github/workflows/release.yml) calls this
    script after importing the PFX from repository secrets into
    Cert:\CurrentUser\My. Artifacts land under .artifacts\fork-release\<rid>\.

.EXAMPLE
    # CI (certificate already imported into Cert:\CurrentUser\My):
    .\scripts\build-fork-release.ps1 -Platform x64 -SignThumbprint $env:SIGNING_THUMBPRINT

.EXAMPLE
    # Unsigned release mode (no code-signing certificate configured in CI):
    .\scripts\build-fork-release.ps1 -Platform x64 -AllowUnsigned

.EXAMPLE
    # Local smoke test:
    .\scripts\build-fork-release.ps1 -Platform x64 -AllowUnsigned
#>
[CmdletBinding()]
param(
    [ValidateSet("x64", "ARM64")]
    [string]$Platform = "x64",

    [string]$DotNetPath = "",

    # Thumbprint of a code-signing certificate already in Cert:\CurrentUser\My.
    # Required unless -AllowUnsigned is explicitly passed (unsigned release mode).
    [string]$SignThumbprint = "",

    [string[]]$TimestampUrls = @(
        "http://timestamp.sectigo.com",
        "http://timestamp.acs.microsoft.com",
        "http://time.certum.pl",
        "http://timestamp.digicert.com"
    ),

    [switch]$AllowUnsigned,

    [string]$OutputDirectory = ""
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

if ($PSVersionTable.PSEdition -eq "Desktop") {
    Import-Module (Join-Path $PSHOME "Modules\Microsoft.PowerShell.Security\Microsoft.PowerShell.Security.psd1") -ErrorAction SilentlyContinue
    Import-Module (Join-Path $PSHOME "Modules\Microsoft.PowerShell.Utility\Microsoft.PowerShell.Utility.psd1") -ErrorAction SilentlyContinue
}

$repoRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
$platformSegment = if ($Platform -eq "ARM64") { "arm64" } else { "x64" }
$runtimeIdentifier = if ($Platform -eq "ARM64") { "win-arm64" } else { "win-x64" }
$signingEnabled = -not [string]::IsNullOrWhiteSpace($SignThumbprint)
if (-not $signingEnabled -and -not $AllowUnsigned) {
    throw "A code-signing certificate thumbprint is required (-SignThumbprint). Pass -AllowUnsigned to build the unsigned fork release."
}
if ($signingEnabled) {
    $SignThumbprint = ($SignThumbprint -replace '\s+', '').ToUpperInvariant()
}

$outRoot = if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    Join-Path $repoRoot ".artifacts\fork-release\$runtimeIdentifier"
}
else {
    [System.IO.Path]::GetFullPath($OutputDirectory)
}
$installerOutDir = Join-Path $outRoot "direct-installer"
$innoLogPath = Join-Path $outRoot "inno-compile.log"
$summaryPath = Join-Path $outRoot "release-summary.json"

function Get-InnoCompilerPath {
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($null -ne $command) {
        return $command.Source
    }

    $candidates = @(
        (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"),
        (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe"),
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe")
    ) | Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) {
            return [System.IO.Path]::GetFullPath($candidate)
        }
    }

    throw "ISCC.exe was not found. Install Inno Setup 6.4.0 or newer."
}

# The installer, the AOT binaries and the release tag must all agree on the
# version, otherwise the updater would offer a version it can never reach.
& (Join-Path $PSScriptRoot "Test-DeskBoxDirectReleaseConsistency.ps1") | Out-Null

$propsPath = Join-Path $repoRoot "src\Directory.Build.props"
[xml]$propsXml = Get-Content -LiteralPath $propsPath -Raw
$versionNode = $propsXml.SelectSingleNode("/Project/PropertyGroup/Version")
if ($null -eq $versionNode -or [string]::IsNullOrWhiteSpace($versionNode.InnerText)) {
    throw "Could not resolve <Version> from '$propsPath'."
}
$version = $versionNode.InnerText.Trim()

$installerScript = if ($Platform -eq "ARM64") {
    Join-Path $repoRoot "installer\DeskBox.arm64.iss"
}
else {
    Join-Path $repoRoot "installer\DeskBox.iss"
}
$installerScriptText = Get-Content -LiteralPath $installerScript -Raw
$baseNameMatch = [regex]::Match($installerScriptText, '(?m)^\s*#define\s+MyAppOutputBaseName\s+"([^"]+)"\s*$')
if (-not $baseNameMatch.Success) {
    throw "The installer script does not expose MyAppOutputBaseName."
}
$installerBaseName = "{0}_{1}_{2}" -f $baseNameMatch.Groups[1].Value, $version, $platformSegment

if ($signingEnabled) {
    $certMatches = @(Get-ChildItem -Path "Cert:\CurrentUser\My" -ErrorAction SilentlyContinue |
        Where-Object { $_.Thumbprint -and $_.Thumbprint.ToUpperInvariant() -eq $SignThumbprint })
    if ($certMatches.Count -eq 0) {
        throw "Code-signing certificate '$SignThumbprint' was not found in Cert:\CurrentUser\My."
    }
    $signingCertificate = $certMatches[0]
    if ([string]::IsNullOrWhiteSpace($env:DESKBOX_SPARSE_PUBLISHER)) {
        # The Sparse MSIX Identity Publisher must equal the certificate subject
        # (AppxSip fails with 0x8007000B when they differ).
        $env:DESKBOX_SPARSE_PUBLISHER = $signingCertificate.Subject
    }
    Write-Host "Signing with: $($signingCertificate.Subject) ($SignThumbprint)" -ForegroundColor Cyan
}

# 1. Full Native AOT retail publish (+ first-party Authenticode signing inside).
$publishArgs = @{ Platform = $Platform }
if (-not [string]::IsNullOrWhiteSpace($DotNetPath)) {
    $publishArgs.DotNetPath = [System.IO.Path]::GetFullPath($DotNetPath)
}
if ($signingEnabled) {
    $publishArgs.SignThumbprint = $SignThumbprint
    $publishArgs.TimestampUrls = $TimestampUrls
}
& (Join-Path $PSScriptRoot "publish-aot-retail.ps1") @publishArgs | Out-Host

$publishDir = Join-Path $repoRoot ".artifacts\aot-retail\$runtimeIdentifier\publish"
if (-not (Test-Path -LiteralPath (Join-Path $publishDir "DeskBox.exe") -PathType Leaf)) {
    throw "The Native AOT retail publish did not produce '$publishDir\DeskBox.exe'."
}

# 2. Inno Setup Direct installer (outer setup + uninstaller signed when enabled).
if (Test-Path -LiteralPath $installerOutDir) {
    Remove-Item -LiteralPath $installerOutDir -Recurse -Force
}
New-Item -ItemType Directory -Path $installerOutDir -Force | Out-Null

$iscc = Get-InnoCompilerPath
$innoArguments = @(
    "/Qp",
    "/DDeskBoxNativeAot=1",
    "/DDeskBoxBundledRuntime=1",
    "/DMyAppReleaseDir=$publishDir",
    "/F$installerBaseName",
    "/O$installerOutDir"
)
if ($signingEnabled) {
    & (Join-Path $PSScriptRoot "Get-DeskBoxSignableFiles.ps1") -PublishDirectory $publishDir -VerifySigned | Out-Null

    $powershellHost = (Get-Process -Id $PID).Path
    $signHelperPath = Join-Path $PSScriptRoot "Sign-DeskBoxFiles.ps1"
    $timestampArg = if ($TimestampUrls -and $TimestampUrls.Count -gt 0) {
        " -TimestampUrls `$q" + ($TimestampUrls -join ",") + "`$q"
    }
    else {
        ""
    }
    # Inno's $q macro keeps paths containing spaces intact when ISCC parses /Sdeskboxsign.
    $innoSignCmd = "`$q$powershellHost`$q -NoProfile -ExecutionPolicy Bypass -File `$q$signHelperPath`$q -Thumbprint $SignThumbprint$timestampArg -FilePath `$q`$f`$q"
    $innoArguments += @(
        "/DDeskBoxUseSignTool=1",
        "/Sdeskboxsign=$innoSignCmd"
    )
}
else {
    $innoArguments += "/DDeskBoxAllowUnsignedOutput=1"
}
$innoArguments += $installerScript

Write-Host "Compiling the Direct installer with '$iscc'..." -ForegroundColor Cyan
& $iscc @innoArguments 2>&1 | Tee-Object -FilePath $innoLogPath | Out-Host
if ($LASTEXITCODE -ne 0) {
    throw "ISCC failed for $Platform (exit $LASTEXITCODE). See '$innoLogPath'."
}

$installerPath = Join-Path $installerOutDir "$installerBaseName.exe"
if (-not (Test-Path -LiteralPath $installerPath -PathType Leaf)) {
    throw "The installer was not produced with the expected name '$installerBaseName.exe'."
}

# 3. Signature verification + digest sidecar.
$signerSubject = ""
if ($signingEnabled) {
    $installerSig = Get-AuthenticodeSignature -LiteralPath $installerPath
    if ($installerSig.Status -ne [System.Management.Automation.SignatureStatus]::Valid -or
        $null -eq $installerSig.TimeStamperCertificate -or
        $null -eq $installerSig.SignerCertificate -or
        $installerSig.SignerCertificate.Thumbprint.ToUpperInvariant() -ne $SignThumbprint) {
        throw "Installer signature verification failed: status=$($installerSig.Status), signer='$($installerSig.SignerCertificate.Subject)', timestamped=$($null -ne $installerSig.TimeStamperCertificate)."
    }
    $signerSubject = $installerSig.SignerCertificate.Subject
}

$installerSha256 = (Get-FileHash -LiteralPath $installerPath -Algorithm SHA256).Hash
$sidecarPath = "$installerPath.sha256"
[System.IO.File]::WriteAllText($sidecarPath, $installerSha256)

$summary = [ordered]@{
    schemaVersion = 1
    version = $version
    tag = "v$version"
    platform = $Platform
    runtimeIdentifier = $runtimeIdentifier
    signed = $signingEnabled
    signerSubject = $signerSubject
    installerPath = $installerPath
    installerName = (Split-Path -Leaf $installerPath)
    sidecarPath = $sidecarPath
    sha256 = $installerSha256
    bytes = (Get-Item -LiteralPath $installerPath).Length
}
$summaryJson = $summary | ConvertTo-Json -Depth 4
[System.IO.File]::WriteAllText($summaryPath, $summaryJson, [System.Text.UTF8Encoding]::new($false))

Write-Host "Release installer: $installerPath"
Write-Host "SHA-256: $installerSha256"
Write-Host "Summary: $summaryPath"
