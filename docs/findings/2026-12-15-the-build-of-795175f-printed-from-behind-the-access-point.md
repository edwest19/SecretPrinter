# The build of 795175f printed from behind the access point, and withdrew the printer for a moment after each wait

*Written by Claude (Anthropic model, Claude Opus 5.5) at the direction of Edwin
West, 2026-12-15. Reviewed by a human before merge.*

**Status: measured on FIOS-STB-01, 2026-12-15, by Edwin West, with the output
pasted into the session. The build of `795175f` (`main` after pull requests 3
and 4: client-side recovery and asking the printer by unicast) was published
with `publish-release.ps1` into a new folder and put in place of the installed
one. The printer, cabled behind the upstairs access point, was found, and an
iPhone on the client-side Wi-Fi printed after a fresh start, after the Wi-Fi
was turned off and on, and after a start with the Wi-Fi off. After each of the
last two, the printer was withdrawn from the client network and offered again
within four seconds, because the printer watch started from an answer whose
lifetime was already over. Read from the log and the code; the fix is on
`fix/watch-starts-with-expired-answer`.**

No address, hardware address, network name or device name appears in this
finding, and neither does the printer's host name.

Times ending in `Z` are UTC, from the service's log.

## What was installed

`publish-release.ps1 -OutputDirectory` into a new folder: 216 files, 82,492,371
bytes, both programs carrying Microsoft.NETCore.App 10.0.12. The installed
folder was removed and replaced with it, and the service started at once. The
log stamps the build `0.6.0+795175f6ee0b5f107002fa77c4d69d6e3aa4dfca`; the
version is still 0.6.0 until a release sets it.

## The firewall

`Get-NetFirewallProfile` showed `AllowUnicastResponseToMulticast` as
`NotConfigured` on the Domain, Private and Public profiles, which leaves
Windows' default. All three networks were `Private`. The printer's unicast
answers to the service's questions, which come to a temporary port that no
SecretPrinter rule names, reached the service: every lookup below was answered.

## Found, and printing

The service was started at about 23:36Z with the Wi-Fi up. It offered the
printer at 23:36:49Z. From 23:41:44Z an iPhone on the Wi-Fi sent jobs over
IPv6 link-local; each was located at the printer's address and relayed with TLS
1.2 and the pinned fingerprint matched, and all completed. This is the first
time the service found the printer behind the access point; the build of
`cd27d60` did not
([the finding](2026-12-15-behind-the-access-point-the-printer-answered-the-probe-and-not-the-service.md)).

How often the printer watch asked was not seen: while the printer answers, the
log is silent by design.

## The Wi-Fi turned off and on

The service started over and offered the printer again: probe clear at
23:46:30Z, announced at 23:46:32Z. Then:

```
23:46:32Z  WARNING      Printer unreachable: it stopped answering on the printer-side interface and its records have expired. ...
23:46:33Z  WARNING      Advertisement withdrawn and the listener closed: the printer is no longer offered to the client network.
23:46:34Z  INFORMATION  Printer reachable again: it answered on the printer-side interface.
23:46:37Z  INFORMATION  Advertisement restored: the printer is on offer again.
```

The iPhone printed at 23:46:51Z. Of the jobs then, one failed at 23:47:12Z:
"Relay ended early while reading from the printer: ... An existing connection
was forcibly closed by the remote host", 21.37 s in, while three other
connections from the same iPhone were relaying. The others completed. Why the
connection was closed was not established.

## A start with the Wi-Fi off

The service stopped at 23:48:45Z and started at 23:48:46Z. It asked the
printer on the printer-side adapter at 23:48:46Z and had both answers by
23:48:47Z (the capabilities in the advertisement were "read from the printer at
2026-12-15 23:48:47Z"). At 23:48:47Z it logged that it was waiting for the
client-side interface, which was not up. When the Wi-Fi came back it probed,
announced at 23:49:26Z, and at once:

```
23:49:26Z  WARNING      Printer unreachable: ... its records have expired. ...
23:49:27Z  WARNING      Advertisement withdrawn and the listener closed: ...
23:49:27Z  INFORMATION  Printer reachable again: it answered on the printer-side interface.
23:49:30Z  INFORMATION  Advertisement restored: the printer is on offer again.
```

The iPhone printed at 23:49:56Z.

## Why the printer was withdrawn

Read from the code of `795175f`:

- `ServiceHost.RunOnceAsync` builds the printer watch's `PrinterReachability`
  from the answer the startup lookup obtained, and starts the watch only after
  the client side is open and announced.
- Since REQ-RES-014 that answer comes by unicast with a TTL of 10 seconds
  (RFC 6762 s6.7), so the service believes it for 10 seconds.
- Since REQ-LIF-010 the service waits, after that answer, until every
  client-side adapter is usable. In the second case that was from 23:48:47Z to
  about 23:49:23Z; the watch started at 23:49:26Z, 39 seconds after the answer.
- `PrinterWatch.WatchAsync` wakes at the earlier of the next question and the
  record's expiry, both already past. `PrinterReachability.Tick` finds the
  record past 100% of its lifetime and holds the printer unreachable, without
  a question having been put to the printer in that lifetime; the
  reconfirmations at 80 to 95% were never sent. The watch then asks, the
  printer answers, and it is offered again.

With the Wi-Fi up at the first start, announcing took about three seconds and
the answer was still within its 10 seconds, so nothing happened. Before
REQ-RES-014 an answer was believed for up to 120 seconds, so the same would
have happened only after a client-side wait of two minutes or more; REQ-LIF-010
is in no release either. The same would happen if the watch did not run for
longer than an answer's lifetime for any other reason. Withdrawing sends the
client network goodbye records, so an iPhone forgets the printer, and it
learns of it again only from the announcement that follows.

## What was decided

Edwin West decided on 2026-12-15 to fix this before release 0.7.0. REQ-RES-008
gains a sentence: when the record reaches 100% of its lifetime with no question
put to the printer in that lifetime, the printer is asked once first, and held
unreachable only if that question goes unanswered.

## What this does not show

- That the printer watch asks about every 8 seconds while the printer answers.
- Why the printer closed one of four connections at 23:47:12Z.
- Anything about release builds: this was a build of `main`.
