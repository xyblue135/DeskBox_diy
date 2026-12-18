<#
.SYNOPSIS
    Bumps the DeskBox_diy release version everywhere the release consistency
    check reads it, then runs that consistency check.

    Files updated:
      - src\Directory.Build.props           (Version / AssemblyVersion / FileVersion / InformationalVersion)
      - installer\DeskBox.iss               (MyAppVersion / MyAppVersionInfo)
      - installer\DeskBox.arm64.iss         (MyAppVersion / MyAppVersionInfo)
      - src\DeskBox\app.manifest            (assemblyIdentity version)
      - src\DeskBox\Package.appxmanifest    (Identity Version)

    After running this script, commit the changes, tag "v<Version>" and push
    the tag. The Signed Release workflow builds, signs and publishes the
    installer to GitHub Releases, where the in-app updater picks it up.

.EXAMPLE
    .\scripts\Bump-DeskBoxVersion.ps1 -Version 1.6.4
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$repoRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
$propsPath = Join-Path $repoRoot "src\Directory.Build.props"

$propsText = [System.IO.File]::ReadAllText($propsPath)
$versionMatch = [regex]::Match($propsText, '<Version>([^<]+)</Version>')
if (-not $versionMatch.Success) {
    throw "Could not read <Version> from '$propsPath'."
}
$oldVersion = $versionMatch.Groups[1].Value.Trim()
if ($oldVersion -eq $Version) {
    throw "Version is already $Version."
}
$oldInfo = "$oldVersion.0"
$newInfo = "$Version.0"

function Update-FileText {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string[]]$Replacements
    )

    $raw = [System.IO.File]::ReadAllBytes($Path)
    $hasBom = $raw.Length -ge 3 -and $raw[0] -eq 0xEF -and $raw[1] -eq 0xBB -and $raw[2] -eq 0xBF
    $text = [System.Text.Encoding]::UTF8.GetString($raw)
    if ($hasBom) {
        $text = $text.Substring(1)
    }

    $crlf = $text.Contains("`r`n")
    $normalized = $text.Replace("`r`n", "`n")
    if (($Replacements.Count % 2) -ne 0) {
        throw "Replacements must be old/new pairs."
    }
    for ($index = 0; $index -lt $Replacements.Count; $index += 2) {
        $old = [string]$Replacements[$index]
        $new = [string]$Replacements[$index + 1]
        $count = ([regex]::Matches($normalized, [regex]::Escape($old))).Count
        if ($count -ne 1) {
            throw "Expected exactly one occurrence of '$old' in '$Path', found $count."
        }
        $normalized = $normalized.Replace($old, $new)
    }
    if ($crlf) {
        $normalized = $normalized.Replace("`n", "`r`n")
    }

    $bytes = [System.Text.Encoding]::UTF8.GetBytes($normalized)
    if ($hasBom) {
        $bytes = [byte[]](0xEF, 0xBB, 0xBF) + $bytes
    }
    [System.IO.File]::WriteAllBytes($Path, $bytes)
    Write-Host "Updated $Path"
}

Update-FileText -Path $propsPath -Replacements @(
    "<Version>$oldVersion</Version>", "<Version>$Version</Version>",
    "<AssemblyVersion>$oldInfo</AssemblyVersion>", "<AssemblyVersion>$newInfo</AssemblyVersion>",
    "<FileVersion>$oldInfo</FileVersion>", "<FileVersion>$newInfo</FileVersion>",
    "<InformationalVersion>$oldVersion</InformationalVersion>", "<InformationalVersion>$Version</InformationalVersion>"
)

foreach ($issName in @("DeskBox.iss", "DeskBox.arm64.iss")) {
    $issPath = Join-Path $repoRoot "installer\$issName"
    Update-FileText -Path $issPath -Replacements @(
        "#define MyAppVersion `"$oldVersion`"", "#define MyAppVersion `"$Version`"",
        "#define MyAppVersionInfo `"$oldInfo`"", "#define MyAppVersionInfo `"$newInfo`""
    )
}

Update-FileText -Path (Join-Path $repoRoot "src\DeskBox\app.manifest") -Replacements @(
    "version=`"$oldInfo`" name=`"DeskBox`"", "version=`"$newInfo`" name=`"DeskBox`""
)

Update-FileText -Path (Join-Path $repoRoot "src\DeskBox\Package.appxmanifest") -Replacements @(
    "Version=`"$oldInfo`"", "Version=`"$newInfo`""
)

& (Join-Path $PSScriptRoot "Test-DeskBoxDirectReleaseConsistency.ps1") -ExpectedVersion $Version | Out-Host
Write-Host "Next: git add -A; git commit -m `"Release v$Version`"; git tag v$Version; git push origin main --tags"
