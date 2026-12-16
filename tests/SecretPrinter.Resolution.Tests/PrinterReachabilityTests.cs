// -----------------------------------------------------------------------------
// PrinterReachabilityTests.cs  (SecretPrinter.Resolution.Tests)
//
// Written by Claude (Anthropic model, Claude Opus 5) at the direction of Edwin
// West, for the SecretPrinter project, 2026-09-20. Reviewed by a human before
// merge.
//
// Tests of RecordDemandAnswer, the answer a print job's lookup obtained, added
// by Claude (Anthropic model, Claude Opus 5.5) at the direction of Edwin West,
// 2026-09-25. Reviewed by a human before merge.
//
// The printer's host name in a fixture below redacted by Claude (Anthropic
// model, Claude Opus 5.5) at the direction of Edwin West, 2026-09-29. Reviewed
// by a human before merge.
//
// Tests of RestartContinuousQuerying, the service starting its questions over
// when the printer-side adapter is usable again, added by Claude (Anthropic
// model, Claude Opus 5.5) at the direction of Edwin West, 2026-10-10, for
// REQ-RES-010. Reviewed by a human before merge.
//
// Tests of RecordAnnouncement, the printer heard on the printer-side interface
// without being asked, added by Claude (Anthropic model, Claude Opus 5.5) at
// the direction of Edwin West, 2026-10-22, for REQ-RES-011. Reviewed by a human
// before merge.
//
// Purpose:
//   Pins the reachability schedule to RFC 6762 section 5.2 rather than to
//   whatever the implementation happens to do.
//
//   Two numbers matter to a person waiting on a print job, and both are
//   asserted here against the printer's real TTL of 120 seconds: the printer is
//   held reachable for the full 120s and not a moment less, and the retry
//   stream while unreachable starts at one second and settles at one query an
//   hour.
//
//   The clock and the jitter are both supplied, so every case below is exact
//   and none of them waits.
// -----------------------------------------------------------------------------

using System.Net;
using SecretPrinter.Dns;
using SecretPrinter.Spec;
using SecretPrinter.TestKit;

namespace SecretPrinter.Resolution.Tests;

