using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Fitz;
using Cntryl.Portia.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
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
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Models;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Commands;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Projections;
using Badger.Features.Controls.Queries;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Models;
using Badger.Features.Evaluations.Queries;
using Badger.Features.Evidence.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Operations.Commands;
using Badger.Features.Policies.Aggregates;
using Badger.Features.Policies.Commands;
using Badger.Features.Policies.Models;
using Badger.Features.Programs.Models;
using Badger.Features.Remediation.Commands;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Readers;
using Badger.Features.Work.Commands;
namespace Badger.Tests.Features.AccessControl.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class AttestManagementWriteWallTests
{
    static readonly Uuid Tenant = Uuid.CreateVersion4();
    static readonly Uuid User = Uuid.CreateVersion4();
    static readonly Uuid Program = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 10, 7, 12, 0, 0, TimeSpan.Zero);
    static readonly ClaimsPrincipal Actor = ProgramManagementServices.Actor(User);

    [Theory]
    [InlineData("client_personnel", "control", false)]
    [InlineData("guest", "control", false)]
    [InlineData("client_personnel", "policy", false)]
    [InlineData("client_personnel", "evidence", false)]
    [InlineData("client_personnel", "attest", false)]
    [InlineData("client_personnel", "review", false)]
    [InlineData("client_personnel", "evaluation", false)]
    [InlineData("client_personnel", "corrective", false)]
    [InlineData("client_personnel", "control", true)]
    public async Task ShouldDenyManagementWriteGivenCanonicalActualAttestHistoryAndCurrentClientGrant(
        string affiliation, string operation, bool revoked)
    {
        // Arrange
        await using var provider = Compose(affiliation);
        await SeedProgramAsync(provider);
        await AttestAssignmentHistoryFixture.SeedAsync(provider, Tenant, User, revoked);
        await using var scope = provider.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var control = Uuid.CreateVersion4();
        var occurrence = Uuid.CreateVersion4();

        // Act
        var error = operation switch
        {
            "control" => (await bus.SendAsync(new CreateControlDraft(Tenant, Program, "AC-1",
                Content), Actor, TestContext.Current.CancellationToken)).Error,
            "policy" => (await bus.SendAsync(new CreatePolicyDraft(Policy.IdFor(Tenant, Program, "POL-1"), Tenant, Program, "POL-1",
                new PolicyContent("Policy", "Purpose", "core_security", null, 12, "Body", null, null, null)), Actor, TestContext.Current.CancellationToken)).Error,
            "evidence" => (await bus.SendAsync(new OpenEvidenceRequest(Uuid.CreateVersion4(), Tenant, Program, "Evidence", "Instructions",
                RbacIds.Member(Tenant, User), new DateOnly(2027, 1, 1)), Actor, TestContext.Current.CancellationToken)).Error,
            "attest" => (await bus.SendAsync(new AttestControlOccurrence(Uuid.CreateVersion4(), Tenant, Program, control, occurrence,
                1, "performed", Now, null, null, null, null, []), Actor, TestContext.Current.CancellationToken)).Error,
            "review" => (await bus.SendAsync(new ReviewControlOccurrence(Uuid.CreateVersion4(), Tenant, Program, control, occurrence,
                1, Uuid.CreateVersion4(), "accept", "Review rationale"), Actor, TestContext.Current.CancellationToken)).Error,
            "evaluation" => (await bus.SendAsync(new StartControlEvaluation(Uuid.CreateVersion4(), Tenant, Program, control,
                Uuid.CreateVersion4()), Actor, TestContext.Current.CancellationToken)).Error,
            "corrective" => (await bus.SendAsync(new CompleteCorrectiveAction(Uuid.CreateVersion4(), Tenant, Program,
                Uuid.CreateVersion4(), 1, Uuid.CreateVersion4(), "Completed work", []), Actor, TestContext.Current.CancellationToken)).Error,
            _ => throw new InvalidOperationException()
        };

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, error?.Kind);
        Assert.Contains(affiliation == "guest" ? "Guest members" : "Attest",
            error!.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("get")]
    [InlineData("list")]
    public async Task ShouldAllowEvaluationPlanVersionReadGivenActualAttestHistory(string operation)
    {
        // Arrange
        await using var provider = Compose("client_personnel");
        await SeedProgramAsync(provider);
        await using var scope = provider.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var control = await bus.SendAsync(new CreateControlDraft(Tenant, Program, "AC-1", Content), Actor, TestContext.Current.CancellationToken);
        Assert.True(control.IsSuccess, control.Error?.Message);
        var version = Uuid.CreateVersion4();
        await EvaluationPlanSeeds.WriteAsync(provider, new ControlEvaluationPlanVersionView(Tenant, Program,
            control.Value!.ControlId, Uuid.CreateVersion4(), version, 1, "Review access",
            [new EvaluationProcedureStep("design", "inspection",
                [new EvaluationInspectedItem("artifact", "synthetic-artifact", "1")], "Access is reviewed")],
            true, RbacIds.Member(Tenant, User), ActorReference.ForMember(RbacIds.Member(Tenant, User), "Client author"), Now));
        await AttestAssignmentHistoryFixture.SeedAsync(provider, Tenant, User, true);

        // Act
        if (operation == "get")
        {
            var result = await bus.SendAsync(new GetControlEvaluationPlanVersion(Tenant, Program,
                control.Value.ControlId, version), Actor, TestContext.Current.CancellationToken);
            // Assert
            Assert.True(result.IsSuccess, result.Error?.Message);
            Assert.Equal(version, result.Value!.PlanVersionId);
        }
        else
        {
            var result = await bus.SendAsync(new ListControlEvaluationPlanVersions(Tenant, Program,
                control.Value.ControlId), Actor, TestContext.Current.CancellationToken);
            // Assert
            Assert.True(result.IsSuccess, result.Error?.Message);
            Assert.Equal(version, Assert.Single(result.Value!.Items).PlanVersionId);
        }
    }

    [Theory]
    [InlineData("http")]
    [InlineData("mcp")]
    public async Task ShouldDenyManagementWriteGivenNativeTransportAndPermanentAttestHistory(string transport)
    {
        // Arrange
        await using var provider = Compose("client_personnel");
        await SeedProgramAsync(provider);
        await AttestAssignmentHistoryFixture.SeedAsync(provider, Tenant, User, true);
        await using var scope = provider.CreateAsyncScope();
        RequestInvocation invocation = transport == "http"
            ? new HttpInvocation("POST", "/synthetic/control-drafts", "/synthetic/control-drafts", "synthetic")
            : new McpInvocation("bdgrz.control.draft.create");

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            new CreateControlDraft(Tenant, Program, "AC-1", Content),
            new RequestDispatchContext(Actor, invocation), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Contains("Attest", result.Error!.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("client_personnel")]
    [InlineData("guest")]
    public async Task ShouldLimitSharedControlReadToClientPersonnelGivenHistoricalAttestIdentity(
        string affiliation)
    {
        // Arrange
        await using var provider = Compose(affiliation);
        await using var scope = provider.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        await SeedProgramAsync(provider);
        var controlId = ControlDraft.IdFor(Tenant, Program, "AC-1");
        if (affiliation == "client_personnel")
        {
            var control = await bus.SendAsync(new CreateControlDraft(Tenant, Program, "AC-1", Content), Actor, TestContext.Current.CancellationToken);
            Assert.True(control.IsSuccess, control.Error?.Message);
            controlId = control.Value!.ControlId;
        }
        else
        {
            await ProgramManagementServices.SeedAsync(provider, new ControlRules(Tenant, controlId), draft =>
            {
                Assert.True(draft.Create(Program, Uuid.CreateVersion4(), "AC-1", Content,
                    RbacIds.Member(Tenant, User), "Client author", Now).IsSuccess);
                return Result.Success;
            });
        }
        var projection = scope.ServiceProvider.GetRequiredService<IControlDraftDirectoryProjection>();
        var events = scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
        var cursor = EventCursor.Start;
        await using (var batch = await projection.BeginAsync(new ProjectionBatchContext(
                         new CheckpointIdentity(FitzControlDraftDirectoryV2.ProjectorName, EventStreamPattern.ForPattern(
                             Tenant.ToString(), "controls")), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(
                               Tenant.ToString(), "controls", controlId.ToString()), cursor, CancellationToken.None))
            {
                await projection.ApplyAsync(record.Event, TestContext.Current.CancellationToken);
                cursor = record.NextCursor;
            }
            await batch.CommitAsync(new ProjectionCheckpoint(cursor), TestContext.Current.CancellationToken);
        }
        await AttestAssignmentHistoryFixture.SeedAsync(provider, Tenant, User, true);

        // Act
        var read = await bus.SendAsync(new GetControlDraft(Tenant, Program, controlId), Actor, TestContext.Current.CancellationToken);

        // Assert
        if (affiliation == "guest")
            Assert.Equal(RequestErrorKind.Forbidden, read.Error?.Kind);
        else
        {
            Assert.True(read.IsSuccess, read.Error?.Message);
            Assert.Equal("Access control", read.Value!.Content.Title);
        }
    }

    [Theory]
    [InlineData(false, "attest")]
    [InlineData(true, "advisory")]
    public async Task ShouldAllowManagementWriteGivenNoActualAttestHistoryForThisClient(bool sameTenant,
        string practice)
    {
        // Arrange
        await using var provider = Compose("client_personnel");
        await AttestAssignmentHistoryFixture.SeedAsync(provider, sameTenant ? Tenant : Uuid.CreateVersion4(),
            User, true, practice);
        await using var scope = provider.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();

        // Act
        await SeedProgramAsync(provider);
        var control = await bus.SendAsync(new CreateControlDraft(Tenant, Program, "AC-1", Content), Actor, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(control.IsSuccess, control.Error?.Message);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public async Task ShouldHideHistoricalAttestFactsGivenNoCurrentOwningMembership(bool member,
        bool suspended, bool deprovisioned)
    {
        // Arrange
        await using var provider = Compose("client_personnel", member: member, suspended: suspended,
            deprovisioned: deprovisioned);
        await SeedProgramAsync(provider);
        await AttestAssignmentHistoryFixture.SeedAsync(provider, Tenant, User);
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().SendAsync(
            new CreateControlDraft(Tenant, Program, "AC-1", Content), Actor, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, result.Error?.Kind);
        Assert.DoesNotContain("Attest", result.Error!.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldStillDenyMutationGivenNoOrdinaryProgramGrantAndNoAttestHistory()
    {
        // Arrange
        await using var provider = Compose("client_personnel", permitted: false);
        await SeedProgramAsync(provider);
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().SendAsync(
            new CreateControlDraft(Tenant, Program, "AC-1", Content), Actor, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.DoesNotContain("Attest", result.Error!.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldHideClientMutationGivenMembershipResponseFromAnotherTenant()
    {
        // Arrange
        await using var provider = Compose("client_personnel", wrongTenantMembership: true);
        await SeedProgramAsync(provider);
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().SendAsync(
            new CreateControlDraft(Tenant, Program, "AC-1", Content), Actor, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, result.Error?.Kind);
    }

    static Task SeedProgramAsync(ServiceProvider provider) => ProgramManagementServices.SeedAsync(provider,
        new ProgramRules(Tenant, Program), program =>
        {
            Assert.Null(program.Create("Security", new ProgramPlan(null, null, null, null, null, null),
                RbacIds.Member(Tenant, User), "Client author", Now));
            return Result.Success;
        });

    static ControlDraftContent Content => new("Access control", "Protect systems", "Review access",
        "Owners review access", ["Access review record"]);

    static ServiceProvider Compose(string affiliation, bool member = true, bool suspended = false,
        bool deprovisioned = false, bool permitted = true, bool wrongTenantMembership = false)
    {
        var services = new ServiceCollection();
        services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance",
        }).Build(), developerAuthentication: true);
        services.AddSingleton<IEventStore>(new InMemoryEventStore());
        services.AddSingleton<IKvClient>(new InMemoryKvClient());
        services.AddSingleton<ITenantActivity>(new ActiveTenant());
        services.AddSingleton<IProgramDirectoryReader, EmptyProgramDirectoryReader>();
        services.AddSingleton<ITenantMembershipDirectoryReader>(new Memberships(affiliation, member, suspended, deprovisioned, wrongTenantMembership));
        services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(
            new RecordingPermissionAuthorizer(permitted)));
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    sealed class Memberships(string affiliation, bool member, bool suspended, bool deprovisioned,
        bool wrongTenantMembership) : ITenantMembershipDirectoryReader
    {
        public ValueTask<TenantMembershipView?> GetAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult<TenantMembershipView?>(member && tenantId == Tenant.ToString() && userId == User
                ? new TenantMembershipView(userId, wrongTenantMembership ? Uuid.CreateVersion4() : Tenant,
                    affiliation, IsSuspended: suspended,
                    IsDeprovisioned: deprovisioned) : null);
        public ValueTask<bool> IsMemberAsync(string tenantId, Uuid userId, CancellationToken ct = default) =>
            ValueTask.FromResult(member && tenantId == Tenant.ToString() && userId == User);
        public ValueTask<Page<TenantMembershipView>> ListAsync(Uuid tenantId, int limit, string? cursor,
            CancellationToken ct = default) => ValueTask.FromResult(new Page<TenantMembershipView>([], null));
    }
}
