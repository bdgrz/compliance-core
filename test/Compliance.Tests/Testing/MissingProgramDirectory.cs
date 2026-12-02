using Bdgrz.Compliance.Features.Programs.Models;
using Bdgrz.Compliance.Features.Programs.Readers;
using Cntryl.Portia;

namespace Bdgrz.Compliance.Tests.Testing;

/// <summary>A directory with no projected programs, leaving source fallback to the production resolver.</summary>
sealed class MissingProgramDirectory : IProgramDirectoryReader
{
    public ValueTask<ProgramView?> GetAsync(Uuid tenantId, Uuid programId, CancellationToken ct = default) =>
        ValueTask.FromResult<ProgramView?>(null);

    public ValueTask<Page<ProgramView>> ListAsync(Uuid tenantId, int limit, string? cursor,
        CancellationToken ct = default) => ValueTask.FromResult(new Page<ProgramView>([], null));

    public ValueTask<Page<ProgramRevisionView>?> ListRevisionsAsync(Uuid tenantId, Uuid programId, int limit,
        string? cursor, CancellationToken ct = default) => ValueTask.FromResult<Page<ProgramRevisionView>?>(null);

    public ValueTask<ProgramRevisionView?> GetRevisionAsync(Uuid tenantId, Uuid programId, long revision,
        CancellationToken ct = default) => ValueTask.FromResult<ProgramRevisionView?>(null);

    public ValueTask<ProjectionCheckpoint> LoadCheckpointAsync(Uuid tenantId, CancellationToken ct = default) =>
        ValueTask.FromResult(ProjectionCheckpoint.Start);
}
