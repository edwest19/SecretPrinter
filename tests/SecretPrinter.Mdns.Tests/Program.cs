// -----------------------------------------------------------------------------
// Program.cs  (SecretPrinter.Mdns.Tests)
//
// Written by Claude (Anthropic model, Claude Opus 4.5) at the direction of
// Edwin West, for the SecretPrinter project. Reviewed by a human before merge.
//
// LinkLocalAddressTests registered by Claude (Anthropic model, Claude Opus 5.5)
// at the direction of Edwin West, 2026-09-30. Reviewed by a human before merge.
//
// ClientNetworkTests registered by Claude (Anthropic model, Claude Opus 5.5) at
// the direction of Edwin West, 2026-10-13, for REQ-SEC-017. Reviewed by a human
// before merge.
//
// MdnsQuestionSocketTests registered by Claude (Anthropic model, Claude Opus
// 5.5) at the direction of Edwin West, 2026-12-15, for REQ-RES-014. Reviewed by
// a human before merge.
//
// Entry point for the test suite. Exits 0 when every test passed, 1 otherwise,
// so CI can gate on it exactly as it would gate on `dotnet test`.
//
// Pass --results <path> to record which requirements had a test that actually
// executed and passed. SecretPrinter.SpecCheck reads that file so a skipped
// test is not mistaken for coverage.
// -----------------------------------------------------------------------------

using SecretPrinter.TestKit;

namespace SecretPrinter.Mdns.Tests;

internal static class Program
{
    private static int Main(string[] args)
    {
        string? resultsPath = null;

        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--results")
            {
                if (i + 1 >= args.Length)
                {
                    Console.Error.WriteLine("--results requires a path.");
                    return 2;
                }

                resultsPath = args[++i];
            }
            else
            {
                Console.Error.WriteLine($"Unrecognised argument '{args[i]}'. Only --results <path> is supported.");
                return 2;
            }
        }

        Console.WriteLine("SecretPrinter.Mdns tests");
        return TestHarness.Run(resultsPath, typeof(MdnsSocketTests), typeof(MdnsQuestionSocketTests), typeof(LinkLocalAddressTests), typeof(ClientNetworkTests));
    }
}
