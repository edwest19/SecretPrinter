// -----------------------------------------------------------------------------
// ConfigurationLoaderTests.cs
//
// Written by Claude (Anthropic model, Claude Opus 4.5) at the direction of
// Edwin West, for the SecretPrinter project. Reviewed by a human before merge.
//
// Certificate fingerprint tests for REQ-CFG-007, the ValidExampleJson helper and
// its use throughout, added by Claude (Anthropic model, Claude Opus 5) at the
// direction of Edwin West, 2026-09-15. Reviewed by a human before merge.
//
// Tests for the printerIppsInstance setting (REQ-CFG-008) added by Claude
// (Anthropic model, Claude Opus 5) at the direction of Edwin West, 2026-09-16.
// Reviewed by a human before merge.
//
// REQ-OBS-008 marker placed on the certificate-pin description test by Claude
// (Anthropic model, Claude Opus 5) at the direction of Edwin West, 2026-09-22.
// Reviewed by a human before merge.
//
// Tests changed for the printer-side adapter being held by name rather than
// resolved at load, and three tests added for it (REQ-LIF-008, REQ-CFG-003), by
// Claude (Anthropic model, Claude Opus 5.5) at the direction of Edwin West,
// 2026-09-22. Reviewed by a human before merge.
//
// The example configuration now prints its UUID empty, as it prints the
// fingerprint: ValidExampleJson fills in both, the test of the example as
// printed expects two problems, and two tests are added, by Claude (Anthropic
// model, Claude Opus 5.5) at the direction of Edwin West, 2026-10-07, who
// decided it that day. See
// docs/findings/2026-10-07-the-example-configuration-handed-every-user-the-same-uuid.md.
// Reviewed by a human before merge.
//
// Purpose:
//   Verifies that nothing is quietly defaulted, that every mistake is named,
//   and that a configuration which would leave the service unable to tell a
//   client from a printer is refused rather than accepted.
//
//   Adapters are supplied through IInterfaceInventory, so these run anywhere.
// -----------------------------------------------------------------------------

using System.Net;
using SecretPrinter.Mdns;
using SecretPrinter.Spec;
using SecretPrinter.TestKit;

namespace SecretPrinter.Configuration.Tests;

internal static class ConfigurationLoaderTests
{
    /// <summary>The machine this project was developed against: two networks, one adapter each.</summary>
    private static FakeInventory RealisticMachine() => new(
        new LocalAdapter("Ethernet 2", 13, IsUp: true, SupportsMulticast: true,
            [IPAddress.Parse("192.168.1.234")]),
        new LocalAdapter("Wi-Fi", 11, IsUp: true, SupportsMulticast: true,
            [IPAddress.Parse("192.168.12.245")]),
        new LocalAdapter("Loopback", 1, IsUp: true, SupportsMulticast: false,
            [IPAddress.Parse("127.0.0.1")]));

    /// <summary>
    /// A well-formed SHA-256 fingerprint that belongs to no real device. It is
    /// deliberately not the development printer's, so no test depends on one
    /// particular printer, and it contains letters so that case handling is
    /// actually exercised.
    /// </summary>
    private const string SyntheticFingerprint =
        "00112233445566778899AABBCCDDEEFF00112233445566778899AABBCCDDEEFF";

    /// <summary>The fingerprint entry exactly as ExampleJson prints it: empty.</summary>
    private const string EmptyFingerprintEntry = "\"printerCertificateSha256\": \"\"";

    /// <summary>
    /// A UUID for tests that need the example to load. It is the value the
    /// example itself printed until 2026-10-07, and belongs to no installation
    /// in particular.
    /// </summary>
    private const string SyntheticUuid = "b6f4e2a1-9c37-4d58-8e0b-7a1f3d6c5e94";

    /// <summary>The UUID entry exactly as ExampleJson prints it: empty.</summary>
    private const string EmptyUuidEntry = "\"uuid\": \"\"";

