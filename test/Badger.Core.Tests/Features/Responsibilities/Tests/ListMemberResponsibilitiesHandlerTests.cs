using System.Globalization;
using System.Security.Claims;
using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Contracts;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Responsibilities.Handlers;
using Badger.Features.Responsibilities.Queries;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Responsibilities.Tests;

public sealed class ListMemberResponsibilitiesHandlerTests
{
    [Fact]
    public async Task ShouldReturnCurrentAndScheduledOpenAssignmentsGivenPastFutureAndRevokedHistory()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var now = DateTimeOffset.Parse("2026-09-29T12:00:00Z", CultureInfo.InvariantCulture);
        var assignments = new[]
        {
            CreateAssignment(tenantId, memberId, now.AddDays(-1), null, null),
            CreateAssignment(tenantId, memberId, now.AddDays(-2), now.AddHours(-1), null),
            CreateAssignment(tenantId, memberId, now.AddHours(1), null, null),
            CreateAssignment(tenantId, memberId, now.AddDays(-1), null, now.AddMinutes(-1)),
        };
        var index = new FixedMemberResponsibilityIndex(assignments);
        var handler = new ListMemberResponsibilitiesHandler(index, new FixedTimeProvider(now));
        var request = new ListMemberResponsibilities(tenantId, userId);
        var context = new RequestContext<ListMemberResponsibilities>(request, new ClaimsPrincipal());

        // Act
        var result = await handler.HandleAsync(context, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
        Assert.Contains(result.Value, item => item.AssignmentId == assignments[0].AssignmentId);
        Assert.Contains(result.Value, item => item.AssignmentId == assignments[2].AssignmentId);
        Assert.Equal(tenantId, index.LastTenantId);
        Assert.Equal(memberId, index.LastMemberId);
    }

    static ResponsibilityAssignmentView CreateAssignment(Uuid tenantId, Uuid memberId,
        DateTimeOffset effectiveFrom, DateTimeOffset? effectiveUntil, DateTimeOffset? revokedAt) =>
        new(tenantId, Uuid.CreateVersion4(), memberId, ResponsibilityType.ControlOwner,
            new ResponsibilityScope("boundary", Uuid.CreateVersion4(), Uuid.CreateVersion4(), 1),
            effectiveFrom, Uuid.CreateVersion4(), effectiveFrom, effectiveUntil, revokedAt,
            revokedAt is null ? Uuid.Empty : Uuid.CreateVersion4(), [], "Admin");

    sealed class FixedMemberResponsibilityIndex(IReadOnlyList<ResponsibilityAssignmentView> assignments)
        : IMemberResponsibilityIndex
    {
        public Uuid LastTenantId { get; private set; }
        public Uuid LastMemberId { get; private set; }

        public ValueTask<IReadOnlyList<ResponsibilityAssignmentView>> GetAsync(Uuid tenantId,
            Uuid memberId, CancellationToken ct = default)
        {
            LastTenantId = tenantId;
            LastMemberId = memberId;
            return ValueTask.FromResult(assignments);
        }
    }

    sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
