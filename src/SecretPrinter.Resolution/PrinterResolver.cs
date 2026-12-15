// -----------------------------------------------------------------------------
// PrinterResolver.cs
//
// Written by Claude (Anthropic model, Claude Opus 4.5) at the direction of
// Edwin West, for the SecretPrinter project. Reviewed by a human before merge.
//
// Interface matching widened to compare address family by Claude (Anthropic
// model, Claude Opus 5) at the direction of Edwin West, 2026-09-06. Reviewed
// by a human before merge.
//
// Continuous reading, so that only replies arriving during a lookup are
// considered, added by Claude (Anthropic model, Claude Opus 5) at the direction
// of Edwin West, 2026-09-16. Reviewed by a human before merge.
//
// The timeout message stopped asserting anything about the printer, by Claude
// (Anthropic model, Claude Opus 5) at the direction of Edwin West, 2026-09-19.
// Reviewed by a human before merge. See "On what a timeout entitles us to say"
// below.
//
// Lookups made at the same time share one query, including when it goes
// unanswered, by Claude (Anthropic model, Claude Opus 5.5) at the direction of
// Edwin West, 2026-09-25. Reviewed by a human before merge. See "On sharing one
// query" below.
//
// Purpose:
//   Finds where the real printer currently is, by asking the printer network,
//   at the moment the answer is needed.
//
// Why it works this way:
//   Printers move. During development the target printer was observed at
//   192.168.12.186 and later at 192.168.12.180, within one session, because it
//   is on DHCP like everything else on a home network. Any design that stores
//   the address breaks silently at the next lease renewal - the printer appears
//   in the client's list, and every job fails at TCP connect.
//
//   So the printer is identified by its DNS-SD instance name, which is stable
//   across address changes, and the address is looked up on demand. That is
//   REQ-RES-001 through REQ-RES-003, and it is the reason this class takes an
//   instance name and offers no way to pass an address in.
//
// On caching:
//   REQ-RES-004 permits a cache, bounded by the TTL of the record the answer
//   came from. Caching is exactly the optimisation that quietly reintroduces
//   the stale-address bug, so the bound here is the record's own TTL, taken as
//   the minimum across the records used, and nothing extends it. When a cached
//   entry expires and a fresh lookup fails, the expired value is discarded
//   rather than returned: a stale address that once worked is more dangerous
//   than an honest failure, because it produces a job that vanishes instead of
//   an error somebody can act on (REQ-RES-005).
//
// On reading the transport:
//   Since 2026-09-16 the resolver has a socket of its own rather than sharing
//   the responder's (docs/findings/2026-09-14-shared-receive-loop.md). A socket
//   nobody reads still queues what arrives, so a resolver that read only while
//   looking up could find replies waiting that arrived long before - the
//   printer's answers to other devices' queries, for instance - and take the
//   first one naming our instance as the answer, with its TTL counted from now.
//   That is a remembered address by another route. This was reasoned from the
//   code before the separate socket shipped, not observed. So the transport is read continuously from construction,
//   and a datagram is kept only if a lookup is waiting when it is read;
//   everything else is discarded. A datagram that is already being read at the
//   instant a lookup begins can still reach it. One that sat waiting between
//   lookups cannot.
//
// On what a timeout entitles us to say:
//   Until 2026-09-19 a timeout produced "The printer may be asleep, off, or on
//   a different network." That sentence was measured false thirty-eight times
//   across two evenings, on two different adapters, while the printer was awake
//   and answering probes from this same machine. A timeout is the absence of an
//   answer; it carries no information about the device that did not send one.
//
//   So the resolver now examines the only thing it can examine - its own
//   interface - and says what it found. When the local side accounts for the
//   failure, it says so. When it does not, it says that the reason was not
//   established and names both possibilities, rather than picking the one that
//   blames someone else. See PrinterInterfaceReport.cs.
//
// On sharing one query:
//   REQ-RES-008 says concurrent jobs share one in-flight query rather than
//   issuing one apiece. Until 2026-09-25 lookups were only serialised: a lookup
//   that arrived while another was running waited for it, and then used its
//   answer from the cache - but if that query went unanswered, the waiting
//   lookup asked again and waited out its own timeout. On 2026-09-18 that is
//   how print jobs queued behind one another's failures. See
//   docs/findings/2026-09-25-two-clauses-of-req-res-008-were-never-built.md.
//
//   Now a lookup that arrives while a query for the same instance is running
//   joins it, and every caller receives that query's outcome: its answer, or
//   its failure. The query belongs to all of them, so it runs with the
//   resolver's own lifetime rather than any caller's cancellation token. A
//   caller that is cancelled stops waiting; the query goes on for the others,
//   and ends at its own timeout or when the resolver is disposed. A caller that
//   joins takes the running query's timeout, not the one it passed.
//
//   The resolver listens on behalf of one query at a time, so a lookup for a
//   different instance cannot join and must not run beside it. It waits for the
//   running query to end, whatever its outcome, and then starts its own.
//
//   A query's outcome is handed only to the callers that were waiting on it. It
//   stops being joinable before it is delivered, so a lookup that arrives
//   afterwards asks again rather than receiving an old failure.
//
// Between lookups, the printer's own announcements (REQ-RES-011):
//   Added by Claude (Anthropic model, Claude Opus 5.5) at the direction of
//   Edwin West, 2026-10-22. Reviewed by a human before merge.
//
//   A datagram that arrives while no lookup is waiting is still not a reply to
//   anything this resolver asked, and it is still never taken as a lookup's
//   answer. It is now handed, when the resolver was given one, to a
//   PrinterAnnouncements, which keeps only what the printer multicast on its
//   own, each record with its TTL counted from when it arrived. That is not
//   the "remembered address by another route" above: that was a reply sitting
//   in a socket's queue and taken later with its TTL counted from then, and the
//   reader here takes each datagram as it arrives. On 2026-10-21 the printer
//   was seen to announce itself eight times when it started, as RFC 6762 s8.3
//   says, and this resolver dropped what arrived between its questions, which
//   after a long outage are an hour apart. See
//   docs/findings/2026-10-21-the-printer-announces-itself-when-it-starts.md and
//   docs/findings/2026-10-22-the-service-hears-the-printer-announce-itself.md.
//
//   And a record whose TTL is 0 is a goodbye (RFC 6762 s10.1): it says the
//   record is going away. Until 2026-10-22 a lookup took an SRV or an address
//   record whatever its TTL, so a goodbye arriving while a lookup waited would
//   have been taken as an answer whose lifetime was already over. Read from the
//   code, never seen. A lookup now skips such records.
//
// What a lookup takes, by RFC 6762 s6 (REQ-RES-012):
//   Added by Claude (Anthropic model, Claude Opus 5.5) at the direction of
//   Edwin West, 2026-10-26. Reviewed by a human before merge.
//
//   RFC 6762 s6 says a querier "MUST only accept unicast responses if they
//   answer a recently sent query (e.g., sent within the last two seconds) that
//   explicitly requested unicast responses" and "MUST silently ignore all other
//   unicast responses", and that "Multicast DNS implementations MUST silently
//   ignore any Multicast DNS responses they receive where the source UDP port
//   is not 5353". Until 2026-10-26 a lookup applied neither: it took a response
//   sent by unicast and one from any port, while the printer's announcements,
//   heard between lookups, were already held to both (REQ-RES-011).
//
//   The lookup's questions never set the unicast-response bit, so no unicast
//   response answers one of them. A lookup now takes a datagram only if it was
//   sent to the mDNS group, as the destination address that IP_PKTINFO reports
//   shows (MdnsDatagram.SentToGroup), and came from port 5353; a datagram whose
//   destination is not known is not taken as one sent to the group. Nothing the
//   service sends changes. s6 also says that, apart from three cases none of
//   these questions is, "responses MUST NOT be sent via unicast". On 2026-10-21
//   the printer's answers to the service's questions were heard by a listener
//   on another machine on the printer-side network, which a unicast response to
//   the service's machine would not have reached. See
//   docs/findings/2026-10-26-a-lookup-takes-only-a-multicast-response-from-port-5353.md.
//
// How long an answer is believed (REQ-RES-013):
//   Added by Claude (Anthropic model, Claude Opus 5.5) at the direction of
//   Edwin West, later on 2026-10-26. Reviewed by a human before merge.
//
//   An answer's lifetime decides how long the cache (REQ-RES-004) reuses its
//   address without asking, and when the watch next asks (REQ-RES-008). Until
//   2026-10-26 it was the shortest TTL of the SRV and A records used, however
//   long: a device on the printer-side network that answered one of the
//   service's questions with a TTL of a year would have had its address
//   reused by print jobs, and the printer held reachable, for most of a year
//   before the service asked again. Read from the code; never seen.
//
//   The lifetime is now never more than ResolvedPrinter.LongestBelievedTtl,
//   120 seconds, the TTL RFC 6762 s10 says records like these SHOULD carry.
//   On 2026-10-21 the service's questions to the printer came 96.7 to 98.7
//   seconds apart, each answered at once, which fits 80 to 82% of an answer
//   lifetime of 120 seconds; an answer of 120 seconds is not changed by the
//   cap. Which TTL the printer gives each record on its own was not shown.
//   When the cap cuts a TTL, the answer keeps the TTL received
//   (ResolvedPrinter.CappedFrom), and the startup log line says both. The TXT
//   record's TTL never counted towards the lifetime, and still does not. See
//   docs/findings/2026-10-26-an-answer-is-believed-for-at-most-120-seconds.md.
//
// Asking from a socket of each lookup's own (REQ-RES-014):
//   Added by Claude (Anthropic model, Claude Opus 5.5) at the direction of
//   Edwin West, 2026-12-15. Reviewed by a human before merge.
//
//   Until 2026-12-15 a lookup asked from the socket on port 5353, without the
//   unicast-response bit, and took only an answer sent to the mDNS group
//   ("What a lookup takes", above, as it then read). On 2026-12-15 the printer
//   was behind an access point that does not pass IPv4 multicast to
//   FIOS-STB-01: it answered the probe, which asks from a temporary port and
//   is answered by unicast, and the service never heard an answer. See
//   docs/findings/2026-12-15-behind-the-access-point-the-printer-answered-the-probe-and-not-the-service.md.
//
//   Now each lookup opens a socket of its own on the printer-side interface
//   (askFrom: MdnsQuestionSocket.Open in the service), sets the
//   unicast-response bit on every question and gives them a random identifier
//   other than 0, and reads only that socket. RFC 6762 s6.7 says the printer
//   answers such a question by unicast to its source address and port,
//   repeating the identifier. A lookup takes an answer only from port 5353,
//   from an address on the printer-side network as ClientNetwork.Of works it
//   out (s11), with its identifier (REQ-RES-012 as it now reads). The socket
//   is disposed when the lookup ends, answered or not. The socket on port 5353
//   is still read all the time, and everything on it goes to the printer's
//   announcements (REQ-RES-011); no lookup takes anything from it. So the
//   "remembered address by another route" of "On reading the transport" above
//   cannot happen: a lookup's socket is new, and holds nothing from before.
//   Such answers carry a TTL of 10 seconds (s6.7), so the watch asks about
//   every 8 seconds while the printer is reachable.
// -----------------------------------------------------------------------------

