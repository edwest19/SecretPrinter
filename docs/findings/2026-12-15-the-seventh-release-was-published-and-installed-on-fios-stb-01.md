# The seventh release was published and installed on FIOS-STB-01

*Written by Claude (Anthropic model, Claude Opus 5.5) at the direction of Edwin
West, 2026-12-15. Reviewed by a human before merge.*

**Status: measured, once. On 2026-12-15 Edwin West chose to release 0.7.0
with no release candidate, said "yes, merge" for pull request 6, pushed the
tag `v0.7.0` on its merge commit `67789f7` and approved the signing job, and
the release workflow published SecretPrinter 0.7.0, marked Latest. It is the
first release that asks the printer by unicast, from a socket of each
question's own (README `REQ-RES-014`); that waits for a client-side adapter not
usable at startup and starts over when one drops or changes (`REQ-LIF-010`,
`REQ-LIF-011`); and that asks the printer before withdrawing it when its answer
has run out unasked (`REQ-RES-008`). The section "Built with" named .NET SDK
10.0.405 and the runtime Microsoft.NETCore.App 10.0.16. On FIOS-STB-01, with
the printer behind the access point, a copy downloaded with `curl.exe` passed
both checks of [`operating.md`](../operating.md) and was installed in place of
an unsigned build of `048b330` made there. The first line the new service
logged gave the version `0.7.0+67789f712f03766e94e630212b92290d497b41c9`, it
announced the printer four seconds later, and by Edwin's account a page
printed from an iPhone. No code changed after the tag.**

No IPv6 address, hardware address, network name or device name appears in this
finding, and neither does any machine's address on either network, the
printer's host name or the printer's certificate fingerprint.

**About the times.** Times ending in `Z` are UTC, from the service's log or
from GitHub. In US Eastern time, UTC-5, everything here happened on the
evening of 2026-12-15; in UTC it happened on 2026-12-16. The release's
changelog heading, written before the tag, gives 2026-12-15.

## What went into it

Since `0.6.0` (tag `v0.6.0`, commit `49e8602`), `main` gained the pull requests
1 to 6 of edwest19/SecretPrinter: three findings of 2026-12-15, client-side
recovery (`REQ-LIF-010`, `REQ-LIF-011`), a note for the reader at the top of
`README.md`, asking the printer by unicast (`REQ-RES-014`, with `REQ-RES-012`
changed), the printer watch asking before it withdraws (`REQ-RES-008`), and the
version. Each change of code was made test-first, its tests committed before
the code. The `CHANGELOG.md` entry for 0.7.0 lists them.

Before the tag, on the development machine (win10dev), the build gave 0
warnings, `run-tests.ps1` passed all 7 suites, 627 tests (28, 26, 54, 62, 93,
212 and 152), and SpecCheck passed with 115 requirements and 0 binding gaps. CI
run 49697470411 on the pull request's commit `a7d0c33`, on windows-latest, gave
the same counts and passed, and so did CodeQL.

## The release workflow

Release run 49703608770 started at 02:40:51Z for the tag `v0.7.0`, on
`67789f712f03766e94e630212b92290d497b41c9`. Its three jobs passed: "Build, test
and make the release folder", "Sign SecretPrinter's files" after Edwin's
approval, and "Publish the GitHub Release". The release "SecretPrinter 0.7.0"
was published at 02:46:19Z, marked Latest and not as a pre-release, with two
files:

| File | Size |
| --- | --- |
| `SecretPrinter-0.7.0-win-x64.zip` | 37,611,560 bytes |
| `SecretPrinter-0.7.0-win-x64.zip.sha256` | 99 bytes |

The published SHA-256 of the zip is
`DBE912D158AF213A29FA5B4067C4F60C09EC11FA1F7644D350589AF203F4E71B`. The section
"Built with" of the release notes names .NET SDK 10.0.405 and
Microsoft.NETCore.App 10.0.16, as `SecretPrinter.Service.runtimeconfig.json`
names it. The builds from source that ran on FIOS-STB-01 before it carried
10.0.12, the runtime the SDK there supplied.

## The checks on FIOS-STB-01

Edwin ran the steps Claude gave from `docs/operating.md`, in PowerShell on
FIOS-STB-01, and pasted their output:

- **Download.** Both files with `curl.exe --fail --location`, into his
  Downloads folder; neither printed an error.
- **Check 1, the hash.** `Get-FileHash` gave
  `DBE912D158AF213A29FA5B4067C4F60C09EC11FA1F7644D350589AF203F4E71B`, the same
  as the `.sha256` file.
- **Check 2, the signatures.** After `Expand-Archive` into a new folder, every
  `.exe` and `.dll` was read with `Get-AuthenticodeSignature`. Four lines:

  | Count | SecretPrinter's own | Status | Signer |
  | --- | --- | --- | --- |
  | 185 | no | Valid | `CN=.NET, O=Microsoft Corporation, …` |
  | 2 | no | Valid | `CN=Microsoft Corporation, O=Microsoft Corporation, …` |
  | 3 | no | Valid | `CN=.NET DAC, O=Microsoft Corporation, …` |
  | 12 | yes | Valid | `CN=Edwin West, O=Edwin West, L=Huntington, S=ny, C=US` |

  That is 202 program files, 12 under the expected name and 190 by Microsoft,
  the same counts as `0.6.0`. Whether each was timestamped was not printed by
  this command, and the folder was not compared with the zip file by file.

## The install

As Administrator, Edwin stopped the service, removed
`C:\Program Files\SecretPrinter`, copied the release folder there and started
the service, which Windows then showed `Running`. It replaced an unsigned build
of `048b330` made on FIOS-STB-01 by `publish-release.ps1`, which had run there
since 01:30Z. When the old service stopped is not in the output, so how long
the household had no printer is not known.

From the service log (`C:\ProgramData\SecretPrinter\secretprinter.log`), as
Edwin pasted it:

- **02:52:28Z** `SecretPrinter.Service version 0.7.0+67789f712f03766e94e630212b92290d497b41c9`,
  at line 25,423 of the log. `67789f7` is the commit `v0.7.0` names.
- **02:52:32Z** `Announced. Answering queries.` The 60 lines read after it
  hold no line saying the printer was unreachable, withdrawn or restored.
- **02:53:47Z to 02:54:00Z** seven connections from an iPhone on the client
  network, each relayed and ended `Job: completed`, each in under one second,
  sending 464 to 1,178 bytes. Their size and length are those of status
  requests rather than of a page.
- By Edwin's account, an iPhone then printed a page through it ("yes print
  was good"). The log lines for that job were not pasted.

## What this shows, and what it does not

It shows, once, that the release workflow built, signed and published 0.7.0
from the tagged commit; that the copy downloaded on FIOS-STB-01 is the one
published and carries SecretPrinter's signature on its own files; and that,
installed there with the printer behind the access point, it found the printer
by its unicast questions, offered it, relayed connections from an iPhone, and,
by Edwin's account, printed a page.

It does not show:

- A Wi-Fi drop, or a start with the Wi-Fi off, on this release. Both were run
  on the build of `048b330`, from the same source but for the version, not on
  0.7.0.
- How 0.7.0 behaves over hours or days. This is its first few minutes.
- The service asking the printer about every 8 seconds while it is reachable,
  which is shown by tests and was not looked for in the log.
- The release's probe, which was not run.

## Not changed

No code, test, workflow or setting was changed for this finding.
