# -----------------------------------------------------------------------------
# Test-Msix.ps1
#
# Written by Claude (Anthropic model, Claude Opus 5.5) at the direction of
# Edwin West, 2026-12-16, for the SecretPrinter project. Reviewed by a human
# before merge.
#
# Purpose:
#   Checks a packed MSIX, as built, against README REQ-DIST-012 and
#   REQ-DIST-013. ManifestRulesTests checks the manifest in the repository;
#   this checks the copy inside the package, and what else the package holds.
#   CI runs it on every pull request (REQ-DIST-014).
#
# Usage, from the repository root:
#   .\scripts\Test-Msix.ps1 -Path <package.msix>
#
# It fails, with every problem it found, unless:
#   - the package holds AppxManifest.xml and SecretPrinter.Service.exe, and the
#     .exe is a 64-bit x64 program;
#   - the manifest's architecture is x64, its publisher is Edwin West's, and
#     its version is Directory.Build.props's version with ".0" added;
#   - it declares exactly the capabilities runFullTrust and packagedServices;
#   - it declares exactly one windows.service extension, starting
#     SecretPrinter.Service.exe as localService, automatically, with the
#     arguments REQ-DIST-012 gives.
# -----------------------------------------------------------------------------
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $Path
)

$ErrorActionPreference = 'Stop'

$expectedPublisher = 'CN=Edwin West, O=Edwin West, L=Huntington, S=ny, C=US'
$expectedArguments = '--config C:\ProgramData\SecretPrinter\secretprinter.json --log-file C:\ProgramData\SecretPrinter\secretprinter.log --service'
$repository        = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).ProviderPath

[xml] $props = Get-Content -LiteralPath (Join-Path $repository 'Directory.Build.props') -Raw
$version = @($props.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ })[0]
$expectedVersion = ($version -split '-')[0] + '.0'

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$problems = New-Object System.Collections.Generic.List[string]
$archive = [System.IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Path).ProviderPath)
try {
    $manifestEntry = $archive.GetEntry('AppxManifest.xml')
    $exeEntry      = $archive.GetEntry('SecretPrinter.Service.exe')
    if (-not $manifestEntry) { throw "The package holds no AppxManifest.xml." }

    $reader = New-Object System.IO.StreamReader($manifestEntry.Open())
    try { [xml] $manifest = $reader.ReadToEnd() } finally { $reader.Dispose() }

    if (-not $exeEntry) {
        $problems.Add('The package holds no SecretPrinter.Service.exe.')
    }
    else {
        # The PE header: the offset at 0x3C, then "PE\0\0", then the machine.
        $stream = $exeEntry.Open()
        try {
            $buffer = New-Object byte[] 4096
            $read = 0
            while ($read -lt $buffer.Length) {
                $n = $stream.Read($buffer, $read, $buffer.Length - $read)
                if ($n -le 0) { break }
                $read += $n
            }
        }
        finally { $stream.Dispose() }
        $peOffset = [BitConverter]::ToInt32($buffer, 0x3C)
        $machine  = [BitConverter]::ToUInt16($buffer, $peOffset + 4)
        if ($machine -ne 0x8664) {
            $problems.Add(('SecretPrinter.Service.exe has machine type 0x{0:X4}, not x64 (0x8664).' -f $machine))
        }
    }
}
finally { $archive.Dispose() }

$ns = New-Object System.Xml.XmlNamespaceManager($manifest.NameTable)
$ns.AddNamespace('m', 'http://schemas.microsoft.com/appx/manifest/foundation/windows10')
$ns.AddNamespace('rescap', 'http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities')
$ns.AddNamespace('desktop6', 'http://schemas.microsoft.com/appx/manifest/desktop/windows10/6')

$identity = $manifest.SelectSingleNode('/m:Package/m:Identity', $ns)
if ($identity.ProcessorArchitecture -ne 'x64') { $problems.Add("Architecture is '$($identity.ProcessorArchitecture)', not x64.") }
if ($identity.Publisher -ne $expectedPublisher) { $problems.Add("Publisher is '$($identity.Publisher)', not '$expectedPublisher'.") }
if ($identity.Version -ne $expectedVersion)     { $problems.Add("Version is '$($identity.Version)', not '$expectedVersion'.") }

