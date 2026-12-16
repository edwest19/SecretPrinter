# The service ran from an MSIX package on two machines

*Written by Claude (Anthropic model, Claude Opus 5.5) at the direction of Edwin
West, 2026-12-16. Reviewed by a human before merge.*

**Status: measured, once on each machine. On 2026-12-16 Edwin West registered
the unsigned MSIX package of README `REQ-DIST-012` to `REQ-DIST-014`, as its
unpacked folder with developer mode on, on the development machine (win10dev)
and on FIOS-STB-01. On both, Windows made a service named `SecretPrinter` of
type `WIN32_PACKAGED_PROCESS`, `AUTO_START`, running as
`NT AUTHORITY\LocalService`, with the arguments the manifest gives, and started
it at once. On both, the service wrote its log in
`C:\ProgramData\SecretPrinter` itself. On FIOS-STB-01, with its configuration,
it announced the printer three seconds after the package was registered and
relayed connections from an iPhone over TLS to the printer, the certificate
matching the pinned fingerprint. On both, removing the package removed the
service. The service's code is the same as release 0.7.0's; only the way it is
installed differed.**

No IPv6 address, hardware address, network name or device name appears in this
finding, and neither does any machine's address on either network, the
printer's host name or the printer's certificate fingerprint. Times ending in
`Z` are UTC, from the service's log.

## What was installed

The package of `packaging/msix/Package.appxmanifest`: capabilities
`runFullTrust` and `packagedServices`, one `windows.service` extension starting
`SecretPrinter.Service.exe` as `localService`, `auto`, with
`--config C:\ProgramData\SecretPrinter\secretprinter.json --log-file
C:\ProgramData\SecretPrinter\secretprinter.log --service`. On each machine
`scripts/New-Msix.ps1` made the folder from a clone:

| Machine | Commit | Runtime carried | Packed |
| --- | --- | --- | --- |
| win10dev | `59434cf`, the branch of pull request 8 | Microsoft.NETCore.App 10.0.16 | Yes, with makeappx 10.0.28000; `Test-Msix.ps1` passed it |
| FIOS-STB-01 | `fb7dcb7`, `main` after pull request 8 | Microsoft.NETCore.App 10.0.12 | No: the script stopped because FIOS-STB-01 has no Windows SDK, so no `makeappx.exe`. It had already put `AppxManifest.xml` and the three logos in the folder, which was all registering needed |

Each was registered with `Add-AppxPackage -Register <folder>\AppxManifest.xml`
from an Administrator PowerShell, with developer mode on. `Get-AppxPackage`
on win10dev gave version `0.7.0.0` and `SignatureKind` `None`. Nothing was
signed.

## What Windows made of it

`sc.exe qc SecretPrinter` read the same on both machines, but for the folder:

- `TYPE 210 WIN32_PACKAGED_PROCESS`, where the service of `docs/operating.md`'s
  `sc.exe` line is `10 WIN32_OWN_PROCESS`;
- `START_TYPE 2 AUTO_START`;
- `BINARY_PATH_NAME`: `SecretPrinter.Service.exe` in the registered folder,
  followed by the three arguments as the manifest gives them;
- `DEPENDENCIES staterepository`, which the manifest does not name: Windows
  added it;
- `SERVICE_START_NAME NT AUTHORITY\LocalService`.

The registered folder was under `C:\Users\edwes` on both machines, a profile
folder `LocalService` is not normally granted, and the service ran from it.
Why it could has not been read.

## What the service did

**win10dev**, which has no configuration: the service started at 17:14:08Z,
when the package was registered, and wrote to
`C:\ProgramData\SecretPrinter\secretprinter.log` its version line,
`0.7.0+59434cf11d88b564ebb059c4ca90f5c0bfa155cb`, then that there was no
configuration file and that it would not start, and told the service control
manager so. That is what the zip install does with no configuration. The log
was read from that path by an Administrator shell outside the package, so the
write was not redirected elsewhere.

**FIOS-STB-01**, with the configuration it has run on since 2026-09: the zip
install's service was stopped and deleted first, and the two firewall rules of
`docs/operating.md` were pointed at `SecretPrinter.Service.exe` in the
registered folder, since they name the program. The package was registered at
about 17:23:49Z. `Get-Service` gave `Running`. The log gave, in the order of
any start: the advertisement copied from the printer with what was dropped and
why, answering on the client-side Wi-Fi adapter, the probe for the advertised
names clear at 17:23:50Z, `Announced. Answering queries.` at 17:23:52Z, and
print jobs accepted on IPv4 and IPv6 link-local. The first lines of that start,
with its version line, were not in the lines read.

From 17:25:46Z an iPhone connected. Three connections completed, of 810 or
1,408 bytes sent and 1,056 or 2,644 received, the size of status queries. Four
more were accepted at 17:25:47Z, the printer located from the cache, and each
was relaying at 17:25:48Z with `encryption to printer: TLS 1.2, certificate
matched the pinned fingerprint`. Their completions were not in the lines read.
Whether a page printed was not recorded when this was written.

## Removal, and putting the release back

On both machines `Get-AppxPackage -Name 7eada717-64ac-4abb-9b48-8fcd37920834 |
Remove-AppxPackage` ran without error, and `sc.exe query SecretPrinter` then
gave error 1060, "The specified service does not exist as an installed
service". So removing the package stopped and removed the service; Microsoft's
pages on `desktop6:Service` do not say that it does.

On FIOS-STB-01 the release's service was then created again with the `sc.exe`
line of `docs/operating.md`, the firewall rules pointed back at
`C:\Program Files\SecretPrinter\SecretPrinter.Service.exe`, the service started
(`START_PENDING`, at 17:26:38Z it logged its configuration), and developer mode
turned off. Its version line was not in the lines read.

## What this shows, and what it does not

It shows that the manifest is accepted by Windows 10 22H2 (build 19045) as
written, that `packagedServices` alone is enough for a `localService` service,
that the service gets its arguments, account and start type from the manifest,
that the packaged service can write to `C:\ProgramData\SecretPrinter`, that it
answers, announces and relays as the zip install does on FIOS-STB-01, and that
removing the package removes the service.

It does not show:

- that a **signed** `.msix` file installs: none was made, and Windows does not
  install an unsigned one from the file. That is Task 12;
- that the service starts at **boot** from the package: neither machine was
  restarted with it registered;
- an **update** from one package version to the next, or from the zip install
  to the package without deleting the service by hand;
- whether a package installed from a `.msix` file, rather than registered from
  a folder, runs from `C:\Program Files\WindowsApps` with the same result;
- why `LocalService` could run the program from a folder under a user profile.

## Two corrections to `docs/operating.md` this run found

- Its section "As an MSIX package" did not say that the firewall rules name the
  program, so they must be pointed at the registered folder for the trial and
  back afterwards. On FIOS-STB-01 they were, from the steps Claude gave in the
  conversation.
- It did not say that making the `.msix` needs the Windows SDK, and that
  registering the folder does not.

Both are corrected in the same commit as this finding.
