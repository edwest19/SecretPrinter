# Verification evidence

*Written by Claude (Anthropic model, Claude Opus 4.5) at the direction of Edwin
West. Reviewed by a human before merge.*

*The REQ-SEC-006 entry updated by Claude (Anthropic model, Claude Opus 5) at the
direction of Edwin West, 2026-09-21, when running as `LocalService` was measured.
Reviewed by a human before merge.*

*The REQ-SEC-010 entry updated by Claude (Anthropic model, Claude Opus 5) at the
direction of Edwin West, 2026-09-22, when a fifth disclosure was added to the
README. Reviewed by a human before merge.*

*The REQ-LIF-007 entry added by Claude (Anthropic model, Claude Opus 5.5) at the
direction of Edwin West, 2026-09-22, after the change was measured on
FIOS-STB-01. Reviewed by a human before merge.*

*The REQ-DIST-011 row under "Not yet evidenced" added by Claude (Anthropic
model, Claude Opus 5.5) at the direction of Edwin West, 2026-10-03. The
requirement was uncovered before then and was missing from that list. Reviewed
by a human before merge.*

*The REQ-DIST-011 entry added, and its row under "Not yet evidenced" removed, by
Claude (Anthropic model, Claude Opus 5.5) at the direction of Edwin West,
2026-10-04, after a folder made by `publish-release.ps1` was run on a machine
with no .NET installed. Reviewed by a human before merge.*

*The REQ-DIST-004 and REQ-DIST-006 rows under "Not yet evidenced" reworded by
Claude (Anthropic model, Claude Opus 5.5) at the direction of Edwin West,
2026-10-04, when the release workflow and `CHANGELOG.md` were written. They had
said that neither existed. Both requirements are still uncovered. The
REQ-DIST-004 row was corrected the same day, after the workflow's first run: it
had said the workflow had never run. Reviewed by a human before merge.*

*The REQ-DIST-004, REQ-DIST-005 and REQ-DIST-006 entries added, and their rows
under "Not yet evidenced" removed, by Claude (Anthropic model, Claude Opus 5.5)
at the direction of Edwin West, 2026-10-04, after the release workflow signed a
trial build and Edwin checked the signatures on a downloaded copy. Reviewed by a
human before merge.*

*The REQ-DIST-011 entry corrected by Claude (Anthropic model, Claude Opus 5.5)
at the direction of Edwin West, 2026-10-05. Among its limits it had said "the
configuration tool must be added to the script when it exists". On 2026-10-05
Edwin decided that this repository will have no configuration tool (README open
question 9), so that clause was removed. Nothing else in the entry changed.
Reviewed by a human before merge.*

*The REQ-DIST-004 entry corrected by Claude (Anthropic model, Claude Opus 5.5)
at the direction of Edwin West, 2026-10-06. Among its limits it had said "the
signed programs were not run". They were run that day, and the entry now says
so and names the finding. Reviewed by a human before merge.*

*The REQ-DIST-011 entry corrected by Claude (Anthropic model, Claude Opus 5.5)
at the direction of Edwin West, 2026-10-06. It had said the folder was made "at
`26ddfbe`"; its files are stamped `0ae262d` and were written four minutes
before `26ddfbe` was committed, and the two commits compile the same source.
Among its limits it had said "no release workflow has run the script", which
stopped being true on 2026-10-04, and "starting at boot and updating were not
exercised", which they were on 2026-10-06. Reviewed by a human before merge.*

*Four entries corrected by Claude (Anthropic model, Claude Opus 5.5) at the
direction of Edwin West, 2026-10-07, when the README was read against the code
and the findings ([finding](findings/2026-10-07-the-readme-was-read-against-the-code.md)).
REQ-SEC-009 said "No project file contains a `PackageReference`"; one does,
and the README has named it since the service was given it. REQ-SEC-010 said
"the first of five disclosures"; there are now six. REQ-OBS-005 gained
`docs/operating.md` as a second artifact, when the requirement was reworded to
say where the note is. REQ-SEC-006 said `LocalService` "has been measured on
that one machine only". Reviewed by a human before merge.*

*The REQ-DIST-004 and REQ-DIST-006 rows each given a second or fourth artifact
and a closing note by Claude (Anthropic model, Claude Opus 5.5) at the
direction of Edwin West, 2026-10-07, after the release workflow published the
pre-release `0.1.0-rc.3`
([finding](findings/2026-10-07-the-release-workflow-published-a-pre-release.md)).
Reviewed by a human before merge.*

*The REQ-DIST-005 row given a second artifact and a closing note by Claude
(Anthropic model, Claude Opus 5.5) at the direction of Edwin West, 2026-10-08,
after both checks were run on the published pre-release downloaded with a
browser ([finding](findings/2026-10-08-the-published-pre-release-was-installed-from-nothing-by-the-document.md)).
Reviewed by a human before merge.*

