# The first MSIX pre-release was installed on FIOS-STB-01

*Written by Claude (Anthropic model, Claude Opus 5.5) at the direction of Edwin
West, 2026-12-16. Reviewed by a human before merge.*

**Status: measured, once. On 2026-12-16 Edwin West pushed the tag
`v0.8.0-rc.1` on `b1aab29` and approved the signing job. Release run
49865477516 passed in all three jobs, in the first run of its MSIX steps, and
published the pre-release SecretPrinter 0.8.0-rc.1 with a zip and a signed
`.msix`, each with its `.sha256`. On FIOS-STB-01, with developer mode off, the
downloaded `.msix` matched its SHA-256 and its signature read `Valid`, signed
as Edwin West. `Add-AppxPackage` installed it in place of release 0.7.0's
service. Windows made the service as the manifest declares it and the two
firewall rules, UDP 5353 and TCP 631, inbound, private. The service announced
the printer. After a restart it started by itself with nobody signed in. By
Edwin West's account a page printed through it. Removing the package removed
the service and both rules, and installing it again brought them back.
The service's code is 0.7.0's.**

No IPv6 address, hardware address, network name or device name appears in this
finding. Neither does any machine's address on either network, the printer's
host name, or the printer's certificate fingerprint. Times ending in `Z` are
UTC, from GitHub or the service's log.

## The release workflow

Run 49865477516 started at 17:56:45Z for `v0.8.0-rc.1`, on
`b1aab29751425edc3acfaea85e2b202ad614a53d`, and all three jobs passed:

- **Build:** .NET SDK 10.0.405; the folder carries Microsoft.NETCore.App
  10.0.16. It handed the sign job the MSIX inputs (`msix-inputs`).
- **Sign:** after Edwin West's approval it signed 12 SecretPrinter files, as in
  every release, then checked and zipped the folder. Then the new steps:
  - `New-Msix.ps1 -ReleaseFolder` packed the signed folder ("Package creation
    succeeded"), and `Test-Msix.ps1` passed the package.
  - Artifact Signing signed the package ("Number of files successfully Signed:
    1"), and `Test-Msix.ps1` passed it again.
  - `signtool verify /pa` printed "Successfully verified". The chain ran from
    Microsoft Identity Verification Root Certificate Authority 2020, through
    Microsoft ID Verified Code Signing PCA 2021 and Microsoft ID Verified CS
    AOC CA 04, to Edwin West. The signature was timestamped 18:01:45Z.
- **Release:** it published "SecretPrinter 0.8.0-rc.1" at 18:02:34Z as a
  pre-release:

| File | Bytes | SHA-256 |
| --- | --- | --- |
| `SecretPrinter-0.8.0-rc.1-win-x64.msix` | 37,054,192 | `24F04CA98F8D04A14BA9FDC472D0F3C40EDFE8309E99829952327BD1A3F8DCFB` |
| `SecretPrinter-0.8.0-rc.1-win-x64.zip` | 37,611,542 | `010C4F5D21AEDB754BE765504FA7BF1C75CAB746B6B3186A1D02A56224A78C08` |

## The install on FIOS-STB-01

These ran in an SSH session with administrator rights, by the steps of
[`operating.md`](../operating.md), "From the MSIX of a release". Developer mode
was off; it was turned off after the trial earlier the same day.

1. **The download.** `curl.exe` fetched the `.msix` and its `.sha256`. The
   hashes matched (`True`). `Get-AuthenticodeSignature` on the `.msix` gave
   `Valid`, with subject `CN=Edwin West, O=Edwin West, L=Huntington, S=ny,
   C=US` and issuer Microsoft ID Verified CS AOC CA 04. So the PowerShell
   check works on an `.msix` as it does on the zip's programs.
2. **The old service.** Release 0.7.0's service was stopped and deleted, and
   the two firewall rules made by hand, "SecretPrinter mDNS" and
   "SecretPrinter IPP", were removed.
3. **The install.** `Add-AppxPackage -Path` installed the package with no
   output and no error.
4. **What Windows made of it.**
   - Package version `0.8.0.0`, installed in
     `C:\Program Files\WindowsApps\7eada717-64ac-4abb-9b48-8fcd37920834_0.8.0.0_x64__tmnx6yaak54a8`.
   - The service: `WIN32_PACKAGED_PROCESS`, `AUTO_START`,
     `NT AUTHORITY\LocalService`, the program in that folder with the
     manifest's three arguments, `DEPENDENCIES staterepository`, and
     `Running`.
   - **Two firewall rules named `SecretPrinter`**, made by Windows from the
     manifest: `Private Inbound UDP 5353` and `Private Inbound TCP 631`, both
     enabled, action Allow.
   - The log's first line for this start, at 18:10:02Z:
     `0.8.0-rc.1+b1aab29751425edc3acfaea85e2b202ad614a53d`. It announced at
     18:10:06Z.

From 18:13Z the iPhone's connections completed, all the size of status
queries.

## The restart, and the page

`Restart-Computer` was run at about 18:16Z. Windows gave the boot time as
18:16:42Z. With nobody signed in, the service logged its version line at
18:17:48Z, 66 seconds after boot, and announced at 18:17:56Z. `Get-Service`
gave `Running`.

Then a page was printed from the iPhone, and **by Edwin West's account it
printed**. From 18:20:44Z to 18:23:30Z, twelve connections completed through
the packaged service, none failed, and no warning or error was logged. The
largest sent 15,500 bytes and received 12,450, in 63.08 seconds, completing
at 18:21:50Z. A page printed through release 0.7.0 earlier the same day sent
68,200 bytes. How many bytes a page takes depends on what is printed, and what
was printed is not recorded.

## Removal, and installing again

`Remove-AppxPackage` ran without output. Then `sc.exe query SecretPrinter`
gave error 1060, "The specified service does not exist as an installed
service", and `Get-NetFirewallRule -DisplayName SecretPrinter` found `0`
rules. So **removing the package removes the service and both firewall
rules**.

`Add-AppxPackage` was run again on the same file. Thirty seconds later the
service was `Running` and there were `2` rules. FIOS-STB-01 runs 0.8.0-rc.1
from the package from then on.

## What this shows, and what it does not

It shows, on Windows 10 22H2 (build 19045), on one machine:

- the release workflow signs and publishes an `.msix` that Windows trusts
  without developer mode;
- the `.msix` can be checked with the same two checks as the zip;
- the manifest's service and firewall rules are created on install and
  removed on removal;
- the packaged service starts at boot, announces, and relays a print that by
  account printed.

It does not show:

- an **update** from one package version to a newer one, with the service
  running. `0.8.0` has the same package version, `0.8.0.0`, so moving to it
  means removing rc.1 first. The first update in place will be from 0.8.0 to
  the next version;
- the package on **Windows 11**, or on any machine but FIOS-STB-01;
- that the rules declared for port 631 serve a configuration that listens on
  another port. They do not, and `operating.md` says so.

## What `operating.md` needed

Two of its check commands printed less than they should have, and are
corrected in the same commit as this finding:

- The pattern `Announced` also matches the log line on NSEC records "not
  announced", which hid the version line. It is now `Announced\. Answering`.
- Listing rules by port filter printed every mDNS rule on the machine. It now
  reads the two `SecretPrinter` rules by name, with their profile, direction,
  protocol and port.

One more: `SignatureKind` was cut off in the table output. The check now
prints it as a list.
