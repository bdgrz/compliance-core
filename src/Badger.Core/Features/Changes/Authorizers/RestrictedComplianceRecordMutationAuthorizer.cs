using Cntryl.Portia;
using IncidentAggregate = Badger.Features.Incidents.Aggregates.ComplianceIncident;
using Badger.Features.AccessControl.Contracts;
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
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Changes.Commands;
using Badger.Features.Changes.Models;
using Badger.Features.Changes.Readers;
using Badger.Features.Incidents.Aggregates;
using Badger.Features.Incidents.Commands;
namespace Badger.Features.Changes.Authorizers;

/// <summary>Applies the T2-07 restricted handling rule to change and incident mutations.</summary>
sealed class RestrictedComplianceRecordMutationAuthorizer(
    IAggregateReader reader, SignificantChangeReader changes,
    RestrictedComplianceRecordVisibility visibility)
    : IRequestAuthorizer<IRestrictedComplianceRecordMutationRequest>
{
    public async ValueTask<Result> AuthorizeAsync(
        IRequestContext<IRestrictedComplianceRecordMutationRequest> context,
        CancellationToken ct)
    {
        var request = context.Request;
        var target = request switch
        {
            RecordSignificantChange item => (IsChange: true, Id: item.ChangeId,
                ProposedHandlingClass: item.Content?.HandlingClass),
            ReviseSignificantChange item => (IsChange: true, Id: item.ChangeId,
                ProposedHandlingClass: item.Content?.HandlingClass),
            AssessSignificantChange item => (IsChange: true, Id: item.ChangeId,
                ProposedHandlingClass: (string?)null),
            RecordComplianceIncident item => (IsChange: false, Id: item.IncidentId,
                ProposedHandlingClass: item.Content?.HandlingClass),
            ReviseComplianceIncident item => (IsChange: false, Id: item.IncidentId,
                ProposedHandlingClass: item.Content?.HandlingClass),
            AssessComplianceIncident item => (IsChange: false, Id: item.IncidentId,
                ProposedHandlingClass: (string?)null),
            RecordComplianceIncidentResolution item => (IsChange: false, Id: item.IncidentId,
                ProposedHandlingClass: (string?)null),
            _ => (IsChange: false, Id: Uuid.Empty, ProposedHandlingClass: (string?)null),
        };

        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty || target.Id == Uuid.Empty)
            return HiddenRecord();

        string? currentHandlingClass;
        Uuid[] currentAssessorIds;
        if (target.IsChange)
        {
            SignificantChangeView? current;
            try
            {
                current = (await changes.ReadAsync(request.TenantId, request.ProgramId, target.Id, ct).ConfigureAwait(false)).View;
            }
            catch (ImmutableContentIntegrityException exception)
            {
                return Result.Failure(SignificantChangeOperations.ContentFailure(exception));
            }
            if (current is not null && (current.TenantId != request.TenantId ||
                current.ProgramId != request.ProgramId || current.SignificantChangeId != target.Id))
                return HiddenRecord();
            currentHandlingClass = current?.Current?.Content.HandlingClass;
            currentAssessorIds = current?.CurrentAssessment is { } assessment
                ? [assessment.AssessedByMemberId]
                : [];
        }
        else
        {
            var aggregate = await reader.HydrateAsync(new IncidentAggregate(request.TenantId, request.ProgramId, target.Id), ct).ConfigureAwait(false);
            var current = aggregate.Header;
            if (current is not null && (current.TenantId != request.TenantId || current.ProgramId != request.ProgramId || current.IncidentId != target.Id))
                return HiddenRecord();
            currentHandlingClass = current?.HandlingClass;
            currentAssessorIds = current?.CurrentAssessorMemberId is { } assessor ? [assessor] : [];
        }

        if (currentHandlingClass != "restricted" && target.ProposedHandlingClass != "restricted")
            return Result.Success;

        return await visibility.CanEditAsync(request.TenantId, context.Actor, "restricted",
                currentAssessorIds, ct).ConfigureAwait(false)
            ? Result.Success
            : HiddenRecord();
    }

    static Result HiddenRecord() => Result.Failure(new RequestError(RequestErrorKind.NotFound,
        "The compliance record was not found."));
}
