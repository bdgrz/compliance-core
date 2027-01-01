using Badger.Execution.Persistence;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class ActorReferenceTests
{
    [Fact]
    public async Task ShouldPersistNamedSystemProcessGivenReactorEffect()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=1;Database=unused;Username=unused;Password=unused",
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance",
            }).Build();
        _ = services.AddCompliance(configuration);
        using var provider = services.BuildServiceProvider();
        var principals = provider.GetRequiredService<IReactorPrincipalProvider>();
        var actor = principals.GetPrincipal("TenantRbacBootstrap");
        await using var fixture = new StoreFixture();
        var tenantId = Uuid.CreateVersion4();
        var teamId = Uuid.CreateVersion4();
        var context = new RequestContext<DefineTeam>(new DefineTeam(tenantId, teamId,
            "Administrators"), actor);

        // Act
        var content = new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
        var result = await new DefineTeamHandler(
                new NativeOperationExecutor(fixture.Repository, fixture.Repository, content), content, TimeProvider.System)
            .HandleAsync(context, CancellationToken.None);
        DomainEventMetadata? metadata = null;
        await foreach (var record in fixture.Store.ReadAsync(
                           new Team(tenantId, teamId).Stream, 0, CancellationToken.None))
            metadata = record.Event.Metadata;

        // Assert
        Assert.True(result.IsSuccess);
        Assert.True(RequestActor.IsSystem(actor));
        Assert.Equal(new ActorAttribution("reactor:TenantRbacBootstrap", "bdgrz.system"),
            metadata?.Actor);
        Assert.Equal(ActorReference.ForSystemProcess("reactor:TenantRbacBootstrap",
                "TenantRbacBootstrap"),
            ActorReference.FromSystemMetadata(metadata!));
    }

    [Fact]
    public void ShouldLeaveProcessUnknownGivenLegacyGenericSystemActor()
    {
        // Arrange
        var metadata = new DomainEventMetadata(Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            1, DateTimeOffset.UtcNow)
        {
            Actor = new ActorAttribution("portia:system", "Portia"),
        };

        // Act
        var actor = ActorReference.FromSystemMetadata(metadata);

        // Assert
        Assert.Null(actor);
    }
}
