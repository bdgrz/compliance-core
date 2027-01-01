using System.Security.Claims;
using Badger.Execution.Persistence;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Incidents.Services;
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
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SourceUse.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.Incidents.Handlers;
using Badger.Features.Incidents.Models;
using Badger.Features.Incidents.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Incidents.Tests;

public sealed class IncidentCreationRetryTests
{
    [Fact]
    public async Task ShouldReplayCreationWithoutNewFactGivenClockMovesBeforeExactRetry()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var incident = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var clock = new ClockStub();
        var events = new InMemoryEventStore();
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(events);
        services.AddPortia();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var executor = scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var content = new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
        var incidents = new ComplianceIncidentReader(reader, events, content);
        var handler = new RecordComplianceIncidentHandler(new IncidentOperations(new NativeOperationExecutor(reader, executor, content), incidents, content, clock));
        var body = new ComplianceIncidentContent(null, null, null, null, "Credential exposure", "Complete original authored incident.", "security", "high",
            clock.Now.AddHours(-2), clock.Now.AddHours(-1), RbacIds.Member(tenant, user), true, false, [Uuid.CreateVersion4()], "confidential", []);
        var request = new RecordComplianceIncident(tenant, program, incident, body);
        var actor = new ClaimsPrincipal(new ClaimsIdentity([new Claim("iss", "bdgrz"), new Claim("sub", user.ToString()), new Claim("name", "Reporter")], "UnitTest"));
        Assert.True((await handler.HandleAsync(new RequestContext<RecordComplianceIncident>(request, actor), CancellationToken.None)).IsSuccess);
        clock.Now = clock.Now.AddHours(1);

        // Act
        var retry = await handler.HandleAsync(new RequestContext<RecordComplianceIncident>(request, actor), CancellationToken.None);
        var facts = new List<DomainEvent>();
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(tenant.ToString(), "compliance-incidents", incident.ToString()), EventCursor.Start, CancellationToken.None))
            if (!record.Event.Metadata.IsAudit)
                facts.Add(record.Event);

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Single(facts);
    }
    sealed class ClockStub : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