    /// <summary>
    /// <paramref name="json"/> with its one occurrence of <paramref name="entry"/>
    /// replaced. Throws if the entry is not there exactly once, for the reason
    /// given on <see cref="ExampleWithFingerprint"/>.
    /// </summary>
    private static string ReplaceTheOne(string json, string entry, string replacement)
    {
        int first = json.IndexOf(entry, StringComparison.Ordinal);

        if (first < 0 || json.IndexOf(entry, first + 1, StringComparison.Ordinal) >= 0)
        {
            throw new InvalidOperationException($"The example must contain the entry {entry} exactly once.");
        }

        return json.Replace(entry, replacement, StringComparison.Ordinal);
    }

    /// <summary>
    /// The example as printed, with its UUID entry replaced by
    /// <paramref name="valueJson"/>, which is raw JSON.
    /// </summary>
    private static string ExampleWithUuid(string json, string valueJson) =>
        ReplaceTheOne(json, EmptyUuidEntry, $"\"uuid\": {valueJson}");

    /// <summary>
    /// The example with its fingerprint entry replaced by <paramref name="valueJson"/>,
    /// which is raw JSON so that a non-string value can be tested too.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Throws if the empty entry is not found exactly once. A replacement that
    /// silently matched nothing would leave the example refused for a reason the
    /// test did not intend, and a failure test could then pass for the wrong
    /// reason.
    /// </para>
    /// <para>
    /// The UUID entry, which the example also prints empty, is filled in with
    /// <see cref="SyntheticUuid"/>, so that a test about the fingerprint fails
    /// only for the fingerprint.
    /// </para>
    /// </remarks>
    private static string ExampleWithFingerprint(string valueJson) =>
        ExampleWithUuid(
            ReplaceTheOne(
                ConfigurationLoader.ExampleJson,
                EmptyFingerprintEntry,
                $"\"printerCertificateSha256\": {valueJson}"),
            $"\"{SyntheticUuid}\"");

    /// <summary>
    /// The example as an operator would have it after measuring their printer
    /// and generating a UUID. Tests start from this rather than from
    /// ExampleJson, which is refused as printed, so that each failure test
    /// fails only for the mistake it makes.
    /// </summary>
    private static string ValidExampleJson => ExampleWithFingerprint($"\"{SyntheticFingerprint}\"");

    private static ServiceConfiguration LoadExample() =>
        ConfigurationLoader.Load(ValidExampleJson, RealisticMachine());

    private static ConfigurationException LoadExpectingFailure(string json, string because) =>
        Assert.Throws<ConfigurationException>(
            () => _ = ConfigurationLoader.Load(json, RealisticMachine()), because);

    private static bool Mentions(ConfigurationException ex, string setting) =>
        ex.Problems.Any(p => p.Contains(setting, StringComparison.OrdinalIgnoreCase));

    // ---- The happy path -----------------------------------------------------

    // Changed 2026-12-15 by Claude (Anthropic model, Claude Opus 5.5), with
    // REQ-LIF-010: it was "The example configuration loads, resolving its
    // client interfaces and naming its printer adapter", and asserted the client
    // adapter's address and index at load. Since REQ-LIF-010 a client-side
    // adapter is held by name and resolved when the service starts, as the
    // printer-side adapter is; StartupWaitTests holds the resolution.
    [TestCase("The example configuration loads, naming its client and printer adapters, to be resolved at startup")]
    [Requirement("REQ-LIF-010")]
    public static void Example_names_its_adapters()
    {
        ServiceConfiguration configuration = LoadExample();

        Assert.Equal(1, configuration.ClientInterfaceNames.Count, "one client interface was configured");
        Assert.Equal("Ethernet 2", configuration.ClientInterfaceNames[0],
            "the client adapter is held by name, to be resolved when the service starts (REQ-LIF-010)");
        Assert.Equal("Wi-Fi", configuration.PrinterInterfaceName,
            "the printer adapter is held by name, to be resolved when the service starts (REQ-LIF-008)");
    }

