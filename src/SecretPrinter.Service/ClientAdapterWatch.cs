// -----------------------------------------------------------------------------
// ClientAdapterWatch.cs  (SecretPrinter.Service)
//
// Written by Claude (Anthropic model, Claude Opus 5.5) at the direction of
// Edwin West, 2026-12-15, for the SecretPrinter project, for REQ-LIF-011.
// Reviewed by a human before merge.
//
// Purpose:
//   Examines each client-side adapter every five seconds and says when the
//   service must start over: an adapter no longer usable, or usable with
//   another IPv4 address or index, or holding another set of preferred IPv6
//   link-local addresses than the service published (REQ-LIF-011).
//
// Why it exists:
//   Until 2026-12-15 the client-side addresses were read once, at startup, and
//   nothing watched them. On FIOS-STB-01 the client side had been Ethernet. On
//   2026-12-15 Edwin West decided to connect the printer to the client network
//   by cable and make the machine's Wi-Fi the client side, and a Wi-Fi drops
//   (docs/findings/2026-09-20-the-wlan-drops-and-nothing-retries.md). A service
//   that went on advertising addresses it no longer held, with its sockets
//   joined on an adapter that had gone and come back, would offer a printer
//   nobody could reach until someone restarted it. See
//   docs/findings/2026-12-15-the-printer-stopped-answering-while-its-network-answered.md.
//
// What it does:
//   Every CheckInterval, the five seconds the startup wait uses, it examines
//   each client-side adapter by the startup wait's rule (StartupWait.Examine,
//   REQ-LIF-008), and for a usable one reads its preferred link-local
//   addresses. The first difference from what the service is offering on ends
//   the watch: it logs one line naming the adapter and what changed, and
//   returns that line, and ServiceHost starts over. The order of link-local
//   addresses is not a difference.
//
// What it does not do:
//   It does not start over itself, connect an adapter or change anything on
//   the machine (REQ-SEC-007). A change shorter than CheckInterval can fall
//   between two examinations and not be seen. A failed examination, or a
//   failed read of the link-local addresses, says nothing about the adapter:
//   it is logged when it begins, when it changes, and when it comes back after
//   an examination that worked, and is taken for no change.
// -----------------------------------------------------------------------------

using System.Net;
using SecretPrinter.Mdns;
using SecretPrinter.Spec;

namespace SecretPrinter.Service;

/// <summary>A client-side interface as the service offers on it.</summary>
/// <param name="Interface">The IPv4 entry: adapter name, address and index.</param>
/// <param name="LinkLocal">The preferred IPv6 link-local addresses published for it.</param>
public sealed record ClientSideState(MdnsInterface Interface, IReadOnlyList<IPAddress> LinkLocal);

/// <summary>
/// Examines the client-side adapters at a fixed interval and says when the
/// service must start over.
/// </summary>
public sealed class ClientAdapterWatch
{
    private readonly IReadOnlyList<ClientSideState> _offered;
    private readonly Func<string, (MdnsInterface? Usable, string? Reason)> _examine;
    private readonly Func<MdnsInterface, IReadOnlyList<IPAddress>> _readLinkLocal;
    private readonly IServiceLog _log;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    // The failure last logged, so that one that repeats is logged once. Cleared
    // by a round of examinations that all worked, so that a failure that comes
    // back is logged again.
    private string? _reportedFailure;

    /// <summary>How often the adapters are examined: the interval the startup wait uses.</summary>
    public static TimeSpan CheckInterval => StartupWait.AdapterCheckInterval;

