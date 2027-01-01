using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Evidence.Models;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Handlers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskDraftRevisionIdentityTests
{
    [Theory]
    [InlineData("actor")]
    [InlineData("revision")]
    [InlineData("content")]
    public async Task ShouldKeepOriginalRevisionBindingGivenLaterRevisionAndDurableReplay(string change)
    {
        // Arrange
        await using var fixture = new RiskDraftSourceFixture();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var id = RiskDraft.IdFor(tenant, program, "R-01");
        var command = Uuid.CreateVersion4();
        await fixture.SeedProgramAsync(tenant, program, RbacIds.Member(tenant, user));
        var creation = new CreateRiskDraft(id, tenant, program, "R-01", "Title", "Scenario", "Effect");
        Assert.True((await new CreateRiskDraftHandler(fixture.Operations()).HandleAsync(
            RiskDraftSourceFixture.Context(creation, user), CancellationToken.None)).IsSuccess);
        var request = new ReviseRiskDraft(command, tenant, program, id, 1, "Revised title", "Scenario", "Effect");
        var handler = new ReviseRiskDraftHandler(fixture.Operations());
        Assert.True((await handler.HandleAsync(RiskDraftSourceFixture.Context(request, user), CancellationToken.None)).IsSuccess);
        Assert.True((await handler.HandleAsync(RiskDraftSourceFixture.Context(request with
        {
            CommandId = Uuid.CreateVersion4(),
            ExpectedRevision = 2,
            Title = "Later title"
        }, user), CancellationToken.None)).IsSuccess);

        // Act
        var original = await handler.HandleAsync(RiskDraftSourceFixture.Context(request, user, "Updated display"), CancellationToken.None);
        var changed = await handler.HandleAsync(RiskDraftSourceFixture.Context(request with
        {
            ExpectedRevision = change == "revision" ? 2 : request.ExpectedRevision,
            Title = change == "content" ? "Changed original intent" : request.Title,
        }, change == "actor" ? Uuid.CreateVersion4() : user), CancellationToken.None);
        var hydrated = await fixture.Reader.HydrateAsync(new RiskDraft(tenant, id, command), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(original.IsSuccess, original.Error?.Message);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.Equal(3, hydrated.Revision);
        Assert.Empty(new AggregateScenario<RiskDraft>(hydrated).PendingEvents);
        Assert.Equal(2, Assert.IsType<RiskDraftRevised>(hydrated.Acceptance.SelectedFact).Revision);
        Assert.Equal(3, (await fixture.FactsAsync(tenant, id)).Count);
    }
}