    [TestCase("Client and printer interfaces are separate settings")]
    [Requirement("REQ-CFG-002")]
    public static void Roles_are_configured_separately()
    {
        ServiceConfiguration configuration = LoadExample();

        Assert.False(
            string.Equals(
                configuration.ClientInterfaces[0].Name, configuration.PrinterInterfaceName,
                StringComparison.OrdinalIgnoreCase),
            "the two roles must name different adapters");
        Assert.Equal("Ethernet 2", configuration.ClientInterfaces[0].Name, "client side");
        Assert.Equal("Wi-Fi", configuration.PrinterInterfaceName, "printer side");
    }

    // Changed 2026-12-15 by Claude (Anthropic model, Claude Opus 5.5), with
    // REQ-LIF-010: it was "The startup description names each client interface
    // and how it resolved, and the printer adapter", and asserted the client
    // adapter's address in the description. That address is now read when the
    // startup wait ends, and logged then (StartupWaitTests).
    [TestCase("The startup description names each client adapter and the printer adapter, and no address")]
    [Requirement("REQ-OBS-001")]
    public static void Description_shows_resolution()
    {
        IReadOnlyList<string> lines = LoadExample().Describe();

        Assert.True(lines.Any(l => l.Contains("client adapter", StringComparison.Ordinal)
                                   && l.Contains("Ethernet 2", StringComparison.Ordinal)),
            "the log must name the client adapter the configuration gives");
        Assert.False(lines.Any(l => l.Contains("192.168.1.234", StringComparison.Ordinal)),
            "its address is not read when the configuration is loaded, so the description cannot give it");
        Assert.False(lines.Any(l => l.Contains("client interface :", StringComparison.Ordinal)),
            "that wording is kept for the line recording each client adapter's resolution, logged by the startup wait");
        Assert.True(lines.Any(l => l.Contains("printer adapter", StringComparison.Ordinal)
                                   && l.Contains("Wi-Fi", StringComparison.Ordinal)),
            "the printer side is named; its address is logged when the service resolves it");
        Assert.False(lines.Any(l => l.Contains("printer interface:", StringComparison.Ordinal)),
            "that wording is kept for the one line recording the resolution, so the log can be searched for it");
    }

    // ---- Nothing is silently defaulted --------------------------------------

    [TestCase("Every setting that decides behaviour is required")]
    [Requirement("REQ-CFG-001")]
    public static void Behavioural_settings_have_no_defaults()
    {
        // An empty object: if anything at all were defaulted, some of these
        // would be missing from the report.
        ConfigurationException ex = LoadExpectingFailure(
            "{}", "an empty configuration cannot possibly describe a network");

        foreach (string required in
            new[]
            {
                "clientInterfaces", "printerInterface", "printerInstance", "printerIppsInstance",
                "printerCertificateSha256", "advertise",
            })
        {
            Assert.True(Mentions(ex, required), $"'{required}' must be reported as required");
        }
    }

    [TestCase("Tuning values may be omitted and are then documented defaults")]
    [Requirement("REQ-CFG-001")]
    public static void Tuning_may_default()
    {
        // The example is trimmed rather than retyped, so this test cannot drift
        // from the configuration the documentation actually shows.
        //
        // The trim locates the block by its key and the comma before it. An
        // earlier version searched for the literal "\n\n" preceding it, which
        // assumed the line endings of the source file that holds ExampleJson.
        // That passed on a CRLF working copy and failed on a fresh checkout
        // where .gitattributes normalises to LF - found by CI on its first run,
        // not by any local test. Nothing here should depend on how a file is
        // stored.
        string example = ValidExampleJson;

        int tuning = example.IndexOf("\"tuning\"", StringComparison.Ordinal);
        Assert.True(tuning > 0,
            "the example configuration must contain a tuning block for this test to trim");

        int comma = example.LastIndexOf(',', tuning);
        Assert.True(comma > 0,
            "the tuning block must be preceded by a comma, which is where the trim cuts");

        string json = example[..comma] + "\n}";

        ServiceConfiguration configuration = ConfigurationLoader.Load(json, RealisticMachine());

        Assert.Equal(TuningSettings.Default.RelayBufferBytes, configuration.Tuning.RelayBufferBytes,
            "tuning may default because it changes neither destination nor content");
        Assert.Equal(TuningSettings.Default.PrinterConnectTimeout, configuration.Tuning.PrinterConnectTimeout,
            "likewise the connect timeout");
    }

