// -----------------------------------------------------------------------------
// MdnsQuestionSocketTests.cs
//
// Written by Claude (Anthropic model, Claude Opus 5.5) at the direction of
// Edwin West, 2026-12-15, for the SecretPrinter project, for REQ-RES-014.
// Reviewed by a human before merge.
//
// Purpose:
//   Holds the socket a lookup asks the printer from to what REQ-RES-014 says
//   of it: bound to the printer-side address on a port the operating system
//   chooses, never 5353; IP TTL 255 as RFC 6762 s11 requires; IP_PKTINFO on,
//   so that the arrival interface and the destination of each datagram are
//   reported; sending only to the mDNS group, out of the interface it was
//   opened on; and receiving what is sent to it by unicast, which is how the
//   printer answers a question from a port other than 5353 (RFC 6762 s6.7).
//
//   Each test opens a real socket on the first usable IPv4 adapter of the
//   machine running it, and is skipped where there is none, as the tests of
//   MdnsSocket are. Written before the code, so they fail until REQ-RES-014 is
//   built.
//
// What these tests do not show:
//   That the socket joins no multicast group: Windows offers no way to read a
//   socket's memberships back, and the socket never asks to join. That the
//   printer answers such a question by unicast: that was seen on 2026-12-15,
//   in the probe's answers, on FIOS-STB-01. See
//   docs/findings/2026-12-15-behind-the-access-point-the-printer-answered-the-probe-and-not-the-service.md.
// -----------------------------------------------------------------------------

using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using SecretPrinter.Spec;
using SecretPrinter.TestKit;

namespace SecretPrinter.Mdns.Tests;

internal static class MdnsQuestionSocketTests
{
    /// <summary>The first usable IPv4 interface on this machine, or a skip.</summary>
    private static MdnsInterface UsableInterfaceOrSkip()
    {
        foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up
                || !adapter.SupportsMulticast
                || adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback)
            {
                continue;
            }

            foreach (UnicastIPAddressInformation unicast in adapter.GetIPProperties().UnicastAddresses)
            {
                if (unicast.Address.AddressFamily == AddressFamily.InterNetwork
                    && !IPAddress.IsLoopback(unicast.Address))
                {
                    return MdnsInterfaceResolver.Resolve(unicast.Address);
                }
            }
        }

        throw new SkipException("No non-loopback multicast-capable IPv4 interface on this machine.");
    }

    private static MdnsQuestionSocket OpenOrSkip(out MdnsInterface on)
    {
        on = UsableInterfaceOrSkip();

        try
        {
            return MdnsQuestionSocket.Open(on);
        }
        catch (SocketException ex)
        {
            throw new SkipException($"Could not open a UDP socket on {on} in this environment: {ex.SocketErrorCode}.");
        }
    }

    [TestCase("A socket to ask from is bound to the printer-side address on a port other than 5353")]
    [RequiresNetwork]
    [Requirement("REQ-RES-014")]
    public static void Is_bound_to_the_address_on_a_port_of_its_own()
    {
        using MdnsQuestionSocket socket = OpenOrSkip(out MdnsInterface on);
        MdnsSocketConfiguration configuration = socket.ReadBackConfiguration();

        Assert.Equal(on.Address, configuration.LocalEndPoint.Address,
            "bound to the printer-side address, so the question leaves from it and the answer comes back to it");
        Assert.True(configuration.LocalEndPoint.Port != MdnsSocket.MdnsPort && configuration.LocalEndPoint.Port > 0,
            $"RFC 6762 s6.7: a question from a port other than 5353 is answered by unicast; bound to {configuration.LocalEndPoint}");
        Assert.Equal(1, socket.Interfaces.Count, "it holds one interface");
        Assert.True(socket.Interfaces[0].Matches(on), "the one it was opened on");
    }

    [TestCase("A socket to ask from sets IP TTL 255 and IP_PKTINFO")]
    [RequiresNetwork]
    [Requirement("REQ-RES-014")]
    public static void Sets_ttl_255_and_packet_information()
    {
        using MdnsQuestionSocket socket = OpenOrSkip(out _);
        MdnsSocketConfiguration configuration = socket.ReadBackConfiguration();

        Assert.Equal(MdnsSocket.RequiredMulticastTtl, configuration.MulticastTimeToLive,
            "RFC 6762 s11 requires TTL 255 on what is sent");
        Assert.True(configuration.PacketInformation,
            "without IP_PKTINFO the arrival interface and destination of an answer would be guessed");
    }

    [TestCase("A socket to ask from receives what is sent to it by unicast, saying where it came from and where it was sent")]
    [RequiresNetwork]
    [Requirement("REQ-RES-014")]
    public static void Receives_a_unicast_datagram()
    {
        using MdnsQuestionSocket socket = OpenOrSkip(out MdnsInterface on);
        IPEndPoint local = socket.ReadBackConfiguration().LocalEndPoint;

        using var sender = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        sender.Bind(new IPEndPoint(on.Address, 0));
        byte[] payload = [1, 2, 3, 4];
        sender.SendTo(payload, local);

        using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        MdnsDatagram received = socket.ReceiveAsync(wait.Token).GetAwaiter().GetResult();

        Assert.True(received.Payload.AsSpan().SequenceEqual(payload), "the bytes sent");
        Assert.Equal((IPEndPoint)sender.LocalEndPoint!, received.Source, "from where they were sent");
        Assert.Equal(on.Address, received.Destination, "to this socket's address, as IP_PKTINFO reports it");
    }

    [TestCase("A socket to ask from sends only to the mDNS group, never by unicast")]
    [RequiresNetwork]
    [Requirement("REQ-RES-014")]
    public static void Refuses_to_send_by_unicast()
    {
        using MdnsQuestionSocket socket = OpenOrSkip(out MdnsInterface on);

        Assert.Throws<NotSupportedException>(
            () => socket.SendUnicastAsync(
                    new byte[12], new IPEndPoint(on.Address, MdnsSocket.MdnsPort), on, CancellationToken.None)
                .GetAwaiter().GetResult(),
            "a lookup's questions go to 224.0.0.251:5353 only");
    }

    [TestCase("A socket to ask from refuses to send out an interface it was not opened on")]
    [RequiresNetwork]
    [Requirement("REQ-RES-014")]
    [Requirement("REQ-RES-006")]
    public static void Refuses_another_interface()
    {
        using MdnsQuestionSocket socket = OpenOrSkip(out MdnsInterface on);
        var elsewhere = new MdnsInterface("Elsewhere", IPAddress.Parse("192.0.2.1"), on.Index + 1000, AddressFamily.InterNetwork);

        Assert.Throws<ArgumentException>(
            () => socket.SendMulticastAsync(new byte[12], elsewhere, CancellationToken.None).GetAwaiter().GetResult(),
            "REQ-RES-006: questions go out on the printer-side interface only");
    }
}
