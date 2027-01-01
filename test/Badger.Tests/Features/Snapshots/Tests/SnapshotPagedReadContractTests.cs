using Badger.Features.Programs.Readers;
using Badger.Tests.Testing;
using System.Security.Claims;
using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Programs.Rules;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Models;
using Badger.Features.Snapshots.Handlers;
using Badger.Features.Snapshots.Models;
using Badger.Features.Snapshots.Queries;
using Badger.Features.Snapshots.Readers;
namespace Badger.Tests.Features.Snapshots.Tests;

public sealed class SnapshotPagedReadContractTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    public async Task ShouldRejectOutOfRangeLimitGivenProgramSnapshots(int limit)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var handler = new ListProgramSnapshotsHandler(new SnapshotDirectory(),
            new AggregateReader(await Program(tenantId, programId)));

        // Act
        var result = await handler.HandleAsync(Context(new ListProgramSnapshots(tenantId,
            programId, limit)), CancellationToken.None);

        // Assert
        AssertValidation(result.Error);
    }

    [Fact]
    public async Task ShouldRejectInvalidCursorGivenProgramSnapshots()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var handler = new ListProgramSnapshotsHandler(new SnapshotDirectory { RejectCursor = true },
            new AggregateReader(await Program(tenantId, programId)));

        // Act
        var result = await handler.HandleAsync(Context(new ListProgramSnapshots(tenantId,
            programId, Cursor: "invalid")), CancellationToken.None);

        // Assert
        AssertValidation(result.Error);
    }

    static RequestContext<T> Context<T>(T request) where T : IRequestBase =>
        new(request, new ClaimsPrincipal());

    static void AssertValidation(RequestError? error) =>
        Assert.Equal(RequestErrorKind.Validation, Assert.IsType<RequestError>(error).Kind);

    static async Task<ComplianceProgram> Program(Uuid tenantId, Uuid programId)
    {
        var program = new ProgramRules(tenantId, programId);
        Assert.Null(program.Create("Readiness", new ProgramPlan(null, null, null, null, null, null),
            Uuid.CreateVersion4(), "Owner", DateTimeOffset.UtcNow));
        await using var native = new ProgramNativeFixture();
        return await ProgramSeeds.OwnerAsync(native.Content, program);
    }

    sealed class SnapshotDirectory : ISnapshotDirectoryReader
    {
        public bool RejectCursor { get; init; }

        public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId,
            CancellationToken ct = default) =>
            ValueTask.FromResult(default(ProjectionCheckpoint));

        public ValueTask<SnapshotView?> GetAsync(Uuid tenantId, Uuid snapshotId,
            CancellationToken ct = default) => ValueTask.FromResult<SnapshotView?>(null);

        public ValueTask<Page<SnapshotView>> ListProgramAsync(Uuid tenantId, Uuid programId,
            int limit, string? cursor, CancellationToken ct = default) =>
            RejectCursor
                ? ValueTask.FromException<Page<SnapshotView>>(new ProgramScopeDirectoryQueryException())
                : ValueTask.FromResult(new Page<SnapshotView>([], null));
    }

    sealed class AggregateReader(Aggregate source) : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
            CancellationToken ct = default) where TAggregate : Aggregate =>
            ValueTask.FromResult((TAggregate)source);
    }
}
