using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Commitments.Readers;
using Badger.Features.Controls.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Controls.Rules;

public sealed class GovernedControlApplicabilityReferenceValidator(
    IApplicationInventoryActivity applications, ICommitmentReferenceReader? commitments = null)
    : IControlApplicabilityReferenceValidator
{
    public async ValueTask<Result> ValidateAsync(Uuid tenantId, ControlDraftContent? content,
        CancellationToken ct = default)
    {
        foreach (var reference in content?.Applicability ?? [])
        {
            if (reference is null || reference.Unresolved ||
                reference.GovernedRecordId is null || reference.GovernedRecordId == Uuid.Empty)
                continue;
            var recordId = reference.GovernedRecordId.Value;
            switch (reference.SubjectType)
            {
                case "application":
                    if (!await applications.IsDeclaredAsync(tenantId, recordId, ct)
                            .ConfigureAwait(false))
                        return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The governed control application reference is unavailable in this tenant."));
                    break;
                case "system_instance":
                    var state = await applications.GetInstanceStateAsync(tenantId, recordId, ct)
                        .ConfigureAwait(false);
                    if (state == SystemInstanceReferenceState.Pending)
                        return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The governed control system instance reference has not finished projecting. Retry the command.",
                            isTransient: true));
                    if (state != SystemInstanceReferenceState.Declared)
                        return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The governed control system instance reference is unavailable in this tenant. Retry after projection or correct the record ID."));
                    break;
                case "commitment":
                    if (commitments is null ||
                        !await commitments.IsRecordedAsync(tenantId, recordId, ct).ConfigureAwait(false))
                        return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The governed control commitment reference is unavailable in this tenant."));
                    break;
                default:
                    return Result.Failure(new RequestError(RequestErrorKind.Validation,
                        "A governed control applicability reference requires its owning inventory to validate the record."));
            }
        }
        return Result.Success;
    }
}
