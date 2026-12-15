// -----------------------------------------------------------------------------
// PrinterResolverTests.cs
//
// Written by Claude (Anthropic model, Claude Opus 4.5) at the direction of
// Edwin West, for the SecretPrinter project. Reviewed by a human before merge.
//
// IPv6 groundwork for REQ-ADV-018 added by Claude (Anthropic model, Claude
// Opus 5) at the direction of Edwin West, 2026-09-06. Reviewed by a human
// before merge.
//
// Test that a reply queued before a lookup is not taken as its answer added by
// Claude (Anthropic model, Claude Opus 5) at the direction of Edwin West,
// 2026-09-16. Reviewed by a human before merge.
//
// Every resolver in this file given a fake interface inventory, instead of the
// adapters of whatever machine runs the tests, by Claude (Anthropic model,
// Claude Opus 5.5) at the direction of Edwin West, 2026-09-22. Until then
// Silence_fails_with_a_reason passed only while the machine running it had an
// adapter at index 11 that was up and held 192.168.12.245, so it failed on the
// CI runner. See
// docs/findings/2026-09-22-a-test-read-the-real-network-adapters.md.
// Reviewed by a human before merge.
//
// Tests that lookups made at the same time share one query, including when it
// goes unanswered, added by Claude (Anthropic model, Claude Opus 5.5) at the
// direction of Edwin West, 2026-09-25. See
// docs/findings/2026-09-25-two-clauses-of-req-res-008-were-never-built.md.
// Reviewed by a human before merge.
//
// Tests that a response arriving between lookups goes to the printer's
// announcements, and that a lookup does not take a record whose TTL is 0 as its
// answer, added by Claude (Anthropic model, Claude Opus 5.5) at the direction
// of Edwin West, 2026-10-22, for REQ-RES-011. See
// docs/findings/2026-10-22-the-service-hears-the-printer-announce-itself.md.
// Reviewed by a human before merge.
//
// Tests that a lookup takes no response sent by unicast and none from a port
// other than 5353, as RFC 6762 s6 requires of a querier, added by Claude
// (Anthropic model, Claude Opus 5.5) at the direction of Edwin West,
// 2026-10-26, for REQ-RES-012. PrinterReply now marks its reply as sent to
// 224.0.0.251 unless told otherwise, as the printer's answers to the
// service's questions were seen to be on 2026-10-21. See
// docs/findings/2026-10-26-a-lookup-takes-only-a-multicast-response-from-port-5353.md.
// Reviewed by a human before merge.
//
// Tests that a lookup believes an answer for no longer than 120 seconds,
// however long a TTL its records carry, and says when it capped one, added by
// Claude (Anthropic model, Claude Opus 5.5) at the direction of Edwin West,
// later on 2026-10-26, for REQ-RES-013. See
// docs/findings/2026-10-26-an-answer-is-believed-for-at-most-120-seconds.md.
// Reviewed by a human before merge.
//
// Every resolver here asks from a socket of its own, and the printer's answers
// come by unicast with the question's identifier, by Claude (Anthropic model,
// Claude Opus 5.5) at the direction of Edwin West, 2026-12-15, for REQ-RES-014.
// The REQ-RES-012 section is rewritten, saying which tests it replaced; new
// tests hold where a lookup asks from, that its questions ask for a unicast
// answer, that the socket is closed, and what a lookup takes. Written before
// the code, so they fail until REQ-RES-014 is built. See
// docs/findings/2026-12-15-behind-the-access-point-the-printer-answered-the-probe-and-not-the-service.md.
// Reviewed by a human before merge.
//
// Purpose:
//   Verifies that the printer is found by name rather than by remembered
//   address, and that a stale answer is never returned.
//
//   The test that matters most is Printer_that_moved_is_found_at_its_new_address.
//   It reproduces what actually happened during development: the printer was at
//   192.168.12.186, then at 192.168.12.180. A resolver that kept the first
//   address would leave the printer visible in the client's list while every
//   job failed at TCP connect - the worst possible failure, because nothing
//   reports an error.
//
//   Every test runs against a fake transport, a fake clock where time matters,
//   and a fake interface inventory, so none needs a printer, a network, real
//   elapsed time, or any particular state of this machine's adapters.
// -----------------------------------------------------------------------------

using System.Net;
using System.Net.Sockets;
using SecretPrinter.Dns;
using SecretPrinter.Mdns;
using SecretPrinter.Spec;
using SecretPrinter.TestKit;

namespace SecretPrinter.Resolution.Tests;

internal static class PrinterResolverTests
{
    private static readonly MdnsInterface PrinterNic =
        new("Wi-Fi", IPAddress.Parse("192.168.12.245"), 11, AddressFamily.InterNetwork);

    private static readonly MdnsInterface ClientNic =
        new("Ethernet 2", IPAddress.Parse("192.168.1.234"), 13, AddressFamily.InterNetwork);

    /// <summary>
    /// The adapters a timeout is diagnosed against: the printer-side adapter,
    /// up and holding PrinterNic's address as preferred. Supplied so that what
    /// a timeout reports depends on the test, not on the machine running it.
    /// Without it the resolver reads SystemInterfaceInventory.
    /// </summary>
    private static readonly FakeInventory LocalAdapters = new(new LocalAdapter(
        "Wi-Fi",
        11,
        true,
        true,
        [IPAddress.Parse("192.168.12.245")],
        null,
        [new LocalIPv4Address(IPAddress.Parse("192.168.12.245"), LocalAddressCondition.Preferred)]));

    private static readonly DnsName Instance =
        new(["EPSON ET-3760 Series", "_ipp", "_tcp", "local"]);

    /// <summary>
    /// The real printer's hostname, with the low three bytes of its MAC-derived
    /// label redacted to <c>000000</c> before publication. The shape is what
    /// matters here, not the bytes. See
    /// docs/findings/2026-09-04-pre-publication-audit.md.
    /// </summary>
    private static readonly DnsName PrinterHost = new(["EPSON000000", "local"]);

