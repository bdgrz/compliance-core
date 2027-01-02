using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Policies.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Programs.Rules;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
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
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Commands;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Queries;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Programs.Models;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Readers;
using Badger.Tests;
namespace Badger.Tests.Features.Controls.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class PersonalControlDecisionTransportTests
{
    [Theory]
    [InlineData("review", "direct")]
    [InlineData("review", "mcp")]
    [InlineData("approval", "direct")]
    [InlineData("approval", "mcp")]
    [InlineData("retirement", "direct")]
    [InlineData("retirement", "mcp")]
    public async Task ShouldRefusePersonalControlDecisionGivenNonHttpInvocation(string action, string transport)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(action);
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.DecideAsync(action, transport);
        var after = await fixture.ReadAsync();

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Contains("personal HTTP", result.Error!.Message, StringComparison.Ordinal);
        Assert.Equal(before.SourcePhysicalPosition, after.SourcePhysicalPosition);
        Assert.Equal(before.Revision, after.Revision);
        Assert.Equal(before.ReadDecisions(), after.ReadDecisions());
    }

    [Theory]
    [InlineData("review")]
    [InlineData("approval")]
    [InlineData("retirement")]
    public async Task ShouldRetainAttributedControlDecisionGivenNativeHttp(string action)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(action);
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.DecideAsync(action, "http");
        var after = await fixture.ReadAsync();

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(before.SourcePhysicalPosition + 1, after.SourcePhysicalPosition);
        var decision = after.ReadDecisions()[^1];
        Assert.Equal(RbacIds.Member(fixture.Tenant, action == "review" ? fixture.Reviewer : fixture.Approver).ToString(), decision.Actor.Id);
        Assert.Equal(before.PendingTargetId, decision.VersionId);
        Assert.Equal(before.Revision, decision.Revision);
        if (action != "review")
            Assert.Equal(fixture.AcceptedReview, decision.ReliesOnDecisionId);
        if (action == "approval")
            Assert.Equal(fixture.InitialVersion, after.ApprovedVersion!.VersionId);
        if (action == "retirement")
            Assert.Equal("retired", after.ApprovedVersion!.Status);
    }

    [Theory]
    [InlineData("review", "author", "A control draft or retirement author cannot review their own proposal.")]
    [InlineData("approval", "author", "A control draft or retirement author cannot approve their own proposal.")]
    [InlineData("retirement", "author", "A control draft or retirement author cannot approve their own proposal.")]
    [InlineData("review", "owner", "The member has a conflicting responsibility and requires an active exact-scope waiver.")]
    [InlineData("approval", "owner", "The member has a conflicting responsibility and requires an active exact-scope waiver.")]
    public async Task ShouldPreserveControlSeparationGivenNativeHttpConflictingActor(string action, string role, string message)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(action);
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.DecideAsync(action, "http", actor: role == "author" ? fixture.Author : fixture.Owner);
        var after = await fixture.ReadAsync();

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Equal(message, result.Error?.Message);
        Assert.Equal(before.SourcePhysicalPosition, after.SourcePhysicalPosition);
    }

    [Theory]
    [InlineData("approval", "Approval requires the latest accepted review of this exact draft revision.")]
    [InlineData("retirement", "Retirement requires the latest accepted review of this exact retirement proposal.")]
    public async Task ShouldPreserveExactAcceptedReviewGivenNativeHttpWrongDecision(string action, string message)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(action);
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.DecideAsync(action, "http", review: Uuid.CreateVersion4());
        var after = await fixture.ReadAsync();

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(message, result.Error?.Message);
        Assert.Equal(before.SourcePhysicalPosition, after.SourcePhysicalPosition);
    }

    [Fact]
    public async Task ShouldPreserveImpactConfirmationGivenNativeHttpChangedDigest()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync("retirement");
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.DecideAsync("retirement", "http", digest: "STALE");
        var after = await fixture.ReadAsync();

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal("The impact preview changed. Reload it before deciding.", result.Error?.Message);
        Assert.Equal(before.SourcePhysicalPosition, after.SourcePhysicalPosition);
    }

    [Fact]
    public async Task ShouldPreserveCurrentDraftRevisionGivenNativeHttpStaleApproval()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync("approval");
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.DecideAsync("approval", "http", revision: 2);
        var after = await fixture.ReadAsync();

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal("The control draft changed. Current revision: 1. Reload it and retry.", result.Error?.Message);
        Assert.Equal(before.SourcePhysicalPosition, after.SourcePhysicalPosition);
    }

    [Fact]
    public async Task ShouldPreserveCurrentOwnerVerificationGivenNativeHttpSuspendedOwner()
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync("approval");
        await fixture.SuspendOwnerAsync();
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.DecideAsync("approval", "http");
        var after = await fixture.ReadAsync();

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal("Activation requires an active client-personnel member assigned control_owner, or a verified workforce person designated as owner, on this exact draft revision.", result.Error?.Message);
        Assert.Equal(before.SourcePhysicalPosition, after.SourcePhysicalPosition);
    }

    internal static async Task<Result> HttpAsync(IServiceProvider provider, Uuid user, IRequest request,
        RequestErrorKind? expectedFailure = null, RequestMetadata? metadata = null)
    {
        await using var scope = provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
            new RequestDispatchContext(ProgramManagementServices.Actor(user), Invocation("http"), metadata), CancellationToken.None);
        if (expectedFailure is { } kind)
            Assert.Equal(kind, result.Error?.Kind);
        else
            Assert.True(result.IsSuccess, result.Error?.Message);
        return result;
    }

    static RequestInvocation Invocation(string transport) => transport switch
    {
        "direct" => new DirectInvocation(),
        "mcp" => new McpInvocation("synthetic.control.decision"),
        _ => new HttpInvocation("POST", "/synthetic/control/decision", "/synthetic/control/decision", "synthetic")
    };

    sealed class Fixture : IAsyncDisposable
    {
        readonly ServiceProvider _provider;
        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid Program { get; } = Uuid.CreateVersion4();
        public Uuid Author { get; } = Uuid.CreateVersion4();
        public Uuid Reviewer { get; } = Uuid.CreateVersion4();
        public Uuid Approver { get; } = Uuid.CreateVersion4();
        public Uuid Owner { get; } = Uuid.CreateVersion4();
        public Uuid Control => ControlDraft.IdFor(Tenant, Program, "AC-PERSONAL");
        public Uuid InitialVersion => ControlVersionIds.Initial(Control);
        public Uuid AcceptedReview { get; private set; }
        string _digest = string.Empty;
        long _revision = 1;

        Fixture()
        {
            var services = new ServiceCollection();
            services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance",
                ["Compliance:Controls:ActivationEnabled"] = "true",
                ["Compliance:Controls:LifecycleEnabled"] = "true"
            }).Build(), developerAuthentication: true);
            var events = new InMemoryEventStore();
            services.AddSingleton<IEventStore>(events);
            services.AddSingleton<IDomainEventReader>(events);
            services.AddSingleton<IKvClient>(new InMemoryKvClient());
            services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(new RecordingPermissionAuthorizer(true)));
            services.AddSingleton<ITenantActivity, ActiveTenant>();
            services.AddSingleton<ITenantMembershipDirectoryReader, AlwaysMemberDirectory>();
            services.AddScoped<IProgramDirectoryReader, EmptyProgramDirectoryReader>();
            _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        }

        public static async Task<Fixture> CreateAsync(string action)
        {
            var fixture = new Fixture();
            var now = DateTimeOffset.UtcNow;
            var author = RbacIds.Member(fixture.Tenant, fixture.Author);
            await ProgramManagementServices.SeedAsync(fixture._provider, new ProgramRules(fixture.Tenant, fixture.Program), program =>
            {
                Assert.Null(program.Create("Security", new ProgramPlan(null, null, null, null, null, null), author, "Author", now));
                return Result.Success;
            });
            await ProgramManagementServices.SeedAsync(fixture._provider, new Member(fixture.Tenant, fixture.Owner), member => member.Register());
            await ProgramManagementServices.SeedAsync(fixture._provider, new ControlRules(fixture.Tenant, fixture.Control), control =>
            {
                Assert.True(control.Create(fixture.Program, Uuid.CreateVersion4(), "AC-PERSONAL", new ControlDraftContent(
                    "Access review", "Review access", "Management reviews access", "Quarterly access review.", ["Dated review record"]), author, "Author", now).IsSuccess);
                Assert.Null(control.AssignResponsibility(new ResponsibilityScope("control", fixture.Control, fixture.InitialVersion, 1),
                    Uuid.CreateVersion4(), RbacIds.Member(fixture.Tenant, fixture.Owner), ResponsibilityType.ControlOwner, author, "Author", now, now.AddMinutes(-1), null, []));
                return Result.Success;
            });
            if (action != "review")
                await fixture.ReviewHttpAsync();
            if (action == "retirement")
            {
                Assert.True((await fixture.DecideAsync("approval", "http")).IsSuccess);
                await using var scope = fixture._provider.CreateAsyncScope();
                var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
                var proposed = await bus.SendAsync(new ProposeControlRetirement(Uuid.CreateVersion4(), fixture.Tenant, fixture.Program, fixture.Control,
                    fixture.InitialVersion, new DateOnly(2027, 3, 1), "Replaced."), ProgramManagementServices.Actor(fixture.Author));
                Assert.True(proposed.IsSuccess, proposed.Error?.Message);
                fixture._revision = proposed.Value.Revision;
                await fixture.ReviewHttpAsync();
                var preview = await bus.SendAsync(new PreviewControlImpact(fixture.Tenant, fixture.Program, fixture.Control, fixture._revision), ProgramManagementServices.Actor(fixture.Approver));
                Assert.True(preview.IsSuccess, preview.Error?.Message);
                Assert.True(preview.Value.Complete);
                fixture._digest = preview.Value.Digest;
            }
            return fixture;
        }

        async Task ReviewHttpAsync()
        {
            AcceptedReview = Uuid.CreateVersion4();
            await HttpAsync(_provider, Reviewer, new ReviewControl(AcceptedReview, Tenant, Program, Control, _revision, "accept", "Independent review."),
                metadata: new RequestMetadata(AcceptedReview, AcceptedReview, null));
        }

        public async Task<Result> DecideAsync(string action, string transport, Uuid? actor = null, Uuid? review = null, string? digest = null, long? revision = null)
        {
            IRequest request = action switch
            {
                "review" => new ReviewControl(Uuid.CreateVersion4(), Tenant, Program, Control, _revision, "accept", "Independent review."),
                "approval" => new ApproveControl(Uuid.CreateVersion4(), Tenant, Program, Control, revision ?? _revision, review ?? AcceptedReview, new DateOnly(2026, 10, 1), "Ready to operate."),
                _ => new RetireControl(Uuid.CreateVersion4(), Tenant, Program, Control, _revision, review ?? AcceptedReview, digest ?? _digest, "Retire at quarter end.")
            };
            await using var scope = _provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
                new RequestDispatchContext(ProgramManagementServices.Actor(actor ?? (action == "review" ? Reviewer : Approver)), Invocation(transport)), CancellationToken.None);
        }

        public Task SuspendOwnerAsync() => ProgramManagementServices.SeedAsync(_provider, new Member(Tenant, Owner),
            member => member.Suspend(RbacIds.Member(Tenant, Author), "Author", DateTimeOffset.UtcNow, "Leave of absence."));

        public Task<ControlRules> ReadAsync() => ProgramManagementServices.HydrateAsync(_provider, new ControlRules(Tenant, Control));
        public ValueTask DisposeAsync() => _provider.DisposeAsync();
    }
}
