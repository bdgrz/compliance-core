using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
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
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Handlers;
using Badger.Features.Risks.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskDraftCreationIdentityTests
{
    [Fact]
    public async Task ShouldRetainOriginalRegistrationGivenTypedCreationRetryAfterRevision()
    {
        // Arrange
        await using var fixture = new RiskDraftSourceFixture();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var id = RiskDraft.IdFor(tenant, program, "R-01");
        await fixture.SeedProgramAsync(tenant, program, RbacIds.Member(tenant, user));
        var request = new CreateRiskDraft(id, tenant, program, "r-01", "Original title", "Scenario", "Effect");
        var create = new CreateRiskDraftHandler(fixture.Operations());
        Assert.True((await create.HandleAsync(RiskDraftSourceFixture.Context(request, user), CancellationToken.None)).IsSuccess);
        var revise = new ReviseRiskDraftHandler(fixture.Operations());
        Assert.True((await revise.HandleAsync(RiskDraftSourceFixture.Context(new ReviseRiskDraft(Uuid.CreateVersion4(), tenant, program, id,
            1, "Later title", "Later scenario", "Effect"), user), CancellationToken.None)).IsSuccess);

        // Act
        var original = await create.HandleAsync(RiskDraftSourceFixture.Context(request, user, "Updated profile"), CancellationToken.None);
        var changedActor = await create.HandleAsync(RiskDraftSourceFixture.Context(request, Uuid.CreateVersion4()), CancellationToken.None);
        var changedIntent = await create.HandleAsync(RiskDraftSourceFixture.Context(request with { Title = "Different creation" }, user), CancellationToken.None);
        var reloaded = await fixture.Reader.HydrateAsync(new RiskDraft(tenant, id, id), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(original.IsSuccess, original.Error?.Message);
        Assert.Equal(new RiskRegistration(id, "R-01", 1), original.Value);
        Assert.Equal(RequestErrorKind.Conflict, changedActor.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, changedIntent.Error?.Kind);
        Assert.Equal(2, reloaded.Revision);
        Assert.Empty(new AggregateScenario<RiskDraft>(reloaded).PendingEvents);
        Assert.Equal(2, (await fixture.FactsAsync(tenant, id)).Count);
    }

    [Fact]
    public async Task ShouldRejectWithoutAppendGivenAuthoredIdentityDiffersFromNormalizedIdentifierIdentity()
    {
        // Arrange
        await using var fixture = new RiskDraftSourceFixture();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var wrong = Uuid.CreateVersion4();
        var request = new CreateRiskDraft(wrong, tenant, program, "R-01", "Title", "Scenario", "Effect");
        var handler = new CreateRiskDraftHandler(fixture.Operations());

        // Act
        var result = await handler.HandleAsync(RiskDraftSourceFixture.Context(request, Uuid.CreateVersion4()), CancellationToken.None);
        var risk = await fixture.Reader.HydrateAsync(new RiskDraft(tenant, wrong), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, result.Error?.Kind);
        Assert.Equal(0, risk.Revision);
        Assert.Empty(new AggregateScenario<RiskDraft>(risk).PendingEvents);
    }
    [Fact]
    public async Task ShouldRefuseCrossTemplateRetryGivenIdenticalRiskContentAndIdentifier()
    {
        // Arrange
        await using var fixture = new RiskDraftSourceFixture();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var id = RiskDraft.IdFor(tenant, program, "R-TEMPLATE");
        await fixture.SeedProgramAsync(tenant, program, RbacIds.Member(tenant, user));
        var request = new CreateRiskDraft(id, tenant, program, "R-TEMPLATE", "Risk", "Scenario", "Effect")
        {
            TemplateOrigin = new(Uuid.CreateVersion4(), 1, "risk-entry"),
        };
        var handler = new CreateRiskDraftHandler(fixture.Operations());
        Assert.True((await handler.HandleAsync(RiskDraftSourceFixture.Context(request, user), CancellationToken.None)).IsSuccess);

        // Act
        var retry = await handler.HandleAsync(RiskDraftSourceFixture.Context(request, user), CancellationToken.None);
        var other = await handler.HandleAsync(RiskDraftSourceFixture.Context(request with
        {
            TemplateOrigin = request.TemplateOrigin with { TemplateId = Uuid.CreateVersion4() },
        }, user), CancellationToken.None);
        var read = await fixture.Reader.HydrateAsync(new RiskDraft(tenant, id), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(RequestErrorKind.Conflict, other.Error?.Kind);
        Assert.Equal(1, read.Revision);
    }

}
