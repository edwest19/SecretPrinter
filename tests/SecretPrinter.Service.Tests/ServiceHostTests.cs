// -----------------------------------------------------------------------------
// ServiceHostTests.cs
//
// Written by Claude (Anthropic model, Claude Opus 5) at the direction of Edwin
// West, 2026-09-16, for the SecretPrinter project. Reviewed by a human before
// merge.
//
// Tests for REQ-RES-007 - capabilities from the printer's _ipp._tcp service,
// connections to its _ipps._tcp service - added by Claude (Anthropic model,
// Claude Opus 5) at the direction of Edwin West, 2026-09-16. Reviewed by a
// human before merge.
//
// The test of RelayLogger's "relaying" line, for REQ-OBS-008, added by Claude
// (Anthropic model, Claude Opus 5) at the direction of Edwin West, 2026-09-22.
// Reviewed by a human before merge.
//
// The startup-lookup test's description and message changed, because since
// REQ-LIF-008 a failed lookup is retried rather than stopping startup, by Claude
// (Anthropic model, Claude Opus 5.5) at the direction of Edwin West,
// 2026-09-22. Reviewed by a human before merge.
//
// The test that a job's lookup hands its answer to the watch, for REQ-RES-008,
// added by Claude (Anthropic model, Claude Opus 5.5) at the direction of Edwin
// West, 2026-09-25. Reviewed by a human before merge.
//
// The tests that the watch's question to a printer it holds unreachable, and a
// startup attempt after an unanswered one, go out on a reopened socket, for
// REQ-RES-009, added by Claude (Anthropic model, Claude Opus 5.5) at the
// direction of Edwin West, 2026-09-25. Reviewed by a human before merge.
//
// The tests of RunPartsAsync, for REQ-LIF-004 and REQ-ADV-021, added by Claude
// (Anthropic model, Claude Opus 5.5) at the direction of Edwin West,
// 2026-10-07: the failure of one part of the running service stops the rest.
// See docs/findings/2026-10-07-a-part-of-the-service-could-fail-and-nothing-stopped.md.
// Reviewed by a human before merge.
//
// ServiceReply's datagram marked as sent to 224.0.0.251, because since
// REQ-RES-012 a lookup ignores a response not shown to have been sent to the
// mDNS group, by Claude (Anthropic model, Claude Opus 5.5) at the direction of
// Edwin West, 2026-10-26. See
// docs/findings/2026-10-26-a-lookup-takes-only-a-multicast-response-from-port-5353.md.
// Reviewed by a human before merge.
//
// ServiceReply sent by unicast to the printer-side address with the question's
// identifier, every resolver given a socket to ask from, and the two reopen
// tests changed so that questions go out on a socket of their own while the
// reopen still replaces the socket on port 5353, by Claude (Anthropic model,
// Claude Opus 5.5) at the direction of Edwin West, 2026-12-15, for
// REQ-RES-014. Reviewed by a human before merge.
//
// Purpose:
//   Verifies decisions ServiceHost makes that can be checked without opening a
//   socket: which interfaces each of its two mDNS sockets joins, how each job's
//   printer lookup is described in the log, and which of the printer's two
//   services supplies capabilities and which supplies the connection endpoint.
//
//   The socket-plan and log-line tests carry no requirement marker, because no
//   requirement row states either decision. The first two guard against the defect recorded
//   in docs/findings/2026-09-14-shared-receive-loop.md: the responder and the
//   resolver reading one socket and taking each other's datagrams. The last two
//   protect the log line whose measurements decide whether the cache that
//   REQ-RES-004 permits is kept.
//
//
//   The REQ-RES-007 tests run the real PrinterResolver against a fake printer
//   that advertises its two services at different hosts, addresses and ports,
//   so an answer taken from the wrong service cannot pass by coincidence.
//
// What these tests do NOT prove:
//   That RunAsync opens its sockets from this plan, logs this line, or calls
//   these two methods. That is established by reading RunAsync and
//   RunRelayAsync, where each is a single call. Nor do they
//   prove the resolver's socket receives the printer's reply while the
//   responder's socket runs beside it; that needs the hardware.
//
// Addresses and names:
//   Invented for the tests. None is taken from the development network.
// -----------------------------------------------------------------------------