    /// <param name="atStart">Each client-side interface as the service is offering on it.</param>
    /// <param name="examine">
    /// Examines an adapter by name. In the service this is
    /// <see cref="StartupWait.Examine"/>, the rule of REQ-LIF-008.
    /// </param>
    /// <param name="readLinkLocal">Reads the preferred IPv6 link-local addresses of a usable adapter.</param>
    /// <param name="log">Where the reason for a start over, and a failed examination, are recorded.</param>
    /// <param name="delay">How the loop waits; supplied so tests need not sleep.</param>
    public ClientAdapterWatch(
        IReadOnlyList<ClientSideState> atStart,
        Func<string, (MdnsInterface? Usable, string? Reason)> examine,
        Func<MdnsInterface, IReadOnlyList<IPAddress>> readLinkLocal,
        IServiceLog log,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        ArgumentNullException.ThrowIfNull(atStart);
        ArgumentNullException.ThrowIfNull(examine);
        ArgumentNullException.ThrowIfNull(readLinkLocal);
        ArgumentNullException.ThrowIfNull(log);

        _offered = atStart;
        _examine = examine;
        _readLinkLocal = readLinkLocal;
        _log = log;
        _delay = delay ?? ((wait, token) => Task.Delay(wait, token));
    }

    /// <summary>
    /// Examines every <see cref="CheckInterval"/> until a start over is needed,
    /// and returns why; returns null when cancelled.
    /// </summary>
    [Requirement("REQ-LIF-011",
        "Examines every client-side adapter every five seconds, the startup wait's interval, from the end of startup until a start over is needed or the service stops.")]
    public async Task<string?> WatchAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await _delay(CheckInterval, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return null;
            }

            string? reason = CheckOnce();
            if (reason is not null)
            {
                return reason;
            }
        }

        return null;
    }

    /// <summary>Examines every adapter once; returns why a start over is needed, or null.</summary>
    [Requirement("REQ-LIF-011",
        "Says a start over is needed, in one logged line naming the adapter and what changed, when a client-side adapter is not usable, is usable on another IPv4 address or index, or holds another set of preferred link-local addresses; says nothing while every adapter stays as offered on; and takes a failed examination for no change, logging it when it begins, changes or comes back.")]
    public string? CheckOnce()
    {
        bool allWorked = true;

        foreach (ClientSideState offered in _offered)
        {
            string name = offered.Interface.Name;
            string? reason;

            try
            {
                reason = Compare(offered);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                allWorked = false;
                string failure = $"{name}: {ex.GetType().Name}: {ex.Message}";
                if (!string.Equals(failure, _reportedFailure, StringComparison.Ordinal))
                {
                    _reportedFailure = failure;
                    _log.Warn(
                        $"Could not examine the client-side interface {LogLine.Sentence(failure)} "
                        + "Nothing is started over for it. This is logged again only if the failure changes, "
                        + "or ends and comes back.");
                }

                continue;
            }

            if (reason is not null)
            {
                _log.Warn(
                    $"{reason} Starting over: everything offered on the client side is withdrawn, and the "
                    + "service starts again as at startup (REQ-LIF-011).");
                return reason;
            }
        }

        if (allWorked)
        {
            _reportedFailure = null;
        }

        return null;
    }

    /// <summary>What differs between the adapter now and as offered on, or null.</summary>
    private string? Compare(ClientSideState offered)
    {
        MdnsInterface was = offered.Interface;
        (MdnsInterface? usable, string? why) = _examine(was.Name);

        if (usable is null)
        {
            return $"The client-side interface '{was.Name}' is no longer usable: {LogLine.Sentence(why ?? "no reason was given")}";
        }

        if (!usable.Address.Equals(was.Address) || usable.Index != was.Index)
        {
            return $"The client-side interface '{was.Name}' is now {usable.Address} (index {usable.Index}); "
                   + $"the service was offering on {was.Address} (index {was.Index}).";
        }

        IReadOnlyList<IPAddress> now = _readLinkLocal(usable);
        if (!new HashSet<IPAddress>(now).SetEquals(offered.LinkLocal))
        {
            return $"The client-side interface '{was.Name}' now holds the link-local address(es) "
                   + $"{Describe(now)}; the service published {Describe(offered.LinkLocal)}.";
        }

        return null;
    }

    private static string Describe(IReadOnlyList<IPAddress> addresses) =>
        addresses.Count == 0 ? "none" : string.Join(", ", addresses);
}
