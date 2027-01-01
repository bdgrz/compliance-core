using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Contracts;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AdvisorCollaboration.Rules;
using Badger.Features.AdvisorCollaboration.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AdvisorCollaboration.Aggregates;
using Badger.Features.AdvisorCollaboration.Commands;
using Badger.Features.AdvisorCollaboration.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AdvisorCollaboration.Handlers;

/// <summary>
///     Creates one attributed draft handoff for a program's compliance lead. The handoff identity is the logical
///     operation, so an exact retry replays the original result even after the handoff changed, and a different
///     creation under the same identity conflicts. The complete exact selection is verified content.
/// </summary>
public sealed class CreateAdvisorHandoffHandler(AdvisorUnitOperation operation, AdvisorHandoffReader handoffs,
    IAdvisorRecordVersionResolver recordVersions, IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<CreateAdvisorHandoff>
{
    const string CommandKind = "CreateAdvisorHandoff";

    public ValueTask<Result> HandleAsync(IRequestContext<CreateAdvisorHandoff> context, CancellationToken ct) =>
        AdvisorFailures.ClassifyAsync(() => HandleCoreAsync(context, ct), ct);

    async ValueTask<Result> HandleCoreAsync(IRequestContext<CreateAdvisorHandoff> context, CancellationToken ct)
    {
        var request = context.Request;
        if (!AdvisorHandoffCommandActor.TryGet(context, request.TenantId, out var actor))
            return AdvisorHandoffRules.Forbidden("Creating an advisor handoff requires a personal HTTP actor.");
        if (request.ProgramId == Uuid.Empty || request.HandoffId == Uuid.Empty)
            return AdvisorHandoffRules.Invalid("An advisor handoff requires program and handoff identities.");
        if (string.IsNullOrWhiteSpace(request.Purpose) || !AdvisorHandoffRules.ValidSelection(request.RecordVersions) ||
            !AdvisorHandoffRules.ValidActor(actor) || request.ComparedToHandoffId is { } compareId &&
            (compareId == Uuid.Empty || compareId == request.HandoffId))
            return AdvisorHandoffRules.Invalid(
                "A handoff requires purpose, exact selected versions, an actor, and a valid expiry.");

        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var canonical = request with { Purpose = request.Purpose.Trim() };
        var owner = new AdvisorHandoff(request.TenantId, request.ProgramId, request.HandoffId).Stream;
        var provenance = AdvisorContent.Provenance(request.HandoffId, CommandKind, owner, actor, null,
            AuthoredIntentDigest.Compute(canonical), now);
        ImmutableContentRef? manifest = null;
        ImmutableContentRef? authored = null;

        return await operation.ExecuteAsync<AdvisorHandoff>(context, request.TenantId, provenance,
            () => new AdvisorHandoff(request.TenantId, request.ProgramId, request.HandoffId, request.HandoffId),
            handoff => handoff.Acceptance,
            async (_, token) =>
            {
                if (request.ExpiresOn < today)
                    return AdvisorHandoffRules.Invalid(
                        "A handoff requires purpose, exact selected versions, an actor, and a valid expiry.");
                var exactSources = await recordVersions.RequireCurrentAsync(request.TenantId, request.ProgramId,
                    request.RecordVersions, token).ConfigureAwait(false);
                if (!exactSources.IsSuccess)
                    return exactSources;
                if (request.ComparedToHandoffId is { } comparedToId)
                {
                    var previous = await handoffs.ReadAsync(request.TenantId, request.ProgramId, comparedToId, token)
                        .ConfigureAwait(false);
                    if (!previous.IsCreated || previous.ProgramId != request.ProgramId)
                        return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                            "The comparison handoff was not found in the requested program."));
                    if (!previous.WasReadyForReview || previous.Status is not (AdvisorHandoff.Closed or AdvisorHandoff.Revoked))
                        return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                            "A repeated handoff can compare only with a shared handoff that has ended."));
                    if (request.RecordVersions.Any(selected =>
                            AdvisorHandoffSelectionComparison.Classify(selected, previous.Selection) ==
                            AdvisorHandoffSourceChange.Unchanged))
                        return AdvisorHandoffRules.Invalid(
                            "A repeated handoff may include only new or changed source versions.");
                }

                manifest = await AdvisorContent.WriteSelectionAsync(content, request.TenantId,
                    AdvisorContent.CreatedSelectionSchema, request.RecordVersions, token).ConfigureAwait(false);
                authored = await AdvisorAuthored.WriteAsync(content, request.TenantId, canonical, token).ConfigureAwait(false);
                return Result.Success;
            },
            handoff => handoff.PrepareCreate(),
            (handoff, frozen, result) => handoff.Create(provenance, manifest!, authored!, request.ExpiresOn,
                actor, now, request.ComparedToHandoffId, frozen, result), ct).ConfigureAwait(false);
    }
}