    [TestCase("A missing UUID is refused, with instructions")]
    [Requirement("REQ-CFG-001")]
    public static void Uuid_is_required()
    {
        string json = ReplaceTheOne(ValidExampleJson, $"\"uuid\": \"{SyntheticUuid}\",", string.Empty);

        ConfigurationException ex = LoadExpectingFailure(
            json, "a generated-by-default UUID would make every installation identical");

        Assert.True(Mentions(ex, "uuid"), "the missing setting must be named");
        Assert.True(ex.Problems.Any(p => p.Contains("NewGuid", StringComparison.Ordinal)),
            "the message should say how to produce one");
    }

    // ---- Mistakes are all reported ------------------------------------------

    [TestCase("Several mistakes are reported together, not one per run")]
    [Requirement("REQ-CFG-003")]
    public static void All_problems_reported_at_once()
    {
        string json = """
            {
              "clientInterfaces": [ "No Such Adapter" ],
              "printerInterface": "Also Missing",
              "advertise": { "port": 70000 }
            }
            """;

        ConfigurationException ex = LoadExpectingFailure(json, "this configuration is wrong in many ways");

        Assert.True(ex.Problems.Count >= 5,
            $"an operator should learn everything in one run, but only {ex.Problems.Count} problems "
            + "were reported");
        Assert.True(Mentions(ex, "printerInstance"), "the missing printer instance must be named");
        Assert.True(Mentions(ex, "instanceName"), "the missing advertised name must be named");
        Assert.True(Mentions(ex, "port"), "the impossible port must be named");
    }

    [TestCase("An unknown interface name is refused, listing what does exist")]
    [Requirement("REQ-CFG-003")]
    public static void Unknown_interface_lists_alternatives()
    {
        string json = ValidExampleJson.Replace(
            "\"Ethernet 2\"", "\"Ethernet 47\"", StringComparison.Ordinal);

        ConfigurationException ex = LoadExpectingFailure(json, "no such adapter exists");

        Assert.True(Mentions(ex, "Ethernet 47"), "the offending name must appear");
        Assert.True(Mentions(ex, "Wi-Fi"), "and the real adapters should be listed to help");
    }

    [TestCase("Malformed JSON is reported as such")]
    [Requirement("REQ-CFG-003")]
    public static void Malformed_json_is_reported()
    {
        ConfigurationException ex = LoadExpectingFailure(
            "{ this is not json", "a typo in the file should be obvious");

        Assert.True(Mentions(ex, "not valid JSON"), "the operator should know it is a syntax problem");
    }

    // ---- The printer's certificate fingerprint ------------------------------

    [TestCase("A missing certificate fingerprint is refused by name")]
    [Requirement("REQ-CFG-007")]
    public static void Fingerprint_is_required()
    {
        string json = ValidExampleJson.Replace(
            $"\"printerCertificateSha256\": \"{SyntheticFingerprint}\",", string.Empty, StringComparison.Ordinal);
        Assert.False(json.Contains("printerCertificateSha256", StringComparison.Ordinal),
            "the setting must actually be absent for this test to mean anything");

        ConfigurationException ex = LoadExpectingFailure(
            json, "without a pin there is nothing to check the printer's certificate against");

        Assert.Equal(1, ex.Problems.Count, "the missing fingerprint must be the only problem reported");
        Assert.True(Mentions(ex, "printerCertificateSha256"), "the missing setting must be named");
        Assert.True(Mentions(ex, "docs/operating.md"), "and the operator must be told where to learn to measure it");
    }

    [TestCase("A missing _ipps instance name is refused by name")]
    [Requirement("REQ-CFG-008")]
    public static void Ipps_instance_is_required()
    {
        const string Entry = "\"printerIppsInstance\": \"EPSON ET-3760 Series._ipps._tcp.local\",";
        Assert.True(ValidExampleJson.Contains(Entry, StringComparison.Ordinal),
            "the example must carry the _ipps instance name for this test to remove it");

        string json = ValidExampleJson.Replace(Entry, string.Empty, StringComparison.Ordinal);

        ConfigurationException ex = LoadExpectingFailure(
            json, "without the _ipps instance there is nothing to say where connections go");

        Assert.Equal(1, ex.Problems.Count, "the missing _ipps instance must be the only problem reported");
        Assert.True(Mentions(ex, "printerIppsInstance"), "the missing setting must be named");
    }

