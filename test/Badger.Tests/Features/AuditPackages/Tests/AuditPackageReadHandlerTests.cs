using Badger.Execution.Persistence;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.History;
using Badger.Features.AuditPackages.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPackages.Services;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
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
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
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
using Badger.Features.AuditPackages.Aggregates;
using Badger.Features.AuditPackages.Events;
using Badger.Features.AuditPackages.Handlers;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Queries;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.AuditPackages.Tests;

public sealed class AuditPackageReadHandlerTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldReadNativePackageGivenExactTenantProgramAndPackage()
    {
        // Arrange
        await using var fixture = new Fixture();
        var package = await fixture.SeedAsync("Exact package", Now);

        // Act
        var result = await fixture.GetAsync(package.Id);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(fixture.Tenant, result.Value!.TenantId);
        Assert.Equal(fixture.Program, result.Value.ProgramId);
        Assert.Equal(package.Id, result.Value.AuditPackageId);
        Assert.Equal("Exact package", result.Value.Name);
        Assert.Equal("draft", result.Value.Status);
    }

    [Theory]
    [InlineData("tenant")]
    [InlineData("program")]
    [InlineData("package")]
    public async Task ShouldHidePackageGivenAnotherTenantProgramOrPackage(string changed)
    {
        // Arrange
        await using var fixture = new Fixture();
        var package = await fixture.SeedAsync("Private package", Now);
        var fault = new FaultedContent(fixture.Content, unavailable: false);
        var handler = new GetAuditPackageHandler(new AuditPackageReader(fixture.Reader, fault, fixture.Events));
        var request = new GetAuditPackage(changed == "tenant" ? Uuid.CreateVersion4() : fixture.Tenant,
            changed == "program" ? Uuid.CreateVersion4() : fixture.Program,
            changed == "package" ? Uuid.CreateVersion4() : package.Id);

        // Act
        var result = await handler.HandleAsync(Context(request), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, result.Error?.Kind);
        Assert.Equal(0, fault.Reads);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldReturnTypedContentFailureGivenUnreadableNativePackage(bool unavailable)
    {
        // Arrange
        await using var fixture = new Fixture();
        var package = await fixture.SeedAsync("Exact package", Now);
        var handler = new GetAuditPackageHandler(new AuditPackageReader(fixture.Reader,
            new FaultedContent(fixture.Content, unavailable), fixture.Events));

        // Act
        var result = await handler.HandleAsync(Context(new GetAuditPackage(fixture.Tenant, fixture.Program,
            package.Id)), CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(unavailable, result.Error!.IsTransient);
    }

    [Fact]
    public async Task ShouldReturnCurrentLifecycleGivenDirectoryContainsOnlyCreationIdentity()
    {
        // Arrange
        await using var fixture = new Fixture();
        var package = await fixture.SeedAsync("Current package", Now);
        await fixture.ProjectAsync();
        Assert.Null(package.RequestBuild(package.Revision, "build-1", fixture.Member,
            "Package author", Now.AddMinutes(1)));
        await PackageSeeds.AppendAsync(fixture.Reader, fixture.Writer, fixture.Events, fixture.Content, package.Current!, TestContext.Current.CancellationToken);
        await fixture.ProjectAsync();
        var identity = Assert.Single((await fixture.Directory.ListProgramAsync(fixture.Tenant, fixture.Program,
            50, null, TestContext.Current.CancellationToken)).Items);

        // Act
        var result = await fixture.ListAsync();

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(string.Empty, identity.Name);
        Assert.Equal("created_identity", identity.Status);
        Assert.Equal(Now, identity.UpdatedAt);
        var summary = Assert.Single(result.Value!.Items);
        Assert.Equal("Current package", summary.Name);
        Assert.Equal("building", summary.Status);
        Assert.Equal(Now.AddMinutes(1), summary.UpdatedAt);
    }

    [Fact]
    public async Task ShouldPageByStableCreationGivenDifferentCurrentUpdateTimesAndForeignScopes()
    {
        // Arrange
        await using var fixture = new Fixture();
        var first = await fixture.SeedAsync("First", Now);
        var second = await fixture.SeedAsync("Second", Now.AddMinutes(1));
        var third = await fixture.SeedAsync("Third", Now.AddMinutes(2));
        await fixture.SeedAsync("Other program", Now, program: Uuid.CreateVersion4());
        var otherTenant = Uuid.CreateVersion4();
        await fixture.SeedAsync("Other tenant", Now, tenant: otherTenant);
        Assert.Null(first.RequestBuild(first.Revision, "later-build", fixture.Member,
            "Package author", Now.AddDays(1)));
        await PackageSeeds.AppendAsync(fixture.Reader, fixture.Writer, fixture.Events, fixture.Content, first.Current!, TestContext.Current.CancellationToken);
        await fixture.ProjectAsync();
        await fixture.ProjectAsync(otherTenant);

        // Act
        var page1 = await fixture.ListAsync(limit: 2);
        var page2 = await fixture.ListAsync(limit: 2, cursor: page1.Value!.NextCursor);

        // Assert
        Assert.True(page1.IsSuccess, page1.Error?.Message);
        Assert.True(page2.IsSuccess, page2.Error?.Message);
        Assert.Equal(new[] { first.Id, second.Id }, page1.Value!.Items.Select(value => value.AuditPackageId));
        Assert.Equal("building", page1.Value.Items[0].Status);
        Assert.NotNull(page1.Value.NextCursor);
        Assert.Equal(third.Id, Assert.Single(page2.Value!.Items).AuditPackageId);
        Assert.Null(page2.Value.NextCursor);
        Assert.All(page1.Value.Items.Concat(page2.Value.Items), value =>
        {
            Assert.Equal(fixture.Tenant, value.TenantId);
            Assert.Equal(fixture.Program, value.ProgramId);
        });
    }

    [Fact]
    public async Task ShouldRejectCursorGivenAnotherProgramQuery()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.SeedAsync("First", Now);
        await fixture.SeedAsync("Second", Now.AddMinutes(1));
        var otherProgram = Uuid.CreateVersion4();
        await fixture.SeedAsync("Other program", Now, program: otherProgram);
        await fixture.ProjectAsync();
        var first = await fixture.ListAsync(limit: 1);
        Assert.NotNull(first.Value!.NextCursor);

        // Act
        var result = await fixture.ListAsync(limit: 1, cursor: first.Value.NextCursor, program: otherProgram);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldRejectCursorGivenAnotherTenantQuery()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.SeedAsync("First", Now);
        await fixture.SeedAsync("Second", Now.AddMinutes(1));
        var otherTenant = Uuid.CreateVersion4();
        await fixture.SeedAsync("Other tenant", Now, tenant: otherTenant);
        await fixture.ProjectAsync();
        await fixture.ProjectAsync(otherTenant);
        var first = await fixture.ListAsync(limit: 1);
        Assert.NotNull(first.Value!.NextCursor);

        // Act
        var result = await fixture.ListAsync(limit: 1, cursor: first.Value.NextCursor, tenant: otherTenant);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, result.Error?.Kind);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(201, null)]
    [InlineData(50, "not-a-cursor")]
    public async Task ShouldReturnValidationGivenInvalidPagination(int limit, string? cursor)
    {
        // Arrange
        await using var fixture = new Fixture();

        // Act
        var result = await fixture.ListAsync(limit, cursor);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, result.Error?.Kind);
    }

    [Fact]
    public async Task ShouldReturnTransientConflictGivenCreationNotYetProjected()
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.SeedAsync("Not yet projected", Now);

        // Act
        var result = await fixture.ListAsync();

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.True(result.Error!.IsTransient);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldReturnNoPartialPageGivenOnePackageContentCannotBeVerified(bool unavailable)
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.SeedAsync("Readable first", Now);
        var second = await fixture.SeedAsync("Unreadable second", Now.AddMinutes(1));
        await fixture.ProjectAsync();
        var owner = await fixture.Reader.HydrateAsync(new AuditPackageManifest(fixture.Tenant, second.Id), TestContext.Current.CancellationToken);
        var failedContent = Assert.IsType<AuditPackageCreated>(Assert.Single((await AuditPackageManifestHistory.ReadAsync(
            fixture.Events, owner, TestContext.Current.CancellationToken)).Facts)).Change.ContentId;
        var packages = new AuditPackageReader(fixture.Reader, new FaultedContent(fixture.Content, unavailable,
            failedContent), fixture.Events);
        var handler = new ListAuditPackagesHandler(fixture.Directory,
            new AuditPackageDirectoryReadConsistency(fixture.Directory, fixture.Events), packages);

        // Act
        var result = await handler.HandleAsync(Context(new ListAuditPackages(fixture.Tenant, fixture.Program)),
            CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Equal(unavailable, result.Error!.IsTransient);
        Assert.False(result.IsSuccess);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRetryWholePageGivenNewSourceArrivesDuringPageRead(bool projectNewSource)
    {
        // Arrange
        await using var fixture = new Fixture();
        await fixture.SeedAsync("First", Now);
        await fixture.ProjectAsync();
        var hooked = new HookedDirectory(fixture.Directory, async () =>
        {
            await fixture.SeedAsync("Arrived during read", Now.AddMinutes(1));
            if (projectNewSource)
                await fixture.ProjectAsync();
        });
        var handler = new ListAuditPackagesHandler(hooked,
            new AuditPackageDirectoryReadConsistency(hooked, fixture.Events),
            new AuditPackageReader(fixture.Reader, fixture.Content, fixture.Events));

        // Act
        var result = await handler.HandleAsync(Context(new ListAuditPackages(fixture.Tenant, fixture.Program)),
            CancellationToken.None);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.True(result.Error!.IsTransient);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task ShouldKeepCreationIdentityGivenExactProjectionReplayAndRejectChangedProgram()
    {
        // Arrange
        await using var fixture = new Fixture();
        var package = await fixture.SeedAsync("Exact package", Now);
        await fixture.ProjectAsync();
        var owner = await fixture.Reader.HydrateAsync(new AuditPackageManifest(fixture.Tenant, package.Id), TestContext.Current.CancellationToken);
        var created = Assert.IsType<AuditPackageCreated>(Assert.Single((await AuditPackageManifestHistory.ReadAsync(
            fixture.Events, owner, TestContext.Current.CancellationToken)).Facts));
        var checkpoint = await fixture.Directory.LoadCheckpointAsync(fixture.Tenant, TestContext.Current.CancellationToken);
        string rejection;

        // Act
        await using (var batch = await fixture.Directory.BeginAsync(new ProjectionBatchContext(
                         new CheckpointIdentity(FitzAuditPackageDirectory.ProjectorName,
                             EventStreamPattern.ForPattern(fixture.Tenant.ToString(), AuditPackageManifest.Area)), checkpoint), TestContext.Current.CancellationToken))
        {
            await fixture.Directory.ApplyAsync(created, TestContext.Current.CancellationToken);
            var changed = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                fixture.Directory.ApplyAsync(created with { ProgramId = Uuid.CreateVersion4() },
                    TestContext.Current.CancellationToken).AsTask());
            rejection = changed.Message;
            await batch.CommitAsync(checkpoint, TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.Contains("cannot change", rejection, StringComparison.Ordinal);
        var row = Assert.Single((await fixture.Directory.ListProgramAsync(fixture.Tenant, fixture.Program,
            50, null, TestContext.Current.CancellationToken)).Items);
        Assert.Equal(package.Id, row.AuditPackageId);
    }

    static Cntryl.Portia.RequestContext<T> Context<T>(T request) where T : IRequestBase =>
        new(request, new RequestDispatchContext(RequestActor.System));

    sealed class Fixture : IAsyncDisposable
    {
        readonly ServiceProvider _provider;
        readonly AsyncServiceScope _scope;
        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid Program { get; } = Uuid.CreateVersion4();
        public Uuid Member { get; } = Uuid.CreateVersion4();
        public InMemoryEventStore Events { get; } = new();
        public IImmutableContentStore Content { get; } = new FitzKvImmutableContentStore(
            new PersistenceKvClient(new InMemoryKvClient()));
        public FitzAuditPackageDirectory Directory { get; } = new(new InMemoryKvClient());
        public IAggregateReader Reader { get; }
        public IAggregateWriter Writer { get; }

        public Fixture()
        {
            var services = new ServiceCollection();
            services.AddSingleton<IEventStore>(Events);
            services.AddPortia();
            _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            _scope = _provider.CreateAsyncScope();
            Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
            Writer = _scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        }

        public async Task<AuditPackageRules> SeedAsync(string name, DateTimeOffset createdAt,
            Uuid? tenant = null, Uuid? program = null)
        {
            var package = new AuditPackageRules(tenant ?? Tenant, program ?? Program, Uuid.CreateVersion4());
            var content = new AuditPackageContent(Uuid.CreateVersion4(), "type_i", "type_i_baseline",
                Uuid.CreateVersion4(), new string('a', 64), name,
                [new AuditPackageSelectionEntry("system_description", "source", "system_description",
                    Uuid.CreateVersion4(), 1, "snapshot", new string('b', 64), 100, "management",
                    Uuid.CreateVersion4())]);
            Assert.Null(package.Create(content, Member, "Package author", createdAt));
            await PackageSeeds.WriteAsync(Reader, Writer, Events, Content, package.Current!);
            return package;
        }

        public Task<Result<AuditPackageView>> GetAsync(Uuid packageId) => new GetAuditPackageHandler(
            new AuditPackageReader(Reader, Content, Events)).HandleAsync(Context(new GetAuditPackage(Tenant, Program,
                packageId)), CancellationToken.None).AsTask();

        public Task<Result<Page<AuditPackageSummaryView>>> ListAsync(int? limit = null, string? cursor = null,
            Uuid? tenant = null, Uuid? program = null) => new ListAuditPackagesHandler(Directory,
            new AuditPackageDirectoryReadConsistency(Directory, Events), new AuditPackageReader(Reader, Content, Events))
            .HandleAsync(Context(new ListAuditPackages(tenant ?? Tenant, program ?? Program, limit, cursor)),
                CancellationToken.None).AsTask();

        public async Task ProjectAsync(Uuid? tenantId = null)
        {
            var tenant = tenantId ?? Tenant;
            var checkpoint = await Directory.LoadCheckpointAsync(tenant);
            var pattern = EventStreamPattern.ForPattern(tenant.ToString(), AuditPackageManifest.Area);
            await using var batch = await Directory.BeginAsync(new ProjectionBatchContext(
                new CheckpointIdentity(FitzAuditPackageDirectory.ProjectorName, pattern), checkpoint));
            var cursor = checkpoint.Cursor;
            await foreach (var record in Events.ReadAsync(pattern, cursor, CancellationToken.None))
            {
                if (record.Event is AuditPackageCreated created)
                    await Directory.ApplyAsync(created);
                cursor = record.NextCursor;
            }
            await batch.CommitAsync(new ProjectionCheckpoint(cursor));
        }

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _provider.DisposeAsync();
        }
    }

    sealed class FaultedContent(IImmutableContentStore inner, bool unavailable, Uuid? failedContent = null)
        : IImmutableContentStore
    {
        public int Reads { get; private set; }
        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid id, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) =>
            inner.WriteVerifiedAsync(realm, id, schema, mediaType, bytes, ct);

        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference,
            CancellationToken ct = default)
        {
            Reads++;
            return failedContent is { } id && reference.ContentId != id
                ? inner.ReadVerifiedAsync(realm, reference, ct) : throw (unavailable
                    ? new ImmutableContentUnavailableException("The package content is temporarily absent.")
                    : new ImmutableContentIntegrityException("The package content digest differs."));
        }
    }

    sealed class HookedDirectory(IAuditPackageDirectoryReader inner, Func<Task> afterPage)
        : IAuditPackageDirectoryReader
    {
        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId, CancellationToken ct = default) =>
            inner.LoadCheckpointAsync(tenantId, ct);
        public async ValueTask<Page<AuditPackageSummaryView>> ListProgramAsync(Uuid tenantId, Uuid programId,
            int limit, string? cursor, CancellationToken ct = default)
        {
            var page = await inner.ListProgramAsync(tenantId, programId, limit, cursor, ct);
            await afterPage();
            return page;
        }
    }
}
