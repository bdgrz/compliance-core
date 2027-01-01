using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Readers;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Handlers;
using Badger.Features.Applications.Queries;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Applications.Tests;

public sealed class SystemInstanceReadTests
{
    [Fact]
    public async Task ShouldReturnOnlyIndividuallyGrantedInstancesGivenRestrictedParent()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var visibleInstanceId = Uuid.CreateVersion4();
        var hiddenInstanceId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var actorId = RbacIds.Member(tenantId, userId);
        var now = DateTimeOffset.UtcNow;
        var source = new DeclaredApplication(tenantId, applicationId);
        Assert.True(source.Declare("Payroll", "Run payroll", null, actorId, "Manager",
            now, isRestricted: true).IsSuccess);
        var sourceReader = new SourceReader(source);
        var directory = new FitzApplicationDirectory(new InMemoryKvClient());
        await ProjectAsync(directory, tenantId,
            new ApplicationDeclared(tenantId, applicationId, "Payroll", "Run payroll",
                null, actorId, "Manager", now, ApplicationFacts.Application(tenantId, applicationId), null, IsRestricted: true),
            new SystemInstanceRegistered(tenantId, applicationId, visibleInstanceId, 1,
                "Production", "production", null, null, actorId, "Manager", now, ApplicationFacts.SystemInstance(tenantId, visibleInstanceId), null),
            new SystemInstanceRegistered(tenantId, applicationId, hiddenInstanceId, 1,
                "Staging", "staging", null, null, actorId, "Manager", now, ApplicationFacts.SystemInstance(tenantId, hiddenInstanceId), null));
        var events = new InMemoryEventStore();
        var consistency = new SystemInstanceReadConsistency(directory, sourceReader,
            new LegacySystemInstanceSource(directory, events), events);
        var visibility = RestrictedApplicationVisibilityFixture.Create(sourceReader,
            allowedScopes: [new AccessGrantScope(AccessGrantScopeKind.SystemInstance,
                visibleInstanceId)]);
        var handler = new ListSystemInstancesHandler(directory, consistency, visibility);

        // Act
        var result = await handler.HandleAsync(new RequestContext<ListSystemInstances>(
            new ListSystemInstances(tenantId, applicationId, 10), Actor(userId)),
            CancellationToken.None);
        var denied = await new ListSystemInstancesHandler(directory, consistency,
                RestrictedApplicationVisibilityFixture.Create(sourceReader)).HandleAsync(
            new RequestContext<ListSystemInstances>(new ListSystemInstances(
                tenantId, applicationId, 10), Actor(userId)), CancellationToken.None);