    [TestCase("Each instance name must name its own service type, so the two cannot be swapped")]
    [Requirement("REQ-CFG-008")]
    public static void Instance_names_cannot_be_swapped()
    {
        // Each setting given the other's value. If either were derived from the
        // other, or accepted without regard to its service type, this would load.
        string json = ValidExampleJson
            .Replace("\"printerInstance\": \"EPSON ET-3760 Series._ipp._tcp.local\"",
                     "\"printerInstance\": \"SWAP-IPPS\"", StringComparison.Ordinal)
            .Replace("\"printerIppsInstance\": \"EPSON ET-3760 Series._ipps._tcp.local\"",
                     "\"printerIppsInstance\": \"EPSON ET-3760 Series._ipp._tcp.local\"", StringComparison.Ordinal)
            .Replace("SWAP-IPPS", "EPSON ET-3760 Series._ipps._tcp.local", StringComparison.Ordinal);

        ConfigurationException ex = LoadExpectingFailure(json, "swapped instance names must not load");

        Assert.Equal(2, ex.Problems.Count, "each swapped setting must be reported, and nothing else");
        Assert.True(ex.Problems.Any(p => p.StartsWith("printerInstance:", StringComparison.Ordinal)
                                         && p.Contains("._ipp._tcp.local", StringComparison.Ordinal)),
            "printerInstance must be refused, saying it needs an _ipp._tcp name");
        Assert.True(ex.Problems.Any(p => p.StartsWith("printerIppsInstance:", StringComparison.Ordinal)
                                         && p.Contains("._ipps._tcp.local", StringComparison.Ordinal)),
            "printerIppsInstance must be refused, saying it needs an _ipps._tcp name");
    }

    [TestCase("The example configuration as printed is refused until the fingerprint is measured")]
    [Requirement("REQ-CFG-007")]
    public static void Printed_example_is_refused_until_measured()
    {
        Assert.True(ConfigurationLoader.ExampleJson.Contains(EmptyFingerprintEntry, StringComparison.Ordinal),
            "the example must print the fingerprint as an empty string, not as a plausible-looking value");

        ConfigurationException ex = LoadExpectingFailure(
            ConfigurationLoader.ExampleJson,
            "an unmeasured example must fail at startup, not when the first job is attempted");

        Assert.Equal(2, ex.Problems.Count,
            "the empty fingerprint and the empty UUID must be the only problems in the example");
        Assert.True(Mentions(ex, "printerCertificateSha256"), "the empty setting must be named");
        Assert.True(Mentions(ex, "docs/operating.md"), "and the operator must be told where to learn to measure it");
    }

    [TestCase("The example configuration as printed has no UUID, and is refused until one is generated")]
    [Requirement("REQ-CFG-001")]
    public static void Printed_example_is_refused_until_a_uuid_is_generated()
    {
        Assert.True(ConfigurationLoader.ExampleJson.Contains(EmptyUuidEntry, StringComparison.Ordinal),
            "the example must print the UUID as an empty string: a value that loaded would be the same "
            + "identity in every installation whose operator left it in");

        // The fingerprint filled in and the UUID left as printed, so that the
        // UUID is the only thing wrong.
        string json = ReplaceTheOne(
            ConfigurationLoader.ExampleJson,
            EmptyFingerprintEntry,
            $"\"printerCertificateSha256\": \"{SyntheticFingerprint}\"");

        ConfigurationException ex = LoadExpectingFailure(json, "an example whose UUID was never generated must not load");

        Assert.Equal(1, ex.Problems.Count, "the empty UUID must be the only problem");
        Assert.True(ex.Problems[0].StartsWith("advertise.uuid:", StringComparison.Ordinal),
            "the empty setting must be named");
        Assert.True(ex.Problems[0].Contains("NewGuid", StringComparison.Ordinal),
            "and the message must say how to produce one, as it does when the setting is missing");
        Assert.True(ex.Problems[0].Contains("required", StringComparison.Ordinal),
            "an empty entry is a UUID not yet supplied, and must be reported as required, not as a bad value");
    }

