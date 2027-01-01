using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Responsibilities.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.Exports.Commands;
using Badger.Features.Responsibilities.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Responsibilities.Tests;

public sealed class ResponsibilitySetProjectionTests
{
    [Fact]
    public async Task ShouldKeepOneRevisionGivenDuplicateAssignmentAndRevocationEvents()
    {
        // Arrange
        var client = new InMemoryKvClient();
        var directory = new FitzResponsibilitySetDirectory(client);
        var tenantId = Uuid.CreateVersion4();
        var scope = new ResponsibilityScope("boundary", Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), 3);
        var assignedAt = DateTimeOffset.UtcNow;
        var assigned = new ResponsibilityAssigned(tenantId, Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), ResponsibilityType.ControlOwner, scope, assignedAt,
            Uuid.CreateVersion4(), assignedAt, null, [], "Admin");
        var revoked = new ResponsibilityRevoked(tenantId, assigned.AssignmentId, scope,
            Uuid.CreateVersion4(), assignedAt.AddMinutes(1), "Work complete", "Admin");
        var identity = new CheckpointIdentity("ResponsibilitySetsV1",
            EventStreamPattern.ForPattern(tenantId.ToString()));

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(assigned, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(assigned, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(revoked, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(revoked, TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var view = await directory.GetAsync(tenantId, scope, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(view);
        Assert.Equal(2, view.Revision);
        var assignment = Assert.Single(view.Assignments);
        Assert.Equal(revoked.RevokedAt, assignment.RevokedAt);
        Assert.Equal(revoked.Reason, assignment.RevocationReason);
    }

    [Fact]
    public async Task ShouldSeparateTenantAndSourceRevisionGivenSameRecordIdentity()
    {
        // Arrange
        var client = new InMemoryKvClient();
        var directory = new FitzResponsibilitySetDirectory(client);
        var tenantA = Uuid.CreateVersion4();
        var tenantB = Uuid.CreateVersion4();
        var recordId = Uuid.CreateVersion4();
        var versionId = Uuid.CreateVersion4();
        var scope = new ResponsibilityScope("boundary", recordId, versionId, 1);
        var assignedAt = DateTimeOffset.UtcNow;
        var ev = new ResponsibilityAssigned(tenantA, Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), ResponsibilityType.ControlOwner, scope, assignedAt,
            Uuid.CreateVersion4(), assignedAt, null, [], "Admin");
        var identity = new CheckpointIdentity("ResponsibilitySetsV1",
            EventStreamPattern.ForPattern(tenantA.ToString()));
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(ev, TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Act
        var sameTenant = await directory.GetAsync(tenantA, scope, TestContext.Current.CancellationToken);
        var otherTenant = await directory.GetAsync(tenantB, scope, TestContext.Current.CancellationToken);
        var nextRevision = await directory.GetAsync(tenantA, scope with { Revision = 2 }, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(sameTenant);
        Assert.Equal(tenantA, sameTenant.TenantId);
        Assert.Null(otherTenant);
        Assert.Null(nextRevision);
    }
}
