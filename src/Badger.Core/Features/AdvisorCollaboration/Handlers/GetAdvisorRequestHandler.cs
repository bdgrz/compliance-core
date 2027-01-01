using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.AdvisorCollaboration.Queries;
using Badger.Features.AdvisorCollaboration.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AdvisorCollaboration.Handlers;

/// <summary>Reads one handoff from its owning stream and verifies the requested program scope.</summary>
public sealed class GetAdvisorRequestHandler(AdvisorHandoffReader handoffs)
    : IRequestHandler<GetAdvisorRequest, AdvisorRequestView>
{
    public ValueTask<Result<AdvisorRequestView>> HandleAsync(
        IRequestContext<GetAdvisorRequest> context, CancellationToken ct) =>
        AdvisorFailures.ClassifyAsync(() => HandleCoreAsync(context, ct), ct);

    async ValueTask<Result<AdvisorRequestView>> HandleCoreAsync(
        IRequestContext<GetAdvisorRequest> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty ||
            request.AdvisorRequestId == Uuid.Empty)
            return Result<AdvisorRequestView>.Failure(new RequestError(RequestErrorKind.Validation,
                "An advisor handoff read requires tenant, program, and handoff identities."));

        var handoff = await handoffs.ReadAsync(request.TenantId, request.ProgramId,
            request.AdvisorRequestId, ct).ConfigureAwait(false);
        if (!handoff.IsCreated || handoff.ProgramId != request.ProgramId)
            return Result<AdvisorRequestView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The advisor handoff was not found in the requested program."));

        if (handoff.Purpose is not { } purpose || handoff.CreatedBy is not { } createdBy ||
            handoff.CreatedAt is not { } createdAt || handoff.UpdatedAt is not { } updatedAt)
            return Result<AdvisorRequestView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The advisor handoff history is incomplete."));

        return Result<AdvisorRequestView>.Success(new AdvisorRequestView(request.TenantId,
            request.ProgramId, request.AdvisorRequestId, handoff.Selection, purpose,
            handoff.ExpiresOn, handoff.Status, handoff.Revision, createdBy, createdAt,
            updatedAt, handoff.ComparedToHandoffId));
    }
}