    [TestCase("A UUID that is blank, malformed or all zeros is refused")]
    [Requirement("REQ-CFG-003")]
    public static void Unusable_uuid_is_refused()
    {
        foreach (string value in new[] { "   ", "not-a-uuid", "00000000-0000-0000-0000-000000000000" })
        {
            string json = ReplaceTheOne(
                ValidExampleJson, $"\"uuid\": \"{SyntheticUuid}\"", $"\"uuid\": \"{value}\"");

            ConfigurationException ex = LoadExpectingFailure(json, $"the UUID '{value}' identifies nothing");

            Assert.Equal(1, ex.Problems.Count, $"'{value}' must be the only problem");
            Assert.True(ex.Problems[0].StartsWith("advertise.uuid:", StringComparison.Ordinal),
                $"the setting must be named for '{value}'");
            Assert.True(ex.Problems[0].Contains("NewGuid", StringComparison.Ordinal),
                $"and the message must say how to produce one for '{value}'");
        }
    }

    [TestCase("A SHA-1 thumbprint is refused, and named as SHA-1")]
    [Requirement("REQ-CFG-007")]
    public static void Sha1_thumbprint_is_refused()
    {
        // The recorded SHA-1 thumbprint of the development printer's certificate,
        // from docs/findings/2026-09-15-printer-requires-tls-for-job-operations.md.
        // It is used because it is the value most likely to be pasted in by
        // mistake, not because any test depends on that printer.
        string json = ExampleWithFingerprint("\"201B4A53AF65255258D0FE5AC8115E2073A16675\"");

        ConfigurationException ex = LoadExpectingFailure(
            json, "SHA-1 is not accepted in place of SHA-256 (REQ-SEC-013)");

        Assert.Equal(1, ex.Problems.Count, "the thumbprint must be the only problem reported");
        Assert.True(Mentions(ex, "printerCertificateSha256"), "the setting must be named");
        Assert.True(Mentions(ex, "SHA-1"), "the likely mistake must be identified for what it is");
    }

    [TestCase("A fingerprint in any other written form is refused")]
    [Requirement("REQ-CFG-007")]
    public static void Fingerprint_in_another_form_is_refused()
    {
        string[] pairs = [.. SyntheticFingerprint.Chunk(2).Select(pair => new string(pair))];

        var refusedForms = new (string ValueJson, string Why)[]
        {
            ($"\"{string.Join(':', pairs)}\"", "colons between byte pairs"),
            ($"\"{string.Join('-', pairs)}\"", "dashes between byte pairs"),
            ($"\"{string.Join(' ', pairs)}\"", "spaces between byte pairs"),
            ($"\" {SyntheticFingerprint} \"", "surrounding whitespace"),
            ($"\"{SyntheticFingerprint[..^1]}G\"", "a character that is not a hexadecimal digit"),
            ($"\"{SyntheticFingerprint[..^1]}\"", "63 digits"),
            ($"\"{SyntheticFingerprint}0\"", "65 digits"),
            ("1234", "a number instead of a string"),
        };

        foreach ((string valueJson, string why) in refusedForms)
        {
            ConfigurationException ex = LoadExpectingFailure(
                ExampleWithFingerprint(valueJson), $"a fingerprint with {why} must be refused, not repaired");

            Assert.Equal(1, ex.Problems.Count, $"with {why}, the fingerprint must be the only problem reported");
            Assert.True(Mentions(ex, "printerCertificateSha256"), $"with {why}, the setting must be named");
            Assert.True(Mentions(ex, "64 hexadecimal digits"), $"with {why}, the accepted form must be stated");
        }
    }