    /// <summary>
    /// Builds the reply an Epson sends: SRV, TXT and A together, from port
    /// 5353, carrying the identifier <paramref name="id"/>. By default it is
    /// sent by unicast to the printer-side address, as the printer answers a
    /// question asked from a port other than 5353 (RFC 6762 s6.7; REQ-RES-014),
    /// and as it answered the probe on 2026-12-15. With
    /// <paramref name="toGroup"/> it is marked as sent to 224.0.0.251, as the
    /// printer's own announcements are. A test that needs a response from
    /// another port or address changes the result with a <c>with</c>
    /// expression.
    /// </summary>
    /// <remarks>
    /// Changed 2026-12-15 by Claude (Anthropic model, Claude Opus 5.5), for
    /// REQ-RES-014. Until then a reply was marked as sent to 224.0.0.251 by
    /// default, its destination otherwise not known, and it carried no
    /// identifier.
    /// </remarks>
    private static MdnsDatagram PrinterReply(
        string address,
        uint ttl = 120,
        int interfaceIndex = 11,
        DnsName? instance = null,
        bool toGroup = false,
        ushort id = 0)
    {
        DnsName target = instance ?? Instance;

        byte[] payload = new DnsResponseBuilder(id)
            .AddAnswer(new OutgoingRecord(target, DnsRecordType.Srv, ttl, true,
                new SrvPayload(0, 0, 631, PrinterHost)))
            .AddAnswer(new OutgoingRecord(target, DnsRecordType.Txt, 4500, true,
                new TxtPayload(["txtvers=1", "rp=ipp/print", "Color=T"])))
            .AddAdditional(new OutgoingRecord(PrinterHost, DnsRecordType.A, ttl, true,
                new AddressPayload(IPAddress.Parse(address))))
            .Build();

        return new MdnsDatagram(
            payload,
            new IPEndPoint(IPAddress.Parse(address), 5353),
            interfaceIndex,
            interfaceIndex == PrinterNic.Index ? PrinterNic : null,
            toGroup ? MdnsSocket.MulticastGroup : PrinterNic.Address);
    }

    /// <summary>
    /// The identifier of the question last sent through <paramref name="questions"/>,
    /// which the printer's answer to it carries (RFC 6762 s6.7).
    /// </summary>
    private static ushort LastAsked(FakeTransport questions) => questions.Sent[^1].Parsed.Id;

    /// <summary>
    /// A resolver that asks through <paramref name="questions"/>, the fake
    /// standing for every socket a lookup opens to ask from (REQ-RES-014), and
    /// hears the printer's own records on <paramref name="listening"/>, the
    /// socket on port 5353, which is idle unless a test gives one.
    /// </summary>
    private static PrinterResolver Asking(
        FakeTransport questions,
        TimeProvider? clock = null,
        PrinterAnnouncements? announcements = null,
        FakeTransport? listening = null) =>
        new(listening ?? new FakeTransport(PrinterNic, ClientNic), _ => questions, PrinterNic, clock, LocalAdapters,
            announcements);

