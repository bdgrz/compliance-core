using System.Security.Claims;
using System.Text.Json;
using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Bdgrz.Compliance.Features.AccessControl.History;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.Applications.Services;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.Boundaries.Rules;
using Bdgrz.Compliance.Features.Commitments.Rules;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Controls.Rules;
using Bdgrz.Compliance.Features.Evaluations.Rules;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NamedRecords.Contracts;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.TechnologyInventory.Models;
using Bdgrz.Compliance.Features.TechnologyInventory.Readers;
using Bdgrz.Compliance.Features.TechnologyInventory.Services;
using Bdgrz.Compliance.Features.Tenants.Contracts;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Features.Workforce.Rules;
using Bdgrz.Compliance.Tests.Features.AccessReviews.Tests;
using Bdgrz.Compliance.Tests.Features.AdvisorCollaboration.Tests;
using Bdgrz.Compliance.Tests.Features.Applications.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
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
using Bdgrz.Compliance.Tests.Features.Risks.Tests;
using Bdgrz.Compliance.Tests.Features.Snapshots.Tests;
using Bdgrz.Compliance.Tests.Features.SourceFacts.Tests;
using Bdgrz.Compliance.Tests.Features.SystemDescription.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance.Tests.Features.UserIdentities.Tests;
using Bdgrz.Compliance.Tests.Features.Work.Tests;
using Bdgrz.Compliance.Tests.Features.Workforce.Tests;
using Bdgrz.Compliance;
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.AccessControl.Authorizers;
using Bdgrz.Compliance.Features.Applications.Aggregates;
using Bdgrz.Compliance.Features.Applications.Commands;
using Bdgrz.Compliance.Features.Applications.Events;
using Bdgrz.Compliance.Features.Applications.Projections;
using Bdgrz.Compliance.Features.Applications.Queries;
using Bdgrz.Compliance.Features.Applications.Readers;
using Bdgrz.Compliance.Features.Incidents.Commands;
using Bdgrz.Compliance.Features.Providers.Projections;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.TechnologyInventory.Aggregates;
using Bdgrz.Compliance.Features.TechnologyInventory.Commands;
using Bdgrz.Compliance.Features.TechnologyInventory.Projections;
using Bdgrz.Compliance.Features.TechnologyInventory.Queries;
using Bdgrz.Compliance.Features.Tenants.Aggregates;
using Bdgrz.Compliance.Features.Tenants.Readers;
using Bdgrz.Compliance.Tests;
namespace Bdgrz.Compliance.Tests.Features.AccessControl.Tests;

public sealed class InventoryManagementIndependenceTests
{
    [Fact]
    public async Task ShouldReuseOriginalDeclarationGivenSameApplicationIdAndFreshRequestContexts()
    {
        // Arrange
        await using var fixture = new Fixture("client_personnel", governedDeclarationsEnabled: true);
        await fixture.SeedPersonAsync();
        var key = Uuid.CreateVersion4();
        var json = $$"""
            {"application_id":"{{key}}","tenant_id":"{{fixture.Tenant}}","name":"Governed application","purpose":"Business purpose",
             "classification":"internal","system_owner_person_id":"{{fixture.PersonId}}",
             "access_owner_person_id":"{{fixture.PersonId}}","is_restricted":false,
             "application_kind":"service","criticality":"critical"}
            """;
        var firstRequest = JsonSerializer.Deserialize(json, ComplianceCoreJsonContext.Default.DeclareApplication)!;
        var retryRequest = JsonSerializer.Deserialize(json, ComplianceCoreJsonContext.Default.DeclareApplication)!;
        var firstContext = fixture.Context(false);
        var retryContext = fixture.Context(false);
        Assert.NotEqual(firstContext.RequestId, retryContext.RequestId);

        // Act
        var first = await fixture.Bus.DispatchAsync(firstRequest, firstContext, TestContext.Current.CancellationToken);
        var retry = await fixture.Bus.DispatchAsync(retryRequest, retryContext, TestContext.Current.CancellationToken);
        var events = await fixture.ApplicationEventsAsync(fixture.Tenant);

        // Assert
        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        var declared = Assert.IsType<ApplicationDeclared>(Assert.Single(events));
        Assert.Equal(first.Value!.ApplicationId, retry.Value!.ApplicationId);
        Assert.Equal(first.Value.ApplicationId, declared.ApplicationId);
        Assert.Equal(RbacIds.Member(fixture.Tenant, fixture.User), declared.ActorMemberId);
        Assert.Equal(fixture.PersonId, declared.SystemOwnerPersonId);
        Assert.Equal(fixture.PersonId, declared.AccessOwnerPersonId);
        Assert.Equal("service", declared.ApplicationKind);
        Assert.Equal("critical", declared.Criticality);
    }

