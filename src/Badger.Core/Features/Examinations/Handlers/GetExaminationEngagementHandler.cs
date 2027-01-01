using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Examinations.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Examinations.Models;
using Badger.Features.Examinations.Queries;
using Badger.Features.Examinations.Readers;
using Badger.Features.Retention.Commands;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Features.Examinations.Handlers;

public sealed class GetExaminationEngagementHandler(ExaminationEngagementReader examinations)
    : IRequestHandler<GetExaminationEngagement, ExaminationEngagementView>
{
    public ValueTask<Result<ExaminationEngagementView>> HandleAsync(
        IRequestContext<GetExaminationEngagement> context, CancellationToken ct) =>
        ExaminationSourceFailures.ClassifyAsync(() => HandleCoreAsync(context, ct));

    async ValueTask<Result<ExaminationEngagementView>> HandleCoreAsync(
        IRequestContext<GetExaminationEngagement> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty ||
            request.ExaminationEngagementId == Uuid.Empty)
            return Result<ExaminationEngagementView>.Failure(new RequestError(
                RequestErrorKind.Validation, "Tenant, program, and examination identities are required."));

        var engagement = (await examinations.ReadAsync(request.TenantId, request.ProgramId,
            request.ExaminationEngagementId, ct).ConfigureAwait(false)).View;
        return engagement is { } view && view.TenantId == request.TenantId &&
               view.ProgramId == request.ProgramId &&
               view.ExaminationEngagementId == request.ExaminationEngagementId
            ? Result<ExaminationEngagementView>.Success(view)
            : Result<ExaminationEngagementView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The examination engagement was not found."));
    }
}
