// -----------------------------------------------------------------------------
// ClientAdapterWatchTests.cs  (SecretPrinter.Service.Tests)
//
// Written by Claude (Anthropic model, Claude Opus 5.5) at the direction of
// Edwin West, 2026-12-15, for the SecretPrinter project, for REQ-LIF-011.
// Reviewed by a human before merge.
//
// Purpose:
//   Holds the client-side adapter watch to what README REQ-LIF-011 says of it:
//   it says the service must start over when a client-side adapter is no
//   longer usable, is usable with another IPv4 address or index, or holds
//   another set of preferred IPv6 link-local addresses than was published,
//   and says nothing while all stay as they were. A watch that spoke at every
//   examination would start the service over every five seconds; one that
//   never spoke would leave it offering on addresses it no longer holds.
//
//   The examination and the link-local read are supplied, so no test reads
//   this machine's adapters. Addresses are from 192.0.2.0/24 (RFC 5737) and
//   fe80::/10 with made-up interface identifiers.
//
// What these tests do NOT prove:
//   That ServiceHost starts over when the watch says so. RunStartingOverAsync
//   is held by ServiceHostTests; the rest is established by reading RunAsync
//   and on FIOS-STB-01 by disconnecting the client-side Wi-Fi.
// -----------------------------------------------------------------------------

using System.Net;
using System.Net.Sockets;
using SecretPrinter.Mdns;
using SecretPrinter.Spec;
using SecretPrinter.TestKit;

namespace SecretPrinter.Service.Tests;

internal static class ClientAdapterWatchTests
{
    private static readonly MdnsInterface Offered =
        new("Wi-Fi", IPAddress.Parse("192.0.2.42"), 7, AddressFamily.InterNetwork);

    private static readonly MdnsInterface MovedAddress =
        new("Wi-Fi", IPAddress.Parse("192.0.2.43"), 7, AddressFamily.InterNetwork);

    private static readonly MdnsInterface MovedIndex =
        new("Wi-Fi", IPAddress.Parse("192.0.2.42"), 9, AddressFamily.InterNetwork);

    private static readonly IPAddress LinkLocalA = IPAddress.Parse("fe80::1:2:3:4");
    private static readonly IPAddress LinkLocalB = IPAddress.Parse("fe80::5:6:7:8");

    private static readonly (MdnsInterface? Usable, string? Reason) NotUsable =
        (null, "Interface 'Wi-Fi' has no IPv4 address, so it cannot be used.");

    /// <summary>
    /// A watch that starts from <see cref="Offered"/> with <paramref name="published"/>
    /// as its link-local addresses, and examines by taking the next result each time.
    /// </summary>
    private static (ClientAdapterWatch Watch, CollectingServiceLog Log) Build(
        IPAddress[] published,
        Func<IReadOnlyList<IPAddress>> linkLocalNow,
        params Func<(MdnsInterface? Usable, string? Reason)>[] results)
    {
        var log = new CollectingServiceLog();
        int next = 0;

        var watch = new ClientAdapterWatch(
            [new ClientSideState(Offered, published)],
            name =>
            {
                Assert.Equal("Wi-Fi", name, "the adapter is examined by its configured name");
                return results[Math.Min(next++, results.Length - 1)]();
            },
            _ => linkLocalNow(),
            log);

        return (watch, log);
    }

    private static Func<(MdnsInterface? Usable, string? Reason)> Is((MdnsInterface? Usable, string? Reason) result) =>
        () => result;

    private static Func<IReadOnlyList<IPAddress>> Holds(params IPAddress[] addresses) => () => addresses;

    [TestCase("A client-side adapter that stays as it was offered on never starts the service over")]
    [Requirement("REQ-LIF-011")]
    public static void Staying_the_same_starts_nothing_over()
    {
        (ClientAdapterWatch watch, CollectingServiceLog log) = Build([LinkLocalA], Holds(LinkLocalA), Is((Offered, null)));

        for (int i = 0; i < 3; i++)
        {
            Assert.Null(watch.CheckOnce(), $"examination {i + 1}: nothing changed");
        }

        Assert.Equal(0, log.Entries.Count, "and nothing is said");
    }

    [TestCase("A client-side adapter no longer usable starts the service over, naming the adapter and the reason")]
    [Requirement("REQ-LIF-011")]
    public static void Not_usable_starts_over()
    {
        (ClientAdapterWatch watch, CollectingServiceLog log) = Build([LinkLocalA], Holds(LinkLocalA), Is(NotUsable));

        string? reason = watch.CheckOnce();

        Assert.NotNull(reason, "the service is offering on an adapter it can no longer use");
        Assert.True(reason!.Contains("Wi-Fi", StringComparison.Ordinal), "the reason names the adapter");
        Assert.Equal(1, log.Entries.Count, "one line is logged");
        Assert.True(log.Entries[0].Message.Contains("Wi-Fi", StringComparison.Ordinal)
                    && log.Entries[0].Message.Contains("no IPv4 address", StringComparison.Ordinal),
            "naming the adapter and what changed");
    }