    [Theory]
    [InlineData(false, RequestErrorKind.Forbidden, "The actor may not inspect or manage this inventory.")]
    [InlineData(true, RequestErrorKind.NotFound, "The tenant was not found.")]
    public async Task ShouldRefuseDeclarationWithoutAppendGivenUnauthorizedCallerAndEnabledGovernance(
        bool foreignTenantCaller, RequestErrorKind expectedError, string expectedMessage)
    {
        // Arrange
        await using var fixture = new Fixture("client_personnel", governedDeclarationsEnabled: true);
        await fixture.SeedPersonAsync();
        var request = new DeclareApplication(Uuid.CreateVersion4(), fixture.Tenant, "Governed application", "Business purpose",
            Classification: "internal", SystemOwnerPersonId: fixture.PersonId,
            AccessOwnerPersonId: fixture.PersonId, IsRestricted: true,
            ApplicationKind: "service", Criticality: "critical");
        Assert.Empty(await fixture.ApplicationEventsAsync(fixture.Tenant));
        Assert.Empty(await fixture.ApplicationEventsAsync(fixture.ForeignTenant));
        var authorized = await fixture.Bus.SendAsync(request, fixture.Actor, TestContext.Current.CancellationToken);
        Assert.True(authorized.IsSuccess, authorized.Error?.Message);
        var targetBefore = await fixture.ApplicationEventsAsync(fixture.Tenant);
        var foreignBefore = await fixture.ApplicationEventsAsync(fixture.ForeignTenant);
        var declared = Assert.IsType<ApplicationDeclared>(Assert.Single(targetBefore));
        Assert.Equal(authorized.Value!.ApplicationId, declared.ApplicationId);
        Assert.Equal(fixture.Tenant, declared.TenantId);
        Assert.Equal(RbacIds.Member(fixture.Tenant, fixture.User), declared.ActorMemberId);
        Assert.Equal(ActorReference.ForMember(declared.ActorMemberId, declared.ActorDisplay), declared.StoredActor);
        Assert.Equal(fixture.PersonId, declared.SystemOwnerPersonId);
        Assert.Equal(fixture.PersonId, declared.AccessOwnerPersonId);
        Assert.Equal("service", declared.ApplicationKind);
        Assert.Equal("critical", declared.Criticality);
        Assert.True(declared.IsRestricted);
        Assert.Empty(foreignBefore);
        if (foreignTenantCaller)
        {
            Assert.NotNull(await fixture.Memberships.GetAsync(fixture.ForeignTenant.ToString(), fixture.ForeignUser));
            Assert.Null(await fixture.Memberships.GetAsync(fixture.Tenant.ToString(), fixture.ForeignUser));
        }
        else
        {
            fixture.Permissions.Allowed = false;
        }

        // Act
        var refused = await fixture.Bus.SendAsync(request with { Name = "Refused application" },
            foreignTenantCaller ? fixture.ForeignActor : fixture.Actor, TestContext.Current.CancellationToken);
        var targetAfter = await fixture.ApplicationEventsAsync(fixture.Tenant);
        var foreignAfter = await fixture.ApplicationEventsAsync(fixture.ForeignTenant);

        // Assert
        Assert.False(refused.IsSuccess);
        Assert.Throws<InvalidOperationException>(() => refused.Value);
        Assert.Equal(expectedError, refused.Error!.Kind);
        Assert.Equal(expectedMessage, refused.Error.Message);
        Assert.Equal(targetBefore.Count, targetAfter.Count);
        Assert.Equal(foreignBefore.Count, foreignAfter.Count);
        Assert.Equal(declared.ApplicationId, Assert.IsType<ApplicationDeclared>(Assert.Single(targetAfter)).ApplicationId);
        Assert.Empty(foreignAfter);
    }

