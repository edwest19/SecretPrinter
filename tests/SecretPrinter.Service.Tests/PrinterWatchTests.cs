// -----------------------------------------------------------------------------
// PrinterWatchTests.cs  (SecretPrinter.Service.Tests)
//
// Written by Claude (Anthropic model, Claude Opus 5) at the direction of Edwin
// West, for the SecretPrinter project, 2026-09-20. Reviewed by a human before
// merge.
//
// Loss_claims_nothing_it_did_not_measure corrected by Claude (Anthropic model,
// Claude Opus 5.5) at the direction of Edwin West, 2026-09-25. It forbade the
// word "off" anywhere in the log, and the watch's own line says "backing off to
// hourly", so it had failed since it was written - unseen, because until the
// same day the harness never waited for an async test. It now forbids the
// phrases that would claim the printer is off. See
// docs/findings/2026-09-25-the-test-harness-never-waited-for-an-async-test.md.
// Reviewed by a human before merge.
//
// Tests that an answer a print job's lookup obtained wakes the watch, moves
// its schedule and can report recovery, added by Claude (Anthropic model,
// Claude Opus 5.5) at the direction of Edwin West, 2026-09-25, for
// REQ-RES-008. Reviewed by a human before merge.
//
// The printer's host name in a fixture below redacted by Claude (Anthropic
// model, Claude Opus 5.5) at the direction of Edwin West, 2026-09-29. Reviewed
// by a human before merge.
//
// Tests that the watch, told the printer-side interface is usable again,
// starts its questions over while the printer is held unreachable and does
// nothing while it is reachable, added by Claude (Anthropic model, Claude Opus
// 5.5) at the direction of Edwin West, 2026-10-10, for REQ-RES-010. They wait on
// the watch's own loop as the two cases about a job's answer do. Reviewed by a
// human before merge.
//
// The test that a failure's own message is followed by one full stop, whether
// or not it brings one, added by Claude (Anthropic model, Claude Opus 5.5) at
// the direction of Edwin West, 2026-10-20. Reviewed by a human before merge.
//
// Tests that the printer heard without being asked brings it back at once
// while it is held unreachable, and changes nothing while it is reachable,
// added by Claude (Anthropic model, Claude Opus 5.5) at the direction of Edwin
// West, 2026-10-22, for REQ-RES-011. Reviewed by a human before merge.
//
// Tests that a watch which finds its answer's lifetime over, with no question
// asked in it, asks before holding the printer unreachable, added by Claude
// (Anthropic model, Claude Opus 5.5) at the direction of Edwin West,
// 2026-12-15, for REQ-RES-008, before the code. Reviewed by a human before
// merge.
//
// Purpose:
//   Holds the watch to two things: that it actually asks, and that it only
//   speaks when something changed.
//
//   The second matters more than it sounds. The outage measured on 2026-09-20
//   lasted nine hours and five minutes. A line per retry would have buried the
//   two lines that describe it. These tests assert the silence in between as
//   firmly as they assert the two lines.
//
//   The last two cases guard a defect found by reading this file on 2026-09-20,
//   after it had been written, tested and pushed: a lookup can fail without the
//   printer being asked at all, and the first version of AskAsync caught only
//   PrinterResolutionException. A SocketException would have faulted the watch
//   and taken the service down with it - worse than the fault it handles.
//
//   The clock and the waiting are both supplied, so nothing here sleeps on the
//   schedule. The two cases about a job's answer wait on the watch's own loop
//   instead: its wait never ends by itself, so the only thing that can end it
//   is the answer. They poll every 10 ms, for at most 5 s, for the loop to
//   reach the point being tested.
// -----------------------------------------------------------------------------

using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using SecretPrinter.Dns;
using SecretPrinter.Resolution;
using SecretPrinter.Spec;
using SecretPrinter.TestKit;

namespace SecretPrinter.Service.Tests;

