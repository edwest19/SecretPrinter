# -----------------------------------------------------------------------------
# New-Msix.ps1
#
# Written by Claude (Anthropic model, Claude Opus 5.5) at the direction of
# Edwin West, 2026-12-16, for the SecretPrinter project. Reviewed by a human
# before merge.
#
# Purpose:
#   Makes the unsigned MSIX package of the service for the packaged-service
#   trial (README REQ-DIST-012 to REQ-DIST-014):
#     1. publish-release.ps1 makes the release folder (the service and the
#        probe, self-contained, win-x64) in <OutputDirectory>\layout, or,
#        with -ReleaseFolder, an existing release folder is copied there.
#     2. packaging\msix\Package.appxmanifest is copied there as
#        AppxManifest.xml, with three plain logo images the manifest names,
#        drawn here so that no image file is kept in the repository.
#     3. makeappx.exe from the Windows SDK packs that folder into
#        <OutputDirectory>\SecretPrinter-<version>-win-x64.msix.
#
# Usage, from the repository root:
#   .\scripts\New-Msix.ps1 -OutputDirectory <folder>
#
# What it leaves:
#   The layout folder as well as the package. With Windows developer mode on,
#   the layout folder can be registered without a signature:
#     Add-AppxPackage -Register <folder>\layout\AppxManifest.xml
#   which is how the trial installs it (Edwin West's choice, 2026-12-16).
#
# What it does not do:
#   It does not sign anything. The package it makes is unsigned, Windows
#   refuses to install it as a file, and it is not a release. Signing belongs
#   to the release workflow alone.
#
# The output folder must be outside the repository and new or empty, for the
# reasons publish-release.ps1 gives; that script checks the layout folder.
# -----------------------------------------------------------------------------
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $OutputDirectory,

    # A release folder that already exists, such as the one the release
    # workflow has just signed. When it is given, its files are copied into the
    # layout and publish-release.ps1 is not run. Added 2026-12-16 for Task 12.
    [string] $ReleaseFolder
)

$ErrorActionPreference = 'Stop'

$output     = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).ProviderPath
$layout     = Join-Path $output 'layout'

if ((Test-Path -LiteralPath $output) -and @(Get-ChildItem -LiteralPath $output -Force).Count -gt 0) {
    throw "The output folder '$output' is not empty. Use a new or empty folder; nothing was changed."
}

# The version, from the one place it is set. MSIX takes four numbers, so a
# pre-release suffix is dropped and ".0" added; the manifest must already say
# the same, which ManifestRulesTests checks and this script checks again.
[xml] $props = Get-Content -LiteralPath (Join-Path $repository 'Directory.Build.props') -Raw
$version = @($props.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ })[0]
if (-not $version) { throw "Directory.Build.props sets no Version." }
$packageVersion = ($version -split '-')[0] + '.0'

[xml] $manifest = Get-Content -LiteralPath (Join-Path $repository 'packaging\msix\Package.appxmanifest') -Raw
if ($manifest.Package.Identity.Version -ne $packageVersion) {
    throw "packaging\msix\Package.appxmanifest has version '$($manifest.Package.Identity.Version)', " +
          "but Directory.Build.props's '$version' makes '$packageVersion'. Change the manifest to match."
}

# 1. The release folder: made here, or copied from the one given.
if ($ReleaseFolder) {
    $source = (Resolve-Path -LiteralPath $ReleaseFolder).ProviderPath
    New-Item -ItemType Directory -Path $layout -Force | Out-Null
    Copy-Item -Path (Join-Path $source '*') -Destination $layout -Recurse
    if (Test-Path -LiteralPath (Join-Path $layout 'AppxManifest.xml')) {
        throw "'$source' already holds an AppxManifest.xml. A release folder never does; nothing was packed."
    }
}
else {
    & (Join-Path $repository 'publish-release.ps1') -OutputDirectory $layout
}
if (-not (Test-Path -LiteralPath (Join-Path $layout 'SecretPrinter.Service.exe'))) {
    throw "The release folder in '$layout' holds no SecretPrinter.Service.exe."
}

# 2. The manifest and the three images it names.
Copy-Item -LiteralPath (Join-Path $repository 'packaging\msix\Package.appxmanifest') `
          -Destination (Join-Path $layout 'AppxManifest.xml')

Add-Type -AssemblyName System.Drawing
$assets = Join-Path $layout 'Assets'
New-Item -ItemType Directory -Path $assets -Force | Out-Null
foreach ($image in @(@{ Name = 'StoreLogo.png'; Size = 50 },
                     @{ Name = 'Square150x150Logo.png'; Size = 150 },
                     @{ Name = 'Square44x44Logo.png'; Size = 44 })) {
    $bitmap = New-Object System.Drawing.Bitmap($image.Size, $image.Size)
    try {
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        try { $graphics.Clear([System.Drawing.Color]::FromArgb(255, 32, 96, 160)) } finally { $graphics.Dispose() }
        $bitmap.Save((Join-Path $assets $image.Name), [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally { $bitmap.Dispose() }
}

# 3. Pack, with the newest makeappx.exe the Windows SDK installed.
$makeappx = Get-ChildItem -Path "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\makeappx.exe" -ErrorAction SilentlyContinue |
            Sort-Object { [version] $_.Directory.Parent.Name } -Descending |
            Select-Object -First 1
if (-not $makeappx) {
    throw "makeappx.exe was not found under the Windows SDK. Install the Windows SDK; it is not a NuGet package."
}

$package = Join-Path $output "SecretPrinter-$version-win-x64.msix"
& $makeappx.FullName pack /d $layout /p $package /o
if ($LASTEXITCODE -ne 0) { throw "makeappx pack failed with exit code $LASTEXITCODE." }

Write-Host ""
Write-Host "makeappx  : $($makeappx.FullName)"
Write-Host "Layout    : $layout"
Write-Host "Package   : $package (not signed by this script)"
Write-Host "SHA-256   : $((Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash)"