$capabilities = @($manifest.SelectNodes('/m:Package/m:Capabilities/*', $ns) | ForEach-Object { "$($_.LocalName):$($_.Name)" } | Sort-Object)
$expectedCapabilities = @('Capability:packagedServices', 'Capability:runFullTrust')
if (($capabilities -join ',') -ne ($expectedCapabilities -join ',')) {
    $problems.Add("Capabilities are '$($capabilities -join ', ')', not exactly runFullTrust and packagedServices.")
}
foreach ($capability in $manifest.SelectNodes('/m:Package/m:Capabilities/*', $ns)) {
    if ($capability.NamespaceURI -ne $ns.LookupNamespace('rescap')) {
        $problems.Add("Capability '$($capability.Name)' is not declared as a restricted (rescap) capability.")
    }
}

$extensions = @($manifest.SelectNodes("//desktop6:Extension[@Category='windows.service']", $ns))
if ($extensions.Count -ne 1) {
    $problems.Add("There are $($extensions.Count) windows.service extensions, not exactly one.")
}
else {
    $extension = $extensions[0]
    if ($extension.ParentNode.ParentNode.LocalName -ne 'Application') { $problems.Add('The windows.service extension is not under an Application.') }
    if ($extension.Executable -ne 'SecretPrinter.Service.exe') { $problems.Add("The service extension starts '$($extension.Executable)'.") }
    $services = @($extension.SelectNodes('desktop6:Service', $ns))
    if ($services.Count -ne 1) { $problems.Add("The service extension has $($services.Count) Service elements, not one.") }
    else {
        $service = $services[0]
        if ($service.Name -ne 'SecretPrinter')        { $problems.Add("Service name is '$($service.Name)'.") }
        if ($service.StartAccount -ne 'localService') { $problems.Add("StartAccount is '$($service.StartAccount)', not localService.") }
        if ($service.StartupType -ne 'auto')          { $problems.Add("StartupType is '$($service.StartupType)', not auto.") }
        if ($service.Arguments -ne $expectedArguments) { $problems.Add("Arguments are '$($service.Arguments)', not '$expectedArguments'.") }
    }
}

# REQ-DIST-015, added 2026-12-16: exactly one package extension, the firewall
# rules for the service, inbound UDP 5353 and TCP 631 on private networks.
$ns.AddNamespace('desktop2', 'http://schemas.microsoft.com/appx/manifest/desktop/windows10/2')
$packageExtensions = @($manifest.SelectNodes('/m:Package/m:Extensions/*', $ns))
$firewall = @($manifest.SelectNodes("/m:Package/m:Extensions/desktop2:Extension[@Category='windows.firewallRules']/desktop2:FirewallRules", $ns))
if ($packageExtensions.Count -ne 1 -or $firewall.Count -ne 1) {
    $problems.Add("There are $($packageExtensions.Count) package extensions and $($firewall.Count) FirewallRules, not one of each.")
}
else {
    if ($firewall[0].Executable -ne 'SecretPrinter.Service.exe') { $problems.Add("The firewall rules are for '$($firewall[0].Executable)'.") }
    $rules = @($firewall[0].ChildNodes | Where-Object { $_.NodeType -eq 'Element' } | ForEach-Object {
        "$($_.LocalName) $($_.Direction) $($_.IPProtocol) $($_.Profile) $($_.LocalPortMin) $($_.LocalPortMax) $($_.RemotePortMin)$($_.RemotePortMax)".Trim()
    } | Sort-Object)
    $expectedRules = 'Rule in TCP private 631 631|Rule in UDP private 5353 5353'
    if (($rules -join '|') -ne $expectedRules) {
        $problems.Add("The firewall rules are '$($rules -join ' | ')', not '$expectedRules'.")
    }
}

if ($problems.Count -gt 0) {
    $problems | ForEach-Object { Write-Host "FAIL: $_" }
    throw "$($problems.Count) problem(s) in '$Path'."
}

Write-Host "PASS: $Path"
Write-Host "  x64; publisher $expectedPublisher; version $expectedVersion"
Write-Host "  capabilities runFullTrust, packagedServices; one service, localService, auto"
