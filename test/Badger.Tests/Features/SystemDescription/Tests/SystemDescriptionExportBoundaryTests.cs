using Cntryl.Portia;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Commands;
using Badger.Features.SystemDescription.Handlers;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.SystemDescription.Tests;

public sealed class SystemDescriptionExportBoundaryTests
{
    [Fact]
    public async Task ShouldKeepBusinessRevisionGivenIndependentTechnicalExport()
    {
        // Arrange
        await using var fixture = new SystemDescriptionNativeFixture();
        await fixture.SeedAsync(approved: true);
        var before = (await fixture.Descriptions.ReadAsync(fixture.Tenant, fixture.Program, fixture.Description, TestContext.Current.CancellationToken)).Revision;
        var request = new GenerateSystemDescriptionExport(Uuid.CreateVersion4(), fixture.Tenant, fixture.Program, fixture.Description, 1, "pdf", "exact-version-export");

        // Act
        var generated = await new GenerateSystemDescriptionExportHandler(fixture.Exports).HandleAsync(fixture.Context(request), CancellationToken.None);
        var after = await fixture.Descriptions.ReadAsync(fixture.Tenant, fixture.Program, fixture.Description, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(generated.IsSuccess, generated.Error?.Message);
        Assert.Equal(before, after.Revision);
        Assert.Equal(3, (await fixture.FactsAsync()).Count);
    }
}