using System.Net;
using System.Net.Sockets;
using SecretPrinter.Dns;
using SecretPrinter.Mdns;
using SecretPrinter.Spec;

namespace SecretPrinter.Resolution;

/// <summary>Where the printer was found, and for how long that answer holds.</summary>
/// <param name="Instance">The DNS-SD instance that was resolved.</param>
/// <param name="Host">The host name the instance's SRV record named.</param>
/// <param name="Address">The address that host resolved to.</param>
/// <param name="Port">The port the SRV record named.</param>
/// <param name="TxtStrings">
/// The instance's TXT entries, carried out so the advertisement can be built
/// from a live observation rather than from anything stored (REQ-ADV-010).
/// </param>
/// <param name="ResolvedAt">When the answer was obtained.</param>
/// <param name="Ttl">
/// How long the answer holds, in seconds: the shortest TTL among the records
/// used, and never more than <see cref="LongestBelievedTtl"/> (REQ-RES-013).
/// </param>
/// <param name="CappedFrom">
/// Set by a lookup when the shortest TTL its records came with was longer than
/// <see cref="LongestBelievedTtl"/>: that TTL, so that what the printer said
/// can still be told from what is believed. Null when a lookup capped nothing.
/// An answer heard without being asked (<see cref="PrinterAnnouncements"/>)
/// holds each record for no longer than the cap and never sets it; those
/// answers are not logged with their lifetime.
/// </param>
public sealed record ResolvedPrinter(
    DnsName Instance,
    DnsName Host,
    IPAddress Address,
    ushort Port,
    IReadOnlyList<string> TxtStrings,
    DateTimeOffset ResolvedAt,
    uint Ttl,
    uint? CappedFrom = null)
{
    /// <summary>
    /// The longest an answer is believed, in seconds, whatever TTL its records
    /// came with (README REQ-RES-013). An answer is made of an SRV record and an
    /// A record, and RFC 6762 s10 says: "As a general rule, the recommended TTL
    /// value for Multicast DNS resource records with a host name as the
    /// resource record's name (e.g., A, AAAA, HINFO) or a host name contained
    /// within the resource record's rdata (e.g., SRV, reverse mapping PTR
    /// record) SHOULD be 120 seconds."
    /// </summary>
    public const uint LongestBelievedTtl = 120;

    public DateTimeOffset ExpiresAt => ResolvedAt + TimeSpan.FromSeconds(Ttl);

    public bool IsFreshAt(DateTimeOffset now) => now < ExpiresAt;

    /// <summary>
    /// The answer in one line, as the startup log prints it. A lifetime that
    /// was capped is given with the TTL the records came with, so the cap is
    /// never shown as the TTL the printer sent.
    /// </summary>
    public override string ToString() =>
        $"{Instance} at {Address}:{Port} (host {Host}, TTL {Ttl}s"
        + (CappedFrom is { } received ? $", capped from {received}s)" : ")");
}