    [TestCase("A lower-case fingerprint is accepted and held in upper case")]
    [Requirement("REQ-CFG-007")]
    public static void Lower_case_fingerprint_is_accepted()
    {
        string json = ExampleWithFingerprint($"\"{SyntheticFingerprint.ToLowerInvariant()}\"");

        ServiceConfiguration configuration = ConfigurationLoader.Load(json, RealisticMachine());

        Assert.Equal(SyntheticFingerprint, configuration.PrinterCertificateSha256,
            "case carries no meaning in hexadecimal, so either case is the same fingerprint");
    }

    // The startup half of REQ-OBS-008. It carried no marker until 2026-09-22,
    // when the per-connection half was added: a marker is placed only when a
    // whole requirement is met.
    [TestCase("The startup description shows the pinned certificate fingerprint")]
    [Requirement("REQ-OBS-008")]
    public static void Description_shows_certificate_pin()
    {
        IReadOnlyList<string> lines = LoadExample().Describe();

        Assert.True(lines.Any(l => l.Contains("certificate pin", StringComparison.Ordinal)
                                   && l.Contains("SHA-256", StringComparison.Ordinal)
                                   && l.Contains(SyntheticFingerprint, StringComparison.Ordinal)),
            "an operator must be able to see from the log which certificate the service will require");
    }

    // ---- The two sides must differ ------------------------------------------

    [TestCase("Using one adapter for both roles is refused")]
    [Requirement("REQ-CFG-006")]
    public static void Same_adapter_for_both_roles_is_refused()
    {
        string json = ValidExampleJson.Replace(
            "\"printerInterface\": \"Wi-Fi\"", "\"printerInterface\": \"Ethernet 2\"",
            StringComparison.Ordinal);

        ConfigurationException ex = LoadExpectingFailure(
            json, "one adapter cannot be both sides: arriving traffic could not be attributed to a role");

        Assert.True(Mentions(ex, "also a client interface"), "the clash must be explained plainly");
    }

    [TestCase("Listing the same client interface twice is refused")]
    [Requirement("REQ-CFG-006")]
    public static void Duplicate_client_interface_is_refused()
    {
        string json = ValidExampleJson.Replace(
            "[ \"Ethernet 2\" ]", "[ \"Ethernet 2\", \"ethernet 2\" ]", StringComparison.Ordinal);

        ConfigurationException ex = LoadExpectingFailure(json, "a duplicate is a mistake, not a setup");

        Assert.True(Mentions(ex, "more than once"), "the duplication must be named");
    }

    // ---- Nothing partial ----------------------------------------------------

    [TestCase("A failed load returns nothing usable")]
    [Requirement("REQ-CFG-005")]
    public static void Failure_yields_no_configuration()
    {
        // The only way to obtain a ServiceConfiguration is a successful Load, so
        // a partially valid file cannot produce a half-usable object to start on.
        Assert.Equal(0, typeof(ServiceConfiguration).GetConstructors().Length,
            "ServiceConfiguration must have no public constructor; it may only come from a "
            + "completed, validated load");

        ConfigurationException ex = LoadExpectingFailure(
            """{ "clientInterfaces": [ "Ethernet 2" ] }""",
            "a file good in parts is still not usable");

        Assert.True(ex.Problems.Count > 0, "and the reasons must be reported");
    }

    [TestCase("A printer adapter that is down, or holds no address, is accepted, to be waited for at startup")]
    [Requirement("REQ-LIF-008")]
    public static void Unusable_printer_adapter_is_accepted()
    {
        var down = new FakeInventory(
            new LocalAdapter("Ethernet 2", 13, IsUp: true, SupportsMulticast: true,
                [IPAddress.Parse("192.168.1.234")]),
            new LocalAdapter("Wi-Fi", 11, IsUp: false, SupportsMulticast: true,
                [IPAddress.Parse("169.254.111.167")]));

        var unaddressed = new FakeInventory(
            new LocalAdapter("Ethernet 2", 13, IsUp: true, SupportsMulticast: true,
                [IPAddress.Parse("192.168.1.234")]),
            new LocalAdapter("Wi-Fi", 11, IsUp: true, SupportsMulticast: true, []));

        // Both states were logged as refusals on FIOS-STB-01 on 2026-09-18 and
        // 2026-09-19. Each is now the service's to wait for, not the
        // configuration's to refuse.
        Assert.Equal("Wi-Fi", ConfigurationLoader.Load(ValidExampleJson, down).PrinterInterfaceName,
            "an adapter that is down is a state to wait out, not a mistake in the file");
        Assert.Equal("Wi-Fi", ConfigurationLoader.Load(ValidExampleJson, unaddressed).PrinterInterfaceName,
            "and so is an adapter with no address yet");
    }

