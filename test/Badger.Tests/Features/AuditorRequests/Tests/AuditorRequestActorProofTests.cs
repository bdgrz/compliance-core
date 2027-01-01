using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Content.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Readers;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AuditorRequests.Tests;

public sealed class AuditorRequestActorProofTests
{
    [Theory]
    [InlineData("member", "malformed-member-id")]
    [InlineData("system_process", "fd4b2565-1686-4e2c-bcb5-6b6b9c149257")]
    public async Task ShouldClassifyContradictoryNativeActorAsPermanentContentFailureGivenRequestRead(string kind, string id)
    {
        // Arrange
        await using var fixture = new AuditorRequestFixture();
        var requestId = await fixture.SeedRequestAsync();
        var native = (await fixture.RequestAsync(requestId)).Recorded!;
        var actorId = kind == "member" ? id : native.Operation.Actor.Id;
        var altered = native with { Operation = native.Operation with { Actor = new ActorReference(kind, actorId, "Contradictory actor") } };
        altered.AttachMetadata(native.Metadata);
        var events = new InMemoryEventStore();
        await events.AppendAsync(new AuditorRequest(fixture.TenantId, fixture.ProgramId, requestId).Stream, 0,
            [altered], CancellationToken.None);
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(events);
        services.AddPortia();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var requests = new AuditorRequestReader(scope.ServiceProvider.GetRequiredService<IAggregateReader>(), events,
            fixture.Content);

        // Act
        var error = await Record.ExceptionAsync(async () => _ = await requests.ReadAsync(fixture.TenantId,
            fixture.ProgramId, requestId, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(error);
        Assert.IsNotType<ImmutableContentUnavailableException>(error);
        Assert.Equal(1, (await fixture.RequestAsync(requestId)).Revision);
    }
}
