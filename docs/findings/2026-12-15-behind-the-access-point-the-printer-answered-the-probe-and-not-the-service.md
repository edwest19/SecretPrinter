# Behind the access point, the printer answered the probe and not the service

*Written by Claude (Anthropic model, Claude Opus 5.5) at the direction of Edwin
West, 2026-12-15. Reviewed by a human before merge.*

**Status: measured on FIOS-STB-01, 2026-12-15, by Edwin West in an SSH
session, with the output pasted into the session. The printer was cabled to
the network that had been the client side, behind the upstairs access point,
and the service was set to use that network as the printer side and the Wi-Fi
as the client side. The build of `cd27d60` (pull request 2, client-side
recovery) was installed and ran, and waited for the printer. In a 40-second
packet capture taken at the machine's network adapters, below the firewall,
the service asked the printer five times and no packet from the printer
arrived. The probe, asking the same printer from the same address from a
temporary port, had two answers. The printer can stay only where it is, so
Edwin decided that the service will ask the printer the way the probe does.
The client-side recovery was not tested on the network.**

No address, hardware address, network name or device name appears in this
finding, and neither does the printer's host name. The machine's address on
the printer-side network is written "the machine's address", the printer's
"the printer's address".

**About the times.** Times ending in `Z` are UTC, from the service's log.
Times in am or pm are US Eastern, UTC-5, from the Windows event log and file
listings.

## The swap

By Edwin's account, he stopped the service at 19:02:16Z to begin the swap,
and tried the swap himself before the session's steps. That answers the
question left open in the
[morning's finding](2026-12-15-the-printer-stopped-answering-while-its-network-answered.md),
who stopped the service at 19:02:16Z.

The configuration, read with `Get-Content`, names the cabled adapter as
`printerInterface` and the Wi-Fi as the one client interface. The printer's
two instance names, the certificate fingerprint, the advertised name, the
UUID and the tuning values are as before.

The log shows a start at 20:13:07Z of a build stamped
`0.6.0+49e8602a5b192ec856c0d6232c4519f0240c41e1`, with that configuration.
It resolved the client side at load, as builds before `cd27d60` do, waited for
the printer from 20:13:13Z, and stopped at 20:25:44Z while still waiting.

## The printer, read from the new printer side

- **Ping:** four of four answered, about 2 ms each, sent from the machine's
  address.
- **The printer's port 631:** `Test-NetConnection` succeeded, by the cabled
  adapter, from the machine's address.
- **The probe** (`dotnet run --project tools\SecretPrinter.Probe -- --interface
  <the machine's address>`, from Edwin's clone): two replies, both from the
  printer's address, 14 records, five service types. The instance names are
  the two in the configuration, and the `SRV` record of each gives port 631.
  The probe asks from a port the operating system picks and keeps a reply
  only from port 5353 carrying its question's identifier (REQ-SEC-018).
- **The certificate**, by the command in `docs/operating.md`: the same SHA-256
  fingerprint measured on 2026-09-15
  ([finding](2026-09-15-printer-requires-tls-for-job-operations.md)), a
  subject naming Seiko Epson and the printer's host name, and TLS 1.2.

## A start that timed out

The session's first install step was `dotnet publish
src\SecretPrinter.Service -c Release -o "C:\Program Files\SecretPrinter"`,
as `docs/operating.md` gave it under "From source". The folder held the
self-contained release `0.6.0`. That command writes a framework-dependent
build and removes nothing, so the folder was left holding both. Its newest
files are dated 3:43:20 to 3:43:21 pm.

Two starts followed. Each time, Windows logged event 7009, "A timeout was
reached (30000 milliseconds) while waiting for the SecretPrinter service to
connect", then event 7000, at 3:47:44 pm and 3:48:32 pm. `sc.exe query`
then read `STATE : 1 STOPPED` with exit codes 0. The service's log holds no
line from either start, so the program never wrote its first line.

What in the mixed folder caused this was not established. The fix was:

1. `publish-release.ps1` made a new folder in Edwin's profile from his clone
   at `cd27d60`: 216 files, 82,484,239 bytes, each program "carrying
   Microsoft.NETCore.App 10.0.12".
2. One command stopped the service, removed `C:\Program Files\SecretPrinter`,
   copied the new folder in and printed the stamp,
   `0.6.0+cd27d606cd2b4ea41ee49420971f795d2dd990b0`.
3. The service started at 20:53:41Z, and `Get-Service` read `Running`.

`docs/operating.md` is corrected in the same commit as this finding.

## The service waited for the printer

At 20:53:41Z the build of `cd27d60` logged the client adapter by name only,
`Wi-Fi (resolved when it is usable; logged below)`, as REQ-LIF-010 makes it.
It resolved the printer side and opened the resolver's socket on port 5353,
joined to the mDNS group on the cabled adapter only. At 20:53:47Z it logged
that the printer did not answer within 5 s, and that nothing wrong was found
locally. It logged the same after a restart at 20:56:20Z. Nothing was offered
to the client network, and the client side was not resolved, since that
waits for the printer.

**The firewall was not the cause.** `Get-NetConnectionProfile` listed all
three of the machine's networks as `Private`. Both rules, `SecretPrinter mDNS`
and `SecretPrinter IPP`, were enabled for `Private` and named
`C:\Program Files\SecretPrinter\SecretPrinter.Service.exe`.

## The capture

`pktmon` ran with one filter, UDP port 5353, on the network adapters, from
just before a `Restart-Service` until 40 seconds after it. `pktmon etl2txt`
formatted 668 events.

A search of the formatted text for either address with port 5353 found five
lines. Each is the machine's address, port 5353, to `224.0.0.251` port 5353,
asking `SRV` and `TXT` for the printer's `_ipp._tcp` instance, with the
unicast-response bit clear (`QM`). None is from the printer's address. The
other events were not read.

So the service's questions left the machine, and no answer from the printer
reached the machine's adapters. That the printer heard the questions and
answered was not observed either way.

## Why

By Edwin's account, the printer is cabled to the upstairs access point. On
2026-09-24 a capture at the same machine held none of the IPv4 mDNS sent from
devices behind that access point, while IPv6 mDNS and ordinary unicast from
them arrived
([finding](2026-09-24-ipv4-mdns-from-behind-the-access-point.md)). The
results today fit that:

- the ping, the port and the probe's answers are unicast, and arrived;
- the service asks from port 5353 with the unicast-response bit clear, so by
  RFC 6762 the printer answers to the multicast group, and nothing arrived.

The probe's answers show that the printer answers a question from a port
other than 5353 by unicast to that port, across the access point (RFC 6762
section 6.7). That is measured once, today.

## Decisions

Edwin West's, on 2026-12-15:

- **The printer stays cabled upstairs.**
- **The service asks the printer the way the probe does.** It sends from a
  port the operating system picks, so that the printer answers by unicast.
  It does this always, not only after a multicast question goes unanswered.
- **It keeps its socket on port 5353** for the printer's own announcements
  (REQ-RES-011). Here they will not arrive; where multicast passes, they help
  as before.
- **Pull request 2 is merged first.** The unicast questions are built on their
  own branch from `main`, and both changes are tested together on
  FIOS-STB-01.
- **The service is stopped until then.** The printer prints on that network
  without it.

## Not tested

- The client-side recovery of `cd27d60` (REQ-LIF-010, REQ-LIF-011) on a
  network. The service never got past waiting for the printer.
- Whether the printer answers the service's multicast questions at all. No
  capture was taken on the printer's side of the access point.
