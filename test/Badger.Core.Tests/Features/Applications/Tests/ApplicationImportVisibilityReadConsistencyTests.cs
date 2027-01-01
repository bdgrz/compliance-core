using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Readers;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Queries;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Applications.Tests;

public sealed class ApplicationImportVisibilityReadConsistencyTests
{
    [Fact]
    public async Task ShouldReturnRetryableConflictGivenChangedVisibilityCursor()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var consistency = new ApplicationImportVisibilityReadConsistency(
            new FitzApplicationDirectory(new InMemoryKvClient()), new PendingEvents(tenant, []));
        var behavior = new ApplicationImportVisibilityBehavior(consistency);

        // Act
        var result = await behavior.HandleAsync(new RequestContext<ListApplications>(new ListApplications(tenant), RequestActor.System),
            _ => ValueTask.FromException<Result<Page<ApplicationView>>>(new ApplicationImportVisibilityChangedException()), CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.True(Assert.IsType<RequestError>(result.Error).IsTransient);
    }

    [Fact]
    public async Task ShouldBlockHandlerGivenRegisteredReadBehaviorAndPendingCommit()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var services = new ServiceCollection();
        services.AddSingleton<IApplicationDirectoryReader>(new FitzApplicationDirectory(new InMemoryKvClient()));
        services.AddSingleton<IDomainEventReader>(new PendingEvents(tenant, [Marker(tenant)]));
        services.AddScoped<ApplicationImportVisibilityReadConsistency>();
        services.AddPortia().AddRequestHandler<EmptyListHandler>()
            .AddRequestPipelineBehavior<ApplicationImportVisibilityBehavior>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>()
            .SendAsync(new ListApplications(tenant), RequestActor.System, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.True(Assert.IsType<RequestError>(result.Error).IsTransient);
        Assert.False(scope.ServiceProvider.GetRequiredService<EmptyListHandler>().WasCalled);
    }

    [Fact]
    public async Task ShouldRejectProjectionReadGivenPendingCommitMarker()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var directory = new FitzApplicationDirectory(new InMemoryKvClient());
        var events = new PendingEvents(tenant, [Marker(tenant)]);
        var consistency = new ApplicationImportVisibilityReadConsistency(directory, events);

        // Act
        var result = await consistency.CaptureAsync(tenant, CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.True(Assert.IsType<RequestError>(result.Error).IsTransient);
    }

    [Fact]
    public async Task ShouldRejectReadResultGivenCommitArrivesAfterCapture()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var directory = new FitzApplicationDirectory(new InMemoryKvClient());
        var events = new PendingEvents(tenant, []);
        var consistency = new ApplicationImportVisibilityReadConsistency(directory, events);
        var captured = await consistency.CaptureAsync(tenant, CancellationToken.None);
        Assert.True(captured.IsSuccess);
        events.Items = [Marker(tenant)];

        // Act
        var result = await consistency.ConfirmAsync(tenant, captured.Value, CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.True(Assert.IsType<RequestError>(result.Error).IsTransient);
    }

    static ApplicationImportCommitted Marker(Uuid tenant)
    {
        var stream = new EventStreamAddress(tenant.ToString(), ApplicationImportBatch.Area,
            Uuid.CreateVersion4().ToString());
        var content = new ImmutableContentRef(Uuid.CreateVersion4(), new string('0', 64), 2, "application/json",
            "import-test.v1");
        return new(tenant, "manual", "applications", Uuid.CreateVersion4(), 6, new string('0', 64), content,
            DateTimeOffset.UtcNow, new OperationProvenance(Uuid.CreateVersion4(), Uuid.CreateVersion4(), null,
                "CommitApplicationImportBatch", ActorReference.ForSystemProcess("test", "test"), stream, "initial",
                null, new string('0', 64), DateTimeOffset.UtcNow, stream, stream), content, 1, content, null, null);
    }

    internal sealed class EmptyListHandler : IRequestHandler<ListApplications, Page<ApplicationView>>
    {
        public bool WasCalled { get; private set; }

        public ValueTask<Result<Page<ApplicationView>>> HandleAsync(IRequestContext<ListApplications> context,
            CancellationToken ct)
        {
            WasCalled = true;
            return ValueTask.FromResult(Result<Page<ApplicationView>>.Success(new Page<ApplicationView>([], null)));
        }
    }

    sealed class PendingEvents(Uuid tenant, DomainEvent[] items) : IDomainEventReader
    {
        public DomainEvent[] Items { get; set; } = items;

        public IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream,
            ulong offset = 0, CancellationToken ct = default) =>
            ReadAsync(EventStreamPattern.ForPattern(tenant.ToString()), default, ct);

        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern,
            EventCursor cursor = default, [EnumeratorCancellation] CancellationToken ct = default)
        {
            await Task.CompletedTask;
            foreach (var ev in Items)
            {
                ct.ThrowIfCancellationRequested();
                yield return new DomainEventRecord(new EventStreamAddress(tenant.ToString(), "application_imports",
                    "source"), ev, 0, default);
            }
        }
    }
}
