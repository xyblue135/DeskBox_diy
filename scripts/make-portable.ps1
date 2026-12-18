<#
.SYNOPSIS
    Builds a portable (green) DeskBox_diy package into dist\:
      - runs the official Native AOT retail publish (self-contained .NET + WindowsAppSDK runtime)
      - copies the publish folder to dist\DeskBox_diy-portable-<rid>\
      - drops an empty portable.flag marker beside DeskBox.exe (switches the app to portable mode:
        data lives in <exe dir>\Data, recovery snapshots in <exe dir>\Data-Recovery, and all
        machine-level integrations - auto-update, auto-start, shell sparse package, jump list,
        crash-recovery observer - stay off)
      - zips the folder to dist\DeskBox_diy-portable-<rid>.zip

.EXAMPLE
    pwsh -File scripts\make-portable.ps1
    pwsh -File scripts\make-portable.ps1 -Platform ARM64
    pwsh -File scripts\make-portable.ps1 -SkipPublish   # reuse .artifacts\aot-retail\<rid>\publish
#>
[CmdletBinding()]
param(
    [ValidateSet("x64", "ARM64")]
    [string]$Platform = "x64",

    [string]$DotNetPath = "",

    [string]$SignThumbprint = "",

    [switch]$SkipPublish,

    [string]$OutputDirectory = ""
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$repoRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
$runtimeIdentifier = if ($Platform -eq "ARM64") { "win-arm64" } else { "win-x64" }
$publishDir = Join-Path $repoRoot ".artifacts\aot-retail\$runtimeIdentifier\publish"
$outRoot = if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    Join-Path $repoRoot "dist"
} else {
    [System.IO.Path]::GetFullPath($OutputDirectory)
}
$folderName = "DeskBox_diy-portable-$runtimeIdentifier"
$portableDir = Join-Path $outRoot $folderName
$zipPath = Join-Path $outRoot "$folderName.zip"

if (-not $SkipPublish) {
    $publishScript = Join-Path $PSScriptRoot "publish-aot-retail.ps1"
    $publishParams = @{ Platform = $Platform }
    if (-not [string]::IsNullOrWhiteSpace($DotNetPath)) { $publishParams.DotNetPath = $DotNetPath }
    if (-not [string]::IsNullOrWhiteSpace($SignThumbprint)) { $publishParams.SignThumbprint = $SignThumbprint }
    & $publishScript @publishParams
    if (-not $?) {
        throw "publish-aot-retail.ps1 failed."
    }
}

if (-not (Test-Path -LiteralPath (Join-Path $publishDir "DeskBox.exe") -PathType Leaf)) {
    throw "AOT publish output not found: '$publishDir\DeskBox.exe'. Run without -SkipPublish first."
}

New-Item -ItemType Directory -Path $outRoot -Force | Out-Null
if (Test-Path -LiteralPath $portableDir) {
    Remove-Item -LiteralPath $portableDir -Recurse -Force
}
Copy-Item -LiteralPath $publishDir -Destination $portableDir -Recurse -Force

# Empty marker file: its presence alone switches DeskBox into portable mode.
$flagPath = Join-Path $portableDir "portable.flag"
[System.IO.File]::WriteAllText($flagPath, "", [System.Text.UTF8Encoding]::new($false))

# Installer-only bookkeeping file; not needed by the portable folder.
$installManifest = Join-Path $portableDir "DeskBox.InstallManifest.txt"
if (Test-Path -LiteralPath $installManifest) {
    Remove-Item -LiteralPath $installManifest -Force
}

if (Test-Path -LiteralPath $zipPath) {
    Remove-Item -LiteralPath $zipPath -Force
}
Compress-Archive -Path (Join-Path $portableDir "*") -DestinationPath $zipPath -CompressionLevel Optimal

$files = @(Get-ChildItem -LiteralPath $portableDir -File -Recurse)
$sizeBytes = ($files | Measure-Object -Property Length -Sum).Sum
if ($null -eq $sizeBytes) { $sizeBytes = 0 }

[pscustomobject]@{
    PortableDirectory = $portableDir
    PortableZip = $zipPath
    FlagFile = $flagPath
    FileCount = $files.Count
    SizeMiB = [Math]::Round($sizeBytes / 1MB, 1)
}