using System.Net;
using System.Net.Sockets;
using SecretPrinter.Dns;
using SecretPrinter.Mdns;
using SecretPrinter.Resolution;
using SecretPrinter.Spec;
using SecretPrinter.TestKit;

namespace SecretPrinter.Service.Tests;

internal static class ServiceHostTests
{
    private static readonly MdnsInterface FirstClient =
        new("Client A", IPAddress.Parse("192.168.1.10"), 11, AddressFamily.InterNetwork);

    private static readonly MdnsInterface SecondClient =
        new("Client B", IPAddress.Parse("192.168.3.10"), 13, AddressFamily.InterNetwork);

    private static readonly MdnsInterface Printer =
        new("Printer side", IPAddress.Parse("192.168.2.10"), 12, AddressFamily.InterNetwork);

    private static ResolvedPrinter Answer(DateTimeOffset resolvedAt) =>
        new(
            DnsName.Parse("Example Printer._ipp._tcp.local"),
            DnsName.Parse("example-printer.local"),
            IPAddress.Parse("192.168.2.50"),
            631,
            [],
            resolvedAt,
            120);

    private static readonly DnsName IppInstance = DnsName.Parse("Example Printer._ipp._tcp.local");
    private static readonly DnsName IppsInstance = DnsName.Parse("Example Printer._ipps._tcp.local");

    /// <summary>
    /// A reply naming one service: SRV to <paramref name="host"/> on
    /// <paramref name="port"/>, the TXT strings given, and an A record for the host.
    /// </summary>
    private static MdnsDatagram ServiceReply(
        DnsName instance, string host, ushort port, string address, IReadOnlyList<string> txt, ushort id)
    {
        DnsName hostName = DnsName.Parse(host);

        var builder = new DnsResponseBuilder(id)
            .AddAnswer(new OutgoingRecord(instance, DnsRecordType.Srv, 120, true,
                new SrvPayload(0, 0, port, hostName)));

        if (txt.Count > 0)
        {
            builder.AddAnswer(new OutgoingRecord(instance, DnsRecordType.Txt, 120, true, new TxtPayload(txt)));
        }

        byte[] payload = builder
            .AddAdditional(new OutgoingRecord(hostName, DnsRecordType.A, 120, true,
                new AddressPayload(IPAddress.Parse(address))))
            .Build();

        // Sent by unicast to the printer-side address from port 5353, with the
        // question's identifier, as the printer answers a question asked from
        // another port (RFC 6762 s6.7; REQ-RES-012, REQ-RES-014).
        return new MdnsDatagram(
            payload, new IPEndPoint(IPAddress.Parse(address), 5353), Printer.Index, Printer, Printer.Address);
    }

    /// <summary>
    /// A fake printer network. Its _ipp._tcp service is at ipp-side.local
    /// (192.168.2.50:631, with TXT); its _ipps._tcp service is at
    /// ipps-side.local (192.168.2.51:8443, no TXT). Nothing about the two agrees,
    /// so a test can tell which answered.
    /// </summary>
    private static FakeTransport PrinterNetwork(bool ippsAnswers = true)
    {
        var transport = new FakeTransport(Printer);
        transport.OnSend = sent =>
        {
            DnsName asked = sent.Parsed.Questions[0].Name;

            if (asked.Equals(IppInstance))
            {
                transport.Enqueue(ServiceReply(
                    IppInstance, "ipp-side.local", 631, "192.168.2.50", ["txtvers=1", "rp=ipp/print"], sent.Parsed.Id));
            }
            else if (asked.Equals(IppsInstance) && ippsAnswers)
            {
                transport.Enqueue(ServiceReply(IppsInstance, "ipps-side.local", 8443, "192.168.2.51", [], sent.Parsed.Id));
            }
        };

        return transport;
    }