/// <summary>Thrown when the printer could not be located. Never swallowed.</summary>
public sealed class PrinterResolutionException(string message) : Exception(message);

/// <summary>Locates the printer on the printer-side network, on demand.</summary>
public sealed class PrinterResolver : IDisposable
{
    private readonly IMdnsTransport _hearing;
    private readonly Func<MdnsInterface, IMdnsTransport> _askFrom;
    private readonly MdnsInterface _printerInterface;
    private readonly IPNetwork _printerNetwork;
    private readonly TimeProvider _clock;
    private readonly IInterfaceInventory _inventory;
    private readonly PrinterAnnouncements? _announcements;
    private readonly CancellationTokenSource _readerLifetime = new();
    private readonly CancellationToken _lifetime;
    private readonly Task _reader;

    // Cancelled when the reader stops, so that a lookup waiting at that moment
    // ends with the reader's reason rather than waiting out its timeout.
    private readonly CancellationTokenSource _readerStoppedSignal = new();

    // Guards _cached, _inFlight and _disposed. Never held across an await.
    private readonly object _sync = new();

    private ResolvedPrinter? _cached;

    // The query now running, which lookups for the same instance join, or null
    // when none is running. See "On sharing one query" above.
    private SharedLookup? _inFlight;

    // Why the reader loop stopped, if it has. A lookup that starts after this is
    // set fails at once with the reason, rather than waiting out its timeout.
    private string? _readerStopped;

