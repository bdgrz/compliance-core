using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AuditPopulations.Aggregates;
using Badger.Features.AuditPopulations.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AuditPopulations.Tests;

public sealed partial class DefineAuditPopulationHandlerTests
{
    [Fact]
    public async Task ShouldRetainAllSeventyDefinitionsWithoutLifetimeCapGivenAuditPopulationNativeCapacity()
    {
        // Arrange
        await using var fixture = new Fixture();
        var close = await fixture.SeedClosedPeriodAsync();
        Assert.True((await fixture.Handler().HandleAsync(fixture.Context(new DefineAuditPopulation(fixture.TenantId,
            fixture.ProgramId, fixture.PopulationId, fixture.PeriodId, close, fixture.Definition())), CancellationToken.None)).IsSuccess);

        // Act
        for (var revision = 1; revision < 70; revision++)
        {
            fixture.AdvanceClock();
            var accepted = await ExecutePopulationAsync(fixture, new ReviseAuditPopulationDefinition(Uuid.CreateVersion4(), fixture.TenantId,
                fixture.ProgramId, fixture.PopulationId, revision, "Approved production changes", "Include approved changes.",
                "Exclude canceled changes.", $"Retained definition reason {revision}"), RequestMetadata.Create());
            Assert.True(accepted.IsSuccess, $"Definition {revision + 1}: {accepted.Error?.Message}");
        }
        var owner = await fixture.Reader.HydrateAsync(new Badger.Features.AuditPopulations.Aggregates.AuditPopulation(
            fixture.TenantId, fixture.ProgramId, fixture.PopulationId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(70, owner.Revision);
        var complete = await fixture.Populations.ReadAsync(fixture.TenantId, fixture.ProgramId, fixture.PopulationId, TestContext.Current.CancellationToken);
        Assert.Equal(70, complete.View!.DefinitionVersions.Count);
        Assert.Equal("Retained definition reason 1", complete.View.DefinitionVersions[1].ChangeReason);
        Assert.Equal(70, owner.Header!.DefinitionVersion);
    }
}