    [TestCase("At startup, capabilities come from the _ipp answer and the connection from the _ipps answer")]
    [Requirement("REQ-RES-007")]
    public static void Startup_takes_capabilities_from_ipp_and_connection_from_ipps()
    {
        FakeTransport transport = PrinterNetwork();
        using var resolver = new PrinterResolver(new FakeTransport(Printer), _ => transport, Printer);

        PrinterAtStartup found = ServiceHost
            .ResolveAtStartupAsync(resolver, IppInstance, IppsInstance, TimeSpan.FromSeconds(5), CancellationToken.None)
            .GetAwaiter().GetResult();

        Assert.True(found.Capabilities.Instance.Equals(IppInstance), "capabilities must come from the _ipp instance");
        Assert.True(found.Capabilities.TxtStrings.Contains("rp=ipp/print"),
            "the capabilities must carry the _ipp service's TXT record");
        Assert.True(found.Connection.Instance.Equals(IppsInstance), "the connection must come from the _ipps instance");
        Assert.Equal(IPAddress.Parse("192.168.2.51"), found.Connection.Address,
            "the connection address must be the one the _ipps service gave");
        Assert.Equal((ushort)8443, found.Connection.Port, "the connection port must be the one the _ipps service gave");
    }

    [TestCase("The startup lookup fails, naming the _ipps instance, when the printer does not advertise it")]
    [Requirement("REQ-RES-007")]
    public static void Startup_fails_when_ipps_does_not_answer()
    {
        FakeTransport transport = PrinterNetwork(ippsAnswers: false);
        using var resolver = new PrinterResolver(new FakeTransport(Printer), _ => transport, Printer);

        PrinterResolutionException ex = Assert.Throws<PrinterResolutionException>(
            () => _ = ServiceHost
                .ResolveAtStartupAsync(
                    resolver, IppInstance, IppsInstance, TimeSpan.FromMilliseconds(300), CancellationToken.None)
                .GetAwaiter().GetResult(),
            "a printer that does not advertise the configured _ipps instance must fail the lookup, which startup then retries");

        Assert.True(ex.Message.Contains(IppsInstance.ToString(), StringComparison.Ordinal),
            "the failure must name the _ipps instance that did not answer");
    }

    [TestCase("Each connection goes to the address and port the _ipps instance gives")]
    [Requirement("REQ-RES-007")]
    public static void Connection_goes_where_ipps_says()
    {
        FakeTransport transport = PrinterNetwork();
        using var resolver = new PrinterResolver(new FakeTransport(Printer), _ => transport, Printer);
        var log = new CollectingServiceLog();

        // The _ipp answer is resolved first and cached, as at startup, so the
        // connection could only get it wrong by asking for the wrong instance.
        _ = resolver.ResolveAsync(IppInstance, TimeSpan.FromSeconds(5), CancellationToken.None)
                    .GetAwaiter().GetResult();

        IPEndPoint endpoint = ServiceHost
            .LocateConnectionAsync(resolver, IppsInstance, TimeSpan.FromSeconds(5), log, _ => { }, CancellationToken.None)
            .GetAwaiter().GetResult();

        Assert.Equal(new IPEndPoint(IPAddress.Parse("192.168.2.51"), 8443), endpoint,
            "the connection must go to the _ipps service's address and port, not the _ipp service's");
        Assert.True(log.Entries.Any(e => e.Message.Contains(IppsInstance.ToString(), StringComparison.Ordinal)),
            "the lookup must be logged, naming the _ipps instance");
    }

