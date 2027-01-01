using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Changes.Services;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Changes.Commands;
using Badger.Features.Changes.Models;
using Badger.Features.Changes.Queries;
using Badger.Features.Changes.Readers;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Features.Changes.Handlers;

public sealed class GetSignificantChangeHandler(SignificantChangeReader changes,
    RestrictedComplianceRecordVisibility visibility)
    : IRequestHandler<GetSignificantChange, SignificantChangeView>
{
    public async ValueTask<Result<SignificantChangeView>> HandleAsync(
        IRequestContext<GetSignificantChange> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty ||
            request.ChangeId == Uuid.Empty)
            return Result<SignificantChangeView>.Failure(new RequestError(RequestErrorKind.Validation,
                "Tenant, program, and significant-change identities are required."));

        try
        {
            var change = (await changes.ReadAsync(request.TenantId, request.ProgramId, request.ChangeId, ct).ConfigureAwait(false)).View;
            return change is { Current: { } current } view && view.TenantId == request.TenantId &&
                   view.ProgramId == request.ProgramId && view.SignificantChangeId == request.ChangeId &&
                   await visibility.CanReadAsync(request.TenantId, context.Actor,
                       current.Content.HandlingClass,
                       view.Assessments.Select(static assessment => assessment.AssessedByMemberId).ToArray(), ct)
                       .ConfigureAwait(false)
                ? Result<SignificantChangeView>.Success(view)
                : Result<SignificantChangeView>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The significant change was not found."));
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<SignificantChangeView>.Failure(SignificantChangeOperations.ContentFailure(exception));
        }
    }
}