    [TestCase("A printer adapter name that matches nothing is refused, listing what does exist")]
    [Requirement("REQ-CFG-003")]
    public static void Unknown_printer_adapter_is_refused()
    {
        string json = ValidExampleJson.Replace(
            "\"printerInterface\": \"Wi-Fi\"", "\"printerInterface\": \"Wi-Fi 9\"",
            StringComparison.Ordinal);

        ConfigurationException ex = LoadExpectingFailure(json, "a name that matches no adapter is a mistake in the file");

        Assert.True(Mentions(ex, "printerInterface"), "the setting must be named");
        Assert.True(Mentions(ex, "Wi-Fi 9"), "and the name that matched nothing");
        Assert.True(Mentions(ex, "Ethernet 2"), "and the adapters that do exist, to help");
    }

    [TestCase("The printer adapter is compared with the client interfaces by name, whatever its case")]
    [Requirement("REQ-CFG-006")]
    public static void Same_adapter_in_another_case_is_refused()
    {
        string json = ValidExampleJson.Replace(
            "\"printerInterface\": \"Wi-Fi\"", "\"printerInterface\": \"ETHERNET 2\"",
            StringComparison.Ordinal);

        ConfigurationException ex = LoadExpectingFailure(
            json, "Windows adapter names are matched without regard to case, so this is the client adapter again");

        Assert.True(Mentions(ex, "also a client interface"), "the clash must be explained plainly");
    }

    // Added 2026-12-15 by Claude (Anthropic model, Claude Opus 5.5), with
    // REQ-LIF-010, in place of two tests that held the opposite: "An unusable
    // interface is refused with the specific reason" (a client adapter that was
    // down) and "An adapter with two addresses is refused rather than guessed
    // at" (a client adapter holding two). Edwin West decided on 2026-12-15 that
    // a client-side adapter is waited for, as the printer-side adapter has been
    // since REQ-LIF-008. An adapter holding two addresses is not usable by the
    // rule both waits use, so it is waited on with the reason in the log, and
    // the advertised address is still never left to chance.
    [TestCase("A client adapter that is down, holds no address, or holds two, is accepted, to be waited for at startup")]
    [Requirement("REQ-LIF-010")]
    public static void Unusable_client_adapter_is_accepted()
    {
        LocalAdapter printerSide = new("Wi-Fi", 11, IsUp: true, SupportsMulticast: true,
            [IPAddress.Parse("192.168.12.245")]);

        var states = new (string State, LocalAdapter Client)[]
        {
            ("down", new LocalAdapter("Ethernet 2", 13, IsUp: false, SupportsMulticast: true,
                [IPAddress.Parse("192.168.1.234")])),
            ("holding no address", new LocalAdapter("Ethernet 2", 13, IsUp: true, SupportsMulticast: true, [])),
            ("holding two addresses", new LocalAdapter("Ethernet 2", 13, IsUp: true, SupportsMulticast: true,
                [IPAddress.Parse("192.168.1.234"), IPAddress.Parse("192.168.1.235")])),
        };

        foreach ((string state, LocalAdapter client) in states)
        {
            ServiceConfiguration configuration =
                ConfigurationLoader.Load(ValidExampleJson, new FakeInventory(client, printerSide));

            Assert.Equal("Ethernet 2", configuration.ClientInterfaceNames[0],
                $"a client adapter {state} is a state to wait out, not a mistake in the file");
        }
    }
}

/// <summary>Supplies a fixed set of adapters so these tests run on any machine.</summary>
internal sealed class FakeInventory(params LocalAdapter[] adapters) : IInterfaceInventory
{
    public IReadOnlyList<LocalAdapter> Adapters { get; } = adapters;
}
