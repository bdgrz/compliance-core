using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.History;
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
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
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
using Badger.Tests.Features.Exports.Tests;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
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

public sealed class ApplicationListContractTests
{
    [Fact]
    public async Task ShouldHideRestrictedApplicationWithoutLeakingPaginationGivenApplicationList()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var publicFirstId = Uuid.CreateVersion4();
        var restrictedId = Uuid.CreateVersion4();
        var publicLastId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        DomainEvent[] events =
        [
            new ApplicationDeclared(tenantId, publicFirstId, "A Payroll", "Run payroll",
                null, memberId, "Manager", now, ApplicationFacts.Application(tenantId, publicFirstId), null),
            new ApplicationDeclared(tenantId, restrictedId, "B Secret", "Run secret payroll",
                null, memberId, "Manager", now, ApplicationFacts.Application(tenantId, restrictedId), null, IsRestricted: true),
            new ApplicationDeclared(tenantId, publicLastId, "C Finance", "Close books",
                null, memberId, "Manager", now, ApplicationFacts.Application(tenantId, publicLastId), null),
        ];
        var directory = new FitzApplicationDirectory(new InMemoryKvClient());
        await ProjectAsync(directory, tenantId, events);
        var sources = new SourceMapReader(
            Declare(tenantId, publicFirstId, "A Payroll", false, memberId, now),
            Declare(tenantId, restrictedId, "B Secret", true, memberId, now),
            Declare(tenantId, publicLastId, "C Finance", false, memberId, now));
        var handler = new ListApplicationsHandler(directory,
            RestrictedApplicationVisibilityFixture.Create(sources));
        var actor = Actor(userId);

        // Act
        var first = await handler.HandleAsync(new RequestContext<ListApplications>(
            new ListApplications(tenantId, 1), actor), CancellationToken.None);
        var second = await handler.HandleAsync(new RequestContext<ListApplications>(
            new ListApplications(tenantId, 1, first.Value.NextCursor), actor), CancellationToken.None);

