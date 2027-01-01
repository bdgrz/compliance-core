using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Services;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Boundaries.Commands;
using Badger.Features.Boundaries.Models;
using Badger.Features.Programs.Authorizers;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Models;
using Badger.Features.Work.Queries;
using Badger.Tests;
namespace Badger.Tests.Features.Work.Tests;

public sealed class AssignedDecisionAuthorityTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldExcludeBoundaryDecisionGivenAssignedDutyLacksSourceManagementGrant(bool approval)
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var boundaryId = Uuid.CreateVersion4();
        var versionId = Uuid.CreateVersion5(boundaryId, "draft-1");
        var now = DateTimeOffset.UtcNow;
        var reviewId = Uuid.CreateVersion4();
        var content = new BoundaryContent("System boundary", "readiness", ["security"], []);
        await ProgramManagementServices.SeedAsync(fixture.Provider,
            new BoundaryRules(fixture.TenantId, boundaryId), boundary =>
            {
                Assert.True(boundary.Create(fixture.ProgramId, versionId, content,
                    fixture.LeadMemberId, "Lead", now.AddMinutes(-5)).IsSuccess);
                Assert.Null(boundary.AssignResponsibility(new ResponsibilityScope("boundary",
                        boundaryId, versionId, 1), Uuid.CreateVersion4(), fixture.ReviewerMemberId,
                    approval ? ResponsibilityType.PolicyApprover : ResponsibilityType.AssignedReviewer, fixture.LeadMemberId, "Lead",
                    now.AddMinutes(-4), now.AddMinutes(-4), null, []));
                if (approval)
                    Assert.Null(boundary.Review(versionId, 1, reviewId, "accept", "Reviewed.",
                        fixture.ApproverMemberId, "Reviewer", now.AddMinutes(-3)));
                return Result.Success;
            });
        fixture.Boundaries.Add(new BoundaryView(fixture.TenantId, boundaryId, fixture.ProgramId,
            new BoundaryVersionView(fixture.TenantId, boundaryId, fixture.ProgramId,
                versionId, 1, content, "draft", null, fixture.LeadMemberId, "Lead",
                now.AddMinutes(-5)), null, approval
                    ? new BoundaryDecisionView(fixture.TenantId, boundaryId, reviewId, versionId, 1,
                        "accept", fixture.ApproverMemberId, "Reviewer", "Reviewed.",
                        now.AddMinutes(-3), null, null, null)
                    : null, approval ? 2 : 1));
        var authorizer = new ProgramManagementAuthorizer(
            fixture.Provider.GetRequiredService<ITenantMembershipDirectoryReader>(),
            fixture.Provider.GetRequiredService<ITenantActivity>(),
            fixture.Provider.GetRequiredService<IAccessGrantPermissionAuthorizer>(),
            ProgramManagementServices.ResourceScopes(fixture.ProgramId));
        IProgramManagementRequest request = approval
            ? new ApproveBoundary(Uuid.CreateVersion4(), fixture.TenantId, boundaryId, versionId, 1, reviewId,
                fixture.Today, "Approved.", "impact")
            : new ReviewBoundary(Uuid.CreateVersion4(), fixture.TenantId, boundaryId, versionId, 1, "accept", "Reviewed.");
        var context = new RequestContext<IProgramManagementRequest>(request,
            ProgramManagementServices.Actor(fixture.ReviewerUserId));

        // Act
        var source = await authorizer.AuthorizeAsync(context, CancellationToken.None);
        var reviewer = await fixture.AsAsync(fixture.ReviewerUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId));
        var oversight = await fixture.AsAsync(fixture.LeadUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId, "all"));

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, source.Error?.Kind);
        Assert.Empty(reviewer.Items);
        Assert.Equal(new WorkCountsView(0, 0, 0, 0), reviewer.Counts);
        Assert.Null(Assert.Single(oversight.Items).AssigneeMemberId);

        // Act: a current grant permits the same named source duty.
        fixture.Permissions.Managers.Add(fixture.ReviewerMemberId);
        var grantedSource = await authorizer.AuthorizeAsync(context, CancellationToken.None);
        var granted = await fixture.AsAsync(fixture.ReviewerUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId));

        // Assert
        Assert.True(grantedSource.IsSuccess);
        var item = Assert.Single(granted.Items);
        Assert.Equal(fixture.ReviewerMemberId, item.AssigneeMemberId);

        // Act: revocation removes action eligibility without erasing the duty.
        fixture.Permissions.Managers.Remove(fixture.ReviewerMemberId);
        var revokedSource = await authorizer.AuthorizeAsync(context, CancellationToken.None);
        var revoked = await fixture.AsAsync(fixture.ReviewerUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId));
        fixture.Permissions.Managers.Add(fixture.ReviewerMemberId);
        var restored = await fixture.AsAsync(fixture.ReviewerUserId,
            new ListWork(fixture.TenantId, fixture.ProgramId));

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, revokedSource.Error?.Kind);
        Assert.Empty(revoked.Items);
        Assert.Equal(item.WorkItemId, Assert.Single(restored.Items).WorkItemId);
    }
}