    private bool _disposed;

    /// <param name="listening">
    /// The socket on port 5353, joined to the mDNS group on the printer-side
    /// interface. It is read for as long as the resolver exists, only to hear
    /// the printer's own records (REQ-RES-011); nothing is sent on it.
    /// </param>
    /// <param name="askFrom">
    /// Opens a socket to ask one lookup's questions from, on the interface
    /// given: in the service, <see cref="MdnsQuestionSocket.Open"/>. Called once
    /// for each lookup, and what it returns is disposed when the lookup ends
    /// (REQ-RES-014).
    /// </param>
    /// <param name="printerInterface">
    /// The interface facing the printer. Queries are sent only here, and
    /// replies arriving anywhere else are ignored.
    /// </param>
    /// <param name="clock">
    /// Supplied so cache expiry can be tested without waiting. Defaults to the
    /// system clock.
    /// </param>
    /// <param name="inventory">
    /// Where the printer-side interface is examined when a lookup times out.
    /// Supplied so that every interface state can be tested on a machine which
    /// has none of them. Defaults to the adapters actually present.
    /// </param>
    /// <param name="announcements">
    /// Given every datagram that arrives on <paramref name="listening"/>, so
    /// that the printer can be heard when it speaks without being asked
    /// (REQ-RES-011). Without one, such datagrams are dropped.
    /// </param>
    [Requirement("REQ-RES-014",
        "Takes the socket on port 5353 only to hear the printer, and a way to open a socket of each lookup's own "
        + "to ask from.")]
    public PrinterResolver(
        IMdnsTransport listening,
        Func<MdnsInterface, IMdnsTransport> askFrom,
        MdnsInterface printerInterface,
        TimeProvider? clock = null,
        IInterfaceInventory? inventory = null,
        PrinterAnnouncements? announcements = null)
    {
        ArgumentNullException.ThrowIfNull(listening);
        ArgumentNullException.ThrowIfNull(askFrom);
        ArgumentNullException.ThrowIfNull(printerInterface);

        // Matches() rather than an index comparison: the transport's interface
        // list can now hold one adapter twice, once per address family, and the
        // two families number indexes separately. An index-only test could
        // accept an IPv6 entry as proof that the IPv4 printer interface is held.
        if (!listening.Interfaces.Any(i => i.Matches(printerInterface)))
        {
            throw new ArgumentException(
                $"Interface {printerInterface} is not held by the transport. The printer could not be heard on it.",
                nameof(printerInterface));
        }

        _hearing = listening;
        _askFrom = askFrom;
        _printerInterface = printerInterface;
        _printerNetwork = ClientNetwork.Of(printerInterface.Address);
        _clock = clock ?? TimeProvider.System;
        _inventory = inventory ?? SystemInterfaceInventory.Instance;
        _announcements = announcements;

        // Captured once. A query that is running when the resolver is disposed
        // is ended through this token; reading Token from the source after it
        // has been disposed would throw.
        _lifetime = _readerLifetime.Token;

        // Started last, once nothing above can throw.
        _reader = Task.Run(() => ReadContinuouslyAsync(_lifetime));
    }

