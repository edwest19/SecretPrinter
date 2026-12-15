// -----------------------------------------------------------------------------
// MdnsQuestionSocket.cs
//
// Written by Claude (Anthropic model, Claude Opus 5.5) at the direction of
// Edwin West, 2026-12-15, for the SecretPrinter project, for REQ-RES-014.
// Reviewed by a human before merge.
//
// A stub, added with the failing tests for REQ-RES-014 so that they build.
// Every member throws. It is replaced when REQ-RES-014 is built.
// -----------------------------------------------------------------------------

using System.Net;

namespace SecretPrinter.Mdns;

/// <summary>
/// A socket the service asks the printer one lookup's questions from: bound to
/// the printer-side address on a port the operating system chooses, joined to
/// no group, so that the printer answers by unicast (RFC 6762 s6.7).
/// </summary>
public sealed class MdnsQuestionSocket : IMdnsTransport, IDisposable
{
    private MdnsQuestionSocket()
    {
    }

    /// <summary>Opens a socket to ask from, on the printer-side interface given.</summary>
    public static MdnsQuestionSocket Open(MdnsInterface printerSide) =>
        throw new NotImplementedException("REQ-RES-014 is not built yet.");

    /// <inheritdoc />
    public IReadOnlyList<MdnsInterface> Interfaces => throw new NotImplementedException();

    /// <summary>The socket options in effect, read back from the operating system.</summary>
    public MdnsSocketConfiguration ReadBackConfiguration() => throw new NotImplementedException();

    /// <inheritdoc />
    public Task<MdnsDatagram> ReceiveAsync(CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    /// <inheritdoc />
    public Task SendMulticastAsync(ReadOnlyMemory<byte> payload, MdnsInterface via, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    /// <inheritdoc />
    public Task SendUnicastAsync(
        ReadOnlyMemory<byte> payload, IPEndPoint destination, MdnsInterface via, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
