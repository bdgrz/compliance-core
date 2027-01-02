using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Services;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.SourceUse.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Commands;
using Badger.Features.Providers.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Providers.Processes;

/// <summary>
///     The ordered provider review process. Acquire holds the exact report revision the review pinned at admission,
///     complete is the irreversible recording of the review, and settle releases the report. A receiver that proves
///     the review can never proceed rejects it: the abort receiver then cancels it before the recording and settle
///     fences the report use, held or not. A review that cites external evidence requires no report, so its acquire
///     and settle steps are skipped.
/// </summary>
static class ProviderReviewProcess
{
    public const string Acquire = "acquire";
    public const string Complete = "complete";
    public const string Settle = "settle";

    public static ProcessDefinition Definition() => new(ProviderReviewEffects.ProcessName,
        [nameof(ProviderReviewRequested)], true,
        [
            new ProcessStageDefinition(Acquire, [nameof(AuthorizeProviderAssuranceReportProviderReviewUse)]),
            new ProcessStageDefinition(Complete, [nameof(CompleteProviderAssuranceReview)]),
            new ProcessStageDefinition(Settle, [nameof(SettleProviderAssuranceReportProviderReviewUse)]),
        ], [nameof(AbortProviderReview)], CreateReceiverAsync);

    static async ValueTask<IRequest<ReceiverOutcome>?> CreateReceiverAsync(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        var record = step.Record;
        var content = services.GetRequiredService<IImmutableContentStore>();
        var tenantId = Uuid.Parse(record.Key.Realm, System.Globalization.CultureInfo.InvariantCulture);
        var reviewId = record.Key.RootOperationId;
        var review = record.Source.Stream;
        ProviderReviewIntent intent;
        IReadOnlyList<SourceUseRequirement> requirements;
        try
        {
            intent = await ProviderAssuranceContent.ReadAsync<ProviderReviewIntent>(content, tenantId, record.Intent,
                ct).ConfigureAwait(false);
            requirements = await content.ReadSelectionAsync<SourceUseRequirement>(
                ProviderAssuranceContent.Realm(tenantId), intent.RequiredSourceUses, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            throw new SourceFactUnavailableException($"The frozen review is not readable yet: {exception.Message}");
        }
        var aborting = record.State == ProcessState.Aborting;
        var requirement = requirements.SingleOrDefault();
        var generation = ProviderReviewEffects.Generation;
        switch (step.Receiver)
        {
            case nameof(AuthorizeProviderAssuranceReportProviderReviewUse) when requirement is not null:
                return new AuthorizeProviderAssuranceReportProviderReviewUse(step.CommandId, record.Source,
                    requirement.SourceOwner, reviewId, generation, null, record.Intent,
                    await ReportIdAsync(content, tenantId, intent, ct).ConfigureAwait(false),
                    requirement.ContentEvent.EventId, checked((long)requirement.ResourceRevision), intent.ProviderId, reviewId);
            case nameof(CompleteProviderAssuranceReview):
                return new CompleteProviderAssuranceReview(step.CommandId, record.Source, review, reviewId,
                    generation, null, record.Intent, reviewId,
                    await ProofsAsync(record, requirement, tenantId, content, ct).ConfigureAwait(false));
            case nameof(SettleProviderAssuranceReportProviderReviewUse) when requirement is not null:
                var terminal = record.Facts.TryGetValue(
                    aborting ? nameof(AbortProviderReview) : nameof(CompleteProviderAssuranceReview), out var fact)
                    ? fact
                    : throw new SourceFactVerificationException("The terminal review fact is not recorded in the process yet.");
                return new SettleProviderAssuranceReportProviderReviewUse(step.CommandId, terminal,
                    requirement.SourceOwner, reviewId, generation, null, record.Intent,
                    await ReportIdAsync(content, tenantId, intent, ct).ConfigureAwait(false), intent.ProviderId,
                    reviewId, aborting
                        ? SourceUseSettlementDisposition.Canceled
                        : SourceUseSettlementDisposition.IrreversibleDecision);
            case nameof(AbortProviderReview):
                var proof = await ProviderAssuranceContent.WriteAsync(content, tenantId,
                    ProviderAssuranceContent.FailureProofSchema,
                    new ProviderReviewFailureProof(reviewId, ProviderReviewFailureProof.SourceMismatch), ct,
                    Uuid.CreateVersion5(record.Source.EventId, ProviderAssuranceContent.FailureProofSchema))
                    .ConfigureAwait(false);
                return new AbortProviderReview(step.CommandId, review, reviewId, generation, null, proof);
            default:
                return null;
        }
    }

    static async Task<Uuid> ReportIdAsync(IImmutableContentStore content, Uuid tenantId, ProviderReviewIntent intent,
        CancellationToken ct)
    {
        try
        {
            var authored = await ProviderAssuranceContent.ReadAsync<RecordProviderReview>(content, tenantId,
                intent.AuthoredReview, ct).ConfigureAwait(false);
            return authored.Content.AssuranceReportId
                ?? throw new SourceFactVerificationException("The review names no report to hold.");
        }
        catch (ImmutableContentUnavailableException exception)
        {
            throw new SourceFactUnavailableException($"The authored review is not readable yet: {exception.Message}");
        }
    }

    /// <summary>
    ///     The grant facts the acquire stage produced, in the order of the frozen requirement manifest. The content is
    ///     keyed by the root admission, so every step that needs it writes the identical bytes to the identical id.
    /// </summary>
    static async Task<ImmutableContentRef> ProofsAsync(ProcessRecord record, SourceUseRequirement? requirement,
        Uuid tenantId, IImmutableContentStore content, CancellationToken ct)
    {
        var proofs = new List<NativeFactReference>(1);
        if (requirement is not null)
            proofs.Add(record.Facts.TryGetValue(nameof(AuthorizeProviderAssuranceReportProviderReviewUse), out var fact)
                ? fact
                : throw new SourceFactVerificationException("The report use has not produced its grant yet."));
        return await ProviderAssuranceContent.WriteAsync(content, tenantId, ProviderReviewEffects.UseProofSchema,
            proofs.ToArray(), ct, Uuid.CreateVersion5(record.Source.EventId, ProviderReviewEffects.UseProofSchema))
            .ConfigureAwait(false);
    }
}
