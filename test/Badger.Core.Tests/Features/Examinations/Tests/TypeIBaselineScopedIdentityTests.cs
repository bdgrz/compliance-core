using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Models;
using Badger.Features.Examinations.Readers;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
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
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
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
using Badger.Features.Examinations.Events;
using Badger.Features.Examinations.Handlers;
using Badger.Features.Examinations.Queries;
using Badger.Features.Exports.Commands;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.Examinations.Tests;

public sealed class TypeIBaselineScopedIdentityTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ShouldPreserveBothOwnerLineagesGivenReusedBaselineAndAmendmentIds(bool differentPrograms, bool amend)
    {
        // Arrange
        await using var source = await Sources.CreateAsync(differentPrograms, amend);
        var directory = new FitzExaminationEngagementDirectory(new InMemoryKvClient(), source.Content);

        // Act
        await source.ProjectAsync(directory);

        // Assert
        foreach (var owner in source.Owners)
        {
            var current = await directory.GetAsync(source.Tenant, owner.Id, TestContext.Current.CancellationToken);
            Assert.Equal(JsonSerializer.Serialize(owner.Current, ComplianceCoreJsonContext.Default.ExaminationEngagementView),
                JsonSerializer.Serialize(current, ComplianceCoreJsonContext.Default.ExaminationEngagementView));
            Assert.Equal("baseline_frozen", current!.Status);
            Assert.Equal(amend ? 2 : 1, owner.Baseline!.Revision);
        }
        Assert.Equal(source.SharedBaseline, source.Owners[0].BaselineHistory[0].TypeIBaselineId);
        Assert.Equal(source.SharedBaseline, source.Owners[1].BaselineHistory[0].TypeIBaselineId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldResolveOnlyUniqueProgramOwnerGivenExistingScopedBaselineQuery(bool differentPrograms)
    {
        // Arrange
        await using var source = await Sources.CreateAsync(differentPrograms, true);
        var directory = new FitzExaminationEngagementDirectory(new InMemoryKvClient(), source.Content);
        await source.ProjectAsync(directory);
        var handler = new GetTypeIBaselineHandler(directory, source.Events, source.Examinations, source.Content);

        // Act
        foreach (var owner in source.Owners)
        {
            var baseline = owner.Baseline!;
            var result = await handler.HandleAsync(new Cntryl.Portia.RequestContext<GetTypeIBaseline>(
                new GetTypeIBaseline(source.Tenant, baseline.ProgramId, source.SharedAmendment),
                new RequestDispatchContext(RequestActor.System)), CancellationToken.None);

            // Assert
            if (differentPrograms)
            {
                Assert.True(result.IsSuccess, result.Error?.Message);
                Assert.Equal(owner.Id, result.Value.ExaminationEngagementId);
                AssertSameBaseline(baseline, result.Value);
            }
            else
            {
                Assert.False(result.IsSuccess);
                Assert.Equal(RequestErrorKind.Conflict, result.Error!.Kind);
                Assert.False(result.Error.IsTransient);
            }
            var original = await directory.GetBaselineAsync(source.Tenant, owner.Id, source.SharedBaseline, TestContext.Current.CancellationToken);
            var amended = await directory.GetBaselineAsync(source.Tenant, owner.Id, source.SharedAmendment, TestContext.Current.CancellationToken);
            AssertSameBaseline(owner.BaselineHistory[0], original!);
            AssertSameBaseline(baseline, amended!);
            Assert.Equal(source.SharedBaseline, amended!.AmendsBaselineId);
            Assert.Equal(owner.BaselineHistory[0].CanonicalManifest, original!.CanonicalManifest);
            Assert.Equal(owner.BaselineHistory[0].ContentSha256, original.ContentSha256);
            Assert.Equal(owner.BaselineHistory[0].SourceContentManifest, original.SourceContentManifest);
        }
        Assert.Null(await directory.GetBaselineAsync(source.Tenant, Uuid.CreateVersion4(), source.SharedBaseline, TestContext.Current.CancellationToken));
        Assert.Null(await directory.GetBaselineAsync(Uuid.CreateVersion4(), source.Owners[0].Id, source.SharedBaseline, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldRefuseUniqueLookupGivenBaselineSourcePendingBeforeOrDuringRead(bool appendDuringLookup)
    {
        // Arrange
        await using var source = await Sources.CreateAsync(true, false);
        var directory = new FitzExaminationEngagementDirectory(new InMemoryKvClient(), source.Content);
        await source.ProjectAsync(directory);
        var extra = new ExaminationEngagementRules(source.Tenant, source.Program, Uuid.CreateVersion4());
        var boundary = Uuid.CreateVersion4();
        var actor = Uuid.CreateVersion4();
        var at = DateTimeOffset.UtcNow;
        Assert.Null(extra.Create(new ExaminationEngagementContent("type_i", "Another audit", new DateOnly(2026, 9, 30), null,
            ["security"], boundary, []), actor, "Examiner", at));
        var preview = TypeIBaselinePreviewTestFactory.Create(source.Tenant, source.Program, extra.Id,
            [new TypeIBaselineSourceReference("approved_boundary", boundary, Uuid.CreateVersion4(), 1, new string('b', 64))]);
        Assert.Null(extra.FreezeBaseline(1, source.SharedBaseline, preview, "Confirmed", actor, "Examiner", at.AddMinutes(1)));
        async Task AppendAsync()
        {
            await source.SaveAsync(extra);
        }
        if (!appendDuringLookup)
            await AppendAsync();
        IExaminationEngagementDirectoryReader selected = appendDuringLookup
            ? new ChangingDirectory(directory, AppendAsync) : directory;
        var handler = new GetTypeIBaselineHandler(selected, source.Events, source.Examinations, source.Content);

        // Act
        var result = await handler.HandleAsync(new Cntryl.Portia.RequestContext<GetTypeIBaseline>(
            new GetTypeIBaseline(source.Tenant, source.Program, source.SharedBaseline),
            new RequestDispatchContext(RequestActor.System)), CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error!.Kind);
        Assert.True(result.Error.IsTransient);
    }

    [Fact]
    public async Task ShouldIgnoreOtherTenantExaminationActivityGivenUniqueScopedBaselineQuery()
    {
        // Arrange
        await using var source = await Sources.CreateAsync(true, false);
        var directory = new FitzExaminationEngagementDirectory(new InMemoryKvClient(), source.Content);
        await source.ProjectAsync(directory);
        var foreign = new ExaminationEngagementRules(Uuid.CreateVersion4(), source.Program, Uuid.CreateVersion4());
        Assert.Null(foreign.Create(new ExaminationEngagementContent("type_i", "Other tenant audit", new DateOnly(2026, 9, 30),
            null, ["security"], Uuid.CreateVersion4(), []), Uuid.CreateVersion4(), "Examiner", DateTimeOffset.UtcNow));
        await source.SaveAsync(foreign);
        var handler = new GetTypeIBaselineHandler(directory, source.Events, source.Examinations, source.Content);

        // Act
        var result = await handler.HandleAsync(new Cntryl.Portia.RequestContext<GetTypeIBaseline>(
            new GetTypeIBaseline(source.Tenant, source.Program, source.SharedBaseline),
            new RequestDispatchContext(RequestActor.System)), CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(source.Owners[0].Id, result.Value.ExaminationEngagementId);
    }

    [Fact]
    public async Task ShouldRequireReplayGivenOldUnscopedGenerationCheckpoint()
    {
        // Arrange
        var client = new InMemoryKvClient();
        var tenant = Uuid.CreateVersion4();
        var legacy = new LegacyDirectory(client);
        var oldIdentity = new CheckpointIdentity("ExaminationEngagementDirectoryV2", EventStreamPattern.ForPattern(tenant.ToString()));
        var oldCheckpoint = new ProjectionCheckpoint(new EventCursor("old-flat-baseline-rows"));
        await using (var batch = await legacy.BeginAsync(new ProjectionBatchContext(oldIdentity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
            await batch.CommitAsync(oldCheckpoint, TestContext.Current.CancellationToken);
        var current = new FitzExaminationEngagementDirectory(client, new Badger.Features.Content.Persistence.FitzKvImmutableContentStore(new InMemoryKvClient()));

        // Act
        var actual = await current.LoadCheckpointAsync(tenant, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ProjectionCheckpoint.Start, actual);
        Assert.Equal(oldCheckpoint, await legacy.LoadCheckpointAsync(oldIdentity, TestContext.Current.CancellationToken));
    }

    static void AssertSameBaseline(TypeIBaselineView expected, TypeIBaselineView actual) =>
        Assert.Equal(JsonSerializer.Serialize(expected, ComplianceCoreJsonContext.Default.TypeIBaselineView),
            JsonSerializer.Serialize(actual, ComplianceCoreJsonContext.Default.TypeIBaselineView));

    sealed class ChangingDirectory(IExaminationEngagementDirectoryReader inner, Func<Task> append)
        : IExaminationEngagementDirectoryReader
    {
        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId, CancellationToken ct = default) => inner.LoadCheckpointAsync(tenantId, ct);
        public ValueTask<ExaminationEngagementView?> GetAsync(Uuid tenantId, Uuid examinationEngagementId, CancellationToken ct = default) =>
            inner.GetAsync(tenantId, examinationEngagementId, ct);
        public ValueTask<TypeIBaselineView?> GetBaselineAsync(Uuid tenantId, Uuid examinationEngagementId, Uuid typeIBaselineId, CancellationToken ct = default) =>
            inner.GetBaselineAsync(tenantId, examinationEngagementId, typeIBaselineId, ct);
        public async ValueTask<IReadOnlyList<TypeIBaselineView>> FindBaselinesAsync(Uuid tenantId, Uuid programId, Uuid typeIBaselineId,
            CancellationToken ct = default)
        {
            var found = await inner.FindBaselinesAsync(tenantId, programId, typeIBaselineId, ct);
            await append();
            return found;
        }
    }

    sealed class LegacyDirectory(Cntryl.Fitz.IKvClient client)
        : FitzKvProjectionStore(client, "kv://bdgrz/examination-engagement-directory/projection-v2", "ExaminationEngagementDirectoryV2")
    { }

    [Fact]
    public async Task ShouldRejectConflictingReplayGivenOnlyFrozenSourceProofDescriptorChanged()
    {
        // Arrange
        await using var source = await Sources.CreateAsync(false, false, 1);
        var directory = new FitzExaminationEngagementDirectory(new InMemoryKvClient(), source.Content);
        await source.ProjectAsync(directory);
        var owner = source.Owners[0];
        var changed = owner.Baseline! with
        {
            SourceContentManifest = new ImmutableContentRef(Uuid.CreateVersion4(), new string('d', 64), 100,
                "application/json", "snapshot-source-publication-manifest.v1"),
        };
        var identity = new CheckpointIdentity(FitzExaminationEngagementDirectory.ProjectorName,
            EventStreamPattern.ForPattern(source.Tenant.ToString(), "examinations"));
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(identity,
            await directory.LoadCheckpointAsync(source.Tenant, TestContext.Current.CancellationToken)), TestContext.Current.CancellationToken);

        // Act
        var error = await Record.ExceptionAsync(async () =>
            await directory.ApplyAsync(await ExaminationScenario.ReplaceStateAsync(source.Content,
                (await source.FactsAsync(owner)).Single(fact => fact is TypeIBaselineFrozen),
                new ExaminationEngagementState(owner.Current!, changed)), TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
    }

    sealed class Sources : IAsyncDisposable
    {
        public Uuid Tenant { get; } = Uuid.CreateVersion4();
        public Uuid Program { get; } = Uuid.CreateVersion4();
        public Uuid SharedBaseline { get; } = Uuid.CreateVersion4();
        public Uuid SharedAmendment { get; } = Uuid.CreateVersion4();
        readonly ExaminationScenario _scenario = new();
        public InMemoryEventStore Events => _scenario.Events;
        public Badger.Features.Content.Contracts.IImmutableContentStore Content => _scenario.Content;
        public ExaminationEngagementReader Examinations => _scenario.Examinations;
        public List<ExaminationEngagementRules> Owners { get; } = [];
        public Task SaveAsync(ExaminationEngagementRules rules) => _scenario.SaveAsync(rules);
        public Task<IReadOnlyList<DomainEvent>> FactsAsync(ExaminationEngagementRules rules) => _scenario.FactsAsync(rules);
        public ValueTask DisposeAsync() => _scenario.DisposeAsync();

        public static async Task<Sources> CreateAsync(bool differentPrograms, bool amend, int ownerCount = 2)
        {
            var source = new Sources();
            var at = new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);
            for (var index = 0; index < ownerCount; index++)
            {
                var program = differentPrograms && index == 1 ? Uuid.CreateVersion4() : source.Program;
                var owner = new ExaminationEngagementRules(source.Tenant, program, Uuid.CreateVersion4());
                var boundary = Uuid.CreateVersion4();
                var actor = Uuid.CreateVersion4();
                Assert.Null(owner.Create(new ExaminationEngagementContent("type_i", "Audit LLP", new DateOnly(2026, 9, 30),
                    null, ["security"], boundary, []), actor, "Examiner", at));
                var preview = TypeIBaselinePreviewTestFactory.Create(source.Tenant, program, owner.Id,
                    [new TypeIBaselineSourceReference("approved_boundary", boundary, Uuid.CreateVersion4(), 1, new string('b', 64))]);
                Assert.Null(owner.FreezeBaseline(1, source.SharedBaseline, preview, "Confirmed exact source", actor,
                    "Examiner", at.AddMinutes(1)));
                if (amend)
                {
                    var changed = TypeIBaselinePreviewTestFactory.Create(source.Tenant, program, owner.Id,
                        [new TypeIBaselineSourceReference("approved_boundary", boundary, Uuid.CreateVersion4(), 2, new string('c', 64))]);
                    Assert.Null(owner.AmendBaseline(2, source.SharedAmendment, changed, [boundary], [], "Corrected source scope",
                        Uuid.CreateVersion4(), "Approver", at.AddMinutes(2)));
                }
                source.Owners.Add(owner);
                await source.SaveAsync(owner);
            }
            return source;
        }

        public async Task ProjectAsync(FitzExaminationEngagementDirectory directory)
        {
            var pattern = EventStreamPattern.ForPattern(Tenant.ToString(), "examinations");
            var identity = new CheckpointIdentity(FitzExaminationEngagementDirectory.ProjectorName, pattern);
            var before = await directory.LoadCheckpointAsync(Tenant);
            await using var batch = await directory.BeginAsync(new ProjectionBatchContext(identity, before));
            var cursor = EventCursor.Start;
            await foreach (var record in Events.ReadAsync(pattern, cursor, CancellationToken.None))
            {
                await directory.ApplyAsync(record.Event);
                cursor = record.NextCursor;
            }
            await batch.CommitAsync(new ProjectionCheckpoint(cursor));
        }
    }
}
