using Badger.Execution.Persistence;
using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Risks.Readers;
using Badger.Features.Risks.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Handlers;
using Badger.Features.Risks.Models;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskDraftNativePayloadTests
{
    [Fact]
    public async Task ShouldAcceptMaximumValidEscapedNarrativeGivenCompactRiskDraftStorage()
    {
        // Arrange
        await using var fixture = new RiskDraftSourceFixture();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var id = RiskDraft.IdFor(tenant, program, "R-ESCAPED");
        await fixture.SeedProgramAsync(tenant, program, RbacIds.Member(tenant, user));
        var request = new CreateRiskDraft(id, tenant, program, "R-ESCAPED", new string('t', 200), new string('\u0001', 8000), new string('\u0001', 8000), new string('\u0001', 4000));

        // Act
        var result = await new CreateRiskDraftHandler(fixture.Operations()).HandleAsync(RiskDraftSourceFixture.Context(request, user), CancellationToken.None);
        var owner = await fixture.Reader.HydrateAsync(new RiskDraft(tenant, id), TestContext.Current.CancellationToken);
        var source = await fixture.Drafts.ReadAsync(tenant, program, id, TestContext.Current.CancellationToken);
        var fact = Assert.IsType<RiskDraftCreated>(Assert.Single(await fixture.FactsAsync(tenant, id)));
        var directory = new FitzRiskDraftDirectory(new InMemoryKvClient(), fixture.Content, fixture.Drafts);
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(new CheckpointIdentity(FitzRiskDraftDirectory.ProjectorName,
            EventStreamPattern.ForPattern(tenant.ToString(), RiskDraft.Area)), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(fact, TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var projected = await directory.GetAsync(tenant, id, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(1, owner.Revision);
        Assert.Equal(request.Scenario, source.Current!.Content.Scenario);
        Assert.Equal(request.PotentialEffect, projected!.Content.PotentialEffect);
        Assert.True(JsonSerializer.SerializeToUtf8Bytes(source.Current, ComplianceCoreJsonContext.Default.RiskDraftRevisionView).Length > RiskDraft.MaximumDraftEventPayloadBytes);
        Assert.True(DomainEventPayload.Size(fact) < 12 * 1024);
        var response = await FirstResponses.ReplayAsync(fixture.Content, tenant.ToString(), fact.FirstResponse!, TestContext.Current.CancellationToken);
        Assert.Equal(200, response.HttpStatus);
        Assert.Equal(RiskDraftOperations.RegistrationSchema, response.ResultSchema);
    }
}