internal static class PrinterReachabilityTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 9, 20, 12, 0, 0, TimeSpan.Zero);

    private static readonly DnsName Instance =
        new(["EPSON ET-3760 Series", "_ipps", "_tcp", "local"]);

    /// <summary>The printer's real TTL, as logged on the dev box.</summary>
    private const uint Ttl = 120;

    /// <summary>A clock the test moves by hand.</summary>
    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;

        public void MoveTo(DateTimeOffset when) => _now = when;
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

    /// <summary>No spread, so the schedule lands on exactly 80/85/90/95%.</summary>
    private static PrinterReachability Fresh(TestClock clock) =>
        new(Answer(clock.GetUtcNow()), clock, () => 0.0);

    [TestCase("A printer that has just answered is reachable")]
    [Requirement("REQ-RES-008")]
    public static void Fresh_answer_is_reachable()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        Assert.True(reachability.IsReachable, "a printer that just answered must be reachable");
        Assert.Equal(0, reachability.UnansweredQueries, "nothing has gone unanswered yet");
    }

    [TestCase("The first reconfirmation is due at 80% of the record lifetime")]
    [Requirement("REQ-RES-008")]
    public static void First_reconfirmation_is_at_eighty_percent()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        Assert.Equal(
            Start + TimeSpan.FromSeconds(96),
            reachability.NextQueryDue,
            "80% of a 120s lifetime is 96s");
    }

    [TestCase("The 2% spread never pushes a reconfirmation into the next step")]
    [Requirement("REQ-RES-008")]
    public static void Jitter_stays_inside_its_own_step()
    {
        var clock = new TestClock(Start);

        // Full spread: 82% of the lifetime, which must still fall short of the
        // 85% step. If these ever overlap the schedule would skip a query.
        var reachability = new PrinterReachability(Answer(Start), clock, () => 1.0);

        Assert.Equal(
            Start + TimeSpan.FromSeconds(98.4),
            reachability.NextQueryDue,
            "80% plus the full 2% spread of a 120s lifetime is 98.4s");

        Assert.True(
            reachability.NextQueryDue < Start + TimeSpan.FromSeconds(102),
            "the spread must not reach the 85% step at 102s");
    }

    [TestCase("Unanswered reconfirmations step through 85%, 90% and 95%")]
    [Requirement("REQ-RES-008")]
    public static void Silence_steps_through_the_schedule()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        clock.MoveTo(Start + TimeSpan.FromSeconds(96));
        reachability.RecordSilence();
        Assert.Equal(
            Start + TimeSpan.FromSeconds(102),
            reachability.NextQueryDue,
            "85% of a 120s lifetime is 102s");

        clock.MoveTo(Start + TimeSpan.FromSeconds(102));
        reachability.RecordSilence();
        Assert.Equal(
            Start + TimeSpan.FromSeconds(108),
            reachability.NextQueryDue,
            "90% of a 120s lifetime is 108s");

        clock.MoveTo(Start + TimeSpan.FromSeconds(108));
        reachability.RecordSilence();
        Assert.Equal(
            Start + TimeSpan.FromSeconds(114),
            reachability.NextQueryDue,
            "95% of a 120s lifetime is 114s");
    }

    [TestCase("Four unanswered reconfirmations do not condemn the printer early")]
    [Requirement("REQ-RES-008")]
    public static void Four_silences_wait_for_the_record_to_expire()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        foreach (int second in new[] { 96, 102, 108, 114 })
        {
            clock.MoveTo(Start + TimeSpan.FromSeconds(second));
            Assert.Equal(
                ReachabilityTransition.None,
                reachability.RecordSilence(),
                $"silence at {second}s must not condemn the printer before its record expires");
        }

        Assert.True(
            reachability.IsReachable,
            "the RFC deletes the record at 100% of its lifetime, not at the last query");

        Assert.Equal(
            Start + TimeSpan.FromSeconds(120),
            reachability.NextQueryDue,
            "nothing more is asked between the last reconfirmation and expiry");
    }

    [TestCase("The printer becomes unreachable when the record reaches 100% of its lifetime")]
    [Requirement("REQ-RES-008")]
    public static void Expiry_makes_the_printer_unreachable()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        clock.MoveTo(Start + TimeSpan.FromSeconds(119));
        Assert.Equal(
            ReachabilityTransition.None,
            reachability.Tick(),
            "one second before expiry the printer is still reachable");

        clock.MoveTo(Start + TimeSpan.FromSeconds(120));
        Assert.Equal(
            ReachabilityTransition.BecameUnreachable,
            reachability.Tick(),
            "at 100% of the lifetime the record is deleted and the printer is unreachable");

        Assert.False(reachability.IsReachable, "the state must follow the transition");
    }

    [TestCase("A question unanswered after the record's lifetime is over makes the printer unreachable, and is the first of the retries: the next is a second later")]
    [Requirement("REQ-RES-008")]
    public static void Silence_past_expiry_is_the_first_retry()
    {
        // Added 2026-12-15 by Claude (Anthropic model, Claude Opus 5.5), with
        // the code: the watch now asks a record that ran out unasked before any
        // verdict, and that question must not be followed at once by another.
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        clock.MoveTo(Start + TimeSpan.FromSeconds(200));
        DateTimeOffset asked = clock.GetUtcNow();

        Assert.Equal(
            ReachabilityTransition.BecameUnreachable,
            reachability.RecordSilence(),
            "the record has run out and the question about it went unanswered");
        Assert.False(reachability.IsReachable, "the state must follow the transition");
        Assert.Equal(
            asked + TimeSpan.FromSeconds(1),
            reachability.NextQueryDue,
            "RFC 6762 s5.2: the first two queries at least one second apart");

        clock.MoveTo(reachability.NextQueryDue);
        DateTimeOffset second = clock.GetUtcNow();
        reachability.RecordSilence();
        Assert.Equal(second + TimeSpan.FromSeconds(2), reachability.NextQueryDue, "and the interval doubles from there");
    }
    [TestCase("An answer part-way through the schedule starts a fresh lifetime")]
    [Requirement("REQ-RES-008")]
    public static void An_answer_resets_the_schedule()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        clock.MoveTo(Start + TimeSpan.FromSeconds(96));
        reachability.RecordSilence();

        DateTimeOffset answeredAt = Start + TimeSpan.FromSeconds(100);
        clock.MoveTo(answeredAt);

        Assert.Equal(
            ReachabilityTransition.None,
            reachability.RecordAnswer(Answer(answeredAt)),
            "a printer that was already reachable has not changed state");

        Assert.Equal(0, reachability.UnansweredQueries, "the answer clears the unanswered count");
        Assert.Equal(
            answeredAt + TimeSpan.FromSeconds(96),
            reachability.NextQueryDue,
            "the schedule restarts at 80% of the new lifetime");
    }

    [TestCase("The first retry after a loss comes one second later")]
    [Requirement("REQ-RES-008")]
    public static void First_retry_interval_is_one_second()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        clock.MoveTo(Start + TimeSpan.FromSeconds(120));
        reachability.Tick();

        Assert.Equal(
            clock.GetUtcNow(),
            reachability.NextQueryDue,
            "the first query of the retry stream goes out at once");

        reachability.RecordSilence();

        Assert.Equal(
            clock.GetUtcNow() + TimeSpan.FromSeconds(1),
            reachability.NextQueryDue,
            "the RFC requires at least one second between the first two queries");
    }

    [TestCase("Retry intervals double")]
    [Requirement("REQ-RES-008")]
    public static void Retry_intervals_double()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        clock.MoveTo(Start + TimeSpan.FromSeconds(120));
        reachability.Tick();

        foreach (int seconds in new[] { 1, 2, 4, 8, 16 })
        {
            DateTimeOffset asked = clock.GetUtcNow();
            reachability.RecordSilence();

            Assert.Equal(
                asked + TimeSpan.FromSeconds(seconds),
                reachability.NextQueryDue,
                $"the interval after {seconds}s must be double the one before it");

            clock.MoveTo(reachability.NextQueryDue);
        }
    }

    [TestCase("Retry intervals stop at one query an hour")]
    [Requirement("REQ-RES-008")]
    public static void Retry_intervals_are_capped_at_an_hour()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        clock.MoveTo(Start + TimeSpan.FromSeconds(120));
        reachability.Tick();

        for (int i = 0; i < 40; i++)
        {
            reachability.RecordSilence();
            clock.MoveTo(reachability.NextQueryDue);
        }

        DateTimeOffset asked = clock.GetUtcNow();
        reachability.RecordSilence();

        Assert.Equal(
            asked + TimeSpan.FromMinutes(60),
            reachability.NextQueryDue,
            "the RFC caps a continuous querier at one query per hour");
    }

    [TestCase("A printer that answers again is reported as recovered")]
    [Requirement("REQ-RES-008")]
    public static void An_answer_while_unreachable_reports_recovery()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        clock.MoveTo(Start + TimeSpan.FromSeconds(120));
        reachability.Tick();

        clock.Advance(TimeSpan.FromMinutes(5));
        DateTimeOffset answeredAt = clock.GetUtcNow();

        Assert.Equal(
            ReachabilityTransition.BecameReachable,
            reachability.RecordAnswer(Answer(answeredAt)),
            "coming back is a transition the service must be able to log");

        Assert.True(reachability.IsReachable, "the state must follow the transition");
        Assert.Equal(
            answeredAt + TimeSpan.FromSeconds(96),
            reachability.NextQueryDue,
            "recovery returns to the cache-maintenance schedule");
    }

    [TestCase("An answer a job's lookup obtained resets the schedule like any other")]
    [Requirement("REQ-RES-008")]
    public static void A_job_answer_resets_the_schedule()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        DateTimeOffset answeredAt = Start + TimeSpan.FromSeconds(50);
        clock.MoveTo(answeredAt);

        Assert.Equal(
            ReachabilityTransition.None,
            reachability.RecordDemandAnswer(Answer(answeredAt)),
            "a printer that was already reachable has not changed state");

        Assert.Equal(
            answeredAt + TimeSpan.FromSeconds(96),
            reachability.NextQueryDue,
            "a job's answer starts a fresh lifetime, so the next reconfirmation is at 80% of it");
        Assert.Equal(
            answeredAt + TimeSpan.FromSeconds(120),
            reachability.RecordExpiresAt,
            "and the record now lasts from the job's answer");
    }

    [TestCase("A job's answer no newer than the one held changes nothing")]
    [Requirement("REQ-RES-008")]
    public static void A_job_answer_no_newer_than_the_one_held_changes_nothing()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        DateTimeOffset watchAnsweredAt = Start + TimeSpan.FromSeconds(96);
        clock.MoveTo(watchAnsweredAt);
        reachability.RecordAnswer(Answer(watchAnsweredAt));
        DateTimeOffset due = reachability.NextQueryDue;

        clock.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(
            ReachabilityTransition.None,
            reachability.RecordDemandAnswer(Answer(watchAnsweredAt)),
            "the same answer, received by a job that shared the watch's query, is not news");
        Assert.Equal(due, reachability.NextQueryDue, "the same answer twice must not move the schedule");

        Assert.Equal(
            ReachabilityTransition.None,
            reachability.RecordDemandAnswer(Answer(watchAnsweredAt - TimeSpan.FromSeconds(1))),
            "an answer older than the one held is not news either");
        Assert.Equal(due, reachability.NextQueryDue, "an older answer must not move the schedule back");
    }

    [TestCase("A job's answer whose lifetime is over does not revive the printer")]
    [Requirement("REQ-RES-008")]
    public static void A_job_answer_already_expired_changes_nothing()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        clock.MoveTo(Start + TimeSpan.FromSeconds(120));
        reachability.Tick();

        // The job asked at 130s and was answered, but its answer reached the
        // record only after the answer's own 120s lifetime had run out.
        DateTimeOffset answeredAt = Start + TimeSpan.FromSeconds(130);
        clock.MoveTo(answeredAt + TimeSpan.FromSeconds(120));

        Assert.Equal(
            ReachabilityTransition.None,
            reachability.RecordDemandAnswer(Answer(answeredAt)),
            "a record already dead must not report the printer reachable for one tick");
        Assert.False(reachability.IsReachable, "the printer is still held unreachable");
    }

    // ---- Heard without being asked (REQ-RES-011) ---------------------------------

    [TestCase("The printer heard while it is held unreachable is reachable again, and the schedule runs from what was heard")]
    [Requirement("REQ-RES-011")]
    public static void Heard_while_unreachable_makes_it_reachable()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        clock.MoveTo(Start + TimeSpan.FromSeconds(120));
        Assert.Equal(ReachabilityTransition.BecameUnreachable, reachability.Tick(), "the record ran out unanswered");

        DateTimeOffset heardAt = Start + TimeSpan.FromSeconds(3000);
        clock.MoveTo(heardAt);

        Assert.Equal(
            ReachabilityTransition.BecameReachable,
            reachability.RecordAnnouncement(Answer(heardAt)),
            "the printer's own records, heard on the printer-side interface, are as good as an answer");
        Assert.True(reachability.IsReachable, "the state must follow");
        Assert.Equal(heardAt + TimeSpan.FromSeconds(96), reachability.NextQueryDue,
            "the first reconfirmation is at 80% of the lifetime heard, as after any answer");
        Assert.Equal(heardAt + TimeSpan.FromSeconds(120), reachability.RecordExpiresAt,
            "and the record lasts from when it was heard");
    }

    [TestCase("The printer heard while it is held reachable changes nothing")]
    [Requirement("REQ-RES-011")]
    public static void Heard_while_reachable_changes_nothing()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);
        DateTimeOffset due = reachability.NextQueryDue;
        DateTimeOffset expires = reachability.RecordExpiresAt;

        DateTimeOffset heardAt = Start + TimeSpan.FromSeconds(50);
        clock.MoveTo(heardAt);

        Assert.Equal(
            ReachabilityTransition.None,
            reachability.RecordAnnouncement(Answer(heardAt)),
            "a printer already reachable has not changed state");
        Assert.Equal(due, reachability.NextQueryDue, "the reconfirmations still run from the last answer");
        Assert.Equal(expires, reachability.RecordExpiresAt, "and so does the record's lifetime");
    }

    [TestCase("Something heard whose lifetime is over, or no newer than the answer held, does not revive the printer")]
    [Requirement("REQ-RES-011")]
    public static void Heard_but_stale_changes_nothing()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        clock.MoveTo(Start + TimeSpan.FromSeconds(120));
        reachability.Tick();

        DateTimeOffset heardAt = Start + TimeSpan.FromSeconds(130);
        clock.MoveTo(heardAt + TimeSpan.FromSeconds(120));

        Assert.Equal(
            ReachabilityTransition.None,
            reachability.RecordAnnouncement(Answer(heardAt)),
            "a record already dead must not report the printer reachable for one tick");

        // Still within its lifetime, but heard no later than the answer the
        // loss was counted from.
        Assert.Equal(
            ReachabilityTransition.None,
            reachability.RecordAnnouncement(Answer(Start) with { Ttl = 4500 }),
            "nor may one no newer than the answer the loss was counted from");
        Assert.False(reachability.IsReachable, "the printer is still held unreachable");
    }

    // ---- Starting the questions over (REQ-RES-010) ------------------------------

    [TestCase("Starting over while the printer is held unreachable makes the next question due at once, and the interval after it one second again")]
    [Requirement("REQ-RES-010")]
    public static void Starting_over_while_unreachable_asks_now_and_from_one_second()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        clock.MoveTo(Start + TimeSpan.FromSeconds(120));
        reachability.Tick();

        // Silences at 1, 2, 4, 8 and 16 s: the next interval would be 32 s.
        for (int i = 0; i < 5; i++)
        {
            reachability.RecordSilence();
            clock.MoveTo(reachability.NextQueryDue);
        }

        clock.Advance(TimeSpan.FromSeconds(7));
        DateTimeOffset usableAgain = clock.GetUtcNow();

        Assert.True(reachability.RestartContinuousQuerying(), "the printer is held unreachable, so the questions start over");
        Assert.Equal(usableAgain, reachability.NextQueryDue, "the next question is due at once");
        Assert.False(reachability.IsReachable, "starting over says nothing about the printer: only an answer does");

        reachability.RecordSilence();
        Assert.Equal(usableAgain + TimeSpan.FromSeconds(1), reachability.NextQueryDue,
            "the interval after the first question of the new run is one second, where 32 s was next before");

        clock.MoveTo(reachability.NextQueryDue);
        DateTimeOffset second = clock.GetUtcNow();
        reachability.RecordSilence();
        Assert.Equal(second + TimeSpan.FromSeconds(2), reachability.NextQueryDue, "and it doubles from there");
    }

    [TestCase("Starting over while the printer is held reachable changes nothing")]
    [Requirement("REQ-RES-010")]
    public static void Starting_over_while_reachable_changes_nothing()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);
        clock.MoveTo(Start + TimeSpan.FromSeconds(30));
        DateTimeOffset before = reachability.NextQueryDue;

        Assert.False(reachability.RestartContinuousQuerying(), "nothing is started over while the printer is reachable");
        Assert.Equal(before, reachability.NextQueryDue, "the reconfirmation stays at 80% of the record's lifetime");
        Assert.True(reachability.IsReachable, "and the printer is still held reachable");
        Assert.Equal(0, reachability.UnansweredQueries, "nothing counts as unanswered");
    }

    [TestCase("After starting over, the printer is reachable again only when it answers")]
    [Requirement("REQ-RES-010")]
    public static void Only_an_answer_ends_the_run_started_over()
    {
        var clock = new TestClock(Start);
        PrinterReachability reachability = Fresh(clock);

        clock.MoveTo(Start + TimeSpan.FromSeconds(120));
        reachability.Tick();
        reachability.RecordSilence();

        clock.Advance(TimeSpan.FromSeconds(10));
        reachability.RestartContinuousQuerying();
        Assert.Equal(ReachabilityTransition.None, reachability.Tick(), "a tick after starting over reports no change");
        Assert.False(reachability.IsReachable, "still unreachable");

        Assert.Equal(ReachabilityTransition.BecameReachable, reachability.RecordAnswer(Answer(clock.GetUtcNow())),
            "the printer answering is what brings it back");
    }
}
