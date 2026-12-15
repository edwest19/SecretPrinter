# The printer stopped answering while its network answered

*Written by Claude (Anthropic model, Claude Opus 5.5) at the direction of Edwin
West, 2026-12-15. Reviewed by a human before merge.*

**Status: read, once, from the last 1,000 lines of the log of Edwin West's
script `Check-SP.ps1` on FIOS-STB-01, which Edwin printed with `Get-Content
-Tail 1000` and pasted into the session on 2026-12-15. They cover that day
from 08:00 am to 2:20 pm. The rest of that log, about 18 MB, was not read.
In that window the machine's printer-side Wi-Fi was up at every run of the
script and the printer-side network's gateway answered every ping, while the
printer twice answered neither a ping nor its port, and the service lost the
printer at least four times. By Edwin's account, the printer itself drops its
address and disappears from its network: it does not answer the service, is
not listed on that network, and is not found by a scan. Edwin decided that
day to connect the printer to the client network by cable and to make the
Wi-Fi the client side. No code changed.**

No address, hardware address, network name or device name appears in this
finding, and neither does the printer's host name.

**About the times.** Times ending in `Z` are UTC, from the service's log as
the script printed it. Times in am or pm are US Eastern, UTC-5, from the
script's own log.

## What was read

`Check-SP.ps1` is the script described in the
[finding of 2026-10-19](2026-10-19-ten-days-of-port-tests-and-three-windows-settings-on-fios-stb-01.md).
It is not part of SecretPrinter. Run by the scheduled task `Check-SP` as
SYSTEM, every ten minutes by its header and by its log, it:

1. reads the state of the Wi-Fi and Ethernet adapters, and connects the Wi-Fi
   with `netsh wlan connect` if it is not up;
2. pings the printer-side gateway four times, and disconnects and connects
   the Wi-Fi if none is answered;
3. tests the printer's port 631 with `Test-NetConnection`;
4. prints the Wi-Fi state, that port test's result, and the last three lines
   of the service's log.

The 1,000 lines hold the end of the run begun at 8:00 am and 38 more runs,
begun from 8:10 am to 2:20 pm. Edwin stopped the scheduled task after the
last of them.

## What the script found

| | Runs |
|---|---|
| Wi-Fi adapter up at step 1 | 38 of 38 |
| Printer-side gateway answered at step 2 | 39 of 39, counting the run of 8:00 am |
| Printer's port answered at step 3 | 36 |
| Printer's port did not answer, nor a ping | 2: the runs of 12:10 pm and 1:10 pm |
| Run ended without a port result | 1: the run of 12:32 pm |

Both failed port tests went out by an adapter that is neither the printer-side
Wi-Fi nor the client-side Ethernet, holding the default route: what point 5 of
*Read this before installing* in the README describes. The script did not
reconnect the Wi-Fi at any run, since it found the Wi-Fi up and the gateway
answering each time.

The run of 12:32 pm, two minutes late, took about a minute to read the
adapters, logged the start of step 3 at 12:33:56 pm, and logged nothing more.
The next run began at 12:41:14 pm, not on the ten-minute mark. Why is not
shown.

## What the service logged

The last three lines of the service's log, as each run printed them, show:

| Lost (`Printer unreachable`) | Offered again (`Advertisement restored`) | Off offer |
|---|---|---|
| 13:05:47Z | 13:10:46Z | 4 min 59 s |
| not in any three lines read | 13:56:03Z | not shown |
| 17:08:04Z | 17:17:24Z | 9 min 20 s |
| 18:09:47Z | 18:12:33Z | 2 min 46 s |

The restoration of 13:56:03Z was first printed by the run of 9:00 am; the run
of 8:50 am had printed the restoration of 13:10:46Z, so the printer was lost
and offered again between them. The losses of 17:08:04Z and 18:09:47Z were
printed by the runs of 12:10 pm and 1:10 pm, whose port tests failed. The
service did not need a restart for any of these: each ended by itself.

At 19:02:16Z the service logged its stop summary and `SecretPrinter
stopped.`. Who or what stopped it is not in these lines.

## What this shows, and what it does not

It shows that in this window the printer stopped answering while the machine's
side of the printer-side network was up and its gateway answered. So in these
losses the PC's Wi-Fi was not what failed. Earlier findings recorded the
other case, the PC's printer-side Wi-Fi dropping
([2026-09-20](2026-09-20-the-wlan-drops-and-nothing-retries.md),
[2026-10-20](2026-10-20-windows-reconnected-the-printer-side-wi-fi-by-itself.md)).
That did not happen in these six hours.

It does not show what the printer itself did. That it drops its address, and
is not found by a scan of its network, is Edwin's account and was not read
from any log in this session. The script does not ask the gateway which
devices hold an address, and nothing here was captured on the wire. That the
losses of 17:08Z and 18:09Z fall about an hour apart, a few minutes after the
hour, is the times as read; whether it is a pattern is not shown, from six
hours of one day.

## What was decided

Edwin decided on 2026-12-15:

- to connect the printer to the client network by cable, and to make the
  machine's Ethernet the printer side and its Wi-Fi the client side, a change
  of configuration only (`printerInterface` and `clientInterfaces`);
- since the client side has none of the recovery the printer side has
  (REQ-LIF-008, REQ-RES-009, REQ-RES-010), and its addresses are read once at
  startup (REQ-ADV-021), first to give the client side the same recovery, to
  be specified in the README before it is built;
- then to try packaging the service as an MSIX, in this repository.

After the change, `Check-SP.ps1` as it is would test the printer at its
printer-side Wi-Fi address and reconnect a Wi-Fi that would then be the client
side. It is Edwin's script and is not changed here.
