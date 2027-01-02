using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.SourceUse.Services;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Remediation.Processes;

/// <summary>Derives the held completion proofs of a closure from the authoritative corrective action owners.</summary>
static class FindingClosureProofs
{
    /// <summary>
    ///     The held completion proof of every admitted action in canonical key order, or the reason one is not held. A
    ///     grant that is not visible yet is transient; an action that is held but not completed is permanent.
    /// </summary>
    public static async ValueTask<Result<IReadOnlyList<ClosureActionProof>>> HeldAsync(IAggregateReader reader,
        IImmutableContentStore content, FindingAggregate finding, ClosureIntent intent, ClosureDecision decision,
        Uuid tenant, Uuid commandId, CancellationToken ct)
    {
        IReadOnlyList<AdmittedChild> children;
        try
        {
            children = await ImmutableSelectionManifests.ReadAsync<AdmittedChild>(content, tenant.ToString(),
                intent.AdmittedChildren, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Failure($"The admitted action manifest cannot be verified: {exception.Message}",
                exception is ImmutableContentUnavailableException);
        }

        var proofs = new List<ClosureActionProof>();
        foreach (var child in children.OrderBy(item => FindingClosureEffects.ActionKey(tenant, decision.ProgramId,
                     finding.FindingId, item.ChildId), Badger.Features.Kernel.Services.StreamKeyOrder.Instance))
        {
            var action = await reader.HydrateAsync(new CorrectiveAction(tenant, decision.ProgramId, finding.FindingId,
                child.ChildId, commandId).ForSourceUse(candidate => FindingClosureEffects.UseKey(intent, candidate.Stream)), ct).ConfigureAwait(false);
            if (action.Uses.Find(FindingClosureEffects.UseKey(intent, action.Stream)) is not
                { GrantFact: { } grant, IsActive: true })
                return Failure("A corrective action is not held by this closure yet.", true);
            if (action.Resolution is not { } resolution)
                return Failure("A held corrective action is not completed or cancelled.", false);
            proofs.Add(new ClosureActionProof(child.ChildId, NativeFactReference.Of(action.Stream, resolution),
                NativeFactReference.Of(action.Stream, grant), action.IsCancelled ? "cancelled" : "completed"));
        }

        return Result<IReadOnlyList<ClosureActionProof>>.Success(proofs);
    }

    static Result<IReadOnlyList<ClosureActionProof>> Failure(string message, bool transient) =>
        Result<IReadOnlyList<ClosureActionProof>>.Failure(new RequestError(RequestErrorKind.Conflict, message, transient));
}
