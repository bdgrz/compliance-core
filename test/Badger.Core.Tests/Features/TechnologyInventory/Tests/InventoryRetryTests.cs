using Badger.Execution.Persistence;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Workforce.Rules;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.TechnologyInventory.Commands;
using Badger.Features.TechnologyInventory.Handlers;
using Badger.Features.TechnologyInventory.Services;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Tests;
namespace Badger.Tests.Features.TechnologyInventory.Tests;

/// <summary>
///     Component, information asset and data flow operations identified by their own command identity (ROOTTECH-02):
///     an exact retry replays the original answer however far the record moved, the same identity with different
///     intent conflicts, and a flow carries an unbounded complete asset list (ROOTTECH-05).
/// </summary>
public sealed class InventoryRetryTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 23, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ShouldShowCurrentEncryptionGapGivenRaisedAssetClassification()
    {
        // Arrange
        var asset = Uuid.CreateVersion4();
        var flow = new DataFlowView(Uuid.CreateVersion4(), Uuid.CreateVersion4(), 1,
            new DataFlowContent("system_instance", Uuid.CreateVersion4(), "external_party", null, "Payroll",
                [asset], "Export", false, false, null, new DateOnly(2026, 10, 23),
                Uuid.CreateVersion4(), "active", "internal"), "manual",
            ActorReference.ForMember(Uuid.CreateVersion4(), "Owner"), Now);

        // Act
        var impact = InformationAssetImpact.Evaluate(flow, asset, "restricted", "active", new Dictionary<Uuid, InformationAssetContent>(), false);

        // Assert
        Assert.Equal("restricted", impact.RecomputedClassification);
        Assert.True(impact.ClassificationChanged);
        Assert.True(impact.EncryptionViolation);
        Assert.Equal("internal", flow.Content.Classification);
    }

    [Fact]
    public async Task ShouldRefuseWithoutFactGivenExceptionReferenceIsNotApplicableWaiver()
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var request = await host.UnencryptedFlowAsync();
        var requested = await host.WaiverAsync(request.DataFlowId, 1, approve: false);
        var otherRevision = await host.WaiverAsync(request.DataFlowId, 2, approve: true);
        var otherFlow = await host.WaiverAsync(Uuid.CreateVersion4(), 1, approve: true);

        // Act
        var text = await host.RecordFlowAsync(request with { ExceptionReference = "EXC-7" });
        var unknown = await host.RecordFlowAsync(request with { ExceptionReference = Uuid.CreateVersion4().ToString() });
        var unapproved = await host.RecordFlowAsync(request with { ExceptionReference = requested.ToString() });
        var wrongRevision = await host.RecordFlowAsync(request with { ExceptionReference = otherRevision.ToString() });
        var wrongFlow = await host.RecordFlowAsync(request with { ExceptionReference = otherFlow.ToString() });
        var owner = await host.Reader.HydrateAsync(new DataFlow(host.TenantId, request.DataFlowId), TestContext.Current.CancellationToken);

        // Assert
        Assert.All(new[] { text, unknown, unapproved, wrongRevision, wrongFlow },
            result => Assert.Equal(RequestErrorKind.Validation, result.Error?.Kind));
        Assert.False(owner.IsCreated);
        Assert.Equal(0, owner.Revision);
    }

    [Fact]
    public async Task ShouldRequireWaiverForEachRevisionGivenUnencryptedRestrictedFlow()
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var request = await host.UnencryptedFlowAsync();
        var first = await host.WaiverAsync(request.DataFlowId, 1, approve: true);
        var second = await host.WaiverAsync(request.DataFlowId, 2, approve: true);
        ReviseDataFlow Revise(long expected, string lifecycle, Uuid waiver) => new(Uuid.CreateVersion4(), host.TenantId,
            request.DataFlowId, expected, request.SourceType, request.SourceId, request.DestinationType,
            request.InformationAssetIds, "Changed export", false, false, request.EffectiveFrom, host.OwnerId, lifecycle,
            null, request.DestinationParty, waiver.ToString());

        // Act
        var recorded = await host.RecordFlowAsync(request with { ExceptionReference = first.ToString() });
        var stale = await host.ReviseFlowAsync(Revise(1, "active", first));
        var afterRefusal = await host.Reader.HydrateAsync(new DataFlow(host.TenantId, request.DataFlowId), TestContext.Current.CancellationToken);
        var revised = await host.ReviseFlowAsync(Revise(1, "active", second));
        var retired = await host.ReviseFlowAsync(Revise(2, "retired", second));

        // Assert
        Assert.True(recorded.IsSuccess, recorded.Error?.Message);
        Assert.Equal(RequestErrorKind.Validation, stale.Error?.Kind);
        Assert.Equal(1, afterRefusal.Revision);
        Assert.True(revised.IsSuccess, revised.Error?.Message);
        Assert.True(retired.IsSuccess, retired.Error?.Message);
    }

    [Fact]
    public async Task ShouldReplayOriginalClassificationGivenLaterNamedDetailsChange()
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var asset = Uuid.CreateVersion4();
        Assert.True((await host.RecordAssetAsync(new RecordInformationAsset(asset, host.TenantId,
            "Customers", "internal", "RET-1", host.OwnerId))).IsSuccess);
        var request = new ClassifyInformationAsset(Uuid.CreateVersion4(), host.TenantId, asset, 1, "restricted");
        Assert.True((await host.ClassifyAsync(request)).IsSuccess);
        Assert.True((await host.ChangeDetailsAsync(new ChangeInformationAssetDetails(Uuid.CreateVersion4(),
            host.TenantId, asset, 2, "Renamed", "RET-2"))).IsSuccess);

        // Act
        var retry = await host.ClassifyAsync(request);
        var changed = await host.ClassifyAsync(request with { Classification = "public" });
        var current = await host.Reader.HydrateAsync(new InformationAsset(host.TenantId, asset), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error?.Kind);
        Assert.Equal(3, current.Revision);
        Assert.Equal("restricted", current.Content!.Classification);
        Assert.Equal("Renamed", current.Content.Name);
    }

    [Fact]
    public async Task ShouldReplayOriginalRegistrationGivenExactComponentRetryAfterLaterRevision()
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var id = Uuid.CreateVersion4();
        var create = new RecordTechnologyComponent(id, host.TenantId, "repository", "api", host.OwnerId);
        var first = await host.RecordComponentAsync(create);
        var revise = new ReviseTechnologyComponent(Uuid.CreateVersion4(), host.TenantId, id, 1, "api v2", host.OwnerId,
            "active");
        var revised = await host.ReviseComponentAsync(revise);

        // Act
        var createRetry = await host.RecordComponentAsync(create);
        var reviseRetry = await host.ReviseComponentAsync(revise);
        var changedCreate = await host.RecordComponentAsync(create with { Name = "different" });
        var changedRevise = await host.ReviseComponentAsync(revise with { Name = "different" });
        var another = await host.ReviseComponentAsync(revise with { CommandId = Uuid.CreateVersion4() });
        var owner = await host.Reader.HydrateAsync(new TechnologyComponent(host.TenantId, id), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(first.Value, createRetry.Value);
        Assert.True(revised.IsSuccess);
        Assert.True(reviseRetry.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, changedCreate.Error!.Kind);
        Assert.Equal(RequestErrorKind.Conflict, changedRevise.Error!.Kind);
        Assert.Equal(RequestErrorKind.Conflict, another.Error!.Kind);
        Assert.Equal(2, owner.Revision);
        Assert.Equal("api v2", owner.Content!.Name);
    }

    [Fact]
    public async Task ShouldReplayOriginalRegistrationGivenExactAssetRetryAfterLaterRevision()
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var id = Uuid.CreateVersion4();
        var create = new RecordInformationAsset(id, host.TenantId, "Customer PII", "restricted", "RET-1", host.OwnerId);
        var first = await host.RecordAssetAsync(create);
        var revise = new ReviseInformationAsset(Uuid.CreateVersion4(), host.TenantId, id, 1, "Customer PII",
            "confidential", "RET-1", host.OwnerId, "active");
        Assert.True((await host.ReviseAssetAsync(revise)).IsSuccess);

        // Act
        var createRetry = await host.RecordAssetAsync(create);
        var reviseRetry = await host.ReviseAssetAsync(revise);
        var changedCreate = await host.RecordAssetAsync(create with { Classification = "public" });
        var stale = await host.ReviseAssetAsync(revise with { CommandId = Uuid.CreateVersion4() });

        // Assert
        Assert.Equal(first.Value, createRetry.Value);
        Assert.True(reviseRetry.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, changedCreate.Error!.Kind);
        Assert.Equal(RequestErrorKind.Conflict, stale.Error!.Kind);
    }

    [Fact]
    public async Task ShouldCarryUnboundedDistinctAssetsAndRefuseEmptyGivenDataFlow()
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var source = Uuid.CreateVersion4();
        Assert.True((await host.RecordComponentAsync(new RecordTechnologyComponent(source, host.TenantId, "repository",
            "api", host.OwnerId))).IsSuccess);
        var assets = new List<Uuid>();
        for (var index = 0; index < 150; index++)
        {
            var asset = Uuid.CreateVersion4();
            assets.Add(asset);
            Assert.True((await host.RecordAssetAsync(new RecordInformationAsset(asset, host.TenantId, $"Asset {index}",
                "internal", "RET-1", host.OwnerId))).IsSuccess);
        }

        var flow = Uuid.CreateVersion4();
        var build = Flow(flow);
        RecordDataFlow Flow(Uuid id) => new(id, host.TenantId, "technology_component", source, "external_party", assets,
            "Nightly export", true, true, new DateOnly(2026, 1, 1), host.OwnerId, null, "Payroll Co");

        // Act
        var recorded = await host.RecordFlowAsync(build);
        var retry = await host.RecordFlowAsync(build);
        var empty = await host.RecordFlowAsync(Flow(Uuid.CreateVersion4()) with { InformationAssetIds = [] });
        var duplicate = await host.RecordFlowAsync(Flow(Uuid.CreateVersion4()) with
        {
            InformationAssetIds = [assets[0], assets[0]],
        });
        var owner = await host.Reader.HydrateAsync(new DataFlow(host.TenantId, flow), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(recorded.IsSuccess, recorded.Error?.Message);
        Assert.Equal(recorded.Value, retry.Value);
        Assert.Equal(150, owner.Content!.InformationAssetIds.Count);
        Assert.Equal(RequestErrorKind.Validation, empty.Error!.Kind);
        Assert.Equal(RequestErrorKind.Validation, duplicate.Error!.Kind);
    }

    [Fact]
    public async Task ShouldReplayOriginalAnswerGivenExactFlowRevisionRetry()
    {
        // Arrange
        await using var host = await Host.CreateAsync();
        var source = Uuid.CreateVersion4();
        Assert.True((await host.RecordComponentAsync(new RecordTechnologyComponent(source, host.TenantId, "repository",
            "api", host.OwnerId))).IsSuccess);
        var asset = Uuid.CreateVersion4();
        Assert.True((await host.RecordAssetAsync(new RecordInformationAsset(asset, host.TenantId, "Asset", "internal",
            "RET-1", host.OwnerId))).IsSuccess);
        var flow = Uuid.CreateVersion4();
        Assert.True((await host.RecordFlowAsync(new RecordDataFlow(flow, host.TenantId, "technology_component", source,
            "external_party", [asset], "Export", true, true, new DateOnly(2026, 1, 1), host.OwnerId, null,
            "Payroll Co"))).IsSuccess);
        var revise = new ReviseDataFlow(Uuid.CreateVersion4(), host.TenantId, flow, 1, "technology_component", source,
            "external_party", [asset], "Export v2", true, true, new DateOnly(2026, 2, 1), host.OwnerId, "active", null,
            "Payroll Co");
        Assert.True((await host.ReviseFlowAsync(revise)).IsSuccess);

        // Act
        var retry = await host.ReviseFlowAsync(revise);
        var changed = await host.ReviseFlowAsync(revise with { Purpose = "Other" });

        // Assert
        Assert.True(retry.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, changed.Error!.Kind);
        Assert.Equal(2, (await host.Reader.HydrateAsync(new DataFlow(host.TenantId, flow), TestContext.Current.CancellationToken)).Revision);
    }

    sealed class Host : IAsyncDisposable
    {
        readonly ServiceProvider _provider;

        Host(ServiceProvider provider) => _provider = provider;

        public Uuid TenantId { get; } = Uuid.CreateVersion4();

        public Uuid OwnerId { get; } = Uuid.CreateVersion4();

        public IAggregateReader Reader => _provider.GetRequiredService<IAggregateReader>();

        public ValueTask SaveAsync(Aggregate owner) => _provider.GetRequiredService<IAggregateWriter>()
            .SaveAsync(owner, new RequestDispatchContext(RequestActor.System));

        static readonly System.Security.Claims.ClaimsPrincipal Author =
            ProgramManagementServices.Actor(Uuid.CreateVersion4());

        public static async Task<Host> CreateAsync()
        {
            var services = new ServiceCollection();
            var events = new InMemoryEventStore();
            services.AddSingleton<IEventStore>(events);
            services.AddSingleton<IDomainEventReader>(events);
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton<IImmutableContentStore>(new FitzKvImmutableContentStore(
                new PersistenceKvClient(new InMemoryKvClient())));
            services.AddPortia();
            services.AddPersonNativeFixtures();
            var host = new Host(services.BuildServiceProvider());
            var person = new PersonRules(host.TenantId, host.OwnerId);
            var result = person.Record("Owner", null, ActorReference.ForMember(Uuid.CreateVersion4(), "Seed"), Now);
            Assert.True(result.IsSuccess, result.Error?.Message);
            await PersonSeeds.AppendAsync(host._provider, person);
            return host;
        }

        T Get<T>() where T : notnull => _provider.GetRequiredService<T>();

        TechnologyInventoryReferences References() => new(Reader, null!, null!, Get<IImmutableContentStore>());

        public ValueTask<Result> ClassifyAsync(ClassifyInformationAsset request) =>
            new InformationAssetChangesHandler(NewOperations(), References(), Get<IImmutableContentStore>(), TimeProvider.System)
                .HandleAsync(new RequestContext<ClassifyInformationAsset>(request, Author), CancellationToken.None);

        public ValueTask<Result> ChangeDetailsAsync(ChangeInformationAssetDetails request) =>
            new InformationAssetChangesHandler(NewOperations(), References(), Get<IImmutableContentStore>(), TimeProvider.System)
                .HandleAsync(new RequestContext<ChangeInformationAssetDetails>(request, Author), CancellationToken.None);

        public ValueTask<Result<TechnologyComponentRegistration>> RecordComponentAsync(RecordTechnologyComponent request) =>
            new RecordTechnologyComponentHandler(NewOperations(), Reader, References(),
                Get<IImmutableContentStore>(), TimeProvider.System).HandleAsync(
                new RequestContext<RecordTechnologyComponent>(request, Author), CancellationToken.None);

        public ValueTask<Result> ReviseComponentAsync(ReviseTechnologyComponent request) =>
            new ReviseTechnologyComponentHandler(NewOperations(), Reader, References(),
                Get<IImmutableContentStore>(), TimeProvider.System).HandleAsync(
                new RequestContext<ReviseTechnologyComponent>(request, Author), CancellationToken.None);

        public ValueTask<Result<InformationAssetRegistration>> RecordAssetAsync(RecordInformationAsset request) =>
            new RecordInformationAssetHandler(NewOperations(), Reader, References(),
                Get<IImmutableContentStore>(), TimeProvider.System).HandleAsync(
                new RequestContext<RecordInformationAsset>(request, Author), CancellationToken.None);

        public ValueTask<Result> ReviseAssetAsync(ReviseInformationAsset request) =>
            new ReviseInformationAssetHandler(NewOperations(), Reader, References(),
                Get<IImmutableContentStore>(), TimeProvider.System).HandleAsync(
                new RequestContext<ReviseInformationAsset>(request, Author), CancellationToken.None);

        public ValueTask<Result<DataFlowRegistration>> RecordFlowAsync(RecordDataFlow request) =>
            new RecordDataFlowHandler(NewOperations(), Reader, References(),
                Get<IImmutableContentStore>(), TimeProvider.System).HandleAsync(
                new RequestContext<RecordDataFlow>(request, Author), CancellationToken.None);

        public ValueTask<Result> ReviseFlowAsync(ReviseDataFlow request) =>
            new ReviseDataFlowHandler(NewOperations(), Reader, References(),
                Get<IImmutableContentStore>(), TimeProvider.System).HandleAsync(
                new RequestContext<ReviseDataFlow>(request, Author), CancellationToken.None);

        /// <summary>A valid flow carrying a restricted asset without encryption and without an exception reference.</summary>
        public async Task<RecordDataFlow> UnencryptedFlowAsync()
        {
            var source = Uuid.CreateVersion4();
            var asset = Uuid.CreateVersion4();
            Assert.True((await RecordComponentAsync(new RecordTechnologyComponent(source, TenantId, "repository", "api",
                OwnerId))).IsSuccess);
            Assert.True((await RecordAssetAsync(new RecordInformationAsset(asset, TenantId, "Payroll", "restricted",
                "RET-1", OwnerId))).IsSuccess);
            return new RecordDataFlow(Uuid.CreateVersion4(), TenantId, "technology_component", source, "external_party",
                [asset], "Export", false, false, new DateOnly(2026, 1, 1), OwnerId, null, "Payroll Co");
        }

        /// <summary>Requests, and optionally approves, an encryption waiver for one exact flow revision.</summary>
        public async Task<Uuid> WaiverAsync(Uuid dataFlowId, long revision, bool approve)
        {
            var now = DateTimeOffset.UtcNow.AddMinutes(-1);
            var waiver = new Waiver(TenantId, Uuid.CreateVersion4());
            var requested = waiver.Request(new RequestWaiver(waiver.Id, TenantId, "data_flow_encryption",
                [new WaiverScopeRecord("data_flow", dataFlowId, revision)], "The vendor cannot encrypt yet.",
                "The transfer runs on a private link.", now.AddDays(30)),
                ActorReference.ForMember(Uuid.CreateVersion4(), "Requester"), now);
            Assert.True(requested.IsSuccess, requested.Error?.Message);
            if (approve)
                Assert.True(waiver.Review(new ReviewWaiver(Uuid.CreateVersion4(), TenantId, waiver.Id, 1, true),
                    ActorReference.ForMember(Uuid.CreateVersion4(), "Reviewer"), now).IsSuccess);
            await SaveAsync(waiver);
            return waiver.Id;
        }

        NativeOperationExecutor NewOperations() => new(Reader, Get<IAggregateExecutor>(), Get<IImmutableContentStore>());

        public ValueTask DisposeAsync() => _provider.DisposeAsync();
    }
}
