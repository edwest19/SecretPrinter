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
// State of this file:
//   A stub, added with the failing tests for REQ-LIF-011 so that they build.
//   Every member throws. It is replaced when REQ-LIF-011 is built.
// -----------------------------------------------------------------------------

using System.Net;
using SecretPrinter.Mdns;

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
    /// <summary>How often the adapters are examined: the interval the startup wait uses.</summary>
    public static TimeSpan CheckInterval => StartupWait.AdapterCheckInterval;

    /// <param name="atStart">Each client-side interface as the service is offering on it.</param>
    /// <param name="examine">Examines an adapter by name, by the rule of REQ-LIF-008.</param>
    /// <param name="readLinkLocal">Reads the preferred IPv6 link-local addresses of a usable adapter.</param>
    /// <param name="log">Where the reason for a start over, and a failed examination, are recorded.</param>
    /// <param name="delay">How the loop waits; supplied so tests need not sleep.</param>
    public ClientAdapterWatch(
        IReadOnlyList<ClientSideState> atStart,
        Func<string, (MdnsInterface? Usable, string? Reason)> examine,
        Func<MdnsInterface, IReadOnlyList<IPAddress>> readLinkLocal,
        IServiceLog log,
        Func<TimeSpan, CancellationToken, Task>? delay = null) =>
        throw new NotImplementedException("REQ-LIF-011 is not built yet.");

    /// <summary>
    /// Examines every <see cref="CheckInterval"/> until a start over is needed,
    /// and returns why; returns null when cancelled.
    /// </summary>
    public Task<string?> WatchAsync(CancellationToken cancellationToken) =>
        throw new NotImplementedException("REQ-LIF-011 is not built yet.");

    /// <summary>Examines every adapter once; returns why a start over is needed, or null.</summary>
    public string? CheckOnce() =>
        throw new NotImplementedException("REQ-LIF-011 is not built yet.");
}