internal static class PrinterWatchTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 9, 20, 12, 0, 0, TimeSpan.Zero);

    private static readonly DnsName Instance =
        new(["EPSON ET-3760 Series", "_ipps", "_tcp", "local"]);

    private const uint Ttl = 120;

    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _current = now;

        public override DateTimeOffset GetUtcNow() => _current;

        public void MoveTo(DateTimeOffset when) => _current = when;
    }

    /// <summary>Collects what the watch chose to say.</summary>
    private sealed class RecordingLog : IServiceLog
    {
        public List<string> Lines { get; } = [];

        public void Write(LogLevel level, string message) => Lines.Add($"{level}: {message}");
    }

    private static ResolvedPrinter Answer(DateTimeOffset at) => new(
        Instance,
        // The printer's host name, its low three bytes redacted to 000000 as in
        // docs/findings/2026-09-04-pre-publication-audit.md.
        new DnsName(["EPSON000000", "local"]),
        IPAddress.Parse("192.168.12.180"),
        631,
        [],
        at,
        Ttl);

    /// <summary>
    /// Runs the watch with a lookup scripted by <paramref name="answers"/>: true
    /// answers, false stays silent. The loop stops when the script runs out, so
    /// every case below terminates on its own.
    /// </summary>
    private static async Task<(RecordingLog Log, int Asked, PrinterReachability State)> RunAsync(
        params bool[] answers)
    {
        var clock = new TestClock(Start);
        var log = new RecordingLog();
        var reachability = new PrinterReachability(Answer(Start), clock, () => 0.0);

        int asked = 0;
        using var stop = new CancellationTokenSource();

        var watch = new PrinterWatch(
            reachability,
            _ =>
            {
                if (asked >= answers.Length)
                {
                    stop.Cancel();
                    throw new OperationCanceledException();
                }

                bool answered = answers[asked++];

                if (asked >= answers.Length)
                {
                    stop.CancelAfter(TimeSpan.Zero);
                }

                return answered
                    ? Task.FromResult(Answer(clock.GetUtcNow()))
                    : throw new PrinterResolutionException("silent, for the test");
            },
            log,
            clock,

            // No waiting: the clock simply moves to the moment the watch was
            // waiting for.
            (wait, _) =>
            {
                clock.MoveTo(clock.GetUtcNow() + wait);
                return Task.CompletedTask;
            });

        await watch.WatchAsync(stop.Token).ConfigureAwait(false);

        return (log, asked, reachability);
    }

    [TestCase("A printer that keeps answering produces no log lines at all")]
    public static async Task A_healthy_printer_is_not_narrated()
    {
        (RecordingLog log, int asked, PrinterReachability state) = await RunAsync(true, true, true);

        Assert.Equal(3, asked, "the watch must actually query on each scheduled wake");
        Assert.True(state.IsReachable, "a printer that answered three times is reachable");
        Assert.Equal(0, log.Lines.Count, "steady state is silent; only transitions are logged");
    }

    [TestCase("The printer going quiet is logged once, when the record expires")]
    public static async Task Loss_is_logged_once()
    {
        // Four unanswered reconfirmations, then the expiry, then retries.
        (RecordingLog log, _, PrinterReachability state) =
            await RunAsync(false, false, false, false, false, false, false);

        Assert.False(state.IsReachable, "five silences past the record's lifetime means unreachable");

        List<string> warnings = log.Lines.FindAll(line => line.StartsWith("Warning: "));

        Assert.Equal(1, warnings.Count, "the loss is one event, however many retries follow it");
        Assert.True(
            warnings[0].Contains("Printer unreachable", StringComparison.Ordinal),
            "the line must name what happened");
    }

    [TestCase("The watch does not blame the printer for the silence")]
    public static async Task Loss_claims_nothing_it_did_not_measure()
    {
        (RecordingLog log, _, _) = await RunAsync(false, false, false, false, false);

        string all = string.Join(" ", log.Lines);

        // Phrases rather than the bare word "off", which the line uses in
        // "backing off to hourly" and which says nothing about the printer.
        foreach (string forbidden in new[]
                 {
                     "asleep", "is off", "turned off", "switched off", "powered", "broken", "adapter",
                 })
        {
            Assert.False(
                all.Contains(forbidden, StringComparison.OrdinalIgnoreCase),
                $"silence does not establish '{forbidden}'; nothing here may claim it");
        }
    }

    [TestCase("The printer answering again is logged as recovery")]
    public static async Task Recovery_is_logged()
    {
        (RecordingLog log, _, PrinterReachability state) =
            await RunAsync(false, false, false, false, false, true);

        Assert.True(state.IsReachable, "an answer restores reachability");

        List<string> recovered =
            log.Lines.FindAll(line => line.Contains("reachable again", StringComparison.Ordinal));

        Assert.Equal(1, recovered.Count, "recovery is reported exactly once");
    }

    [TestCase("The watch asks at the moment the schedule says, not before")]
    public static async Task The_first_query_waits_for_eighty_percent()
    {
        var clock = new TestClock(Start);
        var log = new RecordingLog();
        var reachability = new PrinterReachability(Answer(Start), clock, () => 0.0);

        DateTimeOffset? askedAt = null;
        using var stop = new CancellationTokenSource();

        var watch = new PrinterWatch(
            reachability,
            _ =>
            {
                askedAt = clock.GetUtcNow();
                stop.Cancel();
                throw new OperationCanceledException();
            },
            log,
            clock,
            (wait, _) =>
            {
                clock.MoveTo(clock.GetUtcNow() + wait);
                return Task.CompletedTask;
            });

        await watch.WatchAsync(stop.Token).ConfigureAwait(false);

        Assert.Equal(
            Start + TimeSpan.FromSeconds(96),
            askedAt,
            "80% of a 120s lifetime is 96s, and the watch waits for it");
    }

    [TestCase("Cancellation ends the watch without throwing")]
    public static async Task Cancellation_returns_quietly()
    {
        var clock = new TestClock(Start);
        var log = new RecordingLog();
        var reachability = new PrinterReachability(Answer(Start), clock, () => 0.0);

        using var stop = new CancellationTokenSource();
        await stop.CancelAsync().ConfigureAwait(false);

        var watch = new PrinterWatch(
            reachability,
            _ => throw new InvalidOperationException("a cancelled watch must not query"),
            log,
            clock,
            (_, token) => Task.FromCanceled(token));

        await watch.WatchAsync(stop.Token).ConfigureAwait(false);

        Assert.Equal(0, log.Lines.Count, "a watch that never ran has nothing to report");
    }

    [TestCase("A lookup that fails before the printer is asked counts as silence")]
    public static async Task A_socket_failure_is_silence_not_a_crash()
    {
        var clock = new TestClock(Start);
        var log = new RecordingLog();
        var reachability = new PrinterReachability(Answer(Start), clock, () => 0.0);

        int asked = 0;
        using var stop = new CancellationTokenSource();

        var watch = new PrinterWatch(
            reachability,
            _ =>
            {
                if (++asked >= 5)
                {
                    stop.CancelAfter(TimeSpan.Zero);
                }

                // Exactly what the send throws when the printer-side interface
                // has lost its address, measured on FIOS-STB-01 on 2026-09-20.
                throw new SocketException((int)SocketError.AddressNotAvailable);
            },
            log,
            clock,
            (wait, _) =>
            {
                clock.MoveTo(clock.GetUtcNow() + wait);
                return Task.CompletedTask;
            });

        // The failure must not escape: a faulted watch takes the service with it.
        await watch.WatchAsync(stop.Token).ConfigureAwait(false);

        Assert.False(
            reachability.IsReachable,
            "a lookup that could not leave the machine is no evidence the printer is there");

        Assert.True(
            log.Lines.Exists(line => line.Contains("SocketException", StringComparison.Ordinal)),
            "a failure that is not an ordinary timeout must be named, not folded in quietly");

        Assert.True(
            log.Lines.Exists(line => line.Contains("Printer unreachable", StringComparison.Ordinal)),
            "the printer still becomes unreachable, by the same schedule as any other silence");
    }

    [TestCase("An unexpected failure is named and does not end the watch")]
    public static async Task An_unexpected_failure_does_not_end_the_watch()
    {
        var clock = new TestClock(Start);
        var log = new RecordingLog();
        var reachability = new PrinterReachability(Answer(Start), clock, () => 0.0);

        int asked = 0;
        using var stop = new CancellationTokenSource();

        var watch = new PrinterWatch(
            reachability,
            _ =>
            {
                asked++;

                if (asked == 1)
                {
                    throw new InvalidOperationException("something nobody predicted");
                }

                stop.CancelAfter(TimeSpan.Zero);
                return Task.FromResult(Answer(clock.GetUtcNow()));
            },
            log,
            clock,
            (wait, _) =>
            {
                clock.MoveTo(clock.GetUtcNow() + wait);
                return Task.CompletedTask;
            });

        await watch.WatchAsync(stop.Token).ConfigureAwait(false);

        Assert.True(asked >= 2, "the watch must keep asking after an unexpected failure");

        Assert.True(
            log.Lines.Exists(line => line.Contains("InvalidOperationException", StringComparison.Ordinal)),
            "an unexpected failure must be named in the log rather than swallowed");
    }

    [TestCase("A failure's own message ends its sentence once, whether or not it brings a full stop")]
    public static async Task A_failures_message_is_followed_by_one_full_stop()
    {
        var clock = new TestClock(Start);
        var log = new RecordingLog();
        var reachability = new PrinterReachability(Answer(Start), clock, () => 0.0);

        int asked = 0;
        using var stop = new CancellationTokenSource();

        var watch = new PrinterWatch(
            reachability,
            _ =>
            {
                asked++;

                if (asked == 1)
                {
                    // As Windows worded it on FIOS-STB-01: a full stop at the end.
                    throw new SocketException(
                        (int)SocketError.AddressNotAvailable, "The requested address is not valid in its context.");
                }

                if (asked == 2)
                {
                    // As Linux words the same error: none.
                    throw new SocketException((int)SocketError.AddressNotAvailable, "Cannot assign requested address");
                }

                stop.CancelAfter(TimeSpan.Zero);
                return Task.FromResult(Answer(clock.GetUtcNow()));
            },
            log,
            clock,
            (wait, _) =>
            {
                clock.MoveTo(clock.GetUtcNow() + wait);
                return Task.CompletedTask;
            });

        await watch.WatchAsync(stop.Token).ConfigureAwait(false);

        List<string> failed =
            log.Lines.FindAll(line => line.Contains("Printer lookup failed", StringComparison.Ordinal));

        Assert.Equal(2, failed.Count, "each failure is logged");
        Assert.True(
            failed[0].Contains("not valid in its context. Treated as no answer.", StringComparison.Ordinal),
            $"one full stop after a message that brings its own: {failed[0]}");
        Assert.True(
            failed[1].Contains("Cannot assign requested address. Treated as no answer.", StringComparison.Ordinal),
            $"and one after a message that does not: {failed[1]}");
        Assert.False(
            log.Lines.Exists(line => line.Contains("..", StringComparison.Ordinal)),
            "no line ends a sentence twice");
    }

    // ---- Answers that jobs obtain -------------------------------------------

    /// <summary>Polls until the watch's loop has reached the point a test needs.</summary>
    private static async Task WaitUntilAsync(Func<bool> reached, string what)
    {
        DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);

        while (!reached())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new AssertionException($"The watch did not reach this point within 5 s: {what}");
            }

            await Task.Delay(10).ConfigureAwait(false);
        }
    }

    // ---- A record that ran out with no question asked (REQ-RES-008) ----------
    //
    // Added 2026-12-15 by Claude (Anthropic model, Claude Opus 5.5), before the
    // code. A build of 795175f on FIOS-STB-01 withdrew the printer for up to
    // four seconds after each client-side wait: the watch started from a
    // startup answer whose 10-second lifetime was over, and held the printer
    // unreachable without asking it. See
    // docs/findings/2026-12-15-the-build-of-795175f-printed-from-behind-the-access-point.md.

    /// <summary>
    /// Runs a watch whose lookup is <paramref name="lookup"/> and whose first
    /// wait moves the clock on by <paramref name="oversleep"/> beyond what was
    /// asked; every later wait lasts until the test stops the watch. Records
    /// what happened, in order: "asked", "reachable" and "unreachable".
    /// </summary>
    private static async Task<(List<string> Events, RecordingLog Log, PrinterReachability State)> RunLateAsync(
        TestClock clock,
        ResolvedPrinter first,
        TimeSpan oversleep,
        Func<ResolvedPrinter?> lookup,
        Func<ConcurrentQueue<string>, PrinterReachability, bool> done)
    {
        var log = new RecordingLog();
        var reachability = new PrinterReachability(first, clock, () => 0.0);
        var events = new ConcurrentQueue<string>();
        int waits = 0;
        using var stop = new CancellationTokenSource();

        var watch = new PrinterWatch(
            reachability,
            _ =>
            {
                events.Enqueue("asked");
                return lookup() is { } answer
                    ? Task.FromResult(answer)
                    : throw new PrinterResolutionException("silent, for the test");
            },
            log,
            clock,
            (wait, token) =>
            {
                if (Interlocked.Increment(ref waits) == 1)
                {
                    clock.MoveTo(clock.GetUtcNow() + wait + oversleep);
                    return Task.CompletedTask;
                }

                return Task.Delay(Timeout.Infinite, token);
            },
            (reachable, _) =>
            {
                events.Enqueue(reachable ? "reachable" : "unreachable");
                return Task.CompletedTask;
            });

        Task watching = watch.WatchAsync(stop.Token);
        await WaitUntilAsync(() => done(events, reachability), "the watch reaching the point tested")
            .ConfigureAwait(false);
        await stop.CancelAsync().ConfigureAwait(false);
        await watching.ConfigureAwait(false);

        return ([.. events], log, reachability);
    }

    [TestCase("A watch that starts from an answer whose lifetime is over asks first, and an answer leaves the printer offered with nothing logged")]
    [Requirement("REQ-RES-008")]
    public static async Task Expired_at_start_and_answered_keeps_the_printer_offered()
    {
        // As on FIOS-STB-01 on 2026-12-15: an answer believed for 10 seconds,
        // 39 seconds old when the watch starts.
        var clock = new TestClock(Start + TimeSpan.FromSeconds(39));

        (List<string> events, RecordingLog log, PrinterReachability state) = await RunLateAsync(
            clock,
            Answer(Start) with { Ttl = 10 },
            TimeSpan.Zero,
            () => Answer(clock.GetUtcNow()) with { Ttl = 10 },
            (events, reachability) => events.Contains("asked") && reachability.RecordExpiresAt > clock.GetUtcNow())
            .ConfigureAwait(false);

        Assert.Equal("asked", events[0], "the printer is asked first");
        Assert.False(events.Contains("unreachable") || events.Contains("reachable"),
            $"and neither withdrawn nor offered again: {string.Join(", ", events)}");
        Assert.True(state.IsReachable, "it answered, so it is held reachable");
        Assert.Equal(0, log.Lines.Count, "nothing changed, so nothing is logged");
    }

    [TestCase("A watch that starts from an answer whose lifetime is over holds the printer unreachable only once the question it asks goes unanswered")]
    [Requirement("REQ-RES-008")]
    public static async Task Expired_at_start_and_unanswered_withdraws_after_asking()
    {
        var clock = new TestClock(Start + TimeSpan.FromSeconds(39));

        (List<string> events, RecordingLog log, PrinterReachability state) = await RunLateAsync(
            clock,
            Answer(Start) with { Ttl = 10 },
            TimeSpan.Zero,
            () => null,
            (events, _) => events.Contains("unreachable"))
            .ConfigureAwait(false);

        Assert.Equal("asked", events[0], "the printer is asked before any verdict");
        Assert.Equal(1, events.FindAll(e => e == "unreachable").Count, "and withdrawn once, when it does not answer");
        Assert.False(state.IsReachable, "it did not answer, so it is held unreachable");
        Assert.Equal(1, log.Lines.FindAll(line => line.Contains("Printer unreachable", StringComparison.Ordinal)).Count,
            "the loss is logged once");
    }

    [TestCase("A watch that wakes after its answer's lifetime is over, having asked nothing in it, asks first")]
    [Requirement("REQ-RES-008")]
    public static async Task Woken_late_asks_before_any_verdict()
    {
        // The first wait, for the reconfirmation at 96 s, ends 100 s late: at
        // 196 s, past the 120 s lifetime, with no question asked in it, as
        // after a machine that slept.
        var clock = new TestClock(Start);

        (List<string> events, RecordingLog log, PrinterReachability state) = await RunLateAsync(
            clock,
            Answer(Start),
            TimeSpan.FromSeconds(100),
            () => Answer(clock.GetUtcNow()),
            (events, reachability) => events.Contains("asked") && reachability.RecordExpiresAt > clock.GetUtcNow())
            .ConfigureAwait(false);

        Assert.Equal("asked", events[0], "the printer is asked first");
        Assert.False(events.Contains("unreachable") || events.Contains("reachable"),
            $"and neither withdrawn nor offered again: {string.Join(", ", events)}");
        Assert.True(state.IsReachable, "it answered, so it is held reachable");
        Assert.Equal(0, log.Lines.Count, "nothing changed, so nothing is logged");
    }

    [TestCase("A job's answer wakes the watch and moves its next query")]
    [Requirement("REQ-RES-008")]
    public static async Task A_job_answer_moves_the_next_query()
    {
        var clock = new TestClock(Start);
        var log = new RecordingLog();
        var reachability = new PrinterReachability(Answer(Start), clock, () => 0.0);
        var waits = new ConcurrentQueue<TimeSpan>();
        using var stop = new CancellationTokenSource();

        var watch = new PrinterWatch(
            reachability,
            _ => throw new InvalidOperationException("the watch must not ask before its schedule says"),
            log,
            clock,

            // A wait that never ends by itself: only a job's answer, or the
            // stop, can end it.
            (wait, token) =>
            {
                waits.Enqueue(wait);
                return Task.Delay(Timeout.Infinite, token);
            });

        Task watching = watch.WatchAsync(stop.Token);
        await WaitUntilAsync(() => waits.Count == 1, "waiting for the first reconfirmation").ConfigureAwait(false);

        DateTimeOffset jobAnsweredAt = Start + TimeSpan.FromSeconds(50);
        clock.MoveTo(jobAnsweredAt);
        watch.RecordJobAnswer(Answer(jobAnsweredAt));

        await WaitUntilAsync(() => waits.Count == 2, "waiting again after the job's answer").ConfigureAwait(false);
        await stop.CancelAsync().ConfigureAwait(false);
        await watching.ConfigureAwait(false);

        TimeSpan[] recorded = [.. waits];

        Assert.Equal(TimeSpan.FromSeconds(96), recorded[0],
            "before the job, the first reconfirmation is at 80% of a 120s lifetime");
        Assert.Equal(TimeSpan.FromSeconds(96), recorded[1],
            "after the job's answer at 50s the next query is 96s from that answer; without it, 46s would remain");
        Assert.Equal(jobAnsweredAt + TimeSpan.FromSeconds(96), reachability.NextQueryDue,
            "the schedule now runs from the job's answer");
        Assert.Equal(0, log.Lines.Count,
            "a job's answer about a printer already reachable is not a transition, and nothing is logged");
    }

    [TestCase("A job's answer while the printer is held unreachable brings it back")]
    [Requirement("REQ-RES-008")]
    public static async Task A_job_answer_reports_recovery()
    {
        // The startup answer's 120s lifetime has already run out, so the watch's
        // first pass finds the printer unreachable and asks once, unanswered.
        var clock = new TestClock(Start + TimeSpan.FromSeconds(200));
        var log = new RecordingLog();
        var reachability = new PrinterReachability(Answer(Start), clock, () => 0.0);
        var changes = new ConcurrentQueue<bool>();
        int asked = 0;
        using var stop = new CancellationTokenSource();

        var watch = new PrinterWatch(
            reachability,
            _ =>
            {
                Interlocked.Increment(ref asked);
                throw new PrinterResolutionException("silent, for the test");
            },
            log,
            clock,
            (_, token) => Task.Delay(Timeout.Infinite, token),
            (reachable, _) =>
            {
                changes.Enqueue(reachable);
                return Task.CompletedTask;
            });

        Task watching = watch.WatchAsync(stop.Token);
        await WaitUntilAsync(() => Volatile.Read(ref asked) == 1, "asking once and going unanswered")
            .ConfigureAwait(false);

        watch.RecordJobAnswer(Answer(clock.GetUtcNow()));

        await WaitUntilAsync(() => changes.Count == 2, "reporting the recovery").ConfigureAwait(false);
        await stop.CancelAsync().ConfigureAwait(false);
        await watching.ConfigureAwait(false);

        Assert.Equal("False, True", string.Join(", ", changes),
            "the printer was withdrawn when its record expired, and offered again on the job's answer");
        Assert.True(reachability.IsReachable, "the state must follow");
        Assert.Equal(1,
            log.Lines.FindAll(line => line.Contains("reachable again", StringComparison.Ordinal)).Count,
            "the recovery is logged once, as when the watch's own query is answered");
    }

    [TestCase("The printer heard without being asked while it is held unreachable is offered again at once, without a question, and the log says how it was found")]
    [Requirement("REQ-RES-011")]
    public static async Task Heard_while_unreachable_brings_it_back_at_once()
    {
        // The startup answer's 120s lifetime has already run out, so the watch's
        // first pass finds the printer unreachable and asks once, unanswered.
        // Its wait for the next question never ends by itself here, so only
        // the printer being heard can bring it back.
        var clock = new TestClock(Start + TimeSpan.FromSeconds(200));
        var log = new RecordingLog();
        var reachability = new PrinterReachability(Answer(Start), clock, () => 0.0);
        var changes = new ConcurrentQueue<bool>();
        int asked = 0;
        using var stop = new CancellationTokenSource();

        var watch = new PrinterWatch(
            reachability,
            _ =>
            {
                Interlocked.Increment(ref asked);
                throw new PrinterResolutionException("silent, for the test");
            },
            log,
            clock,
            (_, token) => Task.Delay(Timeout.Infinite, token),
            (reachable, _) =>
            {
                changes.Enqueue(reachable);
                return Task.CompletedTask;
            });

        Task watching = watch.WatchAsync(stop.Token);
        await WaitUntilAsync(() => Volatile.Read(ref asked) == 1, "asking once and going unanswered")
            .ConfigureAwait(false);

        watch.RecordAnnouncement(Answer(clock.GetUtcNow()));

        await WaitUntilAsync(() => changes.Count == 2, "reporting the recovery").ConfigureAwait(false);
        await stop.CancelAsync().ConfigureAwait(false);
        await watching.ConfigureAwait(false);

        List<string> said = log.Lines.FindAll(line => line.Contains("reachable again", StringComparison.Ordinal));

        Assert.Equal("False, True", string.Join(", ", changes),
            "the printer was withdrawn when its record expired, and offered again when it was heard");
        Assert.True(reachability.IsReachable, "the state must follow");
        Assert.Equal(1, Volatile.Read(ref asked), "no question was needed: the wait for the next one was ended");
        Assert.Equal(1, said.Count, "the recovery is logged once");
        Assert.True(said[0].StartsWith("Information: ", StringComparison.Ordinal), "as information");
        Assert.True(said[0].Contains("without being asked", StringComparison.Ordinal),
            "the line says the printer was heard, not that it answered a question");
    }

    [TestCase("The printer heard without being asked while it is held reachable changes nothing and says nothing")]
    [Requirement("REQ-RES-011")]
    public static async Task Heard_while_reachable_changes_nothing()
    {
        var clock = new TestClock(Start);
        var log = new RecordingLog();
        var reachability = new PrinterReachability(Answer(Start), clock, () => 0.0);
        var waits = new ConcurrentQueue<TimeSpan>();
        using var stop = new CancellationTokenSource();

        var watch = new PrinterWatch(
            reachability,
            _ => throw new InvalidOperationException("the watch must not ask before its schedule says"),
            log,
            clock,
            (wait, token) =>
            {
                waits.Enqueue(wait);
                return Task.Delay(Timeout.Infinite, token);
            });

        Task watching = watch.WatchAsync(stop.Token);
        await WaitUntilAsync(() => waits.Count == 1, "waiting for the first reconfirmation").ConfigureAwait(false);

        clock.MoveTo(Start + TimeSpan.FromSeconds(50));
        watch.RecordAnnouncement(Answer(clock.GetUtcNow()));

        await WaitUntilAsync(() => waits.Count == 2, "waking, and waiting again").ConfigureAwait(false);
        await stop.CancelAsync().ConfigureAwait(false);
        await watching.ConfigureAwait(false);

        Assert.Equal(Start + TimeSpan.FromSeconds(96), reachability.NextQueryDue,
            "the reconfirmation still falls at 80% of the lifetime of the last answer");
        Assert.Equal(0, log.Lines.Count, "nothing is said about a printer that is answering");
    }

    [TestCase("Told the printer-side interface is usable again while the printer is held unreachable, the watch asks at once, starts from one second again, and says so once")]
    [Requirement("REQ-RES-010")]
    public static async Task Usable_again_while_unreachable_asks_at_once()
    {
        // The startup answer's 120s lifetime has already run out, so the watch's
        // first pass finds the printer unreachable and asks once, unanswered.
        var clock = new TestClock(Start + TimeSpan.FromSeconds(200));
        var log = new RecordingLog();
        var reachability = new PrinterReachability(Answer(Start), clock, () => 0.0);
        var waits = new ConcurrentQueue<TimeSpan>();
        int asked = 0;
        using var stop = new CancellationTokenSource();

        var watch = new PrinterWatch(
            reachability,
            _ =>
            {
                Interlocked.Increment(ref asked);
                throw new PrinterResolutionException("silent, for the test");
            },
            log,
            clock,

            // A wait that never ends by itself, so the clock never moves: only
            // the interface being usable again, or the stop, can end it.
            (wait, token) =>
            {
                waits.Enqueue(wait);
                return Task.Delay(Timeout.Infinite, token);
            });

        Task watching = watch.WatchAsync(stop.Token);
        await WaitUntilAsync(() => waits.Count == 1, "asking once, unanswered, and waiting").ConfigureAwait(false);

        watch.StartQuestionsOver("Wi-Fi (192.0.2.42, IPv4 index 7)");

        await WaitUntilAsync(() => waits.Count == 2, "asking again at once and waiting").ConfigureAwait(false);
        await stop.CancelAsync().ConfigureAwait(false);
        await watching.ConfigureAwait(false);

        TimeSpan[] recorded = [.. waits];
        List<string> said = log.Lines.FindAll(line => line.Contains("usable again", StringComparison.Ordinal));

        Assert.Equal(2, Volatile.Read(ref asked), "asked at the loss, and again as soon as the interface was usable again");
        Assert.Equal(TimeSpan.FromSeconds(1), recorded[0], "the first interval after the loss is one second");
        Assert.Equal(TimeSpan.FromSeconds(1), recorded[1],
            "after the question asked at once, the next is one second away again, where two seconds came next before");
        Assert.Equal(1, said.Count, "the start over is logged once");
        Assert.True(said[0].StartsWith("Information: ", StringComparison.Ordinal), "as information, not as a warning");
        Assert.True(said[0].Contains("Wi-Fi (192.0.2.42, IPv4 index 7)", StringComparison.Ordinal),
            "naming the interface as it was found");
        Assert.False(reachability.IsReachable, "and the printer is still held unreachable: only an answer changes that");
    }

    [TestCase("Told the printer-side interface is usable again while the printer is held reachable, the watch changes nothing and says nothing")]
    [Requirement("REQ-RES-010")]
    public static async Task Usable_again_while_reachable_changes_nothing()
    {
        var clock = new TestClock(Start);
        var log = new RecordingLog();
        var reachability = new PrinterReachability(Answer(Start), clock, () => 0.0);
        var waits = new ConcurrentQueue<TimeSpan>();
        using var stop = new CancellationTokenSource();

        var watch = new PrinterWatch(
            reachability,
            _ => throw new InvalidOperationException("the watch must not ask before its schedule says"),
            log,
            clock,
            (wait, token) =>
            {
                waits.Enqueue(wait);
                return Task.Delay(Timeout.Infinite, token);
            });

        Task watching = watch.WatchAsync(stop.Token);
        await WaitUntilAsync(() => waits.Count == 1, "waiting for the first reconfirmation").ConfigureAwait(false);

        watch.StartQuestionsOver("Wi-Fi (192.0.2.42, IPv4 index 7)");

        await WaitUntilAsync(() => waits.Count == 2, "waking, and waiting again").ConfigureAwait(false);
        await stop.CancelAsync().ConfigureAwait(false);
        await watching.ConfigureAwait(false);

        TimeSpan[] recorded = [.. waits];

        Assert.Equal(TimeSpan.FromSeconds(96), recorded[1], "the reconfirmation is still due at 80% of the 120s lifetime");
        Assert.Equal(Start + TimeSpan.FromSeconds(96), reachability.NextQueryDue, "the schedule did not move");
        Assert.Equal(0, log.Lines.Count, "nothing is said about a printer that is answering");
    }
}
