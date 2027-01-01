using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Handlers;
namespace Badger.Features.Risks.Services;

/// <summary>
///     The reactor-owned fan-out of a reassessment source event: one <see cref="RaiseRiskReassessmentTriggers" /> per
///     assessed risk of the program, each with a command id derived from the source event and the risk so a replayed
///     reaction re-sends identical commands. Discovery requires the risk directory to have reached the authoritative
///     tail of the risk source, so a lagging projection fails transiently and the reaction retries instead of skipping a
///     risk.
/// </summary>
static class RiskReassessmentFanOut
{
    /// <summary>The effect kind that names a reassessment trigger command in its deterministic id.</summary>
    public const string EffectKind = "raise_risk_reassessment_trigger";

    /// <summary>The command a source event causes for one risk.</summary>
    public static RaiseRiskReassessmentTriggers Command(Uuid sourceEventId, Uuid tenantId, Uuid programId, Uuid riskId,
        string triggerKind, string sourceReference, DateTimeOffset raisedAt, Uuid? methodVersionId) =>
        new(EffectIdentity.CommandId(sourceEventId, EffectKind, $"{tenantId}:{programId}:{riskId}", null), tenantId,
            programId, triggerKind, sourceReference, raisedAt, methodVersionId, riskId);

    /// <summary>Sends one trigger command for every assessed risk of the program that the change affects.</summary>
    public static async ValueTask<Result> SendAsync(IRequestBus bus, IAggregateReader reader, IRiskDraftDirectoryReader risks,
        RiskDraftListReadConsistency consistency, IReactorContext context, Uuid sourceEventId, Uuid tenantId,
        Uuid programId, string triggerKind, string sourceReference, DateTimeOffset raisedAt, Uuid? methodVersionId,
        CancellationToken ct)
    {
        var caughtUp = await consistency.EnsureCaughtUpAsync(tenantId, ct).ConfigureAwait(false);
        if (!caughtUp.IsSuccess)
            return Result.Failure(caughtUp.Error);
        string? cursor = null;
        do
        {
            var page = await risks.ListProgramAsync(tenantId, programId, 200, cursor, ct).ConfigureAwait(false);
            foreach (var risk in page.Items.Where(item => item.TenantId == tenantId && item.ProgramId == programId))
            {
                var evaluation = await reader.HydrateAsync(new RiskEvaluation(tenantId, risk.RiskId), ct)
                    .ConfigureAwait(false);
                if (evaluation.Header?.InherentMethodVersionId is not { } inherentMethod)
                    continue;
                if (methodVersionId is { } method && inherentMethod == method)
                    continue;
                var result = await bus.SendAsync(Command(sourceEventId, tenantId, programId, risk.RiskId, triggerKind,
                    sourceReference, raisedAt, methodVersionId), context, ct).ConfigureAwait(false);
                if (!result.IsSuccess)
                    return result;
            }

            cursor = page.NextCursor;
        } while (cursor is not null);
        return Result.Success;
    }
}