    [TestCase("A job's lookup hands the answer it used to the watch")]
    [Requirement("REQ-RES-008")]
    public static void A_job_lookup_hands_its_answer_over()
    {
        FakeTransport transport = PrinterNetwork();
        using var resolver = new PrinterResolver(new FakeTransport(Printer), _ => transport, Printer);
        var handed = new List<ResolvedPrinter>();

        IPEndPoint endpoint = ServiceHost
            .LocateConnectionAsync(
                resolver, IppsInstance, TimeSpan.FromSeconds(5), new CollectingServiceLog(), handed.Add,
                CancellationToken.None)
            .GetAwaiter().GetResult();

        Assert.Equal(1, handed.Count,
            "a resolution performed because a job arrived must reach the watch, or it cannot reset the schedule");
        Assert.Equal(endpoint, new IPEndPoint(handed[0].Address, handed[0].Port),
            "what reaches the watch must be the answer the job used");
    }

    [TestCase("The watch asks a printer it holds unreachable through a reopened socket, and a reachable one through the same")]
    [Requirement("REQ-RES-009")]
    public static void Watch_reopens_before_asking_an_unreachable_printer()
    {
        // Changed 2026-12-15 by Claude (Anthropic model, Claude Opus 5.5), for
        // REQ-RES-014: the question used to go out on the reopened socket on
        // port 5353; it now goes out on a socket of its own, and the reopen
        // still replaces the socket on port 5353 first.
        var first = new FakeTransport(Printer);
        var reopened = new FakeTransport(Printer);
        var asked = new List<FakeTransport>();
        int opens = 0;

        using var printerSide = new PrinterSide(
            Printer,
            first,
            _ =>
            {
                opens++;
                return reopened;
            },
            _ =>
            {
                FakeTransport socket = PrinterNetwork();
                asked.Add(socket);
                return socket;
            },
            () => (Printer, null),
            new CollectingServiceLog());

        ResolvedPrinter answer = ServiceHost
            .AskForWatchAsync(printerSide, printerHeldReachable: false, IppsInstance, TimeSpan.FromSeconds(5),
                CancellationToken.None)
            .GetAwaiter().GetResult();

        Assert.Equal(1, opens, "a printer held unreachable is asked only after the socket on port 5353 is reopened");
        Assert.Equal(0, first.Sent.Count + reopened.Sent.Count, "nothing is asked on a socket on port 5353");
        Assert.Equal(1, asked.Count, "the question goes out on a socket of its own");
        Assert.Equal(1, asked[0].Sent.Count, "once");
        Assert.Equal(IPAddress.Parse("192.168.2.51"), answer.Address, "and its answer is the one returned");

        _ = ServiceHost
            .AskForWatchAsync(printerSide, printerHeldReachable: true, IppsInstance, TimeSpan.FromSeconds(5),
                CancellationToken.None)
            .GetAwaiter().GetResult();

        Assert.Equal(1, opens, "a printer held reachable is asked without reopening anything");
        Assert.Equal(2, asked.Count,
            "and it is asked on the network, not answered from the cache, as the reconfirmations require");
    }

    [TestCase("A startup attempt after an unanswered one asks through a reopened socket; the first does not")]
    [Requirement("REQ-RES-009")]
    public static void Startup_reopens_before_asking_again()
    {
        // Changed 2026-12-15 by Claude (Anthropic model, Claude Opus 5.5), for
        // REQ-RES-014: the questions used to go out on the socket on port
        // 5353; they now go out on sockets of their own, one for each lookup.
        var first = new FakeTransport(Printer);
        var reopened = new FakeTransport(Printer);
        var asked = new List<(MdnsInterface On, FakeTransport Socket)>();
        int opens = 0;

        using var printerSide = new PrinterSide(
            Printer,
            first,
            _ =>
            {
                opens++;
                return reopened;
            },
            on =>
            {
                FakeTransport socket = PrinterNetwork();
                asked.Add((on, socket));
                return socket;
            },
            () => (Printer, null),
            new CollectingServiceLog());

        _ = ServiceHost
            .AskAtStartupAsync(printerSide, afterUnanswered: false, IppInstance, IppsInstance,
                TimeSpan.FromSeconds(5), CancellationToken.None)
            .GetAwaiter().GetResult();

        Assert.Equal(0, opens, "the first attempt uses the socket on port 5353 that startup opened");
        Assert.Equal(2, asked.Count, "and asks each instance from a socket of its own");

        PrinterAtStartup found = ServiceHost
            .AskAtStartupAsync(printerSide, afterUnanswered: true, IppInstance, IppsInstance,
                TimeSpan.FromSeconds(5), CancellationToken.None)
            .GetAwaiter().GetResult();

        Assert.Equal(1, opens, "an attempt after an unanswered one reopens first");
        Assert.Equal(4, asked.Count, "and asks both instances again, each from a socket of its own");
        Assert.True(asked.All(a => a.On.Equals(Printer)), "every socket on the printer-side interface");
        Assert.Equal(0, first.Sent.Count + reopened.Sent.Count, "nothing is asked on a socket on port 5353");
        Assert.True(found.Connection.Instance.Equals(IppsInstance), "and resolves as before");
    }

