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
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.SourceUse.Services;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Providers.Handlers;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Risks.Processes;

/// <summary>Derives the held fulfilment proofs of a review from the authoritative evidence request owners.</summary>
static class RiskActionReviewProofs
{
    /// <summary>
    ///     The held fulfilment proof of every cited evidence request in canonical key order, or the reason one is not held.
    ///     A grant that is not visible yet is transient; a request that is held but not fulfilled is permanent.
    /// </summary>
    public static async ValueTask<Result<IReadOnlyList<EvidenceUseProof>>> HeldAsync(IAggregateReader reader,
        IImmutableContentStore content, RiskActionReview review, long generation, Uuid commandId, CancellationToken ct)
    {
        var (intent, decision, tenant) = (review.Intent!, review.Decision!, review.TenantId);
        IReadOnlyList<ReviewedEvidenceRequest> cited;
        try
        {
            cited = await ImmutableSelectionManifests.ReadAsync<ReviewedEvidenceRequest>(content, tenant.ToString(),
                intent.CompletionEvidence, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Failure($"The cited evidence manifest cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException);
        }

        var proofs = new List<EvidenceUseProof>();
        foreach (var item in cited.OrderBy(item => RiskActionReviewEffects.EvidenceKey(tenant, decision.ProgramId,
                     item.EvidenceRequestId), Badger.Features.Kernel.Services.StreamKeyOrder.Instance))
        {
            var request = await reader.HydrateAsync(new EvidenceRequest(tenant, decision.ProgramId,
                item.EvidenceRequestId, commandId).ForSourceUse(candidate => RiskActionReviewEffects.UseKey(intent, generation, candidate.Stream)), ct).ConfigureAwait(false);
            if (request.Uses.Find(RiskActionReviewEffects.UseKey(intent, generation, request.Stream)) is not
                { GrantFact: { } grant, IsActive: true })
                return Failure("An evidence request is not held by this review yet.", true);
            if (request.FulfilledFact is not { } fulfilled)
                return Failure("A held evidence request is not fulfilled.", false);
            proofs.Add(new EvidenceUseProof(item.EvidenceRequestId, NativeFactReference.Of(request.Stream, fulfilled),
                NativeFactReference.Of(request.Stream, grant)));
        }

        return Result<IReadOnlyList<EvidenceUseProof>>.Success(proofs);
    }

    static Result<IReadOnlyList<EvidenceUseProof>> Failure(string message, bool transient) =>
        Result<IReadOnlyList<EvidenceUseProof>>.Failure(new RequestError(RequestErrorKind.Conflict, message, transient));
}