*The REQ-DIST-004 row given a third artifact and a second closing note, and
the REQ-DIST-006 and REQ-DIST-011 rows reworded where they said no release
existed, by Claude (Anthropic model, Claude Opus 5.5) at the direction of Edwin
West, 2026-10-08, in the commit that sets the version to 0.1.0. Each says what
it said before.
Reviewed by a human before merge.*

*The REQ-DIST-004, REQ-DIST-005 and REQ-DIST-006 rows each given one more
artifact and a closing note by Claude (Anthropic model, Claude Opus 5.5) at the
direction of Edwin West, 2026-10-08, after release 0.1.0 was published and a
downloaded copy was checked
([finding](findings/2026-10-08-the-first-release-was-published.md)).
Reviewed by a human before merge.*

*The REQ-DIST-005 row given one more artifact and a closing note by Claude
(Anthropic model, Claude Opus 5.5) at the direction of Edwin West, 2026-10-09,
after both checks were run on release 0.1.0 on FIOS-STB-01, on Windows 10
([finding](findings/2026-10-09-the-first-release-replaced-a-build-from-source-on-fios-stb-01.md)).
Reviewed by a human before merge.*

*The REQ-DIST-004, REQ-DIST-005 and REQ-DIST-006 rows each given one more
artifact and a closing note by Claude (Anthropic model, Claude Opus 5.5) at the
direction of Edwin West, 2026-10-11, after release 0.2.0 was published and
checked and installed on FIOS-STB-01
([finding](findings/2026-10-11-the-second-release-was-published-and-installed-on-fios-stb-01.md)).
Reviewed by a human before merge.*

*The REQ-DIST-004, REQ-DIST-005 and REQ-DIST-006 rows each given one more
artifact and a closing note by Claude (Anthropic model, Claude Opus 5.5) at the
direction of Edwin West, 2026-10-15, after release 0.3.0 was published and
checked and installed on FIOS-STB-01
([finding](findings/2026-10-15-the-third-release-was-published-and-installed-on-fios-stb-01.md)).
Reviewed by a human before merge.*

*The REQ-DIST-006 row given a closing note by Claude (Anthropic model, Claude
Opus 5.5) at the direction of Edwin West, 2026-10-20, when the release workflow
began adding a section of its own to the release notes. Reviewed by a human
before merge.*

*The REQ-DIST-004, REQ-DIST-005 and REQ-DIST-006 rows each given one more
artifact and a closing note by Claude (Anthropic model, Claude Opus 5.5) at the
direction of Edwin West, later on 2026-10-20, after release 0.4.0 was published
and checked and installed on FIOS-STB-01
([finding](findings/2026-10-20-the-fourth-release-was-published-and-installed-on-fios-stb-01.md));
in the REQ-DIST-006 row, the note of earlier that day, which ended "Not yet run
on GitHub.", now says that it did until then. Reviewed by a human before
merge.*

*The REQ-DIST-004, REQ-DIST-005 and REQ-DIST-006 rows each given one more
artifact and a closing note by Claude (Anthropic model, Claude Opus 5.5) at the
direction of Edwin West, 2026-10-25, after release 0.5.0 was published and
checked and installed on FIOS-STB-01
([finding](findings/2026-10-25-the-fifth-release-was-published-and-installed-on-fios-stb-01.md)).
Reviewed by a human before merge.*

*The REQ-DIST-004, REQ-DIST-005 and REQ-DIST-006 rows each given one more
artifact and a closing note by Claude (Anthropic model, Claude Opus 5.5) at the
direction of Edwin West, 2026-10-30, after release 0.6.0 was published and
checked and installed on FIOS-STB-01
([finding](findings/2026-10-30-the-sixth-release-was-published-and-installed-on-fios-stb-01.md)).
Reviewed by a human before merge.*

*The REQ-DIST-004, REQ-DIST-005 and REQ-DIST-006 rows each given one more
artifact and a closing note by Claude (Anthropic model, Claude Opus 5.5) at the
direction of Edwin West, 2026-12-15, after release 0.7.0 was published and
checked and installed on FIOS-STB-01
([finding](findings/2026-12-15-the-seventh-release-was-published-and-installed-on-fios-stb-01.md)).
Reviewed by a human before merge.*

Some requirements in [README.md](../README.md) cannot be satisfied by code.
"Release binaries are signed" and "CI runs the specification checker" are
properties of the build and release process; no attribute on a class will ever
satisfy them.

This document records how those requirements are satisfied instead. It is read
by `tools/SecretPrinter.SpecCheck`, which treats an entry here as coverage —
**but only after confirming every artifact path named actually exists.**