    [TestCase("A client-side adapter usable on another address starts the service over")]
    [Requirement("REQ-LIF-011")]
    public static void A_new_address_starts_over()
    {
        (ClientAdapterWatch watch, CollectingServiceLog log) =
            Build([LinkLocalA], Holds(LinkLocalA), Is((MovedAddress, null)));

        string? reason = watch.CheckOnce();

        Assert.NotNull(reason, "the advertisement names an address the adapter no longer holds");
        Assert.True(log.Entries.Any(e => e.Message.Contains("192.0.2.43", StringComparison.Ordinal)),
            "the line names the new address");
    }

    [TestCase("A client-side adapter usable on another index starts the service over")]
    [Requirement("REQ-LIF-011")]
    public static void A_new_index_starts_over()
    {
        (ClientAdapterWatch watch, _) = Build([LinkLocalA], Holds(LinkLocalA), Is((MovedIndex, null)));

        Assert.NotNull(watch.CheckOnce(), "the sockets are joined on the old index");
    }

    [TestCase("Another set of link-local addresses starts the service over; the same set in another order does not")]
    [Requirement("REQ-LIF-011")]
    public static void A_new_link_local_set_starts_over()
    {
        (ClientAdapterWatch changed, CollectingServiceLog log) =
            Build([LinkLocalA], Holds(LinkLocalB), Is((Offered, null)));

        Assert.NotNull(changed.CheckOnce(), "the AAAA records and listeners name an address the adapter no longer holds");
        Assert.True(log.Entries.Any(e => e.Message.Contains("link-local", StringComparison.Ordinal)),
            "the line says what changed");

        (ClientAdapterWatch reordered, _) =
            Build([LinkLocalA, LinkLocalB], Holds(LinkLocalB, LinkLocalA), Is((Offered, null)));

        Assert.Null(reordered.CheckOnce(), "the same addresses in another order are no change");
    }

    [TestCase("An examination that fails is logged once, and does not start the service over")]
    [Requirement("REQ-LIF-011")]
    public static void A_failed_examination_starts_nothing_over()
    {
        Func<(MdnsInterface? Usable, string? Reason)> fails =
            () => throw new InvalidOperationException("the adapter list could not be read");

        (ClientAdapterWatch watch, CollectingServiceLog log) = Build([LinkLocalA], Holds(LinkLocalA), fails, fails);

        Assert.Null(watch.CheckOnce(), "a failure says nothing about the adapter");
        Assert.Null(watch.CheckOnce(), "the second time either");

        Assert.Equal(1, log.Entries.Count(e => e.Level == LogLevel.Warning), "the same failure twice is logged once");
        Assert.True(log.Entries[0].Message.Contains("the adapter list could not be read", StringComparison.Ordinal),
            "naming what failed");
    }

    [TestCase("The watch examines every five seconds, returns the reason when a start over is needed, and returns nothing when stopped")]
    [Requirement("REQ-LIF-011")]
    public static async Task Watch_returns_the_reason_or_nothing()
    {
        var waits = new List<TimeSpan>();
        var log = new CollectingServiceLog();
        int examined = 0;

        var watch = new ClientAdapterWatch(
            [new ClientSideState(Offered, [LinkLocalA])],
            _ => ++examined < 3 ? (Offered, null) : NotUsable,
            _ => [LinkLocalA],
            log,
            (wait, token) =>
            {
                token.ThrowIfCancellationRequested();
                waits.Add(wait);
                return Task.CompletedTask;
            });

        string? reason = await watch.WatchAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5))
            .ConfigureAwait(false);

        Assert.NotNull(reason, "the third examination found the adapter not usable");
        Assert.Equal(3, waits.Count, "examined after each wait, and not again once a start over is needed");
        Assert.True(waits.All(w => w == ClientAdapterWatch.CheckInterval), "every five seconds");

        using var stopped = new CancellationTokenSource();
        await stopped.CancelAsync().ConfigureAwait(false);

        var idle = new ClientAdapterWatch(
            [new ClientSideState(Offered, [LinkLocalA])],
            _ => (Offered, null),
            _ => [LinkLocalA],
            log);

        Assert.Null(await idle.WatchAsync(stopped.Token).WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false),
            "a stopped service has no start over to make");
    }
}
