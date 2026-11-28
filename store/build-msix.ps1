<#
.SYNOPSIS
  Builds the Microsoft Store package: artifacts/store/LightMarkdownWriter-<version>-x64.msix.
  Runs the tests, publishes self-contained (win-x64-store), stages the files with the logos and the filled-in
  manifest, indexes the logos (resources.pri) and packs with makeappx. Partner Center signs the upload; there's
  nothing to sign here. So the .msix itself is unsigned and won't install by double-click (App Installer says
  0x800B010A, "publisher certificate could not be verified"). That's expected: test with -Install instead.

.PARAMETER Install
  Also install the staged folder for testing (Add-AppxPackage -Register). Needs Developer Mode, needs no
  certificate. Uninstall with: Get-AppxPackage *LightMarkdownWriter* | Remove-AppxPackage

.PARAMETER SkipTests
  Don't run dotnet test first.

.NOTES
  Identity: store/identity.json holds the three values from Partner Center → Product management → Product
  identity ({ "IdentityName": ..., "Publisher": "CN=...", "PublisherDisplayName": ... }). Without it, a
  development identity is used: fine for -Install, but Partner Center rejects that package.

.EXAMPLE
  ./store/build-msix.ps1 -Install
#>
param([switch]$Install, [switch]$SkipTests)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'src/LightMarkdownWriter/LightMarkdownWriter.csproj'
$publishDir = Join-Path $root 'artifacts/store-publish'
$stageDir = Join-Path $root 'artifacts/msix-stage'
$outputDir = Join-Path $root 'artifacts/store'

# Windows SDK tools: the newest installed version that has makeappx.
$sdkBin = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\makeappx.exe" -ErrorAction SilentlyContinue |
    Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1 | ForEach-Object DirectoryName
if (-not $sdkBin) { throw 'Windows SDK not found (makeappx.exe). Install the Windows 10/11 SDK.' }
$makeappx = Join-Path $sdkBin 'makeappx.exe'
$makepri = Join-Path $sdkBin 'makepri.exe'

# Version: <Version> from the csproj plus ".0", because the Store reserves the 4th part.
$version = ([xml](Get-Content $project)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw "No <Version> in $project" }
$packageVersion = "$version.0"

$identityFile = Join-Path $PSScriptRoot 'identity.json'
if (Test-Path $identityFile) {
    $identity = Get-Content $identityFile -Raw | ConvertFrom-Json
} else {
    Write-Warning 'store/identity.json not found: using a development identity. Partner Center will reject this package.'
    $identity = [pscustomobject]@{
        IdentityName = 'LightMarkdownWriter.Dev'
        Publisher = 'CN=LightMarkdownWriter Dev'
        PublisherDisplayName = 'LightMarkdownWriter (development)'
    }
}
foreach ($field in 'IdentityName', 'Publisher', 'PublisherDisplayName') {
    if (-not $identity.$field) { throw "store/identity.json has no $field" }
}

# Windows derives the package family name from Name + a hash of Publisher: the first 8 bytes of SHA-256 over the
# UTF-16LE publisher, written as 13 Crockford base-32 characters. Matching the PFN Partner Center shows catches
# a mistyped Publisher before the upload does.
function Get-PackageFamilyName([string]$name, [string]$publisher) {
    $hash = [System.Security.Cryptography.SHA256]::HashData([System.Text.Encoding]::Unicode.GetBytes($publisher))
    $bits = -join ($hash[0..7] | ForEach-Object { [Convert]::ToString($_, 2).PadLeft(8, '0') }) + '0'
    $alphabet = '0123456789abcdefghjkmnpqrstvwxyz'
    $id = -join (0..12 | ForEach-Object { $alphabet[[Convert]::ToInt32($bits.Substring($_ * 5, 5), 2)] })
    "${name}_$id"
}
$familyName = Get-PackageFamilyName $identity.IdentityName $identity.Publisher
if ($identity.PackageFamilyName -and $identity.PackageFamilyName -ne $familyName) {
    throw "store/identity.json: Name and Publisher give $familyName, but Partner Center says $($identity.PackageFamilyName). Recheck Publisher."
}

if (-not $SkipTests) {
    Write-Host 'Running tests...'
    dotnet test (Join-Path $root 'LightMarkdownWriter.slnx') --nologo
    if ($LASTEXITCODE) { throw 'Tests failed' }
}

Write-Host "Publishing $version (self-contained, not single-file)..."
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
dotnet publish $project -p:PublishProfile=win-x64-store
if ($LASTEXITCODE) { throw 'dotnet publish failed' }

Write-Host 'Staging...'
if ($Install) {
    # A registered loose install runs from the stage folder: remove it first, or the files are in use.
    Get-AppxPackage -Name $identity.IdentityName | Remove-AppxPackage
}
if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
Copy-Item $publishDir $stageDir -Recurse
Copy-Item (Join-Path $root 'LICENSE') $stageDir
Copy-Item (Join-Path $PSScriptRoot 'Assets') (Join-Path $stageDir 'Assets') -Recurse
$escape = { param($s) [System.Security.SecurityElement]::Escape($s) }
(Get-Content (Join-Path $PSScriptRoot 'AppxManifest.xml') -Raw).
    Replace('$(IdentityName)', (& $escape $identity.IdentityName)).
    Replace('$(Publisher)', (& $escape $identity.Publisher)).
    Replace('$(PublisherDisplayName)', (& $escape $identity.PublisherDisplayName)).
    Replace('$(Version)', $packageVersion) |
    Set-Content (Join-Path $stageDir 'AppxManifest.xml') -Encoding utf8NoBOM

Write-Host 'Indexing logos (resources.pri)...'
# The scale-/targetsize- logo names only work through resources.pri; without it Windows can't find "Assets\StoreLogo.png".
$priConfig = Join-Path $root 'artifacts/priconfig.xml'
& $makepri createconfig /cf $priConfig /dq en-US /pv 10.0.0 /o | Out-Null
if ($LASTEXITCODE) { throw 'makepri createconfig failed' }
& $makepri new /pr $stageDir /cf $priConfig /mn (Join-Path $stageDir 'AppxManifest.xml') /of (Join-Path $stageDir 'resources.pri') /o | Out-Null
if ($LASTEXITCODE) { throw 'makepri new failed' }

Write-Host 'Packing...'
New-Item -ItemType Directory -Force $outputDir | Out-Null
$msix = Join-Path $outputDir "LightMarkdownWriter-$version-x64.msix"
& $makeappx pack /d $stageDir /p $msix /o | Out-Null
if ($LASTEXITCODE) { throw 'makeappx pack failed' }
"wrote $msix ($([Math]::Round((Get-Item $msix).Length / 1MB, 1)) MB, version $packageVersion)"
'This .msix is unsigned, for upload to Partner Center (which signs it). To try it on this PC, use -Install.'

if ($Install) {
    Write-Host 'Installing the staged folder for testing...'
    Add-AppxPackage -Register (Join-Path $stageDir 'AppxManifest.xml')
    'installed: find LightMarkdownWriter in Start. Remove with: Get-AppxPackage *LightMarkdownWriter* | Remove-AppxPackage'
}
