using Orchestrate.Features.Heartbeat;

namespace Orchestrate.Tests.Heartbeat;

// the usage math with no files involved
public class HeartbeatUsageLedgerTests
{
    static readonly DateTimeOffset Now = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public async Task Absolute_totals_are_per_session_and_summed()
    {
        var state = new HeartbeatState();

        UsageLedger.ApplyAbsolute(state, "cursor-sdk", "a", 14, Now);
        UsageLedger.ApplyAbsolute(state, "cursor-sdk", "b", 10, Now);

        await Assert.That(state.TokensUsed).IsEqualTo(24);
    }

    [Test]
    public async Task A_lower_absolute_value_changes_nothing_and_asks_for_no_write()
    {
        var state = new HeartbeatState();
        UsageLedger.ApplyAbsolute(state, "cursor-sdk", "a", 14, Now);

        var changed = UsageLedger.ApplyAbsolute(state, "cursor-sdk", "a", 7, Now.AddHours(1));

        await Assert.That(changed).IsFalse();
        await Assert.That(state.TokensUsed).IsEqualTo(14);
        await Assert.That(state.UsageUpdatedAt).IsEqualTo(Now);
    }

    [Test]
    public async Task A_delta_counts_once_per_sample_id()
    {
        var state = new HeartbeatState();

        var first = UsageLedger.ApplyDelta(state, "codex-exec", "t", 27, "s-turn-1", Now);
        var replay = UsageLedger.ApplyDelta(state, "codex-exec", "t", 27, "s-turn-1", Now);
        var next = UsageLedger.ApplyDelta(state, "codex-exec", "t", 27, "s-turn-2", Now);

        await Assert.That(first).IsTrue();
        await Assert.That(replay).IsFalse();
        await Assert.That(next).IsTrue();
        await Assert.That(state.TokensUsed).IsEqualTo(54);
    }

    [Test]
    public async Task A_delta_that_would_overflow_is_refused()
    {
        var state = new HeartbeatState();
        UsageLedger.ApplyDelta(state, "codex-exec", "t", long.MaxValue, "a", Now);

        var apply = () => UsageLedger.ApplyDelta(state, "codex-exec", "t", 1, "b", Now);

        await Assert.That(apply).Throws<ArgumentException>().WithMessage("Usage total would overflow.");
    }

    [Test]
    public async Task One_source_per_run()
    {
        var state = new HeartbeatState();
        UsageLedger.ApplyAbsolute(state, "cursor-sdk", "a", 1, Now);

        var apply = () => UsageLedger.ApplyAbsolute(state, "claude-otel", "a", 1, Now);

        await Assert.That(apply).Throws<InvalidOperationException>().WithMessage("Run usage is already measured by a different source.");
    }
}
