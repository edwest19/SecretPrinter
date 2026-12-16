# The eighth release was published and installed on FIOS-STB-01

*Written by Claude (Anthropic model, Claude Opus 5.5) at the direction of Edwin
West, 2026-12-16. Reviewed by a human before merge.*

**Status: measured, once. On 2026-12-16 Edwin West said "yes, merge" for pull
request 13, pushed the tag `v0.8.0` on its merge commit `79adbbe` and approved
the signing job. Release run 49881320991 passed in all three jobs and published
SecretPrinter 0.8.0, marked Latest. It is the first release to carry an MSIX
package beside the zip (README `REQ-DIST-012` to `REQ-DIST-016`). Its service
is the code of 0.7.0. On FIOS-STB-01, with developer mode off, the downloaded
`.msix` matched its SHA-256 and read `Valid` as Edwin West. It was installed in
place of the package of 0.8.0-rc.1, which was removed first because both have
package version `0.8.0.0`. The service logged the version
`0.8.0+79adbbe15677160ac765000c3513bbba7ec2f47f`, announced the printer four
seconds later, and by Edwin West's account a page printed. No code changed
after the tag.**

No IPv6 address, hardware address, network name or device name appears in this
finding. Neither does any machine's address on either network, the printer's
host name, or the printer's certificate fingerprint. Times ending in `Z` are
UTC, from GitHub or the service's log.

## The release workflow

Run 49881320991 started at 19:11:56Z for `v0.8.0`, on
`79adbbe15677160ac765000c3513bbba7ec2f47f`. All three jobs passed.

- **Build.** .NET SDK 10.0.405. The folder carries Microsoft.NETCore.App
  10.0.16.
- **Sign.** This ran after Edwin West's approval.
  - It signed the 12 SecretPrinter files and checked and zipped the folder.
  - It packed the folder into an `.msix` and signed it.
  - `signtool verify /pa` gave "Successfully verified", issued to Edwin West,
    timestamped 19:16:08Z.
- **Release.** It published "SecretPrinter 0.8.0" at 19:16:45Z, marked Latest
  and not as a pre-release:

| File | Bytes | SHA-256 |
| --- | --- | --- |
| `SecretPrinter-0.8.0-win-x64.msix` | 37,054,051 | `CAF3270D208064E292E4A4CB8FE9285CCC127040BCE160EC5961C38CE83B0C1E` |
| `SecretPrinter-0.8.0-win-x64.zip` | 37,611,395 | `56DE7098A7153DC4BECD40ADD346BBB1FC4A12EE57A76226FB528179423CCA74` |

Both have a `.sha256` file beside them.

## The install on FIOS-STB-01

These ran in an SSH session with administrator rights, by the steps of
[`operating.md`](../operating.md), "From the MSIX of a release":

1. `curl.exe` fetched the `.msix` and its `.sha256`. The hashes matched
   (`True`). `Get-AuthenticodeSignature` gave `Valid`, with subject
   `CN=Edwin West, O=Edwin West, L=Huntington, S=ny, C=US` and issuer
   Microsoft ID Verified CS AOC CA 04.
2. The package of 0.8.0-rc.1 was removed, and `Add-AppxPackage` installed
   0.8.0's, with no output and no error.
3. What Windows made of it:
   - Package version `0.8.0.0`, `SignatureKind` `Developer`, installed in
     `C:\Program Files\WindowsApps\7eada717-64ac-4abb-9b48-8fcd37920834_0.8.0.0_x64__tmnx6yaak54a8`.
   - The service: `WIN32_PACKAGED_PROCESS`, `AUTO_START`,
     `NT AUTHORITY\LocalService`, with the manifest's three arguments, and
     `Running`.
   - The firewall rules: `True Private Inbound UDP 5353` and
     `True Private Inbound TCP 631`.
   - The log: `SecretPrinter.Service version
     0.8.0+79adbbe15677160ac765000c3513bbba7ec2f47f` at 19:38:47Z, then
     `Announced. Answering queries.` at 19:38:51Z.
4. A page was printed from an iPhone, and **by Edwin West's account it
   printed**. The log lines of that job were not read.

The corrected check of step 4 printed what it should: the version line, the
announcement, and both rules with their ports.

## What this shows, and what it does not

It shows that release 0.8.0 is published as the changelog says. Its `.msix`
passes both checks of the operating document on a downloaded copy, installs
without developer mode, and runs the service that answers, announces and
relays a page.

It does not show:

- an **update in place** from one package version to a newer one. This was a
  removal and an install, because 0.8.0-rc.1 and 0.8.0 share the package
  version `0.8.0.0`. The first update in place can be from 0.8.0 to the next
  version;
- the **zip** of 0.8.0 being downloaded and checked. It is made and signed as
  in every release, and the release workflow checked its signatures, but it
  was not installed;
- the package on Windows 11, or on any machine but FIOS-STB-01.
