using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Operations.Services;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.TechnologyInventory.Models;
using Bdgrz.Compliance.Features.Work.Models;
using Bdgrz.Compliance.Features.Work.Readers;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Tests.Features.NativeOperations.Tests;
using Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;
using Bdgrz.Compliance.Features.Evidence.Aggregates;
using Bdgrz.Compliance.Features.Evidence.Commands;
using Bdgrz.Compliance.Features.Evidence.Events;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Exports.Commands;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Retention.Commands;
using Bdgrz.Compliance.Features.Tenants.Authorizers;
namespace Bdgrz.Compliance.Tests.Features.Work.Tests;

public sealed class FitzEvidenceWorkItemDirectoryTests
{
    [Fact]
    public async Task ShouldProjectEvidenceWorkGivenRequestOpenedEvent()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var requestId = Uuid.CreateVersion4();
        var ownerId = Uuid.CreateVersion4();
        var controlId = Uuid.CreateVersion4();
        var openedAt = new DateTimeOffset(2026, 10, 4, 12, 0, 0, TimeSpan.Zero);
        var dueOn = new DateOnly(2026, 10, 9);
        var directory = new FitzEvidenceWorkItemDirectory(new InMemoryKvClient());
        var checkpoint = new ProjectionCheckpoint(new EventCursor("evidence-cursor"));
        var identity = new CheckpointIdentity(FitzEvidenceWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), "evidence-requests"));

        // Act
        await using (var batch = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(Opened(tenantId, programId, requestId, "Q3 access export", "Upload the signed access export.", ownerId, dueOn, controlId, ActorReference.ForMember(Uuid.CreateVersion4(), "Lead"), openedAt), TestContext.Current.CancellationToken);
            await batch.CommitAsync(checkpoint, TestContext.Current.CancellationToken);
        }

        var result = await directory.LoadProgramAsync(tenantId, programId,
            CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        var candidate = Assert.Single(result.Value);
        Assert.Equal(WorkCandidate.IdFor(requestId, "evidence_request"), candidate.WorkItemId);
        Assert.Equal("evidence_request", candidate.Kind);
        Assert.Equal(requestId, candidate.SourceId);
        Assert.Equal(controlId, candidate.ControlId);
        Assert.Equal("Q3 access export", candidate.Summary);
        Assert.Equal("Upload the signed access export.", candidate.Reason);
        Assert.Equal(dueOn, candidate.DueOn);
        Assert.Equal("fulfil", candidate.NextAction);
        Assert.Equal(new OperatingHolder(OperatingAuthority.MemberHolder, ownerId),
            candidate.Responsible);
        Assert.Equal(openedAt, candidate.CreatedAt);
        Assert.Equal(1, await directory.LoadRevisionAsync(tenantId, TestContext.Current.CancellationToken));
        Assert.Equal(checkpoint, await directory.LoadCheckpointAsync(tenantId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldRemoveEvidenceWorkGivenRequestFulfilledOrCancelled()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var fulfilledId = Uuid.CreateVersion4();
        var cancelledId = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 10, 4, 12, 0, 0, TimeSpan.Zero);
        var actor = ActorReference.ForMember(Uuid.CreateVersion4(), "Lead");
        var directory = new FitzEvidenceWorkItemDirectory(new InMemoryKvClient());
        var identity = new CheckpointIdentity(FitzEvidenceWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), "evidence-requests"));
        var fulfilled = Opened(tenantId, programId, fulfilledId, "Export", "Upload export.", Uuid.CreateVersion4(), new DateOnly(2026, 10, 9), null, actor, now);
        var cancelled = Opened(tenantId, programId, cancelledId, "Roster", "Upload roster.", Uuid.CreateVersion4(), new DateOnly(2026, 10, 9), null, actor, now);

        // Act
        await using (var batch = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(fulfilled, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(cancelled, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(Fulfilled(tenantId, programId, fulfilledId, 2, Uuid.CreateVersion4(), actor, now.AddMinutes(1)), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(Cancelled(tenantId, programId, cancelledId, 2, "No longer required.", actor, now.AddMinutes(2)), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        var result = await directory.LoadProgramAsync(tenantId, programId,
            CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
        Assert.Equal(4, await directory.LoadRevisionAsync(tenantId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldKeepEvidenceWorkTenantScopedGivenSharedKvClient()
    {
        // Arrange
        var client = new InMemoryKvClient();
        var tenantId = Uuid.CreateVersion4();
        var otherTenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var requestId = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 10, 4, 12, 0, 0, TimeSpan.Zero);
        var directory = new FitzEvidenceWorkItemDirectory(client);
        var identity = new CheckpointIdentity(FitzEvidenceWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), "evidence-requests"));

        // Act
        await using (var batch = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(Opened(tenantId, programId, requestId, "Export", "Upload export.", Uuid.CreateVersion4(), new DateOnly(2026, 10, 9), null, ActorReference.ForMember(Uuid.CreateVersion4(), "Lead"), now), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        var ownerResult = await directory.LoadProgramAsync(tenantId, programId,
            CancellationToken.None);
        var otherTenantResult = await directory.LoadProgramAsync(otherTenantId, programId,
            CancellationToken.None);

        // Assert
        Assert.True(ownerResult.IsSuccess);
        Assert.Single(ownerResult.Value);
        Assert.True(otherTenantResult.IsSuccess);
        Assert.Empty(otherTenantResult.Value);
    }

    [Fact]
    public async Task ShouldRejectCompletionBeforeProjectedOpenGivenBrokenHistory()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var requestId = Uuid.CreateVersion4();
        var directory = new FitzEvidenceWorkItemDirectory(new InMemoryKvClient());
        var identity = new CheckpointIdentity(FitzEvidenceWorkItemDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString(), "evidence-requests"));
        var fulfilled = Fulfilled(tenantId, programId, requestId, 2, Uuid.CreateVersion4(), ActorReference.ForMember(Uuid.CreateVersion4(), "Owner"), new DateTimeOffset(2026, 10, 4, 12, 0, 0, TimeSpan.Zero));

        // Act
        await using (var batch = await directory.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await directory.ApplyAsync(fulfilled, TestContext.Current.CancellationToken));

        var result = await directory.LoadProgramAsync(tenantId, programId,
            CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
        Assert.Equal(0, await directory.LoadRevisionAsync(tenantId, TestContext.Current.CancellationToken));
    }

    static EvidenceRequestOpened Opened(Uuid tenant, Uuid program, Uuid request, string title, string instructions,
        Uuid owner, DateOnly due, Uuid? control, ActorReference actor, DateTimeOffset at) =>
        new(tenant, program, request, title, instructions, owner, due, control, actor, at,
            RiskSeeds.Operation(new EvidenceRequest(tenant, program, request), request, 0, actor, at,
                nameof(OpenEvidenceRequest), "seed"), null, null);

    static EvidenceRequestFulfilled Fulfilled(Uuid tenant, Uuid program, Uuid request, long revision, Uuid artifact,
        ActorReference actor, DateTimeOffset at) => new(tenant, program, request, revision, artifact, actor, at,
            RiskSeeds.Operation(new EvidenceRequest(tenant, program, request), Uuid.CreateVersion4(),
                (ulong)revision - 1, actor, at, nameof(FulfilEvidenceRequest), "seed"), null, null);

    static EvidenceRequestCancelled Cancelled(Uuid tenant, Uuid program, Uuid request, long revision, string rationale,
        ActorReference actor, DateTimeOffset at) => new(tenant, program, request, revision, rationale, actor, at,
            RiskSeeds.Operation(new EvidenceRequest(tenant, program, request), Uuid.CreateVersion4(),
                (ulong)revision - 1, actor, at, nameof(CancelEvidenceRequest), "seed"), null, null);
}