    /// <summary>Waits up to five seconds for a condition the resolver's reader makes true.</summary>
    private static void WaitFor(Func<bool> condition, string what)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(10);
        }

        Assert.True(condition(), $"timed out {what}");
    }

    /// <summary>
    /// A transport that answers each query with the given reply, carrying the
    /// query's identifier as the printer's answer does.
    /// </summary>
    private static FakeTransport TransportAnswering(Func<ushort, MdnsDatagram> reply)
    {
        var transport = new FakeTransport(PrinterNic, ClientNic);
        transport.OnSend = sent => transport.Enqueue(reply(sent.Parsed.Id));
        return transport;
    }

    private static ResolvedPrinter Resolve(PrinterResolver resolver, TimeSpan? timeout = null) =>
        resolver.ResolveAsync(Instance, timeout ?? TimeSpan.FromSeconds(5), CancellationToken.None)
                .GetAwaiter().GetResult();

    // ---- Resolution ---------------------------------------------------------

    [TestCase("The printer is located by instance name")]
    [Requirement("REQ-RES-001")]
    public static void Resolves_instance_to_address()
    {
        FakeTransport transport = TransportAnswering(id => PrinterReply("192.168.12.180", id: id));
        var resolver = Asking(transport);

        ResolvedPrinter resolved = Resolve(resolver);

        Assert.Equal(IPAddress.Parse("192.168.12.180"), resolved.Address, "the address must come from the reply");
        Assert.Equal((ushort)631, resolved.Port, "the port must come from the SRV record");
        Assert.Equal("EPSON000000.local", resolved.Host.ToString(), "the host must come from the SRV target");
    }

    [TestCase("Resolution carries the printer's TXT records out")]
    [Requirement("REQ-ADV-010")]
    public static void Resolution_returns_txt_for_the_advertisement()
    {
        FakeTransport transport = TransportAnswering(id => PrinterReply("192.168.12.180", id: id));
        var resolver = Asking(transport);

        ResolvedPrinter resolved = Resolve(resolver);

        Assert.True(resolved.TxtStrings.Contains("rp=ipp/print"),
            "the advertisement must be built from a live observation, so the TXT must survive resolution");
    }

    [TestCase("The query goes out only on the printer-side interface")]
    [Requirement("REQ-RES-006")]
    public static void Query_uses_only_the_printer_interface()
    {
        FakeTransport transport = TransportAnswering(id => PrinterReply("192.168.12.180", id: id));
        var resolver = Asking(transport);

        Resolve(resolver);

        Assert.True(transport.Sent.Count > 0, "a query must actually be sent");
        Assert.True(transport.Sent.All(s => s.Via.Index == PrinterNic.Index),
            "querying on the client network would leak the printer's name where it does not belong");
    }

    [TestCase("A reply arriving on the client interface is ignored")]
    [Requirement("REQ-RES-006")]
    public static void Reply_on_wrong_interface_is_ignored()
    {
        var transport = new FakeTransport(PrinterNic, ClientNic);
        bool answered = false;
        transport.OnSend = sent =>
        {
            if (answered)
            {
                return;
            }

            answered = true;

            // Something on the client network claiming to be the printer.
            transport.Enqueue(PrinterReply("10.0.0.9", interfaceIndex: ClientNic.Index, id: sent.Parsed.Id));
        };

        var resolver = Asking(transport);

        Assert.Throws<PrinterResolutionException>(
            () => resolver.ResolveAsync(Instance, TimeSpan.FromMilliseconds(300), CancellationToken.None)
                          .GetAwaiter().GetResult(),
            "an answer from the wrong network must not be trusted");
    }

    [TestCase("A reply about a different instance is ignored")]
    [Requirement("REQ-RES-003")]
    public static void Reply_about_other_instance_is_ignored()
    {
        var other = new DnsName(["Some Other Printer", "_ipp", "_tcp", "local"]);
        FakeTransport transport = TransportAnswering(
            id => PrinterReply("192.168.12.99", instance: other, id: id));

        var resolver = Asking(transport);

        Assert.Throws<PrinterResolutionException>(
            () => resolver.ResolveAsync(Instance, TimeSpan.FromMilliseconds(300), CancellationToken.None)
                          .GetAwaiter().GetResult(),
            "another printer's records must not satisfy a lookup for ours");
    }

    // ---- Caching and the DHCP problem ---------------------------------------

    [TestCase("A fresh answer is reused without querying again")]
    [Requirement("REQ-RES-004")]
    public static void Fresh_answer_is_cached()
    {
        FakeTransport transport = TransportAnswering(id => PrinterReply("192.168.12.180", ttl: 120, id: id));
        var clock = new FakeClock(DateTimeOffset.UnixEpoch);
        var resolver = Asking(transport, clock);

        Resolve(resolver);
        int afterFirst = transport.Sent.Count;

        clock.Advance(TimeSpan.FromSeconds(60));
        Resolve(resolver);

        Assert.Equal(afterFirst, transport.Sent.Count,
            "within the TTL the cached answer should be reused, not re-queried");
    }

    [TestCase("A printer that moved is found at its new address")]
    [Requirement("REQ-RES-004")]
    public static void Printer_that_moved_is_found_at_its_new_address()
    {
        // This is the failure the whole design exists to prevent. The real
        // device was seen at .186 and later at .180 within one session.
        string current = "192.168.12.186";
        FakeTransport transport = TransportAnswering(id => PrinterReply(current, ttl: 120, id: id));
        var clock = new FakeClock(DateTimeOffset.UnixEpoch);
        var resolver = Asking(transport, clock);

        Assert.Equal(IPAddress.Parse("192.168.12.186"), Resolve(resolver).Address, "first lookup");

        current = "192.168.12.180";
        clock.Advance(TimeSpan.FromSeconds(121));

        Assert.Equal(IPAddress.Parse("192.168.12.180"), Resolve(resolver).Address,
            "once the TTL lapses the printer must be found where it now is, not where it was");
    }

    [TestCase("Cache expiry is bounded by the TTL that was received")]
    [Requirement("REQ-RES-004")]
    public static void Expiry_follows_the_received_ttl()
    {
        FakeTransport transport = TransportAnswering(id => PrinterReply("192.168.12.180", ttl: 30, id: id));
        var clock = new FakeClock(DateTimeOffset.UnixEpoch);
        var resolver = Asking(transport, clock);

        ResolvedPrinter resolved = Resolve(resolver);

        Assert.Equal(30u, resolved.Ttl, "the shortest TTL among the records used bounds the answer");
        Assert.True(resolved.IsFreshAt(clock.GetUtcNow().AddSeconds(29)), "still fresh just before expiry");
        Assert.False(resolved.IsFreshAt(clock.GetUtcNow().AddSeconds(31)), "stale just after");
    }

    // ---- Failure ------------------------------------------------------------

    [TestCase("Silence produces a specific failure, not a guess")]
    [Requirement("REQ-RES-005")]
    public static void Silence_fails_with_a_reason()
    {
        var transport = new FakeTransport(PrinterNic, ClientNic);
        var resolver = Asking(transport);

        var ex = Assert.Throws<PrinterResolutionException>(
            () => resolver.ResolveAsync(Instance, TimeSpan.FromMilliseconds(300), CancellationToken.None)
                          .GetAwaiter().GetResult(),
            "a printer that does not answer must produce an error the operator can act on");

        Assert.True(ex.Message.Contains("did not answer", StringComparison.Ordinal),
            "the message should say what failed");
        Assert.True(ex.Message.Contains("No address is assumed", StringComparison.Ordinal),
            "the message should make clear that nothing was guessed");
    }

    [TestCase("An expired answer is discarded when the printer goes silent")]
    [Requirement("REQ-RES-005")]
    public static void Expired_answer_is_not_reused_on_failure()
    {
        bool answering = true;
        var transport = new FakeTransport(PrinterNic, ClientNic);
        transport.OnSend = sent =>
        {
            if (answering)
            {
                transport.Enqueue(PrinterReply("192.168.12.180", ttl: 30, id: sent.Parsed.Id));
            }
        };

        var clock = new FakeClock(DateTimeOffset.UnixEpoch);
        var resolver = Asking(transport, clock);

        Resolve(resolver);
        Assert.NotNull(resolver.Cached, "the first lookup should be cached");

        answering = false;
        clock.Advance(TimeSpan.FromSeconds(31));

        Assert.Throws<PrinterResolutionException>(
            () => resolver.ResolveAsync(Instance, TimeSpan.FromMilliseconds(300), CancellationToken.None)
                          .GetAwaiter().GetResult(),
            "a stale address that once worked is worse than an error: the job vanishes silently");

        Assert.Null(resolver.Cached, "the expired entry must be discarded, not held for a later fallback");
    }

    [TestCase("Invalidate forces the next lookup to query again")]
    [Requirement("REQ-RES-004")]
    public static void Invalidate_clears_the_cache()
    {
        FakeTransport transport = TransportAnswering(id => PrinterReply("192.168.12.180", id: id));
        var resolver = Asking(transport);

        Resolve(resolver);
        int afterFirst = transport.Sent.Count;

        resolver.Invalidate();
        Resolve(resolver);

        Assert.True(transport.Sent.Count > afterFirst,
            "after invalidation the printer must be looked up afresh");
    }

    // ---- Sharing one query ----------------------------------------------------

    [TestCase("Lookups made together share one query when it goes unanswered")]
    [Requirement("REQ-RES-008")]
    public static void Concurrent_lookups_that_fail_share_one_query()
    {
        // On 2026-09-18 print jobs queued behind one another's failed lookups,
        // each waiting out its own timeout in turn. Three jobs arriving together
        // must put one question on the printer network and all fail with it.
        var transport = new FakeTransport(PrinterNic, ClientNic);
        using var resolver = Asking(transport);

        Task<ResolvedPrinter>[] lookups =
        [
            .. Enumerable.Range(0, 3).Select(_ =>
                resolver.ResolveAsync(Instance, TimeSpan.FromMilliseconds(300), CancellationToken.None)),
        ];

        foreach (Task<ResolvedPrinter> lookup in lookups)
        {
            Assert.Throws<PrinterResolutionException>(
                () => lookup.GetAwaiter().GetResult(),
                "every caller waiting on the unanswered query must get its failure");
        }

        Assert.Equal(1, transport.Sent.Count,
            "three lookups made together must share one query, not ask three times in turn");
    }

    [TestCase("Lookups made together share one query when it is answered")]
    [Requirement("REQ-RES-008")]
    public static void Concurrent_lookups_that_succeed_share_one_query()
    {
        var transport = new FakeTransport(PrinterNic, ClientNic);
        using var resolver = Asking(transport);

        Task<ResolvedPrinter>[] lookups =
        [
            .. Enumerable.Range(0, 3).Select(_ =>
                resolver.ResolveAsync(Instance, TimeSpan.FromSeconds(5), CancellationToken.None)),
        ];

        Assert.Equal(1, transport.Sent.Count, "one question is on the network while all three wait");

        transport.Enqueue(PrinterReply("192.168.12.180", id: LastAsked(transport)));

        foreach (Task<ResolvedPrinter> lookup in lookups)
        {
            Assert.Equal(IPAddress.Parse("192.168.12.180"), lookup.GetAwaiter().GetResult().Address,
                "every caller waiting on the query must get its answer");
        }

        Assert.Equal(1, transport.Sent.Count, "the answer must not prompt anyone to ask again");
    }

    [TestCase("A caller that stops waiting does not cancel the query others are waiting on")]
    [Requirement("REQ-RES-008")]
    public static void Caller_that_gives_up_leaves_the_shared_query_running()
    {
        var transport = new FakeTransport(PrinterNic, ClientNic);
        using var resolver = Asking(transport);
        using var gaveUp = new CancellationTokenSource();

        Task<ResolvedPrinter> first = resolver.ResolveAsync(Instance, TimeSpan.FromSeconds(5), gaveUp.Token);
        Task<ResolvedPrinter> second = resolver.ResolveAsync(Instance, TimeSpan.FromSeconds(5), CancellationToken.None);

        gaveUp.Cancel();

        Assert.Throws<OperationCanceledException>(
            () => first.GetAwaiter().GetResult(),
            "the caller that was cancelled stops waiting");

        transport.Enqueue(PrinterReply("192.168.12.180", id: LastAsked(transport)));

        Assert.Equal(IPAddress.Parse("192.168.12.180"), second.GetAwaiter().GetResult().Address,
            "the caller still waiting must get the answer to the query already on the network");
        Assert.Equal(1, transport.Sent.Count,
            "one caller giving up must not end the query and make the other ask again");
    }

    [TestCase("A lookup for another instance waits for the one in flight, then asks its own question")]
    [Requirement("REQ-RES-008")]
    public static void Lookup_for_another_instance_waits_its_turn()
    {
        // The resolver listens on behalf of one query at a time, so a lookup for
        // a different instance cannot share the one in flight and must not run
        // beside it.
        var other = new DnsName(["EPSON ET-3760 Series", "_ipps", "_tcp", "local"]);
        var transport = new FakeTransport(PrinterNic, ClientNic);
        int sends = 0;
        transport.OnSend = sent =>
        {
            if (Interlocked.Increment(ref sends) == 2)
            {
                transport.Enqueue(PrinterReply("192.168.12.180", instance: other, id: sent.Parsed.Id));
            }
        };

        using var resolver = Asking(transport);

        Task<ResolvedPrinter> first = resolver.ResolveAsync(
            Instance, TimeSpan.FromMilliseconds(300), CancellationToken.None);
        Task<ResolvedPrinter> second = resolver.ResolveAsync(
            other, TimeSpan.FromSeconds(5), CancellationToken.None);

        Assert.Equal(1, transport.Sent.Count, "the second instance must wait while the first is being asked");

        Assert.Throws<PrinterResolutionException>(
            () => first.GetAwaiter().GetResult(),
            "the first lookup goes unanswered");

        Assert.True(second.GetAwaiter().GetResult().Instance.Equals(other),
            "the second lookup must ask its own question once the first is over, and get its own answer");
        Assert.Equal(2, transport.Sent.Count, "one question for each instance");
    }

    [TestCase("A failed lookup is not handed to the next caller")]
    [Requirement("REQ-RES-008")]
    public static void Failed_lookup_is_not_handed_to_the_next_caller()
    {
        bool answering = false;
        var transport = new FakeTransport(PrinterNic, ClientNic);
        transport.OnSend = sent =>
        {
            if (answering)
            {
                transport.Enqueue(PrinterReply("192.168.12.180", id: sent.Parsed.Id));
            }
        };

        using var resolver = Asking(transport);

        Assert.Throws<PrinterResolutionException>(
            () => resolver.ResolveAsync(Instance, TimeSpan.FromMilliseconds(300), CancellationToken.None)
                          .GetAwaiter().GetResult(),
            "the first lookup goes unanswered");

        answering = true;

        Assert.Equal(IPAddress.Parse("192.168.12.180"), Resolve(resolver).Address,
            "a lookup that starts after a failure must ask again, not receive the old failure");
        Assert.Equal(2, transport.Sent.Count, "the second lookup put its own question on the network");
    }

    // ---- Structure ----------------------------------------------------------

    [TestCase("No public entry point accepts a printer address")]
    [Requirement("REQ-RES-002")]
    public static void No_api_accepts_a_printer_address()
    {
        // REQ-RES-002 forbids taking the printer's address from configuration.
        // That is a claim about what the type does NOT offer, so it is checked
        // structurally: if someone later adds an address parameter as a
        // convenience or a fallback, this fails.
        //
        // The one IPAddress the resolver legitimately handles is the local
        // interface it queries from, which arrives inside MdnsInterface. A bare
        // IPAddress parameter would be the printer's, and must not exist.
        var offending = new List<string>();

        foreach (System.Reflection.ConstructorInfo constructor in typeof(PrinterResolver).GetConstructors())
        {
            foreach (System.Reflection.ParameterInfo parameter in constructor.GetParameters())
            {
                if (parameter.ParameterType == typeof(IPAddress))
                {
                    offending.Add($"constructor parameter '{parameter.Name}'");
                }
            }
        }

        foreach (System.Reflection.MethodInfo method in typeof(PrinterResolver).GetMethods(
            System.Reflection.BindingFlags.Public
            | System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.DeclaredOnly))
        {
            foreach (System.Reflection.ParameterInfo parameter in method.GetParameters())
            {
                if (parameter.ParameterType == typeof(IPAddress))
                {
                    offending.Add($"{method.Name} parameter '{parameter.Name}'");
                }
            }
        }

        Assert.Equal(0, offending.Count,
            "the printer address must only ever come from a live lookup, but found: "
            + string.Join(", ", offending));
    }

    [TestCase("Resolution is the only source of the address it returns")]
    [Requirement("REQ-RES-002")]
    public static void Address_comes_only_from_the_reply()
    {
        // Two resolvers, identical except for what the network says. If the
        // address came from anywhere but the reply, these would agree.
        FakeTransport first = TransportAnswering(id => PrinterReply("192.168.12.50", id: id));
        FakeTransport second = TransportAnswering(id => PrinterReply("192.168.12.51", id: id));

        using var a = Asking(first);
        using var b = Asking(second);

        Assert.Equal(IPAddress.Parse("192.168.12.50"), Resolve(a).Address, "first resolver follows its network");
        Assert.Equal(IPAddress.Parse("192.168.12.51"), Resolve(b).Address, "second follows its own");
    }

    // ---- Reading between lookups ---------------------------------------------

    [TestCase("A reply that arrived before the lookup began is not taken as the answer")]
    public static void Reply_that_arrived_between_lookups_is_discarded()
    {
        // Unmarked. No requirement row states this directly; it protects
        // REQ-RES-004 and REQ-RES-005 from an old reply being treated as new.
        //
        // Changed 2026-12-15 by Claude (Anthropic model, Claude Opus 5.5), for
        // REQ-RES-014: the old reply now arrives on the socket on port 5353,
        // which the resolver reads all the time, while the lookup asks from a
        // socket of its own. Until then both were one socket.
        var listening = new FakeTransport(PrinterNic, ClientNic);
        var transport = new FakeTransport(PrinterNic, ClientNic);
        using var resolver = Asking(transport, listening: listening);

        // The printer at an address it has since left, answering while no
        // lookup is waiting - as it would answer another device's query.
        listening.Enqueue(PrinterReply("192.168.12.186", toGroup: true));

        // Wait until the resolver has read it.
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (listening.Pending > 0 && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(10);
        }

        Assert.Equal(0, listening.Pending, "the resolver must read the socket on port 5353 while no lookup is running");
        Thread.Sleep(100);

        // The printer's answer to our own query, from where it is now.
        transport.OnSend = sent => transport.Enqueue(PrinterReply("192.168.12.180", id: sent.Parsed.Id));

        Assert.Equal(IPAddress.Parse("192.168.12.180"), Resolve(resolver).Address,
            "a reply that was waiting before the query was sent must not be taken as its answer");
    }

    // ---- Between lookups, and goodbyes (REQ-RES-011) -------------------------

    [TestCase("A response that arrives on the socket on port 5353 is handed to the printer's announcements")]
    [Requirement("REQ-RES-011")]
    public static void Response_between_lookups_goes_to_the_announcements()
    {
        // Changed 2026-12-15 by Claude (Anthropic model, Claude Opus 5.5), for
        // REQ-RES-014: it was "A response that arrives while no lookup is
        // waiting is handed to the printer's announcements". The socket on port
        // 5353 is now only for hearing the printer; nothing is asked on it.
        var transport = new FakeTransport(PrinterNic, ClientNic);
        var questions = new FakeTransport(PrinterNic, ClientNic);
        var heard = new List<ResolvedPrinter>();
        var announcements = new PrinterAnnouncements(Instance, answer =>
        {
            lock (heard)
            {
                heard.Add(answer);
            }
        });

        using var resolver = Asking(questions, announcements: announcements, listening: transport);

        // The printer announcing itself, while nobody asked.
        transport.Enqueue(PrinterReply("192.168.12.180", toGroup: true));

        WaitFor(() => { lock (heard) { return heard.Count == 1; } }, "waiting for the announcement to be heard");

        Assert.Equal(IPAddress.Parse("192.168.12.180"), heard[0].Address, "the address the printer announced");
        Assert.Equal(0, transport.Sent.Count, "nothing was asked on the socket on port 5353");
        Assert.Equal(0, questions.Sent.Count, "nor anywhere else");
    }

    [TestCase("A lookup's answer, on its own socket, is not heard as an announcement")]
    [Requirement("REQ-RES-011")]
    public static void Response_during_a_lookup_goes_to_the_lookup()
    {
        // Changed 2026-12-15 by Claude (Anthropic model, Claude Opus 5.5), for
        // REQ-RES-014: it was "A response that arrives while a lookup is
        // waiting goes to that lookup, not to the announcements", when both
        // arrived on one socket.
        int heard = 0;
        FakeTransport transport = TransportAnswering(id => PrinterReply("192.168.12.180", id: id));
        var announcements = new PrinterAnnouncements(Instance, _ => Interlocked.Increment(ref heard));

        using var resolver = Asking(transport, announcements: announcements);

        Assert.Equal(IPAddress.Parse("192.168.12.180"), Resolve(resolver).Address, "the lookup is answered");
        Thread.Sleep(100);

        Assert.Equal(0, Volatile.Read(ref heard), "an answer to a lookup is that lookup's, and is not heard twice");
    }

    [TestCase("A response on the socket on port 5353 while a lookup waits is heard, and is not the lookup's answer")]
    [Requirement("REQ-RES-011")]
    [Requirement("REQ-RES-014")]
    public static void Announcement_during_a_lookup_is_heard_and_not_taken()
    {
        var heard = new List<ResolvedPrinter>();
        var announcements = new PrinterAnnouncements(Instance, answer =>
        {
            lock (heard)
            {
                heard.Add(answer);
            }
        });

        var listening = new FakeTransport(PrinterNic, ClientNic);
        var questions = new FakeTransport(PrinterNic, ClientNic);

        // The printer announcing itself from an address while the lookup's
        // question is out, then answering the question from another.
        questions.OnSend = sent =>
        {
            listening.Enqueue(PrinterReply("192.168.12.186", toGroup: true));
            WaitFor(() => { lock (heard) { return heard.Count == 1; } }, "waiting for the announcement to be heard");
            questions.Enqueue(PrinterReply("192.168.12.180", id: sent.Parsed.Id));
        };

        using var resolver = Asking(questions, announcements: announcements, listening: listening);

        Assert.Equal(IPAddress.Parse("192.168.12.180"), Resolve(resolver).Address,
            "the lookup takes its answer only from its own socket");
        Assert.Equal(IPAddress.Parse("192.168.12.186"), heard[0].Address,
            "what the printer multicast on its own is heard, whether or not a lookup is waiting");
    }

    [TestCase("A fault while hearing the printer between lookups stops the reader, and the next lookup says why")]
    [Requirement("REQ-RES-011")]
    public static void Fault_while_hearing_stops_the_reader_loudly()
    {
        var transport = new FakeTransport(PrinterNic, ClientNic);
        using var called = new ManualResetEventSlim();
        var announcements = new PrinterAnnouncements(Instance, _ =>
        {
            called.Set();
            throw new InvalidOperationException("a callback that throws, for the test");
        });

        using var resolver = Asking(
            new FakeTransport(PrinterNic, ClientNic), announcements: announcements, listening: transport);

        transport.Enqueue(PrinterReply("192.168.12.180", toGroup: true));

        // The lookup starts only once the datagram has been handed over, so it
        // cannot take the datagram for itself. Whether it starts before or after
        // the reader stops, it ends with the reader's reason.
        Assert.True(called.Wait(TimeSpan.FromSeconds(5)), "the datagram must reach the announcements");

        PrinterResolutionException failure = Assert.Throws<PrinterResolutionException>(
            () => Resolve(resolver, TimeSpan.FromSeconds(5)),
            "a resolver whose reader has stopped must not answer");

        Assert.True(failure.Message.Contains("hearing the printer between lookups", StringComparison.Ordinal),
            $"the lookup names the fault, not a timeout: {failure.Message}");
        Assert.True(failure.Message.Contains("a callback that throws, for the test", StringComparison.Ordinal),
            "and carries its reason");
    }

    [TestCase("A lookup does not take a goodbye, a record whose TTL is 0, as its answer")]
    [Requirement("REQ-RES-011")]
    public static void Lookup_does_not_take_a_goodbye()
    {
        var transport = new FakeTransport(PrinterNic, ClientNic);
        transport.OnSend = sent =>
        {
            // The printer saying goodbye from its old address just as it is
            // asked, then answering from its new one.
            transport.Enqueue(PrinterReply("192.168.12.186", ttl: 0, id: sent.Parsed.Id));
            transport.Enqueue(PrinterReply("192.168.12.180", id: sent.Parsed.Id));
        };

        using var resolver = Asking(transport);
        ResolvedPrinter resolved = Resolve(resolver);

        Assert.Equal(IPAddress.Parse("192.168.12.180"), resolved.Address,
            "RFC 6762 s10.1: a record with a TTL of 0 is going away, so it is not an answer");
        Assert.Equal(120u, resolved.Ttl, "the answer is the record with a lifetime");
    }

    [TestCase("A lookup answered only by a goodbye fails as unanswered")]
    [Requirement("REQ-RES-011")]
    public static void Lookup_answered_only_by_a_goodbye_fails()
    {
        FakeTransport transport = TransportAnswering(id => PrinterReply("192.168.12.180", ttl: 0, id: id));
        using var resolver = Asking(transport);

        Assert.Throws<PrinterResolutionException>(
            () => Resolve(resolver, TimeSpan.FromMilliseconds(300)),
            "an answer whose lifetime is already over would make the printer reachable only to lose it at once");
    }

    // ---- What a lookup takes (REQ-RES-012) and where it asks from (REQ-RES-014)
    //
    // Rewritten 2026-12-15 by Claude (Anthropic model, Claude Opus 5.5), for
    // REQ-RES-014. Until then a lookup asked from the socket on port 5353 and
    // took only a response sent to the mDNS group, and five tests here held
    // that: "A lookup does not take a response sent by unicast, since none of
    // its questions asks for one", "A lookup does not take a response from a
    // port other than 5353", "A lookup does not take a response whose
    // destination is not known", "A lookup answered only by unicast fails as
    // unanswered" and "A lookup answered only from a port other than 5353 fails
    // as unanswered". The second and fifth are kept, answered by unicast now;
    // the others held the opposite of REQ-RES-012 as it now reads, and are
    // replaced by the tests on the identifier and the source address.
    //
    // Each of the first three sends, in answer to the lookup's question, a
    // response that must be ignored, naming an address the printer does not
    // hold, and then the printer's own answer. A lookup that took the first
    // would report the wrong address.

    [TestCase("A lookup does not take a response from a port other than 5353")]
    [Requirement("REQ-RES-012")]
    public static void Lookup_does_not_take_a_response_from_another_port()
    {
        var transport = new FakeTransport(PrinterNic, ClientNic);
        transport.OnSend = sent =>
        {
            transport.Enqueue(PrinterReply("192.168.12.186", id: sent.Parsed.Id) with
            {
                Source = new IPEndPoint(IPAddress.Parse("192.168.12.186"), 49152),
            });
            transport.Enqueue(PrinterReply("192.168.12.180", id: sent.Parsed.Id));
        };

        using var resolver = Asking(transport);

        Assert.Equal(IPAddress.Parse("192.168.12.180"), Resolve(resolver).Address,
            "RFC 6762 s6: a response whose source UDP port is not 5353 MUST be silently ignored");
    }

    [TestCase("A lookup does not take a response carrying another identifier than its question's")]
    [Requirement("REQ-RES-012")]
    public static void Lookup_does_not_take_a_response_with_another_identifier()
    {
        var transport = new FakeTransport(PrinterNic, ClientNic);
        transport.OnSend = sent =>
        {
            transport.Enqueue(PrinterReply("192.168.12.186", id: unchecked((ushort)(sent.Parsed.Id + 1))));
            transport.Enqueue(PrinterReply("192.168.12.180", id: sent.Parsed.Id));
        };

        using var resolver = Asking(transport);

        Assert.Equal(IPAddress.Parse("192.168.12.180"), Resolve(resolver).Address,
            "RFC 6762 s6.7: the answer to a question from another port repeats its identifier, so one that does "
            + "not answers some other question");
    }

    [TestCase("A lookup does not take a response from an address outside the printer-side network")]
    [Requirement("REQ-RES-012")]
    public static void Lookup_does_not_take_a_response_from_outside_the_printer_side_network()
    {
        var transport = new FakeTransport(PrinterNic, ClientNic);
        transport.OnSend = sent =>
        {
            // Arrived on the printer-side adapter, from port 5353, with the
            // right identifier, but from an address that is not on its network.
            transport.Enqueue(PrinterReply("10.0.0.9", id: sent.Parsed.Id));
            transport.Enqueue(PrinterReply("192.168.12.180", id: sent.Parsed.Id));
        };

        using var resolver = Asking(transport);

        Assert.Equal(IPAddress.Parse("192.168.12.180"), Resolve(resolver).Address,
            "RFC 6762 s11: a response's source address should be on the local link");
    }

    [TestCase("A lookup answered only from a port other than 5353 fails as unanswered")]
    [Requirement("REQ-RES-012")]
    public static void Lookup_answered_only_from_another_port_fails()
    {
        FakeTransport transport = TransportAnswering(id => PrinterReply("192.168.12.180", id: id) with
        {
            Source = new IPEndPoint(IPAddress.Parse("192.168.12.180"), 49152),
        });
        using var resolver = Asking(transport);

        Assert.Throws<PrinterResolutionException>(
            () => Resolve(resolver, TimeSpan.FromMilliseconds(300)),
            "a response from another port is ignored, so the lookup is unanswered");
    }

    [TestCase("A lookup answered only with another identifier fails as unanswered")]
    [Requirement("REQ-RES-012")]
    public static void Lookup_answered_only_with_another_identifier_fails()
    {
        FakeTransport transport = TransportAnswering(id => PrinterReply("192.168.12.180", id: unchecked((ushort)(id + 1))));
        using var resolver = Asking(transport);

        Assert.Throws<PrinterResolutionException>(
            () => Resolve(resolver, TimeSpan.FromMilliseconds(300)),
            "a response to some other question answers none of this lookup's");
    }

    [TestCase("A lookup takes the printer's unicast answer to its own question")]
    [Requirement("REQ-RES-012")]
    [Requirement("REQ-RES-014")]
    public static void Lookup_takes_a_unicast_answer_to_its_question()
    {
        // The printer's answer as it came to the probe on 2026-12-15: by
        // unicast to the asking address, from port 5353, with the question's
        // identifier.
        FakeTransport transport = TransportAnswering(id => PrinterReply("192.168.12.180", id: id));
        using var resolver = Asking(transport);

        Assert.Equal(IPAddress.Parse("192.168.12.180"), Resolve(resolver).Address,
            "a unicast answer to a question that asked for one is the answer (RFC 6762 s6, s6.7)");
    }

    [TestCase("Every lookup asks from a socket opened for it on the printer-side interface, and closes it")]
    [Requirement("REQ-RES-014")]
    public static void Every_lookup_asks_from_a_socket_of_its_own()
    {
        var opened = new List<(MdnsInterface On, ClosableFake Socket)>();
        var listening = new FakeTransport(PrinterNic, ClientNic);
        var clock = new FakeClock(DateTimeOffset.UnixEpoch);

        using var resolver = new PrinterResolver(
            listening,
            on =>
            {
                var socket = new ClosableFake(PrinterNic);
                socket.Inner.OnSend = sent => socket.Inner.Enqueue(PrinterReply("192.168.12.180", ttl: 10, id: sent.Parsed.Id));
                opened.Add((on, socket));
                return socket;
            },
            PrinterNic,
            clock,
            LocalAdapters);

        Resolve(resolver);
        clock.Advance(TimeSpan.FromSeconds(11));
        Resolve(resolver);

        Assert.Equal(2, opened.Count, "one socket for each lookup");
        Assert.True(opened.All(o => o.On.Equals(PrinterNic)), "each opened on the printer-side interface");
        Assert.True(opened.All(o => o.Socket.Closed), "each closed when its lookup ended");
        Assert.True(opened.All(o => o.Socket.Inner.Sent.Count == 1), "each lookup's question went out on its own socket");
        Assert.Equal(0, listening.Sent.Count, "nothing is asked on the socket on port 5353");
    }

    [TestCase("A lookup that goes unanswered closes the socket it asked from")]
    [Requirement("REQ-RES-014")]
    public static void Unanswered_lookup_closes_its_socket()
    {
        var socket = new ClosableFake(PrinterNic);
        using var resolver = new PrinterResolver(
            new FakeTransport(PrinterNic, ClientNic), _ => socket, PrinterNic, inventory: LocalAdapters);

        Assert.Throws<PrinterResolutionException>(
            () => Resolve(resolver, TimeSpan.FromMilliseconds(300)),
            "nobody answers");

        Assert.True(socket.Closed, "the socket is closed whatever the lookup's outcome");
    }

    [TestCase("Every question sets the unicast-response bit and goes to the mDNS group on the printer-side interface")]
    [Requirement("REQ-RES-014")]
    [Requirement("REQ-RES-006")]
    public static void Questions_ask_for_unicast_answers()
    {
        // The SRV arrives without an address, so the lookup asks for the host
        // as well: both questions are held to the rule.
        var transport = new FakeTransport(PrinterNic, ClientNic);
        transport.OnSend = sent =>
        {
            if (transport.Sent.Count == 1)
            {
                byte[] srvOnly = new DnsResponseBuilder(sent.Parsed.Id)
                    .AddAnswer(new OutgoingRecord(Instance, DnsRecordType.Srv, 10, true,
                        new SrvPayload(0, 0, 631, PrinterHost)))
                    .Build();
                transport.Enqueue(PrinterReply("192.168.12.180", id: sent.Parsed.Id) with { Payload = srvOnly });
            }
            else
            {
                transport.Enqueue(PrinterReply("192.168.12.180", id: sent.Parsed.Id));
            }
        };

        using var resolver = Asking(transport);
        Resolve(resolver);

        Assert.Equal(2, transport.Sent.Count, "the instance's question, then the host's");
        foreach (SentDatagram sent in transport.Sent)
        {
            Assert.True(sent.WasMulticast, "sent to the mDNS group, 224.0.0.251:5353");
            Assert.Equal(PrinterNic.Index, sent.Via.Index, "out of the printer-side adapter only");
            Assert.True(sent.Parsed.Questions.All(q => (q.RawClass & 0x8000) != 0),
                "RFC 6762 s5.4: every question asks for a unicast answer");
        }
    }

    [TestCase("A socket that cannot be opened to ask from fails the lookup, saying why")]
    [Requirement("REQ-RES-014")]
    [Requirement("REQ-RES-005")]
    public static void Socket_that_cannot_be_opened_fails_the_lookup()
    {
        using var resolver = new PrinterResolver(
            new FakeTransport(PrinterNic, ClientNic),
            _ => throw new SocketException((int)SocketError.AddressNotAvailable),
            PrinterNic,
            inventory: LocalAdapters);

        PrinterResolutionException failure = Assert.Throws<PrinterResolutionException>(
            () => Resolve(resolver, TimeSpan.FromSeconds(5)),
            "a lookup that could not ask must fail, not wait");

        Assert.True(failure.Message.Contains("SocketException", StringComparison.Ordinal),
            $"the failure names what went wrong: {failure.Message}");
        Assert.True(failure.Message.Contains("No address is assumed", StringComparison.Ordinal),
            "REQ-RES-005: nothing is guessed");
    }

    // ---- How long an answer is believed (REQ-RES-013) ------------------------

    [TestCase("A lookup believes an answer for no longer than 120 seconds, however long a TTL its records carry")]
    [Requirement("REQ-RES-013")]
    public static void Lookup_believes_a_long_ttl_for_120_seconds()
    {
        FakeTransport transport = TransportAnswering(id => PrinterReply("192.168.12.180", ttl: 4500, id: id));
        var clock = new FakeClock(DateTimeOffset.UnixEpoch);
        using var resolver = Asking(transport, clock);

        ResolvedPrinter resolved = Resolve(resolver);

        Assert.Equal(120u, resolved.Ttl,
            "RFC 6762 s10 recommends 120 seconds for the SRV and A records an answer is made of");
        Assert.Equal((uint?)4500, resolved.CappedFrom, "the TTL the records came with is kept, so the log can say it");
        Assert.True(resolved.IsFreshAt(clock.GetUtcNow().AddSeconds(119)), "still fresh just before 120 seconds");
        Assert.False(resolved.IsFreshAt(clock.GetUtcNow().AddSeconds(121)),
            "no longer fresh after 120 seconds, whatever the records said");
    }

    [TestCase("An answer whose TTL is 120 seconds keeps it, and is not marked as capped")]
    [Requirement("REQ-RES-013")]
    public static void Lookup_keeps_a_ttl_of_120_seconds()
    {
        FakeTransport transport = TransportAnswering(id => PrinterReply("192.168.12.180", ttl: 120, id: id));
        using var resolver = Asking(transport);

        ResolvedPrinter resolved = Resolve(resolver);

        Assert.Equal(120u, resolved.Ttl, "a TTL at the cap is the TTL received");
        Assert.Null(resolved.CappedFrom, "nothing was capped");
    }

    [TestCase("A printer that moved is found at its new address 120 seconds after an answer with a long TTL")]
    [Requirement("REQ-RES-013")]
    public static void Printer_that_moved_is_found_after_120_seconds_despite_a_long_ttl()
    {
        // The cache (REQ-RES-004) holds an answer for its lifetime. With a TTL
        // of 4500 believed, a printer that moved would be looked for at its old
        // address for 75 minutes.
        string current = "192.168.12.186";
        FakeTransport transport = TransportAnswering(id => PrinterReply(current, ttl: 4500, id: id));
        var clock = new FakeClock(DateTimeOffset.UnixEpoch);
        using var resolver = Asking(transport, clock);

        Assert.Equal(IPAddress.Parse("192.168.12.186"), Resolve(resolver).Address, "first lookup");

        current = "192.168.12.180";
        clock.Advance(TimeSpan.FromSeconds(121));

        Assert.Equal(IPAddress.Parse("192.168.12.180"), Resolve(resolver).Address,
            "after 120 seconds the printer is asked again and found where it now is");
    }

    [TestCase("An answer's description says when its lifetime was capped, and from what")]
    [Requirement("REQ-RES-013")]
    public static void Description_says_when_the_ttl_was_capped()
    {
        using var cappingResolver = Asking(
            TransportAnswering(id => PrinterReply("192.168.12.180", ttl: 4500, id: id)));
        using var keepingResolver = Asking(
            TransportAnswering(id => PrinterReply("192.168.12.180", ttl: 120, id: id)));

        ResolvedPrinter capped = Resolve(cappingResolver);
        ResolvedPrinter kept = Resolve(keepingResolver);

        Assert.True(capped.ToString().EndsWith("TTL 120s, capped from 4500s)", StringComparison.Ordinal),
            $"the startup log prints this, and must not show the cap as the TTL received: {capped}");
        Assert.True(kept.ToString().EndsWith("TTL 120s)", StringComparison.Ordinal),
            $"an answer not capped is described as before: {kept}");
    }

    // ---- Construction -------------------------------------------------------

    [TestCase("A resolver pointed at an interface the transport lacks is rejected")]
    [Requirement("REQ-RES-006")]
    public static void Unknown_interface_is_rejected()
    {
        var transport = new FakeTransport(ClientNic);

        Assert.Throws<ArgumentException>(
            () => _ = new PrinterResolver(transport, _ => transport, PrinterNic, inventory: LocalAdapters),
            "resolution would send nothing and time out, which is a confusing way to fail");
    }
}

/// <summary>
/// A fake socket to ask from that records whether it was closed, as each
/// lookup's own socket must be when the lookup ends (REQ-RES-014).
/// </summary>
internal sealed class ClosableFake(MdnsInterface on) : IMdnsTransport, IDisposable
{
    public FakeTransport Inner { get; } = new(on);

    public bool Closed { get; private set; }

    public IReadOnlyList<MdnsInterface> Interfaces => Inner.Interfaces;

    public Task<MdnsDatagram> ReceiveAsync(CancellationToken cancellationToken) => Inner.ReceiveAsync(cancellationToken);

    public Task SendMulticastAsync(ReadOnlyMemory<byte> payload, MdnsInterface via, CancellationToken cancellationToken) =>
        Inner.SendMulticastAsync(payload, via, cancellationToken);

    public Task SendUnicastAsync(
        ReadOnlyMemory<byte> payload, IPEndPoint destination, MdnsInterface via, CancellationToken cancellationToken) =>
        Inner.SendUnicastAsync(payload, destination, via, cancellationToken);

    public void Dispose() => Closed = true;
}

/// <summary>A clock a test can move, so cache expiry needs no real waiting.</summary>
internal sealed class FakeClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
