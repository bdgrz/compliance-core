using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Processes;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Features.Evidence.Models;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Commands;
using Badger.Features.Providers.Handlers;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Tests.Features.Providers.Tests;

public sealed class ProviderMalformedInputTests
{
    [Theory]
    [InlineData("null")]
    [InlineData("{\"name\":\"Provider\",\"provider_kind\":\"Supplier\",\"dependencies\":[null]}")]
    [InlineData("{\"name\":\"Provider\",\"provider_kind\":\"Supplier\",\"materiality_basis\":[null]}")]
    public async Task ShouldRejectMalformedNestedInputGivenRecordRevisionAndReferenceResolution(string json)
    {
        // Arrange
        var content = JsonSerializer.Deserialize(json, ComplianceCoreJsonContext.Default.ProviderContent)!;
        var tenantId = Uuid.CreateVersion4();
        var id = Uuid.CreateVersion4();
        var services = new ServiceCollection();
        var store = new InMemoryEventStore();
        services.AddSingleton<IEventStore>(store);
        services.AddSingleton<IDomainEventReader>(store);
        services.AddPortia();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var references = new ProviderReferences(scope.ServiceProvider.GetRequiredService<IAggregateReader>(), store);
        var actor = ProgramManagementServices.Actor(Uuid.CreateVersion4());
        var admission = new NamedRecordAdmission(new NativeOperationExecutor(
            scope.ServiceProvider.GetRequiredService<IAggregateReader>(),
            scope.ServiceProvider.GetRequiredService<IAggregateExecutor>(), null!),
            scope.ServiceProvider.GetRequiredService<IAggregateReader>(), null!, TimeProvider.System);

        // Act
        var creation = await new RecordProviderHandler(admission, references).HandleAsync(
            new RequestContext<RecordProvider>(new RecordProvider(id, tenantId, content), actor), CancellationToken.None);
        var revision = await new ReviseProviderHandler(admission, references).HandleAsync(
            new RequestContext<ReviseProvider>(new ReviseProvider(Uuid.CreateVersion4(), tenantId, id, 1, content),
                actor), CancellationToken.None);
        var resolved = await references.ResolveAsync(tenantId, content, CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, creation.Error!.Kind);
        Assert.Equal(RequestErrorKind.Validation, revision.Error!.Kind);
        Assert.Equal(RequestErrorKind.Validation, resolved.Error!.Kind);
        var owner = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new Provider(tenantId, id), TestContext.Current.CancellationToken);
        Assert.Equal(0UL, owner.CommittedStreamPosition);
    }
}
