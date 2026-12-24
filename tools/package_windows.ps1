<#
.SYNOPSIS
  Build 84Key for Windows and package it as an installer (Velopack).

.DESCRIPTION
  Builds the native host with CMake, runs its tests, publishes the WPF app
  self-contained, and packs the result. Output, in out\releases\<rid>\:

    84Key-<rid>-Setup.exe        the installer people download
    84Key-<rid>-Portable.zip     runs from a folder, does not update itself
    84Key-<version>-<rid>-full.nupkg + releases.<rid>.json
                                 the update feed the installed app reads

  The packages are NOT code-signed. Windows SmartScreen will warn on first
  run; see docs/WINDOWS.md.

.EXAMPLE
  pwsh tools/package_windows.ps1 -Arch x64 -Version 0.1.0-beta.1
#>
param(
    [Parameter(Mandatory)][ValidateSet('x64', 'ARM64')][string]$Arch,
    [Parameter(Mandatory)][string]$Version,
    # A folder holding the previous release's packages, to build delta updates
    # against. Optional: without it only the full package is produced.
    [string]$PreviousReleases = '',
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$rid = if ($Arch -eq 'ARM64') { 'win-arm64' } else { 'win-x64' }
$build = Join-Path $root "build\windows-$Arch"
$publish = Join-Path $root "out\84Key-$rid"
$releases = Join-Path $root "out\releases\$rid"

function Invoke-Checked([string]$what, [scriptblock]$command) {
    Write-Host "==> $what"
    & $command
    if ($LASTEXITCODE -ne 0) { throw "$what failed with exit code $LASTEXITCODE" }
}

Invoke-Checked 'Configure native host' { cmake -S "$root\platform\windows" -B $build -A $Arch -DKEY84_REQUIRE_MSVC=ON }
Invoke-Checked 'Build native host' { cmake --build $build --config Release }
if (-not $SkipTests) {
    # hook_test reports "skipped" without an interactive desktop; that is not a failure.
    Invoke-Checked 'Native tests' { ctest --test-dir $build -C Release --output-on-failure }
}

$dll = Join-Path $build 'Release\Key84Native.dll'
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
Invoke-Checked 'Publish app' {
    dotnet publish "$root\platform\windows\app" -c Release -r $rid -o $publish `
        "-p:Version=$Version" "-p:Key84NativeDll=$dll"
}

# vpk must be the same version as the Velopack library the app references.
$csproj = Get-Content "$root\platform\windows\app\Key84.Windows.csproj" -Raw
if ($csproj -notmatch 'Include="Velopack" Version="([^"]+)"') { throw 'Velopack version not found in the app project' }
$velopack = $Matches[1]
Invoke-Checked "Install vpk $velopack" { dotnet tool update -g vpk --version $velopack }

New-Item -ItemType Directory -Force $releases | Out-Null
if ($PreviousReleases -and (Test-Path $PreviousReleases)) {
    Copy-Item (Join-Path $PreviousReleases '*') $releases -Force
}

Invoke-Checked 'Pack installer' {
    vpk pack --packId 84Key --packVersion $Version --packDir $publish --mainExe Key84.exe `
        --packTitle 84Key --packAuthors nghialuong `
        --icon "$root\platform\windows\app\Assets\app.ico" `
        --channel $rid --runtime $rid --outputDir $releases
}

Write-Host "`nPackaged 84Key $Version ($rid):"
Get-ChildItem $releases | ForEach-Object { '  {0,-48} {1,8:N1} MB' -f $_.Name, ($_.Length / 1MB) }