    [TestCase("The resolver's socket joins the printer interface, for IPv4 only, and nothing else")]
    public static void Resolver_socket_joins_only_the_printer_interface()
    {
        MdnsSocketPlan plan = ServiceHost.PlanMdnsBindings([FirstClient, SecondClient], Printer);

        Assert.Equal(1, plan.Resolver.Count, "the resolver's socket must join exactly one interface");
        Assert.Equal(
            new MdnsBinding(Printer.Address, JoinIPv6: false),
            plan.Resolver[0],
            "the resolver's socket must join the printer interface, and must not join IPv6 there");
    }

    [TestCase("The responder's socket joins every client interface, with IPv6, and never the printer interface")]
    public static void Responder_socket_joins_every_client_and_not_the_printer()
    {
        MdnsSocketPlan plan = ServiceHost.PlanMdnsBindings([FirstClient, SecondClient], Printer);

        Assert.Equal(2, plan.Responder.Count, "the responder's socket must join each client interface once");
        Assert.Equal(
            new MdnsBinding(FirstClient.Address, JoinIPv6: true),
            plan.Responder[0],
            "the first client interface must be joined for IPv4 and IPv6");
        Assert.Equal(
            new MdnsBinding(SecondClient.Address, JoinIPv6: true),
            plan.Responder[1],
            "the second client interface must be joined for IPv4 and IPv6");
        Assert.False(
            plan.Responder.Any(binding => binding.Address.Equals(Printer.Address)),
            "the responder's socket must not join the printer interface, or it would read the resolver's replies");
    }

    [TestCase("A lookup answered from the cache is described as cached")]
    public static void Lookup_answered_before_it_began_is_cached()
    {
        var started = new DateTimeOffset(2026, 9, 16, 12, 0, 0, TimeSpan.Zero);

        // Obtained thirty seconds before this lookup began, so only the cache
        // could have supplied it.
        string line = ServiceHost.DescribeLookup(Answer(started.AddSeconds(-30)), started, TimeSpan.Zero);

        Assert.Equal(
            "Job: located Example Printer._ipp._tcp.local at 192.168.2.50:631 (cached, 0s).",
            line,
            "an answer older than the lookup must be reported as cached");
    }

    [TestCase("A lookup that had to query is described as queried, with the instance, address, port and duration")]
    public static void Lookup_answered_after_it_began_is_queried()
    {
        var started = new DateTimeOffset(2026, 9, 16, 12, 0, 0, TimeSpan.Zero);
        TimeSpan elapsed = TimeSpan.FromMilliseconds(412);

        string line = ServiceHost.DescribeLookup(Answer(started + elapsed), started, elapsed);

        Assert.Equal(
            "Job: located Example Printer._ipp._tcp.local at 192.168.2.50:631 (queried, 0.412s).",
            line,
            "an answer obtained during the lookup must be reported as queried, with the time it took");
    }

    /// <summary>Collects what the relay logger chose to say.</summary>
    private sealed class RecordingLog : IServiceLog
    {
        public List<string> Lines { get; } = [];

