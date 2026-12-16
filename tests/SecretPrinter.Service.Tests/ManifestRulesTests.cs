// -----------------------------------------------------------------------------
// ManifestRulesTests.cs  (SecretPrinter.Service.Tests)
//
// Written by Claude (Anthropic model, Claude Opus 5.5) at the direction of
// Edwin West, 2026-12-16, for REQ-DIST-012 and REQ-DIST-013. Reviewed by a
// human before merge.
//
// Purpose:
//   Reads packaging/msix/Package.appxmanifest from the repository and fails on
//   any change to what README REQ-DIST-012 and REQ-DIST-013 allow it to
//   declare: exactly the capabilities runFullTrust and packagedServices, one
//   windows.service extension under the application starting
//   SecretPrinter.Service.exe as localService, automatically, with the
//   arguments of docs/operating.md's sc.exe line; x64; Edwin West's publisher;
//   and Directory.Build.props's version with ".0" added. scripts/Test-Msix.ps1
//   makes the same checks on the copy inside a packed MSIX.
//
// How the files are found:
//   By walking up from this program's folder to the one that holds
//   SecretPrinter.slnx, which is the repository root in a clone and in CI.
// -----------------------------------------------------------------------------

using System.Xml.Linq;
using SecretPrinter.Spec;
using SecretPrinter.TestKit;

namespace SecretPrinter.Service.Tests;

internal static class ManifestRulesTests
{
    private static readonly XNamespace Foundation = "http://schemas.microsoft.com/appx/manifest/foundation/windows10";
    private static readonly XNamespace Rescap = "http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities";
    private static readonly XNamespace Desktop2 = "http://schemas.microsoft.com/appx/manifest/desktop/windows10/2";
    private static readonly XNamespace Desktop6 = "http://schemas.microsoft.com/appx/manifest/desktop/windows10/6";

    private const string ExpectedArguments =
        @"--config C:\ProgramData\SecretPrinter\secretprinter.json --log-file C:\ProgramData\SecretPrinter\secretprinter.log --service";

    [TestCase("The package declares exactly runFullTrust and packagedServices, both as restricted capabilities")]
    [Requirement("REQ-DIST-012")]
    public static void Only_two_capabilities_are_declared()
    {
        XElement capabilities = Manifest().Root!.Element(Foundation + "Capabilities")!;
        Assert.NotNull(capabilities, "the manifest must have a Capabilities element");

        string[] declared = capabilities.Elements()
            .Select(e => $"{e.Name.NamespaceName}|{(string?)e.Attribute("Name")}")
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            $"{Rescap.NamespaceName}|packagedServices,{Rescap.NamespaceName}|runFullTrust",
            string.Join(",", declared),
            "only runFullTrust and packagedServices may be declared, each as rescap:Capability");
    }

    [TestCase("The package declares one service: SecretPrinter.Service.exe, as localService, automatic, with the operating document's arguments")]
    [Requirement("REQ-DIST-012")]
    public static void One_service_runs_as_local_service()
    {
        XElement[] extensions = Manifest().Descendants(Desktop6 + "Extension")
            .Where(e => (string?)e.Attribute("Category") == "windows.service")
            .ToArray();

        Assert.Equal(1, extensions.Length, "exactly one windows.service extension");
        XElement extension = extensions[0];

        Assert.Equal("Application", extension.Parent?.Parent?.Name.LocalName,
            "Microsoft's page says the extension goes under the application's Extensions");
        Assert.Equal("SecretPrinter.Service.exe", (string?)extension.Attribute("Executable"),
            "the service must be the service program");

        XElement[] services = extension.Elements(Desktop6 + "Service").ToArray();
        Assert.Equal(1, services.Length, "exactly one Service element");
        XElement service = services[0];

        Assert.Equal("SecretPrinter", (string?)service.Attribute("Name"), "the service name");
        Assert.Equal("localService", (string?)service.Attribute("StartAccount"),
            "LocalService, never LocalSystem (docs/operating.md, 'Do not omit obj=')");
        Assert.Equal("auto", (string?)service.Attribute("StartupType"), "started at boot, as the sc.exe line does");
        Assert.Equal(ExpectedArguments, (string?)service.Attribute("Arguments"),
            "configuration and log in C:\\ProgramData\\SecretPrinter, as the zip install keeps them");
    }

    [TestCase("The package is x64, published as Edwin West, and versioned from Directory.Build.props")]
    [Requirement("REQ-DIST-013")]
    public static void Identity_is_x64_publisher_and_version()
    {
        XElement identity = Manifest().Root!.Element(Foundation + "Identity")!;
        Assert.NotNull(identity, "the manifest must have an Identity element");

        Assert.Equal("x64", (string?)identity.Attribute("ProcessorArchitecture"), "x64 only");
        Assert.Equal("CN=Edwin West, O=Edwin West, L=Huntington, S=ny, C=US", (string?)identity.Attribute("Publisher"),
            "the publisher must be the signing certificate's subject");

        string version = XDocument.Load(Path.Combine(RepositoryRoot(), "Directory.Build.props"))
            .Descendants("Version").Single().Value;
        string expected = version.Split('-')[0] + ".0";

        Assert.Equal(expected, (string?)identity.Attribute("Version"),
            $"the package version must be Directory.Build.props's '{version}' with '.0' added");
    }

    // Added 2026-12-16 by Claude (Anthropic model, Claude Opus 5.5) at the
    // direction of Edwin West, for REQ-DIST-015.
    [TestCase("The package declares exactly two inbound firewall rules for the service, UDP 5353 and TCP 631, on private networks")]
    [Requirement("REQ-DIST-015")]
    public static void Two_private_inbound_rules_for_the_service()
    {
        XElement root = Manifest().Root!;
        XElement[] packageExtensions = root.Elements(Foundation + "Extensions").Elements().ToArray();

        Assert.Equal(1, packageExtensions.Length, "exactly one package-level extension");
        XElement extension = packageExtensions[0];
        Assert.Equal(Desktop2 + "Extension", extension.Name, "a desktop2:Extension");
        Assert.Equal("windows.firewallRules", (string?)extension.Attribute("Category"), "the firewall rules category");

        XElement[] sets = extension.Elements(Desktop2 + "FirewallRules").ToArray();
        Assert.Equal(1, sets.Length, "one FirewallRules element");
        Assert.Equal("SecretPrinter.Service.exe", (string?)sets[0].Attribute("Executable"),
            "the rules must be for the service program and nothing else");

        string[] rules = sets[0].Elements()
            .Select(r => string.Join(" ",
                r.Name.LocalName,
                (string?)r.Attribute("Direction"),
                (string?)r.Attribute("IPProtocol"),
                (string?)r.Attribute("Profile"),
                (string?)r.Attribute("LocalPortMin"),
                (string?)r.Attribute("LocalPortMax"),
                (string?)r.Attribute("RemotePortMin") ?? "-",
                (string?)r.Attribute("RemotePortMax") ?? "-"))
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            "Rule in TCP private 631 631 - -|Rule in UDP private 5353 5353 - -",
            string.Join("|", rules),
            "inbound TCP 631 and UDP 5353 on private networks, and no other rule");
    }

    private static XDocument Manifest() =>
        XDocument.Load(Path.Combine(RepositoryRoot(), "packaging", "msix", "Package.appxmanifest"));

    private static string RepositoryRoot()
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "SecretPrinter.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException(
            $"No folder above '{AppContext.BaseDirectory}' holds SecretPrinter.slnx; these tests read the repository's files.");
    }
}
