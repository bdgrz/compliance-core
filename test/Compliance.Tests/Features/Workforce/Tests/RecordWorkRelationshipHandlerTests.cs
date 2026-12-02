using Bdgrz.Compliance.Features.Workforce.Projections;
using System.Security.Claims;
using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Features.AdvisorCollaboration.Processes;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Readiness.Models;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Models;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Features.Workforce.Contracts;
using Bdgrz.Compliance.Features.Workforce.Rules;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Tests.Features.AccessReviews.Tests;
using Bdgrz.Compliance.Tests.Features.Applications.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPopulations.Tests;
using Bdgrz.Compliance.Tests.Features.AuditorRequests.Tests;
using Bdgrz.Compliance.Tests.Features.Boundaries.Tests;
using Bdgrz.Compliance.Tests.Features.Changes.Tests;
using Bdgrz.Compliance.Tests.Features.Commitments.Tests;
using Bdgrz.Compliance.Tests.Features.ControlMappings.Tests;
using Bdgrz.Compliance.Tests.Features.Controls.Tests;
using Bdgrz.Compliance.Tests.Features.Criteria.Tests;
using Bdgrz.Compliance.Tests.Features.Evaluations.Tests;
using Bdgrz.Compliance.Tests.Features.Evidence.Tests;
using Bdgrz.Compliance.Tests.Features.Examinations.Tests;
using Bdgrz.Compliance.Tests.Features.Exports.Tests;
using Bdgrz.Compliance.Tests.Features.Incidents.Tests;
using Bdgrz.Compliance.Tests.Features.MethodologyTemplates.Tests;
using Bdgrz.Compliance.Tests.Features.NamedRecords.Tests;
using Bdgrz.Compliance.Tests.Features.NativeOperations.Tests;
using Bdgrz.Compliance.Tests.Features.Operations.Tests;
using Bdgrz.Compliance.Tests.Features.Policies.Tests;
using Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;
using Bdgrz.Compliance.Tests.Features.Processes.Tests;
using Bdgrz.Compliance.Tests.Features.Programs.Tests;
using Bdgrz.Compliance.Tests.Features.Providers.Tests;
using Bdgrz.Compliance.Tests.Features.Readiness.Tests;
using Bdgrz.Compliance.Tests.Features.Remediation.Tests;
using Bdgrz.Compliance.Tests.Features.Retention.Tests;
using Bdgrz.Compliance.Tests.Features.Risks.Tests;
using Bdgrz.Compliance.Tests.Features.Snapshots.Tests;
using Bdgrz.Compliance.Tests.Features.SourceFacts.Tests;
using Bdgrz.Compliance.Tests.Features.SourceUse.Tests;
using Bdgrz.Compliance.Tests.Features.SystemDescription.Tests;
using Bdgrz.Compliance.Tests.Features.TechnologyInventory.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance.Tests.Features.UserIdentities.Tests;
using Bdgrz.Compliance.Tests.Features.Work.Tests;
using Bdgrz.Compliance.Features.AccessControl.Authorizers;
using Bdgrz.Compliance.Features.Providers.Projections;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.Workforce.Aggregates;
using Bdgrz.Compliance.Features.Workforce.Authorizers;
using Bdgrz.Compliance.Features.Workforce.Commands;
using Bdgrz.Compliance.Features.Workforce.Events;
using Bdgrz.Compliance.Features.Workforce.Handlers;
using Bdgrz.Compliance.Features.Workforce.Models;
using Bdgrz.Compliance.Features.Workforce.Readers;
using Bdgrz.Compliance.Features.Workforce.Services;
using Bdgrz.Compliance.Tests;
namespace Bdgrz.Compliance.Tests.Features.Workforce.Tests;