## Rules

1. **Every entry names at least one artifact**, by repository-relative path. An
   entry with no artifact is an assertion, not evidence, and SpecCheck ignores
   it — leaving the requirement uncovered, which is the honest outcome.
2. **Paths are checked on every run.** If a file is renamed, moved or deleted,
   the entry is reported as `EVIDENCE BROKEN` and the check fails. Evidence
   cannot rot silently.
3. **Nothing is listed here before it exists.** A requirement whose artifact has
   not been built yet stays at `NOT IMPLEMENTED`. Writing a speculative entry
   would be the exact dishonesty this mechanism exists to prevent.
4. **Code coverage beats evidence.** Where a requirement has both an
   implementation and a test, SpecCheck reports it as code-covered and this
   entry becomes supporting context rather than the basis of the claim.

## What an entry proves

That the artifact exists and someone wrote down why it satisfies the
requirement. **Not** that the artifact does what the entry says it does.
SpecCheck confirms the reference is live; a reader confirms it is true.

Requirements covered this way are counted separately in every run, so the
proportion resting on evidence rather than tests is always visible.

---

## Evidence

| Requirement | Artifacts | How it is satisfied |
| --- | --- | --- |
| REQ-DIST-001 | `global.json` | Pins the SDK to the 10.0 band with `rollForward: latestFeature`, so every machine and CI build uses .NET 10 (LTS). Verified selecting 10.0.111 and 10.0.303 on different hosts. |
| REQ-DIST-002 | `Directory.Build.props` | Sets `TreatWarningsAsErrors`, `EnableNETAnalyzers` and `AnalysisLevel` for every project from one place. Individual project files no longer carry their own copies, so the setting cannot be quietly relaxed for one project. |
| REQ-DIST-007 | `src/SecretPrinter.Dns/DnsMessage.cs` | The single analyzer suppression in the repository — CA1720 on `DnsRecordType`, because `PTR` is the IANA name for DNS record type 12 — is applied at the declaration with a written justification. No global suppression file exists. |
| REQ-SEC-009 | `src/SecretPrinter.Dns/SecretPrinter.Dns.csproj`, `src/SecretPrinter.Spec/SecretPrinter.Spec.csproj`, `tools/SecretPrinter.Probe/SecretPrinter.Probe.csproj`, `tools/SecretPrinter.Listen/SecretPrinter.Listen.csproj`, `tools/SecretPrinter.SpecCheck/SecretPrinter.SpecCheck.csproj` | None of these five project files contains a `PackageReference`, and nor does any other project file but one: `src/SecretPrinter.Service/SecretPrinter.Service.csproj` declares `System.ServiceProcess.ServiceController`, which the README documents and justifies under Dependencies, as the requirement asks of any package. Every other dependency is the .NET base class library or another project in this repository. Re-check by searching the project files for `PackageReference`; one file holds it. |
| REQ-SEC-010 | `README.md` | The statement that print job data passes through the proxy host appears in "Read this before installing", above the table of contents, as the first of six disclosures. |
| REQ-SEC-015 | `README.md` | The fourth disclosure in "Read this before installing", above the table of contents, states that the job is plain IPP between the client and the proxy and TLS between the proxy and the printer, and names the proxy as the point where it becomes encrypted. Section 3 repeats it against the architecture diagram, where step 4 is marked plaintext and step 5 TLS. |
| REQ-OBS-005 | `tools/SecretPrinter.Listen/README.md`, `docs/operating.md` | The listening tool's README carries a "Privacy note" section warning that captured mDNS traffic contains household device names, and instructing the reader to review output before publishing it. The tool prints the same warning in its `--help` text. `docs/operating.md`, under "Reading the log", says the service's log file holds addresses and the names of devices seen on both networks, and is to be treated like any other record of who was on the network. |
| REQ-DIST-008 | `docs/verification.md` | This document. Recursive by construction: the requirement to record non-code evidence is itself satisfied by the file that records it, and SpecCheck confirms the file exists. |
| REQ-LIF-001 | `docs/findings/2026-09-04-windows-service-run.md`, `src/SecretPrinter.Service/WindowsService.cs` | The unit tests cover the start and stop semantics, but not the control-manager handshake, which no test can reach. That half rests on a recorded run: `sc.exe create`, `start` reaching `STATE : 4 RUNNING`, and `stop` accepted. Stop reached `STATE : 1 STOPPED` with exit code 0, so the shutdown path ran to completion within its timeout. Whether the goodbye records reached the network is noted in the finding as still unobserved. |
| REQ-SEC-006 | `docs/findings/2026-09-04-service-runs-unelevated.md`, `docs/findings/2026-09-18-running-as-localservice.md`, `docs/operating.md` | Measured, not assumed: the service bound UDP 5353 with `SO_REUSEADDR`, joined the multicast group on two interfaces, bound TCP 631 and relayed print jobs, all from an unelevated session with standard-user privileges. Since 2026-09-18 it has run as a Windows service under `NT AUTHORITY\LocalService` on FIOS-STB-01, and on 2026-09-21 it bound its sockets, joined both multicast groups, opened TLS to the printer and relayed printed pages under that account. The operating guide states both. On a second machine, running Windows 11, the service was registered under `LocalService`, started and printed on 2026-10-04 and 2026-10-06; the account of the running process was not read there (`docs/findings/2026-10-06-a-signed-service-was-updated-started-at-boot-and-uninstalled.md`). |
| REQ-DIST-003 | `.github/workflows/ci.yml` | Builds the solution in Release with warnings as errors, discovers every `tests/*.Tests` project and runs it with `--results`, then runs SpecCheck with all of those files and fails the job on a non-zero exit. Suite discovery is enumerated rather than listed so a missing `--test-results` flag cannot under-report coverage. |
| REQ-DIST-010 | `tests/SecretPrinter.TestKit/TestHarness.cs`, `tools/SecretPrinter.SpecCheck/CoverageMatrix.cs` | The harness records each exercised assembly's module version id; SpecCheck compares them against the assemblies it scans and fails on any mismatch. Verified by editing a source file, rebuilding without re-running the tests, and confirming the check named the rebuilt assembly and failed. |
| REQ-LIF-007 | `docs/findings/2026-09-22-a-refused-start-is-reported-as-a-timeout.md`, `src/SecretPrinter.Service/RefusedStartService.cs`, `src/SecretPrinter.Service/Program.cs` | No test can reach the control manager, so this rests on a recorded run. On FIOS-STB-01, with `937de66` installed and the printer-side adapter disconnected, `Start-Service` failed and returned within three seconds; the service log recorded the refusal and its reason at 21:00:13Z; the System log recorded event 7023, "terminated with the following error: An exception occurred in the service when handling the control request", in the same second, with no 7009 timeout and no "timely fashion"; and `sc.exe query` reported `WIN32_EXIT_CODE : 1064`. Before the change, each of nine refusals was recorded as a timeout, event 7009, with event 7000 "did not respond ... in a timely fashion". Measured for one kind of refusal, the adapter being down, on one machine. |
| REQ-DIST-009 | `tools/SecretPrinter.SpecCheck/TestResultsDocument.cs`, `tests/SecretPrinter.TestKit/TestHarness.cs` | The harness records PASS/FAIL/SKIP per requirement; SpecCheck counts a requirement as tested only on a recorded PASS, and reports `TEST DID NOT RUN` otherwise. Verified by flipping a PASS to FAIL in a results file and confirming the requirement lost its coverage. |
| REQ-DIST-011 | `publish-release.ps1`, `docs/findings/2026-10-04-a-release-folder-printed-on-a-machine-with-no-dotnet.md`, `docs/operating.md` | The script publishes the service and the probe self-contained for `win-x64` into one folder, and fails unless each program's `runtimeconfig.json` lists an included runtime. A folder it made was run on 2026-10-04 on a machine from which every .NET SDK and runtime had been removed: the service printed for an iPhone from a console window, and again installed as a service under `LocalService`, and the probe listed the printer's instances. `docs/operating.md` gives the release form of each step, and nothing a release needs uses the `dotnet` command. Limits: the probe is the only tool the documentation names. (Corrected 2026-10-08 by Claude, Claude Opus 5.5, in the commit that sets the version to 0.1.0: the limits began "no release exists yet".) The release workflow has run the script, for the trial tag `v0.1.0-rc.2` on 2026-10-04 (`docs/findings/2026-10-04-the-release-workflow-signed-a-build.md`). Updating an installed service, starting at boot and uninstalling were exercised on 2026-10-06 with the folder that run signed, which was not a release (`docs/findings/2026-10-06-a-signed-service-was-updated-started-at-boot-and-uninstalled.md`). |
| REQ-DIST-004 | `.github/workflows/release.yml`, `docs/findings/2026-10-04-the-release-workflow-signed-a-build.md`, `docs/findings/2026-10-07-the-release-workflow-published-a-pre-release.md`, `docs/findings/2026-10-08-the-published-pre-release-was-installed-from-nothing-by-the-document.md`, `docs/findings/2026-10-08-the-first-release-was-published.md`, `docs/findings/2026-10-11-the-second-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-10-15-the-third-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-10-20-the-fourth-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-10-25-the-fifth-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-10-30-the-sixth-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-12-15-the-seventh-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-12-16-the-eighth-release-was-published-and-installed-on-fios-stb-01.md` | The sign job signs SecretPrinter's own `.exe` and `.dll` files with Azure Artifact Signing, the service the requirement calls by its earlier name, signing in by OpenID Connect with no stored secret. It fails unless every `.exe` and `.dll` in the folder then carries a valid signature, with SecretPrinter's under the one expected name and each with a timestamp, and unless no other file changed. Measured 2026-10-04 on the trial tag `v0.1.0-rc.2`: twelve files signed as `CN=Edwin West, O=Edwin West, L=Huntington, S=ny, C=US`, read by Edwin on a downloaded copy. Limits, in the finding: no release has been published, the job that publishes has never run, and the signed programs had not been run when that finding was written. They were first run on 2026-10-06, when an iPhone printed through them (`docs/findings/2026-10-06-a-signed-release-folder-was-configured-by-hand-and-printed.md`). (Added 2026-10-07 by Claude, Claude Opus 5.5: on that day the workflow ran for `v0.1.0-rc.3`, signed twelve files under the same name, and published them as a pre-release; the job that publishes ran for the first time. The signatures in the published zip had not been read on a downloaded copy when this was written. The second finding named in this row records it.) (Added 2026-10-08 by Claude, Claude Opus 5.5: they were read on 2026-10-08, on a copy of the published zip downloaded with a browser: every `.exe` and `.dll` `Valid`, SecretPrinter's twelve under the expected name, each timestamped. The third finding named in this row records it.) (Added later the same day by Claude, Claude Opus 5.5: the workflow ran for `v0.1.0`, signed twelve files under the same name, and published release 0.1.0; a copy downloaded with a browser read every `.exe` and `.dll` `Valid` and timestamped. The fourth finding named in this row records it.) (Added 2026-10-11 by Claude, Claude Opus 5.5: the workflow ran for `v0.2.0`, signed twelve files under the same name, and published release 0.2.0; a copy downloaded with `curl.exe` on FIOS-STB-01 read every `.exe` and `.dll` `Valid` and timestamped. The fifth finding named in this row records it.) (Added 2026-10-15 by Claude, Claude Opus 5.5: the workflow ran for `v0.3.0`, signed twelve files under the same name, and published release 0.3.0; a copy downloaded with `curl.exe` on FIOS-STB-01 read every `.exe` and `.dll` `Valid` and timestamped. The sixth finding named in this row records it.) (Added 2026-10-20 by Claude, Claude Opus 5.5: the workflow ran for `v0.4.0`, signed twelve files under the same name, and published release 0.4.0; a copy downloaded with `curl.exe` on FIOS-STB-01 read every `.exe` and `.dll` `Valid` and timestamped. The seventh finding named in this row records it.) (Added 2026-10-25 by Claude, Claude Opus 5.5: the workflow ran for `v0.5.0`, signed twelve files under the same name, and published release 0.5.0; a copy downloaded with `curl.exe` on FIOS-STB-01 read every `.exe` and `.dll` `Valid` and timestamped. The eighth finding named in this row records it.) (Added 2026-10-30 by Claude, Claude Opus 5.5: the workflow ran for `v0.6.0`, signed twelve files under the same name, and published release 0.6.0; a copy downloaded with `curl.exe` on FIOS-STB-01 read every `.exe` and `.dll` `Valid` and timestamped. The ninth finding named in this row records it.) (Added 2026-12-15 by Claude, Claude Opus 5.5: the workflow ran for `v0.7.0`, signed twelve files under the same name, and published release 0.7.0; a copy downloaded with `curl.exe` on FIOS-STB-01 read every `.exe` and `.dll` `Valid`; timestamps were not printed. The tenth finding named in this row records it.) (Added later on 2026-12-16 by Claude, Claude Opus 5.5: the workflow ran for `v0.8.0`, signed twelve files under the same name and the `.msix`, and published release 0.8.0; on FIOS-STB-01 a copy of the `.msix` downloaded with `curl.exe` read `Valid` as Edwin West. The zip was not read on a downloaded copy. The finding of 0.8.0 named in this row records it.) |
| REQ-DIST-005 | `docs/operating.md`, `docs/findings/2026-10-08-the-published-pre-release-was-installed-from-nothing-by-the-document.md`, `docs/findings/2026-10-08-the-first-release-was-published.md`, `docs/findings/2026-10-09-the-first-release-replaced-a-build-from-source-on-fios-stb-01.md`, `docs/findings/2026-10-11-the-second-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-10-15-the-third-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-10-20-the-fourth-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-10-25-the-fifth-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-10-30-the-sixth-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-12-15-the-seventh-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-12-16-the-eighth-release-was-published-and-installed-on-fios-stb-01.md` | The section "Checking a release before you install it" gives two checks, the zip's SHA-256 against the published one and the signature on every program file, names the signer to expect, and states that a SecretPrinter file that is unsigned or signed under another name is not an official release. Both commands were run on the signed trial build on 2026-10-04. (Added 2026-10-08 by Claude, Claude Opus 5.5: both were run again that day, as the section prints them, on the published pre-release `0.1.0-rc.3`, downloaded with a browser on a second machine; the hashes were the same and every signature read `Valid` under the expected signers. The finding named in this row records it.) (Added later the same day by Claude, Claude Opus 5.5: both were run on release 0.1.0 itself, downloaded with a browser, with the same results; the second finding named in this row records it.) (Added 2026-10-09 by Claude, Claude Opus 5.5: both were run on release 0.1.0 on FIOS-STB-01, the first time on Windows 10, downloaded with `curl.exe` in an SSH session, as the section prints them, with the same results, and check 2 again on the installed folder; the third finding named in this row records it.) (Added 2026-10-11 by Claude, Claude Opus 5.5: both were run on release 0.2.0 on FIOS-STB-01, downloaded with `curl.exe`, as the section prints them, with the same results, and check 2 again on the installed folder; the fourth finding named in this row records it.) (Added 2026-10-15 by Claude, Claude Opus 5.5: both were run on release 0.3.0 on FIOS-STB-01, downloaded with `curl.exe`, as the section prints them, with the same results, and check 2 again on the installed folder; the fifth finding named in this row records it.) (Added 2026-10-20 by Claude, Claude Opus 5.5: both were run on release 0.4.0 on FIOS-STB-01, downloaded with `curl.exe`, as the section prints them, with the same results, and check 2 again on the installed folder; the sixth finding named in this row records it.) (Added 2026-10-25 by Claude, Claude Opus 5.5: both were run on release 0.5.0 on FIOS-STB-01, downloaded with `curl.exe`, as the section prints them, with the same results, and check 2 again on the installed folder; the seventh finding named in this row records it.) (Added 2026-10-30 by Claude, Claude Opus 5.5: both were run on release 0.6.0 on FIOS-STB-01, downloaded with `curl.exe`, as the section prints them, with the same results, and check 2 again on the installed folder; the eighth finding named in this row records it.) (Added 2026-12-15 by Claude, Claude Opus 5.5: both were run on release 0.7.0 on FIOS-STB-01, downloaded with `curl.exe`, as the section prints them, with the same results; check 2 was not run again on the installed folder. The ninth finding named in this row records it.) (Added later on 2026-12-16 by Claude, Claude Opus 5.5: for release 0.8.0 the two checks of "From the MSIX of a release", the same two on the `.msix`, were run on FIOS-STB-01 on a copy downloaded with `curl.exe`: the hashes matched and the signature read `Valid` as Edwin West. The finding of 0.8.0 named in this row records it.) |
| REQ-DIST-006 | `.github/workflows/release.yml`, `CHANGELOG.md`, `Directory.Build.props`, `docs/findings/2026-10-07-the-release-workflow-published-a-pre-release.md`, `docs/findings/2026-10-08-the-first-release-was-published.md`, `docs/findings/2026-10-11-the-second-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-10-15-the-third-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-10-20-the-fourth-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-10-25-the-fifth-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-10-30-the-sixth-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-12-15-the-seventh-release-was-published-and-installed-on-fios-stb-01.md`, `docs/findings/2026-12-16-the-eighth-release-was-published-and-installed-on-fios-stb-01.md` | The release workflow runs only for a tag, and its first job fails unless the tag matches `<Version>` in `Directory.Build.props` and `CHANGELOG.md` has exactly one dated heading for that version with text under it; that text becomes the release notes. The check passed for both trial tags on 2026-10-04. Its refusals (a tag that does not match, a missing, duplicated or empty entry) were exercised in Claude's container and not on GitHub. `0.1.0` is the first version meant as a release; like every version, it can only be published from a tagged commit with a changelog entry. (Corrected 2026-10-08 by Claude, Claude Opus 5.5, in the commit that sets the version to 0.1.0: this sentence read "No release has been published yet; when one is, it can only be a tagged commit with a changelog entry.") (Added later the same day by Claude, Claude Opus 5.5: the check passed for `v0.1.0`, and release 0.1.0 was published from that tagged commit with its changelog entry as the notes; the second finding named in this row records it.) (Added 2026-10-07 by Claude, Claude Opus 5.5: the check passed a third time that day, for `v0.1.0-rc.3`, and a pre-release was published from that tagged commit with its changelog entry as the notes; the finding named in this row records it.) (Added 2026-10-11 by Claude, Claude Opus 5.5: the check passed for `v0.2.0`, and release 0.2.0 was published from that tagged commit with its changelog entry as the notes; the third finding named in this row records it.) (Added 2026-10-15 by Claude, Claude Opus 5.5: the check passed for `v0.3.0`, and release 0.3.0 was published from that tagged commit with its changelog entry as the notes; the fourth finding named in this row records it.) (Added 2026-10-20 by Claude, Claude Opus 5.5: from the next release, the workflow adds a section of its own after that text, "Built with", naming the .NET SDK it built with and the .NET runtime the folder carries; the notes are then the changelog entry and that section. It ended "Not yet run on GitHub." until later that day.) (Added later the same day by Claude, Claude Opus 5.5: the check passed for `v0.4.0`, and release 0.4.0 was published from that tagged commit with its changelog entry as the notes, followed by the section "Built with", which named .NET SDK 10.0.402 and the runtime Microsoft.NETCore.App 10.0.13; the fifth finding named in this row records it.) (Added 2026-10-25 by Claude, Claude Opus 5.5: the check passed for `v0.5.0`, and release 0.5.0 was published from that tagged commit with its changelog entry as the notes, followed by the section "Built with", which named .NET SDK 10.0.403 and the runtime Microsoft.NETCore.App 10.0.14. One sentence of that entry, on Microsoft's latest .NET release, was untrue, and a correction was added to the published notes after publishing. The sixth finding named in this row records it.) (Added 2026-10-30 by Claude, Claude Opus 5.5: the check passed for `v0.6.0`, and release 0.6.0 was published from that tagged commit with its changelog entry as the notes, followed by the section "Built with", which named .NET SDK 10.0.403 and the runtime Microsoft.NETCore.App 10.0.14. The seventh finding named in this row records it.) (Added 2026-12-15 by Claude, Claude Opus 5.5: the check passed for `v0.7.0`, and release 0.7.0 was published from that tagged commit with its changelog entry as the notes, followed by the section "Built with", which named .NET SDK 10.0.405 and the runtime Microsoft.NETCore.App 10.0.16. The eighth finding named in this row records it.) (Added later on 2026-12-16 by Claude, Claude Opus 5.5: the check passed for `v0.8.0-rc.1` and for `v0.8.0`, and both were published from those tagged commits with their changelog entries as the notes, followed by "Built with", which named .NET SDK 10.0.405 and Microsoft.NETCore.App 10.0.16. The finding of 0.8.0 named in this row records it.) |
| REQ-DIST-012 | `packaging/msix/Package.appxmanifest`, `docs/findings/2026-12-16-the-service-ran-from-an-msix-package-on-two-machines.md`, `tests/SecretPrinter.Service.Tests/ManifestRulesTests.cs`, `scripts/Test-Msix.ps1` | The manifest declares `rescap:Capability` `runFullTrust` and `packagedServices` and nothing else, and one `desktop6:Extension` of category `windows.service` under its application, whose `desktop6:Service` is `SecretPrinter`, `localService`, `auto`, with the arguments the requirement gives. `ManifestRulesTests` fails on any other capability or service declaration; on 2026-12-16 it was shown to fail on this PC (win10dev) with `localSystem` and `localSystemServices` put in, and to pass with the manifest as committed. `Test-Msix.ps1` checks the same on the copy inside a packed package. (Added 2026-12-16 by Claude, Claude Opus 5.5. Whether Windows registers and runs the service as declared had not been measured.) (Added later on 2026-12-16 by Claude, Claude Opus 5.5: it was measured that day, registering the unpacked folder with developer mode on, on win10dev and on FIOS-STB-01. Windows made the service as declared, `WIN32_PACKAGED_PROCESS`, `AUTO_START`, `NT AUTHORITY\LocalService`, with the arguments; on FIOS-STB-01 it announced the printer and opened an iPhone's connections to the printer over TLS (no page is shown to have printed through it; the page printed that day went through release 0.7.0, put back afterwards); removing the package removed the service. The finding named in this row records it. A signed `.msix` installed from the file has not been tried.) |
| REQ-DIST-013 | `packaging/msix/Package.appxmanifest`, `tests/SecretPrinter.Service.Tests/ManifestRulesTests.cs`, `scripts/Test-Msix.ps1` | The manifest's `Identity` is `x64`, with Edwin West's publisher and version `0.7.0.0`; `ManifestRulesTests` fails unless the version is `Directory.Build.props`'s with `.0` added, and `Test-Msix.ps1` also reads the packed `SecretPrinter.Service.exe`'s PE header and fails unless it is x64. (Added 2026-12-16 by Claude, Claude Opus 5.5.) |
| REQ-DIST-014 | `.github/workflows/ci.yml`, `scripts/New-Msix.ps1`, `scripts/Test-Msix.ps1` | The `msix` job of CI runs `New-Msix.ps1`, which publishes the release folder with `publish-release.ps1`, adds the manifest and packs it with the Windows SDK's `makeappx.exe`, then runs `Test-Msix.ps1` on the package and fails on any problem it reports. Both scripts were run on this PC (win10dev) on 2026-12-16 with makeappx 10.0.28000: the package was made and the check passed. (Added 2026-12-16 by Claude, Claude Opus 5.5. Not yet run in CI when this was written.) (Added later on 2026-12-16 by Claude, Claude Opus 5.5: CI run 49735505794 on windows-latest ran the `msix` job on the commit of pull request 8, with makeappx 10.0.26100; the package was made and `Test-Msix.ps1` passed it.) |
| REQ-DIST-015 | `packaging/msix/Package.appxmanifest`, `docs/findings/2026-12-16-the-first-msix-pre-release-was-installed-on-fios-stb-01.md`, `tests/SecretPrinter.Service.Tests/ManifestRulesTests.cs`, `scripts/Test-Msix.ps1` | The manifest's only package-level `Extensions` child is a `desktop2:Extension` of category `windows.firewallRules` for `SecretPrinter.Service.exe`, with two `desktop2:Rule` elements: inbound UDP 5353 and inbound TCP 631, `private`. `ManifestRulesTests` fails on any other rule, profile or program; on 2026-12-16 it was shown to fail on this PC (win10dev) with the TCP rule's profile changed to `all`, and to pass as committed. `Test-Msix.ps1` checks the same in a packed package and was shown to fail on a package made before the rules were added. makeappx 10.0.28000 packed the manifest without a schema error. (Added 2026-12-16 by Claude, Claude Opus 5.5. Whether Windows creates the rules on install and removes them on uninstall had not been measured; Microsoft's pages on the element do not say.) (Added later on 2026-12-16 by Claude, Claude Opus 5.5: it was measured that day on FIOS-STB-01 with the signed package of `0.8.0-rc.1`. Installing it made two enabled rules named `SecretPrinter`, `Private Inbound UDP 5353` and `Private Inbound TCP 631`; removing it left none; installing it again made both again. The finding named in this row records it.) |
| REQ-DIST-016 | `.github/workflows/release.yml`, `docs/findings/2026-12-16-the-first-msix-pre-release-was-installed-on-fios-stb-01.md`, `scripts/New-Msix.ps1`, `scripts/Test-Msix.ps1`, `docs/findings/2026-12-16-the-eighth-release-was-published-and-installed-on-fios-stb-01.md` | The build job hands the sign job the version, the manifest and the two scripts. After the signed folder is checked and zipped, the sign job packs that folder with `New-Msix.ps1 -ReleaseFolder`, checks it with `Test-Msix.ps1`, signs it with `Azure/artifact-signing-action` under the same account and profile as the programs, checks it again, and fails unless `signtool verify /pa` succeeds and names the certificate issued to Edwin West and the signature timestamped. It writes the package's `.sha256`, and the release job checks that hash before publishing the `.msix` and its `.sha256` beside the zip. `New-Msix.ps1 -ReleaseFolder` was run on this PC on 2026-12-16 on a copy of a release folder, and refused a folder that already held a manifest. (Added 2026-12-16 by Claude, Claude Opus 5.5. Not yet run on GitHub: the next tag is its first run.) (Added later on 2026-12-16 by Claude, Claude Opus 5.5: release run 49865477516 for `v0.8.0-rc.1` passed in all three jobs and published the `.msix` and its `.sha256` beside the zip; `signtool verify /pa` gave "Successfully verified", the chain ending at Edwin West, timestamped 18:01:45Z. On FIOS-STB-01 the downloaded `.msix` matched its SHA-256, `Get-AuthenticodeSignature` read it `Valid` as Edwin West, and it installed without developer mode. The finding named in this row records it.) (Added later still on 2026-12-16 by Claude, Claude Opus 5.5: run 49881320991 did the same for `v0.8.0`, the first release to carry the `.msix`, verified and timestamped 19:16:08Z; on FIOS-STB-01 it passed both checks and installed. The finding of 0.8.0 named in this row records it.) |

---

## Not yet evidenced

Nothing, as of 2026-10-04. SpecCheck reports no binding requirement as
uncovered.

This section listed REQ-DIST-004, REQ-DIST-005 and REQ-DIST-006 until that day,
and REQ-DIST-011 until earlier the same day. A requirement with no entry is
reported by SpecCheck as `NOT IMPLEMENTED` and fails the check, and belongs here
with what it is waiting on.
