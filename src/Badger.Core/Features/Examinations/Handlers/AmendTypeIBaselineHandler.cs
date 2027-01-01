using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Models;
using Badger.Features.Examinations.Services;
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
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Commands;
using Badger.Features.Examinations.Readers;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Examinations.Handlers;

public sealed class AmendTypeIBaselineHandler(ExaminationEngagementOperations operations,
    IExaminationEngagementDirectoryReader directory, ITypeIBaselinePreviewReader previews)
    : IRequestHandler<AmendTypeIBaseline>
{
    public ValueTask<Result> HandleAsync(IRequestContext<AmendTypeIBaseline> context, CancellationToken ct)
    {
        var request = context.Request;
        if (!ExaminationManagementActor.TryGet(context.Actor, context.Invocation, request.TenantId,
                out _, out _) || !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var requester))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "A baseline decision requires its authenticated personal actor.")));
        if (request.ExpectedRevision <= 0 || request.BaselineId == Uuid.Empty || request.ChangedRecordIds is null || request.AffectedPackageMaterialIds is null ||

            string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Length > 2000 ||
            !ValidDigest(request.ExpectedPreviewSha256))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A baseline decision requires a stable identity, current revision, rationale and complete preview digest.")));
        return operations.ExecuteAsync(context, request.TenantId, request.ProgramId, request.ExaminationId,
            request.BaselineId, nameof(AmendTypeIBaseline), request.ExpectedRevision,
            owner => owner.PrepareWrite(request.ProgramId, request.ExpectedRevision, requireFrozen: true),
            async (snapshot, operation, token) =>
            {
                var projected = await directory.GetAsync(request.TenantId, request.ExaminationId, token).ConfigureAwait(false);
                if (projected is null || projected.TenantId != request.TenantId || projected.ProgramId != request.ProgramId ||
                    projected.ExaminationEngagementId != request.ExaminationId)
                    return Result<ExaminationEngagementState>.Failure(new RequestError(RequestErrorKind.NotFound,
                        "The examination engagement was not found."));
                var source = await previews.ReadAsync(snapshot.View!, requester, token).ConfigureAwait(false);
                if (!source.IsSuccess)
                    return Result<ExaminationEngagementState>.Failure(source.Error!);
                var preview = source.Value!;
                if (!StringComparer.Ordinal.Equals(preview.ContentSha256, request.ExpectedPreviewSha256))
                    return Result<ExaminationEngagementState>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "The Type I baseline preview changed. Review the current preview before confirming."));
                if (snapshot.Rules.AmendBaseline(request.ExpectedRevision, request.BaselineId, preview, request.ChangedRecordIds,
                        request.AffectedPackageMaterialIds, request.Reason, ExaminationEngagement.Member(operation),
                        operation.Actor.Display, operation.AcceptedAt) is { } failure)
                    return ExaminationEngagementOperations.Failure(failure);
                return ExaminationEngagementOperations.FromRules(snapshot.Rules);
            }, ct);
    }

    static bool ValidDigest(string? value) => value is { Length: 64 } && value.All(
        static character => character is >= '0' and <= '9' or >= 'a' and <= 'f');
}