        // Assert
        Assert.Equal(visibleInstanceId, Assert.Single(result.Value.Items).SystemInstanceId);
        Assert.Null(result.Value.NextCursor);
        Assert.Equal(RequestErrorKind.NotFound,
            Assert.IsType<RequestError>(denied.Error).Kind);
    }

    [Fact]
    public async Task ShouldReportTransientLagUntilParentAndInstanceProjectGivenDeclaration()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var instanceId = Uuid.CreateVersion4();
        var actorId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        var source = new DeclaredApplication(tenantId, applicationId);
        Assert.True(source.Declare("Payroll", "Run payroll", null,
            actorId, "Manager", now).IsSuccess);
        var instance = new DeclaredSystemInstance(tenantId, instanceId);
        Assert.True(instance.Declare(applicationId, "Production", "production",
            null, null, actorId, "Manager", now).IsSuccess);
        var directory = new FitzApplicationDirectory(new InMemoryKvClient());
        var events = new InMemoryEventStore();
        var sourceReader = new SourceReader(source, instance);
        var visibility = RestrictedApplicationVisibilityFixture.Create(sourceReader);
        var consistency = new SystemInstanceReadConsistency(directory,
            sourceReader, new LegacySystemInstanceSource(directory, events), events);
        var get = new GetSystemInstanceHandler(directory, consistency, visibility);
        var list = new ListSystemInstancesHandler(directory, consistency, visibility);
        var exactRequest = new RequestContext<GetSystemInstance>(new GetSystemInstance(
            tenantId, applicationId, instanceId, 1, 1), new ClaimsPrincipal());
        var listRequest = new RequestContext<ListSystemInstances>(new ListSystemInstances(
            tenantId, applicationId, MinimumApplicationRevision: 1), new ClaimsPrincipal());

        // Act
        var absentProjection = await get.HandleAsync(exactRequest, CancellationToken.None);
        var absentList = await list.HandleAsync(listRequest, CancellationToken.None);
        await ProjectAsync(directory, tenantId,
            new ApplicationDeclared(tenantId, applicationId, "Payroll", "Run payroll",
                null, actorId, "Manager", now, ApplicationFacts.Application(tenantId, applicationId), null));
        var behindParent = await get.HandleAsync(exactRequest, CancellationToken.None);
        await ProjectAsync(directory, tenantId,
            new SystemInstanceRegistered(tenantId, applicationId, instanceId, 1,
                "Production", "production", null, null, actorId, "Manager", now, ApplicationFacts.SystemInstance(tenantId, instanceId), null));
        var caughtUp = await get.HandleAsync(exactRequest, CancellationToken.None);
        var caughtUpList = await list.HandleAsync(listRequest, CancellationToken.None);

        // Assert
        foreach (var result in new[] { absentProjection.Error, absentList.Error,
                     behindParent.Error })
        {
            var error = Assert.IsType<RequestError>(result);
            Assert.Equal(RequestErrorKind.Conflict, error.Kind);
            Assert.True(error.IsTransient);
        }
        Assert.Equal(instanceId, caughtUp.Value.SystemInstanceId);
        Assert.Equal(1, caughtUp.Value.Revision);
        Assert.Equal(instanceId, Assert.Single(caughtUpList.Value.Items).SystemInstanceId);
    }

    [Fact]
    public async Task ShouldDistinguishInvalidFutureAndEmptyListGivenSourceApplication()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var actorId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        var source = new DeclaredApplication(tenantId, applicationId);
        Assert.True(source.Declare("Payroll", "Run payroll", null,
            actorId, "Manager", now).IsSuccess);
        var directory = new FitzApplicationDirectory(new InMemoryKvClient());
        var events = new InMemoryEventStore();
        var sourceReader = new SourceReader(source);
        var consistency = new SystemInstanceReadConsistency(directory,
            sourceReader, new LegacySystemInstanceSource(directory, events), events);
        var visibility = RestrictedApplicationVisibilityFixture.Create(sourceReader);
        var list = new ListSystemInstancesHandler(directory, consistency, visibility);
        await ProjectAsync(directory, tenantId,
            new ApplicationDeclared(tenantId, applicationId, "Payroll", "Run payroll",
                null, actorId, "Manager", now, ApplicationFacts.Application(tenantId, applicationId), null));

        // Act
        var empty = await list.HandleAsync(new RequestContext<ListSystemInstances>(
            new ListSystemInstances(tenantId, applicationId, MinimumApplicationRevision: 1),
            new ClaimsPrincipal()), CancellationToken.None);
        var future = await list.HandleAsync(new RequestContext<ListSystemInstances>(
            new ListSystemInstances(tenantId, applicationId, MinimumApplicationRevision: 2),
            new ClaimsPrincipal()), CancellationToken.None);
        var invalid = await list.HandleAsync(new RequestContext<ListSystemInstances>(
            new ListSystemInstances(tenantId, applicationId, MinimumApplicationRevision: 0),
            new ClaimsPrincipal()), CancellationToken.None);
        var absentInstance = await new GetSystemInstanceHandler(directory, consistency,
                visibility).HandleAsync(
            new RequestContext<GetSystemInstance>(new GetSystemInstance(tenantId,
                applicationId, Uuid.CreateVersion4(), 1), new ClaimsPrincipal()),
            CancellationToken.None);

        // Assert
        Assert.Empty(empty.Value.Items);
        var futureError = Assert.IsType<RequestError>(future.Error);
        Assert.Equal(RequestErrorKind.Conflict, futureError.Kind);
        Assert.True(futureError.IsTransient);
        Assert.Contains("source", futureError.Message, StringComparison.Ordinal);
        Assert.Equal(RequestErrorKind.Validation,
            Assert.IsType<RequestError>(invalid.Error).Kind);
        Assert.Equal(RequestErrorKind.NotFound,
            Assert.IsType<RequestError>(absentInstance.Error).Kind);
    }

    [Fact]
    public async Task ShouldWaitForInstanceAreaGivenListProjectionBehindSource()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var instanceId = Uuid.CreateVersion4();
        var actorId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        var source = new DeclaredApplication(tenantId, applicationId);
        Assert.True(source.Declare("Payroll", "Run payroll", null,
            actorId, "Manager", now).IsSuccess);
        var events = new InMemoryEventStore();
        var appEvent = DomainEventSeed.Attach(new ApplicationDeclared(tenantId,
            applicationId, "Payroll", "Run payroll", null, actorId, "Manager", now, ApplicationFacts.Application(tenantId, applicationId), null),
            applicationId, 1);
        await events.AppendAsync(new EventStreamAddress(tenantId.ToString(),
            "applications", applicationId.ToString()), 0, [appEvent], TestContext.Current.CancellationToken);
        var appCheckpoint = await CheckpointAfterAsync(events, tenantId);
        var directory = new FitzApplicationDirectory(new InMemoryKvClient());
        await ProjectAtAsync(directory, tenantId, appEvent,
            ProjectionCheckpoint.Start, appCheckpoint);
        var instanceEvent = DomainEventSeed.Attach(new SystemInstanceRegistered(
            tenantId, applicationId, instanceId, 1, "Production", "production",
            null, null, actorId, "Manager", now, ApplicationFacts.SystemInstance(tenantId, instanceId), null), instanceId, 1);
        await events.AppendAsync(new EventStreamAddress(tenantId.ToString(),
            "system-instances", instanceId.ToString()), 0, [instanceEvent], TestContext.Current.CancellationToken);
        var instanceCheckpoint = await CheckpointAfterAsync(events, tenantId);
        var sourceReader = new SourceReader(source);
        var handler = new ListSystemInstancesHandler(directory,
            new SystemInstanceReadConsistency(directory, sourceReader,
                new LegacySystemInstanceSource(directory, events), events),
            RestrictedApplicationVisibilityFixture.Create(sourceReader));
        var request = new RequestContext<ListSystemInstances>(new ListSystemInstances(
            tenantId, applicationId, MinimumApplicationRevision: 1), new ClaimsPrincipal());

        // Act
        var lagging = await handler.HandleAsync(request, CancellationToken.None);
        await ProjectAtAsync(directory, tenantId, instanceEvent,
            appCheckpoint, instanceCheckpoint);
        var caughtUp = await handler.HandleAsync(request, CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict,
            Assert.IsType<RequestError>(lagging.Error).Kind);
        Assert.True(lagging.Error!.IsTransient);
        Assert.Equal(instanceId, Assert.Single(caughtUp.Value.Items).SystemInstanceId);
    }

    static async Task ProjectAsync(FitzApplicationDirectory directory, Uuid tenantId,
        params DomainEvent[] domainEvents)
    {
        var identity = new CheckpointIdentity("ApplicationDirectoryV2",
            EventStreamPattern.ForPattern(tenantId.ToString()));
        await using var batch = await directory.BeginAsync(
            new ProjectionBatchContext(identity, ProjectionCheckpoint.Start));
        foreach (var domainEvent in domainEvents)
            await directory.ApplyAsync(domainEvent);
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }

    static ClaimsPrincipal Actor(Uuid userId) => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString())], "test"));

    static async Task ProjectAtAsync(FitzApplicationDirectory directory, Uuid tenantId,
        DomainEvent domainEvent, ProjectionCheckpoint before, ProjectionCheckpoint after)
    {
        var identity = new CheckpointIdentity("ApplicationDirectoryV2",
            EventStreamPattern.ForPattern(tenantId.ToString()));
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(
            identity, before));
        await directory.ApplyAsync(domainEvent);
        await batch.CommitAsync(after);
    }

    static async Task<ProjectionCheckpoint> CheckpointAfterAsync(InMemoryEventStore events,
        Uuid tenantId)
    {
        var cursor = EventCursor.Start;
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(
                           tenantId.ToString()), cursor, CancellationToken.None))
            cursor = record.NextCursor;
        return new ProjectionCheckpoint(cursor);
    }

    sealed class SourceReader(DeclaredApplication application,
        DeclaredSystemInstance? instance = null) : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
            CancellationToken ct = default) where TAggregate : Aggregate =>
            ValueTask.FromResult(aggregate is DeclaredApplication
                ? (TAggregate)(Aggregate)application
                : instance is not null && aggregate.Id == instance.Id
                    ? (TAggregate)(Aggregate)instance
                    : aggregate);
    }
}