        public void Write(LogLevel level, string message) => Lines.Add($"{level}: {message}");
    }

    [TestCase("The line recording a relayed connection names how the printer connection is encrypted")]
    [Requirement("REQ-OBS-008")]
    public static void Relaying_line_names_the_encryption()
    {
        var log = new RecordingLog();
        var logger = new RelayLogger(log);

        logger.RelayStarted(
            new IPEndPoint(IPAddress.Parse("192.168.1.41"), 49152),
            new IPEndPoint(IPAddress.Parse("192.168.2.50"), 631),
            "TLS 1.2, certificate matched the pinned fingerprint");

        Assert.Equal(1, log.Lines.Count, "one relayed connection beginning is one line");
        Assert.Equal(
            "Information: Job: relaying 192.168.1.41:49152 -> 192.168.2.50:631; "
            + "encryption to printer: TLS 1.2, certificate matched the pinned fingerprint.",
            log.Lines[0],
            "an operator must be able to read from this line alone how the job travelled to the printer");
    }

    // ---- The parts of the running service -------------------------------------

    /// <summary>
    /// A part that runs until it is stopped and then ends without an error, as
    /// the responder's loop, the watch and each relay do.
    /// </summary>
    private static async Task UntilStoppedAsync(CancellationToken stopping)
    {
        try
        {
            await Task.Delay(Timeout.Infinite, stopping).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Stopped, which is how these parts end.
        }
    }

    [TestCase("When one part of the service fails, the others are stopped and the failure is what comes out")]
    [Requirement("REQ-LIF-004")]
    [Requirement("REQ-ADV-021")]
    public static async Task One_failed_part_stops_the_rest()
    {
        using var stopping = new CancellationTokenSource();
        var relay = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var told = new List<Exception>();

        Task responder = UntilStoppedAsync(stopping.Token);
        Task watch = UntilStoppedAsync(stopping.Token);

        Task running = ServiceHost.RunPartsAsync(
            [responder, relay.Task, watch],
            failure =>
            {
                told.Add(failure);
                return stopping.CancelAsync();
            });

        Assert.False(running.IsCompleted, "nothing has failed yet, so the service is still running");

        // As when a relay cannot open its listeners.
        relay.SetException(new SocketException((int)SocketError.AddressNotAvailable));

        SocketException? thrown = null;
        try
        {
            await running.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        }
        catch (SocketException ex)
        {
            thrown = ex;
        }

        Assert.NotNull(thrown,
            "the failure must come out. Under Task.WhenAll, which this replaced, it never did while another "
            + "part was still running");
        Assert.Equal(1, told.Count, "the handler is told once");
        Assert.True(told[0] is SocketException, "and is given what was thrown, not a wrapper around it");
        Assert.True(responder.IsCompleted && watch.IsCompleted,
            "and the other parts have been stopped and waited for, so nothing is left answering queries");
    }

    [TestCase("A part that ends without an error does not stop the others")]
    public static async Task A_part_that_ends_cleanly_stops_nothing()
    {
        using var stopping = new CancellationTokenSource();
        int told = 0;

        // The conflict handler ends by itself once it has dealt with a conflict,
        // and the service goes on, withdrawn.
        Task conflictHandler = Task.CompletedTask;
        Task responder = UntilStoppedAsync(stopping.Token);

        Task running = ServiceHost.RunPartsAsync(
            [conflictHandler, responder],
            _ =>
            {
                told++;
                return Task.CompletedTask;
            });

        await Task.Delay(50).ConfigureAwait(false);

        Assert.False(running.IsCompleted, "one part ending cleanly is not the service ending");
        Assert.Equal(0, told, "and it is not a failure");

        await stopping.CancelAsync().ConfigureAwait(false);
        await running.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);