[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class RecordWorkRelationshipHandlerTests
{
    [Theory]
    [InlineData("unchanged")]
    [InlineData("worker_type")]
    [InlineData("lifecycle")]
    [InlineData("manager")]
    [InlineData("department")]
    [InlineData("sponsor")]
    [InlineData("dates")]
    [InlineData("restricted_reason")]
    public async Task ShouldRefuseWithoutFactGivenLegacyGenericMutation(string change)
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        var initial = scenario.Request(null, null);
        Assert.True((await scenario.RecordAsync(initial, new GrantedPermissions())).IsSuccess);
        var generic = new ReviseWorkRelationship(scenario.TenantId,
            WorkRelationship.IdFor(scenario.TenantId, initial.SourceWorkerId), 1,
            initial.WorkerType, initial.LifecycleStatus, initial.StartDate,
            Department: initial.Department);
        generic = change switch
        {
            "unchanged" => generic,
            "worker_type" => generic with { WorkerType = "contractor" },
            "lifecycle" => generic with { LifecycleStatus = "on_leave" },
            "manager" => generic with { ManagerPersonId = scenario.ManagerId },
            "department" => generic with { Department = "Finance" },
            "sponsor" => generic with { SponsorPersonId = scenario.ManagerId },
            "dates" => generic with { StartDate = initial.StartDate.AddDays(1) },
            "restricted_reason" => generic with { EmploymentStatusReason = "A new restricted reason" },
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        };
        var before = await scenario.RelationshipEventsAsync();

        // Act
        var result = await Scenario.SendLegacyRevisionAsync(generic);

        // Assert
        var error = Assert.IsType<RequestError>(result.Error);
        Assert.Equal(RequestErrorKind.Conflict, error.Kind);
        Assert.Contains("named", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, await scenario.RelationshipEventsAsync());
    }

    [Fact]
    public async Task ShouldRefuseWithoutFactGivenLegacyRevisionForMissingRecord()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        var request = new ReviseWorkRelationship(scenario.TenantId,
            WorkRelationship.IdFor(scenario.TenantId, "E-100"), 0, "employee", "active", new DateOnly(2025, 1, 6));

        // Act
        var result = await Scenario.SendLegacyRevisionAsync(request);

        // Assert
        var error = Assert.IsType<RequestError>(result.Error);
        Assert.Equal(RequestErrorKind.Conflict, error.Kind);
        Assert.Contains("named", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await scenario.RelationshipEventsAsync());
    }

    [Theory]
    [InlineData("active", "employee", true)]
    [InlineData("active", "contractor", true)]
    [InlineData("active", "external_collaborator", false)]
    [InlineData("pending", "employee", false)]
    [InlineData("on_leave", "employee", false)]
    [InlineData("ended", "employee", false)]
    [InlineData(null, "employee", false)]
    public async Task ShouldRequireActiveInternalSponsorGivenInitialCollaboratorRecord(
        string? sponsorStatus, string sponsorType, bool accepted)
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        if (sponsorStatus is not null)
            await scenario.ProjectSponsorAsync(sponsorStatus, sponsorType);
        var request = scenario.Request(null, null) with
        {
            WorkerType = "external_collaborator",
            SponsorPersonId = scenario.ManagerId,
        };

        // Act
        var result = await scenario.RecordAsync(request, new GrantedPermissions());

        // Assert
        Assert.Equal(accepted, result.IsSuccess);
        var facts = await scenario.RelationshipEventsAsync();
        if (accepted)
            Assert.Equal(scenario.ManagerId, Assert.IsType<WorkRelationshipRecorded>(Assert.Single(facts)).Terms.SponsorPersonId);
        else
        {
            Assert.Equal(RequestErrorKind.Validation, Assert.IsType<RequestError>(result.Error).Kind);
            Assert.Empty(facts);
        }
    }

    [Fact]
    public async Task ShouldRefuseWithoutFactGivenInitialSponsorOnlyActiveInAnotherTenant()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        await scenario.ProjectSponsorAsync("active", tenantId: Uuid.CreateVersion4());
        var request = scenario.Request(null, null) with
        {
            WorkerType = "external_collaborator",
            SponsorPersonId = scenario.ManagerId,
        };

        // Act
        var result = await scenario.RecordAsync(request, new GrantedPermissions());

        // Assert
        Assert.Equal(RequestErrorKind.Validation, Assert.IsType<RequestError>(result.Error).Kind);
        Assert.Empty(await scenario.RelationshipEventsAsync());
    }

    [Fact]
    public async Task ShouldRefuseTransientlyWithoutFactGivenInitialSponsorProjectionBehindSource()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        await scenario.ProjectSponsorAsync("active");
        await scenario.AppendUnprojectedSponsorAsync();
        var request = scenario.Request(null, null) with
        {
            WorkerType = "external_collaborator",
            SponsorPersonId = scenario.ManagerId,
        };

        // Act
        var result = await scenario.RecordAsync(request, new GrantedPermissions());

        // Assert
        var error = Assert.IsType<RequestError>(result.Error);
        Assert.Equal(RequestErrorKind.Conflict, error.Kind);
        Assert.True(error.IsTransient);
        Assert.Empty(await scenario.RelationshipEventsAsync());
    }

    [Fact]
    public async Task ShouldPreserveExactRetryGivenInitialSponsorLaterDeparts()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        await scenario.ProjectSponsorAsync("active");
        var initial = scenario.Request(null, null) with
        {
            WorkerType = "external_collaborator",
            SponsorPersonId = scenario.ManagerId,
        };
        Assert.True((await scenario.RecordAsync(initial, new GrantedPermissions())).IsSuccess);
        await scenario.ProjectSponsorAsync("ended");

        // Act
        var result = await scenario.RecordAsync(initial, new GrantedPermissions(true, true));

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Single(await scenario.RelationshipEventsAsync());
    }

    [Fact]
    public async Task ShouldPreserveRestrictedRetryRefusalGivenInitialSponsorLaterDeparts()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        await scenario.ProjectSponsorAsync("active");
        var initial = scenario.Request(null, null) with
        {
            WorkerType = "external_collaborator",
            SponsorPersonId = scenario.ManagerId,
        };
        Assert.True((await scenario.RecordAsync(initial, new GrantedPermissions())).IsSuccess);
        await scenario.ProjectSponsorAsync("ended");

        // Act
        var result = await scenario.RecordAsync(initial, new GrantedPermissions());

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, Assert.IsType<RequestError>(result.Error).Kind);
        Assert.Single(await scenario.RelationshipEventsAsync());
    }

    [Fact]
    public async Task ShouldPassExternalProvenanceToOwnerGivenInitialRecordRequest()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        var source = new WorkforceSourceIdentity("hris", "PeopleSystem", "External-record-99", "Revision-7");
        var request = scenario.Request(null, null) with { Source = source };

        // Act
        var result = await scenario.RecordAsync(request, new GrantedPermissions());

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var fact = Assert.IsType<WorkRelationshipRecorded>(Assert.Single(await scenario.RelationshipEventsAsync()));
        Assert.Equal(source, fact.Source);
        Assert.Equal(WorkRelationship.IdFor(scenario.TenantId, "E-100"), fact.RelationshipId);
        Assert.Equal("E-100", fact.SourceWorkerId);
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    public async Task ShouldDenyEveryRestrictedGuessGivenHydratedRetryWithoutEitherFieldGrant(
        bool managerGrant, bool personalGrant, bool initiallyNull)
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        var userId = Uuid.CreateVersion4();
        var initial = scenario.Request(initiallyNull ? null : scenario.ManagerId,
            initiallyNull ? null : "retirement");
        Assert.True((await scenario.RecordAsync(initial, new GrantedPermissions(), userId: userId)).IsSuccess);
        var permissions = new GrantedPermissions(managerGrant, personalGrant);
        var guesses = new[]
        {
            initial with { SourceWorkerId = " e-100 " },
            initial with { ManagerPersonId = scenario.OtherManagerId },
            initial with { EmploymentStatusReason = "resignation" },
            initial with { ManagerPersonId = null, EmploymentStatusReason = null },
        };

        // Act
        var results = new List<Result<WorkRelationshipRegistration>>();
        foreach (var guess in guesses)
            results.Add(await scenario.RecordAsync(guess, permissions, userId: userId));

        // Assert
        Assert.False(results[0].IsSuccess,
            $"A matching restricted guess succeeded; changed manager/reason guesses returned " +
            $"{results[1].Error?.Kind}/{results[2].Error?.Kind}.");
        var denied = Assert.IsType<RequestError>(results[0].Error);
        Assert.Equal(RequestErrorKind.Forbidden, denied.Kind);
        Assert.All(results, result =>
        {
            var error = Assert.IsType<RequestError>(result.Error);
            Assert.Equal(denied.Kind, error.Kind);
            Assert.Equal(denied.Message, error.Message);
            Assert.Equal(denied.IsTransient, error.IsTransient);
        });
        Assert.Single(await scenario.RelationshipEventsAsync());
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public async Task ShouldCreateRelationshipGivenWorkforceManageWithoutBothReadGrants(
        bool managerGrant, bool personalGrant, bool initiallyNull)
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        var request = scenario.Request(initiallyNull ? null : scenario.ManagerId,
            initiallyNull ? null : "retirement");

        // Act
        var result = await scenario.RecordAsync(request,
            new GrantedPermissions(managerGrant, personalGrant));

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(WorkRelationship.IdFor(scenario.TenantId, request.SourceWorkerId),
            result.Value.RelationshipId);
        var recorded = Assert.IsType<WorkRelationshipRecorded>(
            Assert.Single(await scenario.RelationshipEventsAsync()));
        Assert.Equal(request.ManagerPersonId, recorded.Terms.ManagerPersonId);
        Assert.Equal(request.EmploymentStatusReason, recorded.Terms.EmploymentStatusReason);
    }

    [Fact]
    public async Task ShouldPreserveInitialAttributionAndConflictsGivenBothGrantsAfterRevision()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        var initial = scenario.Request(scenario.ManagerId, "retirement");
        Assert.True((await scenario.RecordAsync(initial, new GrantedPermissions())).IsSuccess);
        await scenario.SeedLegacyRevisionAsync(initial with
        {
            Department = "Operations",
            ManagerPersonId = scenario.OtherManagerId,
            EmploymentStatusReason = "transfer",
        });
        var before = await scenario.RelationshipEventsAsync();
        var original = Assert.IsType<WorkRelationshipRecorded>(before[0]);
        var permissions = new GrantedPermissions(true, true);

        // Act
        var identical = await scenario.RecordAsync(initial with
        {
            SourceWorkerId = " e-100 ",
            Department = " Engineering ",
        }, permissions);
        var publicChange = await scenario.RecordAsync(initial with { Department = "Finance" }, permissions);
        var managerChange = await scenario.RecordAsync(initial with
        {
            ManagerPersonId = scenario.OtherManagerId,
        }, permissions);
        var reasonChange = await scenario.RecordAsync(initial with
        {
            EmploymentStatusReason = "resignation",
        }, permissions);
        var after = await scenario.RelationshipEventsAsync();

        // Assert
        Assert.True(identical.IsSuccess);
        Assert.Equal(original.RelationshipId, identical.Value.RelationshipId);
        Assert.All(new[] { publicChange, managerChange, reasonChange }, result =>
            Assert.Equal(RequestErrorKind.Conflict, Assert.IsType<RequestError>(result.Error).Kind));
        Assert.Equal(2, after.Count);
        var retained = Assert.IsType<WorkRelationshipRecorded>(after[0]);
        Assert.Equal(original.Actor, retained.Actor);
        Assert.Equal(original.ChangedAt, retained.ChangedAt);
        Assert.Equal(original.Metadata, retained.Metadata);
        Assert.Equal(2, Assert.IsType<WorkRelationshipRevised>(after[1]).Revision);
    }

    [Fact]
    public async Task ShouldHideRelationshipGivenActorOutsideRequestedTenant()
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        var initial = scenario.Request(scenario.ManagerId, "retirement");
        Assert.True((await scenario.RecordAsync(initial, new GrantedPermissions())).IsSuccess);
        var foreign = initial with { TenantId = Uuid.CreateVersion4() };

        // Act
        var matching = await scenario.RecordAsync(foreign,
            new GrantedPermissions(true, true), tenantMember: false);
        var changed = await scenario.RecordAsync(foreign with
        {
            ManagerPersonId = null,
            EmploymentStatusReason = null,
        }, new GrantedPermissions(true, true), tenantMember: false);

        // Assert
        var matchingError = Assert.IsType<RequestError>(matching.Error);
        var changedError = Assert.IsType<RequestError>(changed.Error);
        Assert.Equal(RequestErrorKind.NotFound, matchingError.Kind);
        Assert.Equal(matchingError.Message, changedError.Message);
        Assert.Equal(RequestErrorKind.NotFound, changedError.Kind);
        Assert.Single(await scenario.RelationshipEventsAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldDenyEveryGuessGivenConcurrentCreationBeforeExecutorHydration(
        bool changedGuess)
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        var winner = scenario.Request(scenario.ManagerId, "retirement");
        var submitted = changedGuess ? winner with
        {
            ManagerPersonId = scenario.OtherManagerId,
            EmploymentStatusReason = "resignation",
        } : winner;
        var reader = new ConcurrentCreationReader(scenario.Reader, async () =>
            Assert.True((await scenario.RecordAsync(winner, new GrantedPermissions())).IsSuccess),
            beforeHydration: true);
        var executor = new AggregateExecutor(reader, scenario.Writer);

        // Act
        var result = await scenario.RecordAsync(submitted, new GrantedPermissions(), executor);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, Assert.IsType<RequestError>(result.Error).Kind);
        Assert.Single(await scenario.RelationshipEventsAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldConflictWithoutComparingWinnerGivenCreationAfterEmptyHydration(
        bool changedGuess)
    {
        // Arrange
        await using var scenario = await Scenario.CreateAsync();
        var winner = scenario.Request(scenario.ManagerId, "retirement");
        var submitted = changedGuess ? winner with
        {
            ManagerPersonId = scenario.OtherManagerId,
            EmploymentStatusReason = "resignation",
        } : winner;
        var reader = new ConcurrentCreationReader(scenario.Reader, async () =>
            Assert.True((await scenario.RecordAsync(winner, new GrantedPermissions())).IsSuccess));
        var executor = new AggregateExecutor(reader, scenario.Writer);

        // Act
        var conflict = await Assert.ThrowsAsync<EventStreamConcurrencyException>(() =>
            scenario.RecordAsync(submitted, new GrantedPermissions(), executor));
        var retry = await scenario.RecordAsync(submitted, new GrantedPermissions());

        // Assert
        Assert.NotNull(conflict);
        Assert.Equal(RequestErrorKind.Forbidden, Assert.IsType<RequestError>(retry.Error).Kind);
        var recorded = Assert.IsType<WorkRelationshipRecorded>(
            Assert.Single(await scenario.RelationshipEventsAsync()));
        Assert.Equal(winner.ManagerPersonId, recorded.Terms.ManagerPersonId);
        Assert.Equal(winner.EmploymentStatusReason, recorded.Terms.EmploymentStatusReason);
    }

    sealed class Scenario : IAsyncDisposable
    {
        readonly ServiceProvider _provider;
        readonly CassieRepositoryTestDatabase _database;
        readonly AsyncServiceScope _scope;
        bool _sponsorProjected;

        Scenario(ServiceProvider provider, CassieRepositoryTestDatabase database)
        {
            _provider = provider;
            _database = database;
            Roster = new CassieWorkforceObservationDirectory(database.Database);
            _scope = provider.CreateAsyncScope();
        }

        public CassieWorkforceObservationDirectory Roster { get; }
        public Uuid TenantId { get; } = Uuid.CreateVersion4();
        public Uuid PersonId { get; } = Uuid.CreateVersion4();
        public Uuid ManagerId { get; } = Uuid.CreateVersion4();
        public Uuid OtherManagerId { get; } = Uuid.CreateVersion4();
        public IAggregateReader Reader => _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        public IAggregateWriter Writer => _scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        IAggregateExecutor Executor => _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        IEventStore Events => _scope.ServiceProvider.GetRequiredService<IEventStore>();

        public static async Task<Scenario> CreateAsync()
        {
            var services = new ServiceCollection();
            var personEvents = new InMemoryEventStore();
            services.AddSingleton<IEventStore>(personEvents);
            services.AddSingleton<IDomainEventReader>(personEvents);
            services.AddSingleton(TimeProvider.System);
            services.AddPortia();
            services.AddPersonNativeFixtures();
            var scenario = new Scenario(services.BuildServiceProvider(
                new ServiceProviderOptions { ValidateScopes = true }),
                await CassieRepositoryTestDatabase.OpenAsync(CassieWorkforceSchema.Statements));
            foreach (var id in new[] { scenario.PersonId, scenario.ManagerId, scenario.OtherManagerId })
            {
                var person = new PersonRules(scenario.TenantId, id);
                Assert.True(person.Record("Recorded person", null,
                    ActorReference.ForMember(Uuid.CreateVersion4(), "Author"),
                    DateTimeOffset.UtcNow).IsSuccess);
                await PersonSeeds.AppendAsync(scenario._scope.ServiceProvider, person);
            }
            return scenario;
        }

        public RecordWorkRelationship Request(Uuid? managerId, string? reason) => new(
            TenantId, PersonId, "E-100", "employee", "active", new DateOnly(2025, 1, 6),
            Department: "Engineering", ManagerPersonId: managerId, EmploymentStatusReason: reason);

        public async Task<Result<WorkRelationshipRegistration>> RecordAsync(
            RecordWorkRelationship request, IPermissionAuthorizer permissions,
            IAggregateExecutor? executor = null, bool tenantMember = true, Uuid? userId = null)
        {
            var actor = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("iss", "bdgrz"), new Claim("sub", (userId ?? Uuid.CreateVersion4()).ToString())],
                "BdgrzSession"));
            var authorized = await new WorkforceAuthorizer(new FixedMembershipDirectory(tenantMember),
                    new ActiveTenant(), permissions)
                .AuthorizeAsync(new RequestContext<IWorkforceRequest>(request, actor),
                    CancellationToken.None);
            if (!authorized.IsSuccess)
                return Result<WorkRelationshipRegistration>.Failure(authorized.Error);
            var recorded = await new RecordWorkRelationshipHandler(executor ?? Executor, Reader,
                    permissions, Roster, new WorkforceObservationReadConsistency(Roster,
                        _scope.ServiceProvider.GetRequiredService<IDomainEventReader>()), TimeProvider.System)
                .HandleAsync(new RequestContext<RecordWorkRelationship>(request, actor),
                    CancellationToken.None);
            return recorded.IsSuccess
                ? Result<WorkRelationshipRegistration>.Success(recorded.Value!.Value)
                : Result<WorkRelationshipRegistration>.Failure(recorded.Error!);
        }

        public async Task ProjectSponsorAsync(string status, string workerType = "employee", Uuid? tenantId = null)
        {
            var tenant = tenantId ?? TenantId;
            await using var batch = await Roster.BeginAsync(new ProjectionBatchContext(
                new CheckpointIdentity("WorkforceObservationsV1",
                    EventStreamPattern.ForPattern(tenant.ToString(), "work-relationships")), ProjectionCheckpoint.Start));
            if (status == "ended" && _sponsorProjected)
                await Roster.ApplyAsync(new WorkRelationshipEnded(tenant, WorkRelationship.IdFor(tenant, "SP-100"),
                    "SP-100", 2, new DateOnly(2026, 9, 1), "Left", ActorReference.ForMember(ManagerId, "Sponsor"), DateTimeOffset.UtcNow));
            else
                await Roster.ApplyAsync(new WorkRelationshipRecorded(tenant, WorkRelationship.IdFor(tenant, "SP-100"),
                    ManagerId, "SP-100", new WorkRelationshipTerms(workerType, status, new DateOnly(2025, 1, 6),
                        status == "ended" ? new DateOnly(2026, 9, 1) : null, null, null, workerType == "external_collaborator" ? OtherManagerId : null),
                    ActorReference.ForMember(ManagerId, "Sponsor"), DateTimeOffset.UtcNow));
            await batch.CommitAsync(ProjectionCheckpoint.Start);
            _sponsorProjected = true;
        }

        public async Task AppendUnprojectedSponsorAsync()
        {
            var id = WorkRelationship.IdFor(TenantId, "UNPROJECTED");
            var fact = DomainEventSeed.Attach(new WorkRelationshipRecorded(TenantId, id, ManagerId, "UNPROJECTED",
                new WorkRelationshipTerms("employee", "active", new DateOnly(2025, 1, 6), null, null, null, null),
                ActorReference.ForMember(ManagerId, "Sponsor"), DateTimeOffset.UtcNow), id, 1);
            await Events.AppendAsync(new WorkRelationship(TenantId, id).Stream, 0, [fact]);
        }

        public static ValueTask<Result> SendLegacyRevisionAsync(ReviseWorkRelationship request)
        {
            IRequestHandler<ReviseWorkRelationship> handler = new ReviseWorkRelationshipHandler();
            var actor = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("iss", "bdgrz"), new Claim("sub", Uuid.CreateVersion4().ToString())], "BdgrzSession"));
            return handler.HandleAsync(new RequestContext<ReviseWorkRelationship>(request, actor), CancellationToken.None);
        }

        public async Task SeedLegacyRevisionAsync(RecordWorkRelationship terms)
        {
            var relationship = await Reader.HydrateAsync(new WorkRelationship(TenantId,
                WorkRelationship.IdFor(TenantId, terms.SourceWorkerId)));
            var fact = DomainEventSeed.Attach(new WorkRelationshipRevised(TenantId, relationship.Id,
                relationship.Revision + 1,
                new WorkRelationshipTerms(terms.WorkerType, terms.LifecycleStatus, terms.StartDate,
                    terms.EndDate, terms.Department, terms.ManagerPersonId, terms.SponsorPersonId,
                    terms.EmploymentStatusReason), ActorReference.ForMember(Uuid.CreateVersion4(), "Editor"),
                DateTimeOffset.UtcNow), relationship.Id, (ulong)relationship.Revision + 1);
            await Events.AppendAsync(relationship.Stream, (ulong)relationship.Revision, [fact]);
        }

        public async Task<List<DomainEvent>> RelationshipEventsAsync()
        {
            var events = new List<DomainEvent>();
            await foreach (var record in Events.ReadAsync(new WorkRelationship(TenantId,
                               WorkRelationship.IdFor(TenantId, "E-100")).Stream,
                               0, CancellationToken.None))
                events.Add(record.Event);
            return events;
        }

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
            await Roster.DisposeAsync();
            await _database.DisposeAsync();
        }
    }

    sealed class ConcurrentCreationReader(IAggregateReader inner, Func<Task> create,
        bool beforeHydration = false)
        : IAggregateReader
    {
        bool _created;

        public async ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
            CancellationToken ct = default) where TAggregate : Aggregate
        {
            if (!_created && beforeHydration && aggregate is WorkRelationship)
            {
                _created = true;
                await create();
            }
            var hydrated = await inner.HydrateAsync(aggregate, ct);
            if (!_created && hydrated is WorkRelationship { IsCreated: false })
            {
                _created = true;
                await create();
            }
            return hydrated;
        }
    }

    sealed class GrantedPermissions(bool manager = false, bool personal = false) : IPermissionAuthorizer
    {
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId,
            string permission, CancellationToken ct = default) => ValueTask.FromResult(
            permission == RbacPermissions.WorkforceManage ||
            manager && permission == FieldClasses.WorkforceManagerChain.ReadPermission ||
            personal && permission == FieldClasses.WorkforcePersonalDetails.ReadPermission);
    }
}
