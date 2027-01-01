using Badger.Features.Programs.Readers;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Snapshots.Models;
using Badger.Features.Snapshots.Queries;
using Badger.Features.Snapshots.Readers;
namespace Badger.Features.Snapshots.Handlers;

public sealed class ListProgramSnapshotsHandler(ISnapshotDirectoryReader directory,
    IAggregateReader reader) : IRequestHandler<ListProgramSnapshots, Page<SnapshotView>>
{
    public async ValueTask<Result<Page<SnapshotView>>> HandleAsync(
        IRequestContext<ListProgramSnapshots> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Result<Page<SnapshotView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The snapshot list limit must be between 1 and 200."));
        var program = await reader.HydrateAsync(new ComplianceProgram(request.TenantId,
            request.ProgramId), ct).ConfigureAwait(false);
        if (!program.IsCreated)
            return Result<Page<SnapshotView>>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The program was not found."));
        Page<SnapshotView> page;
        try
        {
            page = await directory.ListProgramAsync(
                request.TenantId, request.ProgramId, request.Limit ?? 50, request.Cursor,
                ct).ConfigureAwait(false);
        }
        catch (ProgramScopeDirectoryQueryException)
        {
            return Result<Page<SnapshotView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The snapshot cursor is invalid."));
        }
        if (page.Items.Any(item => item.TenantId != request.TenantId ||
                                   item.ProgramId != request.ProgramId || !SnapshotContentIdentity.MatchesView(item)))
            return Result<Page<SnapshotView>>.Failure(new RequestError(RequestErrorKind.Conflict,
                "A stored snapshot manifest failed integrity verification."));
        return Result<Page<SnapshotView>>.Success(page);
    }
}
