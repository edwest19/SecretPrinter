// -----------------------------------------------------------------------------
// MdnsQuestionSocket.cs
//
// Written by Claude (Anthropic model, Claude Opus 5.5) at the direction of
// Edwin West, 2026-12-15, for the SecretPrinter project, for REQ-RES-014.
// Reviewed by a human before merge.
//
// Purpose:
//   The socket one lookup asks the printer from. It is bound to the
//   printer-side adapter's IPv4 address on a port the operating system
//   chooses, never 5353, and joins no multicast group. It sends only to
//   224.0.0.251:5353, out of that adapter, with TTL 255 (RFC 6762 s11). A
//   question from a port other than 5353 is answered by unicast, to the
//   question's source address and port (RFC 6762 s6.7), so the answer comes
//   back to this socket and nowhere else.
//
// Why:
//   On 2026-12-15 the printer was behind an access point that does not pass
//   IPv4 multicast to FIOS-STB-01. The probe, which asks this way, was
//   answered; the service, which asked from port 5353 and waited for a
//   multicast answer, was not. See
//   docs/findings/2026-12-15-behind-the-access-point-the-printer-answered-the-probe-and-not-the-service.md.
//
// What it does not do:
//   It holds IPv4 only; the printer is asked over IPv4 (REQ-RES-006). It does
//   not send by unicast: SendUnicastAsync throws. A lookup opens one and
//   disposes it when the lookup ends (PrinterResolver).
// -----------------------------------------------------------------------------

using System.Net;
using System.Net.Sockets;
using SecretPrinter.Spec;

namespace SecretPrinter.Mdns;

/// <summary>
/// A socket the service asks the printer one lookup's questions from: bound to
/// the printer-side address on a port the operating system chooses, joined to
/// no group, so that the printer answers by unicast (RFC 6762 s6.7).
/// </summary>
public sealed class MdnsQuestionSocket : IMdnsTransport, IDisposable
{
    // Windows reports an ICMP port-unreachable for an earlier send as a
    // ConnectionReset on the next receive of a UDP socket unless this is
    // turned off. SIO_UDP_CONNRESET, from mstcpip.h.
    private const int SioUdpConnReset = unchecked((int)0x9800000C);

    private readonly Socket _socket;
    private readonly MdnsInterface _on;
    private readonly byte[] _buffer = new byte[9000];
    private readonly SemaphoreSlim _receiveLock = new(1, 1);
    private bool _disposed;

    private MdnsQuestionSocket(Socket socket, MdnsInterface on)
    {
        _socket = socket;
        _on = on;
    }

    /// <summary>Opens a socket to ask from, on the printer-side interface given.</summary>
    /// <exception cref="ArgumentException">The interface is not an IPv4 one.</exception>
    /// <exception cref="SocketException">The operating system refused the socket.</exception>
    [Requirement("REQ-RES-014",
        "Binds to the printer-side IPv4 address on a port the operating system chooses, sets IP TTL 255, "
        + "IP_PKTINFO and IP_MULTICAST_IF to that address, and joins no multicast group.")]
    public static MdnsQuestionSocket Open(MdnsInterface printerSide)
    {
        ArgumentNullException.ThrowIfNull(printerSide);

        if (printerSide.Address.AddressFamily != AddressFamily.InterNetwork)
        {
            throw new ArgumentException(
                $"Interface {printerSide} is not IPv4. The printer is asked over IPv4 only.", nameof(printerSide));
        }

        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            // Port 0: the operating system chooses one, which is never 5353
            // while the service holds that port, and is checked below.
            socket.Bind(new IPEndPoint(printerSide.Address, 0));

            if (((IPEndPoint)socket.LocalEndPoint!).Port == MdnsSocket.MdnsPort)
            {
                throw new SocketException((int)SocketError.AddressAlreadyInUse);
            }

            socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.PacketInformation, true);
            socket.SetSocketOption(
                SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, MdnsSocket.RequiredMulticastTtl);
            socket.SetSocketOption(
                SocketOptionLevel.IP, SocketOptionName.MulticastInterface, printerSide.Address.GetAddressBytes());

            if (OperatingSystem.IsWindows())
            {
                socket.IOControl(SioUdpConnReset, [0, 0, 0, 0], null);
            }

            return new MdnsQuestionSocket(socket, printerSide);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<MdnsInterface> Interfaces => [_on];

    /// <summary>The socket options in effect, read back from the operating system.</summary>
    public MdnsSocketConfiguration ReadBackConfiguration()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return new MdnsSocketConfiguration(
            ReuseAddress: (int)_socket.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress)! != 0,
            ExclusiveAddressUse: _socket.ExclusiveAddressUse,
            PacketInformation: (int)_socket.GetSocketOption(
                SocketOptionLevel.IP, SocketOptionName.PacketInformation)! != 0,
            MulticastTimeToLive: (int)_socket.GetSocketOption(
                SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive)!,
            LocalEndPoint: (IPEndPoint)_socket.LocalEndPoint!,
            Interfaces: Interfaces);
    }

    /// <summary>
    /// Waits for one datagram sent to this socket, reporting the interface it
    /// arrived on and its destination address as IP_PKTINFO gives them.
    /// </summary>
    [Requirement("REQ-RES-014",
        "Receives what is sent to the socket by unicast, with its source, arrival interface and destination.")]
    public async Task<MdnsDatagram> ReceiveAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        await _receiveLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            SocketReceiveMessageFromResult result = await _socket.ReceiveMessageFromAsync(
                _buffer, SocketFlags.None, new IPEndPoint(IPAddress.Any, 0), cancellationToken).ConfigureAwait(false);

            var payload = new byte[result.ReceivedBytes];
            Array.Copy(_buffer, payload, result.ReceivedBytes);

            int index = result.PacketInformation.Interface;
            return new MdnsDatagram(
                payload,
                (IPEndPoint)result.RemoteEndPoint,
                index,
                index == _on.Index ? _on : null,
                result.PacketInformation.Address);
        }
        finally
        {
            _receiveLock.Release();
        }
    }

    /// <summary>Sends a question to 224.0.0.251:5353, out of the interface this socket was opened on.</summary>
    /// <exception cref="ArgumentException">The interface is not the one this socket was opened on.</exception>
    [Requirement("REQ-RES-014",
        "Sends only to 224.0.0.251:5353, out of the printer-side interface, with TTL 255; any other interface is "
        + "refused.")]
    public async Task SendMulticastAsync(
        ReadOnlyMemory<byte> payload, MdnsInterface via, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(via);

        if (!via.Matches(_on))
        {
            throw new ArgumentException(
                $"Interface {via} was not opened by this socket. Opened interface: {_on}", nameof(via));
        }

        await _socket.SendToAsync(
                payload, SocketFlags.None, new IPEndPoint(MdnsSocket.MulticastGroup, MdnsSocket.MdnsPort),
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Refused: a lookup's questions go to the mDNS group only.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public Task SendUnicastAsync(
        ReadOnlyMemory<byte> payload, IPEndPoint destination, MdnsInterface via, CancellationToken cancellationToken) =>
        throw new NotSupportedException("A socket to ask from sends only to the mDNS group, 224.0.0.251:5353.");

    /// <summary>Closes the socket. A receive waiting on it ends.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _socket.Dispose();
    }
}
