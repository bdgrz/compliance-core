using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Responsibilities.Models;
using Bdgrz.Compliance.Features.Responsibilities.Services;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Features.Exports.Commands;
using Bdgrz.Compliance.Features.Responsibilities.Events;
namespace Bdgrz.Compliance.Tests.Features.Responsibilities.Tests;

public sealed class MemberResponsibilityIndexTests
{
    [Fact]
    public async Task ShouldListOpenAssignmentsAndPreserveRevocationGivenProjectionReplay()
    {
        // Arrange
        var client = new InMemoryKvClient();
        var index = new FitzMemberResponsibilityIndex(client);
        var tenantId = Uuid.CreateVersion4();
        var memberId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        var scope = new ResponsibilityScope("boundary", Uuid.CreateVersion4(),
            Uuid.CreateVersion4(), 1);
        var assigned = new ResponsibilityAssigned(tenantId, Uuid.CreateVersion4(), memberId,
            ResponsibilityType.ControlOwner, scope, now, Uuid.CreateVersion4(), now, null,
            [], "Administrator");
        var revoked = new ResponsibilityRevoked(tenantId, assigned.AssignmentId, scope,
            Uuid.CreateVersion4(), now.AddMinutes(1), "Reassigned", "Administrator");
        var identity = new CheckpointIdentity(FitzMemberResponsibilityIndex.ProjectorName,
            EventStreamPattern.ForPattern(tenantId.ToString()));

        // Act
        await using (var batch = await index.BeginAsync(new ProjectionBatchContext(
                         identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await index.ApplyAsync(assigned, TestContext.Current.CancellationToken);
            await index.ApplyAsync(assigned, TestContext.Current.CancellationToken);
            await index.ApplyAsync(revoked, TestContext.Current.CancellationToken);
            await index.ApplyAsync(revoked, TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Assert
        var assignments = await index.GetAsync(tenantId, memberId, TestContext.Current.CancellationToken);
        var assignment = Assert.Single(assignments);
        Assert.Equal(assigned.AssignmentId, assignment.AssignmentId);
        Assert.Equal(revoked.RevokedAt, assignment.RevokedAt);
        Assert.Equal(revoked.Reason, assignment.RevocationReason);
        Assert.Empty(await index.GetAsync(Uuid.CreateVersion4(), memberId, TestContext.Current.CancellationToken));
    }
}
