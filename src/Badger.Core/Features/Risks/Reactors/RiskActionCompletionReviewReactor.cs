using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Services;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Processes;
using Badger.Features.Risks.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Events;
namespace Badger.Features.Risks.Reactors;
/// <summary>
///     Starts <c>RiskActionCompletionReviewProcess</c> from a committed review acceptance. The process record, with the
///     complete canonical evidence request key list of the frozen selection, exists before the source checkpoint
///     advances; the sweep resumes it if this reactor stops. A selection that cannot be read yet is transient: no record
///     is created from an unverified review.
/// </summary>
sealed partial class RiskActionCompletionReviewReactor(ProcessRootReaction process, IImmutableContentStore content, RiskActionReviewVerifier verifier)
    : IReactor,
        IReactorHandler<RiskTreatmentActionCompletionReviewAccepted>
{
    public const string WorkloadName = "RiskActionCompletionReviewV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<RiskTreatmentActionCompletionReviewAccepted> context,
        CancellationToken ct)
    {
        var accepted = context.Trigger;
        var verified = await verifier.VerifyAcceptedAsync(NativeFactReference.Of(context.Source.Stream, accepted),
            accepted.Intent, accepted.Operation.RootOperationId, accepted.Operation.LogicalId, ct).ConfigureAwait(false);
        if (verified.Error is not null)
            throw new ReactionCommandFailedException(verified.Error);
        var tenant = Uuid.Parse(context.Source.Stream.Realm, System.Globalization.CultureInfo.InvariantCulture);
        IReadOnlyList<ReviewedEvidenceRequest> cited;
        RiskActionCompletionReviewIntent intent;
        RiskActionReviewDecision decision;
        try
        {
            intent = await FindingContent.ReadAsync<RiskActionCompletionReviewIntent>(content, tenant, accepted.Intent,
                ct).ConfigureAwait(false);
            decision = await FindingContent.ReadAsync<RiskActionReviewDecision>(content, tenant, intent.AuthoredReview,
                ct).ConfigureAwait(false);
            cited = await ImmutableSelectionManifests.ReadAsync<ReviewedEvidenceRequest>(content, tenant.ToString(),
                intent.CompletionEvidence, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The frozen review cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        _ = await process.StartAsync(RiskActionReviewEffects.ProcessName, context, accepted.Intent,
            cited.Select(item => RiskActionReviewEffects.EvidenceKey(tenant, decision.ProgramId, item.EvidenceRequestId))
                .OrderBy(static key => key, Badger.Features.Kernel.Services.StreamKeyOrder.Instance),
            $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}