        // Assert
        Assert.Equal(publicFirstId, Assert.Single(first.Value.Items).ApplicationId);
        Assert.NotNull(first.Value.NextCursor);
        Assert.Equal(publicLastId, Assert.Single(second.Value.Items).ApplicationId);
        Assert.Null(second.Value.NextCursor);
    }

    [Fact]
    public async Task ShouldReturnNotFoundGivenDirectRestrictedApplicationReadWithoutGrant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var memberId = RbacIds.Member(tenantId, userId);
        var applicationId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        var source = Declare(tenantId, applicationId, "Secrets", true, memberId, now);
        var directory = new FitzApplicationDirectory(new InMemoryKvClient());
        await ProjectAsync(directory, tenantId, new ApplicationDeclared(tenantId,
            applicationId, "Secrets", "Run secrets", null, memberId, "Manager", now, ApplicationFacts.Application(tenantId, applicationId), null,
            IsRestricted: true));
        var sourceReader = new SourceMapReader(source);
        var handler = new GetApplicationHandler(directory, sourceReader,
            RestrictedApplicationVisibilityFixture.Create(sourceReader));

        // Act
        var result = await handler.HandleAsync(new RequestContext<GetApplication>(
            new GetApplication(tenantId, applicationId), Actor(userId)), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, Assert.IsType<RequestError>(result.Error).Kind);
    }

    [Theory]
    [InlineData(true, RequestErrorKind.Conflict)]
    [InlineData(false, RequestErrorKind.NotFound)]
    public async Task ShouldSeparateLagFromAbsenceGivenApplicationMissingFromDirectory(bool declared,
        RequestErrorKind expected)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var source = Declare(tenantId, Uuid.CreateVersion4(), "Payroll", false, RbacIds.Member(tenantId, userId),
            DateTimeOffset.UtcNow);
        var sourceReader = new SourceMapReader(source);
        var handler = new GetApplicationHandler(new FitzApplicationDirectory(new InMemoryKvClient()), sourceReader,
            RestrictedApplicationVisibilityFixture.Create(sourceReader));

        // Act
        var result = await handler.HandleAsync(new RequestContext<GetApplication>(new GetApplication(tenantId,
            declared ? source.Id : Uuid.CreateVersion4()), Actor(userId)), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, result.Error?.Kind);
        Assert.Equal(declared, result.Error?.IsTransient);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    public async Task ShouldRejectOutOfRangeLimitGivenApplicationLists(int limit)
    {
        // Arrange
        var scenario = await CreateScenarioAsync();
        var visibility = RestrictedApplicationVisibilityFixture.Create(
            new SourceReader(scenario.Source));
        var applications = new ListApplicationsHandler(scenario.Directory, visibility);
        var history = new ListApplicationRevisionsHandler(scenario.Directory,
            new ApplicationHistoryReadConsistency(scenario.Directory,
                new SourceReader(scenario.Source)), visibility);
        var events = new InMemoryEventStore();
        var instances = new ListSystemInstancesHandler(scenario.Directory,
            new SystemInstanceReadConsistency(scenario.Directory,
                new SourceReader(scenario.Source), new LegacySystemInstanceSource(scenario.Directory, events),
                events), visibility);

        // Act
        var applicationResult = await applications.HandleAsync(Context(new ListApplications(
            scenario.TenantId, limit)), CancellationToken.None);
        var historyResult = await history.HandleAsync(Context(new ListApplicationRevisions(
            scenario.TenantId, scenario.ApplicationId, limit)), CancellationToken.None);
        var instanceResult = await instances.HandleAsync(Context(new ListSystemInstances(
            scenario.TenantId, scenario.ApplicationId, limit)), CancellationToken.None);

        // Assert
        AssertValidation(applicationResult.Error);
        AssertValidation(historyResult.Error);
        AssertValidation(instanceResult.Error);
    }

    [Fact]
    public async Task ShouldRejectMalformedCursorGivenApplicationLists()
    {
        // Arrange
        var scenario = await CreateScenarioAsync();
        var visibility = RestrictedApplicationVisibilityFixture.Create(
            new SourceReader(scenario.Source));
        var applications = new ListApplicationsHandler(scenario.Directory, visibility);
        var history = new ListApplicationRevisionsHandler(scenario.Directory,
            new ApplicationHistoryReadConsistency(scenario.Directory,
                new SourceReader(scenario.Source)), visibility);
        var events = new InMemoryEventStore();
        var instances = new ListSystemInstancesHandler(scenario.Directory,
            new SystemInstanceReadConsistency(scenario.Directory,
                new SourceReader(scenario.Source), new LegacySystemInstanceSource(scenario.Directory, events),
                events), visibility);

        // Act
        var applicationResult = await applications.HandleAsync(Context(new ListApplications(
            scenario.TenantId, Cursor: "not-a-cursor")), CancellationToken.None);
        var historyResult = await history.HandleAsync(Context(new ListApplicationRevisions(
            scenario.TenantId, scenario.ApplicationId, Cursor: "not-a-cursor")),
            CancellationToken.None);
        var instanceResult = await instances.HandleAsync(Context(new ListSystemInstances(
            scenario.TenantId, scenario.ApplicationId, Cursor: "not-a-cursor")),
            CancellationToken.None);

        // Assert
        AssertValidation(applicationResult.Error);
        AssertValidation(historyResult.Error);
        AssertValidation(instanceResult.Error);
    }

    [Fact]
    public async Task ShouldRejectForeignTenantCursorGivenApplicationList()
    {
        // Arrange
        var firstTenantId = Uuid.CreateVersion4();
        var secondTenantId = Uuid.CreateVersion4();
        var actorId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        var directory = new FitzApplicationDirectory(new InMemoryKvClient());
        await ProjectAsync(directory, firstTenantId,
            new ApplicationDeclared(firstTenantId, Uuid.CreateVersion4(), "Payroll",
                "Run payroll", null, actorId, "Manager", now, ApplicationFacts.Application(firstTenantId, Uuid.CreateVersion4()), null),
            new ApplicationDeclared(firstTenantId, Uuid.CreateVersion4(), "Benefits",
                "Administer benefits", null, actorId, "Manager", now, ApplicationFacts.Application(firstTenantId, Uuid.CreateVersion4()), null));
        await ProjectAsync(directory, secondTenantId,
            new ApplicationDeclared(secondTenantId, Uuid.CreateVersion4(), "Finance",
                "Close books", null, actorId, "Manager", now, ApplicationFacts.Application(secondTenantId, Uuid.CreateVersion4()), null));
        var firstPage = await directory.ListAsync(firstTenantId, 1, null, TestContext.Current.CancellationToken);
        var visibility = RestrictedApplicationVisibilityFixture.Create(
            new SourceReader(new DeclaredApplication(secondTenantId, Uuid.CreateVersion4())));
        var handler = new ListApplicationsHandler(directory, visibility);

        // Act
        var result = await handler.HandleAsync(Context(new ListApplications(secondTenantId,
            Cursor: firstPage.NextCursor)), CancellationToken.None);

        // Assert
        AssertValidation(result.Error);
    }

    static RequestContext<T> Context<T>(T request) where T : IRequestBase =>
        new(request, new ClaimsPrincipal());

    static ClaimsPrincipal Actor(Uuid userId) => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString())], "test"));

    static void AssertValidation(RequestError? error) =>
        Assert.Equal(RequestErrorKind.Validation, Assert.IsType<RequestError>(error).Kind);

    static async Task<Scenario> CreateScenarioAsync()
    {
        var tenantId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var instanceId = Uuid.CreateVersion4();
        var actorId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        var source = new DeclaredApplication(tenantId, applicationId);
        Assert.True(source.Declare("Payroll", "Run payroll", null, actorId, "Manager", now)
            .IsSuccess);
        var directory = new FitzApplicationDirectory(new InMemoryKvClient());
        var identity = new CheckpointIdentity("ApplicationDirectoryV2",
            EventStreamPattern.ForPattern(tenantId.ToString()));
        await using var batch = await directory.BeginAsync(
            new ProjectionBatchContext(identity, ProjectionCheckpoint.Start));
        await directory.ApplyAsync(new ApplicationDeclared(tenantId, applicationId,
            "Payroll", "Run payroll", null, actorId, "Manager", now, ApplicationFacts.Application(tenantId, applicationId), null));
        await directory.ApplyAsync(new SystemInstanceRegistered(tenantId, applicationId,
            instanceId, 1, "Production", "production", null, "payroll-prod",
            actorId, "Manager", now, ApplicationFacts.SystemInstance(tenantId, instanceId), null));
        await batch.CommitAsync(ProjectionCheckpoint.Start);
        return new Scenario(tenantId, applicationId, source, directory);
    }

    static async Task ProjectAsync(FitzApplicationDirectory directory, Uuid tenantId,
        params DomainEvent[] events)
    {
        var identity = new CheckpointIdentity("ApplicationDirectoryV2",
            EventStreamPattern.ForPattern(tenantId.ToString()));
        await using var batch = await directory.BeginAsync(
            new ProjectionBatchContext(identity, ProjectionCheckpoint.Start));
        foreach (var domainEvent in events)
            await directory.ApplyAsync(domainEvent);
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }

    static DeclaredApplication Declare(Uuid tenantId, Uuid applicationId, string name,
        bool isRestricted, Uuid actorId, DateTimeOffset now)
    {
        var application = new DeclaredApplication(tenantId, applicationId);
        Assert.True(application.Declare(name, "Purpose", null, actorId, "Manager", now,
            isRestricted: isRestricted).IsSuccess);
        return application;
    }

    sealed record Scenario(Uuid TenantId, Uuid ApplicationId, DeclaredApplication Source,
        FitzApplicationDirectory Directory);

    sealed class SourceReader(Aggregate source) : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
            CancellationToken ct = default) where TAggregate : Aggregate =>
            ValueTask.FromResult((TAggregate)source);
    }

    sealed class SourceMapReader(params DeclaredApplication[] applications) : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
            CancellationToken ct = default) where TAggregate : Aggregate =>
            ValueTask.FromResult(aggregate is DeclaredApplication requested &&
                                 applications.FirstOrDefault(source => source.Id == requested.Id)
                                     is { } source
                ? (TAggregate)(Aggregate)source
                : aggregate);
    }
}
