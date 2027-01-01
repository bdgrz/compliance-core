using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Models;
using Badger.Features.SystemDescription.Queries;
using Badger.Features.SystemDescription.Readers;
namespace Badger.Features.SystemDescription.Handlers;

public sealed class ListSystemDescriptionVersionsHandler(SystemDescriptionReader descriptions, SystemDescriptionReadConsistency consistency)
    : IRequestHandler<ListSystemDescriptionVersions, Page<SystemDescriptionVersionView>>
{
    public async ValueTask<Result<Page<SystemDescriptionVersionView>>> HandleAsync(IRequestContext<ListSystemDescriptionVersions> context, CancellationToken ct)
    {
        var r = context.Request;
        if (r.Limit is < 1 or > 200 || !SystemDescriptionVersionCursor.TryRead(r.Cursor, r.TenantId, r.ProgramId, r.SystemDescriptionId, out var cut, out var offset))
            return Fail(RequestErrorKind.Validation, "The description version limit or scoped cursor is invalid.");
        try
        {
            var read = await descriptions.ReadAsync(r.TenantId, r.ProgramId, r.SystemDescriptionId, ct).ConfigureAwait(false);
            if (read.CurrentVersion is null)
                return Fail(RequestErrorKind.NotFound, "The system description was not found.");
            if (cut is { } expected && expected != read.Owner.NativeSequence)
                return Fail(RequestErrorKind.Conflict, "The description source changed after this version page was started. Restart the list.", true);
            if (offset > read.View.Versions.Count)
                return Fail(RequestErrorKind.Validation, "The description version cursor is outside its exact history.");
            var values = read.View.Versions.Skip(offset).Take(r.Limit ?? 50).ToArray();
            var next = offset + values.Length < read.View.Versions.Count ? SystemDescriptionVersionCursor.Wrap(r.TenantId, r.ProgramId,
                r.SystemDescriptionId, read.Owner.NativeSequence, offset + values.Length) : null;
            var confirmed = await consistency.ConfirmAsync(read, ct).ConfigureAwait(false);
            return confirmed.IsSuccess ? Result<Page<SystemDescriptionVersionView>>.Success(new([.. values], next)) : Result<Page<SystemDescriptionVersionView>>.Failure(confirmed.Error!);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<Page<SystemDescriptionVersionView>>.Failure(SystemDescriptionReadFailure.Of(failure));
        }
    }
    static Result<Page<SystemDescriptionVersionView>> Fail(RequestErrorKind kind, string message, bool transient = false) =>
        Result<Page<SystemDescriptionVersionView>>.Failure(new RequestError(kind, message, transient));
}
