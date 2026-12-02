using Cntryl.Portia;

namespace Bdgrz.Compliance.Tests.Features.Examinations.Tests;

static class SourceCheckpoint
{
    public static async Task<ProjectionCheckpoint> AtEndAsync(IDomainEventReader events, EventStreamPattern pattern)
    {
        var cursor = EventCursor.Start;
        var hadEvents = false;
        await foreach (var record in events.ReadAsync(pattern, cursor, CancellationToken.None))
        {
            hadEvents = true;
            cursor = record.NextCursor;
        }

        if (hadEvents)
        {
            await using var pending = events.ReadAsync(pattern, EventCursor.Start, CancellationToken.None)
                .GetAsyncEnumerator();
            Assert.True(await pending.MoveNextAsync());
        }
        await using var caughtUp = events.ReadAsync(pattern, cursor, CancellationToken.None).GetAsyncEnumerator();
        Assert.False(await caughtUp.MoveNextAsync());
        return new ProjectionCheckpoint(cursor);
    }
}
