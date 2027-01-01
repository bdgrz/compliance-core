using System.Collections;
using System.Reflection;
using Badger.Tests.Testing;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AccessReviews.Tests;

public sealed class AccessExpectationNativeBoundaryTests
{
    [Fact]
    public async Task ShouldKeepBoundedExpectationAuthorityGivenManyApprovedSuccessorsOnOneLine()
    {
        // Arrange
        await using var fixture = await AccessReviewFixture.CreateAsync();
        var parameters = new AccessExpectationParameters(PrincipalKind: "access_token");
        var current = await fixture.ApprovedExpectationAsync(AccessReviewVocabulary.ForbiddenPrincipalKind, parameters);
        var lineId = current.ExpectationId;
        for (var index = 0; index < 48; index++)
        {
            var proposal = await fixture.SendAsync(fixture.ManagerUserId, fixture.Propose(
                AccessReviewVocabulary.ForbiddenPrincipalKind, parameters, revision: current.Revision,
                supersedes: current.ExpectationId, rationale: $"Reviewed successor {index + 1}.",
                effectiveFrom: AccessReviewFixture.Observed));
            current = await fixture.SendAsync(fixture.ApproverUserId,
                fixture.Approve(proposal.ExpectationId, proposal.Revision));
        }

        // Act
        var owner = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new AccessExpectation(fixture.TenantId, lineId));
        var retained = typeof(AccessExpectation).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(field => field.GetValue(owner) is ICollection { Count: > 1 }).ToArray();

        // Assert
        Assert.Empty(retained);
        Assert.Equal(98, owner.Revision);
        Assert.Equal(fixture.InstanceId, owner.SystemInstanceId);
        Assert.Equal(AccessExpectation.Approved, current.Status);
    }
}