    [Fact]
    public async Task ShouldConflictGivenSameApplicationIdAndDifferentMemberAndKeepTenantsSeparate()
    {
        // Arrange
        await using var fixture = new Fixture("client_personnel");
        fixture.Memberships.AllowUserInForeignTenant = true;
        var request = new DeclareApplication(Uuid.CreateVersion4(), fixture.Tenant, "Application", "Purpose");
        var first = await fixture.Bus.DispatchAsync(request, fixture.Context(false), TestContext.Current.CancellationToken);
        Assert.True(first.IsSuccess, first.Error?.Message);
        var original = Assert.Single(await fixture.ApplicationEventsAsync(fixture.Tenant));

        // Act
        var otherMember = await fixture.Bus.SendAsync(request, fixture.AdministratorActor, TestContext.Current.CancellationToken);
        var otherTenant = await fixture.Bus.SendAsync(request with { TenantId = fixture.ForeignTenant }, fixture.Actor, TestContext.Current.CancellationToken);
        var originalTenantEvents = await fixture.ApplicationEventsAsync(fixture.Tenant);
        var foreignTenantEvents = await fixture.ApplicationEventsAsync(fixture.ForeignTenant);

        // Assert
        Assert.False(otherMember.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, otherMember.Error!.Kind);
        Assert.True(otherTenant.IsSuccess, otherTenant.Error?.Message);
        Assert.Equal(first.Value!.ApplicationId, otherTenant.Value!.ApplicationId);
        Assert.Equal(original, Assert.Single(originalTenantEvents));
        var foreign = Assert.IsType<ApplicationDeclared>(Assert.Single(foreignTenantEvents));
        Assert.Equal(fixture.ForeignTenant, foreign.TenantId);
        Assert.Equal(otherTenant.Value.ApplicationId, foreign.ApplicationId);
        Assert.Equal(RbacIds.Member(fixture.ForeignTenant, fixture.User), foreign.ActorMemberId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldHideRestrictedDeclarationWithoutAppendGivenMatchingOrChangedRetry(bool changedContent)
    {
        // Arrange
        await using var fixture = new Fixture("client_personnel", governedDeclarationsEnabled: true);
        await fixture.SeedPersonAsync();
        var targetId = Uuid.CreateVersion4();
        var original = new DeclareApplication(targetId, fixture.Tenant, "Restricted application", "Private purpose",
            Classification: "confidential", SystemOwnerPersonId: fixture.PersonId,
            AccessOwnerPersonId: fixture.PersonId, IsRestricted: true,
            ApplicationKind: "service", Criticality: "critical");
        var created = await fixture.Bus.DispatchAsync(original, fixture.Context(false), TestContext.Current.CancellationToken);
        Assert.True(created.IsSuccess, created.Error?.Message);
        fixture.Permissions.RestrictedReadAllowed = false;
        Assert.Null(await fixture.Applications.GetAsync(fixture.Tenant, targetId, TestContext.Current.CancellationToken));
        var before = await fixture.ApplicationEventsAsync(fixture.Tenant);
        var retry = changedContent ? original with { Name = "Different private application" } : original;

        // Act
        var refused = await fixture.Bus.DispatchAsync(retry, fixture.Context(false), TestContext.Current.CancellationToken);
        var after = await fixture.ApplicationEventsAsync(fixture.Tenant);
        fixture.Permissions.RestrictedReadAllowed = true;
        var allowed = await fixture.Bus.DispatchAsync(original, fixture.Context(false), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(refused.IsSuccess);
        Assert.Throws<InvalidOperationException>(() => refused.Value);
        Assert.Equal(RequestErrorKind.NotFound, refused.Error!.Kind);
        Assert.Equal("The application was not found.", refused.Error.Message);
        Assert.Equal(before, after);
        Assert.True(allowed.IsSuccess, allowed.Error?.Message);
        Assert.Equal(targetId, allowed.Value!.ApplicationId);
        Assert.Equal(before, await fixture.ApplicationEventsAsync(fixture.Tenant));
        Assert.Empty(await fixture.ApplicationEventsAsync(fixture.ForeignTenant));
    }

    [Fact]
    public async Task ShouldDenyRestrictedDeclarationGivenTargetAppearsAfterEarlierVisibilityRead()
    {
        // Arrange
        await using var fixture = new Fixture("client_personnel", governedDeclarationsEnabled: true);
        await fixture.SeedPersonAsync();
        fixture.Permissions.RestrictedReadAllowed = false;
        var targetId = Uuid.CreateVersion4();
        var request = new DeclareApplication(targetId, fixture.Tenant, "Application", "Purpose",
            Classification: "internal", SystemOwnerPersonId: fixture.PersonId,
            AccessOwnerPersonId: fixture.PersonId, IsRestricted: true,
            ApplicationKind: "service", Criticality: "critical");
        Assert.Null(await fixture.Applications.GetAsync(fixture.Tenant, targetId));
        Assert.False(await fixture.Visibility.CanReadApplicationAsync(fixture.Tenant, fixture.User, targetId));
        List<DomainEvent>? atExecution = null;
        fixture.ExecutionGate.BeforeApplicationExecution = async () =>
        {
            await fixture.SeedApplicationAsync(targetId, request);
            atExecution = await fixture.ApplicationEventsAsync(fixture.Tenant);
        };

        // Act
        var refused = await fixture.Bus.DispatchAsync(request, fixture.Context(false), TestContext.Current.CancellationToken);
        var current = await fixture.Reader.HydrateAsync(new DeclaredApplication(fixture.Tenant, targetId), TestContext.Current.CancellationToken);
        var after = await fixture.ApplicationEventsAsync(fixture.Tenant);

        // Assert
        Assert.NotNull(atExecution);
        Assert.True(current.IsCreated);
        Assert.True(current.IsRestricted);
        Assert.False(refused.IsSuccess);
        Assert.Throws<InvalidOperationException>(() => refused.Value);
        Assert.Equal(RequestErrorKind.NotFound, refused.Error!.Kind);
        Assert.Equal("The application was not found.", refused.Error.Message);
        Assert.Equal(atExecution, after);
        Assert.Single(after);
        Assert.Null(await fixture.Applications.GetAsync(fixture.Tenant, targetId));
    }

    [Theory]
    [InlineData("client_personnel", false, false)]
    [InlineData("client_personnel", true, false)]
    [InlineData("guest", false, false)]
    [InlineData("guest", true, false)]
    [InlineData("client_personnel", false, true)]
    [InlineData("client_personnel", true, true)]
    [InlineData("guest", false, true)]
    [InlineData("guest", true, true)]
    public async Task ShouldRefuseInventoryManagementWithoutChangingRecordsGivenCanonicalAttestHistoryAndRelinkedMembership(
        string affiliation, bool closed, bool mcp)
    {
        // Arrange
        await using var fixture = new Fixture(affiliation);
        await fixture.SeedRecordsAsync();
        await fixture.SeedHistoryAsync("attest", fixture.Tenant, closed);
        var context = fixture.Context(mcp);

        // Act
        var declare = await fixture.Bus.DispatchAsync(new DeclareApplication(Uuid.CreateVersion4(), fixture.Tenant, "Attempted", "Purpose"), context, TestContext.Current.CancellationToken);
        var revise = await fixture.Bus.DispatchAsync(new ReviseApplication(Uuid.CreateVersion4(), fixture.Tenant, fixture.ApplicationId,
            1, "Attempted", "Purpose", null), context, TestContext.Current.CancellationToken);
        var record = await fixture.Bus.DispatchAsync(new RecordTechnologyComponent(Uuid.CreateVersion4(), fixture.Tenant, "repository",
            "Attempted", fixture.PersonId), context, TestContext.Current.CancellationToken);
        var component = await fixture.Bus.DispatchAsync(new ReviseTechnologyComponent(Uuid.CreateVersion4(), fixture.Tenant,
            fixture.ComponentId, 1, "Attempted", fixture.PersonId, "active"), context, TestContext.Current.CancellationToken);
        var stage = await fixture.Bus.DispatchAsync(new StageApplicationImport(fixture.Tenant, Uuid.CreateVersion4(),
            "manual", "applications", "partial", [new("row", "Attempted", "Purpose", null)]), context, TestContext.Current.CancellationToken);
        var application = await fixture.Reader.HydrateAsync(new DeclaredApplication(fixture.Tenant, fixture.ApplicationId), TestContext.Current.CancellationToken);
        var technology = await fixture.Reader.HydrateAsync(new TechnologyComponent(fixture.Tenant, fixture.ComponentId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, declare.Error?.Kind);
        Assert.Equal(RequestErrorKind.Forbidden, revise.Error?.Kind);
        Assert.Equal(RequestErrorKind.Forbidden, record.Error?.Kind);
        Assert.Equal(RequestErrorKind.Forbidden, component.Error?.Kind);
        Assert.Equal(RequestErrorKind.Forbidden, stage.Error?.Kind);
        Assert.Equal(1, application.Revision);
        Assert.Equal(1, technology.Revision);
        Assert.Equal("Original component", technology.Content!.Name);
    }

    [Theory]
    [InlineData("none", "client_personnel")]
    [InlineData("advisory", "client_personnel")]
    [InlineData("other_client", "client_personnel")]
    [InlineData("none", "guest")]
    public async Task ShouldPersistInventoryManagementGivenOrdinaryGrantsAndNoOwningAttestHistory(string history, string affiliation)
    {
        // Arrange
        await using var fixture = new Fixture(affiliation);
        await fixture.SeedRecordsAsync();
        if (history != "none")
            await fixture.SeedHistoryAsync(history == "advisory" ? "advisory" : "attest",
                history == "other_client" ? Uuid.CreateVersion4() : fixture.Tenant, true);

        // Act
        var application = await fixture.Bus.SendAsync(new ReviseApplication(Uuid.CreateVersion4(), fixture.Tenant, fixture.ApplicationId,
            1, "Allowed revision", "Purpose", null), fixture.Actor, TestContext.Current.CancellationToken);
        var component = await fixture.Bus.SendAsync(new ReviseTechnologyComponent(Uuid.CreateVersion4(), fixture.Tenant,
            fixture.ComponentId, 1, "Allowed revision", fixture.PersonId, "active"), fixture.Actor, TestContext.Current.CancellationToken);
        var retained = await fixture.Reader.HydrateAsync(new TechnologyComponent(fixture.Tenant, fixture.ComponentId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(application.IsSuccess, application.Error?.Message);
        Assert.True(component.IsSuccess, component.Error?.Message);
        Assert.Equal(2, retained.Revision);
        Assert.Equal("Allowed revision", retained.Content!.Name);
    }

    [Fact]
    public async Task ShouldPreserveAuthorizedInventoryReadsGivenClosedAttestHistory()
    {
        // Arrange
        await using var fixture = new Fixture("guest");
        await fixture.SeedRecordsAsync();
        await fixture.SeedHistoryAsync("attest", fixture.Tenant, true);
        await fixture.ProjectRecordsAsync();
        var context = fixture.Context(true);

        // Act
        var application = await fixture.Bus.DispatchAsync(new GetApplication(fixture.Tenant, fixture.ApplicationId), context, TestContext.Current.CancellationToken);
        var component = await fixture.Bus.DispatchAsync(new GetTechnologyComponent(fixture.Tenant, fixture.ComponentId), context, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(application.IsSuccess, application.Error?.Message);
        Assert.True(component.IsSuccess, component.Error?.Message);
        Assert.Equal("Original application", application.Value!.Name);
        Assert.Equal("Original component", component.Value!.Content.Name);
    }

    [Fact]
    public async Task ShouldDenyInventoryWriteGivenNoHistoryAndMissingOrdinaryGrant()
    {
        // Arrange
        await using var fixture = new Fixture("client_personnel");
        fixture.Permissions.Allowed = false;

        // Act
        var application = await fixture.Bus.SendAsync(new DeclareApplication(Uuid.CreateVersion4(), fixture.Tenant, "Attempted", "Purpose"), fixture.Actor, TestContext.Current.CancellationToken);
        var component = await fixture.Bus.SendAsync(new RecordTechnologyComponent(Uuid.CreateVersion4(), fixture.Tenant,
            "repository", "Attempted", Uuid.CreateVersion4()), fixture.Actor, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, application.Error?.Kind);
        Assert.Equal(RequestErrorKind.Forbidden, component.Error?.Kind);
    }

    sealed class Fixture : IAsyncDisposable
    {
        readonly ServiceProvider _provider;
        readonly AsyncServiceScope _scope;
        readonly Uuid _administrator = Uuid.CreateVersion4();
        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid User { get; } = Uuid.CreateVersion4();
        public Uuid ForeignTenant { get; } = Uuid.CreateVersion4();
        public Uuid ForeignUser { get; } = Uuid.CreateVersion4();
        public Uuid PersonId { get; } = Uuid.CreateVersion4();
        public Uuid ApplicationId { get; private set; }
        public Uuid ComponentId { get; private set; }
        public IRequestBus Bus { get; }
        public IAggregateReader Reader { get; }
        public IAggregateExecutor Executor { get; }
        public IAggregateWriter Writer => _scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        public IApplicationDirectoryReader Applications => _scope.ServiceProvider.GetRequiredService<IApplicationDirectoryReader>();
        public RestrictedApplicationVisibility Visibility => _scope.ServiceProvider.GetRequiredService<RestrictedApplicationVisibility>();
        public ExecutionGate ExecutionGate => _scope.ServiceProvider.GetRequiredService<ExecutionGate>();
        public Permissions Permissions { get; } = new();
        public MembershipDirectory Memberships { get; }
        public ClaimsPrincipal Actor => PersonalActor(User);
        public ClaimsPrincipal AdministratorActor => PersonalActor(_administrator);
        public ClaimsPrincipal ForeignActor => PersonalActor(ForeignUser);

        public Fixture(string affiliation, bool governedDeclarationsEnabled = false)
        {
            var services = new ServiceCollection();
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance",
                ["Compliance:Applications:GovernedDeclarationsEnabled"] = governedDeclarationsEnabled.ToString()
            }).Build();
            services.AddCompliance(configuration, developerAuthentication: true);
            var events = new InMemoryEventStore();
            services.AddSingleton<IEventStore>(events);
            services.AddSingleton<IDomainEventReader>(events);
            services.AddSingleton<IKvClient>(new InMemoryKvClient());
            services.AddSingleton<IPermissionAuthorizer>(Permissions);
            services.AddSingleton<ITenantActivity>(new ActiveTenant());
            Memberships = new MembershipDirectory(Tenant, User, _administrator, affiliation, ForeignTenant, ForeignUser);
            services.AddSingleton<ITenantMembershipDirectoryReader>(Memberships);
            services.AddScoped(provider => new ExecutionGate(new AggregateExecutor(
                provider.GetRequiredService<IAggregateReader>(), provider.GetRequiredService<IAggregateWriter>())));
            services.AddScoped<IAggregateExecutor>(provider => provider.GetRequiredService<ExecutionGate>());
            _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            _scope = _provider.CreateAsyncScope();
            Bus = _scope.ServiceProvider.GetRequiredService<IRequestBus>();
            Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
            Executor = _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        }

        public RequestDispatchContext Context(bool mcp) => new(Actor, mcp
            ? new McpInvocation("synthetic-inventory-command")
            : new HttpInvocation("POST", "/synthetic", "/synthetic", "synthetic-inventory-command"));

        public async Task SeedApplicationAsync(Uuid applicationId, DeclareApplication request)
        {
            var application = new DeclaredApplication(Tenant, applicationId);
            Assert.True(application.Declare(request.Name, request.Purpose, request.OwnerReference,
                RbacIds.Member(Tenant, User), "Original manager", DateTimeOffset.UtcNow,
                request.Classification, request.SystemOwnerPersonId, request.AccessOwnerPersonId,
                request.IsRestricted, request.ApplicationKind, request.Criticality).IsSuccess);
            await Writer.SaveAsync(application, new RequestDispatchContext(Actor), CancellationToken.None);
        }

        public async Task RestrictApplicationAsync(Uuid applicationId, DeclareApplication request)
        {
            var application = await Reader.HydrateAsync(new DeclaredApplication(Tenant, applicationId), TestContext.Current.CancellationToken);
            Assert.Null(application.Revise(application.Revision, request.Name, request.Purpose,
                request.OwnerReference, RbacIds.Member(Tenant, User), "Original manager", DateTimeOffset.UtcNow,
                request.Classification, request.SystemOwnerPersonId, request.AccessOwnerPersonId, true));
            await Writer.SaveAsync(application, new RequestDispatchContext(Actor), CancellationToken.None);
        }

        public async Task SeedRecordsAsync()
        {
            await SeedPersonAsync();
            var admin = PersonalActor(_administrator);
            var application = await Bus.SendAsync(new DeclareApplication(Uuid.CreateVersion4(), Tenant, "Original application", "Purpose"), admin, TestContext.Current.CancellationToken);
            Assert.True(application.IsSuccess, application.Error?.Message);
            ApplicationId = application.Value!.ApplicationId;
            var component = await Bus.SendAsync(new RecordTechnologyComponent(Uuid.CreateVersion4(), Tenant, "repository", "Original component", PersonId), admin, TestContext.Current.CancellationToken);
            Assert.True(component.IsSuccess, component.Error?.Message);
            ComponentId = component.Value!.ComponentId;
        }

        public async Task SeedPersonAsync()
        {
            var admin = PersonalActor(_administrator);
            var rules = new PersonRules(Tenant, PersonId);
            var person = rules.Record("Synthetic owner", null,
                ActorReference.ForMember(RbacIds.Member(Tenant, _administrator), "Client administrator"), DateTimeOffset.UtcNow);
            await PersonSeeds.AppendAsync(_scope.ServiceProvider, rules);
            Assert.True(person.IsSuccess);
        }

        public async Task<List<DomainEvent>> ApplicationEventsAsync(Uuid tenant)
        {
            var events = new List<DomainEvent>();
            await foreach (var record in _scope.ServiceProvider.GetRequiredService<IDomainEventReader>().ReadAsync(
                EventStreamPattern.ForPattern(tenant.ToString(), "applications"), ProjectionCheckpoint.Start.Cursor,
                CancellationToken.None))
                events.Add(record.Event);
            return events;
        }

        public async Task SeedHistoryAsync(string practice, Uuid tenant, bool closed)
        {
            await AttestAssignmentHistoryFixture.SeedAsync(_provider, tenant, User, closed, practice);
            var retained = await Reader.HydrateAsync(new PracticeIndependenceCommitment(tenant,
                PracticeSubjectKind.CanonicalUser, User), TestContext.Current.CancellationToken);
            var history = await PracticeCommitmentHistory.ReadAsync(_scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), retained);
            Assert.Equal(User, Assert.Single(history.Assignments()).UserId);
        }

        public async Task ProjectRecordsAsync()
        {
            var events = _scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
            var application = _scope.ServiceProvider.GetRequiredService<IApplicationDirectoryProjection>();
            await ProjectAsync(application, application.ApplyAsync,
                new CheckpointIdentity("ApplicationDirectoryV2", EventStreamPattern.ForPattern(Tenant.ToString())));
            var technology = _scope.ServiceProvider.GetRequiredService<ITechnologyInventoryProjection>();
            await ProjectAsync(technology, technology.ApplyAsync,
                new CheckpointIdentity(FitzTechnologyInventoryDirectory.ProjectorName, TechnologyInventoryStreams.TenantPattern(Tenant)));

            async Task ProjectAsync(IProjectionStore store, Func<DomainEvent, CancellationToken, ValueTask> apply, CheckpointIdentity identity)
            {
                await using var batch = await store.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start));
                var cursor = ProjectionCheckpoint.Start.Cursor;
                await foreach (var record in events.ReadAsync(identity.Pattern, cursor, CancellationToken.None))
                {
                    await apply(record.Event, CancellationToken.None);
                    cursor = record.NextCursor;
                }
                await batch.CommitAsync(new ProjectionCheckpoint(cursor));
            }
        }

        static ClaimsPrincipal PersonalActor(Uuid user) => new(new ClaimsIdentity([
            new Claim("iss", "bdgrz"), new Claim("sub", user.ToString())], "BdgrzSession"));

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }

    sealed class Permissions : IPermissionAuthorizer
    {
        public bool Allowed { get; set; } = true;
        public bool RestrictedReadAllowed { get; set; } = true;
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, string permission,
            CancellationToken ct = default) => ValueTask.FromResult(Allowed &&
                (permission != RbacPermissions.ApplicationRestrictedRead || RestrictedReadAllowed));
    }

    sealed class ExecutionGate(IAggregateExecutor inner) : IAggregateExecutor
    {
        public Func<ValueTask>? BeforeApplicationExecution { get; set; }

        public async ValueTask<Result> ExecuteAsync<TAggregate>(TAggregate aggregate,
            Func<TAggregate, AggregateOutcome> operation, IExecutionContext context,
            CancellationToken ct = default) where TAggregate : Aggregate
        {
            await BeforeExecutionAsync(aggregate);
            return await inner.ExecuteAsync(aggregate, operation, context, ct);
        }

        public async ValueTask<Result<TOut>> ExecuteAsync<TAggregate, TOut>(TAggregate aggregate,
            Func<TAggregate, AggregateOutcome<TOut>> operation, IExecutionContext context,
            CancellationToken ct = default) where TAggregate : Aggregate
        {
            await BeforeExecutionAsync(aggregate);
            return await inner.ExecuteAsync(aggregate, operation, context, ct);
        }

        async ValueTask BeforeExecutionAsync(Aggregate aggregate)
        {
            if (aggregate is DeclaredApplication && BeforeApplicationExecution is { } before)
            {
                BeforeApplicationExecution = null;
                await before();
            }
        }
    }

    sealed class MembershipDirectory(Uuid tenant, Uuid user, Uuid administrator, string affiliation,
        Uuid foreignTenant, Uuid foreignUser) : ITenantMembershipDirectoryReader
    {
        public bool AllowUserInForeignTenant { get; set; }

        public ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult<TenantMembershipView?>(tenantId == foreignTenant.ToString() &&
                (userId == foreignUser || AllowUserInForeignTenant && userId == user)
                ? new TenantMembershipView(userId, foreignTenant, "client_personnel")
                : tenantId == tenant.ToString() && (userId == user || userId == administrator)
                    ? new TenantMembershipView(userId, tenant, userId == user ? affiliation : "client_personnel") : null);
        public async ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            await GetAsync(tenantId, userId, ct) is not null;
        public ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit, string? cursor,
            CancellationToken ct = default) => ValueTask.FromResult(new Page<TenantMembershipView>([], null));
    }
}
