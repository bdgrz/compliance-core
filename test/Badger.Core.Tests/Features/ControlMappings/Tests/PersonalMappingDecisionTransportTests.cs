using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.Commands;
using Badger.Features.ControlMappings.Events;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Criteria.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Readers;
using Badger.Features.Programs.Rules;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Readers;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
namespace Badger.Tests.Features.ControlMappings.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class PersonalMappingDecisionTransportTests
{
    [Theory]
    [InlineData("proposal", "direct")]
    [InlineData("proposal", "mcp")]
    [InlineData("applicability", "direct")]
    [InlineData("applicability", "mcp")]
    [InlineData("mapping", "direct")]
    [InlineData("mapping", "mcp")]
    [InlineData("proposal", "http")]
    [InlineData("applicability", "http")]
    [InlineData("mapping", "http")]
    public async Task ShouldEnforcePersonalTransportGivenValidMappingDecision(string action, string transport)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(action);
        var before = await fixture.PositionAsync(action);

        // Act
        var result = await fixture.DecideAsync(action, transport);
        var after = await fixture.PositionAsync(action);

        // Assert
        if (transport == "http")
        {
            Assert.True(result.IsSuccess, result.Error?.Message);
            Assert.Equal(before + 1, after);
            var actor = await fixture.LastActorAsync(action);
            Assert.Equal(RbacIds.Member(fixture.Tenant, action == "proposal" ? fixture.Author : fixture.Reviewer).ToString(), actor.Id);
        }
        else
        {
            Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
            Assert.Contains("personal HTTP", result.Error!.Message, StringComparison.Ordinal);
            Assert.Equal(before, after);
        }
    }

    [Theory]
    [InlineData("applicability", "A not-applicable proposer cannot review their own proposal.")]
    [InlineData("mapping", "A mapping proposer cannot review their own proposal.")]
    public async Task ShouldPreserveProposerSeparationGivenNativeHttpSelfReview(string action, string message)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(action);
        var before = await fixture.PositionAsync(action);

        // Act
        var result = await fixture.DecideAsync(action, "http", fixture.Author);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Equal(message, result.Error!.Message);
        Assert.Equal(before, await fixture.PositionAsync(action));
    }

    [Theory]
    [InlineData("proposal", "A not-applicable decision must target the criteria edition the program has selected.")]
    [InlineData("applicability", "The decision targets an edition the program no longer selects.")]
    [InlineData("mapping", "The mapping targets an edition the program no longer selects; remap it explicitly.")]
    public async Task ShouldPreserveSelectedEditionGivenNativeHttpAfterProgramChange(string action, string message)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(action);
        await fixture.ChangeEditionAsync();
        var before = await fixture.PositionAsync(action);

        // Act
        var result = await fixture.DecideAsync(action, "http");

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(message, result.Error!.Message);
        Assert.Equal(before, await fixture.PositionAsync(action));
    }

    [Fact]
    public async Task ShouldPreserveCatalogueCriterionGivenNativeHttpPointOfFocusProposal()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync("proposal");

        // Act
        var result = await fixture.DecideAsync("proposal", "http", criterion: "bdgrz:focus:cc6.1-access");

        // Assert
        Assert.Equal(RequestErrorKind.Validation, result.Error?.Kind);
        Assert.Equal("Not-applicable decisions apply to a criterion of the selected edition, not a point of focus.", result.Error!.Message);
        Assert.Equal(0UL, await fixture.PositionAsync("proposal"));
    }

    [Theory]
    [InlineData("proposal")]
    [InlineData("applicability")]
    [InlineData("mapping")]
    public async Task ShouldPreserveSourceGrantGivenNativeHttpWithoutManagement(string action)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(action);
        fixture.Permissions.Allowed = false;
        var before = await fixture.PositionAsync(action);

        // Act
        var result = await fixture.DecideAsync(action, "http");

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Equal("The actor may not manage this program.", result.Error!.Message);
        Assert.Equal(before, await fixture.PositionAsync(action));
    }

    [Theory]
    [InlineData("proposal")]
    [InlineData("applicability")]
    [InlineData("mapping")]
    public async Task ShouldPreserveOwningProgramGivenNativeHttpWithForeignProgram(string action)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(action);
        var before = await fixture.PositionAsync(action);

        // Act
        var result = await fixture.DecideAsync(action, "http", program: Uuid.CreateVersion4());

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, result.Error?.Kind);
        Assert.Equal("The program was not found.", result.Error!.Message);
        Assert.Equal(before, await fixture.PositionAsync(action));
    }

    internal static Task<Result> HttpAsync(IServiceProvider provider, Uuid user, IRequest request, RequestErrorKind? expectedFailure = null) =>
        MappingDecisionTestDispatch.HttpAsync(provider, user, request, expectedFailure);
    internal static Task<Result<T>> HttpAsync<T>(IServiceProvider provider, Uuid user, IRequest<T> request, RequestErrorKind? expectedFailure = null) =>
        MappingDecisionTestDispatch.HttpAsync(provider, user, request, expectedFailure);
    internal static RequestDispatchContext Context(Uuid user, string transport) => MappingDecisionTestDispatch.Context(user, transport);

    sealed class Permissions : IPermissionAuthorizer
    {
        public bool Allowed { get; set; } = true;
        public ValueTask<bool> IsAllowedAsync(Uuid tenantId, Uuid userId, Uuid memberId, string permission,
            CancellationToken ct = default) => ValueTask.FromResult(Allowed);
    }

    sealed class Fixture : IAsyncDisposable
    {
        readonly ServiceProvider _provider;
        static readonly Uuid Edition = Uuid.CreateVersion5(Uuid.Empty, "mapping-test-current");
        static readonly Uuid NextEdition = Uuid.CreateVersion5(Uuid.Empty, "mapping-test-next");
        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid Program { get; } = Uuid.CreateVersion4();
        public Uuid Author { get; } = Uuid.CreateVersion4();
        public Uuid Reviewer { get; } = Uuid.CreateVersion4();
        Uuid _decision;
        public Permissions Permissions { get; } = new();

        readonly ServiceProvider _sourceProvider;

        Fixture(ControlCriterionMappingHandlerTests.Fixture source)
        {
            _sourceProvider = source.Provider;
            Tenant = source.TenantId;
            Program = source.ProgramId;
            Author = source.AuthorUserId;
            Reviewer = source.ReviewerUserId;
            var services = new ServiceCollection();
            services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance",
                ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=1;Database=postgres;Username=root;Password=test"
            }).Build(), developerAuthentication: true);
            var events = source.Provider.GetRequiredService<IEventStore>();
            services.AddSingleton<IEventStore>(events);
            services.AddSingleton<IDomainEventReader>((IDomainEventReader)events);
            services.AddSingleton<IKvClient>(new InMemoryKvClient());
            services.AddSingleton(source.Provider.GetRequiredService<IImmutableContentStore>());
            services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(Permissions));
            services.AddSingleton<ITenantActivity, ActiveTenant>();
            services.AddSingleton<ITenantMembershipDirectoryReader, AlwaysMemberDirectory>();
            services.AddSingleton<IProgramResourceScopeResolver>(new KnownProgramScope(Tenant, Program));
            services.AddSingleton<ICriteriaCatalog>(ControlCriterionMappingHandlerTests.TestCatalog());
            services.AddSingleton<ICriteriaEntryAuthority>(new TestCriteriaEntryAuthority(
                ControlCriterionMappingHandlerTests.TestCatalog()));
            _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        }
        public static async Task<Fixture> CreateAsync(string action)
        {
            var source = await ControlCriterionMappingHandlerTests.Fixture.CreateAsync();
            var fixture = new Fixture(source);
            await using var scope = fixture._provider.CreateAsyncScope();
            var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
            if (action == "mapping")
            {
                var proposed = await bus.DispatchAsync(new ProposeControlCriterionMapping(Uuid.CreateVersion4(), fixture.Tenant, fixture.Program,
                    source.ControlId, source.ControlVersionId, Edition, "CC6.1", 0, "Access is reviewed", "Production scope"),
                    Context(fixture.Author, "direct"), CancellationToken.None);
                Assert.True(proposed.IsSuccess, proposed.Error?.Message);
                fixture._decision = proposed.Value.MappingId;
            }
            else if (action == "applicability")
            {
                var proposed = await bus.DispatchAsync(new ProposeCriterionNotApplicable(Uuid.CreateVersion4(), fixture.Tenant, fixture.Program,
                    Edition, "CC6.2", 0, "Not applicable"), Context(fixture.Author, "http"), CancellationToken.None);
                Assert.True(proposed.IsSuccess, proposed.Error?.Message);
                fixture._decision = proposed.Value.DecisionId;
            }
            return fixture;
        }
        public Task ChangeEditionAsync() => ProgramManagementServices.SeedAsync(_provider, new ProgramRules(Tenant, Program),
            program => { Assert.Null(program.SelectCriteriaEdition(2, NextEdition, Author, "Author", DateTimeOffset.UtcNow)); return Result.Success; });
        public async Task<ulong> PositionAsync(string action)
        {
            var facts = 0UL;
            var pattern = EventStreamPattern.ForPattern(Tenant.ToString(), action == "mapping" ? "control-criterion-mappings" : "criterion-applicability");
            await foreach (var record in _provider.GetRequiredService<IDomainEventReader>().ReadAsync(pattern, EventCursor.Start, CancellationToken.None))
                if (!record.Event.Metadata.IsAudit)
                    facts++;
            return facts;
        }
        public async Task<ActorReference> LastActorAsync(string action)
        {
            ActorReference? actor = null;
            var pattern = EventStreamPattern.ForPattern(Tenant.ToString(), action == "mapping" ? "control-criterion-mappings" : "criterion-applicability");
            await foreach (var record in _provider.GetRequiredService<IDomainEventReader>().ReadAsync(pattern, EventCursor.Start, CancellationToken.None))
                actor = record.Event switch
                {
                    CriterionNotApplicableProposed proposed => proposed.Actor,
                    CriterionApplicabilityReviewed reviewed => reviewed.Actor,
                    ControlCriterionMappingReviewed reviewed => reviewed.Actor,
                    _ => actor
                };
            return Assert.IsType<ActorReference>(actor);
        }
        public async Task<Result> DecideAsync(string action, string transport, Uuid? user = null, string criterion = "CC6.2", Uuid? program = null)
        {
            await using var scope = _provider.CreateAsyncScope();
            var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
            var context = Context(user ?? (action == "proposal" ? Author : Reviewer), transport);
            if (action == "proposal")
            {
                var result = await bus.DispatchAsync(new ProposeCriterionNotApplicable(Uuid.CreateVersion4(), Tenant, program ?? Program, Edition, criterion, 0, "Not applicable"), context, CancellationToken.None);
                return result.IsSuccess ? Result.Success : Result.Failure(result.Error);
            }
            IRequest request = action == "mapping" ? new ReviewControlCriterionMapping(Uuid.CreateVersion4(), Tenant, program ?? Program, _decision, 1, "accept", "Verified") :
                new ReviewCriterionApplicability(Uuid.CreateVersion4(), Tenant, program ?? Program, _decision, 1, "accept", "Verified");
            return await bus.DispatchAsync(request, context, CancellationToken.None);
        }
        public async ValueTask DisposeAsync()
        {
            await _provider.DisposeAsync();
            await _sourceProvider.DisposeAsync();
        }
    }

    sealed class KnownProgramScope(Uuid tenantId, Uuid programId) : IProgramResourceScopeResolver
    {
        public ValueTask<bool> IsTenantProgramAsync(Uuid tenant, Uuid program, CancellationToken ct = default) =>
            ValueTask.FromResult(tenant == tenantId && program == programId);

        public ValueTask<bool> IsTenantApplicationAsync(Uuid tenant, Uuid applicationId, CancellationToken ct = default) =>
            ValueTask.FromResult(false);

        public ValueTask<Uuid?> ResolveProgramIdAsync(Uuid tenant, IProgramResourceRequest request,
            CancellationToken ct = default) => ValueTask.FromResult<Uuid?>(tenant == tenantId ? programId : null);
    }
}