        Assert.Equal(0, told, "an ordinary stop is not a failure either");
    }

    [TestCase("The first failure is the one that comes out, whatever the other parts do while stopping")]
    [Requirement("REQ-LIF-004")]
    public static async Task The_first_failure_is_the_one_reported()
    {
        using var stopping = new CancellationTokenSource();
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var told = new List<Exception>();

        // A part that fails in its own way when it is stopped.
        async Task FailsWhenStoppedAsync()
        {
            await UntilStoppedAsync(stopping.Token).ConfigureAwait(false);
            throw new IOException("failed on the way out");
        }

        Task running = ServiceHost.RunPartsAsync(
            [FailsWhenStoppedAsync(), first.Task],
            failure =>
            {
                told.Add(failure);
                return stopping.CancelAsync();
            });

        first.SetException(new InvalidOperationException("the first failure"));

        Exception? thrown = null;
        try
        {
            await running.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException)
        {
            thrown = ex;
        }

        Assert.True(thrown is InvalidOperationException,
            $"the first failure is the news, not what followed it; got {thrown?.GetType().Name ?? "nothing"}");
        Assert.Equal(1, told.Count, "and the handler is told of the first failure only");
    }

    // ---- Starting over (REQ-LIF-011) ------------------------------------------
    //
    // Added 2026-12-15 by Claude (Anthropic model, Claude Opus 5.5), with
    // REQ-LIF-011.

    [TestCase("A run that ends asking to start over is run again, with the reason logged; one that ends without asking ends the service")]
    [Requirement("REQ-LIF-011")]
    public static async Task A_start_over_runs_the_service_again()
    {
        var log = new CollectingServiceLog();
        var reasons = new Queue<string?>(["Wi-Fi is not up", "Wi-Fi moved to 192.0.2.43", null]);
        int runs = 0;

        await ServiceHost.RunStartingOverAsync(
                _ =>
                {
                    runs++;
                    return Task.FromResult(reasons.Dequeue());
                },
                log,
                CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(5))
            .ConfigureAwait(false);

        Assert.Equal(3, runs, "run again after each start over, and not after a run that did not ask");
        Assert.True(log.Entries.Any(e => e.Message.Contains("Wi-Fi is not up", StringComparison.Ordinal)),
            "the first reason is logged");
        Assert.True(log.Entries.Any(e => e.Message.Contains("Wi-Fi moved to 192.0.2.43", StringComparison.Ordinal)),
            "and the second");
    }

    [TestCase("A run that ends while the service is stopping is not run again")]
    [Requirement("REQ-LIF-011")]
    public static async Task A_stopping_service_does_not_start_over()
    {
        using var stopping = new CancellationTokenSource();
        int runs = 0;

        await ServiceHost.RunStartingOverAsync(
                async _ =>
                {
                    runs++;
                    await stopping.CancelAsync().ConfigureAwait(false);
                    return "Wi-Fi is not up";
                },
                new CollectingServiceLog(),
                stopping.Token)
            .WaitAsync(TimeSpan.FromSeconds(5))
            .ConfigureAwait(false);

        Assert.Equal(1, runs, "a stop request wins over a start over");
    }

    [TestCase("A run that fails is not run again: the failure comes out, as it did before starting over existed")]
    [Requirement("REQ-LIF-011")]
    [Requirement("REQ-LIF-004")]
    public static async Task A_failed_run_is_not_run_again()
    {
        int runs = 0;
        Exception? thrown = null;

        try
        {
            await ServiceHost.RunStartingOverAsync(
                    _ =>
                    {
                        runs++;
                        throw new InvalidOperationException("a listener could not be opened");
                    },
                    new CollectingServiceLog(),
                    CancellationToken.None)
                .WaitAsync(TimeSpan.FromSeconds(5))
                .ConfigureAwait(false);
        }
        catch (InvalidOperationException ex)
        {
            thrown = ex;
        }

        Assert.Equal(1, runs, "a failure is not a reason to start over (REQ-LIF-004)");
        Assert.True(thrown?.Message == "a listener could not be opened", "and the failure is what comes out");
    }
}