    /// <summary>The cached answer, if any. Exposed for logging and tests.</summary>
    public ResolvedPrinter? Cached => _cached;

    /// <summary>
    /// Resolves the printer, using a cached answer only while it is still
    /// within the TTL it was given.
    /// </summary>
    /// <remarks>
    /// A lookup made while a query for the same instance is running joins that
    /// query and receives its outcome, answer or failure, with that query's
    /// timeout. Cancelling <paramref name="cancellationToken"/> stops this
    /// caller's wait only; the query goes on for any other caller waiting on it.
    /// See "On sharing one query" at the top of this file.
    /// </remarks>
    /// <exception cref="PrinterResolutionException">
    /// No usable answer arrived before the timeout. The caller must fail the
    /// print job; there is deliberately no fallback.
    /// </exception>
    [Requirement("REQ-RES-001",
        "Queries the printer network by mDNS at the moment the address is needed, rather than reading a stored one.")]
    [Requirement("REQ-RES-002",
        "Takes only an instance name. There is no parameter, field or configuration path by which an address could be supplied instead.")]
    [Requirement("REQ-RES-003",
        "Identifies the printer by DNS-SD instance name, which survives the DHCP address changes that were observed on the real device.")]
    [Requirement("REQ-RES-004",
        "Reuses a cached answer only while the clock is before the expiry derived from the shortest record TTL received.")]
    [Requirement("REQ-RES-005",
        "On failure, throws with a specific message and discards any expired cache entry rather than returning a stale address.")]
    public async Task<ResolvedPrinter> ResolveAsync(
        DnsName instance, TimeSpan timeout, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(instance);

        if (timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout), "Resolution timeout must be positive.");
        }

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            SharedLookup? started = null;
            SharedLookup? joined = null;
            SharedLookup? ahead = null;

            lock (_sync)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);

                if (_cached is { } cached && cached.Instance.Equals(instance) && cached.IsFreshAt(_clock.GetUtcNow()))
                {
                    return cached;
                }

                if (_inFlight is null)
                {
                    // An expired entry is dropped before the lookup, so a failure
                    // below cannot silently fall back to it.
                    _cached = null;
                    started = new SharedLookup(instance, timeout);
                    _inFlight = started;
                }
                else if (_inFlight.Instance.Equals(instance))
                {
                    joined = _inFlight;
                }
                else
                {
                    ahead = _inFlight;
                }
            }

            if (ahead is not null)
            {
                await WaitForTurnAsync(ahead, cancellationToken).ConfigureAwait(false);
                continue;
            }

            if (started is not null)
            {
                // Not awaited here. The query belongs to every caller that joins
                // it, so this caller waits on its outcome like the others.
                _ = RunAsync(started);
            }

            SharedLookup lookup = started ?? joined!;
            return await lookup.Outcome.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Discards any cached answer, forcing the next resolution to query.</summary>
    public void Invalidate()
    {
        lock (_sync)
        {
            _cached = null;
        }
    }

    /// <summary>
    /// Stops reading the socket on port 5353 and ends any query that is running, whose
    /// callers then receive its failure. New lookups are refused. The transport
    /// is not disposed here: this class was handed it and does not own it.
    /// </summary>
    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _cached = null;
        }

        _readerLifetime.Cancel();

        // The reader stops as soon as its pending read observes the
        // cancellation. The wait is bounded so a transport that ignores
        // cancellation cannot hang shutdown; if it does not stop in time, the
        // token source is left for the garbage collector rather than disposed
        // under a read that may still be using it.
        bool stopped = _reader.Wait(TimeSpan.FromSeconds(2));
        if (stopped)
        {
            _readerLifetime.Dispose();
            _readerStoppedSignal.Dispose();
        }
    }

    /// <summary>
    /// Runs one query on behalf of every caller that joins it, and hands its
    /// outcome to them. Never throws: every outcome, failure included, is
    /// delivered through <see cref="SharedLookup.Outcome"/>.
    /// </summary>
    private async Task RunAsync(SharedLookup lookup)
    {
        ResolvedPrinter? resolved = null;
        Exception? failure = null;

        try
        {
            resolved = await QueryAsync(lookup.Instance, lookup.Timeout, _lifetime).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Not handled here: delivered below to every caller waiting on this
            // query, exactly as it would have reached a single caller.
            failure = ex;
        }

        lock (_sync)
        {
            if (resolved is not null)
            {
                _cached = resolved;
            }

            _inFlight = null;
        }

        // Delivered only after the query has stopped being joinable, so a
        // lookup that arrives from here on asks again rather than being handed
        // this outcome.
        if (failure is null)
        {
            lookup.Outcome.SetResult(resolved!);
        }
        else
        {
            lookup.Outcome.SetException(failure);
        }
    }

    /// <summary>
    /// Waits for a query for another instance to end. Its outcome belongs to
    /// the callers who asked for that instance, so it is not reported here;
    /// only this caller's own cancellation is.
    /// </summary>
    private static async Task WaitForTurnAsync(SharedLookup ahead, CancellationToken cancellationToken)
    {
        try
        {
            await ahead.Outcome.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            // That query failed. It was not this caller's question.
        }
    }

    /// <summary>
    /// Reads the socket on port 5353 for as long as the resolver exists,
    /// passing each datagram to the printer's announcements if there are any to
    /// pass it to. No lookup takes anything from it: a lookup's answer reaches
    /// the socket the lookup asked from (REQ-RES-014).
    /// </summary>
    [Requirement("REQ-RES-011",
        "Hands every datagram that arrives on the socket on port 5353 to the printer's announcements, and never to "
        + "a lookup, whose answer comes to the socket it asked from.")]
    private async Task ReadContinuouslyAsync(CancellationToken lifetime)
    {
        while (true)
        {
            MdnsDatagram datagram;
            try
            {
                datagram = await _hearing.ReceiveAsync(lifetime).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
            {
                StopReading("the resolver was disposed");
                return;
            }
            catch (SocketException)
            {
                // Transient network trouble, handled as the responder handles
                // it: one lost datagram is not a reason to stop.
                continue;
            }
            catch (Exception ex)
            {
                // Anything else - the transport disposed under us, for one - is
                // not transient. Stop, and make lookups say why.
                StopReading($"reading {_printerInterface} failed: {ex.Message}");
                return;
            }

            try
            {
                _announcements?.Hear(datagram, _printerInterface);
            }
            catch (Exception ex)
            {
                // Not handled here. Hear rejects what it cannot use without
                // throwing, and the service's callback only queues, so this is a
                // fault, not traffic: stop, and make lookups say why.
                StopReading($"hearing the printer between lookups on {_printerInterface} failed: {ex.Message}");
                return;
            }
        }
    }

    private void StopReading(string reason)
    {
        Volatile.Write(ref _readerStopped, reason);
        _readerStoppedSignal.Cancel();
    }

    /// <summary>
    /// Opens a socket to ask from, asks, and closes the socket whatever the
    /// outcome.
    /// </summary>
    [Requirement("REQ-RES-014",
        "Opens a socket of the lookup's own on the printer-side interface for each lookup, asks from it, and "
        + "disposes it when the lookup ends, answered or not; a socket that cannot be opened fails the lookup with "
        + "the reason.")]
    private async Task<ResolvedPrinter> QueryAsync(
        DnsName instance, TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (Volatile.Read(ref _readerStopped) is { } stopped)
        {
            throw ReaderStopped(instance, stopped);
        }

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, _readerStoppedSignal.Token);
        deadline.CancelAfter(timeout);

        IMdnsTransport asking;
        try
        {
            asking = _askFrom(_printerInterface);
        }
        catch (Exception ex)
        {
            throw new PrinterResolutionException(
                $"'{instance}' could not be asked on {_printerInterface}: a socket to ask from could not be "
                + $"opened ({ex.GetType().Name}: {ex.Message}). The printer was not reached, and nothing is "
                + "claimed about it. No address is assumed.");
        }

        try
        {
            return await ReceiveAnswerAsync(instance, timeout, asking, deadline.Token, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested
                                                 && Volatile.Read(ref _readerStopped) is not null)
        {
            throw ReaderStopped(instance, Volatile.Read(ref _readerStopped)!, during: true);
        }
        finally
        {
            (asking as IDisposable)?.Dispose();
        }
    }

    private static PrinterResolutionException ReaderStopped(DnsName instance, string reason, bool during = false) =>
        new(during
            ? $"'{instance}' cannot be resolved: the resolver stopped reading during the lookup, because {reason}. "
              + "No address is assumed."
            : $"'{instance}' cannot be resolved: the resolver has stopped reading, because {reason}. "
              + "No address is assumed.");

    [Requirement("REQ-RES-006",
        "Sends the query out of the printer-side interface only, and ignores replies that arrived on any other.")]
    [Requirement("REQ-RES-012",
        "Takes an answer only from a response that reached the lookup's own socket while it waited, from UDP port "
        + "5353, from an address in the printer-side network, carrying the identifier of the lookup's query.")]
    [Requirement("REQ-RES-013",
        "Gives the answer the shortest TTL of the SRV and A records used, but never more than 120 seconds, and keeps "
        + "the TTL received when it was longer.")]
    [Requirement("REQ-RES-014",
        "Sets the unicast-response bit on every question, the host's included, and sends them to the mDNS group out "
        + "of the printer-side interface.")]
    private async Task<ResolvedPrinter> ReceiveAnswerAsync(
        DnsName instance,
        TimeSpan timeout,
        IMdnsTransport asking,
        CancellationToken deadline,
        CancellationToken cancellationToken)
    {
        // An identifier other than 0, so that the printer's answer, which
        // repeats it (RFC 6762 s6.7), can be told from any other.
        ushort id = (ushort)Random.Shared.Next(1, ushort.MaxValue + 1);

        byte[] query = new DnsQueryBuilder(id)
            .AddQuestion(instance, DnsRecordType.Srv, requestUnicastResponse: true)
            .AddQuestion(instance, DnsRecordType.Txt, requestUnicastResponse: true)
            .Build();

        await asking.SendMulticastAsync(query, _printerInterface, deadline).ConfigureAwait(false);

        DnsName? host = null;
        ushort port = 0;
        IPAddress? address = null;
        IReadOnlyList<string>? txt = null;
        uint ttl = uint.MaxValue;
        bool askedForAddress = false;

        while (true)
        {
            MdnsDatagram datagram;
            try
            {
                datagram = await asking.ReceiveAsync(deadline).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested
                                                     && Volatile.Read(ref _readerStopped) is null)
            {
                // Nothing arrived. Before saying anything, look at the one side
                // of this that can actually be looked at.
                PrinterInterfaceReport local = PrinterInterfaceInspector.Inspect(_printerInterface, _inventory);

                throw new PrinterResolutionException(local.LocalFaultFound
                    ? $"'{instance}' could not be asked on {_printerInterface}: {local.Description} "
                      + "The printer was not reached, and nothing is claimed about it. No address is assumed."
                    : $"'{instance}' did not answer within {timeout.TotalSeconds:0.#}s on "
                      + $"{_printerInterface}. Nothing wrong was found locally: {local.Description} "
                      + "Why no answer arrived was not established - the printer may not have answered, "
                      + "or this host may no longer be receiving on this interface. "
                      + "No address is assumed.");
            }
            catch (SocketException)
            {
                // Transient: on Windows an ICMP message about an earlier send
                // can surface on the next receive. One is not a reason to stop.
                continue;
            }

            // Replies from any other interface are not about our printer.
            if (datagram.InterfaceIndex != _printerInterface.Index)
            {
                continue;
            }

            // RFC 6762 s6 (REQ-RES-012): a response from a port other than 5353
            // is silently ignored; s11: its source should be on the local link.
            if (datagram.Source.Port != MdnsSocket.MdnsPort || !_printerNetwork.Contains(datagram.Source.Address))
            {
                continue;
            }

            DnsMessage message;
            try
            {
                message = DnsMessage.Parse(datagram.Payload, datagram.Payload.Length);
            }
            catch (InvalidDataException)
            {
                continue;
            }

            // s6.7: the answer to a question from another port repeats its
            // identifier, so a response that does not answers something else.
            if (!message.IsResponse || message.Id != id)
            {
                continue;
            }

            foreach (DnsRecord record in message.AllRecords)
            {
                // A record whose TTL is 0 is a goodbye (RFC 6762 s10.1): it is
                // going away, so it is no answer (REQ-RES-011).
                if (record.Ttl == 0)
                {
                    continue;
                }

                switch (record.Type)
                {
                    case DnsRecordType.Srv when record.Name.Equals(instance) && record.SrvTarget is { } target:
                        host = target;
                        port = record.SrvPort;
                        ttl = Math.Min(ttl, record.Ttl);
                        break;

                    case DnsRecordType.Txt when record.Name.Equals(instance) && record.TxtStrings is { } strings:
                        txt = strings;
                        break;

                    case DnsRecordType.A when host is not null && record.Name.Equals(host)
                                              && record.Address is { } found:
                        address = found;
                        ttl = Math.Min(ttl, record.Ttl);
                        break;
                }
            }

            if (host is not null && address is not null)
            {
                // Believed for the shortest TTL received, but never for longer
                // than LongestBelievedTtl; a TTL that was cut is kept, so the
                // log can say what the records said (REQ-RES-013).
                uint received = ttl == uint.MaxValue ? 0 : ttl;
                uint believed = Math.Min(received, ResolvedPrinter.LongestBelievedTtl);

                return new ResolvedPrinter(
                    instance, host, address, port, txt ?? [], _clock.GetUtcNow(),
                    believed, received > believed ? received : null);
            }

            // The SRV arrived without an address alongside it. Ask for the host
            // directly, once, from the same socket and with the same
            // identifier, rather than waiting for something that may never come.
            if (host is not null && !askedForAddress)
            {
                askedForAddress = true;

                byte[] addressQuery = new DnsQueryBuilder(id)
                    .AddQuestion(host, DnsRecordType.A, requestUnicastResponse: true)
                    .Build();

                await asking.SendMulticastAsync(addressQuery, _printerInterface, deadline).ConfigureAwait(false);
            }
        }
    }

    /// <summary>One query, and the outcome every caller waiting on it receives.</summary>
    private sealed class SharedLookup
    {
        public SharedLookup(DnsName instance, TimeSpan timeout)
        {
            Instance = instance;
            Timeout = timeout;

            // If every caller stops waiting before the query ends, nobody reads
            // its failure. Observing it here keeps that from being reported
            // later as an unobserved task exception. It changes nothing a
            // waiting caller sees.
            _ = Outcome.Task.ContinueWith(
                static finished => _ = finished.Exception,
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        public DnsName Instance { get; }

        public TimeSpan Timeout { get; }

        // Continuations run asynchronously, so completing this never runs a
        // waiting caller's code on the thread that ran the query.
        public TaskCompletionSource<ResolvedPrinter> Outcome { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
